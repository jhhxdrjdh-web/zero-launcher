using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;

namespace AetherStrap;

public partial class SplashWindow : Window
{
    public event Action? Cancelled;
    public bool IsDismissed { get; private set; }

    private const double TrackWidth = 600.0; // 640 - 20*2
    private readonly DispatcherTimer _pctTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private double _displayPct;
    private double _targetPct;
    private bool _processStarted;

    public SplashWindow(string style = "aether", string? accentHex = null, string? gameTitle = null, string? coverUrl = null)
    {
        InitializeComponent();
        LoadBrand();
        ApplyAccent(accentHex);
        if (!string.IsNullOrWhiteSpace(gameTitle)) GameTitleText.Text = gameTitle;
        if (!string.IsNullOrWhiteSpace(coverUrl)) LoadCover(coverUrl);
        if (style == "minimal")
        {
            PillsPanel.Visibility = Visibility.Collapsed;
        }
        Loaded += OnLoadedAnim;
        Closed += (_, _) => { IsDismissed = true; _pctTimer.Stop(); };
        _pctTimer.Tick += OnPctTick;
        _pctTimer.Start();
    }

    public void ApplyAccent(string? hex)
    {
        Dispatcher.BeginInvoke(() =>
        {
            try
            {
                var c = (WpfColor)WpfColorConverter.ConvertFromString(string.IsNullOrWhiteSpace(hex) || hex.Equals("#FFFFFF", StringComparison.OrdinalIgnoreCase) ? "#6366F1" : hex);
                GlowStop.Color = WpfColor.FromArgb(60, c.R, c.G, c.B);
                StatusDot.Fill = new SolidColorBrush(c);
                BarStop1.Color = c;
                BarStop2.Color = WpfColor.FromRgb(244, 114, 182);
                BarGlow.Color = c;
            }
            catch { }
        });
    }

