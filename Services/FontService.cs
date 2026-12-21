using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AetherStrap.Services;

public sealed record FontItem(string Name, string FileName, string FullPath, string Source, string PreviewUrl, long SizeBytes);
public sealed record OnlineFontPreset(string Id, string Name, string Style, string DownloadUrl, string FileName, string GoogleFamily, string Category);

public sealed class FontService
{
    private readonly ConfigService _cfg;
    private readonly LogService _log;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(25) };

    public static readonly List<OnlineFontPreset> OnlineLibrary = new()
    {
        new("inter", "Inter", "Чистый UI-гротеск (RU/EN)", "https://fonts.gstatic.com/s/inter/v21/UcCO3FwrK3iLTeHuS_nVMrMxCp50SjIw2boKoduKmMEVuI6fMZhrj72A.ttf", "Inter-Variable.ttf", "Inter", "UI"),
        new("jetbrains-mono", "JetBrains Mono", "Технический моноширинный (RU/EN)", "https://github.com/JetBrains/JetBrainsMono/raw/master/fonts/ttf/JetBrainsMono-Medium.ttf", "JetBrainsMono-Medium.ttf", "JetBrains Mono", "Mono"),
        new("rubik", "Rubik", "Мягкий игровой геометрический (RU/EN)", "https://fonts.gstatic.com/s/rubik/v31/iJWZBXyIfDnIV5PNhY1KTN7Z-Yh-NYi1UE8yV4c.ttf", "Rubik-Medium.ttf", "Rubik", "Gaming"),
        new("montserrat", "Montserrat", "Чёткий широкий UI (RU/EN)", "https://github.com/google/fonts/raw/main/ofl/montserrat/static/Montserrat-SemiBold.ttf", "Montserrat-SemiBold.ttf", "Montserrat", "UI"),
        new("unbounded", "Unbounded", "Дерзкий широкий кибер-стиль (RU/EN)", "https://fonts.gstatic.com/s/unbounded/v12/Yq6F-LOTXCb04q32xlpat-6uR42XTqtG6yrx043Hhv6K.ttf", "Unbounded.ttf", "Unbounded", "Gaming"),
        new("space-grotesk", "Space Grotesk", "Футуристичный геометрический", "https://fonts.gstatic.com/s/spacegrotesk/v22/V8mQoQDjQSkFtoMM3T6r8E7mF71Q-gOoraIAEj7aUUsjNsdjTQ.ttf", "SpaceGrotesk.ttf", "Space Grotesk", "UI"),
        new("poppins", "Poppins", "Закруглённый современный", "https://github.com/google/fonts/raw/main/ofl/poppins/Poppins-Medium.ttf", "Poppins-Medium.ttf", "Poppins", "UI"),
        new("fira-code", "Fira Code", "Кодерский с лигатурами (RU/EN)", "https://fonts.gstatic.com/s/firacode/v27/uU9eCBsR6Z2vfE9aq3bL0fxyUs4tcw4W_A9sFVfxMc7h.ttf", "FiraCode.ttf", "Fira Code", "Mono"),
        new("nunito", "Nunito", "Плавный дружелюбный (RU/EN)", "https://fonts.gstatic.com/s/nunito/v32/XRXI3I6Li01BKofiOc5wtlZ2di8HDIkhRTM9iI7f.ttf", "Nunito.ttf", "Nunito", "Rounded"),
        new("comfortaa", "Comfortaa", "Минималистичный округлый (RU/EN)", "https://fonts.gstatic.com/s/comfortaa/v47/1Pt_g8LJRfWJmhDAuUsSQamb1W0lwk4S4VrMPrQVJz9d.ttf", "Comfortaa.ttf", "Comfortaa", "Rounded"),
        new("russo-one", "Russo One", "Мощный игровой HUD (RU/EN)", "https://github.com/google/fonts/raw/main/ofl/russoone/RussoOne-Regular.ttf", "RussoOne-Regular.ttf", "Russo One", "Gaming"),
        new("exo-2", "Exo 2", "Киберспорт / Sci-Fi UI (RU/EN)", "https://fonts.gstatic.com/s/exo2/v26/7cH1v4okm5zmbvwkAx_sfcEuiD8jjPKcPtq4rpo.ttf", "Exo2.ttf", "Exo 2", "Gaming"),
        new("orbitron", "Orbitron", "Футуристичный HUD-дисплей", "https://fonts.gstatic.com/s/orbitron/v35/yMJMMIlzdpvBhQQL_SC3X9yhF25-T1nyKS6xpmI0XjQ.ttf", "Orbitron.ttf", "Orbitron", "Gaming"),
        new("silkscreen", "Silkscreen", "Пиксельный аркадный ретро", "https://github.com/google/fonts/raw/main/ofl/silkscreen/Silkscreen-Regular.ttf", "Silkscreen-Regular.ttf", "Silkscreen", "Pixel"),
        new("press-start", "Press Start 2P", "8-bit классика (RU/EN)", "https://github.com/google/fonts/raw/main/ofl/pressstart2p/PressStart2P-Regular.ttf", "PressStart2P-Regular.ttf", "Press Start 2P", "Pixel"),
        new("roboto-condensed", "Roboto Condensed", "Компактный киберспорт HUD (RU/EN)", "https://fonts.gstatic.com/s/robotocondensed/v31/ieVo2ZhZI2eCN5jzbjEETS9weq8-_d6T_POl0fRJeyWAovBJ73tBKQ.ttf", "RobotoCondensed.ttf", "Roboto Condensed", "UI"),
        new("manrope", "Manrope", "Премиальный неогротеск (RU/EN)", "https://fonts.gstatic.com/s/manrope/v23/xn7_YHE41ni1AdIRqAuZuw1Bx9mbZk7PFO_F877xeQ.ttf", "Manrope.ttf", "Manrope", "UI"),
        new("jura", "Jura", "Чёткий техно-шрифт (RU/EN)", "https://fonts.gstatic.com/s/jura/v34/z7NOdRfiaC4Vd8hhoPzfb5vBTP1v7auhTf-rHg.ttf", "Jura.ttf", "Jura", "Gaming")
    };

    public FontService(ConfigService cfg, LogService log)
    {
        _cfg = cfg;
        _log = log;
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("LumiLauncher/3.4");
    }

    // Scan AetherStrap custom library + Windows system fonts + per-user fonts
    public List<FontItem> ScanAllFonts()
    {
        var list = new List<FontItem>();
        ScanFontFolder(AppPaths.FontsDir, "library", "https://aetherfonts.local/", list);
        var userFonts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts");
        ScanFontFolder(userFonts, "user", "https://userfonts.local/", list);
        ScanFontFolder(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "system", "https://sysfonts.local/", list);
        return list.OrderBy(f => f.Source == "library" ? 0 : f.Source == "user" ? 1 : 2).ThenBy(f => f.Name).ToList();
    }

    private static void ScanFontFolder(string dir, string source, string hostBase, List<FontItem> list)
    {
        if (!Directory.Exists(dir)) return;
        foreach (var file in Directory.EnumerateFiles(dir))
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext is not (".ttf" or ".otf")) continue;
            var fn = Path.GetFileName(file);
            var clean = Path.GetFileNameWithoutExtension(file).Replace("_", " ").Replace("-", " ");
            var size = new FileInfo(file).Length;
            list.Add(new FontItem(clean, fn, file, source, hostBase + Uri.EscapeDataString(fn), size));
        }
    }

    // List Roblox font families inside active version
    public List<string> GetRobloxFamilies(string versionDir)
    {
        var famDir = Path.Combine(versionDir, @"content\fonts\families");
        if (!Directory.Exists(famDir)) return new();
        return Directory.EnumerateFiles(famDir, "*.json")
            .Select(f => Path.GetFileNameWithoutExtension(f)!)
            .OrderBy(x => x)
            .ToList();
    }

    // Import custom font file into AetherStrap library
    public (bool ok, FontItem? item, string error) ImportLocalFont(string sourcePath)
    {
        if (!File.Exists(sourcePath)) return (false, null, "File not found");
        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (ext is not (".ttf" or ".otf")) return (false, null, "Only .ttf and .otf supported");
        try
        {
            var fn = Path.GetFileName(sourcePath);
            var dst = Path.Combine(AppPaths.FontsDir, fn);
            File.Copy(sourcePath, dst, true);
            var item = new FontItem(Path.GetFileNameWithoutExtension(fn), fn, dst, "library", "https://aetherfonts.local/" + Uri.EscapeDataString(fn), new FileInfo(dst).Length);
            _log.Ok("Fonts", $"Imported font {fn}");
            return (true, item, "");
        }
        catch (Exception ex) { return (false, null, ex.Message); }
    }

    // Download curated font directly from online repository
    public async Task<(bool ok, FontItem? item, string error)> DownloadOnlineFontAsync(string presetId)
    {
        var preset = OnlineLibrary.FirstOrDefault(p => p.Id == presetId);
        if (preset == null) return (false, null, "Unknown font preset");
        try
        {
            var bytes = await _http.GetByteArrayAsync(preset.DownloadUrl);
            var dst = Path.Combine(AppPaths.FontsDir, preset.FileName);
            await File.WriteAllBytesAsync(dst, bytes);
            var item = new FontItem(preset.Name, preset.FileName, dst, "library", "https://aetherfonts.local/" + Uri.EscapeDataString(preset.FileName), bytes.Length);
            _log.Ok("Fonts", $"Downloaded font {preset.Name} ({bytes.Length / 1024} KB)");
            return (true, item, "");
        }
        catch (Exception ex)
        {
            _log.Error("Fonts", $"Font download failed ({preset.Name}): {ex.Message}");
            return (false, null, ex.Message);
        }
    }

    // Auto-patch Roblox content/fonts/families/*.json with clean backup & smart stamp cache
    public (bool ok, int patchedCount, string message) ApplyFontsToVersion(string versionDir, bool force = false)
    {
        if (string.IsNullOrEmpty(versionDir) || !Directory.Exists(versionDir))
            return (false, 0, "No active Roblox version");

        var fontsDir = Path.Combine(versionDir, @"content\fonts");
        var famDir = Path.Combine(fontsDir, "families");
        if (!Directory.Exists(famDir)) return (false, 0, "Roblox families folder not found");

        var hash = Path.GetFileName(versionDir);
        var backupDir = Path.Combine(AppPaths.BackupsDir, $"fonts_{hash}");
        var stampPath = Path.Combine(AppPaths.BackupsDir, $"fonts_{hash}.stamp");
        var fs = _cfg.Config.Fonts;
        // Auto-heal previously downloaded variable fonts from OnlineLibrary
        var healed = false;
        if (fs.Enabled && fs.Mode == "global" && File.Exists(fs.GlobalFontPath) && IsVariableFont(fs.GlobalFontPath))
        {
            var preset = OnlineLibrary.FirstOrDefault(p => p.FileName.Equals(Path.GetFileName(fs.GlobalFontPath), StringComparison.OrdinalIgnoreCase));
            if (preset != null)
            {
                try
                {
                    var bytes = _http.GetByteArrayAsync(preset.DownloadUrl).GetAwaiter().GetResult();
                    File.WriteAllBytes(fs.GlobalFontPath, bytes);
                    healed = true;
                    _log.Ok("Fonts", $"Auto-updated '{preset.Name}' to static TTF");
                }
                catch { }
            }
        }
        var stamp = $"{fs.Enabled}|{fs.Mode}|{fs.GlobalFontPath}|{string.Join(",", fs.FamilyOverrides.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value))}";
        var brokenApplied = fs.Enabled && fs.Mode == "global" && File.Exists(fs.GlobalFontPath) && IsVariableFont(fs.GlobalFontPath);
        if (!force && !healed && !brokenApplied && Directory.Exists(backupDir) && File.Exists(stampPath) && File.ReadAllText(stampPath) == stamp)
            return (true, 0, "Fonts up to date (cached)");

        // Snapshot untouched original families once
        if (!Directory.Exists(backupDir))
        {
            Directory.CreateDirectory(backupDir);
            foreach (var jf in Directory.EnumerateFiles(famDir, "*.json"))
                File.Copy(jf, Path.Combine(backupDir, Path.GetFileName(jf)), true);
        }

        // Always start from clean original families
        foreach (var bf in Directory.EnumerateFiles(backupDir, "*.json"))
            File.Copy(bf, Path.Combine(famDir, Path.GetFileName(bf)), true);

        foreach (var old in Directory.EnumerateFiles(fontsDir, "AetherFont_*.*"))
            try { File.Delete(old); } catch { }

        if (!fs.Enabled)
        {
            try { File.WriteAllText(stampPath, stamp); } catch { }
            _log.Info("Fonts", "Custom fonts disabled — original Roblox fonts active");
            return (true, 0, "Restored original fonts");
        }

        var patched = 0;
        if (fs.Mode == "global")
        {
            if (string.IsNullOrWhiteSpace(fs.GlobalFontPath) || !File.Exists(fs.GlobalFontPath))
                return (false, 0, "Selected font file does not exist");
            if (IsVariableFont(fs.GlobalFontPath))
            {
                try { File.Delete(stampPath); } catch { }
                return (false, 0, "Этот шрифт variable (ломает текст в Roblox). Оригинальные шрифты восстановлены.");
            }

            var ext = Path.GetExtension(fs.GlobalFontPath).ToLowerInvariant();
            var targetName = $"AetherFont_Global{ext}";
            File.Copy(fs.GlobalFontPath, Path.Combine(fontsDir, targetName), true);
            var assetRef = $"rbxasset://fonts/{targetName}";

            foreach (var jf in Directory.EnumerateFiles(famDir, "*.json"))
                if (PatchFamilyJson(jf, assetRef)) patched++;

            try { File.WriteAllText(stampPath, stamp); } catch { }
            _log.Ok("Fonts", $"Injected '{Path.GetFileName(fs.GlobalFontPath)}' across {patched} Roblox font families");
            return (true, patched, $"Applied to {patched} families");
        }
        else
        {
            var copiedMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var idx = 0;
            foreach (var kv in fs.FamilyOverrides)
            {
                if (string.IsNullOrWhiteSpace(kv.Value) || !File.Exists(kv.Value) || IsVariableFont(kv.Value)) continue;
                if (!copiedMap.TryGetValue(kv.Value, out var targetName))
                {
                    targetName = $"AetherFont_F{idx++}{Path.GetExtension(kv.Value).ToLowerInvariant()}";
                    File.Copy(kv.Value, Path.Combine(fontsDir, targetName), true);
                    copiedMap[kv.Value] = targetName;
                }
                var jf = Path.Combine(famDir, $"{kv.Key}.json");
                if (File.Exists(jf) && PatchFamilyJson(jf, $"rbxasset://fonts/{targetName}")) patched++;
            }
            try { File.WriteAllText(stampPath, stamp); } catch { }
            _log.Ok("Fonts", $"Applied per-family overrides to {patched} Roblox font families");
            return (true, patched, $"Patched {patched} families");
        }
    }

    // Detect OpenType 'fvar' table (variable fonts hide all text in Roblox's legacy renderer)
    public static bool IsVariableFont(string path)
    {
        try
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length < 12) return false;
            var numTables = (bytes[4] << 8) | bytes[5];
            for (int i = 0; i < numTables; i++)
            {
                var off = 12 + i * 16;
                if (off + 4 > bytes.Length) break;
                if (bytes[off] == 'f' && bytes[off + 1] == 'v' && bytes[off + 2] == 'a' && bytes[off + 3] == 'r')
                    return true;
            }
        }
        catch { }
        return false;
    }

    public (bool ok, string message) RestoreOriginalFonts(string versionDir)
    {
        _cfg.Config.Fonts.Enabled = false;
        _cfg.Save();
        var res = ApplyFontsToVersion(versionDir, force: true);
        return (res.ok, res.ok ? "Original Roblox fonts restored" : res.message);
    }

    private static bool PatchFamilyJson(string jsonPath, string assetRef)
    {
        try
        {
            var node = JsonNode.Parse(File.ReadAllText(jsonPath));
            if (node?["faces"] is not JsonArray faces) return false;
            foreach (var face in faces)
                if (face is JsonObject obj)
                    obj["assetId"] = assetRef;
            File.WriteAllText(jsonPath, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch { return false; }
    }
}
