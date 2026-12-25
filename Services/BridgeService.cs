using System.Diagnostics;
using System.IO;
using System.Text.Json;
using AetherStrap.Models;

namespace AetherStrap.Services;

public sealed class BridgeService
{
    private readonly ConfigService _cfg;
    private readonly RobloxApiService _api;
    private readonly VersionService _ver;
    private readonly FFlagService _fflags;
    private readonly FontService _fonts;
    private readonly ModService _mods;
    private readonly OptimizerService _opt;
    private readonly LauncherService _launcher;
    private readonly SessionMonitorService _mon;
    private readonly DiscordRpcService _rpc;
    private readonly AccountService _accounts;
    private readonly UpdateService _updater;
    private readonly GameChartsService _charts;
    private readonly PrivateServersService _privateServers;
    private readonly BackupService _backups;
    private readonly LogService _log;

    public Func<string, string, string?>? PickFileDialog;
    public Action<string>? WindowAction;

    public BridgeService(
        ConfigService cfg, RobloxApiService api, VersionService ver,
        FFlagService fflags, FontService fonts, ModService mods,
        OptimizerService opt, LauncherService launcher, SessionMonitorService mon,
        DiscordRpcService rpc, AccountService accounts, UpdateService updater, GameChartsService charts, PrivateServersService privateServers, BackupService backups, LogService log)
    {
        _cfg = cfg; _api = api; _ver = ver; _fflags = fflags;
        _fonts = fonts; _mods = mods; _opt = opt; _launcher = launcher;
        _mon = mon; _rpc = rpc; _accounts = accounts; _updater = updater; _charts = charts; _privateServers = privateServers; _backups = backups; _log = log;
        _accounts.AutoRelaunchRequested += HandleAutoRelaunchAsync;
    }

    private async Task HandleAutoRelaunchAsync(string accId, string rawLink, long placeId, string jobId)
    {
        try
        {
            await Task.Delay(3000);
            if (!_cfg.Config.Integrations.AutoRelaunchCrashed) return;
            var effLink = !string.IsNullOrWhiteSpace(rawLink) ? rawLink : _accounts.GetAccountDefaultLink(accId);
            var (usePid, useLinkCode, useJob, shareCode) = string.IsNullOrWhiteSpace(effLink)
                ? (placeId, "", jobId, "")
                : AccountService.ParseTargetLink(effLink);
            if (usePid <= 0 && placeId > 0) usePid = placeId;
            if (string.IsNullOrEmpty(useJob) && !string.IsNullOrEmpty(jobId)) useJob = jobId;
            string useAccessCode = "";
            if (!string.IsNullOrEmpty(shareCode) || !string.IsNullOrEmpty(useLinkCode))
            {
                var rr = await _accounts.ResolvePrivateServerAsync(accId, effLink);
                if (rr.ok) { usePid = rr.placeId; useLinkCode = rr.linkCode; useAccessCode = rr.accessCode; }
            }
            var (tok, ticket, _) = await _accounts.GetAuthTicketAsync(accId);
            if (!tok) return;
            _accounts.ClearRobloxCookieCache();
            var uri = AccountService.BuildLaunchUri(ticket, usePid, useLinkCode, useJob, useAccessCode);
            var lr = await _launcher.LaunchRobloxAsync(rawProtocolUri: uri, skipPrep: true, silent: true);
            if (lr.ok)
            {
                string gName = "";
                if (usePid > 0) { try { gName = (await _api.GetGameDetailsAsync(usePid)).name; } catch { } }
                _accounts.TrackLaunchedPid(lr.pid, accId, usePid, gName);
            }
        }
        catch { }
    }

