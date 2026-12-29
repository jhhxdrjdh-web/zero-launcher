using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AetherStrap.Models;

namespace AetherStrap.Services;

public sealed class PlacePlayStat
{
    public string PlaceName { get; set; } = "";
    public long Seconds { get; set; }
    public string LastPlayed { get; set; } = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
}

public sealed class SavedAccount
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public long UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string AvatarUrl { get; set; } = "";
    public string EncryptedCookie { get; set; } = "";
    public string AddedAt { get; set; } = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
    public long TotalPlaySec { get; set; }
    public Dictionary<string, PlacePlayStat> PlaceStats { get; set; } = new();
    public string Group { get; set; } = "";
    public string Note { get; set; } = "";
    public string DefaultLink { get; set; } = "";
    public bool? CookieValid { get; set; }
}

public sealed class ActiveSessionSnapshot
{
    public int Pid { get; set; }
    public string AccountId { get; set; } = "";
    public long UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string AvatarUrl { get; set; } = "";
    public long PlaceId { get; set; }
    public string JobId { get; set; } = "";
    public string GameName { get; set; } = "Roblox";
    public string GameIconUrl { get; set; } = "";
    public string Status { get; set; } = "loading"; // ingame | loading | disconnected
    public long StartedUnix { get; set; }
    public long DurationSec { get; set; }
    public long RamBytes { get; set; }
}

