using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using AetherStrap.Models;

namespace AetherStrap.Services;

public sealed class SessionMonitorService : IDisposable
{
    private readonly ConfigService _cfg;
    private readonly RobloxApiService _api;
    private readonly OptimizerService _opt;
    private readonly DiscordRpcService _rpc;
    private readonly LogService _log;
    private readonly CancellationTokenSource _cts = new();

    private string _watchedLogFile = "";
    private long _logReadOffset;
    private readonly HashSet<int> _tweakedPids = new();
    private readonly List<int> _sessionPingSamples = new();
    private readonly List<long> _sessionRamSamples = new();
    private readonly List<int> _sessionCpuSamples = new();
    private DateTime _lastCpuTime = DateTime.UtcNow;
    private long _lastSysIdle, _lastSysKernel, _lastSysUser;
    private bool _wasRunning;
    private DateTime _lastRpcRefresh = DateTime.MinValue;
    private readonly List<Process> _hookedProcs = new();

    private static readonly Regex JoinRx = new(
        @"Joining game '([0-9a-f\-]+)' place (\d+)(?:\s+at\s+([0-9\.]+))?", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex JoinAltRx = new(
        @"GameJoinUtil.*placeId[=:\s]+(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex UdmuxRx = new(
        @"UDMUX Address = ([0-9\.]+), Port = (\d+)", RegexOptions.Compiled);
    private static readonly Regex LeaveRx = new(
        @"(?:leaveGame|RequestShutdown|Disconnected\b|Connection lost|disconnecting from server|NetworkClient.*Disconnect|FLog::Network.*Disconnecting)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly object _ptLock = new();
    private long _activePlaceId;
    private long _activeUniverseId;
    private string _activeGameName = "";
    private string _activeCreator = "";
    private string _activeIconUrl = "";
    private string _activeBannerUrl = "";
    private string _activeJobId = "";
    private string _activeServerIp = "";
    private string _activeServerRegion = "";
    private long _activePlaceStartUnix;
    private long _activeLastSavedUnix;
    private int _activeCommittedSec;
    private bool _activeSessionCounted;

    public (long placeId, string gameName, int sessionSec, int uncommittedSec) GetActivePlaytimeSnapshot()
    {
        lock (_ptLock)
        {
            if (_activePlaceId <= 0 || _activePlaceStartUnix <= 0) return (0, "", 0, 0);
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var total = (int)Math.Max(0, now - _activePlaceStartUnix);
            var uncomm = (int)Math.Max(0, total - _activeCommittedSec);
            return (_activePlaceId, _activeGameName, total, uncomm);
        }
    }

    public LiveSessionState State { get; } = new();
    public volatile bool IsUiVisible = true;
    public event Action<LiveSessionState>? OnSessionChanged;
    public event Action<bool>? OnRobloxRunningChanged;
    public event Action<object>? OnTelemetryTick;
    public event Action<LiveSessionState>? OnServerJoinedToast;
    public event Action<(bool running, int cpuPct, long rbxRamMb, int pingMs, string region, string gameName, long sessionSec)>? OnOverlayTick;
    public event Action<(long placeId, string jobId)>? OnAutoRejoinRequested;
    public event Action<(long placeId, string jobId, int pingMs, string gameName)>? OnHighPingDetected;
    private string _lastPingAlertJob = "";
    private DateTime _lastPingRefresh = DateTime.MinValue;
    private DateTime _lastAntiAfk = DateTime.UtcNow;
    private DateTime _lastAutoRamClean = DateTime.MinValue;
    private DateTime _lastMultiBalance = DateTime.MinValue;

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    public SessionMonitorService(ConfigService cfg, RobloxApiService api, OptimizerService opt, DiscordRpcService rpc, LogService log)
    {
        _cfg = cfg;
        _api = api;
        _opt = opt;
        _rpc = rpc;
        _log = log;
        GetSystemTimes(out _lastSysIdle, out _lastSysKernel, out _lastSysUser);
    }

    public void TrackHookProcess(Process p) { lock (_hookedProcs) _hookedProcs.Add(p); }

    public void Start() => _ = Task.Run(MonitorLoopAsync);

    private async Task MonitorLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                await TickAsync();
            }
            catch { }
            try { await Task.Delay(IsUiVisible ? 1500 : 3500, _cts.Token); } catch { break; }
        }
    }

    private async Task TickAsync()
    {
        var procs = Process.GetProcessesByName("RobloxPlayerBeta");
        var running = procs.Length > 0;
        long rbxRamMb = 0;
        int rbxThreads = 0, rbxHandles = 0, mainPid = 0;
        var hasNewPid = false;

        foreach (var p in procs)
        {
            try
            {
                if (mainPid == 0) mainPid = p.Id;
                rbxRamMb += p.WorkingSet64 / 1048576;
                rbxThreads += p.Threads.Count;
                rbxHandles += p.HandleCount;
                if (_tweakedPids.Add(p.Id)) hasNewPid = true;
            }
            catch { }
            finally { p.Dispose(); }
        }

        State.IsRunning = running;
        State.InstanceCount = procs.Length;
        State.MainPid = mainPid;
        State.ActiveVersion = _cfg.Config.Version.ActiveVersionHash;
        State.TimerResActive = _opt.IsTimerResolutionActive;
        State.DiscordConnected = _rpc.IsConnected;

        if (running && !_wasRunning)
        {
            _log.Info("Monitor", $"Roblox process started (PID {mainPid})");
            _lastRpcRefresh = DateTime.MinValue;
            OnRobloxRunningChanged?.Invoke(true);
        }
        if (hasNewPid && _cfg.Config.Optimizer.Enabled)
            _opt.ApplyLiveProcessTweaks();

        if (running && _cfg.Config.Integrations.ActivityTracking)
            await PollRobloxLogsAsync();

        if (running && _cfg.Config.Integrations.DiscordRpcEnabled && (DateTime.UtcNow - _lastRpcRefresh).TotalSeconds >= 12)
        {
            _lastRpcRefresh = DateTime.UtcNow;
            _rpc.UpdateActivity(State);
            State.DiscordConnected = _rpc.IsConnected;
        }

        // Note: Playtime & History persistence is unified in AccountService (supports multi-account & private servers)
        if (!running && _wasRunning)
        {
            var lastPid = State.PlaceId;
            var lastJob = State.JobId;
            FinalizeActivePlaceSession();
            _tweakedPids.Clear();
            _opt.RestoreSessionTweaks();
            _rpc.ClearActivity();
            CloseAutoCloseHooks();
            ResetSessionFields();
            _log.Info("Monitor", "Roblox session ended — tweaks & hooks cleaned up");
            OnRobloxRunningChanged?.Invoke(false);
            OnSessionChanged?.Invoke(State);
            if (_cfg.Config.Integrations.AutoRejoinEnabled && lastPid > 0)
                OnAutoRejoinRequested?.Invoke((lastPid, lastJob));
        }

        _wasRunning = running;

        // Keep server ping live every 8 seconds while in-game
        if (running && !string.IsNullOrEmpty(State.ServerIp) && (DateTime.UtcNow - _lastPingRefresh).TotalSeconds >= 8)
        {
            _lastPingRefresh = DateTime.UtcNow;
            var fresh = await _api.MeasurePingMsAsync(State.ServerIp);
            if (fresh > 0)
            {
                State.ServerPingMs = fresh;
                _sessionPingSamples.Add(fresh);
            }
            if (_cfg.Config.Integrations.AutoBestPingSuggest
                && State.PlaceId > 0
                && State.ServerPingMs >= Math.Max(40, _cfg.Config.Integrations.MaxAcceptablePingMs)
                && State.JobId != _lastPingAlertJob)
            {
                _lastPingAlertJob = State.JobId;
                OnHighPingDetected?.Invoke((State.PlaceId, State.JobId, State.ServerPingMs, State.GameName));
            }
        }

        // Safe Anti-AFK pulse every 14 minutes while Roblox is active
        if (running && _cfg.Config.Integrations.AntiAfkEnabled && (DateTime.UtcNow - _lastAntiAfk).TotalMinutes >= 14)
        {
            _lastAntiAfk = DateTime.UtcNow;
            foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta"))
            {
                try { if (p.MainWindowHandle != IntPtr.Zero) PostMessage(p.MainWindowHandle, 0x0200, IntPtr.Zero, IntPtr.Zero); } catch { }
                finally { p.Dispose(); }
            }
        }

        var needOverlay = _cfg.Config.Overlay.Enabled && (running || _cfg.Config.Overlay.AlwaysShowPreview);
        if (!IsUiVisible && !needOverlay && !running) return;

        var (sysCpu, ramUsedPct, ramUsedMb, ramTotalMb) = SampleSystemMetrics();
        if (running)
        {
            if (rbxRamMb > 0) _sessionRamSamples.Add(rbxRamMb);
            _sessionCpuSamples.Add(sysCpu);

            var opt = _cfg.Config.Optimizer;
            if (opt.Enabled && procs.Length >= 2 && opt.MultiRobloxAntiLagEnabled && (DateTime.UtcNow - _lastMultiBalance).TotalSeconds >= 3)
            {
                _lastMultiBalance = DateTime.UtcNow;
                _opt.BalanceMultiRobloxPriorities();
            }
            if (opt.Enabled && opt.AutoRamCleanEnabled)
            {
                var interval = Math.Clamp(opt.AutoRamCleanIntervalSec, 20, 600);
                if ((DateTime.UtcNow - _lastAutoRamClean).TotalSeconds >= interval
                    && (opt.AutoRamCleanThresholdPct <= 0 || ramUsedPct >= opt.AutoRamCleanThresholdPct))
                {
                    _lastAutoRamClean = DateTime.UtcNow;
                    _opt.TrimRobloxMemoryNow(skipForeground: opt.SkipFocusedRamTrim);
                }
            }
        }
        if (!IsUiVisible && !needOverlay) return;
        var sesSec = running && State.SessionStartUnix > 0 ? DateTimeOffset.UtcNow.ToUnixTimeSeconds() - State.SessionStartUnix : 0;

        if (needOverlay)
        {
            var reg = string.IsNullOrWhiteSpace(State.ServerCity) ? "" : $"{State.ServerCity}, {State.ServerCountry}";
            OnOverlayTick?.Invoke((running, sysCpu, rbxRamMb, State.ServerPingMs, reg, State.GameName, sesSec));
        }

        if (!IsUiVisible) return;

        OnTelemetryTick?.Invoke(new
        {
            sysCpu,
            ramUsedPct,
            ramUsedMb,
            ramTotalMb,
            rbxRamMb,
            rbxThreads,
            rbxHandles,
            instanceCount = procs.Length,
            isRunning = running,
            sessionSec = sesSec,
            pingMs = State.ServerPingMs,
            timerResActive = State.TimerResActive,
            boostActive = _opt.IsGameModeBoostActive,
            discordConnected = State.DiscordConnected
        });
    }

    private async Task PollRobloxLogsAsync()
    {
        if (!Directory.Exists(AppPaths.RobloxLogsDir)) return;
        var latest = Directory.EnumerateFiles(AppPaths.RobloxLogsDir, "*.log")
            .Where(f => !f.Contains("CrashHandler", StringComparison.OrdinalIgnoreCase))
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .FirstOrDefault();
        if (latest == null) return;

        if (!latest.FullName.Equals(_watchedLogFile, StringComparison.OrdinalIgnoreCase))
        {
            _watchedLogFile = latest.FullName;
            _logReadOffset = 0;
        }

        try
        {
            using var fs = new FileStream(_watchedLogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length <= _logReadOffset) return;
            fs.Seek(_logReadOffset, SeekOrigin.Begin);
            using var sr = new StreamReader(fs);
            var chunk = await sr.ReadToEndAsync();
            _logReadOffset = fs.Position;

            bool joinedNew = false;
            bool leftPlace = false;
            foreach (var line in chunk.Split('\n'))
            {
                var jm = JoinRx.Match(line);
                if (jm.Success)
                {
                    var newJob = jm.Groups[1].Value;
                    if (long.TryParse(jm.Groups[2].Value, out var pid) && pid > 0)
                    {
                        var newIp = jm.Groups.Count > 3 ? jm.Groups[3].Value : "";
                        // Teleport or new game: finalize previous game session immediately
                        bool hadPrev;
                        lock (_ptLock) hadPrev = _activePlaceId > 0 && (_activePlaceId != pid || _activeJobId != newJob);
                        if (hadPrev) FinalizeActivePlaceSession();

                        var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                        lock (_ptLock)
                        {
                            if (_activePlaceId != pid || _activePlaceStartUnix <= 0)
                            {
                                _activePlaceId = pid;
                                _activeUniverseId = 0;
                                _activeGameName = "";
                                _activeCreator = "";
                                _activeIconUrl = "";
                                _activeBannerUrl = "";
                                _activePlaceStartUnix = nowUnix;
                                _activeLastSavedUnix = nowUnix;
                                _activeCommittedSec = 0;
                                _activeSessionCounted = false;
                            }
                            _activeJobId = newJob;
                            _activeServerIp = newIp;
                            _activeServerRegion = "";
                        }
                        State.PlaceId = pid;
                        State.JobId = newJob;
                        State.ServerIp = newIp;
                        State.SessionStartUnix = nowUnix;
                        joinedNew = true;
                        leftPlace = false;
                    }
                    continue;
                }
                var jam = JoinAltRx.Match(line);
                if (jam.Success && long.TryParse(jam.Groups[1].Value, out var altPid) && altPid > 0 && State.PlaceId != altPid)
                {
                    var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    State.PlaceId = altPid;
                    State.SessionStartUnix = nowUnix;
                    joinedNew = true;
                    leftPlace = false;
                    continue;
                }
                var um = UdmuxRx.Match(line);
                if (um.Success)
                {
                    State.ServerIp = um.Groups[1].Value;
                    lock (_ptLock) _activeServerIp = State.ServerIp;
                    int.TryParse(um.Groups[2].Value, out var port);
                    State.ServerPort = port;
                    joinedNew = true;
                    continue;
                }
                if (LeaveRx.IsMatch(line))
                {
                    bool wasInPlace;
                    lock (_ptLock) wasInPlace = _activePlaceId > 0;
                    if (wasInPlace)
                    {
                        FinalizeActivePlaceSession();
                        ResetSessionFields();
                        leftPlace = true;
                        joinedNew = false;
                    }
                }
            }

            if (leftPlace)
            {
                _rpc.ClearActivity();
                OnSessionChanged?.Invoke(State);
            }

            if (joinedNew && State.PlaceId > 0)
            {
                var curPid = State.PlaceId;
                var (uid, name, creator, playing, icon, banner) = await _api.GetGameDetailsWithBannerAsync(curPid);
                if (State.PlaceId == curPid)
                {
                    State.UniverseId = uid; State.GameName = name; State.CreatorName = creator;
                    State.PlayingCount = playing; State.ThumbnailUrl = icon;
                }
                if (!string.IsNullOrEmpty(State.ServerIp))
                {
                    var (city, country, isp, ping) = await _api.LookupServerGeoAsync(State.ServerIp);
                    State.ServerCity = city; State.ServerCountry = country; State.ServerIsp = isp; State.ServerPingMs = ping;
                }
                var reg = string.IsNullOrWhiteSpace(State.ServerCity) ? "" : $"{State.ServerCity}, {State.ServerCountry}";
                lock (_ptLock)
                {
                    if (_activePlaceId == curPid)
                    {
                        _activeUniverseId = uid;
                        if (!string.IsNullOrWhiteSpace(name) && !name.Equals("Roblox", StringComparison.OrdinalIgnoreCase)) _activeGameName = name;
                        _activeCreator = creator;
                        _activeIconUrl = icon;
                        _activeBannerUrl = banner;
                        _activeServerRegion = reg;
                    }
                }
                // Update cached metadata in Playtime if already present
                if (_cfg.Config.Playtime.TryGetValue(curPid, out var existingStat))
                {
                    if (uid > 0) existingStat.UniverseId = uid;
                    if (!string.IsNullOrWhiteSpace(name) && !name.Equals("Roblox", StringComparison.OrdinalIgnoreCase)) existingStat.Name = name;
                    if (!string.IsNullOrWhiteSpace(creator)) existingStat.Creator = creator;
                    if (!string.IsNullOrWhiteSpace(icon)) existingStat.IconUrl = icon;
                    if (!string.IsNullOrWhiteSpace(banner)) existingStat.BannerUrl = banner;
                    _cfg.Save();
                }

                _log.Ok("Session", $"Joined {State.GameName} ({State.PlaceId}) @ {State.ServerCity}, {State.ServerCountry} ({State.ServerPingMs}ms)");
                _rpc.UpdateActivity(State);
                OnSessionChanged?.Invoke(State);
                if (_cfg.Config.Integrations.ServerJoinToast) OnServerJoinedToast?.Invoke(State);
                if (_cfg.Config.Integrations.AutoBestPingSuggest
                    && State.PlaceId > 0
                    && State.ServerPingMs >= Math.Max(40, _cfg.Config.Integrations.MaxAcceptablePingMs)
                    && State.JobId != _lastPingAlertJob)
                {
                    _lastPingAlertJob = State.JobId;
                    OnHighPingDetected?.Invoke((State.PlaceId, State.JobId, State.ServerPingMs, State.GameName));
                }
            }
        }
        catch { }
    }

    private void FlushActivePlaceDelta(long nowUnix, bool isFinal)
    {
        // Delegated to AccountService to prevent double counting across multi-account instances
        lock (_ptLock) { _activeLastSavedUnix = nowUnix; }
    }

    private void FinalizeActivePlaceSession()
    {
        lock (_ptLock)
        {
            _activePlaceId = 0; _activeUniverseId = 0; _activeGameName = ""; _activeCreator = "";
            _activeIconUrl = ""; _activeBannerUrl = ""; _activeJobId = ""; _activeServerIp = "";
            _activeServerRegion = ""; _activePlaceStartUnix = 0; _activeLastSavedUnix = 0;
            _activeCommittedSec = 0; _activeSessionCounted = false;
        }
        _sessionPingSamples.Clear();
        _sessionRamSamples.Clear();
        _sessionCpuSamples.Clear();
    }

    private void CloseAutoCloseHooks()
    {
        lock (_hookedProcs)
        {
            foreach (var p in _hookedProcs)
            {
                try { if (!p.HasExited) p.Kill(true); } catch { }
                finally { p.Dispose(); }
            }
            _hookedProcs.Clear();
        }
    }

    private void ResetSessionFields()
    {
        State.PlaceId = 0; State.UniverseId = 0; State.GameName = ""; State.CreatorName = "";
        State.ThumbnailUrl = ""; State.PlayingCount = 0; State.JobId = "";
        State.ServerIp = ""; State.ServerPort = 0; State.ServerCity = ""; State.ServerCountry = "";
        State.ServerIsp = ""; State.ServerPingMs = -1; State.SessionStartUnix = 0;
    }

    // Read tail lines of latest Roblox log for the Log Inspector tab
    public object ReadLatestRobloxLogs(string filter = "all", int maxLines = 180)
    {
        if (!Directory.Exists(AppPaths.RobloxLogsDir))
            return new { file = "", lines = Array.Empty<string>() };

        var latest = Directory.EnumerateFiles(AppPaths.RobloxLogsDir, "*.log")
            .Where(f => !f.Contains("CrashHandler", StringComparison.OrdinalIgnoreCase))
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .FirstOrDefault();
        if (latest == null) return new { file = "", lines = Array.Empty<string>() };

        var lines = new List<string>();
        try
        {
            using var fs = new FileStream(latest.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs);
            string? ln;
            while ((ln = sr.ReadLine()) != null)
            {
                if (filter == "error" && !ln.Contains("Error", StringComparison.OrdinalIgnoreCase) && !ln.Contains("Warning", StringComparison.OrdinalIgnoreCase)) continue;
                if (filter == "network" && !ln.Contains("UDMUX", StringComparison.OrdinalIgnoreCase) && !ln.Contains("Joining", StringComparison.OrdinalIgnoreCase) && !ln.Contains("Http", StringComparison.OrdinalIgnoreCase)) continue;
                if (filter == "fflag" && !ln.Contains("FFlag", StringComparison.OrdinalIgnoreCase) && !ln.Contains("ClientAppSettings", StringComparison.OrdinalIgnoreCase)) continue;
                lines.Add(ln);
            }
        }
        catch { }

        return new { file = latest.Name, lines = lines.TakeLast(maxLines).ToList() };
    }

    private (int cpuPct, int ramPct, long ramUsedMb, long ramTotalMb) SampleSystemMetrics()
    {
        int cpuPct = 0;
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            var dIdle = idle - _lastSysIdle;
            var dTot = (kernel - _lastSysKernel) + (user - _lastSysUser);
            if (dTot > 0) cpuPct = Math.Clamp((int)((dTot - dIdle) * 100 / dTot), 0, 100);
            _lastSysIdle = idle; _lastSysKernel = kernel; _lastSysUser = user;
        }
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        GlobalMemoryStatusEx(ref mem);
        var totMb = (long)(mem.ullTotalPhys / 1048576);
        var usedMb = (long)((mem.ullTotalPhys - mem.ullAvailPhys) / 1048576);
        return (cpuPct, (int)mem.dwMemoryLoad, usedMb, totMb);
    }

    public void Dispose()
    {
        FinalizeActivePlaceSession();
        _cts.Cancel();
        CloseAutoCloseHooks();
    }
}
