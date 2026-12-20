using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Text.RegularExpressions;
using AetherStrap.Models;

namespace AetherStrap.Services;

public sealed class RobloxApiService
{
    private readonly LogService _log;
    private readonly HttpClient _http;
    private readonly HttpClient _downloadHttp;
    private readonly HttpClient _weaoHttp;
    private List<RobloxVersionInfo>? _cachedHistory;
    private DateTime _historyFetchedAt = DateTime.MinValue;

    public static readonly string[] CdnMirrors =
    {
        "https://setup-ak.rbxcdn.com",
        "https://setup.rbxcdn.com",
        "https://setup-cf.rbxcdn.com",
        "https://roblox-setup.cachefly.net"
    };

    private static readonly Regex DeployLineRx = new(
        @"New WindowsPlayer (version-[0-9a-f]{16}) at (\d{1,2}/\d{1,2}/\d{4} \d{1,2}:\d{2}:\d{2} [AP]M), file version: (\d+,\s*\d+,\s*\d+,\s*\d+)",
        RegexOptions.Compiled);

    public RobloxApiService(LogService log)
    {
        _log = log;
        var apiHandler = new SocketsHttpHandler
        {
            MaxConnectionsPerServer = 16,
            ConnectTimeout = TimeSpan.FromSeconds(8),
            AutomaticDecompression = DecompressionMethods.All
        };
        _http = new HttpClient(apiHandler) { Timeout = TimeSpan.FromSeconds(20) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("LumiLauncher/1.8");

        // High-throughput multi-stream download client (no arbitrary 25s timeout, 32 connections/server)
        var dlHandler = new SocketsHttpHandler
        {
            MaxConnectionsPerServer = 32,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = DecompressionMethods.None,
            EnableMultipleHttp2Connections = true
        };
        _downloadHttp = new HttpClient(dlHandler) { Timeout = Timeout.InfiniteTimeSpan };
        _downloadHttp.DefaultRequestHeaders.UserAgent.ParseAdd("LumiLauncher/1.8");

        _weaoHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        _weaoHttp.DefaultRequestHeaders.UserAgent.ParseAdd("WEAO-3PService");
    }

    public HttpClient RawHttp => _http;
    public HttpClient DownloadHttp => _downloadHttp;

    // Fetch LIVE + Past + Future + 970+ DeployHistory (with local disk cache for instant startup)
    public async Task<List<RobloxVersionInfo>> FetchAllVersionsAsync(string mirror = "https://setup-ak.rbxcdn.com", bool force = false)
    {
        if (!force && _cachedHistory != null && (DateTime.UtcNow - _historyFetchedAt).TotalMinutes < 15)
            return _cachedHistory;

        var map = new Dictionary<string, RobloxVersionInfo>(StringComparer.OrdinalIgnoreCase);

        // Run LIVE + WEAO + DeployHistory in parallel for near-instant load
        var tLive = Task.Run(async () =>
        {
            try
            {
                var liveJson = await _http.GetStringAsync("https://clientsettings.roblox.com/v2/client-version/WindowsPlayer/channel/LIVE");
                using var doc = JsonDocument.Parse(liveJson);
                var hash = doc.RootElement.GetProperty("clientVersionUpload").GetString() ?? "";
                var ver = doc.RootElement.GetProperty("version").GetString() ?? "";
                if (!string.IsNullOrEmpty(hash))
                    lock (map)
                        map[hash] = new RobloxVersionInfo
                        {
                            Hash = hash, FileVersion = ver, Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), Tag = "live", Source = "LIVE Official"
                        };
            }
            catch (Exception ex) { _log.Warn("RobloxAPI", $"LIVE check failed: {ex.Message}"); }
        });

        var tWeao1 = TryAddWeaoEndpoint(map, "https://weao.xyz/api/versions/current", "https://whatexpsare.online/api/versions/current", "live", "WEAO Current");
        var tWeao2 = TryAddWeaoEndpoint(map, "https://weao.xyz/api/versions/past", "https://whatexpsare.online/api/versions/past", "past", "WEAO Past");
        var tWeao3 = TryAddWeaoEndpoint(map, "https://weao.xyz/api/versions/future", "https://whatexpsare.online/api/versions/future", "future", "WEAO Future");

        var tHist = Task.Run(async () =>
        {
            try
            {
                var cachePath = Path.Combine(AppPaths.CacheDir, "deploy_history.txt");
                string historyTxt = "";
                if (!force && File.Exists(cachePath) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(cachePath)).TotalHours < 12)
                {
                    historyTxt = await File.ReadAllTextAsync(cachePath);
                }
                else
                {
                    var bases = new[] { string.IsNullOrWhiteSpace(mirror) ? "https://setup-ak.rbxcdn.com" : mirror.TrimEnd('/'), "https://setup-ak.rbxcdn.com", "https://setup.rbxcdn.com" }.Distinct();
                    foreach (var b in bases)
                    {
                        try { historyTxt = await _http.GetStringAsync($"{b}/DeployHistory.txt"); if (historyTxt.Length > 1000) break; } catch { }
                    }
                    if (historyTxt.Length > 1000)
                        try { await File.WriteAllTextAsync(cachePath, historyTxt); } catch { }
                }

                if (string.IsNullOrEmpty(historyTxt)) return;
                var lines = historyTxt.Split('\n');
                for (var i = lines.Length - 1; i >= 0; i--)
                {
                    var m = DeployLineRx.Match(lines[i]);
                    if (!m.Success) continue;
                    var hash = m.Groups[1].Value;
                    lock (map) { if (map.ContainsKey(hash)) continue; }
                    var rawDate = m.Groups[2].Value;
                    var fv = m.Groups[3].Value.Replace(" ", "").Replace(",", ".");
                    long ts = 0;
                    var fmtDate = rawDate;
                    if (DateTime.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dt))
                    {
                        ts = new DateTimeOffset(dt).ToUnixTimeSeconds();
                        fmtDate = dt.ToString("yyyy-MM-dd HH:mm");
                    }
                    lock (map)
                    {
                        if (!map.ContainsKey(hash))
                            map[hash] = new RobloxVersionInfo
                            {
                                Hash = hash, FileVersion = fv, Date = fmtDate, Timestamp = ts,
                                Tag = "history", Source = "DeployHistory"
                            };
                    }
                }
            }
            catch (Exception ex) { _log.Warn("RobloxAPI", $"DeployHistory fetch failed: {ex.Message}"); }
        });

        await Task.WhenAll(tLive, tWeao1, tWeao2, tWeao3, tHist);

        var list = map.Values
            .OrderByDescending(v => ParseVerRank(v.FileVersion))
            .ThenByDescending(v => v.Timestamp)
            .ThenByDescending(v => v.Tag == "live" ? 3 : v.Tag == "future" ? 2 : v.Tag == "past" ? 1 : 0)
            .ToList();

        _cachedHistory = list;
        _historyFetchedAt = DateTime.UtcNow;
        _log.Ok("RobloxAPI", $"Loaded {list.Count} downloadable Roblox versions");
        return list;
    }

    private static long ParseVerRank(string? fv)
    {
        if (string.IsNullOrWhiteSpace(fv)) return 0;
        var parts = fv.Split('.');
        long rank = 0;
        for (int i = 0; i < Math.Min(4, parts.Length); i++)
        {
            long.TryParse(parts[i], out var n);
            rank = rank * 10000000L + Math.Clamp(n, 0, 9999999);
        }
        for (int i = parts.Length; i < 4; i++) rank *= 10000000L;
        return rank;
    }

    private async Task TryAddWeaoEndpoint(Dictionary<string, RobloxVersionInfo> map, string primary, string fallback, string tag, string source)
    {
        foreach (var url in new[] { primary, fallback })
        {
            try
            {
                var json = await _weaoHttp.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (!root.TryGetProperty("Windows", out var wHashEl)) continue;
                var hash = wHashEl.GetString() ?? "";
                if (!hash.StartsWith("version-")) continue;
                var dateStr = root.TryGetProperty("WindowsDate", out var dEl) ? dEl.GetString() ?? "" : "";
                var fv = "";
                long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (tag == "past" ? 86400 : 0);
                if (root.TryGetProperty("WindowsResponse", out var wr))
                {
                    if (wr.TryGetProperty("version", out var vEl)) fv = vEl.GetString() ?? "";
                    if (wr.TryGetProperty("timestamp", out var tsEl) && tsEl.TryGetInt64(out var t)) ts = t;
                }
                lock (map)
                {
                    if (map.TryGetValue(hash, out var existing))
                    {
                        if (string.IsNullOrEmpty(existing.FileVersion)) existing.FileVersion = fv;
                        return;
                    }
                    map[hash] = new RobloxVersionInfo
                    {
                        Hash = hash, FileVersion = fv, Date = FormatFriendlyDate(dateStr, ts),
                        Timestamp = ts, Tag = tag, Source = source
                    };
                }
                return;
            }
            catch { }
        }
    }

    private static string FormatFriendlyDate(string raw, long ts)
    {
        if (ts > 1000000000) return DateTimeOffset.FromUnixTimeSeconds(ts).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        return string.IsNullOrWhiteSpace(raw) ? "Recent" : raw;
    }

    // Ping all Roblox CDN mirrors to pick fastest
    public async Task<List<object>> BenchmarkMirrorsAsync()
    {
        var results = new List<object>();
        foreach (var m in CdnMirrors)
        {
            var sw = Stopwatch.StartNew();
            var ok = false;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Head, $"{m}/version");
                using var resp = await _http.SendAsync(req);
                ok = resp.IsSuccessStatusCode;
            }
            catch { }
            sw.Stop();
            results.Add(new { url = m, latencyMs = ok ? (int)sw.ElapsedMilliseconds : -1, ok });
        }
        return results;
    }

    // Fetch game name, creator, playing count, 256x256 icon & 768x432 banner by PlaceId
    public async Task<(long universeId, string name, string creator, int playing, string iconUrl, string bannerUrl)> GetGameDetailsWithBannerAsync(long placeId)
    {
        try
        {
            var uniJson = await _http.GetStringAsync($"https://apis.roblox.com/universes/v1/places/{placeId}/universe");
            using var uniDoc = JsonDocument.Parse(uniJson);
            if (!uniDoc.RootElement.TryGetProperty("universeId", out var uidEl) || uidEl.ValueKind != JsonValueKind.Number)
                return (0, $"Place {placeId}", "", 0, "", "");
            var uid = uidEl.GetInt64();

            var tGames = SafeGetStringAsync($"https://games.roblox.com/v1/games?universeIds={uid}");
            var tIcon = SafeGetStringAsync($"https://thumbnails.roblox.com/v1/games/icons?universeIds={uid}&returnPolicy=PlaceHolder&size=256x256&format=Png&isCircular=false");
            var tBanner = SafeGetStringAsync($"https://thumbnails.roblox.com/v1/games/multiget/thumbnails?universeIds={uid}&countPerUniverse=1&defaults=true&size=768x432&format=Png&isCircular=false");
            await Task.WhenAll(tGames, tIcon, tBanner);

            string name = $"Place {placeId}", creator = "", icon = "", banner = "";
            int playing = 0;

            if (!string.IsNullOrEmpty(tGames.Result))
            {
                using var gDoc = JsonDocument.Parse(tGames.Result);
                if (gDoc.RootElement.TryGetProperty("data", out var data) && data.GetArrayLength() > 0)
                {
                    var g = data[0];
                    name = g.TryGetProperty("name", out var n) ? n.GetString() ?? name : name;
                    playing = g.TryGetProperty("playing", out var p) ? p.GetInt32() : 0;
                    if (g.TryGetProperty("creator", out var c) && c.TryGetProperty("name", out var cn))
                        creator = cn.GetString() ?? "";
                }
            }
            if (!string.IsNullOrEmpty(tIcon.Result))
            {
                using var thDoc = JsonDocument.Parse(tIcon.Result);
                if (thDoc.RootElement.TryGetProperty("data", out var tdata) && tdata.GetArrayLength() > 0)
                    icon = tdata[0].TryGetProperty("imageUrl", out var iu) ? iu.GetString() ?? "" : "";
            }
            if (!string.IsNullOrEmpty(tBanner.Result))
            {
                using var bDoc = JsonDocument.Parse(tBanner.Result);
                if (bDoc.RootElement.TryGetProperty("data", out var bdata) && bdata.GetArrayLength() > 0
                    && bdata[0].TryGetProperty("thumbnails", out var thumbs) && thumbs.GetArrayLength() > 0)
                    banner = thumbs[0].TryGetProperty("imageUrl", out var bu) ? bu.GetString() ?? "" : "";
            }

            return (uid, name, creator, playing, icon, banner);
        }
        catch { return (0, $"Place {placeId}", "", 0, "", ""); }
    }

    private async Task<string> SafeGetStringAsync(string url)
    {
        try { return await _http.GetStringAsync(url); } catch { return ""; }
    }

    public async Task<(long universeId, string name, string creator, int playing, string thumb)> GetGameDetailsAsync(long placeId)
    {
        var (uid, name, creator, playing, icon, _) = await GetGameDetailsWithBannerAsync(placeId);
        return (uid, name, creator, playing, icon);
    }

    // Fetch live public servers for a PlaceId
    public async Task<List<object>> GetPublicServersAsync(long placeId, string sortOrder = "Asc", int limit = 25)
    {
        var list = new List<object>();
        try
        {
            var url = $"https://games.roblox.com/v1/games/{placeId}/servers/Public?sortOrder={sortOrder}&limit={limit}&excludeFullGames=true";
            var json = await _http.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("data", out var data)) return list;
            foreach (var s in data.EnumerateArray())
            {
                list.Add(new
                {
                    id = s.TryGetProperty("id", out var id) ? id.GetString() : "",
                    playing = s.TryGetProperty("playing", out var pl) ? pl.GetInt32() : 0,
                    maxPlayers = s.TryGetProperty("maxPlayers", out var mp) ? mp.GetInt32() : 0,
                    fps = s.TryGetProperty("fps", out var f) ? Math.Round(f.GetDouble(), 1) : 0,
                    ping = s.TryGetProperty("ping", out var pg) ? pg.GetInt32() : 0
                });
            }
        }
        catch (Exception ex) { _log.Warn("Servers", $"Public servers fetch failed: {ex.Message}"); }
        return list;
    }

    // Geolocate Roblox server IP + measure ICMP ping
    public async Task<int> MeasurePingMsAsync(string ip)
    {
        if (string.IsNullOrWhiteSpace(ip)) return -1;
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(ip, 1200);
            if (reply.Status == IPStatus.Success && reply.RoundtripTime >= 0) return (int)reply.RoundtripTime;
        }
        catch { }

        // Fallback: TCP connect timing when ICMP is blocked by VPN/firewall
        foreach (var port in new[] { 443, 80 })
        {
            try
            {
                using var tcp = new System.Net.Sockets.TcpClient();
                var sw = System.Diagnostics.Stopwatch.StartNew();
                using var cts = new CancellationTokenSource(1200);
                await tcp.ConnectAsync(ip, port, cts.Token);
                sw.Stop();
                if (sw.ElapsedMilliseconds > 0) return (int)sw.ElapsedMilliseconds;
            }
            catch { }
        }
        return -1;
    }

    public async Task<(string city, string country, string isp, int pingMs)> LookupServerGeoAsync(string ip)
    {
        string city = "Unknown", country = "", isp = "";
        int pingMs = await MeasurePingMsAsync(ip);

        try
        {
            var json = await _http.GetStringAsync($"http://ip-api.com/json/{ip}?fields=status,country,city,regionName,isp");
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("status", out var st) && st.GetString() == "success")
            {
                city = doc.RootElement.TryGetProperty("city", out var c) ? c.GetString() ?? "" : "";
                country = doc.RootElement.TryGetProperty("country", out var co) ? co.GetString() ?? "" : "";
                isp = doc.RootElement.TryGetProperty("isp", out var i) ? i.GetString() ?? "" : "";
            }
        }
        catch { }
        return (city, country, isp, pingMs);
    }

    // Live Roblox game search via omni-search + batch thumbnails
    public async Task<List<object>> SearchGamesAsync(string query)
    {
        var results = new List<(long uid, long pid, string name, string creator, int playing)>();
        if (string.IsNullOrWhiteSpace(query)) return new();
        try
        {
            var url = $"https://apis.roblox.com/search-api/omni-search?searchQuery={Uri.EscapeDataString(query.Trim())}&sessionId={Guid.NewGuid()}";
            var json = await _http.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("searchResults", out var sr))
            {
                foreach (var group in sr.EnumerateArray())
                {
                    if (!group.TryGetProperty("contents", out var contents)) continue;
                    foreach (var g in contents.EnumerateArray())
                    {
                        if (!g.TryGetProperty("rootPlaceId", out var pidEl) || !pidEl.TryGetInt64(out var pid)) continue;
                        var uid = g.TryGetProperty("universeId", out var uidEl) && uidEl.TryGetInt64(out var u) ? u : 0;
                        var name = g.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "" : "";
                        var creator = g.TryGetProperty("creatorName", out var cEl) ? cEl.GetString() ?? "" : "";
                        var playing = g.TryGetProperty("playerCount", out var pEl) && pEl.TryGetInt32(out var pl) ? pl : 0;
                        results.Add((uid, pid, name, creator, playing));
                        if (results.Count >= 12) break;
                    }
                    if (results.Count >= 12) break;
                }
            }
        }
        catch (Exception ex) { _log.Warn("Search", $"Game search failed: {ex.Message}"); }

        var thumbs = new Dictionary<long, string>();
        var uids = results.Where(r => r.uid > 0).Select(r => r.uid).Distinct().ToList();
        if (uids.Count > 0)
        {
            try
            {
                var tj = await _http.GetStringAsync($"https://thumbnails.roblox.com/v1/games/icons?universeIds={string.Join(",", uids)}&returnPolicy=PlaceHolder&size=150x150&format=Png&isCircular=false");
                using var tdoc = JsonDocument.Parse(tj);
                if (tdoc.RootElement.TryGetProperty("data", out var td))
                    foreach (var it in td.EnumerateArray())
                        if (it.TryGetProperty("targetId", out var tid) && tid.TryGetInt64(out var id) && it.TryGetProperty("imageUrl", out var iu))
                            thumbs[id] = iu.GetString() ?? "";
            }
            catch { }
        }

        return results.Select(r => (object)new
        {
            placeId = r.pid,
            universeId = r.uid,
            name = r.name,
            creator = r.creator,
            playing = r.playing,
            thumbnailUrl = thumbs.TryGetValue(r.uid, out var img) ? img : ""
        }).ToList();
    }

    // Check real-time health of core Roblox services
    public async Task<object> CheckRobloxHealthAsync()
    {
        var endpoints = new[]
        {
            ("ClientSettings", "https://clientsettings.roblox.com/v2/client-version/WindowsPlayer"),
            ("Games API", "https://apis.roblox.com/universes/v1/places/2753915549/universe"),
            ("Setup CDN", "https://setup.rbxcdn.com/version")
        };
        var tasks = endpoints.Select(async ep =>
        {
            var sw = Stopwatch.StartNew();
            var ok = false;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, ep.Item2);
                using var resp = await _http.SendAsync(req);
                ok = resp.IsSuccessStatusCode;
            }
            catch { }
            sw.Stop();
            return new { name = ep.Item1, ok, ms = ok ? (int)sw.ElapsedMilliseconds : -1 };
        });
        var checks = await Task.WhenAll(tasks);
        var up = checks.Count(c => c.ok);
        return new
        {
            overall = up == checks.Length ? "online" : up > 0 ? "degraded" : "offline",
            avgMs = checks.Where(c => c.ok).Select(c => c.ms).DefaultIfEmpty(-1).Average(),
            checks
        };
    }

    // Parallel TCP:443 latency radar across real regional AWS datacenters (works even with ICMP blocked)
    public async Task<List<object>> PingRegionsAsync()
    {
        var targets = new[]
        {
            ("Frankfurt, DE", "EU Central", "dynamodb.eu-central-1.amazonaws.com"),
            ("Dublin, IE", "EU West", "dynamodb.eu-west-1.amazonaws.com"),
            ("London, UK", "EU West-2", "dynamodb.eu-west-2.amazonaws.com"),
            ("Stockholm, SE", "EU North", "dynamodb.eu-north-1.amazonaws.com"),
            ("Virginia, US-E", "US East-1", "dynamodb.us-east-1.amazonaws.com"),
            ("Ohio, US-E", "US East-2", "dynamodb.us-east-2.amazonaws.com"),
            ("California, US-W", "US West-1", "dynamodb.us-west-1.amazonaws.com"),
            ("Singapore, SG", "Asia SE", "dynamodb.ap-southeast-1.amazonaws.com"),
            ("Tokyo, JP", "Asia NE", "dynamodb.ap-northeast-1.amazonaws.com")
        };
        var tasks = targets.Select(async t =>
        {
            int best = -1;
            for (int i = 0; i < 2; i++)
            {
                try
                {
                    using var tcp = new System.Net.Sockets.TcpClient();
                    using var cts = new CancellationTokenSource(1800);
                    var sw = Stopwatch.StartNew();
                    await tcp.ConnectAsync(t.Item3, 443, cts.Token);
                    sw.Stop();
                    var ms = (int)Math.Max(1, sw.ElapsedMilliseconds);
                    if (best < 0 || ms < best) best = ms;
                }
                catch { }
            }
            return (object)new { city = t.Item1, region = t.Item2, pingMs = best };
        });
        var res = (await Task.WhenAll(tasks)).ToList();
        return res.OrderBy(x => { var p = (int)x.GetType().GetProperty("pingMs")!.GetValue(x)!; return p < 0 ? 9999 : p; }).ToList();
    }
}
