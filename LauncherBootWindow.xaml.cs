using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AetherStrap;

public partial class LauncherBootWindow : Window
{
    private const double TrackWidth = 432.0; // 480 - 24*2
    private readonly DispatcherTimer _pctTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private double _displayPct;
    private double _targetPct;

    private readonly (Ellipse dot, System.Windows.Shapes.Path spin, RotateTransform rot, System.Windows.Shapes.Path done, TextBlock label)[] _steps;
    private static readonly SolidColorBrush BrActive = new((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#0F172A"));
    private static readonly SolidColorBrush BrDone = new((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#64748B"));
    private static readonly SolidColorBrush BrPending = new((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#94A3B8"));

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
        LoadBrand();
        Loaded += OnLoadedAnim;
        _pctTimer.Tick += OnPctTick;
        _pctTimer.Start();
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
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        SheenTx.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-120, 460, TimeSpan.FromMilliseconds(1400)) { RepeatBehavior = RepeatBehavior.Forever });

        var spinAnim = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(850)) { RepeatBehavior = RepeatBehavior.Forever };
        foreach (var s in _steps) s.rot.BeginAnimation(RotateTransform.AngleProperty, spinAnim);
    }

    private void OnPctTick(object? sender, EventArgs e)
    {
        var diff = _targetPct - _displayPct;
        if (Math.Abs(diff) < 0.4) _displayPct = _targetPct;
        else _displayPct += diff * 0.24;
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
                    s.label.Foreground = BrDone;
                    s.label.FontWeight = FontWeights.Normal;
                }
                else if (idx == active)
                {
                    s.dot.Visibility = Visibility.Collapsed;
                    s.spin.Visibility = Visibility.Visible;
                    s.done.Visibility = Visibility.Collapsed;
                    s.label.Foreground = BrActive;
                    s.label.FontWeight = FontWeights.Medium;
                    if (!string.IsNullOrWhiteSpace(status)) s.label.Text = status.TrimEnd('.');
                }
                else
                {
                    s.dot.Visibility = Visibility.Visible;
                    s.spin.Visibility = Visibility.Collapsed;
                    s.done.Visibility = Visibility.Collapsed;
                    s.label.Foreground = BrPending;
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