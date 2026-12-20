using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using AetherStrap.Models;

namespace AetherStrap.Services;

public sealed class ConfigService
{
    private readonly LogService _log;
    private readonly object _lock = new();
    public AppConfig Config { get; private set; } = new();

    public static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public ConfigService(LogService log)
    {
        _log = log;
        Load();
    }

    public void Load()
    {
        AppPaths.EnsureAll();
        lock (_lock)
        {
            if (!File.Exists(AppPaths.ConfigFile))
            {
                Config = CreateDefault();
                Save();
                return;
            }
            try
            {
                var json = File.ReadAllText(AppPaths.ConfigFile);
                Config = JsonSerializer.Deserialize<AppConfig>(json, JsonOpts) ?? CreateDefault();
                EnsureBuiltInProfiles();
                if (CleanAndMigratePlaytime()) Save();
            }
            catch (Exception ex)
            {
                _log.Error("Config", $"Failed to parse config.json: {ex.Message}");
                Config = CreateDefault();
            }
        }
    }

    public void Save()
    {
        lock (_lock)
        {
            try
            {
                var json = JsonSerializer.Serialize(Config, JsonOpts);
                var tmp = AppPaths.ConfigFile + ".tmp";
                File.WriteAllText(tmp, json);
                File.Move(tmp, AppPaths.ConfigFile, true);
            }
            catch (Exception ex) { _log.Error("Config", $"Save error: {ex.Message}"); }
        }
    }

    public void Update(AppConfig updated)
    {
        lock (_lock)
        {
            // Preserve backend-managed playtime & history so UI config.save never clobbers live tracking
            updated.Playtime = Config.Playtime ?? new();
            updated.PlaytimeMigrated = Config.PlaytimeMigrated;
            updated.History = Config.History ?? new();
            Config = updated;
            EnsureBuiltInProfiles();
        }
        Save();
    }

