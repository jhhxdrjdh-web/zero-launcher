using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using AetherStrap.Models;
using AetherStrap.Services;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfPath = System.Windows.Shapes.Path;
using WpfFontFamily = System.Windows.Media.FontFamily;

namespace AetherStrap;

public partial class UpdateWindow : Window
{
    private readonly UpdateService _updater;
    private readonly UpdateInfo _info;
    private readonly bool _isPreview;
    private readonly AppearanceSettings? _ap;
    private readonly ConfigService? _cfg;
    private const double TrackWidth = 452.0; // 496 - 22*2
    private readonly DispatcherTimer _pctTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private CancellationTokenSource? _dlCts;
    private double _displayPct;
    private double _targetPct;
    private string _statsPrefix = "";
    private bool _isLight = true;

    private readonly (Ellipse dot, WpfPath spin, RotateTransform rot, WpfPath done, TextBlock txt)[] _stages;
    private SolidColorBrush _brTextMain = MakeBrush("#0F172A");
    private SolidColorBrush _brTextSub = MakeBrush("#475569");
    private SolidColorBrush _brTextMuted = MakeBrush("#94A3B8");
    private WpfFontFamily _uiFont = new("Segoe UI Variable Text, Segoe UI");
    private WpfFontFamily _headFont = new("Segoe UI Variable Display, Segoe UI");
    private WpfFontFamily _monoFont = new("Consolas");

    public bool DidStartUpdate { get; private set; }

