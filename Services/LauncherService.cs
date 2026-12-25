using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using Microsoft.Win32;

namespace AetherStrap.Services;

public sealed class LauncherService : IDisposable
{
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);

    private readonly ConfigService _cfg;
    private readonly VersionService _ver;
    private readonly FFlagService _fflags;
    private readonly FontService _fonts;
    private readonly ModService _mods;
    private readonly OptimizerService _opt;
    private readonly SessionMonitorService _mon;
    private readonly RobloxApiService _api;
    private readonly LogService _log;
    private Mutex? _multiMutex;
    private Mutex? _multiEventMutex;
    private bool _ownsEventMutex;
    private bool _ownsSingletonMutex;
    private static readonly object _cacheLock = new();

    public bool IsMultiInstanceActive => _ownsEventMutex && _ownsSingletonMutex;

    public LauncherService(
        ConfigService cfg, VersionService ver, FFlagService fflags,
        FontService fonts, ModService mods, OptimizerService opt,
        SessionMonitorService mon, RobloxApiService api, LogService log)
    {
        _cfg = cfg; _ver = ver; _fflags = fflags; _fonts = fonts;
        _mods = mods; _opt = opt; _mon = mon; _api = api; _log = log;
        SyncMultiInstanceMutex(_cfg.Config.Integrations.MultiInstance);
    }

    public static long ParsePlaceIdFromUri(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri)) return 0;
        var decoded = Uri.UnescapeDataString(uri);
        var m = Regex.Match(decoded, @"placeId=(\d+)", RegexOptions.IgnoreCase);
        if (m.Success && long.TryParse(m.Groups[1].Value, out var pid)) return pid;
        var m2 = Regex.Match(decoded, @"games/(\d+)", RegexOptions.IgnoreCase);
        return m2.Success && long.TryParse(m2.Groups[1].Value, out var pid2) ? pid2 : 0;
    }

    public static (string? name, string? thumb) TryGetCachedPlace(long placeId)
    {
        if (placeId <= 0) return (null, null);
        try
        {
            var path = Path.Combine(AppPaths.BaseDir, "place_cache.json");
            if (!File.Exists(path)) return (null, null);
            lock (_cacheLock)
            {
                var map = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(path));
                if (map != null && map.TryGetValue(placeId.ToString(), out var item))
                    return (item.GetValueOrDefault("name"), item.GetValueOrDefault("thumb"));
            }
        }
        catch { }
        return (null, null);
    }

    private static void SaveCachedPlace(long placeId, string name, string thumb)
    {
        if (placeId <= 0 || string.IsNullOrWhiteSpace(name)) return;
        try
        {
            var path = Path.Combine(AppPaths.BaseDir, "place_cache.json");
            lock (_cacheLock)
            {
                Dictionary<string, Dictionary<string, string>> map;
                try { map = File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(path)) ?? new() : new(); }
                catch { map = new(); }
                map[placeId.ToString()] = new() { ["name"] = name, ["thumb"] = thumb ?? "" };
                File.WriteAllText(path, JsonSerializer.Serialize(map));
            }
        }
        catch { }
    }

    // Hold both ROBLOX_singletonEvent and ROBLOX_singletonMutex to allow unlimited simultaneous Roblox instances
    public bool SyncMultiInstanceMutex(bool enable)
    {
        if (enable)
        {
            if (_ownsEventMutex && _ownsSingletonMutex) return true;
            try
            {
                if (_multiEventMutex == null || !_ownsEventMutex)
                {
                    try { _multiEventMutex?.Dispose(); } catch { }
                    _multiEventMutex = new Mutex(true, "ROBLOX_singletonEvent", out var createdEv);
                    _ownsEventMutex = createdEv;
                    if (!createdEv)
                        _ownsEventMutex = _multiEventMutex.WaitOne(0, false);
                }
                if (_multiMutex == null || !_ownsSingletonMutex)
                {
                    try { _multiMutex?.Dispose(); } catch { }
                    _multiMutex = new Mutex(true, "ROBLOX_singletonMutex", out var createdMx);
                    _ownsSingletonMutex = createdMx;
                    if (!createdMx)
                        _ownsSingletonMutex = _multiMutex.WaitOne(0, false);
                }
                if (IsMultiInstanceActive)
                {
                    _log.Ok("MultiInstance", "ROBLOX_singletonEvent + ROBLOX_singletonMutex acquired — multi-client active");
                    return true;
                }
                _log.Warn("MultiInstance", $"Partial mutex lock (event={_ownsEventMutex}, mutex={_ownsSingletonMutex}) — close existing Roblox opened without multi-instance first");
                return false;
            }
            catch (AbandonedMutexException)
            {
                _ownsEventMutex = true;
                _ownsSingletonMutex = true;
                _log.Ok("MultiInstance", "Recovered abandoned Roblox singleton mutexes");
                return true;
            }
            catch (Exception ex)
            {
                _log.Warn("MultiInstance", $"Could not acquire mutex (close existing Roblox first): {ex.Message}");
                return false;
            }
        }
        else
        {
            if (_multiMutex != null)
            {
                if (_ownsSingletonMutex) try { _multiMutex.ReleaseMutex(); } catch { }
                try { _multiMutex.Dispose(); } catch { }
                _multiMutex = null;
                _ownsSingletonMutex = false;
            }
            if (_multiEventMutex != null)
            {
                if (_ownsEventMutex) try { _multiEventMutex.ReleaseMutex(); } catch { }
                try { _multiEventMutex.Dispose(); } catch { }
                _multiEventMutex = null;
                _ownsEventMutex = false;
            }
            _log.Info("MultiInstance", "Multi-instance mutexes released");
            return true;
        }
    }

    // Full Bloxstrap/Fishstrap+ launch pipeline with native Splash Window & HWND wait
    public async Task<(bool ok, string message, int pid)> LaunchRobloxAsync(string? rawProtocolUri = null, long placeId = 0, string? jobId = null, string? privateServerCode = null, bool safeMode = false, SplashWindow? existingSplash = null, bool skipPrep = false, bool silent = false)
    {
        var verDir = _ver.GetActiveVersionDir();
        if (string.IsNullOrEmpty(verDir))
        {
            CloseSplashNow(existingSplash);
            return (false, "Нет установленных версий Roblox. Откройте «Версии Roblox» и скачайте нужную.", 0);
        }

        var exe = Path.Combine(verDir, "RobloxPlayerBeta.exe");
        if (!File.Exists(exe))
        {
            CloseSplashNow(existingSplash);
            return (false, $"RobloxPlayerBeta.exe не найден в {verDir}", 0);
        }

        if (placeId <= 0 && !string.IsNullOrWhiteSpace(rawProtocolUri))
            placeId = ParsePlaceIdFromUri(rawProtocolUri);

        var hash = Path.GetFileName(verDir);
        var shortHash = hash.Replace("version-", "v-");
        if (shortHash.Length > 10) shortHash = shortHash[..10];
        var fvi = FileVersionInfo.GetVersionInfo(exe);
        var verNum = string.IsNullOrWhiteSpace(fvi.FileVersion) ? hash : fvi.FileVersion.Replace(", ", ".");

        // Instant 0ms game metadata from local cache or favorites
        var (cachedName, cachedThumb) = TryGetCachedPlace(placeId);
        if (string.IsNullOrWhiteSpace(cachedName) && placeId > 0)
        {
            var fav = _cfg.Config.Favorites.FirstOrDefault(g => g.PlaceId == placeId);
            if (fav != null) { cachedName = fav.Name; cachedThumb = fav.ThumbnailUrl; }
        }

        var pills = BuildLaunchPills(shortHash, 0);
        var cancelled = false;
        SplashWindow? splash = existingSplash;
        if (splash != null)
        {
            splash.Cancelled += () => cancelled = true;
            splash.SetPills(pills);
            if (!string.IsNullOrWhiteSpace(cachedName) || !string.IsNullOrWhiteSpace(cachedThumb))
                splash.SetGameInfo(cachedName, cachedThumb);
        }
        else if (!silent)
        {
            splash = OpenSplash(pills, "Подготовка запуска...", () => cancelled = true, gameTitle: cachedName, coverUrl: cachedThumb);
        }

        // Async live fetch of game title + wide 768x432 cover if not yet cached
        if (placeId > 0 && splash != null && (string.IsNullOrWhiteSpace(cachedName) || string.IsNullOrWhiteSpace(cachedThumb)))
            _ = ResolvePlaceBannerAsync(placeId, splash);

        try
        {
            var sw = Stopwatch.StartNew();
            _log.Info("Launcher", $"Turbo launch ({hash})...");
            splash?.UpdateStage("Подготовка FastFlags...", "Синхронизация параметров...", 28);

            // Optional explicit cache wipe only (never nuke HTTP cache on normal launch — kills speed)
            if (!skipPrep && _cfg.Config.Optimizer.AutoCleanTempOnLaunch)
                _opt.CleanRobloxCache();

            // Run FFlags, Fonts, Mods & Registry tweaks in parallel (skipped in Safe Mode or batch 2..N launches)
            int ffCount = 0;
            if (skipPrep)
            {
                // Already prepared by first instance in batch — avoid rewriting files while other Roblox windows load
            }
            else if (safeMode)
            {
                splash?.UpdateStage("Чистый запуск (Safe Mode)...", "Без модов и кастомных FFlags", 62);
                await Task.Run(() => _opt.ApplyRegistryTweaks(exe));
            }
            else
            {
                splash?.UpdateStage("Подготовка FastFlags и модов...", "Применение конфигурации...", 62);
                var tFlags = Task.Run(() => ffCount = _fflags.ApplyToVersion(verDir, placeId).count);
                var tFonts = Task.Run(() => _fonts.ApplyFontsToVersion(verDir));
                var tMods = _mods.ApplyAllModsAsync(verDir);
                var tReg = Task.Run(() => _opt.ApplyRegistryTweaks(exe));
                await Task.WhenAll(tFlags, tFonts, tMods, tReg);
            }
            if (cancelled) return (false, "Запуск отменён", 0);

            var existingRbx = Process.GetProcessesByName("RobloxPlayerBeta");
            var hadRunning = existingRbx.Length > 0;
            foreach (var rp in existingRbx) rp.Dispose();
            var needMulti = _cfg.Config.Integrations.MultiInstance || hadRunning;
            var multiOk = !needMulti || SyncMultiInstanceMutex(true);
            if (_cfg.Config.Integrations.MultiInstance && hadRunning && !multiOk)
            {
                splash?.UpdateStage("Внимание: первое окно блокирует мульти-запуск", "Закройте старое окно Roblox и запустите оба через Lumi", 85);
            }
            if (!skipPrep) RunLaunchHooks();

            // Launch RobloxPlayerBeta.exe immediately
            splash?.UpdateStage("Запуск клиента...", "Старт RobloxPlayerBeta.exe", 80);
            string args = "--app";
            if (!string.IsNullOrWhiteSpace(rawProtocolUri))
            {
                args = rawProtocolUri;
            }
            else if (placeId > 0)
            {
                var deep = $"roblox://experiences/start?placeId={placeId}";
                if (!string.IsNullOrWhiteSpace(jobId)) deep += $"&gameInstanceId={Uri.EscapeDataString(jobId)}";
                if (!string.IsNullOrWhiteSpace(privateServerCode)) deep += $"&linkCode={Uri.EscapeDataString(privateServerCode)}";
                args = $"--app \"{deep}\"";
            }

            var p = Process.Start(new ProcessStartInfo(exe, args)
            {
                WorkingDirectory = verDir,
                UseShellExecute = false
            });
            if (p == null)
            {
                CloseSplashNow(splash);
                return (false, "Не удалось запустить RobloxPlayerBeta.exe", 0);
            }

            var elapsedMs = sw.ElapsedMilliseconds;
            var timeStr = $"Запуск за {elapsedMs} мс";
            var donePills = BuildLaunchPills(shortHash, p.Id);
            _log.Ok("Launcher", $"Started RobloxPlayerBeta.exe (PID {p.Id}) [{hash}] in {elapsedMs}ms (FFlags={ffCount})");
            _ = Task.Delay(1000).ContinueWith(_ => _opt.ApplyLiveProcessTweaks());

            if (splash != null)
            {
                splash.SwitchToHideButton();
                splash.SetPills(donePills);
                splash.UpdateStage("Ожидание окна игры...", timeStr, 90, animMs: 320);

                var waitTask = WaitAndCloseSplashAsync(p, splash, timeStr, donePills);
                if (existingSplash != null) await waitTask;
            }
            return (true, $"Roblox запущен за {elapsedMs} мс ({verNum}, PID {p.Id})", p.Id);
        }
        catch (Exception ex)
        {
            CloseSplashNow(splash);
            _log.Error("Launcher", $"Launch error: {ex.Message}");
            return (false, ex.Message, 0);
        }
    }

    private async Task ResolvePlaceBannerAsync(long placeId, SplashWindow splash)
    {
        try
        {
            var (uid, name, _, _, iconThumb) = await _api.GetGameDetailsAsync(placeId);
            var bannerUrl = iconThumb;
            if (uid > 0)
            {
                try
                {
                    var j = await _api.RawHttp.GetStringAsync($"https://thumbnails.roblox.com/v1/games/multiget/thumbnails?universeIds={uid}&countPerUniverse=1&defaults=true&size=768x432&format=Png&isCircular=false");
                    using var doc = JsonDocument.Parse(j);
                    if (doc.RootElement.TryGetProperty("data", out var d) && d.GetArrayLength() > 0 &&
                        d[0].TryGetProperty("thumbnails", out var ths) && ths.GetArrayLength() > 0 &&
                        ths[0].TryGetProperty("imageUrl", out var iu) && !string.IsNullOrWhiteSpace(iu.GetString()))
                        bannerUrl = iu.GetString()!;
                }
                catch { }
            }
            if (!string.IsNullOrWhiteSpace(name))
            {
                SaveCachedPlace(placeId, name, bannerUrl);
                splash.SetGameInfo(name, bannerUrl);
            }
        }
        catch { }
    }

    // Wait until a newly started Roblox process finishes ticket auth & opens its window before starting the next account
    public static async Task WaitForProcessReadyAsync(int pid, int minMs = 3500, int maxMs = 9500)
    {
        if (pid <= 0) { await Task.Delay(minMs); return; }
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < maxMs)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (p.HasExited) break;
                if (sw.ElapsedMilliseconds >= minMs && p.MainWindowHandle != IntPtr.Zero)
                    break;
            }
            catch { break; }
            await Task.Delay(250);
        }
        var rem = minMs - (int)sw.ElapsedMilliseconds;
        if (rem > 0) await Task.Delay(rem);
    }

    private static async Task WaitAndCloseSplashAsync(Process proc, SplashWindow splash, string timeStr, List<string> donePills)
    {
        var deadline = DateTime.UtcNow.AddSeconds(12);
        while (DateTime.UtcNow < deadline && !splash.IsDismissed)
        {
            bool visible = false;
            try
            {
                if (!proc.HasExited)
                {
                    proc.Refresh();
                    var h = proc.MainWindowHandle;
                    if (h != IntPtr.Zero && IsWindowVisible(h) && !IsIconic(h)) visible = true;
                }
            }
            catch { }

            if (!visible)
            {
                foreach (var rp in Process.GetProcessesByName("RobloxPlayerBeta"))
                {
                    try
                    {
                        var h = rp.MainWindowHandle;
                        if (h != IntPtr.Zero && IsWindowVisible(h) && !IsIconic(h)) { visible = true; break; }
                    }
                    catch { }
                    finally { rp.Dispose(); }
                }
            }

            if (visible) break;
            await Task.Delay(100);
        }
        if (!splash.IsDismissed)
            await splash.FinishAndCloseAsync("Игра запущена", timeStr, donePills, holdMs: 300);
    }

    public async Task PreviewSplashAsync()
    {
        var style = _cfg.Config.Appearance.SplashStyle;
        if (style == "silent") style = "aether";
        var shortHash = string.IsNullOrEmpty(_cfg.Config.Version.ActiveVersionHash) ? "v-preview" : _cfg.Config.Version.ActiveVersionHash.Replace("version-", "v-");
        if (shortHash.Length > 10) shortHash = shortHash[..10];
        var fav = _cfg.Config.Favorites.FirstOrDefault();
        var pills = BuildLaunchPills(shortHash, 0);
        var cancelled = false;
        var sp = OpenSplash(pills, "Тестовый предпросмотр", () => cancelled = true, forceStyle: style, gameTitle: fav?.Name ?? "Roblox", coverUrl: fav?.ThumbnailUrl);
        if (sp == null) return;
        var steps = new[]
        {
            (28, "Подготовка FastFlags..."),
            (62, "Запуск клиента..."),
            (90, "Ожидание окна игры...")
        };
        foreach (var (pct, st) in steps)
        {
            if (cancelled || sp.IsDismissed) return;
            sp.UpdateStage(st, pct >= 90 ? "Запуск за 14 мс" : "Подготовка...", pct);
            if (pct >= 90) sp.SwitchToHideButton();
            await Task.Delay(380);
        }
        if (!cancelled && !sp.IsDismissed) await sp.FinishAndCloseAsync("Игра запущена", "Запуск за 14 мс", BuildLaunchPills(shortHash, 9844), 350);
    }

    private List<string> BuildLaunchPills(string shortHash, int pid)
    {
        var list = new List<string>();
        if (!string.IsNullOrWhiteSpace(shortHash)) list.Add(shortHash);
        if (_cfg.Config.FFlags.Enabled) list.Add($"{_cfg.Config.FFlags.Presets.FpsCap} FPS");
        if (_cfg.Config.Optimizer.Enabled) list.Add("Game Mode");
        if (pid > 0) list.Add($"PID {pid}");
        return list;
    }

    private SplashWindow? OpenSplash(IEnumerable<string> pills, string sub, Action onCancel, string? forceStyle = null, string? gameTitle = null, string? coverUrl = null)
    {
        var style = forceStyle ?? _cfg.Config.Appearance.SplashStyle;
        if (style == "silent") return null;
        try
        {
            return System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                var w = new SplashWindow(style, _cfg.Config.Appearance.AccentColor, gameTitle, coverUrl);
                w.Cancelled += onCancel;
                w.SetPills(pills);
                w.Show();
                w.UpdateStage("Подготовка запуска...", sub, 8);
                return w;
            });
        }
        catch { return null; }
    }

    private static void CloseSplashNow(SplashWindow? sp)
    {
        if (sp == null) return;
        try { System.Windows.Application.Current.Dispatcher.Invoke(() => { try { sp.Close(); } catch { } }); } catch { }
    }

    private void RunLaunchHooks()
    {
        foreach (var h in _cfg.Config.Integrations.Hooks.Where(x => x.Enabled && !string.IsNullOrWhiteSpace(x.Path)))
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    if (h.DelayMs > 0) await Task.Delay(h.DelayMs);
                    var p = Process.Start(new ProcessStartInfo(h.Path, h.Arguments ?? "") { UseShellExecute = true });
                    if (p != null && h.AutoCloseOnExit) _mon.TrackHookProcess(p);
                    _log.Info("Hooks", $"Executed launch hook '{h.Name}'");
                }
                catch (Exception ex) { _log.Warn("Hooks", $"Hook '{h.Name}' failed: {ex.Message}"); }
            });
        }
    }

    public int KillAllRoblox()
    {
        var procs = Process.GetProcessesByName("RobloxPlayerBeta");
        var killed = 0;
        foreach (var p in procs)
        {
            try { p.Kill(true); killed++; } catch { }
            finally { p.Dispose(); }
        }
        _opt.RestoreSessionTweaks();
        _log.Warn("Launcher", $"Terminated {killed} Roblox process(es)");
        return killed;
    }

    // Register AetherStrap as HKCU roblox-player: URI handler
    public (bool ok, string msg) RegisterProtocolHandler()
    {
        try
        {
            var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "LumiLauncher.exe");
            foreach (var proto in new[] { "roblox-player", "roblox" })
            {
                using var root = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{proto}");
                root?.SetValue("", "URL:Lumi Launcher Roblox Protocol");
                root?.SetValue("URL Protocol", "");
                using var icon = root?.CreateSubKey("DefaultIcon");
                icon?.SetValue("", $"\"{exe}\",0");
                using var cmd = root?.CreateSubKey(@"shell\open\command");
                cmd?.SetValue("", $"\"{exe}\" --protocol \"%1\"");
            }
            _log.Ok("Protocol", "Registered Lumi Launcher as default roblox-player: & roblox: handler");
            return (true, "Protocol handler registered");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public (bool ok, string msg) RestoreOfficialProtocolHandler()
    {
        try
        {
            var official = Directory.Exists(AppPaths.RobloxVersionsDir)
                ? Directory.EnumerateFiles(AppPaths.RobloxVersionsDir, "RobloxPlayerBeta.exe", SearchOption.AllDirectories).FirstOrDefault()
                : null;
            if (string.IsNullOrEmpty(official))
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\roblox-player", false);
                return (true, "Removed Lumi Launcher protocol override");
            }
            using var cmd = Registry.CurrentUser.CreateSubKey(@"Software\Classes\roblox-player\shell\open\command");
            cmd?.SetValue("", $"\"{official}\" %1");
            _log.Ok("Protocol", $"Restored official handler -> {official}");
            return (true, "Restored official Roblox protocol");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public object GetProtocolStatus()
    {
        try
        {
            using var cmd = Registry.CurrentUser.OpenSubKey(@"Software\Classes\roblox-player\shell\open\command");
            var val = cmd?.GetValue("")?.ToString() ?? "";
            var registered = val.Contains("LumiLauncher", StringComparison.OrdinalIgnoreCase) || val.Contains("ZeroLauncher", StringComparison.OrdinalIgnoreCase) || val.Contains("AetherStrap", StringComparison.OrdinalIgnoreCase);
            return new { registered, command = val };
        }
        catch { return new { registered = false, command = "" }; }
    }

    public void SetStartWithWindows(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (enable)
            {
                var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "LumiLauncher.exe");
                key?.SetValue("LumiLauncher", $"\"{exe}\" --minimized");
                key?.DeleteValue("ZeroLauncher", false);
                key?.DeleteValue("AetherStrap", false);
            }
            else
            {
                key?.DeleteValue("LumiLauncher", false);
                key?.DeleteValue("ZeroLauncher", false);
                key?.DeleteValue("AetherStrap", false);
            }
        }
        catch { }
    }

    public (bool ok, string msg) CreateDesktopShortcut()
    {
        try
        {
            var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "LumiLauncher.exe");
            var lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Lumi Launcher.lnk");
            var ps = $"$s=(New-Object -COM WScript.Shell).CreateShortcut('{lnk.Replace("'", "''")}');$s.TargetPath='{exe.Replace("'", "''")}';$s.IconLocation='{exe.Replace("'", "''")},0';$s.WorkingDirectory='{Path.GetDirectoryName(exe)!.Replace("'", "''")}';$s.Description='Lumi Launcher — Roblox';$s.Save()";
            using var p = Process.Start(new ProcessStartInfo("powershell", $"-NoProfile -Command \"{ps}\"") { CreateNoWindow = true, UseShellExecute = false });
            p?.WaitForExit(3000);
            _log.Ok("System", "Created Desktop shortcut");
            return (true, lnk);
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    // Complete clean uninstall: registry, startup, shortcuts, AppData & self-exit
    public (bool ok, string msg) UninstallSelf(bool removeUserData = true, bool restoreProtocol = true)
    {
        try
        {
            if (restoreProtocol) RestoreOfficialProtocolHandler();
            SetStartWithWindows(false);

            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LumiLauncher", false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\ZeroLauncher", false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\AetherStrap", false); } catch { }

            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            foreach (var f in new[] { "Lumi Launcher.lnk", "Zero Launcher.lnk", "AetherStrap.lnk", "AetherStrap.bat" })
                try { var p = Path.Combine(desktop, f); if (File.Exists(p)) File.Delete(p); } catch { }

            var programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            foreach (var dir in new[] { Path.Combine(programs, "Lumi Launcher"), Path.Combine(programs, "Zero Launcher"), Path.Combine(programs, "AetherStrap") })
                try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }

            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var lumiDir = Path.Combine(local, "LumiLauncher");
            var zeroDir = Path.Combine(local, "ZeroLauncher");
            var aetherDir = Path.Combine(local, "AetherStrap");
            var currentExe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "LumiLauncher.exe");
            var currentDir = Path.GetDirectoryName(currentExe) ?? "";
            var removeCurrentDir = currentDir.StartsWith(local, StringComparison.OrdinalIgnoreCase);

            var batPath = Path.Combine(Path.GetTempPath(), $"lumi_uninstall_{Guid.NewGuid():N}.bat");
            var lines = new List<string>
            {
                "@echo off",
                "chcp 65001 >nul",
                "timeout /t 2 /nobreak >nul",
                "taskkill /F /IM LumiLauncher.exe >nul 2>&1",
                "taskkill /F /IM ZeroLauncher.exe >nul 2>&1",
                "taskkill /F /IM AetherStrap.exe >nul 2>&1",
                $"rmdir /s /q \"{lumiDir}\" >nul 2>&1",
                $"rmdir /s /q \"{zeroDir}\" >nul 2>&1"
            };
            if (removeUserData) lines.Add($"rmdir /s /q \"{aetherDir}\" >nul 2>&1");
            if (removeCurrentDir) lines.Add($"rmdir /s /q \"{currentDir}\" >nul 2>&1");
            lines.Add("del \"%~f0\" >nul 2>&1");

            File.WriteAllLines(batPath, lines, System.Text.Encoding.UTF8);
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{batPath}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });
            _log.Warn("System", "Scheduled complete uninstall of Zero Launcher");
            return (true, "Удаление запущено");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public void Dispose() => SyncMultiInstanceMutex(false);
}
