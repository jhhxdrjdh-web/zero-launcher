using System.IO;
using System.Text.Json;
using AetherStrap.Models;

namespace AetherStrap.Services;

public sealed class FFlagService
{
    private readonly ConfigService _cfg;
    private readonly LogService _log;

    public FFlagService(ConfigService cfg, LogService log)
    {
        _cfg = cfg;
        _log = log;
    }

    // Build effective FFlag dictionary from presets + custom flags + optional per-game profile
    public Dictionary<string, object> BuildEffectiveFlags(long placeId = 0)
    {
        var ff = _cfg.Config.FFlags;
        var presets = ff.Presets;
        var custom = ff.CustomFlags;

        if (placeId > 0 && ff.PerGameProfiles.TryGetValue(placeId.ToString(), out var profId))
        {
            var prof = ff.Profiles.FirstOrDefault(p => p.Id == profId);
            if (prof != null)
            {
                presets = prof.Presets;
                custom = prof.CustomFlags;
                _log.Info("FFlags", $"Using per-game profile '{prof.Name}' for PlaceId {placeId}");
            }
        }

        var flags = CompilePresets(presets);
        if (_cfg.Config.Optimizer.Enabled && _cfg.Config.Optimizer.NetworkTuning)
        {
            flags["DFIntConnectionMTUSize"] = 1400;
            flags["DFIntRakNetResendRttMultiple"] = 1;
            flags["DFIntMaxProcessPacketsJobScaling"] = 200;
        }
        if (_cfg.Config.Optimizer.AutoFixImages)
        {
            flags["DFFlagHttpUseRbxStorage10"] = true;
            flags["DFIntHttpCacheCleanMinFilesRequired"] = 0;
            flags["DFFlagEnableTextureGenerator"] = true;
            flags["DFIntTextureCompositorActiveJobs"] = 4;
            flags["DFIntNumAssetsMaxToPreload"] = 2147483647;
            flags["DFIntHttpCurlConnectionCacheSize"] = 64;
            flags["DFIntHttpBatchApi_maxReqs"] = 50;
        }
        foreach (var kv in custom)
            flags[kv.Key] = NormalizeJsonValue(kv.Value);

        return flags;
    }

