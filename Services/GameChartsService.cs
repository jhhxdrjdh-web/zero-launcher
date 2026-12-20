using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AetherStrap.Services;

public sealed class ChartGameItem
{
    public int Rank { get; set; }
    public long PlaceId { get; set; }
    public long UniverseId { get; set; }
    public string Name { get; set; } = "";
    public string Creator { get; set; } = "";
    public string Genre { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public int Playing { get; set; }
    public long Visits { get; set; }
    public long Favorites { get; set; }
    public int LikePct { get; set; } = -1;
}

public sealed class GameChartsService
{
    private const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
    private static readonly Regex HistoryJsonRx = new(
        @"<script[^>]*id=[""']game_history_json[""'][^>]*>([\s\S]*?)</script>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly RobloxApiService _api;
    private readonly LogService _log;
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _roliLock = new(1, 1);

    private List<ChartGameItem> _roliList = new();
    private DateTime _roliFetchedAt = DateTime.MinValue;

    private readonly ConcurrentDictionary<string, (DateTime at, List<ChartGameItem> items)> _sortCache = new();
    private readonly ConcurrentDictionary<long, (DateTime at, bool ok, List<(long ts, int p)> pts)> _historyCache = new();

    public GameChartsService(RobloxApiService api, LogService log)
    {
        _api = api;
        _log = log;
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(8),
            MaxConnectionsPerServer = 8
        };
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    public async Task<object> GetChartsAsync(string category = "top-playing-now", bool forceRefresh = false, string query = "")
    {
        category = string.IsNullOrWhiteSpace(category) ? "top-playing-now" : category.Trim().ToLowerInvariant();
        query = (query ?? "").Trim();

        if (category == "rolimons")
        {
            var all = await GetRolimonsListAsync(forceRefresh);
            IEnumerable<ChartGameItem> seq = all;
            if (!string.IsNullOrEmpty(query))
            {
                var q = query.ToLowerInvariant();
                seq = seq.Where(g => g.Name.ToLowerInvariant().Contains(q) || g.PlaceId.ToString().Contains(q));
            }
            var page = seq.Take(60).ToList();
            return new
            {
                category,
                updatedAt = _roliFetchedAt == DateTime.MinValue ? DateTime.Now.ToString("HH:mm:ss") : _roliFetchedAt.ToLocalTime().ToString("HH:mm:ss"),
                totalOnline = page.Sum(g => (long)g.Playing),
                totalInDb = all.Count,
                games = page
            };
        }

        if (!forceRefresh && _sortCache.TryGetValue(category, out var cached) && (DateTime.UtcNow - cached.at).TotalMinutes < 2)
        {
            var list = FilterLocal(cached.items, query);
            return new
            {
                category,
                updatedAt = cached.at.ToLocalTime().ToString("HH:mm:ss"),
                totalOnline = list.Sum(g => (long)g.Playing),
                totalInDb = cached.items.Count,
                games = list
            };
        }

        var items = await FetchExploreSortAsync(category);
        if (items.Count == 0 && category == "top-playing-now")
        {
            // Fallback to Rolimon's live player ranking if explore-api is unavailable
            var roli = await GetRolimonsListAsync(false);
            items = roli.Take(50).Select((g, i) => new ChartGameItem
            {
                Rank = i + 1, PlaceId = g.PlaceId, Name = g.Name, Playing = g.Playing, IconUrl = g.IconUrl
            }).ToList();
        }

        var nowUtc = DateTime.UtcNow;
        if (items.Count > 0) _sortCache[category] = (nowUtc, items);
        var filtered = FilterLocal(items, query);
        return new
        {
            category,
            updatedAt = nowUtc.ToLocalTime().ToString("HH:mm:ss"),
            totalOnline = filtered.Sum(g => (long)g.Playing),
            totalInDb = items.Count,
            games = filtered
        };
    }

    public async Task<object> SearchAsync(string query)
    {
        query = (query ?? "").Trim();
        if (string.IsNullOrEmpty(query)) return new { games = Array.Empty<object>() };
        var roli = await GetRolimonsListAsync(false);
        var q = query.ToLowerInvariant();
        var hits = roli.Where(g => g.Name.ToLowerInvariant().Contains(q) || g.PlaceId.ToString() == q).Take(40).ToList();
        if (hits.Count > 0) return new { games = hits };
        var fallback = await _api.SearchGamesAsync(query);
        return new { games = fallback };
    }

    private static List<ChartGameItem> FilterLocal(List<ChartGameItem> src, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return src;
        var q = query.ToLowerInvariant();
        return src.Where(g => g.Name.ToLowerInvariant().Contains(q) || g.Creator.ToLowerInvariant().Contains(q) || g.PlaceId.ToString().Contains(q)).ToList();
    }

    private async Task<List<ChartGameItem>> GetRolimonsListAsync(bool force)
    {
        if (!force && _roliList.Count > 0 && (DateTime.UtcNow - _roliFetchedAt).TotalMinutes < 5)
            return _roliList;

        await _roliLock.WaitAsync();
        try
        {
            if (!force && _roliList.Count > 0 && (DateTime.UtcNow - _roliFetchedAt).TotalMinutes < 5)
                return _roliList;

            var json = await _http.GetStringAsync("https://api.rolimons.com/games/v1/gamelist");
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("games", out var gamesEl) || gamesEl.ValueKind != JsonValueKind.Object)
                return _roliList;

            var parsed = new List<ChartGameItem>(8500);
            foreach (var prop in gamesEl.EnumerateObject())
            {
                if (!long.TryParse(prop.Name, out var pid) || prop.Value.ValueKind != JsonValueKind.Array) continue;
                var arr = prop.Value;
                if (arr.GetArrayLength() < 2) continue;
                var name = arr[0].GetString() ?? $"Place {pid}";
                var playing = arr[1].ValueKind == JsonValueKind.Number ? arr[1].GetInt32() : 0;
                var icon = arr.GetArrayLength() >= 3 ? (arr[2].GetString() ?? "") : "";
                parsed.Add(new ChartGameItem { PlaceId = pid, Name = name, Playing = playing, IconUrl = icon });
            }
            parsed.Sort((a, b) => b.Playing.CompareTo(a.Playing));
            for (int i = 0; i < parsed.Count; i++) parsed[i].Rank = i + 1;
            _roliList = parsed;
            _roliFetchedAt = DateTime.UtcNow;
            _log.Ok("Charts", $"Cached {parsed.Count} games from Rolimon's");
        }
        catch (Exception ex) { _log.Warn("Charts", $"Rolimon's gamelist failed: {ex.Message}"); }
        finally { _roliLock.Release(); }
        return _roliList;
    }

