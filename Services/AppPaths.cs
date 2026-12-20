using System.IO;

namespace AetherStrap.Services;

public static class AppPaths
{
    public static string BaseDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LumiLauncher", "Data");

    public static string ConfigFile { get; } = Path.Combine(BaseDir, "config.json");
    public static string VersionsDir { get; } = Path.Combine(BaseDir, "Versions");
    public static string ModsDir { get; } = Path.Combine(BaseDir, "Mods");
    public static string AssetsDir { get; } = Path.Combine(BaseDir, "Assets");
    public static string FontsDir { get; } = Path.Combine(BaseDir, "Fonts");
    public static string UiFontsDir { get; } = Path.Combine(BaseDir, "UiFonts");
    public static string BackupsDir { get; } = Path.Combine(BaseDir, "Backups");
    public static string LogsDir { get; } = Path.Combine(BaseDir, "Logs");
    public static string CacheDir { get; } = Path.Combine(BaseDir, "Cache");

    public static string RobloxDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox");
    public static string RobloxVersionsDir { get; } = Path.Combine(RobloxDir, "Versions");
    public static string RobloxLogsDir { get; } = Path.Combine(RobloxDir, "logs");

    public static string UiDir { get; } = Path.Combine(AppContext.BaseDirectory, "ui");

    public static void EnsureAll()
    {
        try
        {
            var oldDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AetherStrap");
            if (Directory.Exists(oldDir) && !File.Exists(ConfigFile))
            {
                Directory.CreateDirectory(BaseDir);
                foreach (var f in Directory.GetFiles(oldDir))
                    try { File.Copy(f, Path.Combine(BaseDir, Path.GetFileName(f)), false); } catch { }
                foreach (var sub in new[] { "Versions", "Mods", "Assets", "Fonts", "Backups", "Logs", "Cache" })
                {
                    var src = Path.Combine(oldDir, sub);
                    var dst = Path.Combine(BaseDir, sub);
                    if (Directory.Exists(src) && !Directory.Exists(dst))
                        try { Directory.Move(src, dst); } catch { }
                }
            }
        }
        catch { }
        foreach (var d in new[] { BaseDir, VersionsDir, ModsDir, AssetsDir, FontsDir, UiFontsDir, BackupsDir, LogsDir, CacheDir })
            Directory.CreateDirectory(d);
    }
}
