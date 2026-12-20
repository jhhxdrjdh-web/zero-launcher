using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using AetherStrap.Services;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfPath = System.Windows.Shapes.Path;

namespace AetherStrap;

public partial class LauncherBootWindow : Window
{
    private const double TrackWidth = 444.0; // 492 - 24*2
    private readonly DispatcherTimer _pctTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private double _displayPct;
    private double _targetPct;

    private readonly (Ellipse dot, WpfPath spin, RotateTransform rot, WpfPath done, TextBlock label)[] _steps;
    private SolidColorBrush _brActive = WpfThemeHelper.Brush("#0F172A");
    private SolidColorBrush _brDone = WpfThemeHelper.Brush("#64748B");
    private SolidColorBrush _brPending = WpfThemeHelper.Brush("#94A3B8");

    public LauncherBootWindow()
    {
        InitializeComponent();
        _steps = new[]
        {
            (Step1Dot, Step1Spin, Step1Rot, Step1Done, Step1Text),
            (Step2Dot, Step2Spin, Step2Rot, Step2Done, Step2Text),
            (Step3Dot, Step3Spin, Step3Rot, Step3Done, Step3Text),
            (Step4Dot, Step4Spin, Step4Rot, Step4Done, Step4Text)
        };
        VerText.Text = $"v{UpdateService.CurrentVersion}";
        ApplyThemeAndFonts();
        LoadBrand();
        Loaded += OnLoadedAnim;
        _pctTimer.Tick += OnPctTick;
        _pctTimer.Start();
    }