    private async Task<List<ChartGameItem>> FetchExploreSortAsync(string sortId)
    {
        var list = new List<ChartGameItem>();
        try
        {
            var url = $"https://apis.roblox.com/explore-api/v1/get-sort-content?sessionId=00000000-0000-0000-0000-000000000001&sortId={Uri.EscapeDataString(sortId)}&device=computer&country=all";
            var json = await _http.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("games", out var gamesEl) || gamesEl.ValueKind != JsonValueKind.Array)
                return list;

            int rank = 0;
            foreach (var g in gamesEl.EnumerateArray())
            {
                if (g.TryGetProperty("isSponsored", out var sp) && sp.ValueKind == JsonValueKind.True) continue;
                long pid = g.TryGetProperty("rootPlaceId", out var pEl) && pEl.TryGetInt64(out var pv) ? pv : 0;
                long uid = g.TryGetProperty("universeId", out var uEl) && uEl.TryGetInt64(out var uv) ? uv : 0;
                if (pid <= 0) continue;
                var name = g.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? $"Place {pid}" : $"Place {pid}";
                int playing = g.TryGetProperty("playerCount", out var pc) && pc.TryGetInt32(out var pcv) ? pcv : 0;
                long up = g.TryGetProperty("totalUpVotes", out var upEl) && upEl.TryGetInt64(out var upv) ? upv : 0;
                long dn = g.TryGetProperty("totalDownVotes", out var dnEl) && dnEl.TryGetInt64(out var dnv) ? dnv : 0;
                var genre = g.TryGetProperty("genreL1", out var ge) ? ge.GetString() ?? "" : "";
                int likePct = (up + dn) > 0 ? (int)Math.Round(up * 100.0 / (up + dn)) : -1;

                list.Add(new ChartGameItem
                {
                    Rank = ++rank, PlaceId = pid, UniverseId = uid, Name = name,
                    Playing = playing, LikePct = likePct, Genre = genre
                });
                if (list.Count >= 50) break;
            }
        }
        catch (Exception ex) { _log.Warn("Charts", $"Explore sort '{sortId}' failed: {ex.Message}"); }