    public static Dictionary<string, object> CompilePresets(FFlagPresets p)
    {
        var f = new Dictionary<string, object>();

        // Rendering API
        switch (p.RenderingApi)
        {
            case "d3d11":
                f["FFlagDebugGraphicsPreferD3D11"] = true;
                f["FFlagDebugGraphicsDisableDirect3D11"] = false;
                break;
            case "d3d10":
                f["FFlagDebugGraphicsPreferD3D11FL10"] = true;
                break;
            case "vulkan":
                f["FFlagDebugGraphicsPreferVulkan"] = true;
                break;
            case "opengl":
                f["FFlagDebugGraphicsPreferOpenGL"] = true;
                break;
        }

        // FPS Cap
        if (p.UnlockFps && p.FpsCap > 0)
            f["DFIntTaskSchedulerTargetFps"] = p.FpsCap;

        // Lighting
        switch (p.LightingMode)
        {
            case "voxel":
                f["DFFlagDebugRenderForceTechnologyVoxel"] = true;
                break;
            case "shadowmap":
                f["FFlagDebugForceFutureIsBrightPhase2"] = true;
                break;
            case "future":
                f["FFlagDebugForceFutureIsBrightPhase3"] = true;
                break;
            case "compatibility":
                f["FFlagDebugForceFutureIsBrightPhase1"] = true;
                break;
            case "unified":
                f["FFlagRenderUnifiedLighting"] = true;
                break;
        }

        // Texture quality, Potato mode & MSAA
        if (p.DisableTextures)
        {
            f["DFFlagTextureQualityOverrideEnabled"] = true;
            f["DFIntTextureQualityOverride"] = 0;
            f["FIntRenderMaxTextureSize"] = 1;
        }
        else if (p.TextureQuality >= 0 && p.TextureQuality <= 3)
        {
            f["DFFlagTextureQualityOverrideEnabled"] = true;
            f["DFIntTextureQualityOverride"] = p.TextureQuality;
        }
        if (p.MsaaLevel is "0" or "1" or "2" or "4" or "8" && int.TryParse(p.MsaaLevel, out var msaa))
            f["FIntDebugForceMSAASamples"] = msaa;

        // Visual & Performance toggles + fine sliders
        if (p.DisablePostFx) f["FFlagDisablePostFx"] = true;
        if (p.DisablePlayerShadows) f["FIntRenderShadowIntensity"] = 0;
        else if (p.ShadowIntensity >= 0 && p.ShadowIntensity < 100) f["FIntRenderShadowIntensity"] = p.ShadowIntensity;

        if (p.DisableGrass || p.GrassDistance == 0)
        {
            f["FIntFRMMinGrassDistance"] = 0;
            f["FIntFRMMaxGrassDistance"] = 0;
            f["FIntRenderGrassDetailStrands"] = 0;
        }
        else if (p.GrassDistance != 150)
        {
            f["FIntFRMMinGrassDistance"] = p.GrassDistance / 2;
            f["FIntFRMMaxGrassDistance"] = p.GrassDistance;
        }
        if (p.RenderDistance > 0 && p.RenderDistance <= 21)
            f["DFIntDebugFRMQualityLevelOverride"] = p.RenderDistance;
        if (p.DisableFog)
        {
            f["FIntRenderFogStart"] = 999999;
            f["FIntRenderFogEnd"] = 1000000;
        }
        if (p.DisableMotionBlur) f["FFlagDebugDisableMotionBlur"] = true;
        if (p.DisableParticles) f["FFlagDebugDisableParticles"] = true;
        if (p.DisableWind) f["FFlagGlobalWindActivated"] = false;
        if (p.DisableVsync) f["FFlagDebugGraphicsDisableVSync"] = true;
        if (p.ShowDebugFps) f["FFlagDebugDisplayFPS"] = true;
        if (p.EnableMicroProfiler) f["FFlagDebugMicroProfiler"] = true;
        if (p.MtuSize >= 1200 && p.MtuSize <= 1492) f["DFIntConnectionMTUSize"] = p.MtuSize;
        if (p.RakNetResendRtt >= 1 && p.RakNetResendRtt <= 5) f["DFIntRakNetResendRttMultiple"] = p.RakNetResendRtt;
        if (p.MaxPacketsScaling >= 50 && p.MaxPacketsScaling <= 500) f["DFIntMaxProcessPacketsJobScaling"] = p.MaxPacketsScaling;
        if (p.PacketTimeoutMs >= 5000 && p.PacketTimeoutMs <= 60000) f["DFIntRakNetConnectionTimeoutMs"] = p.PacketTimeoutMs;
        if (p.GraySky) f["FFlagDebugSkyGray"] = true;
        if (p.LowPolyMeshes)
        {
            f["DFIntCSGLevelOfDetailSwitchingDistance"] = 0;
            f["DFIntCSGLevelOfDetailSwitchingDistanceL12"] = 0;
            f["DFIntCSGLevelOfDetailSwitchingDistanceL23"] = 0;
            f["DFIntCSGLevelOfDetailSwitchingDistanceL34"] = 0;
        }
        if (p.PauseVoxelizer) f["DFFlagDebugPauseVoxelizer"] = true;
        if (p.PreserveRenderingQuality) f["DFFlagDisableDPIScale"] = false;
        else if (p.BetterDpiScaling) f["DFFlagDisableDPIScale"] = true;
        if (p.AltEnterFullscreen) f["FFlagHandleAltEnterFullscreenManually"] = false;
        if (p.DisableDesktopApp) f["FFlagEnableInGameMenuChromeABTest3"] = false;

        // Telemetry & Ads reduction
        if (p.DisableTelemetry)
        {
            f["FFlagDebugDisableTelemetryEphemeralCounter"] = true;
            f["FFlagDebugDisableTelemetryEphemeralStat"] = true;
            f["FFlagDebugDisableTelemetryEventIngest"] = true;
            f["FFlagDebugDisableTelemetryPoint"] = true;
            f["FFlagDebugDisableTelemetryV2Counter"] = true;
            f["FFlagDebugDisableTelemetryV2Event"] = true;
            f["FFlagDebugDisableTelemetryV2Stat"] = true;
        }
        if (p.DisableAds)
        {
            f["FFlagAdServiceEnabled"] = false;
            f["FFlagEnableSponsoredAdsPerTileTooltipExperienceFooter"] = false;
        }

        // Menu UI Style
        switch (p.MenuStyle)
        {
            case "v1":
                f["FFlagDisableNewIGMinDUA"] = true;
                f["FFlagEnableInGameMenuControls"] = false;
                break;
            case "v2":
                f["FFlagDisableNewIGMinDUA"] = false;
                f["FFlagEnableInGameMenuChrome"] = false;
                break;
            case "chrome":
                f["FFlagEnableInGameMenuChrome"] = true;
                break;
        }

        if (p.HideGuiGroupId > 0) f["DFIntCanHideGuiGroupId"] = p.HideGuiGroupId;
        if (p.ChatStyle == "legacy") f["FFlagEnableTextChatService"] = false;
        else if (p.ChatStyle == "modern") f["FFlagEnableTextChatService"] = true;
        if (p.CompactTopBar) f["FFlagEnableInGameMenuChromeABTest2"] = false;
        if (p.HideVoiceIndicator) f["FFlagVoiceChatDisableMicrophoneIndicator"] = true;
        if (p.DisablePlayerList) f["FFlagDisableNewIGMPlayerList"] = true;
        if (p.MipmapBias != 0) f["FIntTerrainArraySliceSize"] = Math.Clamp(4 + p.MipmapBias, 1, 16);
        if (p.MeshLodBias > 0) f["DFIntRenderClampRoughnessMax"] = p.MeshLodBias * 100;

        return f;
    }

