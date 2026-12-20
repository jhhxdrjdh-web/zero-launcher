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
    public int PeakPlayers { get; set; }
    public long PeakTs { get; set; }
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
    private static readonly Regex PeakStatRx = new(
        @"Peak\s*Players[\s\S]{0,180}?([\d,]{4,14})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Verified all-time peak records (Guinness / Rolimon's) used as floor when chart history is downsampled
    private static readonly Dictionary<long, (int peak, long ts)> VerifiedPeaks = new()
    {
        [109983668079237] = (25_836_222, 1760140800), // Steal a Brainrot (11 Oct 2025)
        [126884695634066] = (22_375_597, 1755907200), // Grow a Garden (23 Aug 2025)
        [79546208627805]  = (14_150_000, 1760054400), // 99 Nights in the Forest (Oct 2025)
        [2753915549]      = (2_780_000, 0),           // Blox Fruits
        [920587237]       = (1_880_000, 0),           // Adopt Me!
        [4924922222]      = (1_290_000, 0)            // Brookhaven RP
    };

    private readonly ConcurrentDictionary<long, (DateTime at, bool ok, List<(long ts, int p)> pts, int peakStat)> _historyCache = new();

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

    public async Task<object> GetChartsAsync(string category = "top-playing-now", bool forceRefresh = false, string query = "", int limit = 50)
    {
        category = string.IsNullOrWhiteSpace(category) ? "top-playing-now" : category.Trim().ToLowerInvariant();
        query = (query ?? "").Trim();
        limit = Math.Clamp(limit <= 0 ? 50 : limit, 20, 500);

        if (category == "rolimons" || category == "visits" || category == "peak")
        {
            var all = await GetRolimonsListAsync(forceRefresh);
            IEnumerable<ChartGameItem> seq = all;
            if (!string.IsNullOrEmpty(query))
            {
                var q = query.ToLowerInvariant();
                seq = seq.Where(g => g.Name.ToLowerInvariant().Contains(q) || g.PlaceId.ToString().Contains(q));
            }
            var totalMatch = seq.Count();

            if (category == "visits")
            {
                var pool = await BuildVisitsSortedAsync(all, forceRefresh, query, limit);
                var pageV = pool.Take(limit).Select((g, i) => CloneWithRank(g, i + 1)).ToList();
                return new
                {
                    category,
                    updatedAt = _roliFetchedAt == DateTime.MinValue ? DateTime.Now.ToString("HH:mm:ss") : _roliFetchedAt.ToLocalTime().ToString("HH:mm:ss"),
                    totalOnline = pageV.Sum(g => (long)g.Playing),
                    totalInDb = pool.Count,
                    hasMore = pool.Count > limit,
                    games = pageV
                };
            }

            if (category == "peak")
            {
                var pool = await BuildPeakSortedAsync(all, forceRefresh, query, limit);
                var pageP = pool.Take(limit).Select((g, i) => CloneWithRank(g, i + 1)).ToList();
                return new
                {
                    category,
                    updatedAt = DateTime.Now.ToString("HH:mm:ss"),
                    totalOnline = pageP.Sum(g => (long)g.Playing),
                    totalInDb = pool.Count,
                    hasMore = pool.Count > limit,
                    games = pageP
                };
            }

            var page = seq.Take(limit).Select((g, i) => CloneWithRank(g, i + 1)).ToList();
            return new
            {
                category,
                updatedAt = _roliFetchedAt == DateTime.MinValue ? DateTime.Now.ToString("HH:mm:ss") : _roliFetchedAt.ToLocalTime().ToString("HH:mm:ss"),
                totalOnline = page.Sum(g => (long)g.Playing),
                totalInDb = totalMatch,
                hasMore = totalMatch > limit,
                games = page
            };
        }

        List<ChartGameItem> items;
        DateTime updatedUtc;
        if (!forceRefresh && _sortCache.TryGetValue(category, out var cached) && (DateTime.UtcNow - cached.at).TotalMinutes < 2)
        {
            items = cached.items;
            updatedUtc = cached.at;
        }
        else
        {
            items = await FetchExploreSortAsync(category);
            if (items.Count == 0 && category == "top-playing-now")
            {
                var roli = await GetRolimonsListAsync(false);
                items = roli.Take(100).Select((g, i) => CloneWithRank(g, i + 1)).ToList();
            }
            updatedUtc = DateTime.UtcNow;
            if (items.Count > 0) _sortCache[category] = (updatedUtc, items);
        }

        // Extend beyond #50 seamlessly using live Rolimon's database when user clicks "Продолжить топ"
        var combined = new List<ChartGameItem>(items);
        var seen = new HashSet<long>(items.Select(x => x.PlaceId));
        var roliAll = await GetRolimonsListAsync(false);
        foreach (var r in roliAll)
        {
            if (seen.Add(r.PlaceId))
                combined.Add(CloneWithRank(r, combined.Count + 1));
        }

        var filtered = FilterLocal(combined, query);
        var sliced = filtered.Take(limit).Select((g, i) => CloneWithRank(g, i + 1)).ToList();
        return new
        {
            category,
            updatedAt = updatedUtc.ToLocalTime().ToString("HH:mm:ss"),
            totalOnline = sliced.Sum(g => (long)g.Playing),
            totalInDb = filtered.Count,
            hasMore = filtered.Count > limit,
            games = sliced
        };
    }

    private static ChartGameItem CloneWithRank(ChartGameItem g, int rank) => new()
    {
        Rank = rank,
        PlaceId = g.PlaceId,
        UniverseId = g.UniverseId,
        Name = g.Name,
        Creator = g.Creator,
        Genre = g.Genre,
        IconUrl = g.IconUrl,
        Playing = g.Playing,
        PeakPlayers = g.PeakPlayers,
        PeakTs = g.PeakTs,
        Visits = g.Visits,
        Favorites = g.Favorites,
        LikePct = g.LikePct
    };

    private List<ChartGameItem> _visitsCache = new();
    private DateTime _visitsFetchedAt = DateTime.MinValue;
    private List<ChartGameItem> _peakCache = new();
    private DateTime _peakFetchedAt = DateTime.MinValue;

    private async Task<List<ChartGameItem>> BuildVisitsSortedAsync(List<ChartGameItem> roliAll, bool force, string query, int limit)
    {
        if (force || _visitsCache.Count == 0 || (DateTime.UtcNow - _visitsFetchedAt).TotalMinutes >= 10)
        {
            var candidates = roliAll.Take(Math.Max(150, limit)).Select(g => CloneWithRank(g, g.Rank)).ToList();
            // Resolve universeIds in parallel batches via explore cache or place API
            var exploreKnown = _sortCache.Values.SelectMany(v => v.items).Where(x => x.UniverseId > 0)
                .GroupBy(x => x.PlaceId).ToDictionary(g => g.Key, g => g.First());
            foreach (var c in candidates)
            {
                if (exploreKnown.TryGetValue(c.PlaceId, out var ex))
                {
                    c.UniverseId = ex.UniverseId;
                    c.Visits = ex.Visits;
                    c.Favorites = ex.Favorites;
                    c.Creator = ex.Creator;
                    c.Genre = ex.Genre;
                    c.LikePct = ex.LikePct;
                    if (!string.IsNullOrEmpty(ex.IconUrl)) c.IconUrl = ex.IconUrl;
                }
            }
            var missing = candidates.Where(c => c.UniverseId <= 0).Take(80).ToList();
            using var sem = new SemaphoreSlim(8);
            await Task.WhenAll(missing.Select(async c =>
            {
                await sem.WaitAsync();
                try
                {
                    var uJson = await SafeGetAsync($"https://apis.roblox.com/universes/v1/places/{c.PlaceId}/universe");
                    if (!string.IsNullOrEmpty(uJson))
                    {
                        using var doc = JsonDocument.Parse(uJson);
                        if (doc.RootElement.TryGetProperty("universeId", out var uEl) && uEl.TryGetInt64(out var u))
                            c.UniverseId = u;
                    }
                }
                catch { }
                finally { sem.Release(); }
            }));

            var uids = candidates.Where(c => c.UniverseId > 0 && c.Visits <= 0).Select(c => c.UniverseId).Distinct().ToList();
            for (int i = 0; i < uids.Count; i += 50)
            {
                var batch = uids.Skip(i).Take(50).ToList();
                var idCsv = string.Join(",", batch);
                var gJson = await SafeGetAsync($"https://games.roblox.com/v1/games?universeIds={idCsv}");
                if (!string.IsNullOrEmpty(gJson))
                {
                    try
                    {
                        using var d = JsonDocument.Parse(gJson);
                        if (d.RootElement.TryGetProperty("data", out var arr))
                        {
                            var byUid = candidates.Where(x => x.UniverseId > 0).GroupBy(x => x.UniverseId).ToDictionary(g => g.Key, g => g.ToList());
                            foreach (var el in arr.EnumerateArray())
                            {
                                if (!el.TryGetProperty("id", out var idEl) || !idEl.TryGetInt64(out var uid) || !byUid.TryGetValue(uid, out var targets)) continue;
                                int playing = el.TryGetProperty("playing", out var pl) && pl.TryGetInt32(out var plv) ? plv : -1;
                                long visits = el.TryGetProperty("visits", out var vi) && vi.TryGetInt64(out var viv) ? viv : 0;
                                long favs = el.TryGetProperty("favoritedCount", out var fa) && fa.TryGetInt64(out var fav) ? fav : 0;
                                var creator = el.TryGetProperty("creator", out var cr) && cr.TryGetProperty("name", out var cn) ? cn.GetString() ?? "" : "";
                                foreach (var t in targets)
                                {
                                    if (playing >= 0) t.Playing = playing;
                                    t.Visits = visits;
                                    t.Favorites = favs;
                                    if (!string.IsNullOrEmpty(creator)) t.Creator = creator;
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            _visitsCache = candidates.OrderByDescending(x => x.Visits).ThenByDescending(x => x.Playing).ToList();
            _visitsFetchedAt = DateTime.UtcNow;
        }
        return FilterLocal(_visitsCache, query);
    }

    private async Task<List<ChartGameItem>> BuildPeakSortedAsync(List<ChartGameItem> roliAll, bool force, string query, int limit)
    {
        if (force || _peakCache.Count == 0 || (DateTime.UtcNow - _peakFetchedAt).TotalMinutes >= 15)
        {
            var topIds = new List<long>
            {
                109983668079237, // Steal a Brainrot
                126884695634066, // Grow a Garden
                79546208627805,  // 99 Nights in the Forest
                2753915549,      // Blox Fruits
                920587237,       // Adopt Me!
                4924922222       // Brookhaven RP
            };
            var byPid = roliAll.GroupBy(x => x.PlaceId).ToDictionary(g => g.Key, g => g.First());
            var list = new List<ChartGameItem>();
            var seen = new HashSet<long>();
            foreach (var pid in topIds)
            {
                if (byPid.TryGetValue(pid, out var g)) { list.Add(CloneWithRank(g, 0)); seen.Add(pid); }
            }
            foreach (var g in roliAll.Take(100))
            {
                if (seen.Add(g.PlaceId)) list.Add(CloneWithRank(g, 0));
            }

            // Enrich exact peak online from Rolimon's history JSON (real points)
            using var sem = new SemaphoreSlim(6);
            await Task.WhenAll(list.Take(Math.Min(65, list.Count)).Select(async g =>
            {
                await sem.WaitAsync();
                try
                {
                    var (ok, pts, peakStat) = await FetchRolimonsHistoryAsync(g.PlaceId);
                    int bestP = peakStat;
                    long bestTs = 0;
                    if (ok && pts.Count > 0)
                    {
                        var best = pts.OrderByDescending(x => x.p).First();
                        if (best.p >= bestP) { bestP = best.p; bestTs = best.ts; }
                    }
                    if (VerifiedPeaks.TryGetValue(g.PlaceId, out var vp) && vp.peak > bestP)
                    {
                        bestP = vp.peak;
                        bestTs = vp.ts;
                    }
                    g.PeakPlayers = bestP > 0 ? bestP : g.Playing;
                    g.PeakTs = bestTs;
                }
                catch { g.PeakPlayers = g.Playing; }
                finally { sem.Release(); }
            }));

            _peakCache = list.OrderByDescending(x => x.PeakPlayers > 0 ? x.PeakPlayers : x.Playing).ToList();
            _peakFetchedAt = DateTime.UtcNow;
        }
        return FilterLocal(_peakCache, query);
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
        var (histOk, rawPts, _) = tHistory.Result;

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

    private async Task<(bool ok, List<(long ts, int p)> pts, int peakStat)> FetchRolimonsHistoryAsync(long placeId)
    {
        if (_historyCache.TryGetValue(placeId, out var c) && (DateTime.UtcNow - c.at).TotalMinutes < 10)
            return (c.ok, c.pts, c.peakStat);

        var pts = new List<(long ts, int p)>();
        bool ok = false;
        int peakStat = 0;
        try
        {
            var html = await _http.GetStringAsync($"https://www.rolimons.com/game/{placeId}");
            var pm = PeakStatRx.Match(html);
            if (pm.Success && int.TryParse(pm.Groups[1].Value.Replace(",", ""), out var pv) && pv > 0)
                peakStat = pv;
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

        _historyCache[placeId] = (DateTime.UtcNow, ok, pts, peakStat);
        return (ok, pts, peakStat);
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
