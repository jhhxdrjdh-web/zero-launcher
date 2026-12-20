using System.IO;
using System.Windows.Media;
using AetherStrap.Models;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfFontFamily = System.Windows.Media.FontFamily;

namespace AetherStrap.Services;

public static class WpfThemeHelper
{
    public sealed record ThemeBundle(bool IsLight, WpfColor Accent, WpfFontFamily UiFont, WpfFontFamily HeadFont, WpfFontFamily MonoFont);

    public static ThemeBundle Resolve(AppearanceSettings? ap, string? accentOverride = null)
    {
        var theme = (ap?.Theme ?? "zinc").ToLowerInvariant();
        var isLight = theme == "porcelain";
        var rawHex = !string.IsNullOrWhiteSpace(accentOverride) ? accentOverride : ap?.AccentColor;

        WpfColor accent;
        try
        {
            accent = (WpfColor)WpfColorConverter.ConvertFromString(
                string.IsNullOrWhiteSpace(rawHex) || rawHex.Equals("#FFFFFF", StringComparison.OrdinalIgnoreCase)
                    ? (isLight ? "#6366F1" : "#818CF8")
                    : rawHex);
        }
        catch { accent = WpfColor.FromRgb(99, 102, 241); }

        var uiName = string.IsNullOrWhiteSpace(ap?.UiFont) || ap.UiFont == "__custom__" ? "Segoe UI Variable Text, Segoe UI" : ap.UiFont;
        var headName = string.IsNullOrWhiteSpace(ap?.HeadingFont) || ap.HeadingFont == "inherit" ? uiName : ap.HeadingFont;
        var monoName = string.IsNullOrWhiteSpace(ap?.MonoFont) || ap.MonoFont == "inherit" ? "Consolas" : ap.MonoFont;

        var uiFont = new WpfFontFamily($"{uiName}, Segoe UI Variable Text, Segoe UI");
        var headFont = new WpfFontFamily($"{headName}, Segoe UI Variable Display, Segoe UI");
        var monoFont = new WpfFontFamily($"{monoName}, Cascadia Mono, Consolas");

        try
        {
            if (!string.IsNullOrWhiteSpace(ap?.CustomFontPath) && File.Exists(ap.CustomFontPath))
            {
                var dir = Path.GetDirectoryName(ap.CustomFontPath)!;
                var cf = new WpfFontFamily(new Uri(dir + Path.DirectorySeparatorChar), $"./#{ap.CustomFontName}");
                if (ap.UiFont == "__custom__") uiFont = cf;
                if (ap.HeadingFont == "__custom__") headFont = cf;
            }
        }
        catch { }

        return new ThemeBundle(isLight, accent, uiFont, headFont, monoFont);
    }

    public static SolidColorBrush Brush(string hex)
    {
        var b = new SolidColorBrush((WpfColor)WpfColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
}