    private void ApplyThemeAndFonts()
    {
        var ap = (System.Windows.Application.Current as App)?.Config?.Config.Appearance;
        var b = WpfThemeHelper.Resolve(ap);

        FontFamily = b.UiFont;
        BrandTitleText.FontFamily = b.HeadFont;
        PctText.FontFamily = b.MonoFont;
        VerText.FontFamily = b.MonoFont;
        InfoHw.FontFamily = b.MonoFont;
        InfoRbx.FontFamily = b.MonoFont;

        if (b.IsLight)
        {
            _brActive = WpfThemeHelper.Brush("#0F172A");
            _brDone = WpfThemeHelper.Brush("#64748B");
            _brPending = WpfThemeHelper.Brush("#94A3B8");
            BgStop0.Color = (WpfColor)WpfColorConverter.ConvertFromString("#FAEDF6FF");
            BgStop1.Color = (WpfColor)WpfColorConverter.ConvertFromString("#FAF4EEFF");
            BgStop2.Color = (WpfColor)WpfColorConverter.ConvertFromString("#FAFDEBF5");
            Card.BorderBrush = WpfThemeHelper.Brush("#E6FFFFFF");
            LogoBox.Background = WpfThemeHelper.Brush("#CCFFFFFF");
            LogoBox.BorderBrush = WpfThemeHelper.Brush("#E6FFFFFF");
            VerPill.Background = WpfThemeHelper.Brush("#B0FFFFFF");
            VerPill.BorderBrush = WpfThemeHelper.Brush("#1A0F172A");
            CardShadow.Color = (WpfColor)WpfColorConverter.ConvertFromString("#475569");
            CardShadow.Opacity = 0.30;
        }
        else
        {
            _brActive = WpfThemeHelper.Brush("#F4F4F5");
            _brDone = WpfThemeHelper.Brush("#A1A1AA");
            _brPending = WpfThemeHelper.Brush("#71717A");
            BgStop0.Color = WpfColor.FromRgb((byte)(12 + b.Accent.R / 18), (byte)(12 + b.Accent.G / 18), (byte)(18 + b.Accent.B / 16));
            BgStop1.Color = (WpfColor)WpfColorConverter.ConvertFromString("#FA0D0D12");
            BgStop2.Color = (WpfColor)WpfColorConverter.ConvertFromString("#FA121218");
            Card.BorderBrush = WpfThemeHelper.Brush("#1FFFFFFF");
            LogoBox.Background = WpfThemeHelper.Brush("#14FFFFFF");
            LogoBox.BorderBrush = WpfThemeHelper.Brush("#24FFFFFF");
            VerPill.Background = WpfThemeHelper.Brush("#14FFFFFF");
            VerPill.BorderBrush = WpfThemeHelper.Brush("#1FFFFFFF");
            CardShadow.Color = Colors.Black;
            CardShadow.Opacity = 0.65;
        }

        BrandTitleText.Foreground = _brActive;
        PctText.Foreground = _brActive;
        SubTitleText.Foreground = _brDone;
        VerText.Foreground = _brDone;
        InfoHw.Foreground = _brDone;
        InfoRbx.Foreground = _brDone;
        GlowStop.Color = WpfColor.FromArgb(b.IsLight ? (byte)64 : (byte)48, b.Accent.R, b.Accent.G, b.Accent.B);
        IconGlowStop.Color = WpfColor.FromArgb(78, b.Accent.R, b.Accent.G, b.Accent.B);
        BarStop1.Color = b.Accent;
        BarStop2.Color = WpfColor.FromRgb(244, 114, 182);
        BarGlow.Color = b.Accent;
        foreach (var s in _steps) s.spin.Stroke = new SolidColorBrush(b.Accent);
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

    private void OnLoadedAnim(object sender, RoutedEventArgs e)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var dur = TimeSpan.FromMilliseconds(220);
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, dur) { EasingFunction = ease });
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, dur) { EasingFunction = ease });
        CardShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, dur) { EasingFunction = ease });
        SheenTx.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-130, 492, TimeSpan.FromMilliseconds(1350)) { RepeatBehavior = RepeatBehavior.Forever });

        var spinAnim = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(850)) { RepeatBehavior = RepeatBehavior.Forever };
        foreach (var s in _steps) s.rot.BeginAnimation(RotateTransform.AngleProperty, spinAnim);
    }

    private void OnPctTick(object? sender, EventArgs e)
    {
        var diff = _targetPct - _displayPct;
        _displayPct = Math.Abs(diff) < 0.4 ? _targetPct : _displayPct + diff * 0.22;
        PctText.Text = $"{(int)Math.Round(_displayPct)}%";
    }

    public void SetStage(string status, int percent, int stepIndex = 1)
    {
        Dispatcher.Invoke(() =>
        {
            var pct = Math.Clamp(percent, 0, 100);
            _targetPct = pct;
            BarFill.BeginAnimation(WidthProperty, new DoubleAnimation(TrackWidth * pct / 100.0, TimeSpan.FromMilliseconds(250))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });

            var active = Math.Clamp(stepIndex, 1, _steps.Length);
            for (int i = 0; i < _steps.Length; i++)
            {
                var idx = i + 1;
                var s = _steps[i];
                if (idx < active || pct >= 100)
                {
                    s.dot.Visibility = Visibility.Collapsed;
                    s.spin.Visibility = Visibility.Collapsed;
                    s.done.Visibility = Visibility.Visible;
                    s.label.Foreground = _brDone;
                    s.label.FontWeight = FontWeights.Normal;
                }
                else if (idx == active)
                {
                    s.dot.Visibility = Visibility.Collapsed;
                    s.spin.Visibility = Visibility.Visible;
                    s.done.Visibility = Visibility.Collapsed;
                    s.label.Foreground = _brActive;
                    s.label.FontWeight = FontWeights.Medium;
                    if (!string.IsNullOrWhiteSpace(status)) s.label.Text = status.TrimEnd('.');
                }
                else
                {
                    s.dot.Visibility = Visibility.Visible;
                    s.spin.Visibility = Visibility.Collapsed;
                    s.done.Visibility = Visibility.Collapsed;
                    s.label.Foreground = _brPending;
                    s.label.FontWeight = FontWeights.Normal;
                }
            }
        });
    }

    public void SetTelemetry(string? hw = null, string? rbx = null, string? prof = null)
    {
        Dispatcher.Invoke(() =>
        {
            if (!string.IsNullOrWhiteSpace(hw)) InfoHw.Text = hw;
            if (!string.IsNullOrWhiteSpace(rbx)) InfoRbx.Text = rbx;
        });
    }

    public async Task CloseSmoothAsync()
    {
        SetStage("Инициализация интерфейса и тем", 100, 4);
        await Task.Delay(260);
        _pctTimer.Stop();
        var tcs = new TaskCompletionSource();
        Dispatcher.Invoke(() =>
        {
            PctText.Text = "100%";
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease };
            CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0.97, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0.97, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            fade.Completed += (_, _) => { try { Close(); } catch { } tcs.TrySetResult(); };
            BeginAnimation(OpacityProperty, fade);
        });
        await tcs.Task;
    }
}
