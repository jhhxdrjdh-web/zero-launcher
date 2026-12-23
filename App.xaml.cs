using System.Windows;
using AetherStrap.Services;

namespace AetherStrap;

public partial class App : System.Windows.Application
{
    public LogService Log { get; private set; } = null!;
    public ConfigService Config { get; private set; } = null!;
    public RobloxApiService Api { get; private set; } = null!;
    public VersionService Versions { get; private set; } = null!;
    public FFlagService FFlags { get; private set; } = null!;
    public FontService Fonts { get; private set; } = null!;
    public ModService Mods { get; private set; } = null!;
    public OptimizerService Optimizer { get; private set; } = null!;
    public DiscordRpcService Discord { get; private set; } = null!;
    public SessionMonitorService Monitor { get; private set; } = null!;
    public LauncherService Launcher { get; private set; } = null!;
    public AccountService Accounts { get; private set; } = null!;
    public UpdateService Updater { get; private set; } = null!;
    public GameChartsService Charts { get; private set; } = null!;
    public PrivateServersService PrivateServers { get; private set; } = null!;
    public BridgeService Bridge { get; private set; } = null!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            await StartupCoreAsync(e);
        }
        catch (Exception ex)
        {
            try { Log?.Error("Startup", $"Critical startup error: {ex}"); } catch { }
            try
            {
                System.IO.File.AppendAllText(
                    System.IO.Path.Combine(AppPaths.BaseDir, "crash.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
            }
            catch { }
            System.Windows.MessageBox.Show(
                $"Ошибка запуска Lumi Launcher:\n{ex.Message}",
                "Lumi Launcher — Ошибка запуска",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private async Task StartupCoreAsync(StartupEventArgs e)
    {
        AppPaths.EnsureAll();

        var isUninstall = e.Args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase));
        var isProtocol = Array.IndexOf(e.Args, "--protocol") >= 0;
        var isMinimized = e.Args.Contains("--minimized");
        var protoIdx = Array.IndexOf(e.Args, "--protocol");
        string? protoUri = (protoIdx >= 0 && protoIdx + 1 < e.Args.Length) ? e.Args[protoIdx + 1] : null;

        // Show launch popup INSTANTLY at 0% on protocol intercept (covers white browser page immediately)
        SplashWindow? protoSplash = null;
        if (protoUri != null)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var pid = LauncherService.ParsePlaceIdFromUri(protoUri);
            var (cName, cThumb) = LauncherService.TryGetCachedPlace(pid);
            protoSplash = new SplashWindow("aether", null, cName, cThumb);
            protoSplash.Show();
            protoSplash.UpdateStage("Подготовка запуска...", "Инициализация...", 0);
        }

        LauncherBootWindow? boot = null;
        if (!isProtocol && !isMinimized && !isUninstall)
        {
            boot = new LauncherBootWindow();
            boot.Show();
            boot.SetStage("Загрузка ядра и конфигурации...", 18, 1);
        }

        await Task.Run(() =>
        {
            Log = new LogService();
            Config = new ConfigService(Log);
            Api = new RobloxApiService(Log);
            Versions = new VersionService(Config, Api, Log);
            FFlags = new FFlagService(Config, Log);
            Fonts = new FontService(Config, Log);
            Mods = new ModService(Config, Log);
            Optimizer = new OptimizerService(Config, Log);
            Discord = new DiscordRpcService(Config, Log);
            Monitor = new SessionMonitorService(Config, Api, Optimizer, Discord, Log);
            Launcher = new LauncherService(Config, Versions, FFlags, Fonts, Mods, Optimizer, Monitor, Api, Log);
            Accounts = new AccountService(Config, Api, Log);
            Updater = new UpdateService(Log);
            Charts = new GameChartsService(Api, Log);
            PrivateServers = new PrivateServersService(Log);
            var backups = new BackupService(Log);
            Bridge = new BridgeService(Config, Api, Versions, FFlags, Fonts, Mods, Optimizer, Launcher, Monitor, Discord, Accounts, Updater, Charts, PrivateServers, backups, Log);
        });

        if (isUninstall)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Launcher.UninstallSelf(true, true);
            Shutdown(0);
            return;
        }

        // Handle browser protocol intercept: ZeroLauncher.exe --protocol "roblox-player:..."
        if (protoUri != null)
        {
            var uri = protoUri;
            protoSplash?.ApplyAccent(Config.Config.Appearance.AccentColor);
            protoSplash?.UpdateStage("Подготовка FastFlags...", "Синхронизация...", 18);
            Log.Info("Bootstrap", $"Protocol launch intercepted: {uri[..Math.Min(64, uri.Length)]}...");

            // Optional: reroute normal browser Play clicks to lowest-ping public server
            if (Config.Config.Integrations.AlwaysBestPingFromBrowser && !uri.Contains("RequestPrivateGame", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var pm = System.Text.RegularExpressions.Regex.Match(uri, @"placeId(?:=|%3D)(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    var lm = System.Text.RegularExpressions.Regex.Match(uri, @"placelauncherurl:([^+]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (pm.Success && lm.Success && long.TryParse(pm.Groups[1].Value, out var pid) && pid > 0)
                    {
                        var servers = await Api.GetPublicServersAsync(pid, "Asc", 50);
                        var best = servers.Select(o =>
                        {
                            var el = System.Text.Json.JsonSerializer.SerializeToElement(o);
                            return (
                                id: el.TryGetProperty("id", out var pi) ? pi.GetString() ?? "" : "",
                                playing: el.TryGetProperty("playing", out var pp) ? pp.GetInt32() : 0,
                                maxPlayers: el.TryGetProperty("maxPlayers", out var pmp) ? pmp.GetInt32() : 1,
                                ping: el.TryGetProperty("ping", out var pg) ? pg.GetInt32() : 999
                            );
                        })
                        .Where(s => !string.IsNullOrEmpty(s.id) && s.playing < s.maxPlayers && s.ping > 0)
                        .OrderBy(s => s.ping)
                        .FirstOrDefault();

                        if (!string.IsNullOrEmpty(best.id))
                        {
                            var decoded = Uri.UnescapeDataString(lm.Groups[1].Value);
                            var updated = decoded.Contains("request=RequestGame&", StringComparison.OrdinalIgnoreCase)
                                ? decoded.Replace("request=RequestGame&", "request=RequestGameJob&", StringComparison.OrdinalIgnoreCase) + $"&gameId={best.id}"
                                : decoded;
                            uri = uri.Replace(lm.Groups[1].Value, Uri.EscapeDataString(updated));
                            Log.Ok("BestPing", $"Browser Play routed to best ping server ({best.ping}ms, {best.playing}/{best.maxPlayers})");
                        }
                    }
                }
                catch { }
            }

            await Launcher.LaunchRobloxAsync(rawProtocolUri: uri, existingSplash: protoSplash);
            Shutdown(0);
            return;
        }

        // Always keep roblox-player: / roblox: routed through Lumi Launcher
        Launcher.RegisterProtocolHandler();

        boot?.SetStage("Проверка обновлений", 36, 2);
        var updTask = Updater.CheckForUpdateAsync();
        var updDone = await Task.WhenAny(updTask, Task.Delay(7000));
        if (updDone == updTask)
        {
            var upd = await updTask;
            if (upd.Available && !string.Equals(Config.Config.System.SkippedVersion, upd.LatestVersion, StringComparison.OrdinalIgnoreCase))
            {
                boot?.Hide();
                var dlg = new UpdateWindow(Updater, upd, Config.Config.Appearance.AccentColor, isPreview: false, appearance: Config.Config.Appearance, cfg: Config);
                dlg.ShowDialog();
                if (dlg.DidStartUpdate)
                {
                    boot?.Close();
                    Shutdown(0);
                    return;
                }
                boot?.Show();
            }
        }

        boot?.SetStage("Сканирование железа и версий Roblox", 58, 3);
        var activeHash = Config.Config.Version.ActiveVersionHash;
        var profName = (Config.Config.Optimizer.Profile ?? "balanced").ToUpperInvariant();
        var fpsCap = Config.Config.FFlags.Presets.FpsCap;
        boot?.SetTelemetry(
            rbx: string.IsNullOrEmpty(activeHash) ? "Не выбрана" : activeHash.Replace("version-", "v-"),
            prof: $"{profName} · {fpsCap} FPS");

        var warmSpecs = Task.Run(() =>
        {
            var sp = Optimizer.DetectHardware();
            var gpuShort = sp.GpuName.Replace("NVIDIA GeForce ", "").Replace("AMD Radeon ", "");
            boot?.SetTelemetry(hw: $"{gpuShort} · {sp.MonitorRefreshHz}Hz");
            return sp;
        });
        var warmVers = Task.Run(() => Api.FetchAllVersionsAsync(Config.Config.Version.CdnMirror));
        if (boot != null) await Task.WhenAny(Task.WhenAll(warmSpecs, warmVers), Task.Delay(520));

        Monitor.Start();
        boot?.SetStage("Инициализация интерфейса и тем", 84, 4);

        var win = new MainWindow(this, startHiddenForBoot: boot != null);
        MainWindow = win;
        if (isMinimized)
        {
            win.WindowState = WindowState.Minimized;
            win.Show();
            return;
        }

        win.Show();

        if (boot != null)
        {
            await Task.WhenAny(win.UiReadyTask, Task.Delay(3200));
            await boot.CloseSmoothAsync();
            win.RevealAfterBoot();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Monitor?.Dispose();
        Launcher?.Dispose();
        Discord?.Dispose();
        Optimizer?.StopMultiAccountOptimizer(restoreNormalPriority: true);
        Optimizer?.RestoreSessionTweaks();
        Accounts?.Dispose();
        base.OnExit(e);
    }
}