public sealed class ActiveAccountRun
{
    public string AccountId { get; set; } = "";
    public long UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string AvatarUrl { get; set; } = "";
    public long PlaceId { get; set; }
    public long UniverseId { get; set; }
    public string JobId { get; set; } = "";
    public string PlaceKey { get; set; } = "";
    public string PlaceName { get; set; } = "Roblox";
    public string Creator { get; set; } = "";
    public string GameIconUrl { get; set; } = "";
    public string BannerUrl { get; set; } = "";
    public string Status { get; set; } = "loading";
    public long RamBytes { get; set; }
    public IntPtr Hwnd { get; set; }
    public string LastTitle { get; set; } = "";
    public string LogFile { get; set; } = "";
    public long LogOffset { get; set; }
    public long LogLastLength { get; set; }
    public DateTime LogLastWriteUtc { get; set; }
    public long StartedUnix { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    public long LastTickUnix { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    public long PlaceStartedUnix { get; set; }
    public long PlaceLastSavedUnix { get; set; }
    public int PlaceCommittedSec { get; set; }
    public bool PlaceSessionCounted { get; set; }
    public long DisconnectedSinceUnix { get; set; }

    public string GetAccountKey()
    {
        if (UserId > 0) return $"u:{UserId}";
        if (!string.IsNullOrEmpty(AccountId)) return $"a:{AccountId}";
        return "";
    }
}

public sealed class AccountService : IDisposable
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetWindowTextW(IntPtr hWnd, string lpString);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    private const int SW_MINIMIZE = 6;
    private const int SW_RESTORE = 9;
    private const int SW_SHOW = 5;
    private const int GWL_STYLE = -16;
    private const int WS_CAPTION = 0x00C00000;
    private const int WS_THICKFRAME = 0x00040000;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_FRAMECHANGED = 0x0020;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private static readonly IntPtr HWND_NOTOPMOST = new(-2);

    private static readonly Regex RxJoin = new(@"Joining game '([0-9a-f\-]+)' place (\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxJoinAlt = new(@"GameJoinUtil.*placeId[=:\s]+(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxUserId = new(@"userid[:=\s]+(\d{4,})", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxDisconnect = new(@"(Connection lost|Lost connection|Disconnect from|leaveGame|RequestShutdown|Disconnected from game|ErrorCode:\s*2\d\d|WebLogin HTTP error, statusCode:\s*403|WebLogin authentication is failed)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly ConfigService _cfg;
    private readonly RobloxApiService _api;
    private readonly LogService _log;
    private readonly string _filePath;
    private readonly HttpClient _http;
    private readonly object _lock = new();
    private readonly object _ptLock = new();
    private readonly ConcurrentDictionary<int, ActiveAccountRun> _activePids = new();
    private readonly ConcurrentDictionary<string, (string rawLink, long placeId, string jobId, long lastRelaunch)> _relaunchTargets = new();
    private readonly ConcurrentDictionary<int, bool> _userClosedPids = new();
    public event Func<string, string, long, string, Task>? AutoRelaunchRequested;
    private readonly ConcurrentDictionary<long, (long uid, string name, string creator, string icon, string banner)> _placeMetaCache = new();
    private readonly ConcurrentDictionary<long, (string disp, string user, string avatar)> _userMetaCache = new();
    private readonly CancellationTokenSource _cts = new();
    private DateTime _lastSave = DateTime.UtcNow;
    private List<SavedAccount> _accounts = new();

    public AccountService(ConfigService cfg, RobloxApiService api, LogService log)
    {
        _cfg = cfg;
        _api = api;
        _log = log;
        _filePath = Path.Combine(AppPaths.BaseDir, "accounts.json");
        _http = new HttpClient(new HttpClientHandler { UseCookies = false }) { Timeout = TimeSpan.FromSeconds(12) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Roblox/WinInet");
        Load();
        SyncAccountStatsToPlaytime();
        _ = Task.Run(TrackLoopAsync);
    }

    public void TrackLaunchedPid(int pid, string accountId, long placeId, string placeName)
    {
        if (pid <= 0) return;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var key = placeId > 0 ? placeId.ToString() : "lobby";
        var name = string.IsNullOrWhiteSpace(placeName) ? (placeId > 0 ? $"Place {placeId}" : "Roblox") : placeName;
        SavedAccount? acc = null;
        lock (_lock) { acc = _accounts.FirstOrDefault(a => a.Id == accountId); }
        var (cachedName, cachedIcon) = LauncherService.TryGetCachedPlace(placeId);
        if (placeId > 0 && (string.IsNullOrWhiteSpace(name) || name.StartsWith("Place ") || name == "Roblox") && !string.IsNullOrWhiteSpace(cachedName))
            name = cachedName;

        var run = _activePids.GetOrAdd(pid, _ => new ActiveAccountRun { StartedUnix = now, LastTickUnix = now });
        run.AccountId = accountId ?? "";
        if (acc != null)
        {
            run.UserId = acc.UserId;
            run.Username = acc.Username;
            run.DisplayName = string.IsNullOrWhiteSpace(acc.DisplayName) ? acc.Username : acc.DisplayName;
            run.AvatarUrl = acc.AvatarUrl;
        }
        run.PlaceId = placeId;
        run.PlaceKey = key;
        run.PlaceName = name;
        if (!string.IsNullOrWhiteSpace(cachedIcon)) run.GameIconUrl = cachedIcon;
        if (placeId > 0)
        {
            run.Status = "ingame";
            run.PlaceStartedUnix = now;
            run.PlaceLastSavedUnix = now;
            run.PlaceCommittedSec = 0;
            run.PlaceSessionCounted = false;
            EnsurePlaytimeEntry(run, now);
            _ = EnrichPlaceAsync(pid, placeId);
        }
        else
        {
            run.Status = "loading";
        }
    }

    public void RegisterLaunchTarget(string accountId, string rawLink, long placeId, string jobId = "")
    {
        if (string.IsNullOrEmpty(accountId)) return;
        _relaunchTargets[accountId] = (rawLink ?? "", placeId, jobId ?? "", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    public void ClearLaunchTarget(string accountId)
    {
        if (!string.IsNullOrEmpty(accountId)) _relaunchTargets.TryRemove(accountId, out _);
    }

    public void ClearAllLaunchTargets() => _relaunchTargets.Clear();

    // Clear RobloxCookies.dat before ticket launch so a previous account's cookie never causes Error 403 or wrong-account login
    public void ClearRobloxCookieCache()
    {
        try
        {
            var path = Path.Combine(AppPaths.RobloxDir, "LocalStorage", "RobloxCookies.dat");
            for (int i = 0; i < 3 && File.Exists(path); i++)
            {
                try { File.Delete(path); break; }
                catch { Thread.Sleep(40); }
            }
        }
        catch { }
    }

    public string GetAccountDefaultLink(string accountId)
    {
        lock (_lock) { return _accounts.FirstOrDefault(a => a.Id == accountId)?.DefaultLink ?? ""; }
    }

    public bool UpdateAccountMeta(string id, string group, string note, string defaultLink)
    {
        lock (_lock)
        {
            var acc = _accounts.FirstOrDefault(a => a.Id == id);
            if (acc == null) return false;
            acc.Group = (group ?? "").Trim();
            acc.Note = (note ?? "").Trim();
            acc.DefaultLink = (defaultLink ?? "").Trim();
        }
        Save();
        return true;
    }

    public async Task<(int checkedCount, int validCount, int expiredCount)> CheckAllCookiesAsync()
    {
        List<(string id, string enc)> items;
        lock (_lock) { items = _accounts.Select(a => (a.Id, a.EncryptedCookie)).ToList(); }
        int valid = 0, expired = 0;
        using var sem = new SemaphoreSlim(4);
        await Task.WhenAll(items.Select(async it =>
        {
            await sem.WaitAsync();
            try
            {
                bool ok = false;
                try
                {
                    var ck = Unprotect(it.enc);
                    using var req = new HttpRequestMessage(HttpMethod.Get, "https://users.roblox.com/v1/users/authenticated");
                    req.Headers.Add("Cookie", $".ROBLOSECURITY={ck}");
                    using var resp = await _http.SendAsync(req);
                    ok = resp.IsSuccessStatusCode;
                }
                catch { ok = false; }
                lock (_lock)
                {
                    var acc = _accounts.FirstOrDefault(a => a.Id == it.id);
                    if (acc != null) acc.CookieValid = ok;
                }
                if (ok) Interlocked.Increment(ref valid);
                else Interlocked.Increment(ref expired);
            }
            finally { sem.Release(); }
        }));
        Save();
        return (items.Count, valid, expired);
    }

    public async Task<(int added, int failed, string lastError)> BulkAddCookiesAsync(string rawText)
    {
        var lines = (rawText ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => l.Length > 20)
            .Distinct()
            .ToList();
        int added = 0, failed = 0;
        string lastErr = "";
        foreach (var ck in lines)
        {
            var r = await AddFromCookieAsync(ck);
            if (r.ok) added++;
            else { failed++; lastErr = r.message; }
        }
        return (added, failed, lastErr);
    }

    public bool ResetPlaytime(string accountId)
    {
        lock (_lock)
        {
            var acc = _accounts.FirstOrDefault(a => a.Id == accountId);
            if (acc == null) return false;
            acc.TotalPlaySec = 0;
            acc.PlaceStats.Clear();
            Save();
            return true;
        }
    }

    private async Task TrackLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try { await Task.Delay(1500, _cts.Token); } catch { break; }

            try
            {
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var dirty = false;
            var exitedAny = false;
            var livePids = new HashSet<int>();
            var procs = Process.GetProcessesByName("RobloxPlayerBeta");

            foreach (var p in procs)
            {
                try
                {
                    if (p.HasExited) continue;
                    var pid = p.Id;
                    livePids.Add(pid);
                    var run = _activePids.GetOrAdd(pid, _ =>
                    {
                        long st = now;
                        try { st = new DateTimeOffset(p.StartTime.ToUniversalTime()).ToUnixTimeSeconds(); } catch { }
                        return new ActiveAccountRun
                        {
                            DisplayName = $"Неизвестный аккаунт (PID {pid})",
                            PlaceKey = "lobby",
                            PlaceName = "Roblox",
                            Status = "loading",
                            StartedUnix = st,
                            LastTickUnix = now
                        };
                    });
                    run.RamBytes = p.WorkingSet64;
                    run.Hwnd = p.MainWindowHandle;

                    PollInstanceLog(pid, run);

                    // Killer feature: rename Roblox HWND title for Windows Taskbar & Alt+Tab
                    if (_cfg.Config.Integrations.RenameRobloxWindowTitles && run.Hwnd != IntPtr.Zero)
                    {
                        var nick = !string.IsNullOrWhiteSpace(run.DisplayName) && !run.DisplayName.StartsWith("Неизвестный")
                            ? run.DisplayName : $"PID {pid}";
                        var gname = !string.IsNullOrWhiteSpace(run.PlaceName) && run.PlaceName != "Roblox" ? run.PlaceName : "Roblox";
                        var desired = $"[{nick}] — {gname}";
                        if (run.LastTitle != desired)
                        {
                            try { SetWindowTextW(run.Hwnd, desired); run.LastTitle = desired; } catch { }
                        }
                    }

                    // Per-account & unified Playtime tracker (real games only, no lobby/Roblox)
                    var delta = Math.Clamp(now - run.LastTickUnix, 0, 10);
                    run.LastTickUnix = now;
                    if (run.PlaceId > 0 && run.Status == "ingame")
                    {
                        if (run.PlaceStartedUnix <= 0)
                        {
                            run.PlaceStartedUnix = now;
                            run.PlaceLastSavedUnix = now;
                            run.PlaceCommittedSec = 0;
                            run.PlaceSessionCounted = false;
                        }
                        if (now - run.PlaceLastSavedUnix >= 15)
                            FlushRunPlaytime(run, now, isFinal: false);

                        if (delta > 0 && !string.IsNullOrEmpty(run.AccountId))
                        {
                            lock (_lock)
                            {
                                var acc = _accounts.FirstOrDefault(a => a.Id == run.AccountId);
                                if (acc != null)
                                {
                                    acc.TotalPlaySec += delta;
                                    var pKey = run.PlaceId.ToString();
                                    if (!acc.PlaceStats.TryGetValue(pKey, out var st))
                                        acc.PlaceStats[pKey] = st = new PlacePlayStat { PlaceName = run.PlaceName };
                                    if (!string.IsNullOrWhiteSpace(run.PlaceName) && (st.PlaceName.StartsWith("Place ") || st.PlaceName == "Roblox"))
                                        st.PlaceName = run.PlaceName;
                                    st.Seconds += delta;
                                    st.LastPlayed = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
                                    dirty = true;
                                }
                            }
                        }
                    }
                }
                catch { }
                finally { p.Dispose(); }
            }

            foreach (var kv in _activePids.ToArray())
            {
                if (!livePids.Contains(kv.Key))
                {
                    FinalizeRunPlaceSession(kv.Value, now);
                    _activePids.TryRemove(kv.Key, out _);
                    exitedAny = true;
                    var wasUserClosed = _userClosedPids.TryRemove(kv.Key, out _);
                    if (!wasUserClosed && _cfg.Config.Integrations.AutoRelaunchCrashed && !string.IsNullOrEmpty(kv.Value.AccountId))
                        TryTriggerAutoRelaunch(kv.Value.AccountId, now);
                }
                else if (_cfg.Config.Integrations.AutoRelaunchCrashed && kv.Value.Status == "disconnected" && !string.IsNullOrEmpty(kv.Value.AccountId))
                {
                    if (kv.Value.DisconnectedSinceUnix == 0) kv.Value.DisconnectedSinceUnix = now;
                    else if (now - kv.Value.DisconnectedSinceUnix >= 12)
                    {
                        kv.Value.DisconnectedSinceUnix = now + 60;
                        var discPid = kv.Key;
                        var discAcc = kv.Value.AccountId;
                        _ = Task.Run(async () =>
                        {
                            _userClosedPids[discPid] = true;
                            await CloseSessionAsync(discPid, clearTarget: false);
                            TryTriggerAutoRelaunch(discAcc, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                        });
                    }
                }
                else if (kv.Value.Status != "disconnected")
                {
                    kv.Value.DisconnectedSinceUnix = 0;
                }
            }

            if (dirty && (exitedAny || (DateTime.UtcNow - _lastSave).TotalSeconds >= 20))
            {
                _lastSave = DateTime.UtcNow;
                Save();
            }
            }
            catch { }
        }
    }

    private void TryTriggerAutoRelaunch(string accountId, long nowUnix)
    {
        if (!_relaunchTargets.TryGetValue(accountId, out var t)) return;
        if (nowUnix - t.lastRelaunch < 25) return;
        _relaunchTargets[accountId] = (t.rawLink, t.placeId, t.jobId, nowUnix);
        var handler = AutoRelaunchRequested;
        if (handler != null)
        {
            _log.Warn("Accounts", $"Auto-relaunch triggered for account {accountId}");
            _ = Task.Run(() => handler(accountId, t.rawLink, t.placeId, t.jobId));
        }
    }

    private void PollInstanceLog(int pid, ActiveAccountRun run)
    {
        try
        {
            if (!Directory.Exists(AppPaths.RobloxLogsDir)) return;
            if (string.IsNullOrEmpty(run.LogFile) || !File.Exists(run.LogFile) || run.LogFile.Contains("CrashHandler", StringComparison.OrdinalIgnoreCase))
            {
                var pidTag = $"_{pid}_";
                var files = Directory.EnumerateFiles(AppPaths.RobloxLogsDir, "*_Player_*.log")
                    .Where(f => !f.Contains("CrashHandler", StringComparison.OrdinalIgnoreCase))
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .Take(12)
                    .ToList();

                var match = files.FirstOrDefault(f => f.Name.Contains(pidTag, StringComparison.OrdinalIgnoreCase));
                if (match == null)
                {
                    var used = _activePids.Values.Select(v => v.LogFile).Where(x => !string.IsNullOrEmpty(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    match = files
                        .Where(f => !used.Contains(f.FullName))
                        .Select(f => (f, c: new DateTimeOffset(f.CreationTimeUtc).ToUnixTimeSeconds()))
                        .Where(x => x.c >= run.StartedUnix - 3 && x.c <= run.StartedUnix + 120)
                        .OrderBy(x => Math.Abs(x.c - run.StartedUnix))
                        .Select(x => x.f)
                        .FirstOrDefault();
                    if (match == null && _activePids.Count <= 1)
                        match = files.FirstOrDefault(f => !used.Contains(f.FullName)
                            && new DateTimeOffset(f.CreationTimeUtc).ToUnixTimeSeconds() >= run.StartedUnix - 3
                            && (DateTime.UtcNow - f.LastWriteTimeUtc).TotalSeconds < 120);
                }
                if (match != null) { run.LogFile = match.FullName; run.LogOffset = 0; run.LogLastLength = 0; run.LogLastWriteUtc = default; }
            }
            if (string.IsNullOrEmpty(run.LogFile) || !File.Exists(run.LogFile)) return;
            var fi = new FileInfo(run.LogFile);
            if (fi.Length == run.LogLastLength && fi.LastWriteTimeUtc == run.LogLastWriteUtc) return;
            run.LogLastLength = fi.Length;
            run.LogLastWriteUtc = fi.LastWriteTimeUtc;

            using var fs = new FileStream(run.LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length <= run.LogOffset) return;
            string chunk;
            bool isInitialScan = run.LogOffset == 0;
            if (isInitialScan && fs.Length > 256_000)
            {
                var headBuf = new byte[65_536];
                int headRead = fs.Read(headBuf, 0, headBuf.Length);
                var headText = Encoding.UTF8.GetString(headBuf, 0, headRead);
                fs.Seek(-256_000, SeekOrigin.End);
                using var sr = new StreamReader(fs, Encoding.UTF8, true, 4096, leaveOpen: true);
                chunk = headText + "\n" + sr.ReadToEnd();
            }
            else
            {
                fs.Seek(run.LogOffset, SeekOrigin.Begin);
                using var sr = new StreamReader(fs, Encoding.UTF8, true, 4096, leaveOpen: true);
                chunk = sr.ReadToEnd();
            }
            run.LogOffset = fs.Position;

            if (run.UserId == 0)
            {
                var authRx = new Regex(@"(?:LocalPlayer[^;\r\n]{0,40}?UserId[:=\s]+|FLog::LoginManager[^;\r\n]{0,60}?userId[:=\s]+)(\d{4,})", RegexOptions.IgnoreCase);
                var am = authRx.Match(chunk);
                var um = am.Success ? am : RxUserId.Match(chunk);
                if (um.Success && long.TryParse(um.Groups[1].Value, out var uid) && uid > 0)
                {
                    run.UserId = uid;
                    SavedAccount? saved = null;
                    lock (_lock) { saved = _accounts.FirstOrDefault(a => a.UserId == uid); }
                    if (saved != null)
                    {
                        run.AccountId = saved.Id;
                        run.Username = saved.Username;
                        run.DisplayName = string.IsNullOrWhiteSpace(saved.DisplayName) ? saved.Username : saved.DisplayName;
                        run.AvatarUrl = saved.AvatarUrl;
                    }
                    else _ = EnrichUserAsync(pid, uid);
                }
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var joins = RxJoin.Matches(chunk);
            long joinedPid = 0;
            string joinedJob = "";
            int lastJoinIdx = -1;
            if (joins.Count > 0)
            {
                var last = joins[^1];
                lastJoinIdx = last.Index;
                joinedJob = last.Groups[1].Value;
                long.TryParse(last.Groups[2].Value, out joinedPid);
            }
            else if (run.PlaceId <= 0)
            {
                var alt = RxJoinAlt.Matches(chunk);
                if (alt.Count > 0)
                {
                    var last = alt[^1];
                    lastJoinIdx = last.Index;
                    long.TryParse(last.Groups[1].Value, out joinedPid);
                }
            }

            if (joinedPid > 0)
            {
                var placeChanged = run.PlaceId != joinedPid;
                if (placeChanged && run.PlaceId > 0)
                    FinalizeRunPlaceSession(run, now);

                var joinUnix = TryParseLogLineUnix(chunk, lastJoinIdx);
                if (joinUnix <= 0) joinUnix = isInitialScan && run.StartedUnix > 0 ? run.StartedUnix : now;
                if (joinUnix > now) joinUnix = now;

                run.PlaceId = joinedPid;
                if (!string.IsNullOrEmpty(joinedJob)) run.JobId = joinedJob;
                run.PlaceKey = joinedPid.ToString();
                run.Status = "ingame";
                if (placeChanged || run.PlaceStartedUnix <= 0)
                {
                    run.PlaceStartedUnix = joinUnix;
                    run.PlaceLastSavedUnix = now - 16;
                    var wmKey = !string.IsNullOrEmpty(joinedJob) ? joinedJob : $"{joinedPid}:{joinUnix}";
                    int prevCommitted = 0;
                    lock (_ptLock)
                    {
                        if (_cfg.Config.SessionWatermarks != null && _cfg.Config.SessionWatermarks.TryGetValue(wmKey, out var wm) && wm > 0)
                            prevCommitted = wm;
                    }
                    run.PlaceCommittedSec = prevCommitted;
                    run.PlaceSessionCounted = prevCommitted > 0;
                    EnsurePlaytimeEntry(run, joinUnix);
                    _ = EnrichPlaceAsync(pid, joinedPid);
                    if (now - joinUnix - prevCommitted >= 10)
                        FlushRunPlaytime(run, now, isFinal: false);
                }
            }

            var discs = RxDisconnect.Matches(chunk);
            if (discs.Count > 0)
            {
                var lastDiscIdx = discs[^1].Index;
                if (lastDiscIdx > lastJoinIdx)
                {
                    if (run.PlaceId > 0) FinalizeRunPlaceSession(run, now);
                    run.Status = "disconnected";
                    run.PlaceId = 0;
                    run.PlaceStartedUnix = 0;
                }
            }
        }
        catch { }
    }

    private static long TryParseLogLineUnix(string chunk, int matchIndex)
    {
        if (matchIndex < 0 || matchIndex >= chunk.Length) return 0;
        int lineStart = chunk.LastIndexOf('\n', matchIndex);
        lineStart = lineStart < 0 ? 0 : lineStart + 1;
        int len = Math.Min(32, chunk.Length - lineStart);
        if (len < 20) return 0;
        var prefix = chunk.Substring(lineStart, len);
        var comma = prefix.IndexOf(',');
        if (comma > 0) prefix = prefix[..comma];
        if (DateTimeOffset.TryParse(prefix.Trim(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var dto))
            return dto.ToUnixTimeSeconds();
        return 0;
    }

    private async Task EnrichPlaceAsync(int pid, long placeId)
    {
        if (placeId <= 0) return;
        if (_placeMetaCache.TryGetValue(placeId, out var c))
        {
            ApplyPlaceMeta(pid, placeId, c.uid, c.name, c.creator, c.icon, c.banner);
            return;
        }
        try
        {
            var (uid, name, creator, _, icon, banner) = await _api.GetGameDetailsWithBannerAsync(placeId);
            if (!string.IsNullOrWhiteSpace(name) && !name.Equals("Roblox", StringComparison.OrdinalIgnoreCase))
            {
                _placeMetaCache[placeId] = (uid, name, creator, icon, banner);
                ApplyPlaceMeta(pid, placeId, uid, name, creator, icon, banner);
            }
        }
        catch { }
    }

    private void ApplyPlaceMeta(int pid, long placeId, long uid, string name, string creator, string icon, string banner)
    {
        if (_activePids.TryGetValue(pid, out var r) && r.PlaceId == placeId)
        {
            r.UniverseId = uid;
            r.PlaceName = name;
            r.Creator = creator;
            if (!string.IsNullOrWhiteSpace(icon)) r.GameIconUrl = icon;
            if (!string.IsNullOrWhiteSpace(banner)) r.BannerUrl = banner;
        }
        bool updated = false;
        lock (_ptLock)
        {
            if (_cfg.Config.Playtime.TryGetValue(placeId, out var st))
            {
                if (uid > 0) { st.UniverseId = uid; updated = true; }
                if (!string.IsNullOrWhiteSpace(name) && !name.StartsWith("Place ")) { st.Name = name; updated = true; }
                if (!string.IsNullOrWhiteSpace(creator)) { st.Creator = creator; updated = true; }
                if (!string.IsNullOrWhiteSpace(icon)) { st.IconUrl = icon; updated = true; }
                if (!string.IsNullOrWhiteSpace(banner)) { st.BannerUrl = banner; updated = true; }
            }
        }
        if (updated) _cfg.Save();
    }

    private void EnsurePlaytimeEntry(ActiveAccountRun run, long nowUnix)
    {
        if (run.PlaceId <= 0) return;
        var nowStr = DateTimeOffset.FromUnixTimeSeconds(nowUnix).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        var name = string.IsNullOrWhiteSpace(run.PlaceName) || run.PlaceName.Equals("Roblox", StringComparison.OrdinalIgnoreCase)
            ? $"Place {run.PlaceId}" : run.PlaceName;
        var accKey = run.GetAccountKey();
        bool created = false;

        lock (_ptLock)
        {
            if (!_cfg.Config.Playtime.TryGetValue(run.PlaceId, out var st))
            {
                st = new GamePlaytimeStat
                {
                    PlaceId = run.PlaceId,
                    UniverseId = run.UniverseId,
                    Name = name,
                    Creator = run.Creator,
                    IconUrl = run.GameIconUrl,
                    BannerUrl = run.BannerUrl,
                    FirstPlayedAt = nowStr,
                    LastPlayedAt = nowStr
                };
                _cfg.Config.Playtime[run.PlaceId] = st;
                created = true;
            }
            if (!string.IsNullOrEmpty(accKey))
            {
                st.ByAccount ??= new();
                if (!st.ByAccount.TryGetValue(accKey, out var ae))
                {
                    st.ByAccount[accKey] = new AccountPlaytimeEntry
                    {
                        AccountKey = accKey,
                        AccountId = run.AccountId,
                        UserId = run.UserId,
                        Username = run.Username,
                        DisplayName = string.IsNullOrWhiteSpace(run.DisplayName) ? run.Username : run.DisplayName,
                        AvatarUrl = run.AvatarUrl,
                        FirstPlayedAt = nowStr,
                        LastPlayedAt = nowStr
                    };
                    created = true;
                }
            }
        }
        if (created) _cfg.Save();
    }

    private void FlushRunPlaytime(ActiveAccountRun run, long nowUnix, bool isFinal)
    {
        if (run.PlaceId <= 0 || run.PlaceStartedUnix <= 0) return;
        var totalDur = (int)Math.Max(0, nowUnix - run.PlaceStartedUnix);
        if (totalDur < 10 && !run.PlaceSessionCounted) return;

        var delta = Math.Max(0, totalDur - run.PlaceCommittedSec);
        if (delta <= 0 && !isFinal) return;

        bool countSession = !run.PlaceSessionCounted;
        run.PlaceSessionCounted = true;
        run.PlaceCommittedSec += delta;
        run.PlaceLastSavedUnix = nowUnix;

        var nowStr = DateTimeOffset.FromUnixTimeSeconds(nowUnix).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        var startStr = DateTimeOffset.FromUnixTimeSeconds(run.PlaceStartedUnix).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        var dayKey = DateTimeOffset.FromUnixTimeSeconds(nowUnix).ToLocalTime().ToString("yyyy-MM-dd");
        var name = string.IsNullOrWhiteSpace(run.PlaceName) || run.PlaceName.Equals("Roblox", StringComparison.OrdinalIgnoreCase)
            ? $"Place {run.PlaceId}" : run.PlaceName;
        var accKey = run.GetAccountKey();

        lock (_ptLock)
        {
            if (!_cfg.Config.Playtime.TryGetValue(run.PlaceId, out var st))
            {
                st = new GamePlaytimeStat
                {
                    PlaceId = run.PlaceId,
                    UniverseId = run.UniverseId,
                    Name = name,
                    Creator = run.Creator,
                    IconUrl = run.GameIconUrl,
                    BannerUrl = run.BannerUrl,
                    FirstPlayedAt = startStr,
                    LastPlayedAt = nowStr
                };
                _cfg.Config.Playtime[run.PlaceId] = st;
            }
            if (run.UniverseId > 0) st.UniverseId = run.UniverseId;
            if (!name.StartsWith("Place ")) st.Name = name;
            else if (string.IsNullOrWhiteSpace(st.Name)) st.Name = name;
            if (!string.IsNullOrWhiteSpace(run.Creator)) st.Creator = run.Creator;
            if (!string.IsNullOrWhiteSpace(run.GameIconUrl)) st.IconUrl = run.GameIconUrl;
            if (!string.IsNullOrWhiteSpace(run.BannerUrl)) st.BannerUrl = run.BannerUrl;

            st.TotalSeconds += delta;
            if (countSession) st.SessionCount++;
            if (totalDur > st.LongestSessionSec) st.LongestSessionSec = totalDur;
            if (string.IsNullOrEmpty(st.FirstPlayedAt)) st.FirstPlayedAt = startStr;
            var wmKey = !string.IsNullOrEmpty(run.JobId) ? run.JobId : $"{run.PlaceId}:{run.PlaceStartedUnix}";
            _cfg.Config.SessionWatermarks ??= new();
            _cfg.Config.SessionWatermarks[wmKey] = run.PlaceCommittedSec;
            if (_cfg.Config.SessionWatermarks.Count > 40)
            {
                foreach (var oldKey in _cfg.Config.SessionWatermarks.Keys.Take(_cfg.Config.SessionWatermarks.Count - 40).ToList())
                    _cfg.Config.SessionWatermarks.Remove(oldKey);
            }
            st.LastPlayedAt = nowStr;
            st.DailySeconds[dayKey] = st.DailySeconds.GetValueOrDefault(dayKey) + delta;

            if (!string.IsNullOrEmpty(accKey))
            {
                st.ByAccount ??= new();
                if (!st.ByAccount.TryGetValue(accKey, out var ae))
                {
                    ae = new AccountPlaytimeEntry
                    {
                        AccountKey = accKey,
                        AccountId = run.AccountId,
                        UserId = run.UserId,
                        Username = run.Username,
                        DisplayName = string.IsNullOrWhiteSpace(run.DisplayName) ? run.Username : run.DisplayName,
                        AvatarUrl = run.AvatarUrl,
                        FirstPlayedAt = startStr,
                        LastPlayedAt = nowStr
                    };
                    st.ByAccount[accKey] = ae;
                }
                if (!string.IsNullOrWhiteSpace(run.Username)) ae.Username = run.Username;
                if (!string.IsNullOrWhiteSpace(run.DisplayName) && !run.DisplayName.StartsWith("Неизвестный")) ae.DisplayName = run.DisplayName;
                if (!string.IsNullOrWhiteSpace(run.AvatarUrl)) ae.AvatarUrl = run.AvatarUrl;
                ae.TotalSeconds += delta;
                if (countSession) ae.SessionCount++;
                if (totalDur > ae.LongestSessionSec) ae.LongestSessionSec = totalDur;
                if (string.IsNullOrEmpty(ae.FirstPlayedAt)) ae.FirstPlayedAt = startStr;
                ae.LastPlayedAt = nowStr;
                ae.DailySeconds[dayKey] = ae.DailySeconds.GetValueOrDefault(dayKey) + delta;
            }
        }
        if (delta >= 15 && !string.IsNullOrEmpty(run.AccountId))
        {
            lock (_lock)
            {
                var acc = _accounts.FirstOrDefault(a => a.Id == run.AccountId);
                if (acc != null)
                {
                    var pKey = run.PlaceId.ToString();
                    if (!acc.PlaceStats.TryGetValue(pKey, out var aps))
                        acc.PlaceStats[pKey] = aps = new PlacePlayStat { PlaceName = name };
                    if (aps.Seconds < run.PlaceCommittedSec)
                    {
                        var accDiff = run.PlaceCommittedSec - aps.Seconds;
                        aps.Seconds += accDiff;
                        acc.TotalPlaySec += accDiff;
                        aps.LastPlayed = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
                    }
                }
            }
            Save();
        }
        _cfg.Save();
    }

    private void FinalizeRunPlaceSession(ActiveAccountRun run, long nowUnix)
    {
        if (run.PlaceId <= 0 || run.PlaceStartedUnix <= 0) return;
        var dur = (int)Math.Max(0, nowUnix - run.PlaceStartedUnix);
        if (dur >= 10)
        {
            FlushRunPlaytime(run, nowUnix, isFinal: true);
            var name = string.IsNullOrWhiteSpace(run.PlaceName) || run.PlaceName.Equals("Roblox", StringComparison.OrdinalIgnoreCase)
                ? $"Place {run.PlaceId}" : run.PlaceName;
            var accKey = run.GetAccountKey();
            var accName = !string.IsNullOrWhiteSpace(run.DisplayName) && !run.DisplayName.StartsWith("Неизвестный")
                ? run.DisplayName : run.Username;
            var rec = new SessionRecord
            {
                PlaceId = run.PlaceId,
                AccountKey = accKey,
                AccountName = accName ?? "",
                GameName = name,
                ThumbnailUrl = run.GameIconUrl,
                JobId = run.JobId,
                StartedAt = DateTimeOffset.FromUnixTimeSeconds(run.PlaceStartedUnix).ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                DurationSec = dur,
                VersionHash = _cfg.Config.Version.ActiveVersionHash,
                OptimizerProfile = _cfg.Config.Optimizer.Enabled ? (_cfg.Config.Optimizer.Profile ?? "balanced") : "none"
            };
            lock (_ptLock)
            {
                _cfg.Config.History.Insert(0, rec);
                var max = Math.Clamp(_cfg.Config.System.MaxHistoryItems, 10, 200);
                if (_cfg.Config.History.Count > max) _cfg.Config.History.RemoveRange(max, _cfg.Config.History.Count - max);
            }
            _cfg.Save();
        }
        run.PlaceStartedUnix = 0;
        run.PlaceCommittedSec = 0;
        run.PlaceSessionCounted = false;
    }

    private void SyncAccountStatsToPlaytime()
    {
        bool changedAcc = false, changedCfg = false;
        lock (_lock)
        {
            foreach (var acc in _accounts)
            {
                if (acc.PlaceStats == null) continue;
                var bad = acc.PlaceStats.Keys.Where(k => !long.TryParse(k, out var p) || p <= 0).ToList();
                foreach (var b in bad) { acc.PlaceStats.Remove(b); changedAcc = true; }
                var accKey = acc.UserId > 0 ? $"u:{acc.UserId}" : $"a:{acc.Id}";
                foreach (var kv in acc.PlaceStats)
                {
                    if (!long.TryParse(kv.Key, out var pid) || pid <= 0 || kv.Value.Seconds < 10) continue;
                    var pname = string.IsNullOrWhiteSpace(kv.Value.PlaceName) || kv.Value.PlaceName.Equals("Roblox", StringComparison.OrdinalIgnoreCase)
                        ? $"Place {pid}" : kv.Value.PlaceName;
                    lock (_ptLock)
                    {
                        if (!_cfg.Config.Playtime.TryGetValue(pid, out var st))
                        {
                            st = new GamePlaytimeStat
                            {
                                PlaceId = pid, Name = pname, TotalSeconds = (int)kv.Value.Seconds,
                                SessionCount = 1, LongestSessionSec = (int)kv.Value.Seconds,
                                FirstPlayedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                                LastPlayedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
                            };
                            st.DailySeconds[DateTime.Now.ToString("yyyy-MM-dd")] = (int)kv.Value.Seconds;
                            _cfg.Config.Playtime[pid] = st;
                            changedCfg = true;
                        }
                        st.ByAccount ??= new();
                        if (!st.ByAccount.ContainsKey(accKey))
                        {
                            var sec = (int)kv.Value.Seconds;
                            st.ByAccount[accKey] = new AccountPlaytimeEntry
                            {
                                AccountKey = accKey, AccountId = acc.Id, UserId = acc.UserId,
                                Username = acc.Username, DisplayName = string.IsNullOrWhiteSpace(acc.DisplayName) ? acc.Username : acc.DisplayName,
                                AvatarUrl = acc.AvatarUrl, TotalSeconds = sec, SessionCount = 1, LongestSessionSec = sec,
                                FirstPlayedAt = st.FirstPlayedAt, LastPlayedAt = st.LastPlayedAt,
                                DailySeconds = new Dictionary<string, int> { [DateTime.Now.ToString("yyyy-MM-dd")] = sec }
                            };
                            if (st.TotalSeconds < sec) st.TotalSeconds = sec;
                            changedCfg = true;
                        }
                    }
                }
            }
        }
        if (changedAcc) Save();
        if (changedCfg) _cfg.Save();
    }

    public object BuildPlaytimePayload(string accountFilter = "all")
    {
        var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var today = DateTime.Now.Date;
        var todayKey = today.ToString("yyyy-MM-dd");
        var weekStart = today.AddDays(-6);
        var monthStart = today.AddDays(-29);
        var favSet = _cfg.Config.Favorites.Select(f => f.PlaceId).ToHashSet();
        var filterKey = string.IsNullOrWhiteSpace(accountFilter) ? "all" : accountFilter;

        // Collect all live in-game runs (even 1-second-old sessions!)
        var liveRuns = _activePids.Values
            .Where(r => r.PlaceId > 0 && r.Status == "ingame")
            .ToList();

        // Build list of all accounts (saved + discovered in Playtime.ByAccount + active)
        var accInfo = new Dictionary<string, (string key, string id, long uid, string user, string disp, string avatar, long totalSec, HashSet<long> gameIds, bool playing)>();
        lock (_lock)
        {
            foreach (var a in _accounts)
            {
                var k = a.UserId > 0 ? $"u:{a.UserId}" : $"a:{a.Id}";
                accInfo[k] = (k, a.Id, a.UserId, a.Username, string.IsNullOrWhiteSpace(a.DisplayName) ? a.Username : a.DisplayName, a.AvatarUrl, 0, new HashSet<long>(), false);
            }
        }

        // Snapshot persisted playtime safely
        List<GamePlaytimeStat> stats;
        lock (_ptLock) { stats = _cfg.Config.Playtime.Values.Where(s => s != null && s.PlaceId > 0 && !s.Name.Equals("Roblox", StringComparison.OrdinalIgnoreCase)).ToList(); }

        foreach (var st in stats)
        {
            if (st.ByAccount == null) continue;
            foreach (var ae in st.ByAccount.Values)
            {
                if (string.IsNullOrEmpty(ae.AccountKey)) continue;
                if (!accInfo.TryGetValue(ae.AccountKey, out var cur))
                    cur = (ae.AccountKey, ae.AccountId, ae.UserId, ae.Username, string.IsNullOrWhiteSpace(ae.DisplayName) ? ae.Username : ae.DisplayName, ae.AvatarUrl, 0, new HashSet<long>(), false);
                cur.totalSec += ae.TotalSeconds;
                cur.gameIds.Add(st.PlaceId);
                accInfo[ae.AccountKey] = cur;
            }
        }

        foreach (var r in liveRuns)
        {
            var k = r.GetAccountKey();
            if (string.IsNullOrEmpty(k)) continue;
            var liveDur = r.PlaceStartedUnix > 0 ? (int)Math.Max(0, nowUnix - r.PlaceStartedUnix) : 0;
            var uncomm = Math.Max(0, liveDur - r.PlaceCommittedSec);
            if (!accInfo.TryGetValue(k, out var cur))
                cur = (k, r.AccountId, r.UserId, r.Username, string.IsNullOrWhiteSpace(r.DisplayName) ? r.Username : r.DisplayName, r.AvatarUrl, 0, new HashSet<long>(), true);
            cur.totalSec += uncomm;
            cur.gameIds.Add(r.PlaceId);
            cur.playing = true;
            accInfo[k] = cur;
        }

        var filteredLive = filterKey == "all"
            ? liveRuns
            : liveRuns.Where(r => r.GetAccountKey().Equals(filterKey, StringComparison.OrdinalIgnoreCase)).ToList();

        var liveByPlace = filteredLive.GroupBy(r => r.PlaceId).ToDictionary(g => g.Key, g => g.ToList());

        var games = new List<object>();
        var includedPids = new HashSet<long>();
        var dailyAgg = new Dictionary<string, int>();
        long sumTotal = 0, sumToday = 0, sumWeek = 0, sumMonth = 0;

        foreach (var st in stats)
        {
            int baseTotal, baseSessions, baseLongest;
            string firstAt, lastAt;
            Dictionary<string, int> daily;

            if (filterKey == "all")
            {
                baseTotal = st.TotalSeconds;
                baseSessions = st.SessionCount;
                baseLongest = st.LongestSessionSec;
                firstAt = st.FirstPlayedAt;
                lastAt = st.LastPlayedAt;
                daily = st.DailySeconds ?? new();
            }
            else
            {
                if (st.ByAccount != null && st.ByAccount.TryGetValue(filterKey, out var ae))
                {
                    baseTotal = ae.TotalSeconds;
                    baseSessions = ae.SessionCount;
                    baseLongest = ae.LongestSessionSec;
                    firstAt = ae.FirstPlayedAt;
                    lastAt = ae.LastPlayedAt;
                    daily = ae.DailySeconds ?? new();
                }
                else if (liveByPlace.ContainsKey(st.PlaceId))
                {
                    baseTotal = 0; baseSessions = 0; baseLongest = 0;
                    firstAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                    lastAt = firstAt;
                    daily = new();
                }
                else continue;
            }

            int extra = 0, actSec = 0;
            bool isActive = false;
            var activeAccNames = new List<string>();
            if (liveByPlace.TryGetValue(st.PlaceId, out var runsForPlace))
            {
                isActive = true;
                foreach (var r in runsForPlace)
                {
                    var d = r.PlaceStartedUnix > 0 ? (int)Math.Max(0, nowUnix - r.PlaceStartedUnix) : 0;
                    extra += Math.Max(0, d - r.PlaceCommittedSec);
                    if (d > actSec) actSec = d;
                    if (!string.IsNullOrWhiteSpace(r.DisplayName) && !r.DisplayName.StartsWith("Неизвестный"))
                        activeAccNames.Add(r.DisplayName);
                }
            }

            int total = baseTotal + extra;
            if (total <= 0 && !isActive) continue;

            int tSec = daily.GetValueOrDefault(todayKey) + extra;
            int wSec = extra, mSec = extra;
            foreach (var kv in daily)
            {
                dailyAgg[kv.Key] = dailyAgg.GetValueOrDefault(kv.Key) + kv.Value;
                if (DateTime.TryParse(kv.Key, out var dt))
                {
                    if (dt >= weekStart) wSec += kv.Value;
                    if (dt >= monthStart) mSec += kv.Value;
                }
            }
            if (extra > 0) dailyAgg[todayKey] = dailyAgg.GetValueOrDefault(todayKey) + extra;

            int sessions = Math.Max(1, baseSessions + (isActive && baseSessions == 0 ? 1 : 0));
            int longest = Math.Max(baseLongest, actSec);
            sumTotal += total; sumToday += tSec; sumWeek += wSec; sumMonth += mSec;
            includedPids.Add(st.PlaceId);

            var perAccBreakdown = (st.ByAccount?.Values ?? Enumerable.Empty<AccountPlaytimeEntry>())
                .Where(a => a.TotalSeconds > 0)
                .OrderByDescending(a => a.TotalSeconds)
                .Select(a => new { accountKey = a.AccountKey, displayName = string.IsNullOrWhiteSpace(a.DisplayName) ? a.Username : a.DisplayName, avatarUrl = a.AvatarUrl, seconds = a.TotalSeconds })
                .ToList();

            games.Add(new
            {
                placeId = st.PlaceId,
                universeId = st.UniverseId,
                name = string.IsNullOrWhiteSpace(st.Name) ? $"Place {st.PlaceId}" : st.Name,
                creator = st.Creator ?? "",
                iconUrl = st.IconUrl ?? "",
                bannerUrl = st.BannerUrl ?? "",
                totalSeconds = total,
                todaySeconds = tSec,
                weekSeconds = wSec,
                monthSeconds = mSec,
                sessionCount = sessions,
                avgSessionSec = total / sessions,
                longestSessionSec = longest,
                firstPlayedAt = firstAt ?? "",
                lastPlayedAt = isActive ? DateTime.Now.ToString("yyyy-MM-dd HH:mm") : (lastAt ?? ""),
                dailySeconds = daily,
                isFavorite = favSet.Contains(st.PlaceId),
                isActive,
                activeSessionSec = actSec,
                activeAccounts = activeAccNames,
                accountsBreakdown = perAccBreakdown
            });
        }

        // Synthesize any live game not yet persisted to Playtime so it ALWAYS appears immediately
        foreach (var kv in liveByPlace)
        {
            if (includedPids.Contains(kv.Key)) continue;
            var r0 = kv.Value[0];
            int total = 0, maxD = 0;
            foreach (var r in kv.Value)
            {
                var d = r.PlaceStartedUnix > 0 ? (int)Math.Max(1, nowUnix - r.PlaceStartedUnix) : 1;
                total += d;
                if (d > maxD) maxD = d;
            }
            var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            sumTotal += total; sumToday += total; sumWeek += total; sumMonth += total;
            dailyAgg[todayKey] = dailyAgg.GetValueOrDefault(todayKey) + total;
            var gName = string.IsNullOrWhiteSpace(r0.PlaceName) || r0.PlaceName.Equals("Roblox", StringComparison.OrdinalIgnoreCase)
                ? $"Place {r0.PlaceId}" : r0.PlaceName;

            games.Add(new
            {
                placeId = r0.PlaceId,
                universeId = r0.UniverseId,
                name = gName,
                creator = r0.Creator ?? "",
                iconUrl = r0.GameIconUrl ?? "",
                bannerUrl = r0.BannerUrl ?? "",
                totalSeconds = total,
                todaySeconds = total,
                weekSeconds = total,
                monthSeconds = total,
                sessionCount = 1,
                avgSessionSec = total,
                longestSessionSec = maxD,
                firstPlayedAt = nowStr,
                lastPlayedAt = nowStr,
                dailySeconds = new Dictionary<string, int> { [todayKey] = total },
                isFavorite = favSet.Contains(r0.PlaceId),
                isActive = true,
                activeSessionSec = maxD,
                activeAccounts = kv.Value.Select(x => x.DisplayName).Where(x => !string.IsNullOrWhiteSpace(x) && !x.StartsWith("Неизвестный")).ToList(),
                accountsBreakdown = Array.Empty<object>()
            });
        }

        var firstLive = filteredLive.OrderByDescending(r => r.PlaceStartedUnix).FirstOrDefault();
        var activePid = firstLive?.PlaceId ?? 0;
        var activeName = firstLive != null && !string.IsNullOrWhiteSpace(firstLive.PlaceName) && firstLive.PlaceName != "Roblox" ? firstLive.PlaceName : "";
        var activeSec = firstLive != null && firstLive.PlaceStartedUnix > 0 ? (int)Math.Max(0, nowUnix - firstLive.PlaceStartedUnix) : 0;

        List<SessionRecord> recent;
        lock (_ptLock)
        {
            recent = _cfg.Config.History
                .Where(h => h.PlaceId > 0 && !string.IsNullOrWhiteSpace(h.GameName) && !h.GameName.Equals("Roblox", StringComparison.OrdinalIgnoreCase)
                    && (filterKey == "all" || h.AccountKey.Equals(filterKey, StringComparison.OrdinalIgnoreCase)))
                .Take(50)
                .ToList();
        }

        var accountsList = accInfo.Values
            .OrderByDescending(a => a.playing)
            .ThenByDescending(a => a.totalSec)
            .Select(a => new
            {
                accountKey = a.key,
                accountId = a.id,
                userId = a.uid,
                username = a.user,
                displayName = a.disp,
                avatarUrl = a.avatar,
                totalSec = a.totalSec,
                gamesCount = a.gameIds.Count,
                isPlaying = a.playing
            }).ToList();

        return new
        {
            accountFilter = filterKey,
            summary = new { totalSec = sumTotal, todaySec = sumToday, weekSec = sumWeek, monthSec = sumMonth, gamesCount = games.Count },
            dailyTotal = dailyAgg,
            activePlaceId = activePid,
            activeGameName = activeName,
            activeSessionSec = activeSec,
            activeCount = filteredLive.Count,
            accounts = accountsList,
            games,
            recentSessions = recent
        };
    }

    private async Task EnrichUserAsync(int pid, long userId)
    {
        if (_userMetaCache.TryGetValue(userId, out var c))
        {
            if (_activePids.TryGetValue(pid, out var r)) { r.DisplayName = c.disp; r.Username = c.user; r.AvatarUrl = c.avatar; }
            return;
        }
        try
        {
            var uj = await _http.GetStringAsync($"https://users.roblox.com/v1/users/{userId}");
            using var doc = JsonDocument.Parse(uj);
            var user = doc.RootElement.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            var disp = doc.RootElement.TryGetProperty("displayName", out var d) ? d.GetString() ?? user : user;
            var avatar = "";
            try
            {
                var tj = await _http.GetStringAsync($"https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds={userId}&size=150x150&format=Png&isCircular=false");
                using var td = JsonDocument.Parse(tj);
                var arr = td.RootElement.GetProperty("data");
                if (arr.GetArrayLength() > 0) avatar = arr[0].GetProperty("imageUrl").GetString() ?? "";
            }
            catch { }
            if (!string.IsNullOrWhiteSpace(disp))
            {
                _userMetaCache[userId] = (disp, user, avatar);
                if (_activePids.TryGetValue(pid, out var r)) { r.DisplayName = disp; r.Username = user; r.AvatarUrl = avatar; }
            }
        }
        catch { }
    }

    public List<ActiveSessionSnapshot> GetActiveSessionsSnapshot()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var live = new HashSet<int>();
        foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta"))
        {
            try { if (!p.HasExited) live.Add(p.Id); }
            catch { }
            finally { p.Dispose(); }
        }
        foreach (var pid in _activePids.Keys.ToArray())
        {
            if (!live.Contains(pid) && _activePids.TryRemove(pid, out var dead))
                FinalizeRunPlaceSession(dead, now);
        }
        return _activePids.OrderBy(kv => kv.Value.StartedUnix).Select(kv =>
        {
            var r = kv.Value;
            return new ActiveSessionSnapshot
            {
                Pid = kv.Key,
                AccountId = r.AccountId,
                UserId = r.UserId,
                Username = r.Username,
                DisplayName = string.IsNullOrWhiteSpace(r.DisplayName) ? $"Неизвестный аккаунт (PID {kv.Key})" : r.DisplayName,
                AvatarUrl = r.AvatarUrl,
                PlaceId = r.PlaceId,
                JobId = r.JobId,
                GameName = string.IsNullOrWhiteSpace(r.PlaceName) ? "Roblox" : r.PlaceName,
                GameIconUrl = r.GameIconUrl,
                Status = r.Status,
                StartedUnix = r.StartedUnix,
                DurationSec = Math.Max(0, now - r.StartedUnix),
                RamBytes = r.RamBytes
            };
        }).ToList();
    }

    public bool FocusSession(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            var h = p.MainWindowHandle;
            if (h == IntPtr.Zero) return false;
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            else ShowWindow(h, SW_SHOW);
            SetForegroundWindow(h);
            return true;
        }
        catch { return false; }
    }

    public bool MinimizeSession(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            if (p.MainWindowHandle == IntPtr.Zero) return false;
            return ShowWindow(p.MainWindowHandle, SW_MINIMIZE);
        }
        catch { return false; }
    }

    public int MinimizeAllSessions()
    {
        int n = 0;
        foreach (var pid in _activePids.Keys) if (MinimizeSession(pid)) n++;
        return n;
    }

    public object[] GetMonitors()
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        return screens.Select((s, i) => (object)new
        {
            index = i,
            name = s.Primary ? $"Основной ({s.Bounds.Width}×{s.Bounds.Height})" : $"Монитор {i + 1} ({s.Bounds.Width}×{s.Bounds.Height})",
            primary = s.Primary,
            width = s.WorkingArea.Width,
            height = s.WorkingArea.Height
        }).ToArray();
    }

    public int TileSessions(int cols = 0, int rows = 0, int monitorIndex = 0, bool borderless = false, bool topMost = false, int gap = 0)
    {
        var handles = new List<IntPtr>();
        foreach (var pid in _activePids.Keys.OrderBy(x => x))
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (p.MainWindowHandle != IntPtr.Zero) handles.Add(p.MainWindowHandle);
            }
            catch { }
        }
        if (handles.Count == 0) return 0;
        var screens = System.Windows.Forms.Screen.AllScreens;
        var screen = (monitorIndex >= 0 && monitorIndex < screens.Length) ? screens[monitorIndex] : System.Windows.Forms.Screen.PrimaryScreen;
        var wa = screen?.WorkingArea ?? new System.Drawing.Rectangle(0, 0, 1920, 1040);
        gap = Math.Clamp(gap, 0, 24);
        int c = cols > 0 ? cols : (int)Math.Ceiling(Math.Sqrt(handles.Count));
        int r = rows > 0 ? rows : (int)Math.Ceiling(handles.Count / (double)c);
        int cellW = Math.Max(200, (wa.Width - gap * (c + 1)) / c);
        int cellH = Math.Max(150, (wa.Height - gap * (r + 1)) / r);
        for (int i = 0; i < handles.Count; i++)
        {
            int col = i % c, row = (i / c) % r;
            var h = handles[i];
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            else ShowWindow(h, SW_SHOW);
            try
            {
                int style = GetWindowLong(h, GWL_STYLE);
                int newStyle = borderless ? (style & ~(WS_CAPTION | WS_THICKFRAME)) : (style | WS_CAPTION | WS_THICKFRAME);
                if (newStyle != style) SetWindowLong(h, GWL_STYLE, newStyle);
            }
            catch { }
            int x = wa.Left + gap + col * (cellW + gap);
            int y = wa.Top + gap + row * (cellH + gap);
            SetWindowPos(h, topMost ? HWND_TOPMOST : HWND_NOTOPMOST, x, y, cellW, cellH, SWP_FRAMECHANGED | SWP_SHOWWINDOW | SWP_NOACTIVATE);
        }
        return handles.Count;
    }

    public async Task<bool> CloseSessionAsync(int pid, bool clearTarget = true)
    {
        _userClosedPids[pid] = true;
        if (clearTarget && _activePids.TryGetValue(pid, out var run) && !string.IsNullOrEmpty(run.AccountId))
            ClearLaunchTarget(run.AccountId);
        try
        {
            using var p = Process.GetProcessById(pid);
            if (p.HasExited) return true;
            try { p.CloseMainWindow(); } catch { }
            var deadline = DateTime.UtcNow.AddSeconds(2);
            while (DateTime.UtcNow < deadline && !p.HasExited)
                await Task.Delay(100);
            if (!p.HasExited) p.Kill(true);
            return true;
        }
        catch { return false; }
        finally { _activePids.TryRemove(pid, out _); }
    }

    public void Dispose()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var r in _activePids.Values) FinalizeRunPlaceSession(r, now);
        _cts.Cancel();
        if (!_activePids.IsEmpty) Save();
        _cts.Dispose();
    }

    private void Load()
    {
        try
        {
            if (File.Exists(_filePath))
                _accounts = JsonSerializer.Deserialize<List<SavedAccount>>(File.ReadAllText(_filePath)) ?? new();
        }
        catch { _accounts = new(); }
    }

    private void Save()
    {
        try
        {
            lock (_lock)
            {
                Directory.CreateDirectory(AppPaths.BaseDir);
                var tmp = _filePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(_accounts, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(tmp, _filePath, true);
            }
        }
        catch (Exception ex) { _log.Error("Accounts", $"Save failed: {ex.Message}"); }
    }

    public object[] GetPublicList()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        lock (_lock)
        {
            return _accounts.Select(a =>
            {
                var run = _activePids.Values.FirstOrDefault(r => r.AccountId == a.Id);
                var places = a.PlaceStats
                    .OrderByDescending(p => p.Value.Seconds)
                    .Take(12)
                    .Select(p => new { placeId = p.Key, name = p.Value.PlaceName, seconds = p.Value.Seconds, lastPlayed = p.Value.LastPlayed })
                    .ToArray();
                return (object)new
                {
                    id = a.Id,
                    userId = a.UserId,
                    username = a.Username,
                    displayName = a.DisplayName,
                    avatarUrl = a.AvatarUrl,
                    addedAt = a.AddedAt,
                    totalPlaySec = a.TotalPlaySec,
                    isPlaying = run != null,
                    activePlaceName = run?.PlaceName ?? "",
                    activeSessionSec = run != null ? Math.Max(0, now - run.StartedUnix) : 0,
                    group = a.Group ?? "",
                    note = a.Note ?? "",
                    defaultLink = a.DefaultLink ?? "",
                    cookieValid = a.CookieValid,
                    places
                };
            }).ToArray();
        }
    }

    private static string Protect(string plain)
    {
        var bytes = Encoding.UTF8.GetBytes(plain);
        var enc = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(enc);
    }

    private static string Unprotect(string cipher)
    {
        var bytes = Convert.FromBase64String(cipher);
        var dec = ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(dec);
    }

    public async Task<(bool ok, string message, object? account)> AddFromCookieAsync(string cookie)
    {
        cookie = cookie.Trim();
        if (string.IsNullOrWhiteSpace(cookie)) return (false, "Cookie пустой", null);

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://users.roblox.com/v1/users/authenticated");
            req.Headers.Add("Cookie", $".ROBLOSECURITY={cookie}");
            using var resp = await _http.SendAsync(req);
            if (!resp.IsSuccessStatusCode)
                return (false, "Не удалось проверить вход в аккаунт Roblox", null);

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            var userId = root.GetProperty("id").GetInt64();
            var username = root.GetProperty("name").GetString() ?? "";
            var displayName = root.GetProperty("displayName").GetString() ?? username;

            var avatarUrl = "";
            try
            {
                var thJson = await _http.GetStringAsync($"https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds={userId}&size=150x150&format=Png&isCircular=true");
                using var tdoc = JsonDocument.Parse(thJson);
                var data = tdoc.RootElement.GetProperty("data");
                if (data.GetArrayLength() > 0)
                    avatarUrl = data[0].GetProperty("imageUrl").GetString() ?? "";
            }
            catch { }

            SavedAccount existing;
            lock (_lock)
            {
                var found = _accounts.FirstOrDefault(a => a.UserId == userId);
                if (found != null)
                {
                    found.Username = username;
                    found.DisplayName = displayName;
                    found.AvatarUrl = avatarUrl;
                    found.EncryptedCookie = Protect(cookie);
                    found.AddedAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
                    existing = found;
                }
                else
                {
                    existing = new SavedAccount
                    {
                        UserId = userId,
                        Username = username,
                        DisplayName = displayName,
                        AvatarUrl = avatarUrl,
                        EncryptedCookie = Protect(cookie)
                    };
                    _accounts.Add(existing);
                }
            }
            Save();
            _log.Ok("Accounts", $"Saved account @{username} ({userId}) with DPAPI encryption");
            return (true, $"Аккаунт @{username} добавлен!", new
            {
                id = existing.Id, userId = existing.UserId, username = existing.Username,
                displayName = existing.DisplayName, avatarUrl = existing.AvatarUrl, addedAt = existing.AddedAt
            });
        }
        catch (Exception ex) { return (false, ex.Message, null); }
    }

    public bool Remove(string id)
    {
        int n;
        lock (_lock) { n = _accounts.RemoveAll(a => a.Id == id); }
        if (n > 0) Save();
        return n > 0;
    }

    public async Task<(bool ok, string ticket, string error)> GetAuthTicketAsync(string id)
    {
        string? encCookie;
        lock (_lock) { encCookie = _accounts.FirstOrDefault(a => a.Id == id)?.EncryptedCookie; }
        if (encCookie == null) return (false, "", "Аккаунт не найден");

        string cookie;
        try { cookie = Unprotect(encCookie); }
        catch { return (false, "", "Не удалось расшифровать токен (перезайдите в аккаунт)"); }

        try
        {
            string csrf = "";
            int status1 = 0;
            using (var r1 = new HttpRequestMessage(HttpMethod.Post, "https://auth.roblox.com/v1/authentication-ticket/"))
            {
                r1.Headers.Add("Cookie", $".ROBLOSECURITY={cookie}");
                r1.Headers.Add("Referer", "https://www.roblox.com/");
                r1.Headers.Add("Origin", "https://www.roblox.com");
                r1.Content = new StringContent("{}", Encoding.UTF8, "application/json");
                using var resp1 = await _http.SendAsync(r1);
                status1 = (int)resp1.StatusCode;
                if (resp1.Headers.TryGetValues("x-csrf-token", out var vals))
                    csrf = vals.FirstOrDefault() ?? "";
            }

            if (string.IsNullOrEmpty(csrf) && status1 == 401)
            {
                lock (_lock)
                {
                    var acc = _accounts.FirstOrDefault(a => a.Id == id);
                    if (acc != null) acc.CookieValid = false;
                }
                Save();
                return (false, "", "Сессия аккаунта истекла (401) — удалите и добавьте аккаунт заново");
            }
            if (string.IsNullOrEmpty(csrf) && status1 == 429)
                return (false, "", "Слишком много запросов к Roblox (429) — подождите пару секунд");

            // Fallback: fetch CSRF token from v2/logout when authentication-ticket omits the header
            if (string.IsNullOrEmpty(csrf))
            {
                using var rl = new HttpRequestMessage(HttpMethod.Post, "https://auth.roblox.com/v2/logout");
                rl.Headers.Add("Cookie", $".ROBLOSECURITY={cookie}");
                rl.Headers.Add("Referer", "https://www.roblox.com/");
                rl.Headers.Add("Origin", "https://www.roblox.com");
                using var respl = await _http.SendAsync(rl);
                if (respl.Headers.TryGetValues("x-csrf-token", out var lv))
                    csrf = lv.FirstOrDefault() ?? "";
                if ((int)respl.StatusCode == 401 && string.IsNullOrEmpty(csrf))
                    return (false, "", "Сессия аккаунта истекла (401) — удалите и добавьте аккаунт заново");
            }

            if (string.IsNullOrEmpty(csrf))
                return (false, "", $"Не получен CSRF-токен Roblox (код {status1}) — проверьте VPN или перезайдите в аккаунт");

            using var r2 = new HttpRequestMessage(HttpMethod.Post, "https://auth.roblox.com/v1/authentication-ticket/");
            r2.Headers.Add("Cookie", $".ROBLOSECURITY={cookie}");
            r2.Headers.Add("Referer", "https://www.roblox.com/");
            r2.Headers.Add("Origin", "https://www.roblox.com");
            r2.Headers.Add("X-CSRF-TOKEN", csrf);
            r2.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            using var resp2 = await _http.SendAsync(r2);
            if (resp2.Headers.TryGetValues("rbx-authentication-ticket", out var tvals))
            {
                var ticket = (tvals.FirstOrDefault() ?? "").Trim();
                if (ticket.Length > 20) return (true, ticket, "");
            }
            return (false, "", $"Ошибка тикета ({(int)resp2.StatusCode}) — перезайдите в аккаунт");
        }
        catch (Exception ex) { return (false, "", ex.Message); }
    }

    public static (long placeId, string privateCode, string jobId, string shareCode) ParseTargetLink(string raw)
    {
        raw = (raw ?? "").Trim();
        long placeId = 0;
        string privateCode = "";
        string jobId = "";
        string shareCode = "";

        if (long.TryParse(raw, out var direct)) return (direct, "", "", "");

        var sm = Regex.Match(raw, @"/share\?[^#]*code=([^&\s]+)", RegexOptions.IgnoreCase);
        if (sm.Success) shareCode = Uri.UnescapeDataString(sm.Groups[1].Value);

        var pm = Regex.Match(raw, @"/games/(\d+)|placeId=(\d+)", RegexOptions.IgnoreCase);
        if (pm.Success)
        {
            var g = pm.Groups[1].Success ? pm.Groups[1].Value : pm.Groups[2].Value;
            long.TryParse(g, out placeId);
        }
        var lm = Regex.Match(raw, @"(?:privateServerLinkCode|linkCode)=([^&\s]+)", RegexOptions.IgnoreCase);
        if (lm.Success) privateCode = Uri.UnescapeDataString(lm.Groups[1].Value);

        var jm = Regex.Match(raw, @"gameInstanceId=([0-9a-f\-]{20,})", RegexOptions.IgnoreCase);
        if (jm.Success) jobId = jm.Groups[1].Value;

        return (placeId, privateCode, jobId, shareCode);
    }

    // Resolve modern roblox.com/share?code=...&type=Server and extract real placeId + linkCode + accessCode
    public async Task<(bool ok, long placeId, string linkCode, string accessCode, string error)> ResolvePrivateServerAsync(string accountId, string rawLink)
    {
        var (placeId, linkCode, _, shareCode) = ParseTargetLink(rawLink);
        string? encCookie;
        lock (_lock) { encCookie = _accounts.FirstOrDefault(a => a.Id == accountId)?.EncryptedCookie; }
        if (encCookie == null) return (false, placeId, linkCode, "", "Аккаунт не найден");

        string cookie;
        try { cookie = Unprotect(encCookie); }
        catch { return (false, placeId, linkCode, "", "Не удалось расшифровать токен"); }

        // 1. Resolve share link if present
        if (!string.IsNullOrEmpty(shareCode))
        {
            try
            {
                string csrf = "";
                using (var r0 = new HttpRequestMessage(HttpMethod.Post, "https://auth.roblox.com/v2/logout"))
                {
                    r0.Headers.Add("Cookie", $".ROBLOSECURITY={cookie}");
                    using var resp0 = await _http.SendAsync(r0);
                    if (resp0.Headers.TryGetValues("x-csrf-token", out var vals)) csrf = vals.FirstOrDefault() ?? "";
                }

                using var req = new HttpRequestMessage(HttpMethod.Post, "https://apis.roblox.com/sharelinks/v1/resolve-link");
                req.Headers.Add("Cookie", $".ROBLOSECURITY={cookie}");
                req.Headers.Add("Referer", "https://www.roblox.com/");
                if (!string.IsNullOrEmpty(csrf)) req.Headers.Add("X-CSRF-TOKEN", csrf);
                req.Content = new StringContent(JsonSerializer.Serialize(new { linkId = shareCode, linkType = "Server" }), Encoding.UTF8, "application/json");
                using var resp = await _http.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("privateServerInviteData", out var inv) && inv.ValueKind == JsonValueKind.Object)
                {
                    if (inv.TryGetProperty("placeId", out var pEl) && pEl.ValueKind == JsonValueKind.Number)
                        placeId = pEl.GetInt64();
                    if (inv.TryGetProperty("linkCode", out var lcEl) && lcEl.ValueKind == JsonValueKind.String)
                        linkCode = lcEl.GetString() ?? linkCode;
                }
            }
            catch (Exception ex) { _log.Warn("Accounts", $"share link resolve: {ex.Message}"); }
        }

        // 2. Fetch private server accessCode from game page (required by RequestPrivateGame on modern Roblox)
        string accessCode = "";
        if (placeId > 0 && !string.IsNullOrEmpty(linkCode))
        {
            try
            {
                using var gr = new HttpRequestMessage(HttpMethod.Get, $"https://www.roblox.com/games/{placeId}?privateServerLinkCode={Uri.EscapeDataString(linkCode)}");
                gr.Headers.Add("Cookie", $".ROBLOSECURITY={cookie}");
                gr.Headers.Add("Referer", "https://www.roblox.com/");
                using var gresp = await _http.SendAsync(gr);
                var html = await gresp.Content.ReadAsStringAsync();
                var am = Regex.Match(html, @"joinPrivateGame\(\s*\d+\s*,\s*'([0-9a-f\-]+)'", RegexOptions.IgnoreCase);
                if (!am.Success) am = Regex.Match(html, @"""accessCode""\s*:\s*""([0-9a-f\-]+)""", RegexOptions.IgnoreCase);
                if (am.Success) accessCode = am.Groups[1].Value;
            }
            catch (Exception ex) { _log.Warn("Accounts", $"accessCode lookup: {ex.Message}"); }
        }

        if (placeId <= 0) return (false, 0, linkCode, accessCode, "Не удалось определить PlaceId из ссылки");
        return (true, placeId, linkCode, accessCode, "");
    }

    public static string BuildLaunchUri(string ticket, long placeId, string privateCode = "", string jobId = "", string accessCode = "")
    {
        var ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var trackerId = Random.Shared.NextInt64(100000000000, 999999999999);
        var attemptId = Guid.NewGuid().ToString();
        if (placeId <= 0 && string.IsNullOrEmpty(privateCode) && string.IsNullOrEmpty(jobId))
            return $"roblox-player:1+launchmode:app+gameinfo:{ticket}+launchtime:{ts}+browsertrackerid:{trackerId}+robloxLocale:en_us+gameLocale:en_us+channel:";

        string launcherUrl;
        if (!string.IsNullOrEmpty(accessCode))
        {
            launcherUrl = $"https://assetgame.roblox.com/game/PlaceLauncher.ashx?request=RequestPrivateGame&browserTrackerId={trackerId}&placeId={placeId}&accessCode={Uri.EscapeDataString(accessCode)}&linkCode={Uri.EscapeDataString(privateCode)}&joinAttemptId={attemptId}&joinAttemptOrigin=privateServerListJoin";
        }
        else if (!string.IsNullOrEmpty(privateCode))
        {
            launcherUrl = $"https://assetgame.roblox.com/game/PlaceLauncher.ashx?request=RequestPrivateGame&browserTrackerId={trackerId}&placeId={placeId}&linkCode={Uri.EscapeDataString(privateCode)}&joinAttemptId={attemptId}&joinAttemptOrigin=privateServerListJoin";
        }
        else if (!string.IsNullOrEmpty(jobId))
        {
            launcherUrl = $"https://assetgame.roblox.com/game/PlaceLauncher.ashx?request=RequestGameJob&browserTrackerId={trackerId}&placeId={placeId}&gameId={Uri.EscapeDataString(jobId)}&isPlayTogetherGame=false&joinAttemptId={attemptId}&joinAttemptOrigin=PlayButton";
        }
        else
        {
            launcherUrl = $"https://assetgame.roblox.com/game/PlaceLauncher.ashx?request=RequestGame&browserTrackerId={trackerId}&placeId={placeId}&isPlayTogetherGame=false&joinAttemptId={attemptId}&joinAttemptOrigin=PlayButton";
        }

        var encodedUrl = Uri.EscapeDataString(launcherUrl);
        return $"roblox-player:1+launchmode:play+gameinfo:{ticket}+launchtime:{ts}+placelauncherurl:{encodedUrl}+browsertrackerid:{trackerId}+robloxLocale:en_us+gameLocale:en_us+channel:";
    }
}