        if (list.Count == 0) return list;

        // Batch-enrich live metrics, votes, and 150x150 icons in parallel
        var uids = list.Where(x => x.UniverseId > 0).Select(x => x.UniverseId).Distinct().ToList();
        if (uids.Count > 0)
        {
            var idCsv = string.Join(",", uids);
            var tInfo = SafeGetAsync($"https://games.roblox.com/v1/games?universeIds={idCsv}");
            var tVotes = SafeGetAsync($"https://games.roblox.com/v1/games/votes?universeIds={idCsv}");
            var tIcons = SafeGetAsync($"https://thumbnails.roblox.com/v1/games/icons?universeIds={idCsv}&returnPolicy=PlaceHolder&size=150x150&format=Png&isCircular=false");
            await Task.WhenAll(tInfo, tVotes, tIcons);

            var byUid = list.Where(x => x.UniverseId > 0).GroupBy(x => x.UniverseId).ToDictionary(g => g.Key, g => g.ToList());

            if (!string.IsNullOrEmpty(tInfo.Result))
            {
                try
                {
                    using var d = JsonDocument.Parse(tInfo.Result);
                    if (d.RootElement.TryGetProperty("data", out var arr))
                        foreach (var el in arr.EnumerateArray())
                        {
                            if (!el.TryGetProperty("id", out var idEl) || !idEl.TryGetInt64(out var uid) || !byUid.TryGetValue(uid, out var targets)) continue;
                            int playing = el.TryGetProperty("playing", out var pl) && pl.TryGetInt32(out var plv) ? plv : -1;
                            long visits = el.TryGetProperty("visits", out var vi) && vi.TryGetInt64(out var viv) ? viv : 0;
                            long favs = el.TryGetProperty("favoritedCount", out var fa) && fa.TryGetInt64(out var fav) ? fav : 0;
                            var creator = el.TryGetProperty("creator", out var cr) && cr.TryGetProperty("name", out var cn) ? cn.GetString() ?? "" : "";
                            var genre = el.TryGetProperty("genre", out var ge) ? ge.GetString() ?? "" : "";
                            foreach (var t in targets)
                            {
                                if (playing >= 0) t.Playing = playing;
                                t.Visits = visits;
                                t.Favorites = favs;
                                if (!string.IsNullOrEmpty(creator)) t.Creator = creator;
                                if (string.IsNullOrEmpty(t.Genre) && !string.IsNullOrEmpty(genre)) t.Genre = genre;
                            }
                        }
                }
                catch { }
            }

            if (!string.IsNullOrEmpty(tVotes.Result))
            {
                try
                {
                    using var d = JsonDocument.Parse(tVotes.Result);
                    if (d.RootElement.TryGetProperty("data", out var arr))
                        foreach (var el in arr.EnumerateArray())
                        {
                            if (!el.TryGetProperty("id", out var idEl) || !idEl.TryGetInt64(out var uid) || !byUid.TryGetValue(uid, out var targets)) continue;
                            long up = el.TryGetProperty("upVotes", out var u) && u.TryGetInt64(out var uv) ? uv : 0;
                            long dn = el.TryGetProperty("downVotes", out var dv) && dv.TryGetInt64(out var dvv) ? dvv : 0;
                            if (up + dn > 0)
                            {
                                int pct = (int)Math.Round(up * 100.0 / (up + dn));
                                foreach (var t in targets) t.LikePct = pct;
                            }
                        }
                }
                catch { }
            }

            if (!string.IsNullOrEmpty(tIcons.Result))
            {
                try
                {
                    using var d = JsonDocument.Parse(tIcons.Result);
                    if (d.RootElement.TryGetProperty("data", out var arr))
                        foreach (var el in arr.EnumerateArray())
                        {
                            if (!el.TryGetProperty("targetId", out var tid) || !tid.TryGetInt64(out var uid) || !byUid.TryGetValue(uid, out var targets)) continue;
                            var iu = el.TryGetProperty("imageUrl", out var iEl) ? iEl.GetString() ?? "" : "";
                            if (!string.IsNullOrEmpty(iu)) foreach (var t in targets) t.IconUrl = iu;
                        }
                }
                catch { }
            }
        }
        return list;
    }