    public async Task<object?> DispatchAsync(string method, JsonElement payload)
    {
        switch (method)
        {
            // Window chrome
            case "window.drag": WindowAction?.Invoke("drag"); return new { ok = true };
            case "window.resize": WindowAction?.Invoke("resize:" + GetStr(payload, "dir")); return new { ok = true };
            case "window.minimize": WindowAction?.Invoke("minimize"); return new { ok = true };
            case "window.maximize": WindowAction?.Invoke("maximize"); return new { ok = true };
            case "window.close": WindowAction?.Invoke("close"); return new { ok = true };
            case "window.toTray": WindowAction?.Invoke("tray"); return new { ok = true };
            case "window.uiReady": WindowAction?.Invoke("uiReady"); return new { ok = true };
            case "window.exitApp": WindowAction?.Invoke("exit"); return new { ok = true };
            case "window.icon": WindowAction?.Invoke("icon:" + GetStr(payload, "variant", "light")); return new { ok = true };
            case "window.borderColor":
            {
                var col = GetStr(payload, "color", "#282832");
                var bg = GetStr(payload, "bg", "");
                var light = GetBool(payload, "isLight", false) ? "1" : "0";
                WindowAction?.Invoke($"border:{col}|{bg}|{light}");
                return new { ok = true };
            }

            // Bootstrap state
            case "app.init":
                var showWhatsNew = !string.Equals(_cfg.Config.System.LastSeenVersion, UpdateService.CurrentVersion, StringComparison.OrdinalIgnoreCase);
                if (showWhatsNew)
                {
                    _cfg.Config.System.LastSeenVersion = UpdateService.CurrentVersion;
                    _cfg.Save();
                }
                return new
                {
                    config = _cfg.Config,
                    specs = _opt.DetectHardware(),
                    session = _mon.State,
                    protocol = _launcher.GetProtocolStatus(),
                    multiInstanceActive = _launcher.IsMultiInstanceActive,
                    activeVersionDir = _ver.GetActiveVersionDir(),
                    systemRegisteredHash = _ver.GetSystemRegisteredVersion(),
                    installedVersions = _ver.GetInstalledVersions(),
                    recentLogs = _log.GetRecent(),
                    paths = new { baseDir = AppPaths.BaseDir, modsDir = AppPaths.ModsDir, versionsDir = AppPaths.VersionsDir, fontsDir = AppPaths.FontsDir },
                    whatsNew = showWhatsNew ? new { version = UpdateService.CurrentVersion, items = UpdateService.GetDetailedChangelog() } : null
                };
            case "app.changelog":
                return new { version = UpdateService.CurrentVersion, items = UpdateService.GetDetailedChangelog() };

            case "config.save":
            {
                var updated = JsonSerializer.Deserialize<AppConfig>(payload.GetRawText(), ConfigService.JsonOpts);
                if (updated != null)
                {
                    _cfg.Update(updated);
                    _launcher.SyncMultiInstanceMutex(updated.Integrations.MultiInstance);
                    _launcher.SetStartWithWindows(updated.System.StartWithWindows);
                    if (!updated.Integrations.DiscordRpcEnabled) _rpc.ClearActivity();
                    else _rpc.UpdateActivity(_mon.State);
                }
                return new { ok = true };
            }
            case "config.export": return new { ok = true, json = _cfg.ExportJson() };
            case "config.import":
            {
                var ok = _cfg.ImportJson(GetStr(payload, "json"), out var err);
                return new { ok, error = err, config = _cfg.Config };
            }

            // Versions
            case "versions.catalog":
                return await _ver.GetCombinedCatalogAsync(GetBool(payload, "force"));
            case "versions.setActive":
            {
                var r = _ver.SetActiveVersion(GetStr(payload, "hash"), GetStr(payload, "source", "aether"));
                if (r.ok && !string.IsNullOrEmpty(r.activePath) && _cfg.Config.Optimizer.Enabled)
                    _opt.ApplyRegistryTweaks(Path.Combine(r.activePath, "RobloxPlayerBeta.exe"));
                return new { ok = r.ok, message = r.message, activeDir = r.activePath, systemRegisteredHash = _ver.GetSystemRegisteredVersion() };
            }
            case "versions.download":
            {
                var res = await _ver.DownloadVersionAsync(GetStr(payload, "hash"), GetBool(payload, "activate", true));
                return new { ok = res.ok, message = res.message, path = res.path };
            }
            case "versions.cancel": _ver.CancelDownload(); return new { ok = true };
            case "versions.clearPartial": _ver.ClearPartialDownload(GetStr(payload, "hash")); return new { ok = true };
            case "versions.delete":
            {
                var res = _ver.DeleteInstalledVersion(GetStr(payload, "hash"), GetStr(payload, "source", "aether"));
                return new { ok = res.ok, message = res.msg };
            }
            case "versions.deleteAll":
            {
                var res = _ver.DeleteAllInstalledVersions();
                return new { ok = res.ok, removed = res.removedCount, message = res.message };
            }
            case "versions.verify":
                return _ver.VerifyVersionIntegrity(_ver.GetActiveVersionDir());
            case "versions.repair":
                return _ver.RepairActiveVersion();
            case "versions.installerBlock":
            {
                var dir = _ver.GetActiveVersionDir();
                if (payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("block", out _))
                {
                    var r = _ver.ToggleInstallerBlock(dir, GetBool(payload, "block"));
                    return new { ok = r.ok, blocked = r.blocked };
                }
                return new { ok = true, blocked = _ver.IsInstallerBlocked(dir) };
            }
            case "versions.pingMirrors":
                return await _api.BenchmarkMirrorsAsync();

            // FastFlags
            case "fflags.compile":
                return new { flags = _fflags.BuildEffectiveFlags(GetLong(payload, "placeId")) };
            case "fflags.apply":
            {
                var res = _fflags.ApplyToVersion(_ver.GetActiveVersionDir());
                return new { ok = res.ok, count = res.count, path = res.path };
            }
            case "fflags.validate":
                return _fflags.ValidateRawJson(GetStr(payload, "json"));

            // Fonts Studio
            case "fonts.list":
                return new
                {
                    installed = _fonts.ScanAllFonts(),
                    online = FontService.OnlineLibrary,
                    families = _fonts.GetRobloxFamilies(_ver.GetActiveVersionDir())
                };
            case "fonts.import":
            {
                var file = PickFileDialog?.Invoke("Select Font File (.ttf, .otf)", "Font Files|*.ttf;*.otf");
                if (string.IsNullOrEmpty(file)) return new { ok = false, cancelled = true };
                var res = _fonts.ImportLocalFont(file);
                return new { ok = res.ok, item = res.item, error = res.error };
            }
            case "fonts.download":
            {
                var res = await _fonts.DownloadOnlineFontAsync(GetStr(payload, "id"));
                return new { ok = res.ok, item = res.item, error = res.error };
            }
            case "fonts.apply":
            {
                var res = _fonts.ApplyFontsToVersion(_ver.GetActiveVersionDir(), force: true);
                return new { ok = res.ok, patchedCount = res.patchedCount, message = res.message };
            }
            case "fonts.restore":
            {
                var res = _fonts.RestoreOriginalFonts(_ver.GetActiveVersionDir());
                return new { ok = res.ok, message = res.message };
            }

            // Mods & Assets
            case "mods.list": return new { mods = _mods.SyncModFolders(), library = ModService.LibraryCatalog, modsDir = AppPaths.ModsDir };
            case "mods.installLib":
            {
                var res = await _mods.InstallLibraryModAsync(GetStr(payload, "id"), _ver.GetActiveVersionDir());
                return new { ok = res.ok, message = res.message, mods = _mods.GetModsWithConflicts() };
            }
            case "mods.create":
            {
                var res = _mods.CreateModFolder(GetStr(payload, "name"));
                return new { ok = res.ok, message = res.msg, mods = _mods.GetModsWithConflicts() };
            }
            case "mods.importZip":
            {
                var file = PickFileDialog?.Invoke("Import Modpack (.zip)", "ZIP Archives|*.zip");
                if (string.IsNullOrEmpty(file)) return new { ok = false, cancelled = true };
                var res = _mods.ImportModZip(file);
                return new { ok = res.ok, message = res.msg, mods = _mods.GetModsWithConflicts() };
            }
            case "mods.delete":
            {
                var res = _mods.DeleteMod(GetStr(payload, "id"));
                return new { ok = res.ok, message = res.msg, mods = _mods.GetModsWithConflicts() };
            }
            case "mods.apply":
            {
                var res = await _mods.ApplyAllModsAsync(_ver.GetActiveVersionDir(), force: true);
                return new { ok = res.ok, stagedFiles = res.stagedFiles, message = res.message };
            }
            case "mods.previewDeathSound":
            {
                var r = await _mods.PrepareDeathSoundPreviewAsync();
                return new { ok = r.ok, url = r.url, message = r.message };
            }
            case "mods.pickAsset":
            {
                var kind = GetStr(payload, "kind");
                var (title, filter) = kind switch
                {
                    "sound" => ("Select Death Sound (.ogg, .wav, .mp3)", "Audio Files|*.ogg;*.wav;*.mp3"),
                    "cursor" => ("Select Cursor PNG", "PNG Images|*.png"),
                    "shiftlock" => ("Select Shiftlock Icon PNG", "PNG Images|*.png"),
                    "wallpaper" => ("Select Wallpaper Image", "Images|*.png;*.jpg;*.jpeg;*.webp"),
                    "hook" => ("Select Executable / Script", "Executables|*.exe;*.bat;*.cmd;*.ps1;*.ahk|All Files|*.*"),
                    _ => ("Select File", "All Files|*.*")
                };
                var file = PickFileDialog?.Invoke(title, filter);
                if (kind == "wallpaper" && !string.IsNullOrEmpty(file) && File.Exists(file))
                {
                    var ext = Path.GetExtension(file);
                    var dst = Path.Combine(AppPaths.AssetsDir, "wallpaper" + ext);
                    File.Copy(file, dst, true);
                    return new { ok = true, path = "https://aetherassets.local/wallpaper" + ext + "?v=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
                }
                return new { ok = !string.IsNullOrEmpty(file), path = file ?? "" };
            }

            // Auto-Optimizer
            case "optimizer.scan": return _opt.DetectHardware(GetBool(payload, "force"));
            case "optimizer.autoProfile":
            {
                var vd = _ver.GetActiveVersionDir();
                var exe = string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe");
                var prof = GetStr(payload, "profile", "auto");
                var snap = _backups.CreateSnapshot($"before_{prof}", exe, prof);
                var res = _opt.ApplyAutoOptimizeProfile(prof, vd);
                return new { ok = true, profile = prof, snapshot = snap, data = res, config = _cfg.Config, targetFps = _cfg.Config.FFlags.Presets.FpsCap };
            }
            case "optimizer.applyLive":
            {
                var vd = _ver.GetActiveVersionDir();
                var exe = string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe");
                _backups.CreateSnapshot("before_apply", exe, _cfg.Config.Optimizer.Profile);
                _opt.ApplyWindowsGamingTweaks();
                if (!string.IsNullOrEmpty(exe))
                    _opt.ApplyRegistryTweaks(exe);
                var count = _opt.ApplyLiveProcessTweaks();
                return new { ok = true, appliedProcesses = count, timerActive = _opt.IsTimerResolutionActive, audit = _opt.GetOptimizationAudit(vd), snapshots = _backups.ListSnapshots() };
            }
            case "optimizer.setDns":
            {
                var vd = _ver.GetActiveVersionDir();
                var exe = string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe");
                _backups.CreateSnapshot("before_dns", exe, _cfg.Config.Optimizer.Profile);
                return _opt.SetDnsPreset(GetStr(payload, "preset", "auto"));
            }
            case "optimizer.mmcss":
            {
                var vd = _ver.GetActiveVersionDir();
                var exe = string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe");
                _backups.CreateSnapshot("before_mmcss", exe, _cfg.Config.Optimizer.Profile);
                return _opt.ApplyMmcssGamingTweaks();
            }
            case "optimizer.qos":
            {
                var vd = _ver.GetActiveVersionDir();
                var exe = string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe");
                _backups.CreateSnapshot("before_qos", exe, _cfg.Config.Optimizer.Profile);
                var en = GetBool(payload, "enabled", true);
                _cfg.Config.Optimizer.RobloxQosDscp46 = en;
                _cfg.Save();
                return _opt.ApplyQosDscp46(exe, en);
            }
            case "optimizer.deliveryOpt":
            {
                var vd = _ver.GetActiveVersionDir();
                var exe = string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe");
                _backups.CreateSnapshot("before_delivery_opt", exe, _cfg.Config.Optimizer.Profile);
                var dis = GetBool(payload, "disable", true);
                _cfg.Config.Optimizer.DisableDeliveryOptP2p = dis;
                _cfg.Save();
                return _opt.ApplyDeliveryOptP2p(dis);
            }
            case "optimizer.wifiPower":
            {
                var vd = _ver.GetActiveVersionDir();
                var exe = string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe");
                _backups.CreateSnapshot("before_wifi_power", exe, _cfg.Config.Optimizer.Profile);
                var en = GetBool(payload, "enabled", true);
                _cfg.Config.Optimizer.WifiMaxPerf = en;
                _cfg.Save();
                return _opt.ApplyWifiPowerMaxPerf(en);
            }
            case "optimizer.coreParking":
            {
                var vd = _ver.GetActiveVersionDir();
                var exe = string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe");
                _backups.CreateSnapshot("before_core_parking", exe, _cfg.Config.Optimizer.Profile);
                var dis = GetBool(payload, "disable", true);
                _cfg.Config.Optimizer.DisableCoreParking = dis;
                _cfg.Save();
                return _opt.ApplyCoreParking(dis);
            }
            case "optimizer.weakVisuals":
            {
                var vd = _ver.GetActiveVersionDir();
                var exe = string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe");
                _backups.CreateSnapshot("before_visuals", exe, _cfg.Config.Optimizer.Profile);
                var dis = GetBool(payload, "disable", true);
                _cfg.Config.Optimizer.DisableWinTransparency = dis;
                _cfg.Save();
                return _opt.ApplyWeakLaptopVisuals(dis);
            }
            case "backup.list":
            {
                var (adapter, dns) = BackupService.GetPrimaryAdapterDns();
                return new { snapshots = _backups.ListSnapshots(), isAdmin = BackupService.IsAdmin(), adapter, currentDns = dns };
            }
            case "backup.create":
            {
                var vd = _ver.GetActiveVersionDir();
                var exe = string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe");
                var snap = _backups.CreateSnapshot(GetStr(payload, "label", "Ручной снапшот"), exe, _cfg.Config.Optimizer.Profile);
                return new { ok = true, snapshot = snap, snapshots = _backups.ListSnapshots() };
            }
            case "backup.rollback":
            {
                var r = _backups.RollbackSnapshot(GetStr(payload, "id"));
                return new { ok = r.ok, message = r.message, snapshots = _backups.ListSnapshots() };
            }
            case "backup.restoreDefaults":
            {
                var vd = _ver.GetActiveVersionDir();
                var exe = string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe");
                _backups.CreateSnapshot("before_restore_defaults", exe, "default");
                var r = _backups.RestoreWindowsDefaults(exe);
                return new { ok = r.ok, message = r.message, snapshots = _backups.ListSnapshots() };
            }
            case "backup.createRestorePoint":
            {
                var r = _backups.CreateWindowsRestorePoint(GetStr(payload, "description", "Lumi Launcher Backup"));
                return new { ok = r.ok, needsAdmin = r.needsAdmin, message = r.message };
            }
            case "optimizer.audit": return _opt.GetOptimizationAudit(_ver.GetActiveVersionDir());
            case "optimizer.trimRam": return _opt.TrimRobloxMemoryNow();
            case "optimizer.benchDns": return new { dns = await _opt.BenchmarkDnsAsync() };
            case "optimizer.flushDns": return _opt.FlushDnsNow();
            case "optimizer.tcpTweaks": return _opt.ApplyTcpTweaks(GetBool(payload, "reset"));
            case "optimizer.resetCompat":
            {
                var vd = _ver.GetActiveVersionDir();
                return _opt.ResetRobloxCompatFlags(string.IsNullOrEmpty(vd) ? "" : Path.Combine(vd, "RobloxPlayerBeta.exe"));
            }
            case "optimizer.scanShaders": return _opt.ScanShaderCache();
            case "optimizer.cleanShaders": return _opt.CleanShaderCache();
            case "optimizer.scanCache": return _opt.ScanRobloxCache();
            case "optimizer.cleanCache": return _opt.CleanRobloxCache();
            case "optimizer.fixImages":
            {
                var r = _opt.FixRobloxImages(_ver.GetActiveVersionDir(), true);
                _fflags.ApplyToVersion(_ver.GetActiveVersionDir());
                return r;
            }
            case "optimizer.fixHostsCdn":
                return await _opt.FixHostsCdnAsync(GetStr(payload, "mode", "clean"));
            case "optimizer.fixNetwork":
            {
                var r = _opt.FixRobloxNetwork();
                _fflags.ApplyToVersion(_ver.GetActiveVersionDir());
                return r;
            }
            case "optimizer.diagnoseNetwork":
            {
                var r = await _opt.DiagnoseAndBoostNetworkAsync();
                _fflags.ApplyToVersion(_ver.GetActiveVersionDir());
                return r;
            }
            case "optimizer.fixCrashes":
            {
                var dir = _ver.GetActiveVersionDir();
                var r = _opt.FixRobloxCrashes(dir);
                _fflags.ApplyToVersion(dir);
                return r;
            }
            case "optimizer.fixAll":
            {
                var dir = _ver.GetActiveVersionDir();
                var r = _opt.FixAllRoblox(dir);
                _fflags.ApplyToVersion(dir);
                return r;
            }
            case "overlay.sync":
                WindowAction?.Invoke("overlaySync");
                return new { ok = true };
            case "servers.proxyImage":
            {
                var url = GetStr(payload, "url");
                if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    return new { ok = false, dataUrl = "" };
                if (_imgProxyCache.TryGetValue(url, out var cached))
                    return new { ok = true, dataUrl = cached };

                var candidates = url.Contains("rbxcdn.com", StringComparison.OrdinalIgnoreCase)
                    ? new[] { $"https://wsrv.nl/?url={Uri.EscapeDataString(url)}&n=-1", url }
                    : new[] { url, $"https://wsrv.nl/?url={Uri.EscapeDataString(url)}&n=-1" };

                foreach (var target in candidates)
                {
                    try
                    {
                        using var cts = new CancellationTokenSource(6000);
                        using var resp = await _api.RawHttp.GetAsync(target, cts.Token);
                        if (!resp.IsSuccessStatusCode) continue;
                        var bytes = await resp.Content.ReadAsByteArrayAsync(cts.Token);
                        if (bytes.Length <= 64) continue;
                        var mime = DetectImageMime(bytes, resp.Content.Headers.ContentType?.MediaType);
                        var dataUrl = $"data:{mime};base64," + Convert.ToBase64String(bytes);
                        if (_imgProxyCache.Count > 250) _imgProxyCache.Clear();
                        _imgProxyCache[url] = dataUrl;
                        return new { ok = true, dataUrl };
                    }
                    catch { }
                }
                return new { ok = false, dataUrl = "" };
            }
            case "optimizer.ecosystem": return _opt.ScanPcEcosystem(_ver.GetActiveVersionDir());
            case "optimizer.importExternal":
            {
                var r = _opt.ImportFromExternalLauncher(GetStr(payload, "source"));
                _mods.SyncModFolders();
                return new { ok = r.ok, message = r.message, config = _cfg.Config };
            }
            case "optimizer.procAction":
            {
                var ok = _opt.ManageProcess((int)GetLong(payload, "pid"), GetStr(payload, "action"));
                return new { ok };
            }
            case "optimizer.farmPriority":
                return _opt.SetAllRobloxPriority(GetStr(payload, "mode", "low"));
            case "optimizer.multiAccountOpt":
            {
                var enabled = GetBool(payload, "enabled", _cfg.Config.Optimizer.MultiAccountOptEnabled);
                _cfg.Config.Optimizer.MultiAccountOptEnabled = enabled;
                _cfg.Save();
                if (enabled) _opt.StartMultiAccountOptimizer();
                else _opt.StopMultiAccountOptimizer(restoreNormalPriority: true);
                var verDir = _ver.GetActiveVersionDir();
                if (!string.IsNullOrEmpty(verDir))
                    _fflags.ApplyToVersion(verDir);
                return new
                {
                    ok = true,
                    enabled,
                    message = enabled
                        ? "Оптимизация мультиаккаунта включена (PostFX/тени выкл, Idle, RAM trim 60с)"
                        : "Оптимизация мультиаккаунта выключена, приоритет Roblox возвращён в Normal"
                };
            }

            // Launcher, Servers & Games
            case "launcher.play":
            {
                var pidArg = GetLong(payload, "placeId");
                var res = await _launcher.LaunchRobloxAsync(
                    GetStr(payload, "uri"),
                    pidArg,
                    GetStr(payload, "jobId"),
                    GetStr(payload, "privateCode"),
                    GetBool(payload, "safeMode"));
                if (res.ok && res.pid > 0 && pidArg > 0)
                    _accounts.TrackLaunchedPid(res.pid, "", pidArg, "");
                return new { ok = res.ok, message = res.message, pid = res.pid };
            }
            case "launcher.killAll":
                _accounts.ClearAllLaunchTargets();
                return new { ok = true, killed = _launcher.KillAllRoblox() };
            case "launcher.previewSplash":
                _ = _launcher.PreviewSplashAsync();
                return new { ok = true };
            case "updater.preview":
                System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    var sample = new UpdateInfo
                    {
                        Available = true,
                        CurrentVersion = UpdateService.CurrentVersion,
                        LatestVersion = "1.2",
                        SizeBytes = 14_890_000,
                        PublishedAt = DateTime.UtcNow.ToString("O"),
                        ReleaseUrl = $"https://github.com/{UpdateService.RepoOwner}/{UpdateService.RepoName}/releases",
                        Notes = "### Новое\n- **Новое окно обновления** — тема и шрифт лаунчера, мета-бейджи версии/даты/веса и кнопка пропуска версии.\n- **Гибкая типографика** — 100% кириллица (Onest, Golos Text, Manrope, Unbounded) и загрузка своих `.ttf/.otf`.\n\n### Исправления\n- **Discord RPC** — исправлен сбой пайпа и добавлено автоподключение во время игры."
                    };
                    var win = new UpdateWindow(_updater, sample, _cfg.Config.Appearance.AccentColor, isPreview: true, appearance: _cfg.Config.Appearance, cfg: _cfg);
                    win.Show();
                });
                return new { ok = true };
            case "launcher.toggleMulti":
            {
                var en = GetBool(payload, "enabled");
                _cfg.Config.Integrations.MultiInstance = en;
                _cfg.Save();
                var ok = _launcher.SyncMultiInstanceMutex(en);
                return new { ok, active = _launcher.IsMultiInstanceActive };
            }
            case "servers.lookupGame":
            {
                var pid = GetLong(payload, "placeId");
                var (uid, name, creator, playing, thumb) = await _api.GetGameDetailsAsync(pid);
                return new { placeId = pid, universeId = uid, name, creator, playing, thumbnailUrl = thumb };
            }
            case "servers.browse":
            {
                var pid = GetLong(payload, "placeId");
                var sort = GetStr(payload, "sort", "Asc");
                var servers = await _api.GetPublicServersAsync(pid, sort, 30);
                var game = await _api.GetGameDetailsAsync(pid);
                return new { game = new { placeId = pid, name = game.name, creator = game.creator, playing = game.playing, thumbnailUrl = game.thumb }, servers };
            }
            case "servers.hop":
            {
                var pid = GetLong(payload, "placeId");
                var excludeJob = GetStr(payload, "excludeJobId");
                if (pid <= 0) return new { ok = false, message = "Не указан PlaceId" };
                var servers = await _api.GetPublicServersAsync(pid, "Asc", 50);
                var parsed = servers.Select(o =>
                {
                    var el = JsonSerializer.SerializeToElement(o);
                    return (
                        id: el.TryGetProperty("id", out var pi) ? pi.GetString() ?? "" : "",
                        playing: el.TryGetProperty("playing", out var pp) ? pp.GetInt32() : 0,
                        maxPlayers: el.TryGetProperty("maxPlayers", out var pm) ? pm.GetInt32() : 1,
                        ping: el.TryGetProperty("ping", out var pg) ? pg.GetInt32() : 999
                    );
                });
                var best = parsed
                    .Where(s => !string.IsNullOrEmpty(s.id) && s.id != excludeJob && s.playing < s.maxPlayers)
                    .OrderBy(s => s.ping > 0 ? s.ping : 999)
                    .ThenBy(s => s.playing)
                    .FirstOrDefault();
                if (string.IsNullOrEmpty(best.id)) return new { ok = false, message = "Подходящий свободный сервер не найден" };
                var res = await _launcher.LaunchRobloxAsync(placeId: pid, jobId: best.id);
                return new { ok = res.ok, message = res.ok ? $"Переход на сервер ({best.playing}/{best.maxPlayers}, {best.ping}ms)" : res.message, jobId = best.id };
            }
            case "servers.searchGames":
                return new { games = await _api.SearchGamesAsync(GetStr(payload, "query")) };
            case "servers.health":
                return await _api.CheckRobloxHealthAsync();
            case "servers.pingRegions":
                return new { regions = await _api.PingRegionsAsync() };

            // Top Games & Rolimon's Charts
            case "charts.list":
                return await _charts.GetChartsAsync(
                    GetStr(payload, "category", "top-playing-now"),
                    GetBool(payload, "force"),
                    GetStr(payload, "query"),
                    (int)GetLong(payload, "limit", 50));
            case "charts.search":
                return await _charts.SearchAsync(GetStr(payload, "query"));
            case "charts.gameDetails":
                return await _charts.GetGameDetailsAsync(GetLong(payload, "placeId"));

            // Private Servers (rbxservers.xyz open catalog + in-app browser)
            case "privateServers.list":
                return await _privateServers.GetGamesAsync((int)GetLong(payload, "page", 1), GetBool(payload, "force"));
            case "privateServers.search":
                return await _privateServers.SearchGamesAsync(GetStr(payload, "query"));
            case "privateServers.game":
                return await _privateServers.GetGameServersAsync(GetLong(payload, "placeId"), GetBool(payload, "force"));
            case "privateServers.open":
            {
                var url = GetStr(payload, "url");
                var title = GetStr(payload, "title");
                if (!url.StartsWith("https://rbxservers.xyz/", StringComparison.OrdinalIgnoreCase))
                    return new { ok = false, error = "Unsupported URL" };
                _ = System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    var win = new RbxServersWindow(url, title, _launcher)
                    {
                        Owner = System.Windows.Application.Current.MainWindow
                    };
                    win.Show();
                });
                return new { ok = true };
            }

            // Playtime Tracker (RoPro / Steam style, multi-account & live aware)
            case "playtime.get":
                return _accounts.BuildPlaytimePayload(GetStr(payload, "accountKey", "all"));
            case "playtime.deleteGame":
            {
                var pid = GetLong(payload, "placeId");
                var accKey = GetStr(payload, "accountKey", "all");
                if (pid <= 0) return new { ok = false };
                if (accKey != "all" && !string.IsNullOrEmpty(accKey) && _cfg.Config.Playtime.TryGetValue(pid, out var st) && st.ByAccount != null)
                {
                    if (st.ByAccount.Remove(accKey, out var removed))
                        st.TotalSeconds = Math.Max(0, st.TotalSeconds - removed.TotalSeconds);
                    if (st.TotalSeconds <= 0 && st.ByAccount.Count == 0) _cfg.Config.Playtime.Remove(pid);
                    _cfg.Config.History.RemoveAll(h => h.PlaceId == pid && h.AccountKey.Equals(accKey, StringComparison.OrdinalIgnoreCase));
                }
                else
                {
                    _cfg.Config.Playtime.Remove(pid);
                    _cfg.Config.History.RemoveAll(h => h.PlaceId == pid);
                }
                _cfg.Save();
                return new { ok = true };
            }
            case "playtime.refreshMeta":
            {
                var targets = _cfg.Config.Playtime.Values
                    .Where(st => st != null && st.PlaceId > 0 && (string.IsNullOrWhiteSpace(st.IconUrl) || string.IsNullOrWhiteSpace(st.BannerUrl) || string.IsNullOrWhiteSpace(st.Name) || st.Name.StartsWith("Place ")))
                    .ToList();
                int updated = 0;
                using var sem = new SemaphoreSlim(4);
                await Task.WhenAll(targets.Select(async st =>
                {
                    await sem.WaitAsync();
                    try
                    {
                        var (uid, name, creator, _, icon, banner) = await _api.GetGameDetailsWithBannerAsync(st.PlaceId);
                        bool ch = false;
                        if (uid > 0 && st.UniverseId != uid) { st.UniverseId = uid; ch = true; }
                        if (!string.IsNullOrWhiteSpace(name) && !name.Equals("Roblox", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("Place ")) { st.Name = name; ch = true; }
                        if (!string.IsNullOrWhiteSpace(creator)) { st.Creator = creator; ch = true; }
                        if (!string.IsNullOrWhiteSpace(icon)) { st.IconUrl = icon; ch = true; }
                        if (!string.IsNullOrWhiteSpace(banner)) { st.BannerUrl = banner; ch = true; }
                        if (ch)
                        {
                            Interlocked.Increment(ref updated);
                            foreach (var h in _cfg.Config.History)
                            {
                                if (h.PlaceId == st.PlaceId)
                                {
                                    if (!string.IsNullOrWhiteSpace(st.Name) && !st.Name.StartsWith("Place ")) h.GameName = st.Name;
                                    if (!string.IsNullOrWhiteSpace(st.IconUrl)) h.ThumbnailUrl = st.IconUrl;
                                }
                            }
                        }
                    }
                    finally { sem.Release(); }
                }));
                if (updated > 0) _cfg.Save();
                return new { ok = true, updated };
            }

            case "snapshots.list":
                return new { snapshots = _cfg.ListSnapshots() };
            case "snapshots.create":
            {
                var r = _cfg.CreateSnapshot(GetStr(payload, "name"));
                return new { ok = r.ok, file = r.file, snapshots = _cfg.ListSnapshots() };
            }
            case "snapshots.restore":
            {
                var r = _cfg.RestoreSnapshot(GetStr(payload, "file"));
                return new { ok = r.ok, error = r.error, config = _cfg.Config };
            }
            case "snapshots.delete":
                return new { ok = _cfg.DeleteSnapshot(GetStr(payload, "file")), snapshots = _cfg.ListSnapshots() };
            case "discord.reconnect":
                return new { connected = _rpc.TryConnect() };

            // GitHub Releases Auto-Updater
            case "update.check":
                return await _updater.CheckForUpdateAsync();
            case "update.install":
            {
                var r = await _updater.DownloadAndApplyAsync(GetStr(payload, "url"), GetBool(payload, "isZip", true));
                if (r.ok) _ = Task.Delay(700).ContinueWith(_ => System.Windows.Application.Current.Dispatcher.Invoke(() => System.Windows.Application.Current.Shutdown(0)));
                return new { ok = r.ok, message = r.message };
            }

            // Multi-Account Manager & Active Sessions
            case "accounts.list":
                return new { accounts = _accounts.GetPublicList(), sessions = _accounts.GetActiveSessionsSnapshot(), multiActive = _launcher.IsMultiInstanceActive };
            case "accounts.sessions":
                return new { sessions = _accounts.GetActiveSessionsSnapshot() };
            case "accounts.sessionFocus":
                return new { ok = _accounts.FocusSession((int)GetLong(payload, "pid")) };
            case "accounts.sessionMinimize":
                return new { ok = _accounts.MinimizeSession((int)GetLong(payload, "pid")) };
            case "accounts.sessionMinimizeAll":
                return new { ok = true, count = _accounts.MinimizeAllSessions() };
            case "accounts.monitors":
                return new { monitors = _accounts.GetMonitors() };
            case "accounts.sessionTile":
            {
                var ic = _cfg.Config.Integrations;
                var cols = (int)GetLong(payload, "cols", ic.TileCols);
                var rows = (int)GetLong(payload, "rows", ic.TileRows);
                var mon = (int)GetLong(payload, "monitor", ic.TileMonitor);
                var borderless = GetBool(payload, "borderless", ic.TileBorderless);
                var topMost = GetBool(payload, "topMost", ic.TileTopMost);
                var gap = (int)GetLong(payload, "gap", ic.TileGap);
                if (GetBool(payload, "save", false))
                {
                    ic.TileCols = cols; ic.TileRows = rows; ic.TileMonitor = mon;
                    ic.TileBorderless = borderless; ic.TileTopMost = topMost; ic.TileGap = gap;
                    _cfg.Save();
                }
                return new { ok = true, count = _accounts.TileSessions(cols, rows, mon, borderless, topMost, gap) };
            }
            case "accounts.updateMeta":
            {
                var ok = _accounts.UpdateAccountMeta(GetStr(payload, "id"), GetStr(payload, "group"), GetStr(payload, "note"), GetStr(payload, "defaultLink"));
                return new { ok, accounts = _accounts.GetPublicList() };
            }
            case "accounts.checkCookies":
            {
                var (chk, val, exp) = await _accounts.CheckAllCookiesAsync();
                return new { ok = true, checkedCount = chk, validCount = val, expiredCount = exp, accounts = _accounts.GetPublicList(), message = exp > 0 ? $"Проверено {chk}: активных {val}, истёкших {exp}" : $"Все {val} токенов активны" };
            }
            case "accounts.addCookiesBulk":
            {
                var raw = GetStr(payload, "cookies");
                var (added, failed, err) = await _accounts.BulkAddCookiesAsync(raw);
                return new { ok = added > 0, added, failed, message = added > 0 ? $"Добавлено: {added}" + (failed > 0 ? $", ошибок: {failed}" : "") : (string.IsNullOrEmpty(err) ? "Токены не найдены" : err), accounts = _accounts.GetPublicList() };
            }
            case "accounts.presetsSave":
            {
                var name = GetStr(payload, "name").Trim();
                if (string.IsNullOrWhiteSpace(name)) return new { ok = false, message = "Введите название пресета" };
                var pids = new List<string>();
                if (payload.TryGetProperty("accountIds", out var pa) && pa.ValueKind == JsonValueKind.Array)
                    foreach (var el in pa.EnumerateArray()) { var s = el.GetString(); if (!string.IsNullOrEmpty(s)) pids.Add(s); }
                if (pids.Count == 0) return new { ok = false, message = "Выберите хотя бы один аккаунт" };
                var pr = new FarmPreset
                {
                    Name = name,
                    AccountIds = pids,
                    Link = GetStr(payload, "link").Trim(),
                    AutoTile = GetBool(payload, "autoTile", true),
                    TileBorderless = GetBool(payload, "tileBorderless", _cfg.Config.Integrations.TileBorderless),
                    LaunchDelayMs = Math.Clamp((int)GetLong(payload, "delayMs", 3500), 1000, 15000)
                };
                _cfg.Config.FarmPresets.RemoveAll(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                _cfg.Config.FarmPresets.Insert(0, pr);
                _cfg.Save();
                return new { ok = true, presets = _cfg.Config.FarmPresets, message = $"Пресет «{name}» сохранён" };
            }
            case "accounts.presetsDelete":
            {
                var pid = GetStr(payload, "id");
                _cfg.Config.FarmPresets.RemoveAll(x => x.Id == pid);
                _cfg.Save();
                return new { ok = true, presets = _cfg.Config.FarmPresets };
            }
            case "accounts.sessionClose":
                return new { ok = await _accounts.CloseSessionAsync((int)GetLong(payload, "pid")), sessions = _accounts.GetActiveSessionsSnapshot() };
            case "accounts.sessionRejoin":
            {
                var pid = (int)GetLong(payload, "pid");
                var snap = _accounts.GetActiveSessionsSnapshot().FirstOrDefault(s => s.Pid == pid);
                if (snap == null) return new { ok = false, message = "Сессия не найдена" };
                await _accounts.CloseSessionAsync(pid);
                if (!string.IsNullOrEmpty(snap.AccountId))
                {
                    var (tok, ticket, terr) = await _accounts.GetAuthTicketAsync(snap.AccountId);
                    if (!tok) return new { ok = false, message = terr };
                    _accounts.ClearRobloxCookieCache();
                    var uri = AccountService.BuildLaunchUri(ticket, snap.PlaceId, "", snap.JobId, "");
                    var lr = await _launcher.LaunchRobloxAsync(rawProtocolUri: uri);
                    if (lr.ok) _accounts.TrackLaunchedPid(lr.pid, snap.AccountId, snap.PlaceId, snap.GameName);
                    return new { ok = lr.ok, message = lr.ok ? $"Перезаход: {snap.DisplayName}" : lr.message };
                }
                else
                {
                    var lr = await _launcher.LaunchRobloxAsync(placeId: snap.PlaceId, jobId: string.IsNullOrEmpty(snap.JobId) ? null : snap.JobId);
                    return new { ok = lr.ok, message = lr.ok ? "Перезаход выполнен" : lr.message };
                }
            }
            case "accounts.add":
            {
                var quick = GetBool(payload, "quick", false);
                var cookie = await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
                {
                    var mw = System.Windows.Application.Current.MainWindow;
                    var win = new AccountLoginWindow(quick);
                    if (mw != null && mw.IsVisible) win.Owner = mw;
                    win.Show();
                    win.Activate();
                    return await win.ResultTask;
                }).Task.Unwrap();
                if (string.IsNullOrEmpty(cookie)) return new { ok = false, cancelled = true, message = "Вход отменён" };
                var res = await _accounts.AddFromCookieAsync(cookie);
                return new { ok = res.ok, message = res.message, accounts = _accounts.GetPublicList() };
            }
            case "accounts.addCookie":
            {
                var cookie = GetStr(payload, "cookie");
                var res = await _accounts.AddFromCookieAsync(cookie);
                return new { ok = res.ok, message = res.message, accounts = _accounts.GetPublicList() };
            }
            case "accounts.remove":
                _accounts.Remove(GetStr(payload, "id"));
                return new { ok = true, accounts = _accounts.GetPublicList() };
            case "accounts.resetTime":
                _accounts.ResetPlaytime(GetStr(payload, "id"));
                return new { ok = true, accounts = _accounts.GetPublicList() };
            case "accounts.launch":
            {
                var rawLink = GetStr(payload, "link");
                var delayMs = Math.Clamp((int)GetLong(payload, "delayMs", 3500), 1000, 15000);
                var autoTile = GetBool(payload, "autoTile", false);
                var (globalPid, globalPriv, globalJob, globalShare) = string.IsNullOrWhiteSpace(rawLink)
                    ? (0L, "", "", "")
                    : AccountService.ParseTargetLink(rawLink);
                if (!string.IsNullOrWhiteSpace(rawLink) && globalPid <= 0 && string.IsNullOrEmpty(globalShare))
                    return new { ok = false, message = "Неверная ссылка на игру или приватный сервер (или оставьте пустым)" };

                var ids = new List<string>();
                if (payload.TryGetProperty("ids", out var arr) && arr.ValueKind == JsonValueKind.Array)
                    foreach (var el in arr.EnumerateArray()) { var s = el.GetString(); if (!string.IsNullOrEmpty(s)) ids.Add(s); }
                else
                {
                    var one = GetStr(payload, "id");
                    if (!string.IsNullOrEmpty(one)) ids.Add(one);
                }
                if (ids.Count == 0) return new { ok = false, message = "Выберите хотя бы один аккаунт" };

                if (ids.Count > 1 || _cfg.Config.Integrations.MultiInstance)
                {
                    _cfg.Config.Integrations.MultiInstance = true;
                    _cfg.Save();
                    _launcher.SyncMultiInstanceMutex(true);
                }

                int started = 0;
                string lastErr = "";
                long cachedNamePid = -1;
                string cachedNameVal = "";
                bool isBatch = ids.Count > 1;
                for (int i = 0; i < ids.Count; i++)
                {
                    var accId = ids[i];
                    var effLink = !string.IsNullOrWhiteSpace(rawLink) ? rawLink : _accounts.GetAccountDefaultLink(accId);
                    var (usePid, useLinkCode, useJob, useShare) = string.IsNullOrWhiteSpace(effLink)
                        ? (0L, "", "", "")
                        : (!string.IsNullOrWhiteSpace(rawLink) ? (globalPid, globalPriv, globalJob, globalShare) : AccountService.ParseTargetLink(effLink));
                    string useAccessCode = "";
                    if (!string.IsNullOrEmpty(useShare) || !string.IsNullOrEmpty(useLinkCode))
                    {
                        var rr = await _accounts.ResolvePrivateServerAsync(accId, effLink);
                        if (rr.ok)
                        {
                            usePid = rr.placeId;
                            useLinkCode = rr.linkCode;
                            useAccessCode = rr.accessCode;
                        }
                        else if (usePid <= 0) { lastErr = rr.error; continue; }
                    }

                    var (tok, ticket, terr) = await _accounts.GetAuthTicketAsync(accId);
                    if (!tok) { lastErr = terr; continue; }
                    _accounts.ClearRobloxCookieCache();
                    var uri = AccountService.BuildLaunchUri(ticket, usePid, useLinkCode, useJob, useAccessCode);
                    var lr = await _launcher.LaunchRobloxAsync(rawProtocolUri: uri, skipPrep: i > 0, silent: isBatch);
                    if (lr.ok)
                    {
                        started++;
                        string gName = "";
                        if (usePid > 0)
                        {
                            if (usePid == cachedNamePid) gName = cachedNameVal;
                            else
                            {
                                try { gName = (await _api.GetGameDetailsAsync(usePid)).name; cachedNamePid = usePid; cachedNameVal = gName; } catch { }
                            }
                        }
                        _accounts.TrackLaunchedPid(lr.pid, accId, usePid, gName);
                        _accounts.RegisterLaunchTarget(accId, effLink, usePid, useJob);
                        if (isBatch && i + 1 < ids.Count)
                            await LauncherService.WaitForProcessReadyAsync(lr.pid, Math.Max(delayMs, 3500), 9500);
                    }
                    else
                    {
                        lastErr = lr.message;
                        if (isBatch && i + 1 < ids.Count) await Task.Delay(1500);
                    }
                }
                if (autoTile && started > 1)
                {
                    _ = Task.Run(async () =>
                    {
                        await Task.Delay(4500);
                        var ic = _cfg.Config.Integrations;
                        _accounts.TileSessions(ic.TileCols, ic.TileRows, ic.TileMonitor, ic.TileBorderless, ic.TileTopMost, ic.TileGap);
                    });
                }
                return new { ok = started > 0, started, message = started > 0 ? $"Запущено окон: {started} из {ids.Count}" : lastErr };
            }

            // System & OS helpers
            case "system.registerProtocol":
            {
                var r = _launcher.RegisterProtocolHandler();
                return new { ok = r.ok, message = r.msg, status = _launcher.GetProtocolStatus() };
            }
            case "system.restoreProtocol":
            {
                var r = _launcher.RestoreOfficialProtocolHandler();
                return new { ok = r.ok, message = r.msg, status = _launcher.GetProtocolStatus() };
            }
            case "system.createShortcut":
            {
                var r = _launcher.CreateDesktopShortcut();
                return new { ok = r.ok, message = r.msg };
            }
            case "system.uninstall":
            {
                var r = _launcher.UninstallSelf(GetBool(payload, "removeData", true), GetBool(payload, "restoreProtocol", true));
                if (r.ok) _ = Task.Delay(350).ContinueWith(_ => WindowAction?.Invoke("exit"));
                return new { ok = r.ok, message = r.msg };
            }
            case "system.pickBgImage":
            {
                var picked = PickFileDialog?.Invoke("Выберите фоновое изображение", "Изображения (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp");
                if (string.IsNullOrWhiteSpace(picked) || !File.Exists(picked))
                    return new { ok = false, cancelled = true };
                try
                {
                    var saved = BackgroundService.SaveCustomBackground(picked);
                    _cfg.Config.Appearance.BgCustomPath = saved;
                    _cfg.Config.Appearance.BgMode = "custom";
                    _cfg.Save();
                    return new { ok = true, path = saved, fileName = Path.GetFileName(saved), url = $"https://zerobg.local/{Uri.EscapeDataString(Path.GetFileName(saved))}" };
                }
                catch (Exception ex) { return new { ok = false, error = ex.Message }; }
            }
            case "system.deleteCustomBg":
            {
                BackgroundService.DeleteCustomBackgrounds();
                _cfg.Config.Appearance.BgCustomPath = "";
                if (_cfg.Config.Appearance.BgMode == "custom") _cfg.Config.Appearance.BgMode = "wave";
                _cfg.Save();
                return new { ok = true };
            }
            case "system.pickUiFont":
            {
                var picked = PickFileDialog?.Invoke("Выберите файл шрифта", "Шрифты (*.ttf;*.otf;*.woff2)|*.ttf;*.otf;*.woff2");
                if (string.IsNullOrWhiteSpace(picked) || !File.Exists(picked))
                    return new { ok = false, cancelled = true };
                try
                {
                    Directory.CreateDirectory(AppPaths.UiFontsDir);
                    var ext = Path.GetExtension(picked).ToLowerInvariant();
                    var rawName = Path.GetFileNameWithoutExtension(picked).Replace("'", "").Replace("\"", "");
                    var fileName = $"custom_ui_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}{ext}";
                    var dst = Path.Combine(AppPaths.UiFontsDir, fileName);
                    foreach (var old in Directory.GetFiles(AppPaths.UiFontsDir, "custom_ui_*"))
                        try { File.Delete(old); } catch { }
                    File.Copy(picked, dst, true);
                    var url = $"https://uifonts.local/{Uri.EscapeDataString(fileName)}";
                    _cfg.Config.Appearance.CustomFontPath = dst;
                    _cfg.Config.Appearance.CustomFontName = rawName;
                    _cfg.Config.Appearance.CustomFontUrl = url;
                    _cfg.Config.Appearance.UiFont = "__custom__";
                    _cfg.Save();
                    return new { ok = true, name = rawName, path = dst, fileName, url };
                }
                catch (Exception ex) { return new { ok = false, error = ex.Message }; }
            }
            case "system.clearUiFont":
            {
                try
                {
                    if (Directory.Exists(AppPaths.UiFontsDir))
                        foreach (var old in Directory.GetFiles(AppPaths.UiFontsDir, "custom_ui_*"))
                            try { File.Delete(old); } catch { }
                }
                catch { }
                _cfg.Config.Appearance.CustomFontPath = "";
                _cfg.Config.Appearance.CustomFontName = "";
                _cfg.Config.Appearance.CustomFontUrl = "";
                if (_cfg.Config.Appearance.UiFont == "__custom__") _cfg.Config.Appearance.UiFont = "Onest";
                _cfg.Save();
                return new { ok = true };
            }
            case "system.listSystemFonts":
            {
                var fonts = System.Windows.Media.Fonts.SystemFontFamilies
                    .Select(f => f.Source)
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                    .Take(160)
                    .ToList();
                return new { fonts };
            }
            case "system.openPath":
            {
                var target = GetStr(payload, "path");
                if (target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                    return new { ok = true };
                }
                if (target == "activeVersion") target = _ver.GetActiveVersionDir();
                else if (target == "mods") target = AppPaths.ModsDir;
                else if (target == "versions") target = AppPaths.VersionsDir;
                else if (target == "fonts") target = AppPaths.FontsDir;
                else if (target == "robloxLogs") target = AppPaths.RobloxLogsDir;
                else if (target == "base") target = AppPaths.BaseDir;
                if (!string.IsNullOrEmpty(target) && (Directory.Exists(target) || File.Exists(target)))
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{target}\"") { UseShellExecute = true });
                return new { ok = true };
            }
            case "logs.getRoblox":
                return _mon.ReadLatestRobloxLogs(GetStr(payload, "filter", "all"));
            case "logs.clearApp":
                _log.Clear();
                return new { ok = true };

            default:
                return new { ok = false, error = $"Unknown RPC method: {method}" };
        }
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _imgProxyCache = new(StringComparer.Ordinal);

    private static string DetectImageMime(byte[] bytes, string? headerMime)
    {
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return "image/png";
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return "image/jpeg";
        if (bytes.Length >= 12 && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 && bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50) return "image/webp";
        if (!string.IsNullOrWhiteSpace(headerMime) && headerMime.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return headerMime;
        return "image/png";
    }

    private static string GetStr(JsonElement el, string key, string def = "")
        => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? def : def;
    private static bool GetBool(JsonElement el, string key, bool def = false)
        => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var p) && p.ValueKind is JsonValueKind.True or JsonValueKind.False ? p.GetBoolean() : def;
    private static long GetLong(JsonElement el, string key, long def = 0)
        => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var p) && p.TryGetInt64(out var v) ? v : def;
}
