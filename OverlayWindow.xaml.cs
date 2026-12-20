using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using AetherStrap.Models;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfFontFamily = System.Windows.Media.FontFamily;
using WpfOrientation = System.Windows.Controls.Orientation;

namespace AetherStrap;

public partial class OverlayWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    private bool _unlocked;
    private bool _positionedCustom;
    public event Action<double, double>? PositionMoved;

    public OverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInit;
    }

    private void OnSourceInit(object? sender, EventArgs e) => ApplyClickThrough(!_unlocked);

    private void ApplyClickThrough(bool clickThrough)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        var ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        ex |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        if (clickThrough) ex |= WS_EX_TRANSPARENT;
        else ex &= ~WS_EX_TRANSPARENT;
        SetWindowLong(hwnd, GWL_EXSTYLE, ex);
        Cursor = clickThrough ? System.Windows.Input.Cursors.Arrow : System.Windows.Input.Cursors.SizeAll;
    }

    private void OnOverlayDrag(object sender, MouseButtonEventArgs e)
    {
        if (!_unlocked || e.LeftButton != MouseButtonState.Pressed) return;
        try
        {
            DragMove();
            _positionedCustom = true;
            PositionMoved?.Invoke(Left, Top);
        }
        catch { }
    }

    public void UpdateHud(OverlaySettings cfg, int fpsCap, int pingMs, int cpuPct, long rbxRamMb, string region, string gameName, long sessionSec)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (!IsLoaded) return;

            var wantUnlock = cfg.UnlockDrag;
            if (wantUnlock != _unlocked)
            {
                _unlocked = wantUnlock;
                ApplyClickThrough(!_unlocked);
            }

            var normOp = cfg.Opacity <= 1.0 ? cfg.Opacity * 100.0 : cfg.Opacity;
            var alpha = (byte)Math.Clamp((int)(normOp * 2.55), 25, 255);
            if (_unlocked)
            {
                HudBox.Background = new SolidColorBrush(WpfColor.FromArgb(Math.Max(alpha, (byte)195), 14, 14, 18));
                HudBox.BorderThickness = new Thickness(1.5);
                HudBox.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(220, 244, 244, 245));
            }
            else if (cfg.Style == "minimal")
            {
                HudBox.Background = WpfBrushes.Transparent;
                HudBox.BorderThickness = new Thickness(0);
                HudBox.Effect = null;
            }
            else if (cfg.Style == "glass")
            {
                HudBox.Background = new SolidColorBrush(WpfColor.FromArgb((byte)(alpha * 0.72), 20, 22, 28));
                HudBox.BorderThickness = new Thickness(1);
                HudBox.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(95, 255, 255, 255));
            }
            else
            {
                HudBox.Background = new SolidColorBrush(WpfColor.FromArgb(alpha, 11, 11, 14));
                HudBox.BorderThickness = new Thickness(1);
                HudBox.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(140, 56, 56, 66));
            }

            ItemsPanel.Orientation = cfg.Layout == "vertical" ? WpfOrientation.Vertical : WpfOrientation.Horizontal;
            ItemsPanel.Children.Clear();

            var fs = Math.Clamp(cfg.FontSize, 10, 18);
            var accent = ParseHex(cfg.AccentColor, WpfColor.FromRgb(245, 245, 247));
            var parts = new List<(string label, string val, WpfColor col)>();

            if (_unlocked) parts.Add(("⋮⋮", "ТАЩИ МЫШКОЙ", WpfColor.FromRgb(250, 204, 21)));
            if (cfg.ShowFps) parts.Add(("CAP", fpsCap > 0 ? fpsCap.ToString() : "MAX", accent));
            if (cfg.ShowPing)
            {
                var pCol = pingMs <= 0 ? WpfColor.FromRgb(160, 160, 170)
                    : pingMs < 65 ? WpfColor.FromRgb(74, 222, 128)
                    : pingMs < 130 ? WpfColor.FromRgb(250, 204, 21) : WpfColor.FromRgb(248, 113, 113);
                parts.Add(("PING", pingMs > 0 ? $"{pingMs}ms" : "—", pCol));
            }
            if (cfg.ShowCpu) parts.Add(("CPU", $"{cpuPct}%", accent));
            if (cfg.ShowRam) parts.Add(("RAM", rbxRamMb > 0 ? $"{rbxRamMb}MB" : "0MB", accent));
            if (cfg.ShowRegion && !string.IsNullOrWhiteSpace(region)) parts.Add(("SRV", region, accent));
            if (cfg.ShowSessionTime)
            {
                var ts = TimeSpan.FromSeconds(Math.Max(0, sessionSec));
                parts.Add(("TIME", ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"mm\:ss"), accent));
            }
            if (cfg.ShowClock) parts.Add(("", DateTime.Now.ToString("HH:mm"), WpfColor.FromRgb(185, 185, 196)));
            if (cfg.ShowGame && !string.IsNullOrWhiteSpace(gameName)) parts.Add(("", gameName.Length > 22 ? gameName[..22] + "…" : gameName, accent));

            if (parts.Count == 0) parts.Add(("ZERO", "HUD", WpfColor.FromRgb(240, 240, 245)));

            for (int i = 0; i < parts.Count; i++)
            {
                var (lbl, val, col) = parts[i];
                var row = new StackPanel { Orientation = WpfOrientation.Horizontal, Margin = cfg.Layout == "vertical" ? new Thickness(0, 1.5, 0, 1.5) : new Thickness(0) };
                if (!string.IsNullOrEmpty(lbl))
                {
                    row.Children.Add(new TextBlock
                    {
                        Text = lbl + " ",
                        FontFamily = new WpfFontFamily("Consolas"),
                        FontSize = fs - 1.5,
                        Foreground = new SolidColorBrush(WpfColor.FromRgb(130, 130, 144)),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
                row.Children.Add(new TextBlock
                {
                    Text = val,
                    FontFamily = new WpfFontFamily("Consolas"),
                    FontWeight = FontWeights.SemiBold,
                    FontSize = fs,
                    Foreground = new SolidColorBrush(col),
                    VerticalAlignment = VerticalAlignment.Center
                });
                ItemsPanel.Children.Add(row);

                if (cfg.Layout != "vertical" && i < parts.Count - 1)
                {
                    ItemsPanel.Children.Add(new TextBlock
                    {
                        Text = "  │  ",
                        FontFamily = new WpfFontFamily("Consolas"),
                        FontSize = fs - 1,
                        Foreground = new SolidColorBrush(WpfColor.FromArgb(95, 255, 255, 255)),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
            }

            UpdateLayout();
            if (cfg.CustomX >= 0 && cfg.CustomY >= 0)
            {
                Left = cfg.CustomX;
                Top = cfg.CustomY;
                _positionedCustom = true;
            }
            else if (!_positionedCustom || cfg.CustomX < 0)
            {
                _positionedCustom = false;
                PositionOnScreen(cfg.Position);
            }
        });
    }

    private static WpfColor ParseHex(string? hex, WpfColor fallback)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex) && System.Windows.Media.ColorConverter.ConvertFromString(hex) is WpfColor c)
                return c;
        }
        catch { }
        return fallback;
    }

    private void PositionOnScreen(string pos)
    {
        var wa = SystemParameters.WorkArea;
        const double m = 14;
        switch (pos)
        {
            case "top-center":
                Left = wa.Left + (wa.Width - ActualWidth) / 2; Top = wa.Top + m; break;
            case "top-right":
                Left = wa.Right - ActualWidth - m; Top = wa.Top + m; break;
            case "bottom-left":
                Left = wa.Left + m; Top = wa.Bottom - ActualHeight - m; break;
            case "bottom-right":
                Left = wa.Right - ActualWidth - m; Top = wa.Bottom - ActualHeight - m; break;
            default:
                Left = wa.Left + m; Top = wa.Top + m; break;
        }
    }
}