    public async Task<object> GetGameDetailsAsync(long placeId)
    {
        if (placeId <= 0) return new { ok = false, error = "Invalid placeId" };

        var tRoblox = FetchLiveRobloxMetaAsync(placeId);
        var tHistory = FetchRolimonsHistoryAsync(placeId);
        await Task.WhenAll(tRoblox, tHistory);

        var meta = tRoblox.Result;
        var (histOk, rawPts) = tHistory.Result;

        object? periods = null;
        if (histOk && rawPts.Count >= 2)
        {
            var latestTs = rawPts[^1].ts;
            periods = new
            {
                h24 = BuildPeriodStats(rawPts, latestTs - 86400L, 144),
                d7 = BuildPeriodStats(rawPts, latestTs - 7 * 86400L, 168),
                d30 = BuildPeriodStats(rawPts, latestTs - 30 * 86400L, 180),
                all = BuildPeriodStats(rawPts, 0, 200)
            };
        }

        return new
        {
            ok = true,
            placeId,
            universeId = meta.uid,
            name = meta.name,
            creator = meta.creator,
            genre = meta.genre,
            playing = meta.playing,
            visits = meta.visits,
            favoritedCount = meta.favorites,
            maxPlayers = meta.maxPlayers,
            created = meta.created,
            updated = meta.updated,
            upVotes = meta.upVotes,
            downVotes = meta.downVotes,
            likePct = meta.likePct,
            iconUrl = meta.iconUrl,
            bannerUrl = meta.bannerUrl,
            rolimonsUrl = $"https://www.rolimons.com/game/{placeId}",
            historyAvailable = histOk && rawPts.Count >= 2,
            totalPoints = rawPts.Count,
            periods
        };
    }

    private static object BuildPeriodStats(List<(long ts, int p)> allPts, long minTs, int maxOutPts)
    {
        var slice = minTs > 0 ? allPts.Where(x => x.ts >= minTs).ToList() : allPts;
        if (slice.Count == 0) slice = allPts.TakeLast(Math.Min(24, allPts.Count)).ToList();

        int peak = int.MinValue, min = int.MaxValue;
        long peakTs = 0, sum = 0;
        int peakIdx = 0, minIdx = 0;
        for (int i = 0; i < slice.Count; i++)
        {
            var (ts, p) = slice[i];
            sum += p;
            if (p > peak) { peak = p; peakTs = ts; peakIdx = i; }
            if (p < min) { min = p; minIdx = i; }
        }
        int avg = slice.Count > 0 ? (int)Math.Round(sum / (double)slice.Count) : 0;
        int firstP = slice[0].p, lastP = slice[^1].p;
        double deltaPct = firstP > 0 ? Math.Round((lastP - firstP) * 100.0 / firstP, 1) : 0;

