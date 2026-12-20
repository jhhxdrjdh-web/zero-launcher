using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using AetherStrap.Models;

namespace AetherStrap.Services;

public sealed class ModService
{
    private readonly ConfigService _cfg;
    private readonly LogService _log;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public ModService(ConfigService cfg, LogService log)
    {
        _cfg = cfg;
        _log = log;
        SyncModFolders();
    }

    // Discover folders in AetherStrap\Mods and reconcile with config
    public List<object> SyncModFolders()
    {
        AppPaths.EnsureAll();
        var dirs = Directory.GetDirectories(AppPaths.ModsDir).Select(Path.GetFileName).Where(x => x != null).Cast<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        _cfg.Config.Mods.Entries.RemoveAll(m => !dirs.Contains(m.FolderName));

        var nextPrio = _cfg.Config.Mods.Entries.Count;
        foreach (var d in dirs)
        {
            if (!_cfg.Config.Mods.Entries.Any(m => m.FolderName.Equals(d, StringComparison.OrdinalIgnoreCase)))
            {
                _cfg.Config.Mods.Entries.Add(new ModEntry { Name = d, FolderName = d, Enabled = true, Priority = nextPrio++ });
            }
        }
        _cfg.Save();
        return GetModsWithConflicts();
    }

    public List<object> GetModsWithConflicts()
    {
        var entries = _cfg.Config.Mods.Entries.OrderBy(e => e.Priority).ToList();
        var fileOwners = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var m in entries.Where(e => e.Enabled))
        {
            var dir = Path.Combine(AppPaths.ModsDir, m.FolderName);
            if (!Directory.Exists(dir)) continue;
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(dir, f);
                if (!fileOwners.TryGetValue(rel, out var list)) fileOwners[rel] = list = new();
                list.Add(m.Name);
            }
        }

        return entries.Select(m =>
        {
            var dir = Path.Combine(AppPaths.ModsDir, m.FolderName);
            var files = Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).ToList() : new();
            var conflicts = files.Select(f => Path.GetRelativePath(dir, f))
                .Where(rel => fileOwners.TryGetValue(rel, out var owners) && owners.Count > 1)
                .ToList();
            return (object)new
            {
                m.Id, m.Name, m.FolderName, m.Enabled, m.Priority, m.Description, m.AddedAt,
                fileCount = files.Count,
                sizeBytes = files.Sum(f => new FileInfo(f).Length),
                conflicts
            };
        }).ToList();
    }

    public (bool ok, string msg) CreateModFolder(string name)
    {
        var safe = string.Concat(name.Trim().Where(c => !Path.GetInvalidFileNameChars().Contains(c)));
        if (string.IsNullOrWhiteSpace(safe)) return (false, "Invalid mod name");
        var dir = Path.Combine(AppPaths.ModsDir, safe);
        Directory.CreateDirectory(Path.Combine(dir, @"content\textures"));
        Directory.CreateDirectory(Path.Combine(dir, @"content\sounds"));
        SyncModFolders();
        _log.Ok("Mods", $"Created mod folder '{safe}'");
        return (true, dir);
    }

    public (bool ok, string msg) ImportModZip(string zipPath)
    {
        if (!File.Exists(zipPath)) return (false, "ZIP not found");
        var name = Path.GetFileNameWithoutExtension(zipPath);
        var target = Path.Combine(AppPaths.ModsDir, name);
        try
        {
            Directory.CreateDirectory(target);
            ZipFile.ExtractToDirectory(zipPath, target, overwriteFiles: true);
            SyncModFolders();
            _log.Ok("Mods", $"Imported modpack '{name}'");
            return (true, $"Imported {name}");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public (bool ok, string msg) DeleteMod(string id)
    {
        var entry = _cfg.Config.Mods.Entries.FirstOrDefault(e => e.Id == id);
        if (entry == null) return (false, "Mod not found");
        var dir = Path.Combine(AppPaths.ModsDir, entry.FolderName);
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            _cfg.Config.Mods.Entries.Remove(entry);
            _cfg.Save();
            _log.Ok("Mods", $"Deleted mod '{entry.Name}'");
            return (true, "Deleted");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    // Stage all enabled layered mods + built-in customizers with smart stamp cache
    public async Task<(bool ok, int stagedFiles, string message)> ApplyAllModsAsync(string versionDir, bool force = false)
    {
        if (string.IsNullOrEmpty(versionDir) || !Directory.Exists(versionDir))
            return (false, 0, "No active Roblox version");

        var hash = Path.GetFileName(versionDir);
        var backupRoot = Path.Combine(AppPaths.BackupsDir, $"mods_{hash}");
        var stampPath = Path.Combine(AppPaths.BackupsDir, $"mods_{hash}.stamp");
        var ms = _cfg.Config.Mods;
        var stamp = $"{ms.Enabled}|{ms.DeathSoundMode}|{ms.CustomDeathSoundPath}|{ms.CursorPreset}|{ms.CustomCursorPath}|{ms.CustomShiftlockPath}|{ms.SkyboxPreset}|{ms.SmoothNoTextures}|{string.Join(",", ms.Entries.OrderBy(e => e.Priority).Select(e => $"{e.FolderName}:{e.Enabled}:{e.Priority}"))}";
        if (!force && Directory.Exists(backupRoot) && File.Exists(stampPath) && File.ReadAllText(stampPath) == stamp)
            return (true, 0, "Mods up to date (cached)");

        Directory.CreateDirectory(backupRoot);

        // Restore previously backed-up originals first so disabled mods vanish cleanly
        RestoreBackupTree(backupRoot, versionDir);

        // Restore material textures folder if previously hidden by SmoothNoTextures
        var texDir = Path.Combine(versionDir, @"PlatformContent\pc\textures");
        var texHidden = Path.Combine(versionDir, @"PlatformContent\pc\textures_aether_bak");
        if (Directory.Exists(texHidden) && !Directory.Exists(texDir))
            try { Directory.Move(texHidden, texDir); } catch { }

        if (!ms.Enabled)
        {
            try { File.WriteAllText(stampPath, stamp); } catch { }
            _log.Info("Mods", "Mods disabled — restored clean Roblox assets");
            return (true, 0, "Restored clean assets");
        }

        var count = 0;

        // 1. Built-in Death Sound (Oof / Custom)
        if (ms.DeathSoundMode == "oof")
        {
            var oofCache = await EnsureClassicOofAsync();
            if (!string.IsNullOrEmpty(oofCache) && File.Exists(oofCache))
                if (StageSingleFile(oofCache, versionDir, @"content\sounds\ouch.ogg", backupRoot)) count++;
        }
        else if (ms.DeathSoundMode == "custom" && File.Exists(ms.CustomDeathSoundPath))
        {
            if (StageSingleFile(ms.CustomDeathSoundPath, versionDir, @"content\sounds\ouch.ogg", backupRoot)) count++;
        }

        // 2. Built-in Cursor Studio + Custom Cursor + Shiftlock
        if (ms.CursorPreset != "default")
        {
            var cursorPath = ms.CursorPreset == "custom" ? ms.CustomCursorPath : EnsureGeneratedCursor(ms.CursorPreset);
            if (!string.IsNullOrEmpty(cursorPath) && File.Exists(cursorPath))
            {
                if (StageSingleFile(cursorPath, versionDir, @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png", backupRoot)) count++;
                if (StageSingleFile(cursorPath, versionDir, @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", backupRoot)) count++;
            }
        }
        if (!string.IsNullOrWhiteSpace(ms.CustomShiftlockPath) && File.Exists(ms.CustomShiftlockPath))
            if (StageSingleFile(ms.CustomShiftlockPath, versionDir, @"content\textures\MouseLockedCursor.png", backupRoot)) count++;

        // 3. Built-in Skybox Presets
        if (ms.SkyboxPreset != "default")
        {
            var faces = EnsureGeneratedSkybox(ms.SkyboxPreset);
            foreach (var (face, path) in faces)
            {
                if (StageSingleFile(path, versionDir, $@"content\sky\sky512_{face}.tex", backupRoot)) count++;
                if (StageSingleFile(path, versionDir, $@"content\sky\sky512_{face}.png", backupRoot)) count++;
            }
        }

        // 4. Smooth Plastic / No-Textures FPS Mode
        if (ms.SmoothNoTextures && Directory.Exists(texDir))
        {
            try
            {
                if (!Directory.Exists(texHidden)) Directory.Move(texDir, texHidden);
                Directory.CreateDirectory(texDir);
                count++;
            }
            catch (Exception ex) { _log.Warn("Mods", $"SmoothNoTextures skipped: {ex.Message}"); }
        }

        // 5. Layered user mod folders (applied in priority order)
        foreach (var entry in ms.Entries.Where(e => e.Enabled).OrderBy(e => e.Priority))
        {
            var modRoot = Path.Combine(AppPaths.ModsDir, entry.FolderName);
            if (!Directory.Exists(modRoot)) continue;
            foreach (var srcFile in Directory.EnumerateFiles(modRoot, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(modRoot, srcFile);
                if (StageSingleFile(srcFile, versionDir, rel, backupRoot)) count++;
            }
        }

        try { File.WriteAllText(stampPath, stamp); } catch { }
        _log.Ok("Mods", $"Staged {count} mod files into {hash}");
        return (true, count, $"Staged {count} files");
    }

    private static bool StageSingleFile(string srcFile, string versionDir, string relTarget, string backupRoot)
    {
        try
        {
            var dst = Path.Combine(versionDir, relTarget);
            var bak = Path.Combine(backupRoot, relTarget);
            if (File.Exists(dst) && !File.Exists(bak))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(bak)!);
                File.Copy(dst, bak, false);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Copy(srcFile, dst, true);
            return true;
        }
        catch { return false; }
    }

    private static void RestoreBackupTree(string backupRoot, string versionDir)
    {
        if (!Directory.Exists(backupRoot)) return;
        foreach (var bak in Directory.EnumerateFiles(backupRoot, "*", SearchOption.AllDirectories))
        {
            try
            {
                var rel = Path.GetRelativePath(backupRoot, bak);
                var dst = Path.Combine(versionDir, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                File.Copy(bak, dst, true);
            }
            catch { }
        }
    }

    // Bundled classic Oof sound (with working pinned GitHub mirror fallback)
    public async Task<string> EnsureClassicOofAsync()
    {
        var path = Path.Combine(AppPaths.AssetsDir, "classic_oof.ogg");
        if (File.Exists(path) && new FileInfo(path).Length > 1000) return path;

        var bundled = Path.Combine(AppContext.BaseDirectory, "Assets", "classic_oof.ogg");
        if (File.Exists(bundled) && new FileInfo(bundled).Length > 1000)
        {
            Directory.CreateDirectory(AppPaths.AssetsDir);
            File.Copy(bundled, path, true);
            return path;
        }

        string[] urls =
        {
            "https://raw.githubusercontent.com/bloxstraplabs/bloxstrap/v2.8.0/Bloxstrap/Resources/Mods/Sounds/OldDeath.ogg",
            "https://raw.githubusercontent.com/bloxstraplabs/bloxstrap/v2.5.4/Bloxstrap/Resources/Mods/Sounds/OldDeath.ogg",
            "https://raw.githubusercontent.com/pizzaboxer/bloxstrap/v2.5.4/Bloxstrap/Resources/Mods/Sounds/OldDeath.ogg"
        };
        foreach (var u in urls)
        {
            try
            {
                var data = await _http.GetByteArrayAsync(u);
                if (data.Length > 1000)
                {
                    Directory.CreateDirectory(AppPaths.AssetsDir);
                    await File.WriteAllBytesAsync(path, data);
                    return path;
                }
            }
            catch { }
        }
        return "";
    }

    public async Task<(bool ok, string url, string message)> PrepareDeathSoundPreviewAsync()
    {
        var ms = _cfg.Config.Mods;
        string src = "";
        if (ms.DeathSoundMode == "oof") src = await EnsureClassicOofAsync();
        else if (ms.DeathSoundMode == "custom") src = ms.CustomDeathSoundPath;
        else return (false, "", "Выберите Classic Oof или свой аудиофайл для прослушивания");

        if (string.IsNullOrEmpty(src) || !File.Exists(src))
            return (false, "", "Аудиофайл не найден");

        var ext = Path.GetExtension(src);
        var dstName = "preview_death" + ext;
        var dst = Path.Combine(AppPaths.AssetsDir, dstName);
        if (!src.Equals(dst, StringComparison.OrdinalIgnoreCase)) File.Copy(src, dst, true);
        return (true, $"https://aetherassets.local/{dstName}?v={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}", "OK");
    }

    // Generate clean crisp vector-rendered PNG cursors (64x64)
    private static string EnsureGeneratedCursor(string preset)
    {
        var path = Path.Combine(AppPaths.AssetsDir, $"cursor_{preset}.png");
        if (File.Exists(path)) return path;

        using var bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        switch (preset)
        {
            case "dot":
                using (var bOut = new SolidBrush(Color.FromArgb(220, 0, 0, 0))) g.FillEllipse(bOut, 26, 26, 12, 12);
                using (var bIn = new SolidBrush(Color.White)) g.FillEllipse(bIn, 28, 28, 8, 8);
                break;
            case "crosshair":
                using (var pOut = new Pen(Color.FromArgb(220, 0, 0, 0), 4f))
                {
                    g.DrawLine(pOut, 32, 18, 32, 27); g.DrawLine(pOut, 32, 37, 32, 46);
                    g.DrawLine(pOut, 18, 32, 27, 32); g.DrawLine(pOut, 37, 32, 46, 32);
                }
                using (var pIn = new Pen(Color.FromArgb(255, 91, 245, 196), 2f))
                {
                    g.DrawLine(pIn, 32, 19, 32, 27); g.DrawLine(pIn, 32, 37, 32, 45);
                    g.DrawLine(pIn, 19, 32, 27, 32); g.DrawLine(pIn, 37, 32, 45, 32);
                }
                break;
            case "ring":
                using (var pOut = new Pen(Color.FromArgb(200, 0, 0, 0), 4f)) g.DrawEllipse(pOut, 22, 22, 20, 20);
                using (var pIn = new Pen(Color.White, 2f)) g.DrawEllipse(pIn, 22, 22, 20, 20);
                using (var bDot = new SolidBrush(Color.FromArgb(255, 91, 155, 245))) g.FillEllipse(bDot, 30, 30, 4, 4);
                break;
            case "classic2013":
                PointF[] pts = { new(14, 10), new(14, 48), new(24, 38), new(31, 52), new(37, 49), new(30, 35), new(43, 35) };
                using (var br = new SolidBrush(Color.White)) g.FillPolygon(br, pts);
                using (var pn = new Pen(Color.Black, 2.5f)) g.DrawPolygon(pn, pts);
                break;
        }
        bmp.Save(path, ImageFormat.Png);
        return path;
    }

    // Generate clean procedural skybox textures (512x512)
    private static Dictionary<string, string> EnsureGeneratedSkybox(string preset)
    {
        string[] faces = { "bk", "dn", "ft", "lf", "rt", "up" };
        var result = new Dictionary<string, string>();
        var dir = Path.Combine(AppPaths.AssetsDir, $"sky_{preset}");
        Directory.CreateDirectory(dir);

        var (top, bot, grid) = preset switch
        {
            "void" => (Color.FromArgb(7, 8, 12), Color.FromArgb(14, 17, 24), false),
            "gray" => (Color.FromArgb(128, 132, 140), Color.FromArgb(116, 120, 128), false),
            "twilight" => (Color.FromArgb(15, 23, 48), Color.FromArgb(72, 44, 78), false),
            "cybergrid" => (Color.FromArgb(8, 11, 20), Color.FromArgb(16, 26, 46), true),
            _ => (Color.FromArgb(170, 206, 242), Color.FromArgb(228, 238, 248), false)
        };

        foreach (var f in faces)
        {
            var p = Path.Combine(dir, $"sky512_{f}.png");
            result[f] = p;
            if (File.Exists(p)) continue;

            using var bmp = new Bitmap(256, 256);
            using var g = Graphics.FromImage(bmp);
            var c1 = f == "up" ? top : f == "dn" ? bot : top;
            var c2 = f == "up" ? top : f == "dn" ? bot : bot;
            using var br = new LinearGradientBrush(new Rectangle(0, 0, 256, 256), c1, c2, 90f);
            g.FillRectangle(br, 0, 0, 256, 256);

            if (grid)
            {
                using var pen = new Pen(Color.FromArgb(35, 91, 155, 245), 1f);
                for (int i = 0; i < 256; i += 32) { g.DrawLine(pen, i, 0, i, 256); g.DrawLine(pen, 0, i, 256, i); }
            }
            bmp.Save(p, ImageFormat.Png);
        }
        return result;
    }

    // Built-in Mod Library (real working asset packs installed straight to Mods/)
    public static readonly object[] LibraryCatalog =
    {
        new { id = "snd_oof", name = "Старый «Oof» (2006)", cat = "Звуки", desc = "Возвращает классический звук смерти Roblox (ouch.ogg)", safe = true, icon = "oof" },
        new { id = "pack_retro", name = "Ретро-пак 2013", cat = "Наборы", desc = "Классическая стрелка 2013 + оригинальный звук «Oof»", safe = true, icon = "retro" },
        new { id = "pack_fps", name = "Сборка для FPS", cat = "Наборы", desc = "Лёгкие текстуры + серое небо + зелёный прицел", safe = false, icon = "fps" },
        new { id = "pack_pvp", name = "PvP / Стрелялки", cat = "Наборы", desc = "Тонкий прицел + тёмный ShiftLock + чистый обзор", safe = true, icon = "pvp" },
        new { id = "cur_cross", name = "Тонкий прицел", cat = "Прицелы", desc = "Зелёный крестик для курсора и ShiftLock", safe = true, icon = "cross" },
        new { id = "cur_dot", name = "Белая точка", cat = "Прицелы", desc = "Чёткая точка с тонкой обводкой для шутеров", safe = true, icon = "dot" },
        new { id = "cur_ring", name = "Кольцо с центром", cat = "Прицелы", desc = "Минимальное кольцо для обби и аима", safe = true, icon = "ring" },
        new { id = "cur_2013", name = "Стрелка 2013", cat = "Прицелы", desc = "Оригинальный курсор старого Roblox", safe = true, icon = "arrow" },
        new { id = "cur_sl_dark", name = "Тёмный ShiftLock", cat = "Прицелы", desc = "Контрастная иконка вместо стандартного замка", safe = true, icon = "shift" },
        new { id = "tex_clean_gray", name = "Чистые серые блоки", cat = "Текстуры", desc = "Заменяет 17 материалов (кирпич, бетон, дерево, трава)", safe = false, icon = "blocks" },
        new { id = "tex_dark_matte", name = "Тёмные поверхности", cat = "Текстуры", desc = "Матовые тёмно-серые блоки без лишнего шума", safe = false, icon = "darkblocks" },
        new { id = "sky_stars", name = "Звёздная ночь", cat = "Небо", desc = "Кубическое небо с 100+ звёздами на каждую грань", safe = true, icon = "stars" },
        new { id = "sky_sunset", name = "Закат", cat = "Небо", desc = "Тёплое вечернее небо без слепящего солнца", safe = true, icon = "sunset" }
    };

    public async Task<(bool ok, string message)> InstallLibraryModAsync(string id, string versionDir)
    {
        var folder = $"Lib_{id}";
        var modDir = Path.Combine(AppPaths.ModsDir, folder);
        try
        {
            if (Directory.Exists(modDir)) Directory.Delete(modDir, true);
            Directory.CreateDirectory(modDir);

            string displayName = id;
            switch (id)
            {
                case "snd_oof":
                    displayName = "Старый Oof (2006)";
                    var oof = await EnsureClassicOofAsync();
                    if (string.IsNullOrEmpty(oof) || !File.Exists(oof))
                        return (false, "Не удалось скачать classic_oof.ogg — проверьте интернет или VPN");
                    CopyIntoMod(modDir, @"content\sounds\ouch.ogg", oof);
                    break;

                case "sky_stars":
                case "sky_dark":
                case "sky_sunset":
                case "sky_gray":
                    displayName = id switch { "sky_stars" => "Звёздная ночь", "sky_dark" => "Тёмный минимал", "sky_sunset" => "Закат", _ => "Серое небо (FPS)" };
                    GenerateSkyIntoMod(modDir, id);
                    break;

                case "tex_clean_gray":
                    displayName = "Чистые серые блоки";
                    GenerateFlatTexturesIntoMod(modDir, Color.FromArgb(148, 152, 160), Color.FromArgb(132, 136, 144));
                    break;

                case "tex_dark_matte":
                    displayName = "Тёмные поверхности";
                    GenerateFlatTexturesIntoMod(modDir, Color.FromArgb(46, 48, 56), Color.FromArgb(36, 38, 44));
                    break;

                case "pack_retro":
                    displayName = "Ретро-пак 2013";
                    var rCur = EnsureGeneratedCursor("classic2013");
                    CopyIntoMod(modDir, @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png", rCur);
                    CopyIntoMod(modDir, @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", rCur);
                    var rOof = await EnsureClassicOofAsync();
                    if (!string.IsNullOrEmpty(rOof) && File.Exists(rOof))
                        CopyIntoMod(modDir, @"content\sounds\ouch.ogg", rOof);
                    break;

                case "pack_pvp":
                    displayName = "PvP / Стрелялки";
                    var pvpCur = EnsureGeneratedCursor("crosshair");
                    CopyIntoMod(modDir, @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png", pvpCur);
                    CopyIntoMod(modDir, @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", pvpCur);
                    CopyIntoMod(modDir, @"content\textures\MouseLockedCursor.png", pvpCur);
                    GenerateSkyIntoMod(modDir, "sky_gray");
                    break;

                case "pack_fps":
                    displayName = "Сборка для FPS";
                    GenerateSkyIntoMod(modDir, "sky_gray");
                    GenerateFlatTexturesIntoMod(modDir, Color.FromArgb(142, 146, 154), Color.FromArgb(128, 132, 140));
                    var fpCur = EnsureGeneratedCursor("crosshair");
                    CopyIntoMod(modDir, @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png", fpCur);
                    CopyIntoMod(modDir, @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", fpCur);
                    CopyIntoMod(modDir, @"content\textures\MouseLockedCursor.png", fpCur);
                    break;

                case "cur_cross":
                case "cur_dot":
                case "cur_ring":
                case "cur_2013":
                    var preset = id switch { "cur_cross" => "crosshair", "cur_dot" => "dot", "cur_ring" => "ring", _ => "classic2013" };
                    displayName = id switch { "cur_cross" => "Тонкий прицел", "cur_dot" => "Белая точка", "cur_ring" => "Кольцо с центром", _ => "Стрелка 2013" };
                    var cp = EnsureGeneratedCursor(preset);
                    CopyIntoMod(modDir, @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png", cp);
                    CopyIntoMod(modDir, @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", cp);
                    CopyIntoMod(modDir, @"content\textures\MouseLockedCursor.png", cp);
                    break;

                case "cur_sl_dark":
                    displayName = "Тёмный ShiftLock";
                    var slPath = Path.Combine(AppPaths.AssetsDir, "shiftlock_dark.png");
                    if (!File.Exists(slPath))
                    {
                        using var bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
                        using var g = Graphics.FromImage(bmp);
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.Clear(Color.Transparent);
                        using (var br = new SolidBrush(Color.FromArgb(205, 14, 14, 18))) g.FillEllipse(br, 14, 14, 36, 36);
                        using (var pn = new Pen(Color.FromArgb(230, 240, 240, 245), 2.5f)) g.DrawEllipse(pn, 14, 14, 36, 36);
                        using (var dot = new SolidBrush(Color.White)) g.FillEllipse(dot, 29, 29, 6, 6);
                        bmp.Save(slPath, ImageFormat.Png);
                    }
                    CopyIntoMod(modDir, @"content\textures\MouseLockedCursor.png", slPath);
                    break;

                default:
                    return (false, "Неизвестный мод");
            }

            SyncModFolders();
            var entry = _cfg.Config.Mods.Entries.FirstOrDefault(e => e.FolderName.Equals(folder, StringComparison.OrdinalIgnoreCase));
            if (entry != null) { entry.Name = displayName; entry.Enabled = true; }
            _cfg.Config.Mods.Enabled = true;
            _cfg.Save();

            if (!string.IsNullOrEmpty(versionDir))
                await ApplyAllModsAsync(versionDir, force: true);

            _log.Ok("Mods", $"Installed library mod: {displayName}");
            return (true, $"Мод «{displayName}» установлен и включён!");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static void CopyIntoMod(string modDir, string rel, string src)
    {
        var dst = Path.Combine(modDir, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
        File.Copy(src, dst, true);
    }

    private static void GenerateSkyIntoMod(string modDir, string skyId)
    {
        string[] faces = { "bk", "dn", "ft", "lf", "rt", "up" };
        var (top, bot, stars) = skyId switch
        {
            "sky_stars" => (Color.FromArgb(5, 7, 14), Color.FromArgb(18, 24, 42), true),
            "sky_dark" => (Color.FromArgb(9, 9, 12), Color.FromArgb(19, 19, 24), false),
            "sky_sunset" => (Color.FromArgb(36, 22, 64), Color.FromArgb(188, 96, 66), false),
            _ => (Color.FromArgb(128, 132, 140), Color.FromArgb(112, 116, 124), false)
        };
        var rng = new Random(42);
        foreach (var f in faces)
        {
            var png = Path.Combine(modDir, "content", "sky", $"sky512_{f}.png");
            var tex = Path.Combine(modDir, "content", "sky", $"sky512_{f}.tex");
            Directory.CreateDirectory(Path.GetDirectoryName(png)!);
            using var bmp = new Bitmap(512, 512);
            using var g = Graphics.FromImage(bmp);
            var c1 = f == "dn" ? bot : top;
            var c2 = f == "up" ? top : bot;
            using var br = new LinearGradientBrush(new Rectangle(0, 0, 512, 512), c1, c2, 90f);
            g.FillRectangle(br, 0, 0, 512, 512);
            if (stars && f != "dn")
            {
                for (int i = 0; i < 110; i++)
                {
                    var x = rng.Next(0, 512);
                    var y = rng.Next(0, f == "up" ? 512 : 340);
                    var a = rng.Next(120, 255);
                    var sz = rng.Next(1, 3);
                    using var sb = new SolidBrush(Color.FromArgb(a, 245, 248, 255));
                    g.FillEllipse(sb, x, y, sz, sz);
                }
            }
            bmp.Save(png, ImageFormat.Png);
            File.Copy(png, tex, true);
        }
    }

    private static void GenerateFlatTexturesIntoMod(string modDir, Color cBase, Color cEdge)
    {
        var texPath = Path.Combine(AppPaths.AssetsDir, $"flat_{cBase.R}_{cBase.G}_{cBase.B}.dds");
        if (!File.Exists(texPath))
            WriteUncompressedBgraDds(texPath, 64, 64, cBase, cEdge);
        var mats = new[] { "brick", "cobblestone", "concrete", "corrodedmetal", "diamondplate", "fabric", "foil", "granite", "grass", "ice", "marble", "metal", "pebble", "sand", "slate", "wood", "woodplanks" };
        foreach (var m in mats)
            CopyIntoMod(modDir, $@"PlatformContent\pc\textures\{m}\diffuse.dds", texPath);
    }

    // Valid 128-byte DDS header + uncompressed 32-bit BGRA pixels (readable by Roblox D3D/Vulkan)
    private static void WriteUncompressedBgraDds(string path, int w, int h, Color cBase, Color cEdge)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        bw.Write(0x20534444u); // "DDS "
        bw.Write(124u);        // dwSize
        bw.Write(0x0002100Fu); // DDSD_CAPS|HEIGHT|WIDTH|PIXELFORMAT|PITCH
        bw.Write((uint)h);
        bw.Write((uint)w);
        bw.Write((uint)(w * 4)); // pitch
        bw.Write(0u);          // depth
        bw.Write(1u);          // mipMapCount
        for (int i = 0; i < 11; i++) bw.Write(0u);
        // DDS_PIXELFORMAT (32 bytes)
        bw.Write(32u);
        bw.Write(0x00000041u); // DDPF_RGB | DDPF_ALPHAPIXELS
        bw.Write(0u);          // fourCC
        bw.Write(32u);         // RGBBitCount
        bw.Write(0x00FF0000u); // RBitMask
        bw.Write(0x0000FF00u); // GBitMask
        bw.Write(0x000000FFu); // BBitMask
        bw.Write(0xFF000000u); // ABitMask
        bw.Write(0x00001000u); // DDSCAPS_TEXTURE
        for (int i = 0; i < 4; i++) bw.Write(0u);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = (x == 0 || y == 0 || x == w - 1 || y == h - 1) ? cEdge : cBase;
                bw.Write(c.B); bw.Write(c.G); bw.Write(c.R); bw.Write((byte)255);
            }
    }
}
