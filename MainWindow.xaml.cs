using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using AetherStrap.Services;
using Microsoft.Web.WebView2.Core;
using Forms = System.Windows.Forms;

namespace AetherStrap;

public partial class MainWindow : Window
{
    private readonly App _app;
    private Forms.NotifyIcon? _trayIcon;
    private TrayMenuWindow? _trayPopup;
    private OverlayWindow? _overlay;
    private bool _webReady;
    private bool _forceExit;
    private bool _isSuspended;
    private CancellationTokenSource? _suspendCts;
    private readonly TaskCompletionSource _uiReadyTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task UiReadyTask => _uiReadyTcs.Task;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    [DllImport("psapi.dll")]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;
    private static readonly Dictionary<string, int> ResizeHitMap = new()
    {
        ["w"] = 10, ["e"] = 11, ["n"] = 12, ["nw"] = 13, ["ne"] = 14,
        ["s"] = 15, ["sw"] = 16, ["se"] = 17
    };

    public MainWindow(App app, bool startHiddenForBoot = false)
    {
        _app = app;
        InitializeComponent();
        LoadWindowIcon();
        if (startHiddenForBoot)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = -32000;
            Top = -32000;
            ShowInTaskbar = false;
        }
        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closing += OnWindowClosing;
        Closed += OnWindowClosed;
        StateChanged += OnStateChanged;
        InitTray();
    }

    public void RevealAfterBoot()
    {
        Dispatcher.Invoke(() =>
        {
            var wa = SystemParameters.WorkArea;
            Left = wa.Left + (wa.Width - Width) / 2;
            Top = wa.Top + (wa.Height - Height) / 2;
            ShowInTaskbar = true;
            Topmost = true;
            Activate();
            Topmost = false;
        });
    }

    private string ResolveIconFile()
    {
        var isDark = string.Equals(_app.Config.Config.Appearance.IconVariant, "dark", StringComparison.OrdinalIgnoreCase);
        var name = isDark ? "zero-dark.ico" : "zero.ico";
        var p = Path.Combine(AppContext.BaseDirectory, "Assets", name);
        return File.Exists(p) ? p : Path.Combine(AppContext.BaseDirectory, "Assets", "zero.ico");
    }

    private void LoadWindowIcon()
    {
        try
        {
            var ico = ResolveIconFile();
            if (File.Exists(ico)) Icon = BitmapFrame.Create(new Uri(ico, UriKind.Absolute));
        }
        catch { }
    }

    private Icon LoadTrayIcon()
    {
        try
        {
            var ico = ResolveIconFile();
            if (File.Exists(ico)) return new Icon(ico);
        }
        catch { }
        return SystemIcons.Application;
    }

    private void ApplyIconVariant(string variant)
    {
        _app.Config.Config.Appearance.IconVariant = string.Equals(variant, "dark", StringComparison.OrdinalIgnoreCase) ? "dark" : "light";
        LoadWindowIcon();
        if (_trayIcon != null) _trayIcon.Icon = LoadTrayIcon();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int dark = 1;
        DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
        int round = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));
        SetDwmBorderHex("#282832|#09090B|0");
    }

    private void SetDwmBorderHex(string spec)
    {
        try
        {
            var parts = spec.Split('|');
            var rawHex = parts.Length > 0 && !string.IsNullOrWhiteSpace(parts[0]) ? parts[0] : "#282832";
            var bgHex = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1] : "";
            var isLight = parts.Length > 2 && parts[2] == "1";

            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                int dark = isLight ? 0 : 1;
                DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));

                Color c;
                if (isLight)
                {
                    c = ColorTranslator.FromHtml("#CBD5E1");
                }
                else
                {
                    var src = ColorTranslator.FromHtml(rawHex);
                    var lum = (0.299 * src.R + 0.587 * src.G + 0.114 * src.B) / 255.0;
                    if (lum > 0.78)
                        c = ColorTranslator.FromHtml("#282832");
                    else
                        c = Color.FromArgb(
                            (int)(24 + src.R * 0.25),
                            (int)(24 + src.G * 0.25),
                            (int)(30 + src.B * 0.25));
                }
                int colorRef = c.R | (c.G << 8) | (c.B << 16);
                DwmSetWindowAttribute(hwnd, 34, ref colorRef, sizeof(int));
            }

            if (!string.IsNullOrWhiteSpace(bgHex))
            {
                var bgCol = ColorTranslator.FromHtml(bgHex);
                WebView.DefaultBackgroundColor = bgCol;
                var wpfBr = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(bgCol.R, bgCol.G, bgCol.B));
                Background = wpfBr;
                RootGrid.Background = wpfBr;
            }
        }
        catch { }
    }

    // Fluent Dark System Tray with custom WPF popup menu
    private void InitTray()
    {
        _trayIcon = new Forms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = "Lumi Launcher — Roblox",
            Visible = true
        };
        _trayIcon.MouseUp += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) RestoreFromTray();
            else if (e.Button == Forms.MouseButtons.Right) Dispatcher.BeginInvoke(ShowTrayMenu);
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void ShowTrayMenu()
    {
        _trayPopup?.CloseTree();
        var cfg = _app.Config.Config;
        var activeHash = cfg.Version.ActiveVersionHash;
        var shortVer = string.IsNullOrEmpty(activeHash) ? "Версия не выбрана" : activeHash.Replace("version-", "v-");

        var favSubs = cfg.Favorites.Take(10).Select(g =>
        {
            var pid = g.PlaceId;
            return new TrayMenuEntry(g.Name, TrayMenuWindow.Icons.Play, async () => await _app.Launcher.LaunchRobloxAsync(placeId: pid));
        }).ToList();
        if (favSubs.Count == 0) favSubs.Add(new TrayMenuEntry("Нет избранных игр", IsDisabled: true));

        var verSubs = _app.Versions.GetInstalledVersions().Take(12).Select(v =>
        {
            var isCur = v.Hash.Equals(activeHash, StringComparison.OrdinalIgnoreCase);
            var label = string.IsNullOrEmpty(v.FileVersion) ? v.Hash : $"{v.FileVersion} ({v.Hash[..Math.Min(12, v.Hash.Length)]})";
            var vh = v.Hash; var vs = v.Source;
            return new TrayMenuEntry(label, TrayMenuWindow.Icons.Layers, () =>
            {
                var r = _app.Versions.SetActiveVersion(vh, vs);
                _trayIcon?.ShowBalloonTip(2600, "Lumi Launcher — Версия", r.message, r.ok ? Forms.ToolTipIcon.Info : Forms.ToolTipIcon.Error);
                PushEvent("versions.changed", new { hash = vh, systemRegisteredHash = _app.Versions.GetSystemRegisteredVersion() });
            }, IsChecked: isCur);
        }).ToList();
        if (verSubs.Count == 0) verSubs.Add(new TrayMenuEntry("Нет установленных версий", IsDisabled: true));

        var toggleSubs = new List<TrayMenuEntry>
        {
            new("Мульти-окна", TrayMenuWindow.Icons.Window, () =>
            {
                cfg.Integrations.MultiInstance = !cfg.Integrations.MultiInstance;
                _app.Config.Save();
                _app.Launcher.SyncMultiInstanceMutex(cfg.Integrations.MultiInstance);
            }, IsChecked: cfg.Integrations.MultiInstance),
            new("Таймер 0.5ms", TrayMenuWindow.Icons.Zap, () =>
            {
                _app.Optimizer.SetTimerResolution(!_app.Optimizer.IsTimerResolutionActive);
            }, IsChecked: _app.Optimizer.IsTimerResolutionActive),
            new("Discord RPC", TrayMenuWindow.Icons.Star, () =>
            {
                cfg.Integrations.DiscordRpcEnabled = !cfg.Integrations.DiscordRpcEnabled;
                _app.Config.Save();
                if (!cfg.Integrations.DiscordRpcEnabled) _app.Discord.ClearActivity();
            }, IsChecked: cfg.Integrations.DiscordRpcEnabled),
            new("Игровой оверлей", TrayMenuWindow.Icons.Layers, () =>
            {
                cfg.Overlay.Enabled = !cfg.Overlay.Enabled;
                _app.Config.Save();
                SyncOverlayVisibility();
            }, IsChecked: cfg.Overlay.Enabled),
            new("Anti-AFK", TrayMenuWindow.Icons.Sliders, () =>
            {
                cfg.Integrations.AntiAfkEnabled = !cfg.Integrations.AntiAfkEnabled;
                _app.Config.Save();
            }, IsChecked: cfg.Integrations.AntiAfkEnabled)
        };

        var fixSubs = new List<TrayMenuEntry>
        {
            new("Очистить кэш Roblox", TrayMenuWindow.Icons.Trash, () =>
            {
                _app.Optimizer.CleanRobloxCache();
                _trayIcon?.ShowBalloonTip(2400, "Lumi Launcher", "Кэш Roblox успешно очищен", Forms.ToolTipIcon.Info);
            }),
            new("Починить картинки Roblox", TrayMenuWindow.Icons.Image, () =>
            {
                _app.Optimizer.FixRobloxImages(_app.Versions.GetActiveVersionDir(), true);
                _app.FFlags.ApplyToVersion(_app.Versions.GetActiveVersionDir());
                _trayIcon?.ShowBalloonTip(2400, "Lumi Launcher", "Кэш картинок и DNS очищены, FFlags обновлены", Forms.ToolTipIcon.Info);
            })
        };

        var activeSessions = _app.Accounts.GetActiveSessionsSnapshot();
        var activeWinSubs = activeSessions.Select(s =>
        {
            var dur = s.DurationSec >= 3600 ? $"{s.DurationSec / 3600}ч {(s.DurationSec % 3600) / 60}м" : $"{s.DurationSec / 60}м {s.DurationSec % 60}с";
            var nick = s.DisplayName.StartsWith("Неизвестный") ? $"PID {s.Pid}" : s.DisplayName;
            var pid = s.Pid;
            var actSubs = new List<TrayMenuEntry>
            {
                new("Показать окно", TrayMenuWindow.Icons.Window, () => _app.Accounts.FocusSession(pid)),
                new("Закрыть сессию", TrayMenuWindow.Icons.Power, () => _ = _app.Accounts.CloseSessionAsync(pid), IsDanger: true)
            };
            return new TrayMenuEntry($"{nick} · {s.GameName} ({dur})", TrayMenuWindow.Icons.Play, SubItems: actSubs);
        }).ToList();
        if (activeWinSubs.Count > 1)
        {
            activeWinSubs.Add(new TrayMenuEntry("", IsSeparator: true));
            activeWinSubs.Add(new TrayMenuEntry("Расставить сеткой", TrayMenuWindow.Icons.Layers, () => _app.Accounts.TileSessions()));
        }

        var items = new List<TrayMenuEntry>
        {
            new("Открыть Lumi Launcher", TrayMenuWindow.Icons.Window, RestoreFromTray, IsBold: true),
            new("Запустить Roblox", TrayMenuWindow.Icons.Play, async () =>
            {
                var r = await _app.Launcher.LaunchRobloxAsync();
                if (!r.ok) _trayIcon?.ShowBalloonTip(3000, "Lumi Launcher", r.message, Forms.ToolTipIcon.Warning);
            }, IsAccentIcon: true),
        };
        if (activeWinSubs.Count > 0)
            items.Add(new TrayMenuEntry($"Активные окна ({activeSessions.Count})", TrayMenuWindow.Icons.Window, SubItems: activeWinSubs));
        items.AddRange(new List<TrayMenuEntry>
        {
            new("Избранные игры", TrayMenuWindow.Icons.Star, SubItems: favSubs),
            new("Переключить версию", TrayMenuWindow.Icons.Layers, SubItems: verSubs),
            new("", IsSeparator: true),
            new("Оптимизировать сейчас (Boost)", TrayMenuWindow.Icons.Zap, () =>
            {
                var n = _app.Optimizer.ApplyLiveProcessTweaks();
                _trayIcon?.ShowBalloonTip(2200, "Lumi Launcher Boost", $"Оптимизация применена (процессов: {n})", Forms.ToolTipIcon.Info);
            }),
            new("Переключатели", TrayMenuWindow.Icons.Sliders, SubItems: toggleSubs),
            new("Фиксы и кэш", TrayMenuWindow.Icons.Wrench, SubItems: fixSubs),
            new("", IsSeparator: true),
            new("Закрыть все окна Roblox", TrayMenuWindow.Icons.Stop, () =>
            {
                var k = _app.Launcher.KillAllRoblox();
                _trayIcon?.ShowBalloonTip(2200, "Lumi Launcher", $"Завершено процессов Roblox: {k}", Forms.ToolTipIcon.Info);
            }),
            new("Выйти полностью", TrayMenuWindow.Icons.Power, ExitCompletely, IsDanger: true)
        });

        _trayPopup = new TrayMenuWindow("LUMI LAUNCHER", shortVer, items);
        _trayPopup.ShowAtCursor();
    }

    private bool _autoSleptForGame;

    public void HideToTray()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_trayIcon != null) _trayIcon.Visible = true;
            ShowInTaskbar = false;
            Hide();
            _app.Monitor.IsUiVisible = false;
            ScheduleMemorySuspend();
        });
    }

    public void RestoreFromTray()
    {
        Dispatcher.BeginInvoke(() =>
        {
            _autoSleptForGame = false;
            _suspendCts?.Cancel();
            _app.Monitor.IsUiVisible = true;
            if (_isSuspended && _webReady)
            {
                try { WebView.CoreWebView2?.Resume(); } catch { }
                _isSuspended = false;
            }
            ShowInTaskbar = true;
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            PushEvent("ui.sleep", new { sleeping = false });
        });
    }

    private void ScheduleMemorySuspend()
    {
        _suspendCts?.Cancel();
        _suspendCts = new CancellationTokenSource();
        var ct = _suspendCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(2500, ct);
                if (ct.IsCancellationRequested) return;
                await Dispatcher.InvokeAsync(async () =>
                {
                    if (IsVisible || !_webReady) return;
                    try
                    {
                        _isSuspended = await WebView.CoreWebView2.TrySuspendAsync();
                    }
                    catch { }
                    try
                    {
                        GC.Collect(2, GCCollectionMode.Optimized, false);
                        EmptyWorkingSet(Process.GetCurrentProcess().Handle);
                    }
                    catch { }
                });
            }
            catch { }
        }, ct);
    }

    private void ExitCompletely()
    {
        Dispatcher.Invoke(() =>
        {
            _forceExit = true;
            Close();
        });
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_forceExit && _app.Config.Config.System.MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            HideToTray();
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _app.Bridge.WindowAction = HandleWindowAction;
        _app.Bridge.PickFileDialog = OpenNativeFileDialog;

        _app.Versions.OnDownloadProgress += p => PushEvent("version.progress", p);
        _app.Monitor.OnTelemetryTick += t => PushEvent("telemetry.tick", t);
        _app.Monitor.OnSessionChanged += s => PushEvent("session.update", s);
        _app.Monitor.OnRobloxRunningChanged += running =>
        {
            if (running && _app.Config.Config.Optimizer.SleepLauncherInGame)
            {
                _autoSleptForGame = true;
                PushEvent("ui.sleep", new { sleeping = true });
                HideToTray();
            }
            else if (!running && _autoSleptForGame)
            {
                RestoreFromTray();
            }
        };
        _app.Monitor.OnAutoRejoinRequested += target =>
        {
            _ = _app.Launcher.LaunchRobloxAsync(placeId: target.placeId, jobId: target.jobId);
        };
        _app.Monitor.OnHighPingDetected += async info =>
        {
            try
            {
                var servers = await _app.Api.GetPublicServersAsync(info.placeId, "Asc", 50);
                var best = servers.Select(o =>
                {
                    var el = System.Text.Json.JsonSerializer.SerializeToElement(o);
                    return (
                        id: el.TryGetProperty("id", out var pi) ? pi.GetString() ?? "" : "",
                        playing: el.TryGetProperty("playing", out var pp) ? pp.GetInt32() : 0,
                        maxPlayers: el.TryGetProperty("maxPlayers", out var pm) ? pm.GetInt32() : 1,
                        ping: el.TryGetProperty("ping", out var pg) ? pg.GetInt32() : 999
                    );
                })
                .Where(s => !string.IsNullOrEmpty(s.id) && s.id != info.jobId && s.playing < s.maxPlayers && s.ping > 0)
                .OrderBy(s => s.ping)
                .ThenBy(s => s.playing)
                .FirstOrDefault();

                if (string.IsNullOrEmpty(best.id) || best.ping >= info.pingMs - 15) return;

                PushEvent("ping.betterServer", new
                {
                    placeId = info.placeId,
                    jobId = best.id,
                    gameName = info.gameName,
                    currentPing = info.pingMs,
                    bestPing = best.ping,
                    playing = best.playing,
                    maxPlayers = best.maxPlayers
                });
                if (!IsVisible && _trayIcon != null)
                {
                    _trayIcon.ShowBalloonTip(4500, "Lumi Launcher — высокий пинг",
                        $"Сейчас {info.pingMs} мс. Найден сервер с пингом {best.ping} мс ({best.playing}/{best.maxPlayers}). Откройте лаунчер, чтобы перейти.",
                        Forms.ToolTipIcon.Info);
                }
            }
            catch { }
        };
        _app.Monitor.OnOverlayTick += data =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                var ov = _app.Config.Config.Overlay;
                var show = ov.Enabled && (data.running || ov.AlwaysShowPreview);
                if (!show) { _overlay?.Hide(); return; }
                EnsureOverlay();
                if (_overlay != null)
                {
                    if (!_overlay.IsVisible) _overlay.Show();
                    _overlay.UpdateHud(ov, _app.Config.Config.FFlags.Presets.FpsCap, data.pingMs, data.cpuPct, data.rbxRamMb, data.region, data.gameName, data.sessionSec);
                }
            });
        };
        _app.Log.OnLog += entry => PushEvent("log.entry", entry);
        _app.Monitor.OnServerJoinedToast += s =>
        {
            PushEvent("session.joined", s);
            var loc = string.IsNullOrWhiteSpace(s.ServerCity) ? s.ServerIp : $"{s.ServerCity}, {s.ServerCountry}";
            var ping = s.ServerPingMs > 0 ? $" • {s.ServerPingMs}ms" : "";
            _trayIcon?.ShowBalloonTip(4000, $"Сервер: {s.GameName}", $"{loc}{ping}", Forms.ToolTipIcon.Info);
        };

        var userData = Path.Combine(AppPaths.BaseDir, "WebView2");
        var envOpts = new CoreWebView2EnvironmentOptions("--renderer-process-limit=1 --disable-features=msSmartScreenProtection,Translate --disable-background-networking");
        var env = await CoreWebView2Environment.CreateAsync(null, userData, envOpts);
        await WebView.EnsureCoreWebView2Async(env);

        var core = WebView.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;

        // Serve UI directly from embedded compiled resources (zero loose HTML/JS/CSS on disk)
        core.AddWebResourceRequestedFilter("https://aether.local/*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (s, ev) =>
        {
            try
            {
                var uri = new Uri(ev.Request.Uri);
                var rel = uri.AbsolutePath.TrimStart('/');
                if (string.IsNullOrEmpty(rel)) rel = "index.html";
                var resName = $"AetherStrap.ui.{rel.Replace('/', '.')}";
                var stream = typeof(App).Assembly.GetManifestResourceStream(resName);
                if (stream == null) return;
                var ext = Path.GetExtension(rel).ToLowerInvariant();
                var mime = ext switch
                {
                    ".html" => "text/html; charset=utf-8",
                    ".css" => "text/css; charset=utf-8",
                    ".js" => "application/javascript; charset=utf-8",
                    ".json" => "application/json; charset=utf-8",
                    ".svg" => "image/svg+xml",
                    ".png" => "image/png",
                    _ => "application/octet-stream"
                };
                ev.Response = core.Environment.CreateWebResourceResponse(stream, 200, "OK", $"Content-Type: {mime}\r\nCache-Control: no-store");
            }
            catch { }
        };
        BackgroundService.EnsurePresetsExist();
        var appAssets = Path.Combine(AppContext.BaseDirectory, "Assets");
        if (Directory.Exists(appAssets))
            core.SetVirtualHostNameToFolderMapping("aetherapp.local", appAssets, CoreWebView2HostResourceAccessKind.Allow);
        core.SetVirtualHostNameToFolderMapping("zerobg.local", BackgroundService.CustomBgDir, CoreWebView2HostResourceAccessKind.Allow);
        core.SetVirtualHostNameToFolderMapping("sysfonts.local", Environment.GetFolderPath(Environment.SpecialFolder.Fonts), CoreWebView2HostResourceAccessKind.Allow);
        core.SetVirtualHostNameToFolderMapping("aetherfonts.local", AppPaths.FontsDir, CoreWebView2HostResourceAccessKind.Allow);
        core.SetVirtualHostNameToFolderMapping("uifonts.local", AppPaths.UiFontsDir, CoreWebView2HostResourceAccessKind.Allow);
        core.SetVirtualHostNameToFolderMapping("aetherassets.local", AppPaths.AssetsDir, CoreWebView2HostResourceAccessKind.Allow);

        var userFonts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts");
        if (Directory.Exists(userFonts))
            core.SetVirtualHostNameToFolderMapping("userfonts.local", userFonts, CoreWebView2HostResourceAccessKind.Allow);

        core.WebMessageReceived += OnWebMessageReceived;
        _webReady = true;
        core.Navigate("https://aether.local/index.html");
    }

    private async void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            var id = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
            var method = root.TryGetProperty("method", out var mEl) ? mEl.GetString() ?? "" : "";
            var payload = root.TryGetProperty("payload", out var pEl) ? pEl.Clone() : default;

            object? result;
            string? err = null;
            try { result = await _app.Bridge.DispatchAsync(method, payload); }
            catch (Exception ex) { result = null; err = ex.Message; _app.Log.Error("Bridge", $"{method}: {ex.Message}"); }

            var resp = JsonSerializer.Serialize(new { type = "response", id, ok = err == null, data = result, error = err }, ConfigService.JsonOpts);
            Dispatcher.Invoke(() => { if (_webReady) WebView.CoreWebView2?.PostWebMessageAsJson(resp); });
        }
        catch { }
    }

    private void PushEvent(string name, object data)
    {
        if (!_webReady || _isSuspended) return;
        try
        {
            var json = JsonSerializer.Serialize(new { type = "event", name, data }, ConfigService.JsonOpts);
            Dispatcher.BeginInvoke(() => { if (_webReady && !_isSuspended) WebView.CoreWebView2?.PostWebMessageAsJson(json); });
        }
        catch { }
    }

    private void HandleWindowAction(string act)
    {
        Dispatcher.Invoke(() =>
        {
            if (act == "drag")
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                ReleaseCapture();
                SendMessage(hwnd, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            }
            else if (act == "minimize") WindowState = WindowState.Minimized;
            else if (act == "maximize") WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            else if (act == "tray") HideToTray();
            else if (act == "overlaySync") SyncOverlayVisibility();
            else if (act == "uiReady") _uiReadyTcs.TrySetResult();
            else if (act == "exit") ExitCompletely();
            else if (act == "close") Close();
            else if (act.StartsWith("resize:") && ResizeHitMap.TryGetValue(act[7..], out var ht))
            {
                if (WindowState == WindowState.Maximized) return;
                var hwnd = new WindowInteropHelper(this).Handle;
                ReleaseCapture();
                SendMessage(hwnd, WM_NCLBUTTONDOWN, ht, 0);
            }
            else if (act.StartsWith("border:")) SetDwmBorderHex(act[7..]);
            else if (act.StartsWith("icon:")) ApplyIconVariant(act[5..]);
        });
    }

    private string? OpenNativeFileDialog(string title, string filter)
    {
        return Dispatcher.Invoke(() =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true };
            return dlg.ShowDialog(this) == true ? dlg.FileName : null;
        });
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        _app.Monitor.IsUiVisible = IsVisible && WindowState != WindowState.Minimized;
        PushEvent("window.state", new { maximized = WindowState == WindowState.Maximized });
    }

    private void EnsureOverlay()
    {
        if (_overlay != null) return;
        _overlay = new OverlayWindow();
        _overlay.PositionMoved += (x, y) =>
        {
            _app.Config.Config.Overlay.CustomX = x;
            _app.Config.Config.Overlay.CustomY = y;
            _app.Config.Save();
        };
    }

    private void SyncOverlayVisibility()
    {
        Dispatcher.BeginInvoke(() =>
        {
            var ov = _app.Config.Config.Overlay;
            var show = ov.Enabled && (_app.Monitor.State.IsRunning || ov.AlwaysShowPreview);
            if (!show) { _overlay?.Hide(); return; }
            EnsureOverlay();
            if (_overlay != null)
            {
                if (!_overlay.IsVisible) _overlay.Show();
                var st = _app.Monitor.State;
                var reg = string.IsNullOrWhiteSpace(st.ServerCity) ? "EU" : $"{st.ServerCity}, {st.ServerCountry}";
                _overlay.UpdateHud(ov, _app.Config.Config.FFlags.Presets.FpsCap, st.ServerPingMs > 0 ? st.ServerPingMs : 38, 18, 480, reg, string.IsNullOrWhiteSpace(st.GameName) ? "Roblox" : st.GameName, 125);
            }
        });
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _webReady = false;
        _suspendCts?.Cancel();
        try { _overlay?.Close(); } catch { }
        if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); }
        _trayPopup?.CloseTree();
    }
}