    public UpdateWindow(UpdateService updater, UpdateInfo info, string? accentHex = null, bool isPreview = false, AppearanceSettings? appearance = null, ConfigService? cfg = null)
    {
        _updater = updater;
        _info = info;
        _isPreview = isPreview;
        _ap = appearance ?? (System.Windows.Application.Current as App)?.Config?.Config.Appearance;
        _cfg = cfg ?? (System.Windows.Application.Current as App)?.Config;
        InitializeComponent();
        _stages = new[]
        {
            (St1Dot, St1Spin, St1Rot, St1Done, St1Txt),
            (St2Dot, St2Spin, St2Rot, St2Done, St2Txt),
            (St3Dot, St3Spin, St3Rot, St3Done, St3Txt)
        };
        LoadBrand();
        ApplyThemeAndFonts(accentHex ?? _ap?.AccentColor);

        CurVerText.Text = $"v{info.CurrentVersion}";
        NewVerText.Text = $"v{info.LatestVersion}";
        SkipBtn.Content = $"Пропустить v{info.LatestVersion}";
        if (info.SizeBytes > 0)
        {
            SizeText.Text = $"~{info.SizeBytes / 1048576.0:F1} МБ";
            SizePill.Visibility = Visibility.Visible;
        }
        if (DateTime.TryParse(info.PublishedAt, out var pubDt))
        {
            DateText.Text = pubDt.ToLocalTime().ToString("dd.MM.yyyy");
            DatePill.Visibility = Visibility.Visible;
        }
        if (string.IsNullOrWhiteSpace(info.ReleaseUrl)) GitHubBtn.Visibility = Visibility.Collapsed;

        RenderMarkdownNotes(string.IsNullOrWhiteSpace(info.Notes)
            ? "### Улучшения\n- **Обновление компонентов** — улучшена работа и стабильность Lumi Launcher."
            : info.Notes);

        Loaded += (_, _) =>
        {
            var wa = SystemParameters.WorkArea;
            Left = wa.Left + (wa.Width - ActualWidth) / 2;
            Top = wa.Top + (wa.Height - ActualHeight) / 2;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var dur = TimeSpan.FromMilliseconds(240);
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
            CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, dur) { EasingFunction = ease });
            CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, dur) { EasingFunction = ease });
            CardShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(9, 0, dur) { EasingFunction = ease });

            var spinAnim = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(850)) { RepeatBehavior = RepeatBehavior.Forever };
            foreach (var s in _stages) s.rot.BeginAnimation(RotateTransform.AngleProperty, spinAnim);
        };

        _pctTimer.Tick += OnPctTick;
        Closed += (_, _) =>
        {
            _pctTimer.Stop();
            try { _dlCts?.Cancel(); _dlCts?.Dispose(); } catch { }
            _dlCts = null;
        };
    }

    private void ApplyThemeAndFonts(string? hex)
    {
        var b = WpfThemeHelper.Resolve(_ap, hex);
        _isLight = b.IsLight;
        var accent = b.Accent;
        _uiFont = b.UiFont;
        _headFont = b.HeadFont;
        _monoFont = b.MonoFont;
        FontFamily = _uiFont;
        TitleText.FontFamily = _headFont;
        CurVerText.FontFamily = _monoFont;
        NewVerText.FontFamily = _monoFont;
        SizeText.FontFamily = _monoFont;
        BigPctText.FontFamily = _monoFont;
        ProgressStats.FontFamily = _monoFont;

        if (_isLight)
        {
            _brTextMain = MakeBrush("#0F172A");
            _brTextSub = MakeBrush("#475569");
            _brTextMuted = MakeBrush("#94A3B8");
            BgStop0.Color = (WpfColor)WpfColorConverter.ConvertFromString("#FAEDF6FF");
            BgStop1.Color = (WpfColor)WpfColorConverter.ConvertFromString("#FAF4EEFF");
            BgStop2.Color = (WpfColor)WpfColorConverter.ConvertFromString("#FAFDEBF5");
            Card.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(115, accent.R, accent.G, accent.B));
            NotesCard.Background = MakeBrush("#E6FFFFFF");
            NotesBr0.Color = WpfColor.FromArgb(105, accent.R, accent.G, accent.B);
            NotesBr1.Color = (WpfColor)WpfColorConverter.ConvertFromString("#B8FFFFFF");
            NotesBr2.Color = (WpfColor)WpfColorConverter.ConvertFromString("#70F472B6");
            LogoBox.Background = MakeBrush("#F2FFFFFF");
            LogoBox.BorderBrush = MakeBrush("#240F172A");
            CurVerPill.Background = MakeBrush("#B0FFFFFF");
            CurVerPill.BorderBrush = MakeBrush("#1A0F172A");
            CurVerText.Foreground = _brTextSub;
            LaterBtn.Background = MakeBrush("#B8FFFFFF");
            LaterBtn.BorderBrush = MakeBrush("#1F0F172A");
            LaterBtn.Foreground = MakeBrush("#334155");
            CancelDlBtn.Background = MakeBrush("#B8FFFFFF");
            CancelDlBtn.BorderBrush = MakeBrush("#240F172A");
            CancelDlBtn.Foreground = MakeBrush("#334155");
            CardShadow.Color = (WpfColor)WpfColorConverter.ConvertFromString("#475569");
            CardShadow.Opacity = 0.30;
        }
        else
        {
            _brTextMain = MakeBrush("#F4F4F5");
            _brTextSub = MakeBrush("#A1A1AA");
            _brTextMuted = MakeBrush("#71717A");
            BgStop0.Color = WpfColor.FromRgb((byte)(12 + accent.R / 18), (byte)(12 + accent.G / 18), (byte)(16 + accent.B / 16));
            BgStop1.Color = (WpfColor)WpfColorConverter.ConvertFromString("#FA0D0D12");
            BgStop2.Color = (WpfColor)WpfColorConverter.ConvertFromString("#FA121218");
            Card.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(95, accent.R, accent.G, accent.B));
            NotesCard.Background = MakeBrush("#E014141A");
            NotesBr0.Color = WpfColor.FromArgb(120, accent.R, accent.G, accent.B);
            NotesBr1.Color = (WpfColor)WpfColorConverter.ConvertFromString("#1FFFFFFF");
            NotesBr2.Color = (WpfColor)WpfColorConverter.ConvertFromString("#55F472B6");
            LogoBox.Background = MakeBrush("#1CFFFFFF");
            LogoBox.BorderBrush = MakeBrush("#33FFFFFF");
            CurVerPill.Background = MakeBrush("#14FFFFFF");
            CurVerPill.BorderBrush = MakeBrush("#1FFFFFFF");
            CurVerText.Foreground = _brTextSub;
            LaterBtn.Background = MakeBrush("#14FFFFFF");
            LaterBtn.BorderBrush = MakeBrush("#1FFFFFFF");
            LaterBtn.Foreground = _brTextMain;
            CancelDlBtn.Background = MakeBrush("#14FFFFFF");
            CancelDlBtn.BorderBrush = MakeBrush("#1FFFFFFF");
            CancelDlBtn.Foreground = _brTextMain;
            CardShadow.Color = Colors.Black;
            CardShadow.Opacity = 0.65;
        }

        TitleText.Foreground = _brTextMain;
        ArrowText.Foreground = _brTextMuted;
        DateText.Foreground = _brTextSub;
        SizeText.Foreground = _brTextSub;
        GitHubBtn.Foreground = _brTextSub;
        SkipBtn.Foreground = _brTextSub;
        BigPctText.Foreground = _brTextMain;
        ProgressStats.Foreground = _brTextSub;

        var lum = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255.0;
        var accentFg = lum > 0.65 ? MakeBrush("#09090B") : MakeBrush("#FFFFFF");
        GlowStop.Color = WpfColor.FromArgb(_isLight ? (byte)96 : (byte)64, accent.R, accent.G, accent.B);
        GlowStop2.Color = WpfColor.FromArgb(_isLight ? (byte)60 : (byte)36, 244, 114, 182);
        IconGlowStop.Color = WpfColor.FromArgb(95, accent.R, accent.G, accent.B);
        NewVerPill.Background = new SolidColorBrush(accent);
        NewVerPill.BorderBrush = new SolidColorBrush(accent);
        NewVerText.Foreground = accentFg;
        UpdateBtn.Background = new SolidColorBrush(accent);
        UpdateBtn.Foreground = accentFg;
        UpdateBtnGlow.Color = accent;
        BarStop1.Color = accent;
        BarStop2.Color = WpfColor.FromRgb(244, 114, 182);
        BarGlow.Color = accent;
        foreach (var s in _stages) s.spin.Stroke = new SolidColorBrush(accent);
    }

    private void RenderMarkdownNotes(string md)
    {
        NotesPanel.Children.Clear();
        var monoFont = _monoFont;
        bool firstSection = true;

        foreach (var raw in md.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;

            if (line.StartsWith("#"))
            {
                var heading = line.TrimStart('#').Trim();
                var low = heading.ToLowerInvariant();
                string bgHex = "#1A64748B", fgHex = _isLight ? "#475569" : "#CBD5E1", brHex = "#3364748B";
                if (low.Contains("нов")) { bgHex = "#1F3B82F6"; fgHex = _isLight ? "#1D4ED8" : "#60A5FA"; brHex = "#483B82F6"; }
                else if (low.Contains("улучш")) { bgHex = "#1F10B981"; fgHex = _isLight ? "#047857" : "#34D399"; brHex = "#4810B981"; }
                else if (low.Contains("исправ") || low.Contains("фикс")) { bgHex = "#1FF59E0B"; fgHex = _isLight ? "#B45309" : "#FBBF24"; brHex = "#48F59E0B"; }

                NotesPanel.Children.Add(new Border
                {
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                    Background = MakeBrush(bgHex),
                    BorderBrush = MakeBrush(brHex),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(7, 2, 7, 2),
                    Margin = new Thickness(0, firstSection ? 0 : 10, 0, 7),
                    Child = new TextBlock
                    {
                        Text = heading.ToUpperInvariant(),
                        FontFamily = _uiFont,
                        FontSize = 9.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = MakeBrush(fgHex)
                    }
                });
                firstSection = false;
                continue;
            }

            var isBullet = line.StartsWith("- ") || line.StartsWith("* ") || line.StartsWith("• ");
            var body = isBullet ? line[2..].Trim() : line;
            var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(isBullet ? 14 : 0) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            if (isBullet)
            {
                var dot = new Ellipse
                {
                    Width = 4.5, Height = 4.5,
                    Fill = _brTextMuted,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(1, 7, 0, 0)
                };
                Grid.SetColumn(dot, 0);
                row.Children.Add(dot);
            }

            var tb = new TextBlock
            {
                FontFamily = _uiFont,
                FontSize = 12.5,
                Foreground = _brTextSub,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 20.5
            };
            AppendInlineMarkdown(tb, body, monoFont);
            Grid.SetColumn(tb, 1);
            row.Children.Add(tb);
            NotesPanel.Children.Add(row);
            firstSection = false;
        }
    }

    private void AppendInlineMarkdown(TextBlock tb, string text, WpfFontFamily monoFont)
    {
        var rx = new Regex(@"(\*\*.+?\*\*|`.+?`)");
        int idx = 0;
        foreach (Match m in rx.Matches(text))
        {
            if (m.Index > idx) tb.Inlines.Add(new Run(text[idx..m.Index]));
            var tok = m.Value;
            if (tok.StartsWith("**") && tok.EndsWith("**") && tok.Length > 4)
                tb.Inlines.Add(new Run(tok[2..^2]) { Foreground = _brTextMain, FontWeight = FontWeights.SemiBold });
            else if (tok.StartsWith("`") && tok.EndsWith("`") && tok.Length > 2)
                tb.Inlines.Add(new Run(tok[1..^1])
                {
                    FontFamily = monoFont,
                    FontSize = 11.8,
                    FontWeight = FontWeights.Medium,
                    Foreground = _brTextMain
                });
            idx = m.Index + m.Length;
        }
        if (idx < text.Length) tb.Inlines.Add(new Run(text[idx..]));
    }

    private void SetStage(int stageIndex, bool allDone = false)
    {
        for (int i = 0; i < _stages.Length; i++)
        {
            var idx = i + 1;
            var s = _stages[i];
            if (allDone || idx < stageIndex)
            {
                s.dot.Visibility = Visibility.Collapsed;
                s.spin.Visibility = Visibility.Collapsed;
                s.done.Visibility = Visibility.Visible;
                s.txt.Foreground = _brTextSub;
            }
            else if (idx == stageIndex)
            {
                s.dot.Visibility = Visibility.Collapsed;
                s.spin.Visibility = Visibility.Visible;
                s.done.Visibility = Visibility.Collapsed;
                s.txt.Foreground = _brTextMain;
                s.txt.FontWeight = FontWeights.SemiBold;
                s.txt.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, 0.62, TimeSpan.FromMilliseconds(650))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                });
            }
            else
            {
                s.dot.Visibility = Visibility.Visible;
                s.spin.Visibility = Visibility.Collapsed;
                s.done.Visibility = Visibility.Collapsed;
                s.txt.Foreground = _brTextMuted;
                s.txt.FontWeight = FontWeights.Normal;
                s.txt.BeginAnimation(OpacityProperty, null);
                s.txt.Opacity = 1;
            }
            if (allDone || idx < stageIndex)
            {
                s.txt.FontWeight = FontWeights.Normal;
                s.txt.BeginAnimation(OpacityProperty, null);
                s.txt.Opacity = 1;
            }
        }
    }

    private void OnPctTick(object? sender, EventArgs e)
    {
        var diff = _targetPct - _displayPct;
        _displayPct = Math.Abs(diff) < 0.35 ? _targetPct : _displayPct + diff * 0.18;
        var w = TrackWidth * Math.Clamp(_displayPct, 0, 100) / 100.0;
        BarFill.Width = w;
        BarTip.Opacity = w > 4 ? 0.92 : 0;
        BarTipTx.X = Math.Max(-9, w - 7);
        BigPctText.Text = $"{(int)Math.Round(_displayPct)}%";
        if (!string.IsNullOrEmpty(_statsPrefix))
            ProgressStats.Text = _statsPrefix;
    }

    private void LoadBrand()
    {
        try
        {
            var isDark = string.Equals(_ap?.IconVariant, "dark", StringComparison.OrdinalIgnoreCase);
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

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void OnGitHubClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_info.ReleaseUrl))
            try { Process.Start(new ProcessStartInfo(_info.ReleaseUrl) { UseShellExecute = true }); } catch { }
    }

    private void OnSkipClick(object sender, RoutedEventArgs e)
    {
        if (!_isPreview && _cfg != null && !string.IsNullOrWhiteSpace(_info.LatestVersion))
        {
            _cfg.Config.System.SkippedVersion = _info.LatestVersion;
            _cfg.Save();
        }
        Close();
    }

    private void OnLaterClick(object sender, RoutedEventArgs e)
    {
        _dlCts?.Cancel();
        _pctTimer.Stop();
        Close();
    }

    private void OnCancelDlClick(object sender, RoutedEventArgs e) => _dlCts?.Cancel();

    private async void OnUpdateClick(object sender, RoutedEventArgs e)
    {
        ErrorBanner.Visibility = Visibility.Collapsed;
        ErrorText.Text = "";
        IdleButtons.Visibility = Visibility.Collapsed;
        InstallPanel.Visibility = Visibility.Visible;
        CancelDlBtn.Visibility = Visibility.Visible;
        CloseXBtn.IsEnabled = false;
        _displayPct = 0; _targetPct = 0;
        _statsPrefix = "Подключение...";
        SetStage(1);
        _pctTimer.Start();
        SheenTx.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-130, 492, TimeSpan.FromMilliseconds(1250)) { RepeatBehavior = RepeatBehavior.Forever });

        _dlCts = new CancellationTokenSource();
        var ct = _dlCts.Token;

        bool ok; string msg;
        if (_isPreview)
        {
            (ok, msg) = await RunPreviewSimulationAsync(ct);
        }
        else
        {
            var sw = Stopwatch.StartNew();
            (ok, msg) = await _updater.DownloadAndApplyAsync(_info.DownloadUrl, _info.IsZip, (pct, doneBytes, totalBytes) =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    var mbDone = doneBytes / 1048576.0;
                    var mbTot = totalBytes > 0 ? totalBytes / 1048576.0 : _info.SizeBytes / 1048576.0;
                    var sec = Math.Max(0.25, sw.Elapsed.TotalSeconds);
                    var speed = mbDone / sec;
                    var eta = speed > 0.05 && mbTot > mbDone ? (int)Math.Ceiling((mbTot - mbDone) / speed) : 0;
                    _targetPct = Math.Clamp(pct * 0.82, 0, 82);
                    var etaTxt = eta > 0 ? $" · ~{eta} сек" : "";
                    _statsPrefix = mbTot > 0 ? $"{mbDone:F1} / {mbTot:F1} МБ · {speed:F1} МБ/с{etaTxt}" : $"{mbDone:F1} МБ · {speed:F1} МБ/с";
                });
            }, stage => Dispatcher.BeginInvoke(() =>
            {
                if (stage.Contains("Провер")) { SetStage(2); CancelDlBtn.Visibility = Visibility.Collapsed; _targetPct = 88; _statsPrefix = "Проверка целостности архива"; }
                else if (stage.Contains("Распак") || stage.Contains("Установ")) { SetStage(3); CancelDlBtn.Visibility = Visibility.Collapsed; _targetPct = 95; _statsPrefix = "Установка и перезапуск..."; }
            }), ct);
        }

        if (ok)
        {
            CancelDlBtn.Visibility = Visibility.Collapsed;
            SetStage(3, allDone: true);
            _targetPct = 100;
            await Task.Delay(320);
            _pctTimer.Stop();
            BarFill.Width = TrackWidth;
            BigPctText.Text = "100%";

            var emerald = (WpfColor)WpfColorConverter.ConvertFromString("#34D399");
            BarStop1.Color = emerald;
            BarStop2.Color = (WpfColor)WpfColorConverter.ConvertFromString("#A7F3D0");
            BarGlow.Color = emerald;
            BarTipGlow.Color = emerald;
            BarTip.Opacity = 0;
            BigPctText.Foreground = new SolidColorBrush(emerald);
            ProgressStats.Foreground = new SolidColorBrush(emerald);
            ProgressStats.Text = _isPreview ? "Тест завершён — готово к перезапуску!" : "Обновление готово — перезапуск...";
            if (!_isPreview) DidStartUpdate = true;

            await Task.Delay(450);
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease };
            CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0.97, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0.97, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            fade.Completed += (_, _) => { try { Close(); } catch { } };
            BeginAnimation(OpacityProperty, fade);
        }
        else
        {
            _pctTimer.Stop();
            InstallPanel.Visibility = Visibility.Collapsed;
            IdleButtons.Visibility = Visibility.Visible;
            CloseXBtn.IsEnabled = true;
            if (!ct.IsCancellationRequested)
            {
                ErrorText.Text = "Ошибка загрузки обновления: " + msg;
                ErrorBanner.Visibility = Visibility.Visible;
            }
        }
    }

    private async Task<(bool ok, string msg)> RunPreviewSimulationAsync(CancellationToken ct)
    {
        try
        {
            double totalMb = 14.2;
            for (int i = 1; i <= 26; i++)
            {
                ct.ThrowIfCancellationRequested();
                var doneMb = totalMb * (i / 26.0);
                var speed = 15.8 + (i % 5) * 0.9;
                var eta = Math.Max(1, (int)Math.Ceiling((totalMb - doneMb) / speed));
                _targetPct = i / 26.0 * 82.0;
                _statsPrefix = $"{doneMb:F1} / {totalMb:F1} МБ · {speed:F1} МБ/с · ~{eta} сек";
                await Task.Delay(55, ct);
            }
            SetStage(2); CancelDlBtn.Visibility = Visibility.Collapsed;
            _targetPct = 89; _statsPrefix = "Проверка целостности архива";
            await Task.Delay(400, ct);
            SetStage(3);
            _targetPct = 96; _statsPrefix = "Установка и перезапуск...";
            await Task.Delay(450, ct);
            return (true, "OK");
        }
        catch { return (false, "Отменено"); }
    }

    private static SolidColorBrush MakeBrush(string hex)
    {
        var b = new SolidColorBrush((WpfColor)WpfColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
}