    // Write ClientSettings\ClientAppSettings.json to target Roblox version folder
    public (bool ok, int count, string path) ApplyToVersion(string versionDir, long placeId = 0)
    {
        if (string.IsNullOrWhiteSpace(versionDir) || !Directory.Exists(versionDir))
            return (false, 0, "");

        var settingsDir = Path.Combine(versionDir, "ClientSettings");
        var targetFile = Path.Combine(settingsDir, "ClientAppSettings.json");
        Directory.CreateDirectory(settingsDir);

        if (!_cfg.Config.FFlags.Enabled)
        {
            if (File.Exists(targetFile)) File.Delete(targetFile);
            _log.Info("FFlags", "FastFlags disabled — cleared ClientAppSettings.json");
            return (true, 0, targetFile);
        }

        var flags = BuildEffectiveFlags(placeId);
        var json = JsonSerializer.Serialize(flags, new JsonSerializerOptions { WriteIndented = true });
        using (var _ = JsonDocument.Parse(json)) { }

        if (File.Exists(targetFile))
        {
            var backup = Path.Combine(AppPaths.BackupsDir, "ClientAppSettings.prev.json");
            try { File.Copy(targetFile, backup, true); } catch { }
        }

        var tmp = targetFile + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, targetFile, true);
        _log.Ok("FFlags", $"Applied {flags.Count} FastFlags -> {targetFile}");
        return (true, flags.Count, targetFile);
    }

    // Validate raw JSON and lint common Roblox FFlag prefixes
    public object ValidateRawJson(string rawJson)
    {
        var warnings = new List<string>();
        try
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(rawJson);
            if (dict == null) return new { valid = false, error = "Root must be a JSON object {}", count = 0, warnings };

            string[] prefixes = { "FFlag", "DFFlag", "SFFlag", "FInt", "DFInt", "SFInt", "FString", "DFString", "SFString", "FLog", "DFLog" };
            foreach (var kv in dict)
            {
                if (!prefixes.Any(p => kv.Key.StartsWith(p, StringComparison.Ordinal)))
                    warnings.Add($"Unusual prefix: {kv.Key}");
                if ((kv.Key.StartsWith("FFlag") || kv.Key.StartsWith("DFFlag")) && kv.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False or JsonValueKind.String))
                    warnings.Add($"Flag {kv.Key} expects bool");
            }
            return new { valid = true, error = "", count = dict.Count, warnings };
        }
        catch (Exception ex)
        {
            return new { valid = false, error = ex.Message, count = 0, warnings };
        }
    }

    private static object NormalizeJsonValue(object val)
    {
        if (val is not JsonElement je) return val;
        return je.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when je.TryGetInt64(out var i) => i,
            JsonValueKind.Number => je.GetDouble(),
            JsonValueKind.String => je.GetString() ?? "",
            _ => je.ToString()
        };
    }
}