    public void SetGameInfo(string? title, string? coverUrl)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (IsDismissed) return;
            if (!string.IsNullOrWhiteSpace(title)) GameTitleText.Text = title;
            if (!string.IsNullOrWhiteSpace(coverUrl)) LoadCover(coverUrl);
        });
    }

    private static readonly System.Net.Http.HttpClient _coverHttp = new() { Timeout = TimeSpan.FromSeconds(6) };

    private void LoadCover(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        _ = Task.Run(async () =>
        {
            var candidates = url.Contains("rbxcdn.com", StringComparison.OrdinalIgnoreCase)
                ? new[] { $"https://wsrv.nl/?url={Uri.EscapeDataString(url)}&output=png&n=-1", url }
                : new[] { url, $"https://wsrv.nl/?url={Uri.EscapeDataString(url)}&output=png&n=-1" };

            foreach (var target in candidates)
            {
                try
                {
                    var bytes = await _coverHttp.GetByteArrayAsync(target);
                    if (bytes.Length <= 128) continue;
                    await Dispatcher.BeginInvoke(() =>
                    {
                        if (IsDismissed) return;
                        try
                        {
                            using var ms = new MemoryStream(bytes);
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.StreamSource = ms;
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.EndInit();
                            bmp.Freeze();
                            FadeInCover(bmp);
                        }
                        catch { }
                    });
                    return;
                }
                catch { }
            }
        });
    }

    private void FadeInCover(BitmapImage bmp)
    {
        try
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            CoverBlurImg.Source = bmp;
            CoverBlurImg.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.55, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
            CoverImg.Source = bmp;
            CoverImg.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.98, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        }
        catch { }
    }

    private void OnLoadedAnim(object sender, RoutedEventArgs e)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.95, 1, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.95, 1, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
        SheenTx.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-120, 650, TimeSpan.FromMilliseconds(1250)) { RepeatBehavior = RepeatBehavior.Forever });
    }

    private void LoadBrand()
    {
        try
        {
            var isDark = string.Equals((System.Windows.Application.Current as App)?.Config?.Config.Appearance.IconVariant, "dark", StringComparison.OrdinalIgnoreCase);
            var baseName = isDark ? "zero-dark" : "zero";
            var png = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", baseName + ".png");
            if (!File.Exists(png)) png = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "zero.png");
            if (File.Exists(png))
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.UriSource = new Uri(png, UriKind.Absolute);
                bi.EndInit();
                LogoImg.Source = bi;
            }
            var ico = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", baseName + ".ico");
            if (!File.Exists(ico)) ico = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "zero.ico");
            if (File.Exists(ico)) Icon = BitmapFrame.Create(new Uri(ico, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }
        catch { }
    }

    private void OnPctTick(object? sender, EventArgs e)
    {
        var diff = _targetPct - _displayPct;
        if (Math.Abs(diff) < 0.35) _displayPct = _targetPct;
        else _displayPct += diff * 0.16;
        PctText.Text = $"{(int)Math.Round(_displayPct)}%";
    }

    public void SetPills(IEnumerable<string> pills)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (IsDismissed) return;
            PillsPanel.Children.Clear();
            var bg = new SolidColorBrush(WpfColor.FromArgb(185, 255, 255, 255));
            var fg = new SolidColorBrush((WpfColor)WpfColorConverter.ConvertFromString("#334155"));
            var font = new System.Windows.Media.FontFamily("Consolas");
            foreach (var txt in pills.Where(s => !string.IsNullOrWhiteSpace(s)).Take(5))
            {
                PillsPanel.Children.Add(new Border
                {
                    Background = bg,
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(7, 2.5, 7, 2.5),
                    Margin = new Thickness(0, 0, 6, 4),
                    Child = new TextBlock { Text = txt, FontFamily = font, FontSize = 10.5, Foreground = fg }
                });
            }
        });
    }

    public void SwitchToHideButton()
    {
        _processStarted = true;
        Dispatcher.BeginInvoke(() =>
        {
            if (IsDismissed) return;
            CancelBtn.Content = "Скрыть";
            CancelBtn.Foreground = new SolidColorBrush((WpfColor)WpfColorConverter.ConvertFromString("#64748B"));
        });
    }

    public void UpdateStage(string stage, string? timeText, int percent, int animMs = 280)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (IsDismissed) return;
            if (!string.IsNullOrWhiteSpace(stage)) StageText.Text = stage;
            if (timeText != null) TimeText.Text = timeText;
            var clamped = Math.Clamp(percent, 0, 100);
            _targetPct = clamped;
            BarFill.BeginAnimation(WidthProperty, new DoubleAnimation(TrackWidth * clamped / 100.0, TimeSpan.FromMilliseconds(animMs))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
        });
    }

    public async Task FinishAndCloseAsync(string finalStage, string? launchTimeText, IEnumerable<string>? finalPills = null, int holdMs = 300)
    {
        if (IsDismissed) return;
        SwitchToHideButton();
        if (finalPills != null) SetPills(finalPills);
        UpdateStage(finalStage, launchTimeText, 100, animMs: 320);

        await Task.Delay(340);
        if (IsDismissed) return;

        Dispatcher.Invoke(() =>
        {
            if (IsDismissed) return;
            _pctTimer.Stop();
            PctText.Text = "100%";
            var emerald = (WpfColor)WpfColorConverter.ConvertFromString("#10B981");
            StatusDot.Fill = new SolidColorBrush(emerald);
            BarStop1.Color = emerald;
            BarStop2.Color = (WpfColor)WpfColorConverter.ConvertFromString("#6EE7B7");
            BarGlow.Color = emerald;
        });

        await Task.Delay(holdMs);
        if (IsDismissed) return;

        var tcs = new TaskCompletionSource();
        Dispatcher.Invoke(() =>
        {
            if (IsDismissed) { tcs.TrySetResult(); return; }
            IsDismissed = true;
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease };
            CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0.96, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0.96, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            fade.Completed += (_, _) => { try { Close(); } catch { } tcs.TrySetResult(); };
            BeginAnimation(OpacityProperty, fade);
        });
        await tcs.Task;
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        IsDismissed = true;
        if (!_processStarted) Cancelled?.Invoke();
        _pctTimer.Stop();
        try { Close(); } catch { }
    }
}