        // Downsample preserving exact first, last, peak, and min real data points
        List<(long ts, int p)> sampled;
        if (slice.Count <= maxOutPts)
        {
            sampled = slice;
        }
        else
        {
            var keep = new SortedSet<int> { 0, slice.Count - 1, peakIdx, minIdx };
            double step = (slice.Count - 1) / (double)(maxOutPts - 1);
            for (int i = 0; i < maxOutPts; i++)
                keep.Add(Math.Clamp((int)Math.Round(i * step), 0, slice.Count - 1));
            sampled = keep.Select(idx => slice[idx]).ToList();
        }

        return new
        {
            peak = peak == int.MinValue ? 0 : peak,
            peakTs,
            average = avg,
            min = min == int.MaxValue ? 0 : min,
            deltaPct,
            points = sampled.Select(x => new { t = x.ts, p = x.p }).ToArray()
        };
    }

    private async Task<(bool ok, List<(long ts, int p)> pts)> FetchRolimonsHistoryAsync(long placeId)
    {
        if (_historyCache.TryGetValue(placeId, out var c) && (DateTime.UtcNow - c.at).TotalMinutes < 10)
            return (c.ok, c.pts);

        var pts = new List<(long ts, int p)>();
        bool ok = false;
        try
        {
            var html = await _http.GetStringAsync($"https://www.rolimons.com/game/{placeId}");
            var m = HistoryJsonRx.Match(html);
            if (m.Success)
            {
                using var doc = JsonDocument.Parse(m.Groups[1].Value.Trim());
                var root = doc.RootElement;
                if (root.TryGetProperty("timestamps", out var tsArr) && tsArr.ValueKind == JsonValueKind.Array
                    && root.TryGetProperty("players", out var plArr) && plArr.ValueKind == JsonValueKind.Array)
                {
                    int n = Math.Min(tsArr.GetArrayLength(), plArr.GetArrayLength());
                    for (int i = 0; i < n; i++)
                    {
                        if (tsArr[i].ValueKind == JsonValueKind.Number && plArr[i].ValueKind == JsonValueKind.Number
                            && tsArr[i].TryGetInt64(out var ts) && plArr[i].TryGetInt32(out var pl) && ts > 0 && pl >= 0)
                        {
                            pts.Add((ts, pl));
                        }
                    }
                    ok = pts.Count >= 2;
                }
            }
        }
        catch (Exception ex) { _log.Warn("Charts", $"Rolimon's history {placeId} unavailable: {ex.Message}"); }

        _historyCache[placeId] = (DateTime.UtcNow, ok, pts);
        return (ok, pts);
    }

