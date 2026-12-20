using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfPath = System.Windows.Shapes.Path;
using WpfPoint = System.Windows.Point;
using WpfFontFamily = System.Windows.Media.FontFamily;

namespace AetherStrap;

public sealed record TrayMenuEntry(
    string Label,
    string? IconData = null,
    Action? OnClick = null,
    List<TrayMenuEntry>? SubItems = null,
    bool IsBold = false,
    bool IsDanger = false,
    bool IsAccentIcon = false,
    bool IsChecked = false,
    bool IsDisabled = false,
    bool IsSeparator = false,
    bool KeepOpen = false
);

public sealed class TrayMenuWindow : Window
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    private static readonly WpfFontFamily UiFont = new("Segoe UI Variable Text, Segoe UI");
    private static readonly SolidColorBrush BgBrush = Brush("#111115");
    private static readonly SolidColorBrush BorderBr = Brush("#14FFFFFF");
    private static readonly SolidColorBrush HoverBg = Brush("#12FFFFFF");
    private static readonly SolidColorBrush DangerHoverBg = Brush("#1FEF4444");
    private static readonly SolidColorBrush TextBrush = Brush("#E4E4E7");
    private static readonly SolidColorBrush MutedBrush = Brush("#71717A");
    private static readonly SolidColorBrush DimBrush = Brush("#52525B");
    private static readonly SolidColorBrush IconBrush = Brush("#A1A1AA");
    private static readonly SolidColorBrush WhiteBrush = Brush("#FFFFFF");
    private static readonly SolidColorBrush DangerBrush = Brush("#F87171");
    private static readonly SolidColorBrush GreenBrush = Brush("#34D399");
    private static readonly SolidColorBrush SepBrush = Brush("#12FFFFFF");

    private TrayMenuWindow? _childSub;
    private readonly TrayMenuWindow? _parentMenu;
    private bool _closing;

    public TrayMenuWindow(string? headerTitle, string? headerSub, List<TrayMenuEntry> items, TrayMenuWindow? parent = null)
    {
        _parentMenu = parent;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Opacity = 0;

        var stack = new StackPanel { MinWidth = parent == null ? 248 : 212 };

        if (!string.IsNullOrEmpty(headerTitle))
        {
            var hdr = new Grid { Margin = new Thickness(8, 5, 8, 5) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var t1 = new TextBlock
            {
                Text = headerTitle,
                FontFamily = UiFont,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = MutedBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            var t2 = new TextBlock
            {
                Text = headerSub ?? "",
                FontFamily = new WpfFontFamily("Consolas"),
                FontSize = 10.5,
                Foreground = DimBrush,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 128
            };
            Grid.SetColumn(t1, 0);
            Grid.SetColumn(t2, 1);
            hdr.Children.Add(t1);
            hdr.Children.Add(t2);
            stack.Children.Add(hdr);
            stack.Children.Add(MakeSeparator());
        }

        foreach (var item in items)
            stack.Children.Add(item.IsSeparator ? MakeSeparator() : BuildRow(item));

        var card = new Border
        {
            Background = BgBrush,
            BorderBrush = BorderBr,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(6),
            Margin = new Thickness(14),
            Child = stack,
            Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 6, Opacity = 0.74 }
        };
        Content = card;

        KeyDown += (_, e) => { if (e.Key == Key.Escape) CloseTree(); };
        Deactivated += (_, _) =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_closing) return;
                if (_childSub != null && _childSub.IsActive) return;
                if (_parentMenu != null && _parentMenu.IsActive) return;
                CloseTree();
            });
        };
        Loaded += (_, _) =>
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)) { EasingFunction = ease });
        };
    }

    private UIElement MakeSeparator() => new Border
    {
        Height = 1,
        Background = SepBrush,
        Margin = new Thickness(6, 6, 6, 6)
    };

    private UIElement BuildRow(TrayMenuEntry item)
    {
        var row = new Border
        {
            MinHeight = 32,
            CornerRadius = new CornerRadius(7),
            Background = System.Windows.Media.Brushes.Transparent,
            Padding = new Thickness(8, 0, 8, 0),
            Cursor = item.IsDisabled ? System.Windows.Input.Cursors.Arrow : System.Windows.Input.Cursors.Hand
        };

        var grid = new Grid { VerticalAlignment = VerticalAlignment.Center };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        WpfPath? iconPath = null;
        if (!string.IsNullOrEmpty(item.IconData))
        {
            iconPath = new WpfPath
            {
                Data = Geometry.Parse(item.IconData),
                Stroke = item.IsDisabled ? DimBrush : (item.IsAccentIcon ? WhiteBrush : IconBrush),
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 15,
                Height = 15,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(iconPath, 0);
            grid.Children.Add(iconPath);
        }

        var text = new TextBlock
        {
            Text = item.Label,
            FontFamily = UiFont,
            FontSize = 13,
            FontWeight = item.IsBold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = item.IsDisabled ? DimBrush : TextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 220
        };
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        WpfPath? arrowPath = null;
        if (item.SubItems != null)
        {
            arrowPath = new WpfPath
            {
                Data = Geometry.Parse("M 5,3 L 9.5,7.5 L 5,12"),
                Stroke = MutedBrush,
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 12,
                Height = 12,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(arrowPath, 2);
            grid.Children.Add(arrowPath);
        }
        else if (item.IsChecked)
        {
            var chk = new WpfPath
            {
                Data = Geometry.Parse("M 2.5,8 L 6,11.5 L 13,4"),
                Stroke = GreenBrush,
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 13,
                Height = 13,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(chk, 2);
            grid.Children.Add(chk);
        }

        row.Child = grid;
        if (item.IsDisabled) return row;

        row.MouseEnter += (_, _) =>
        {
            row.Background = item.IsDanger ? DangerHoverBg : HoverBg;
            text.Foreground = item.IsDanger ? DangerBrush : WhiteBrush;
            if (iconPath != null) iconPath.Stroke = item.IsDanger ? DangerBrush : WhiteBrush;
            if (arrowPath != null) arrowPath.Stroke = TextBrush;

            if (item.SubItems != null) OpenSubMenu(row, item.SubItems);
            else CloseChildSub();
        };

        row.MouseLeave += (_, _) =>
        {
            row.Background = System.Windows.Media.Brushes.Transparent;
            text.Foreground = TextBrush;
            if (iconPath != null) iconPath.Stroke = item.IsAccentIcon ? WhiteBrush : IconBrush;
            if (arrowPath != null) arrowPath.Stroke = MutedBrush;
        };

        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (item.SubItems != null) { OpenSubMenu(row, item.SubItems); return; }
            var cb = item.OnClick;
            CloseTree();
            cb?.Invoke();
        };

        return row;
    }

    private void OpenSubMenu(FrameworkElement anchor, List<TrayMenuEntry> subItems)
    {
        CloseChildSub();
        var sub = new TrayMenuWindow(null, null, subItems, parent: this);
        _childSub = sub;
        sub.Show();
        sub.UpdateLayout();

        var src = PresentationSource.FromVisual(this);
        var dpiX = src?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
        var dpiY = src?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;
        var ptScreen = anchor.PointToScreen(new WpfPoint(0, 0));
        var anchorLeft = ptScreen.X * dpiX;
        var anchorTop = ptScreen.Y * dpiY;
        var wa = SystemParameters.WorkArea;

        double targetLeft = Left + ActualWidth - 20;
        if (targetLeft + sub.ActualWidth > wa.Right + 10)
            targetLeft = Left - sub.ActualWidth + 20;

        double targetTop = anchorTop - 20;
        if (targetTop + sub.ActualHeight > wa.Bottom + 10)
            targetTop = wa.Bottom - sub.ActualHeight + 10;
        if (targetTop < wa.Top - 10)
            targetTop = wa.Top - 10;

        sub.Left = targetLeft;
        sub.Top = targetTop;
    }

    private void CloseChildSub()
    {
        if (_childSub == null) return;
        var c = _childSub;
        _childSub = null;
        c._closing = true;
        try { c.Close(); } catch { }
    }

    public void CloseTree()
    {
        if (_parentMenu != null) { _parentMenu.CloseTree(); return; }
        if (_closing) return;
        _closing = true;
        CloseChildSub();
        try { Close(); } catch { }
    }

    public void ShowAtCursor()
    {
        GetCursorPos(out var pt);
        Show();
        UpdateLayout();

        var src = PresentationSource.FromVisual(this);
        var dpiX = src?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
        var dpiY = src?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;
        var cx = pt.X * dpiX;
        var cy = pt.Y * dpiY;
        var wa = SystemParameters.WorkArea;

        double x = cx - ActualWidth + 22;
        if (x < wa.Left - 8) x = cx - 16;
        if (x + ActualWidth > wa.Right + 12) x = wa.Right - ActualWidth + 12;

        double y = cy - ActualHeight + 12;
        if (y < wa.Top - 8) y = cy - 12;
        if (y + ActualHeight > wa.Bottom + 12) y = wa.Bottom - ActualHeight + 12;

        Left = x;
        Top = y;

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd);
        Activate();
    }

    private static SolidColorBrush Brush(string hex)
    {
        var b = new SolidColorBrush((WpfColor)WpfColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    // Monochrome 15x15 vector icon paths (Lucide-style 1.5px stroke)
    public static class Icons
    {
        public const string Window = "M 2,3 H 14 V 13 H 2 Z M 2,6 H 14";
        public const string Play = "M 4,2.5 L 13,8 L 4,13.5 Z";
        public const string Star = "M 8,1.5 L 10,5.6 L 14.5,6.2 L 11.2,9.4 L 12,13.9 L 8,11.7 L 4,13.9 L 4.8,9.4 L 1.5,6.2 L 6,5.6 Z";
        public const string Layers = "M 8,2 L 14,5.5 L 8,9 L 2,5.5 Z M 2,8.8 L 8,12.3 L 14,8.8";
        public const string Zap = "M 9,1.5 L 3,9 H 8 L 7,14.5 L 13,7 H 8 Z";
        public const string Sliders = "M 2,4 H 6 M 10,4 H 14 M 8,2.5 A 1.5,1.5 0 1 1 8,5.5 A 1.5,1.5 0 1 1 8,2.5 M 2,12 H 9 M 13,12 H 14 M 11,10.5 A 1.5,1.5 0 1 1 11,13.5 A 1.5,1.5 0 1 1 11,10.5";
        public const string Wrench = "M 10.5,2.5 A 3.5,3.5 0 0 0 6.5,7.2 L 2.5,11.2 A 1.2,1.2 0 1 0 4.2,12.9 L 8.2,8.9 A 3.5,3.5 0 0 0 12.9,4.9 L 11,6.8 L 9.2,5 Z";
        public const string Trash = "M 3,4 H 13 M 6,4 V 2.5 H 10 V 4 M 4.5,4 L 5.2,13.5 H 10.8 L 11.5,4";
        public const string Image = "M 2,3 H 14 V 13 H 2 Z M 2,10.5 L 5.5,7 L 8.5,10 L 10.5,8 L 14,11.5";
        public const string Stop = "M 3.5,3.5 H 12.5 V 12.5 H 3.5 Z";
        public const string Power = "M 8,2 V 7.5 M 4.5,4.2 A 5,5 0 1 0 11.5,4.2";
        public const string Toggle = "M 2,8 H 14";
    }
}