using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using AetherStrap.Models;

namespace AetherStrap.Services;

public sealed class DiscordRpcService : IDisposable
{
    private const string ClientId = "1005469189907173486";
    private readonly ConfigService _cfg;
    private readonly LogService _log;
    private NamedPipeClientStream? _pipe;
    private readonly object _lock = new();
    private long _fallbackStartUnix;
    public bool IsConnected => _pipe?.IsConnected == true;
    public string LastError { get; private set; } = "";

    public DiscordRpcService(ConfigService cfg, LogService log)
    {
        _cfg = cfg;
        _log = log;
    }

    public bool TryConnect()
    {
        lock (_lock)
        {
            if (IsConnected) return true;
            DisconnectInternal();
            for (var i = 0; i < 10; i++)
            {
                NamedPipeClientStream? p = null;
                try
                {
                    p = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut, PipeOptions.Asynchronous);
                    p.Connect(150);
                    var hs = JsonSerializer.Serialize(new { v = 1, client_id = ClientId });
                    if (!SendFrame(p, 0, hs)) { p.Dispose(); continue; }
                    var (op, body) = ReadFrame(p, 1000);
                    if (op == 1 && !string.IsNullOrEmpty(body) && body.Contains("READY", StringComparison.OrdinalIgnoreCase))
                    {
                        _pipe = p;
                        LastError = "";
                        _log.Ok("DiscordRPC", $"Connected via discord-ipc-{i}");
                        return true;
                    }
                    p.Dispose();
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    try { p?.Dispose(); } catch { }
                }
            }
            return false;
        }
    }

    public void UpdateActivity(LiveSessionState state)
    {
        var ic = _cfg.Config.Integrations;
        if (!ic.DiscordRpcEnabled) { ClearActivity(); return; }
        if (!state.IsRunning) { _fallbackStartUnix = 0; ClearActivity(); return; }
        if (!IsConnected && !TryConnect()) return;

        var inPlace = state.PlaceId > 0;
        var hasName = !string.IsNullOrWhiteSpace(state.GameName) && !state.GameName.Equals("Roblox", StringComparison.OrdinalIgnoreCase);

        var details = !string.IsNullOrWhiteSpace(ic.DiscordCustomDetails)
            ? ic.DiscordCustomDetails.Trim()
            : (ic.DiscordShowGame && hasName ? $"Playing {state.GameName}" : (inPlace ? "Playing Roblox" : "In Roblox Menu"));

        var regionPart = ic.DiscordShowServerRegion && !string.IsNullOrWhiteSpace(state.ServerCity)
            ? $"{state.ServerCity}, {state.ServerCountry}" + (state.ServerPingMs > 0 ? $" ({state.ServerPingMs}ms)" : "")
            : "Lumi Launcher";

        var stateLine = !string.IsNullOrWhiteSpace(ic.DiscordCustomState) ? ic.DiscordCustomState.Trim() : regionPart;
        if (details.Length > 128) details = details[..128];
        if (stateLine.Length > 128) stateLine = stateLine[..128];

        var startTs = state.SessionStartUnix > 0
            ? state.SessionStartUnix
            : (_fallbackStartUnix > 0 ? _fallbackStartUnix : (_fallbackStartUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds()));

        var largeImg = (!string.IsNullOrWhiteSpace(state.ThumbnailUrl) && state.ThumbnailUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            ? state.ThumbnailUrl
            : "roblox";

        var activity = new Dictionary<string, object>
        {
            ["details"] = details,
            ["state"] = stateLine,
            ["timestamps"] = new { start = startTs },
            ["assets"] = new { large_image = largeImg, large_text = hasName ? state.GameName : "Lumi Launcher" }
        };

        var buttons = new List<object>();
        if (ic.DiscordShowJoinButton && state.PlaceId > 0)
        {
            buttons.Add(new { label = "View Experience", url = $"https://www.roblox.com/games/{state.PlaceId}" });
            if (!string.IsNullOrWhiteSpace(state.JobId))
                buttons.Add(new { label = "Join Server", url = $"https://www.roblox.com/games/start?placeId={state.PlaceId}&gameInstanceId={state.JobId}" });
        }
        if (buttons.Count > 0) activity["buttons"] = buttons;

        var payload = new
        {
            cmd = "SET_ACTIVITY",
            args = new { pid = Environment.ProcessId, activity },
            nonce = Guid.NewGuid().ToString("N")
        };

        lock (_lock)
        {
            if (_pipe == null || !_pipe.IsConnected) return;
            try
            {
                if (!SendFrame(_pipe, 1, JsonSerializer.Serialize(payload)))
                {
                    DisconnectInternal();
                    return;
                }
                var (op, body) = ReadFrame(_pipe, 400);
                if (op == 2) { LastError = body; DisconnectInternal(); }
                else if (body.Contains("\"ERROR\"", StringComparison.OrdinalIgnoreCase))
                {
                    LastError = body;
                    _log.Error("DiscordRPC", $"Activity rejected: {body}");
                }
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                DisconnectInternal();
            }
        }
    }

    public void ClearActivity()
    {
        lock (_lock)
        {
            if (_pipe == null || !_pipe.IsConnected) return;
            try
            {
                var payload = new { cmd = "SET_ACTIVITY", args = new { pid = Environment.ProcessId }, nonce = Guid.NewGuid().ToString("N") };
                if (SendFrame(_pipe, 1, JsonSerializer.Serialize(payload)))
                    ReadFrame(_pipe, 300);
            }
            catch { DisconnectInternal(); }
        }
    }

    private static bool SendFrame(NamedPipeClientStream pipe, int opcode, string json)
    {
        if (!pipe.IsConnected) return false;
        var body = Encoding.UTF8.GetBytes(json);
        var buf = new byte[8 + body.Length];
        BitConverter.GetBytes(opcode).CopyTo(buf, 0);
        BitConverter.GetBytes(body.Length).CopyTo(buf, 4);
        body.CopyTo(buf, 8);
        pipe.Write(buf, 0, buf.Length);
        pipe.Flush();
        return true;
    }

    private static (int op, string body) ReadFrame(NamedPipeClientStream pipe, int timeoutMs)
    {
        try
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            var hdr = new byte[8];
            if (!ReadExactAsync(pipe, hdr, 8, cts.Token).GetAwaiter().GetResult()) return (-1, "");
            var op = BitConverter.ToInt32(hdr, 0);
            var len = BitConverter.ToInt32(hdr, 4);
            if (len <= 0 || len > 131072) return (op, "");
            var buf = new byte[len];
            if (!ReadExactAsync(pipe, buf, len, cts.Token).GetAwaiter().GetResult()) return (op, "");
            return (op, Encoding.UTF8.GetString(buf));
        }
        catch { return (-1, ""); }
    }

    private static async Task<bool> ReadExactAsync(Stream s, byte[] buf, int count, CancellationToken ct)
    {
        var off = 0;
        while (off < count)
        {
            var n = await s.ReadAsync(buf.AsMemory(off, count - off), ct);
            if (n <= 0) return false;
            off += n;
        }
        return true;
    }

    private void DisconnectInternal()
    {
        try { _pipe?.Dispose(); } catch { }
        _pipe = null;
    }

    public void Dispose()
    {
        ClearActivity();
        lock (_lock) DisconnectInternal();
    }
}