    private async Task<(long uid, string name, string creator, string genre, int playing, long visits, long favorites, int maxPlayers, string created, string updated, long upVotes, long downVotes, int likePct, string iconUrl, string bannerUrl)> FetchLiveRobloxMetaAsync(long placeId)
    {
        long uid = 0, visits = 0, favorites = 0, up = 0, dn = 0;
        int playing = 0, maxPlayers = 0, likePct = -1;
        string name = $"Place {placeId}", creator = "", genre = "", created = "", updated = "", icon = "", banner = "";
        try
        {
            var uJson = await SafeGetAsync($"https://apis.roblox.com/universes/v1/places/{placeId}/universe");
            if (!string.IsNullOrEmpty(uJson))
            {
                using var uDoc = JsonDocument.Parse(uJson);
                if (uDoc.RootElement.TryGetProperty("universeId", out var uEl) && uEl.TryGetInt64(out var u)) uid = u;
            }
            if (uid <= 0) return (0, name, creator, genre, playing, visits, favorites, maxPlayers, created, updated, up, dn, likePct, icon, banner);

            var tGame = SafeGetAsync($"https://games.roblox.com/v1/games?universeIds={uid}");
            var tVotes = SafeGetAsync($"https://games.roblox.com/v1/games/votes?universeIds={uid}");
            var tIcon = SafeGetAsync($"https://thumbnails.roblox.com/v1/games/icons?universeIds={uid}&returnPolicy=PlaceHolder&size=256x256&format=Png&isCircular=false");
            var tBan = SafeGetAsync($"https://thumbnails.roblox.com/v1/games/multiget/thumbnails?universeIds={uid}&countPerUniverse=1&defaults=true&size=768x432&format=Png&isCircular=false");
            await Task.WhenAll(tGame, tVotes, tIcon, tBan);

            if (!string.IsNullOrEmpty(tGame.Result))
            {
                using var gd = JsonDocument.Parse(tGame.Result);
                if (gd.RootElement.TryGetProperty("data", out var da) && da.GetArrayLength() > 0)
                {
                    var g = da[0];
                    name = g.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? name : name;
                    playing = g.TryGetProperty("playing", out var pl) && pl.TryGetInt32(out var plv) ? plv : 0;
                    visits = g.TryGetProperty("visits", out var vi) && vi.TryGetInt64(out var viv) ? viv : 0;
                    favorites = g.TryGetProperty("favoritedCount", out var fa) && fa.TryGetInt64(out var fav) ? fav : 0;
                    maxPlayers = g.TryGetProperty("maxPlayers", out var mp) && mp.TryGetInt32(out var mpv) ? mpv : 0;
                    genre = g.TryGetProperty("genre", out var ge) ? ge.GetString() ?? "" : "";
                    created = g.TryGetProperty("created", out var crd) ? (crd.GetString() ?? "") : "";
                    updated = g.TryGetProperty("updated", out var upd) ? (upd.GetString() ?? "") : "";
                    if (g.TryGetProperty("creator", out var cr) && cr.TryGetProperty("name", out var cn))
                        creator = cn.GetString() ?? "";
                }
            }
            if (!string.IsNullOrEmpty(tVotes.Result))
            {
                using var vd = JsonDocument.Parse(tVotes.Result);
                if (vd.RootElement.TryGetProperty("data", out var va) && va.GetArrayLength() > 0)
                {
                    var v = va[0];
                    up = v.TryGetProperty("upVotes", out var ue) && ue.TryGetInt64(out var uv) ? uv : 0;
                    dn = v.TryGetProperty("downVotes", out var de) && de.TryGetInt64(out var dv) ? dv : 0;
                    if (up + dn > 0) likePct = (int)Math.Round(up * 100.0 / (up + dn));
                }
            }
            if (!string.IsNullOrEmpty(tIcon.Result))
            {
                using var id = JsonDocument.Parse(tIcon.Result);
                if (id.RootElement.TryGetProperty("data", out var ia) && ia.GetArrayLength() > 0)
                    icon = ia[0].TryGetProperty("imageUrl", out var iu) ? iu.GetString() ?? "" : "";
            }
            if (!string.IsNullOrEmpty(tBan.Result))
            {
                using var bd = JsonDocument.Parse(tBan.Result);
                if (bd.RootElement.TryGetProperty("data", out var ba) && ba.GetArrayLength() > 0
                    && ba[0].TryGetProperty("thumbnails", out var th) && th.GetArrayLength() > 0)
                    banner = th[0].TryGetProperty("imageUrl", out var bu) ? bu.GetString() ?? "" : "";
            }
        }
        catch { }
        return (uid, name, creator, genre, playing, visits, favorites, maxPlayers, created, updated, up, dn, likePct, icon, banner);
    }

    private async Task<string> SafeGetAsync(string url)
    {
        try { return await _http.GetStringAsync(url); } catch { return ""; }
    }
}
