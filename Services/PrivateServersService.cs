using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AetherStrap.Services;

public sealed class PrivateServerGame
{
    public long PlaceId { get; set; }
    public string Name { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public string ThumbnailUrl { get; set; } = "";
    public int ServerCount { get; set; }
    public string PageUrl => $"https://rbxservers.xyz/games/{PlaceId}";
}

public sealed class PrivateServerEntry
{
    public string Uuid { get; set; } = "";
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
}

public sealed class PrivateServersService
{
    private const string ApiBase = "https://api.rbxservers.xyz";
    private const string SiteBase = "https://rbxservers.xyz";
    private const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
    private static readonly Regex ItemListRx = new(
        @"<script[^>]*type=[""']application/ld\+json[""'][^>]*>([\s\S]*?)</script>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex ServerUuidRx = new(
        @"/servers/([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly LogService _log;
    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<int, (DateTime at, List<PrivateServerGame> games, bool hasNext)> _listCache = new();
    private readonly ConcurrentDictionary<long, (DateTime at, PrivateServerGame? game, List<PrivateServerEntry> servers)> _gameCache = new();

    public PrivateServersService(LogService log)
    {
        _log = log;
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            AllowAutoRedirect = true,
            ConnectTimeout = TimeSpan.FromSeconds(8),
            MaxConnectionsPerServer = 6
        };
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    public async Task<object> GetGamesAsync(int page = 1, bool force = false)
    {
        page = Math.Max(1, page);
        if (!force && _listCache.TryGetValue(page, out var c) && (DateTime.UtcNow - c.at).TotalMinutes < 5)
            return new { ok = true, page, hasNext = c.hasNext, games = c.games };

        try
        {
            var json = await _http.GetStringAsync($"{ApiBase}/games/v1/list?page={page}");
            using var doc = JsonDocument.Parse(json);
            var games = ParseGamesArray(doc.RootElement);
            var hasNext = doc.RootElement.TryGetProperty("has_next_page", out var hn) && hn.ValueKind == JsonValueKind.True;
            _listCache[page] = (DateTime.UtcNow, games, hasNext);
            return new { ok = true, page, hasNext, games };
        }
        catch (Exception ex)
        {
            _log.Warn("PrivateServers", $"list page {page} failed: {ex.Message}");
            return new { ok = false, page, hasNext = false, games = Array.Empty<object>(), error = ex.Message };
        }
    }

    public async Task<object> SearchGamesAsync(string query)
    {
        query = (query ?? "").Trim();
        if (string.IsNullOrEmpty(query)) return await GetGamesAsync(1, false);
        try
        {
            var json = await _http.GetStringAsync($"{ApiBase}/games/v1/search?query={Uri.EscapeDataString(query)}");
            using var doc = JsonDocument.Parse(json);
            var games = ParseGamesArray(doc.RootElement);
            return new { ok = true, query, games };
        }
        catch (Exception ex)
        {
            _log.Warn("PrivateServers", $"search '{query}' failed: {ex.Message}");
            return new { ok = false, query, games = Array.Empty<object>(), error = ex.Message };
        }
    }

    public async Task<object> GetGameServersAsync(long placeId, bool force = false)
    {
        if (placeId <= 0) return new { ok = false, error = "Invalid placeId" };
        if (!force && _gameCache.TryGetValue(placeId, out var c) && (DateTime.UtcNow - c.at).TotalMinutes < 3)
            return new { ok = true, game = c.game, servers = c.servers, pageUrl = $"{SiteBase}/games/{placeId}" };

        var tPreview = FetchPreviewAsync(placeId);
        var tServers = FetchPublicServerEntriesAsync(placeId);
        await Task.WhenAll(tPreview, tServers);

        var game = tPreview.Result;
        var servers = tServers.Result;
        _gameCache[placeId] = (DateTime.UtcNow, game, servers);
        return new { ok = true, game, servers, pageUrl = $"{SiteBase}/games/{placeId}" };
    }

    private async Task<PrivateServerGame?> FetchPreviewAsync(long placeId)
    {
        try
        {
            var json = await _http.GetStringAsync($"{ApiBase}/games/v1/preview/{placeId}");
            using var doc = JsonDocument.Parse(json);
            return ParseGameObject(doc.RootElement);
        }
        catch { return null; }
    }

    // Reads only public JSON-LD server list markup (no anti-bot/link challenge bypass)
    private async Task<List<PrivateServerEntry>> FetchPublicServerEntriesAsync(long placeId)
    {
        var list = new List<PrivateServerEntry>();
        try
        {
            var html = await _http.GetStringAsync($"{SiteBase}/games/{placeId}");
            foreach (Match m in ItemListRx.Matches(html))
            {
                try
                {
                    using var doc = JsonDocument.Parse(m.Groups[1].Value.Trim());
                    if (!TryFindItemList(doc.RootElement, out var items)) continue;
                    foreach (var el in items.EnumerateArray())
                    {
                        var url = el.TryGetProperty("url", out var uEl) ? uEl.GetString() ?? "" : "";
                        var name = el.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "" : "";
                        var sm = ServerUuidRx.Match(url);
                        if (!sm.Success) continue;
                        var uuid = sm.Groups[1].Value;
                        if (list.Any(x => x.Uuid == uuid)) continue;
                        list.Add(new PrivateServerEntry
                        {
                            Uuid = uuid,
                            Name = string.IsNullOrWhiteSpace(name) ? "Приватный сервер" : name,
                            Url = $"{SiteBase}/servers/{uuid}"
                        });
                    }
                    if (list.Count > 0) break;
                }
                catch { }
            }
        }
        catch (Exception ex) { _log.Warn("PrivateServers", $"game page {placeId} failed: {ex.Message}"); }
        return list;
    }

    private static bool TryFindItemList(JsonElement el, out JsonElement items)
    {
        if (el.ValueKind == JsonValueKind.Object)
        {
            if (el.TryGetProperty("itemListElement", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                items = arr;
                return true;
            }
            if (el.TryGetProperty("mainEntity", out var me) && TryFindItemList(me, out items))
                return true;
            if (el.TryGetProperty("@graph", out var gr) && gr.ValueKind == JsonValueKind.Array)
                foreach (var g in gr.EnumerateArray())
                    if (TryFindItemList(g, out items)) return true;
        }
        items = default;
        return false;
    }

    private static List<PrivateServerGame> ParseGamesArray(JsonElement root)
    {
        var list = new List<PrivateServerGame>();
        if (!root.TryGetProperty("games", out var arr) || arr.ValueKind != JsonValueKind.Array) return list;
        foreach (var el in arr.EnumerateArray())
        {
            var g = ParseGameObject(el);
            if (g != null && g.PlaceId > 0) list.Add(g);
        }
        return list;
    }

    private static PrivateServerGame? ParseGameObject(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        if (!el.TryGetProperty("place_id", out var pidEl) || !pidEl.TryGetInt64(out var pid) || pid <= 0) return null;
        var loc = el.TryGetProperty("localized_name", out var lEl) && lEl.ValueKind == JsonValueKind.String ? lEl.GetString() : null;
        var raw = el.TryGetProperty("place_name", out var nEl) ? nEl.GetString() ?? "" : "";
        return new PrivateServerGame
        {
            PlaceId = pid,
            Name = !string.IsNullOrWhiteSpace(loc) ? loc! : (string.IsNullOrWhiteSpace(raw) ? $"Place {pid}" : raw),
            IconUrl = el.TryGetProperty("place_icon_content_url", out var iEl) ? iEl.GetString() ?? "" : "",
            ThumbnailUrl = el.TryGetProperty("place_thumbnail_content_url", out var tEl) ? tEl.GetString() ?? "" : "",
            ServerCount = el.TryGetProperty("server_count", out var sEl) && sEl.TryGetInt32(out var sc) ? sc : 0
        };
    }
}