    private bool CleanAndMigratePlaytime()
    {
        bool changed = false;
        Config.Playtime ??= new();
        Config.History ??= new();

        int beforeHist = Config.History.Count;
        Config.History.RemoveAll(h => h.PlaceId <= 0 || string.IsNullOrWhiteSpace(h.GameName) || h.GameName.Equals("Roblox", StringComparison.OrdinalIgnoreCase));
        if (Config.History.Count != beforeHist) changed = true;

        var badKeys = Config.Playtime.Where(kv => kv.Key <= 0 || kv.Value == null || kv.Value.PlaceId <= 0 || kv.Value.Name.Equals("Roblox", StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList();
        foreach (var k in badKeys) { Config.Playtime.Remove(k); changed = true; }

        if (!Config.PlaytimeMigrated)
        {
            foreach (var h in Config.History)
            {
                if (h.PlaceId <= 0 || h.DurationSec < 10) continue;
                if (!Config.Playtime.TryGetValue(h.PlaceId, out var st))
                {
                    st = new GamePlaytimeStat
                    {
                        PlaceId = h.PlaceId,
                        Name = h.GameName,
                        IconUrl = h.ThumbnailUrl ?? "",
                        FirstPlayedAt = h.StartedAt,
                        LastPlayedAt = h.StartedAt
                    };
                    Config.Playtime[h.PlaceId] = st;
                }
                st.TotalSeconds += h.DurationSec;
                st.SessionCount++;
                if (h.DurationSec > st.LongestSessionSec) st.LongestSessionSec = h.DurationSec;
                if (string.IsNullOrWhiteSpace(st.Name) || st.Name.StartsWith("Place ")) st.Name = h.GameName;
                if (string.IsNullOrWhiteSpace(st.IconUrl) && !string.IsNullOrWhiteSpace(h.ThumbnailUrl)) st.IconUrl = h.ThumbnailUrl;
                if (!string.IsNullOrWhiteSpace(h.StartedAt))
                {
                    if (string.IsNullOrEmpty(st.FirstPlayedAt) || string.CompareOrdinal(h.StartedAt, st.FirstPlayedAt) < 0) st.FirstPlayedAt = h.StartedAt;
                    if (string.IsNullOrEmpty(st.LastPlayedAt) || string.CompareOrdinal(h.StartedAt, st.LastPlayedAt) > 0) st.LastPlayedAt = h.StartedAt;
                    var dayKey = h.StartedAt.Length >= 10 ? h.StartedAt[..10] : DateTime.Now.ToString("yyyy-MM-dd");
                    st.DailySeconds[dayKey] = st.DailySeconds.GetValueOrDefault(dayKey) + h.DurationSec;
                }
            }
            Config.PlaytimeMigrated = true;
            changed = true;
        }
        return changed;
    }

    public string ExportJson() => JsonSerializer.Serialize(Config, JsonOpts);

    public bool ImportJson(string json, out string error)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<AppConfig>(json, JsonOpts);
            if (parsed == null) { error = "Invalid JSON"; return false; }
            Update(parsed);
            error = "";
            return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    // Named config snapshots for instant 1-click rollback
    private static string SnapDir => Path.Combine(AppPaths.BackupsDir, "snapshots");

    public List<object> ListSnapshots()
    {
        Directory.CreateDirectory(SnapDir);
        return Directory.EnumerateFiles(SnapDir, "*.json")
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Select(f => (object)new
            {
                file = f.Name,
                name = Path.GetFileNameWithoutExtension(f.Name),
                date = f.LastWriteTime.ToString("yyyy-MM-dd HH:mm"),
                sizeBytes = f.Length
            }).ToList();
    }

    public (bool ok, string file) CreateSnapshot(string name)
    {
        Directory.CreateDirectory(SnapDir);
        var safe = string.Concat(name.Trim().Where(c => !Path.GetInvalidFileNameChars().Contains(c)));
        if (string.IsNullOrWhiteSpace(safe)) safe = $"Snapshot_{DateTime.Now:yyyyMMdd_HHmm}";
        var file = safe + ".json";
        File.WriteAllText(Path.Combine(SnapDir, file), ExportJson());
        _log.Ok("Snapshots", $"Saved config snapshot '{safe}'");
        return (true, file);
    }

    public (bool ok, string error) RestoreSnapshot(string file)
    {
        var path = Path.Combine(SnapDir, Path.GetFileName(file));
        if (!File.Exists(path)) return (false, "Snapshot not found");
        var ok = ImportJson(File.ReadAllText(path), out var err);
        if (ok) _log.Ok("Snapshots", $"Restored snapshot '{file}'");
        return (ok, err);
    }

    public bool DeleteSnapshot(string file)
    {
        var path = Path.Combine(SnapDir, Path.GetFileName(file));
        if (!File.Exists(path)) return false;
        File.Delete(path);
        return true;
    }

    private AppConfig CreateDefault()
    {
        var cfg = new AppConfig();
        cfg.Favorites = new List<FavoriteGame>
        {
            new() { PlaceId = 2753915549, Name = "Blox Fruits", Creator = "Gamer Robot Inc" },
            new() { PlaceId = 10449761463, Name = "The Strongest Battlegrounds", Creator = "Yielding Arts" },
            new() { PlaceId = 6516141723, Name = "DOORS", Creator = "LSPLASH" },
            new() { PlaceId = 13772394625, Name = "Blade Ball", Creator = "Wiggity" }
        };
        Config = cfg;
        EnsureBuiltInProfiles();
        return cfg;
    }

    private void EnsureBuiltInProfiles()
    {
        if (Config.FFlags.Profiles.Count > 0) return;
        Config.FFlags.Profiles = new List<FFlagProfile>
        {
            new()
            {
                Id = "default", Name = "Balanced Crisp", Description = "240 FPS unlock, zero telemetry, clean DX11",
                Presets = new FFlagPresets { UnlockFps = true, FpsCap = 240, DisableTelemetry = true, DisableAds = true, AltEnterFullscreen = true }
            },
            new()
            {
                Id = "esports", Name = "Esports Low-Latency", Description = "Max FPS, minimal post-FX, crisp shadows off, lowest frame time",
                Presets = new FFlagPresets { RenderingApi = "d3d11", UnlockFps = true, FpsCap = 999, LightingMode = "voxel", TextureQuality = 0, MsaaLevel = "0", DisablePostFx = true, DisablePlayerShadows = true, DisableGrass = true, DisableTelemetry = true, DisableAds = true, AltEnterFullscreen = true, LowPolyMeshes = true }
            },
            new()
            {
                Id = "potato", Name = "Ultra Potato FPS", Description = "Maximum performance on low-end GPUs & laptops",
                Presets = new FFlagPresets { RenderingApi = "d3d10", UnlockFps = true, FpsCap = 240, LightingMode = "voxel", TextureQuality = 0, MsaaLevel = "0", DisablePostFx = true, DisablePlayerShadows = true, DisableGrass = true, GraySky = true, LowPolyMeshes = true, PauseVoxelizer = true, DisableTelemetry = true, DisableAds = true, MeshLodBias = 3 }
            },
            new()
            {
                Id = "cinematic", Name = "Ultra Fidelity", Description = "Future lighting, 4x MSAA, ultra textures, high visual fidelity",
                Presets = new FFlagPresets { RenderingApi = "d3d11", UnlockFps = true, FpsCap = 240, LightingMode = "future", TextureQuality = 3, MsaaLevel = "4", DisablePostFx = false, PreserveRenderingQuality = true, DisableTelemetry = true, DisableAds = true }
            }
        };
    }
}
