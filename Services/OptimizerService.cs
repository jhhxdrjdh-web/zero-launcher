using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using AetherStrap.Models;
using Microsoft.Win32;

namespace AetherStrap.Services;

public sealed class OptimizerService
{
    private readonly ConfigService _cfg;
    private readonly LogService _log;
    private SystemSpecs? _specs;
    private bool _timerActive;
    private string? _savedPowerPlanGuid;

    [DllImport("ntdll.dll")]
    private static extern int NtSetTimerResolution(uint desiredResolution, bool setResolution, out uint currentResolution);

    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint uPeriod);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanOpenHandle(uint dwClientVersion, IntPtr pReserved, out uint pdwNegotiatedVersion, out IntPtr phClientHandle);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved, out IntPtr ppInterfaceList);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanSetInterface(IntPtr hClientHandle, ref Guid pInterfaceGuid, int opCode, uint dwDataSize, IntPtr pData, IntPtr pReserved);

    [DllImport("wlanapi.dll")]
    private static extern void WlanFreeMemory(IntPtr pMemory);

    private bool _mmTimer1MsActive;
    private readonly List<Guid> _wifiScanDisabledGuids = new();

    [DllImport("psapi.dll")]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplaySettings(string? deviceName, int modeNum, ref DEVMODE devMode);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
    }

    private readonly List<(int pid, ProcessPriorityClass orig)> _savedBrowserPrios = new();
    private readonly object _multiOptLock = new();
    private CancellationTokenSource? _multiOptCts;
    public bool IsTimerResolutionActive => _timerActive;
    public bool IsGameModeBoostActive { get; private set; }

    public OptimizerService(ConfigService cfg, LogService log)
    {
        _cfg = cfg;
        _log = log;
        if (_cfg.Config.Optimizer.MultiAccountOptEnabled)
            StartMultiAccountOptimizer();
    }

    public void StartMultiAccountOptimizer()
    {
        lock (_multiOptLock)
        {
            if (_multiOptCts != null) return;
            _multiOptCts = new CancellationTokenSource();
            var ct = _multiOptCts.Token;
            _ = Task.Run(() => MultiAccountOptLoopAsync(ct), ct);
        }
        _log.Ok("MultiOpt", "Оптимизация мультиаккаунта Roblox запущена (Idle, все ядра, RAM trim 60с)");
    }

    public void StopMultiAccountOptimizer(bool restoreNormalPriority = true)
    {
        lock (_multiOptLock)
        {
            if (_multiOptCts != null)
            {
                try { _multiOptCts.Cancel(); } catch { }
                try { _multiOptCts.Dispose(); } catch { }
                _multiOptCts = null;
            }
        }
        if (restoreNormalPriority)
        {
            foreach (var name in new[] { "RobloxPlayerBeta", "RobloxCrashHandler" })
            {
                foreach (var p in Process.GetProcessesByName(name))
                {
                    try { if (!p.HasExited && p.PriorityClass != ProcessPriorityClass.Normal) p.PriorityClass = ProcessPriorityClass.Normal; }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
        }
        _log.Info("MultiOpt", "Оптимизация мультиаккаунта Roblox остановлена, приоритет возвращён в Normal");
    }

    private async Task MultiAccountOptLoopAsync(CancellationToken ct)
    {
        var lastTrimUtc = DateTime.MinValue;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!_cfg.Config.Optimizer.MultiAccountOptEnabled) break;
                var now = DateTime.UtcNow;
                bool doTrim = (now - lastTrimUtc).TotalSeconds >= 60;
                bool trimmedAny = false;

                foreach (var name in new[] { "RobloxPlayerBeta", "RobloxCrashHandler" })
                {
                    foreach (var p in Process.GetProcessesByName(name))
                    {
                        try
                        {
                            if (p.HasExited) continue;
                            if (p.PriorityClass != ProcessPriorityClass.Idle)
                                p.PriorityClass = ProcessPriorityClass.Idle;
                            if (doTrim && name == "RobloxPlayerBeta")
                            {
                                EmptyWorkingSet(p.Handle);
                                trimmedAny = true;
                            }
                        }
                        catch { }
                        finally { p.Dispose(); }
                    }
                }
                if (doTrim && trimmedAny) lastTrimUtc = now;
            }
            catch { }
            try { await Task.Delay(5000, ct); } catch { break; }
        }
    }

    // Scan actual PC hardware (CPU, GPU, VRAM, RAM, Monitor Hz, Power Plan)
    public SystemSpecs DetectHardware(bool force = false)
    {
        if (!force && _specs != null) return _specs;
        var s = new SystemSpecs
        {
            LogicalCores = Environment.ProcessorCount,
            PhysicalCores = Math.Max(1, Environment.ProcessorCount / 2),
            OsVersion = $"Windows {Environment.OSVersion.Version}"
        };

        try
        {
            using var cpuQ = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
            foreach (var obj in cpuQ.Get())
            {
                s.CpuName = (obj["Name"]?.ToString() ?? "").Trim();
                if (int.TryParse(obj["NumberOfCores"]?.ToString(), out var pc)) s.PhysicalCores = pc;
                if (int.TryParse(obj["NumberOfLogicalProcessors"]?.ToString(), out var lc)) s.LogicalCores = lc;
                break;
            }
        }
        catch { }

        try
        {
            using var gpuQ = new ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController");
            long bestVram = -1;
            foreach (var obj in gpuQ.Get())
            {
                var name = (obj["Name"]?.ToString() ?? "").Trim();
                long.TryParse(obj["AdapterRAM"]?.ToString(), out var vram);
                if (name.Contains("Basic", StringComparison.OrdinalIgnoreCase)) continue;
                if (vram >= bestVram || string.IsNullOrEmpty(s.GpuName))
                {
                    bestVram = vram;
                    s.GpuName = name;
                    s.GpuVramMb = vram > 0 ? vram / 1048576 : 0;
                }
            }
        }
        catch { }

        // Read accurate 64-bit VRAM & DriverDesc from Display class registry (bypasses WMI 4GB uint32 cap)
        try
        {
            using var clsKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (clsKey != null)
            {
                foreach (var subName in clsKey.GetSubKeyNames())
                {
                    if (subName.Length != 4) continue;
                    using var sub = clsKey.OpenSubKey(subName);
                    var desc = (sub?.GetValue("DriverDesc")?.ToString() ?? "").Trim();
                    if (string.IsNullOrEmpty(desc) || desc.Contains("Basic", StringComparison.OrdinalIgnoreCase)) continue;
                    if (sub?.GetValue("HardwareInformation.qwMemorySize") is long qw && qw > 0)
                    {
                        var mb = qw / 1048576;
                        if (mb > s.GpuVramMb) { s.GpuVramMb = mb; s.GpuName = desc; }
                    }
                    else if (sub?.GetValue("HardwareInformation.qwMemorySize") is byte[] bytes && bytes.Length >= 8)
                    {
                        var mb = (long)(BitConverter.ToUInt64(bytes, 0) / 1048576);
                        if (mb > s.GpuVramMb) { s.GpuVramMb = mb; s.GpuName = desc; }
                    }
                    else if (desc.Length > s.GpuName.Length && desc.Contains(s.GpuName, StringComparison.OrdinalIgnoreCase))
                    {
                        s.GpuName = desc;
                    }
                }
            }
        }
        catch { }

        // Query nvidia-smi if available for exact marketing GPU name & VRAM
        try
        {
            var nvsmi = RunCmdOutput("nvidia-smi", "--query-gpu=name,memory.total --format=csv,noheader,nounits");
            var firstLine = nvsmi.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(firstLine) && firstLine.Contains(','))
            {
                var parts = firstLine.Split(',');
                var nvName = parts[0].Trim();
                if (!string.IsNullOrEmpty(nvName)) s.GpuName = nvName;
                if (parts.Length > 1 && long.TryParse(parts[1].Trim(), out var nvMb) && nvMb > 0) s.GpuVramMb = nvMb;
            }
        }
        catch { }

        try
        {
            using var memQ = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");
            foreach (var obj in memQ.Get())
            {
                if (long.TryParse(obj["TotalVisibleMemorySize"]?.ToString(), out var tot)) s.TotalRamMb = tot / 1024;
                if (long.TryParse(obj["FreePhysicalMemory"]?.ToString(), out var free)) s.AvailableRamMb = free / 1024;
                break;
            }
        }
        catch { }

        try
        {
            var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
            if (EnumDisplaySettings(null, -1, ref dm))
            {
                s.MonitorResolution = $"{dm.dmPelsWidth}x{dm.dmPelsHeight}";
                s.MonitorRefreshHz = Math.Max(60, dm.dmDisplayFrequency);
            }
        }
        catch { }

        s.ActivePowerPlan = GetActivePowerPlanName();
        ComputeRecommendation(s);
        _specs = s;
        return s;
    }

    private static bool DetectIsLaptop()
    {
        try
        {
            using var q = new ManagementObjectSearcher("SELECT BatteryStatus FROM Win32_Battery");
            foreach (var _ in q.Get()) return true;
        }
        catch { }
        return false;
    }

    private static (int gpuScore, int vramGb, bool isIntegrated, bool isLaptopGpu) ScoreGpu(string gpuName, long vramMb)
    {
        var g = gpuName.ToLowerInvariant();
        var vramGb = (int)Math.Round(vramMb / 1024.0);
        var isLaptopGpu = g.Contains("laptop") || g.Contains("max-q") || g.Contains("mobile");
        var isIntegrated = (g.Contains("intel") && !g.Contains("arc")) || g.Contains("uhd") || g.Contains("hd graphics") || g.Contains("iris") || g.Contains("vega") || g.Contains("radeon(tm) graphics");

        int score = 20;
        if (isIntegrated) score = 15;
        else if (Regex.IsMatch(g, @"rtx\s*(4090|4080|4070|3090|3080|5090|5080|5070)|rx\s*(7900|7800|7700|6950|6900|6800|9070)")) score = 95;
        else if (Regex.IsMatch(g, @"rtx\s*(4060|3070|3060|2080|2070)|rx\s*(7600|6750|6700|6650|6600)|arc\s*a7")) score = 78;
        else if (Regex.IsMatch(g, @"rtx\s*(4050|3050|2060)|gtx\s*(1660|1080|1070)|rx\s*(5700|5600)|arc\s*a5")) score = 60;
        else if (Regex.IsMatch(g, @"gtx\s*(1650|1060|1050)|rx\s*(5500|580|570|480|470)|mx\s*")) score = 40;
        else if (g.Contains("rtx")) score = 68;
        else if (g.Contains("gtx")) score = 42;

        if (isLaptopGpu) score = Math.Max(20, score - 8);
        if (vramGb >= 8) score += 8;
        else if (vramGb > 0 && vramGb <= 4) score -= 6;
        return (Math.Clamp(score, 5, 100), vramGb, isIntegrated, isLaptopGpu);
    }

    private static void ComputeRecommendation(SystemSpecs s)
    {
        var (gpuScore, vramGb, isIntegrated, isLaptopGpu) = ScoreGpu(s.GpuName, s.GpuVramMb);
        var isLaptop = isLaptopGpu || DetectIsLaptop();
        var ramGb = (int)Math.Round(s.TotalRamMb / 1024.0);
        var hz = Math.Clamp(s.MonitorRefreshHz, 60, 360);
        var resTag = string.IsNullOrWhiteSpace(s.MonitorResolution) ? "" : s.MonitorResolution;
        var cpuScore = s.LogicalCores >= 16 ? 95 : s.LogicalCores >= 12 ? 80 : s.LogicalCores >= 8 ? 65 : s.LogicalCores >= 6 ? 50 : 30;
        var ramScore = ramGb >= 32 ? 95 : ramGb >= 16 ? 78 : ramGb >= 12 ? 58 : ramGb >= 8 ? 40 : 20;
        var total = (int)Math.Round(gpuScore * 0.55 + cpuScore * 0.25 + ramScore * 0.20);
        var tag = isLaptop ? "Ноутбук" : "ПК";
        var vramTxt = vramGb > 0 ? $" {vramGb} ГБ" : "";
        var summary = $"{tag}: {s.GpuName}{vramTxt} · {s.LogicalCores}T · {ramGb} ГБ RAM · {resTag} @ {hz}Hz (оценка {total}/100)";

        if (isIntegrated || ramGb <= 8 || (isLaptop && total < 42))
        {
            s.RecommendedProfile = "weak_laptop";
            s.RecommendationReason = $"{summary} → «Слабый ноутбук / iGPU» (сон лаунчера, прозрачность выкл, Wi-Fi Max Perf, {Math.Min(hz, 90)} FPS).";
        }
        else if (total < 34)
        {
            s.RecommendedProfile = "potato";
            s.RecommendationReason = $"{summary} → «Максимум FPS» ({Math.Min(hz, 120)} FPS, D3D11, Voxel, лёгкие текстуры).";
        }
        else if (hz >= 144 && total >= 50)
        {
            var cap = hz - 3;
            var texNote = vramGb > 0 && vramGb <= 4 ? "текстуры Средние (экономия VRAM)" : "текстуры Высокие";
            s.RecommendedProfile = "esports";
            s.RecommendationReason = $"{summary} → «Низкая задержка» ({cap} FPS под {hz}Hz, D3D11, 0.5ms, {texNote}).";
        }
        else if (total >= 82 && !isLaptop && vramGb >= 8 && hz <= 120)
        {
            s.RecommendedProfile = "ultra";
            s.RecommendationReason = $"{summary} → «Максимум графики» ({hz} FPS, Future Phase 3, MSAA 4x).";
        }
        else
        {
            var cap = Math.Max(60, hz);
            s.RecommendedProfile = "balanced";
            s.RecommendationReason = $"{summary} → «Сбалансированный» ({cap} FPS, D3D11, чистая графика без перегрева и статтеров).";
        }
    }

    // Sane, monitor- & VRAM-calibrated Auto-Optimize profiles
    public object ApplyAutoOptimizeProfile(string profileName, string activeVersionDir)
    {
        var specs = DetectHardware();
        var (gpuScore, vramGb, _, isLaptopGpu) = ScoreGpu(specs.GpuName, specs.GpuVramMb);
        var isLaptop = isLaptopGpu || DetectIsLaptop();
        var ramGb = (int)Math.Round(specs.TotalRamMb / 1024.0);
        var chosen = profileName == "auto" ? specs.RecommendedProfile : profileName;
        var opt = _cfg.Config.Optimizer;
        var ff = _cfg.Config.FFlags.Presets;
        int hz = Math.Clamp(specs.MonitorRefreshHz, 60, 360);

        opt.Enabled = true;
        opt.Profile = chosen;
        opt.HighPerfGpuRegistry = true;
        opt.DisableFullscreenOptimizations = true;
        opt.HighDpiOverride = true;
        opt.DisableGameDvr = true;
        opt.EnableGameMode = true;
        opt.TrimMemoryOnLaunch = false;

        switch (chosen)
        {
            case "weak_laptop":
                opt.ProcessPriority = "High";
                opt.TimerResolution05Ms = false;
                opt.SwitchPowerPlan = false;
                opt.DisableCoreParking = false;
                opt.CustomAffinity = false;
                opt.SleepLauncherInGame = true;
                opt.DisableWinTransparency = true;
                opt.WifiMaxPerf = true;
                opt.LowerBrowserPriority = true;
                opt.FpsPreset = "match_hz";
                ff.RenderingApi = "d3d11";
                ff.UnlockFps = true; ff.FpsCap = Math.Min(hz, 90);
                ff.LightingMode = "voxel"; ff.TextureQuality = 1; ff.MsaaLevel = "0";
                ff.DisableTextures = false;
                ff.DisablePostFx = true; ff.DisablePlayerShadows = true; ff.DisableGrass = true;
                ff.GraySky = false; ff.LowPolyMeshes = false; ff.PauseVoxelizer = false;
                ff.DisableTelemetry = true; ff.DisableAds = true; ff.AltEnterFullscreen = true;
                break;

            case "quiet":
                opt.ProcessPriority = "Normal";
                opt.TimerResolution05Ms = false;
                opt.SwitchPowerPlan = false;
                opt.DisableCoreParking = false;
                opt.CustomAffinity = false;
                opt.SleepLauncherInGame = isLaptop;
                opt.WifiMaxPerf = true;
                opt.FpsPreset = "quiet_60";
                ff.RenderingApi = "d3d11";
                ff.UnlockFps = true; ff.FpsCap = Math.Min(hz, 60);
                ff.LightingMode = "default"; ff.TextureQuality = 2; ff.MsaaLevel = "auto";
                ff.DisablePostFx = false; ff.DisablePlayerShadows = false; ff.DisableGrass = false;
                ff.GraySky = false; ff.LowPolyMeshes = false; ff.PauseVoxelizer = false;
                ff.DisableTelemetry = true; ff.DisableAds = true;
                break;

            case "potato":
                opt.ProcessPriority = "High";
                opt.TimerResolution05Ms = true;
                opt.SwitchPowerPlan = true;
                opt.DisableCoreParking = true;
                opt.CustomAffinity = false;
                opt.FpsPreset = "match_hz";
                ff.RenderingApi = "d3d11";
                ff.UnlockFps = true; ff.FpsCap = Math.Min(hz, 144);
                ff.LightingMode = "voxel"; ff.TextureQuality = 0; ff.MsaaLevel = "0";
                ff.DisableTextures = false;
                ff.DisablePostFx = true; ff.DisablePlayerShadows = true; ff.DisableGrass = true;
                ff.GraySky = true; ff.LowPolyMeshes = true; ff.PauseVoxelizer = true;
                ff.DisableTelemetry = true; ff.DisableAds = true; ff.AltEnterFullscreen = true;
                break;

            case "esports":
                opt.ProcessPriority = "AboveNormal";
                opt.TimerResolution05Ms = true;
                opt.SwitchPowerPlan = false;
                opt.FpsPreset = hz >= 120 ? "gsync" : "match_hz";
                if (specs.LogicalCores >= 8 && specs.LogicalCores <= 64)
                {
                    opt.CustomAffinity = true;
                    ulong allMask = specs.LogicalCores == 64 ? ulong.MaxValue : (1UL << specs.LogicalCores) - 1;
                    opt.AffinityMask = allMask & ~1UL;
                }
                ff.RenderingApi = "d3d11";
                ff.UnlockFps = true; ff.FpsCap = hz >= 120 ? hz - 3 : hz;
                ff.LightingMode = "voxel";
                ff.TextureQuality = (vramGb > 0 && vramGb <= 4) ? 2 : 3;
                ff.MsaaLevel = "0";
                ff.DisablePostFx = true; ff.DisablePlayerShadows = true; ff.DisableGrass = true;
                ff.GraySky = false; ff.LowPolyMeshes = false; ff.PauseVoxelizer = false;
                ff.DisableTelemetry = true; ff.DisableAds = true; ff.AltEnterFullscreen = true;
                if (isLaptop) opt.SwitchPowerPlan = false;
                break;

            case "ultra":
                opt.ProcessPriority = "AboveNormal";
                opt.TimerResolution05Ms = false;
                opt.SwitchPowerPlan = false;
                opt.CustomAffinity = false;
                opt.FpsPreset = "match_hz";
                ff.RenderingApi = "d3d11";
                ff.UnlockFps = true; ff.FpsCap = hz;
                ff.LightingMode = "future"; ff.TextureQuality = 3; ff.MsaaLevel = "4";
                ff.DisablePostFx = false; ff.DisablePlayerShadows = false; ff.DisableGrass = false;
                ff.GraySky = false; ff.LowPolyMeshes = false; ff.PauseVoxelizer = false;
                ff.DisableTelemetry = true; ff.DisableAds = true; ff.PreserveRenderingQuality = true;
                break;

        default: // balanced
                opt.ProcessPriority = "AboveNormal";
                opt.TimerResolution05Ms = false;
                opt.SwitchPowerPlan = false;
                opt.CustomAffinity = false;
                opt.FpsPreset = "match_hz";
                ff.RenderingApi = "d3d11";
                ff.UnlockFps = true; ff.FpsCap = hz;
                ff.LightingMode = (vramGb > 0 && vramGb <= 4) || gpuScore < 55 ? "voxel" : "shadowmap";
                ff.TextureQuality = ramGb <= 8 ? 1 : (vramGb > 0 && vramGb <= 4 ? 2 : 3);
                ff.MsaaLevel = gpuScore >= 70 && vramGb >= 6 ? "2" : "auto";
                ff.DisablePostFx = gpuScore < 55;
                ff.DisablePlayerShadows = gpuScore < 50;
                ff.DisableGrass = ramGb <= 8 || gpuScore < 50;
                ff.GraySky = false; ff.LowPolyMeshes = false; ff.PauseVoxelizer = false;
                ff.DisableTelemetry = true; ff.DisableAds = true; ff.AltEnterFullscreen = true;
                break;
        }

        ApplyWindowsGamingTweaks();
        ApplyWeakLaptopVisuals(opt.Enabled && opt.DisableWinTransparency);
        if (opt.Enabled && opt.WifiMaxPerf) ApplyWifiPowerMaxPerf(true);
        if (opt.Enabled && opt.DisableCoreParking && chosen == "potato") ApplyCoreParking(true);
        _cfg.Save();
        if (!string.IsNullOrEmpty(activeVersionDir))
            ApplyRegistryTweaks(Path.Combine(activeVersionDir, "RobloxPlayerBeta.exe"));

        _log.Ok("Optimizer", $"Профиль '{chosen}' применён ({ff.FpsCap} FPS под монитор {hz}Hz, Priority={opt.ProcessPriority})");
        return new { ok = true, profile = chosen, targetFps = ff.FpsCap, config = _cfg.Config };
    }

    // Apply safe HKCU Windows Game Mode & Disable Game DVR capture overhead
    public void ApplyWindowsGamingTweaks()
    {
        var opt = _cfg.Config.Optimizer;
        try
        {
            using var gb = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\GameBar");
            gb?.SetValue("AutoGameModeEnabled", opt.Enabled && opt.EnableGameMode ? 1 : 0, RegistryValueKind.DWord);
        }
        catch { }

        try
        {
            using var dvr = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\GameDVR");
            dvr?.SetValue("AppCaptureEnabled", opt.Enabled && opt.DisableGameDvr ? 0 : 1, RegistryValueKind.DWord);
            using var cfgDvr = Registry.CurrentUser.CreateSubKey(@"System\GameConfigStore");
            cfgDvr?.SetValue("GameDVR_Enabled", opt.Enabled && opt.DisableGameDvr ? 0 : 1, RegistryValueKind.DWord);
        }
        catch { }
    }

    // Live optimization audit score & Windows gaming state
    public object GetOptimizationAudit(string activeVersionDir)
    {
        bool gameMode = false, dvrOff = false, hags = false, gpuHigh = false;
        try
        {
            using var gb = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\GameBar");
            gameMode = Convert.ToInt32(gb?.GetValue("AutoGameModeEnabled") ?? 1) == 1;
        }
        catch { }
        try
        {
            using var dvr = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\GameDVR");
            dvrOff = Convert.ToInt32(dvr?.GetValue("AppCaptureEnabled") ?? 1) == 0;
        }
        catch { }
        try
        {
            using var gd = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
            hags = Convert.ToInt32(gd?.GetValue("HwSchMode") ?? 1) == 2;
        }
        catch { }
        try
        {
            if (!string.IsNullOrEmpty(activeVersionDir))
            {
                var exe = Path.Combine(activeVersionDir, "RobloxPlayerBeta.exe");
                using var gk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
                var val = gk?.GetValue(exe)?.ToString() ?? "";
                gpuHigh = val.Contains("GpuPreference=2", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch { }

        var opt = _cfg.Config.Optimizer;
        var ff = _cfg.Config.FFlags;
        int score = 0;
        if (gameMode) score += 15;
        if (dvrOff) score += 20;
        if (gpuHigh || opt.HighPerfGpuRegistry) score += 20;
        if (opt.DisableFullscreenOptimizations) score += 15;
        if (ff.Enabled && ff.Presets.DisableTelemetry) score += 15;
        if (opt.Enabled) score += 15;

        return new { score = Math.Min(100, score), gameMode, dvrOff, hags, gpuHigh, timerActive = _timerActive };
    }

    // Trim working set of running Roblox processes and return exact MB reclaimed
    public object TrimRobloxMemoryNow(bool skipForeground = false)
    {
        uint fgPid = 0;
        if (skipForeground)
        {
            var fg = GetForegroundWindow();
            if (fg != IntPtr.Zero) GetWindowThreadProcessId(fg, out fgPid);
        }
        long before = 0, after = 0;
        int count = 0;
        foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta"))
        {
            try
            {
                if (skipForeground && fgPid > 0 && (uint)p.Id == fgPid) continue;
                before += p.WorkingSet64;
                EmptyWorkingSet(p.Handle);
                p.Refresh();
                after += p.WorkingSet64;
                count++;
            }
            catch { }
            finally { p.Dispose(); }
        }
        var freedMb = Math.Max(0, (before - after) / 1048576.0);
        if (count > 0 && freedMb > 0.5)
        {
            _cfg.Config.Optimizer.LastFreedRamMb = Math.Round(freedMb, 1);
            _cfg.Config.Optimizer.TotalFreedRamMb = Math.Round(_cfg.Config.Optimizer.TotalFreedRamMb + freedMb, 1);
            _cfg.Save();
            _log.Ok("Optimizer", $"RAM Trim: освобождено {freedMb:F1} МБ у {count} проц. Roblox");
        }
        return new
        {
            count,
            freedMb = Math.Round(freedMb, 1),
            totalFreedMb = Math.Round(_cfg.Config.Optimizer.TotalFreedRamMb, 1),
            afterMb = Math.Round(after / 1048576.0, 1)
        };
    }

    // Prevent multiple Roblox windows from starving Windows or the active game
    public int BalanceMultiRobloxPriorities()
    {
        var opt = _cfg.Config.Optimizer;
        if (!opt.Enabled || !opt.MultiRobloxAntiLagEnabled || opt.MultiAccountOptEnabled) return 0;

        var procs = Process.GetProcessesByName("RobloxPlayerBeta");
        if (procs.Length < 2)
        {
            foreach (var p in procs) p.Dispose();
            return 0;
        }

        uint fgPid = 0;
        var fg = GetForegroundWindow();
        if (fg != IntPtr.Zero) GetWindowThreadProcessId(fg, out fgPid);

        var activePrio = opt.ProcessPriority switch
        {
            "High" => ProcessPriorityClass.AboveNormal, // Cap to AboveNormal when 2+ windows run so PC never freezes
            "AboveNormal" => ProcessPriorityClass.AboveNormal,
            _ => ProcessPriorityClass.Normal
        };
        var bgPrio = string.Equals(opt.MultiRobloxBgPriority, "Idle", StringComparison.OrdinalIgnoreCase)
            ? ProcessPriorityClass.Idle
            : ProcessPriorityClass.BelowNormal;

        int adjusted = 0;
        foreach (var p in procs)
        {
            try
            {
                var target = (fgPid > 0 && (uint)p.Id == fgPid) ? activePrio : bgPrio;
                if (p.PriorityClass != target)
                {
                    p.PriorityClass = target;
                    adjusted++;
                }
            }
            catch { }
            finally { p.Dispose(); }
        }
        return adjusted;
    }

    // Benchmark real DNS query latency to www.roblox.com (Current, Cloudflare, Google, Quad9)
    public async Task<List<object>> BenchmarkDnsAsync()
    {
        var results = new List<(string name, string ip, int ms)>();

        // 1. Current system DNS
        var swCur = Stopwatch.StartNew();
        int curMs = -1;
        try
        {
            var addrs = await System.Net.Dns.GetHostAddressesAsync("www.roblox.com");
            swCur.Stop();
            if (addrs.Length > 0) curMs = (int)Math.Max(1, swCur.ElapsedMilliseconds);
        }
        catch { }
        results.Add(("Текущий DNS", "Система", curMs));

        // 2. Real UDP DNS query for www.roblox.com against Cloudflare, Google, Quad9
        var dnsQuery = BuildDnsQuery("www.roblox.com");
        var servers = new[] { ("Cloudflare", "1.1.1.1"), ("Google DNS", "8.8.8.8"), ("Quad9", "9.9.9.9") };
        var tasks = servers.Select(async s =>
        {
            int best = -1;
            for (int i = 0; i < 2; i++)
            {
                try
                {
                    using var udp = new System.Net.Sockets.UdpClient();
                    udp.Client.ReceiveTimeout = 1200;
                    var sw = Stopwatch.StartNew();
                    await udp.SendAsync(dnsQuery, dnsQuery.Length, s.Item2, 53);
                    using var cts = new CancellationTokenSource(1200);
                    var r = await udp.ReceiveAsync(cts.Token);
                    sw.Stop();
                    if (r.Buffer.Length > 12)
                    {
                        var ms = (int)Math.Max(1, sw.ElapsedMilliseconds);
                        if (best < 0 || ms < best) best = ms;
                    }
                }
                catch { }
            }
            if (best < 0)
            {
                try
                {
                    using var p = new System.Net.NetworkInformation.Ping();
                    var pr = await p.SendPingAsync(s.Item2, 1200);
                    if (pr.Status == System.Net.NetworkInformation.IPStatus.Success) best = (int)Math.Max(1, pr.RoundtripTime);
                }
                catch { }
            }
            return (s.Item1, s.Item2, best);
        });
        results.AddRange(await Task.WhenAll(tasks));

        var ordered = results.OrderBy(x => x.ms < 0 ? 9999 : x.ms).ToList();
        var bestMs = ordered.FirstOrDefault(x => x.ms > 0).ms;
        return ordered.Select(x => (object)new { name = x.name, ip = x.ip, pingMs = x.ms, fastest = x.ms > 0 && x.ms == bestMs }).ToList();
    }

    private static byte[] BuildDnsQuery(string host)
    {
        var pkt = new List<byte> { 0xAB, 0xCD, 0x01, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
        foreach (var part in host.Split('.'))
        {
            pkt.Add((byte)part.Length);
            pkt.AddRange(System.Text.Encoding.ASCII.GetBytes(part));
        }
        pkt.AddRange(new byte[] { 0x00, 0x00, 0x01, 0x00, 0x01 });
        return pkt.ToArray();
    }

    public object ResetRobloxCompatFlags(string robloxExePath)
    {
        if (string.IsNullOrWhiteSpace(robloxExePath)) return new { ok = false, message = "Активная версия Roblox не найдена" };
        try
        {
            using var gpuKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
            gpuKey?.DeleteValue(robloxExePath, false);
            using var compatKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers");
            compatKey?.DeleteValue(robloxExePath, false);
            _log.Ok("Optimizer", "Reset AppCompat & GPU flags for RobloxPlayerBeta.exe");
            return new { ok = true, message = "Флаги совместимости RobloxPlayerBeta.exe сброшены к стандарту Windows" };
        }
        catch (Exception ex) { return new { ok = false, message = ex.Message }; }
    }

    // Deep DirectX / NVIDIA / AMD GPU shader cache scan & cleanup
    public object ScanShaderCache()
    {
        var dirs = GetShaderCacheDirs();
        var items = dirs.Select(d => new { name = d.name, path = d.path, bytes = DirBytes(d.path) }).ToList();
        return new { totalBytes = items.Sum(x => x.bytes), items };
    }

    public object CleanShaderCache()
    {
        long freed = 0; int files = 0;
        foreach (var (_, path) in GetShaderCacheDirs())
        {
            if (!Directory.Exists(path)) continue;
            foreach (var f in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try
                {
                    var len = new FileInfo(f).Length;
                    File.Delete(f);
                    freed += len; files++;
                }
                catch { }
            }
        }
        _log.Ok("Optimizer", $"Cleaned GPU shader cache: {files} files, {freed / 1048576.0:F1} MB");
        return new { ok = true, freedBytes = freed, filesDeleted = files };
    }

    private static (string name, string path)[] GetShaderCacheDirs()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var prog = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        return new[]
        {
            ("DirectX (D3DSCache)", Path.Combine(local, "D3DSCache")),
            ("NVIDIA DXCache", Path.Combine(local, @"NVIDIA\DXCache")),
            ("NVIDIA GLCache", Path.Combine(local, @"NVIDIA\GLCache")),
            ("NVIDIA NV_Cache", Path.Combine(prog, @"NVIDIA Corporation\NV_Cache")),
            ("AMD DxCache", Path.Combine(local, @"AMD\DxCache")),
            ("AMD GLCache", Path.Combine(local, @"AMD\GLCache"))
        };
    }

    // Safe TCPNoDelay / TcpAckFrequency tweaks (graceful UAC check, never crashes)
    public object ApplyTcpTweaks(bool reset = false)
    {
        try
        {
            using var ifaces = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces", writable: true);
            if (ifaces == null) return new { ok = false, needsAdmin = true, message = "Не удалось открыть ветку сетевых интерфейсов Windows" };
            int touched = 0;
            foreach (var subName in ifaces.GetSubKeyNames())
            {
                try
                {
                    using var sub = ifaces.OpenSubKey(subName, writable: true);
                    if (sub == null) continue;
                    var ip = sub.GetValue("DhcpIPAddress")?.ToString() ?? sub.GetValue("IPAddress")?.ToString() ?? "";
                    if (string.IsNullOrWhiteSpace(ip) || ip == "0.0.0.0") continue;
                    if (reset)
                    {
                        sub.DeleteValue("TcpAckFrequency", false);
                        sub.DeleteValue("TCPNoDelay", false);
                    }
                    else
                    {
                        sub.SetValue("TcpAckFrequency", 1, RegistryValueKind.DWord);
                        sub.SetValue("TCPNoDelay", 1, RegistryValueKind.DWord);
                    }
                    touched++;
                }
                catch { }
            }
            var msg = reset
                ? $"Сетевые TCP-твики сброшены к стандарту Windows (интерфейсов: {touched})"
                : $"TCPNoDelay и TcpAckFrequency применены (интерфейсов: {touched})";
            _log.Ok("Network", msg);
            return new { ok = true, needsAdmin = false, touched, message = msg };
        }
        catch (UnauthorizedAccessException)
        {
            return new { ok = false, needsAdmin = true, message = "Для изменения TCP-реестра нужны права администратора — запустите Lumi Launcher от имени администратора." };
        }
        catch (System.Security.SecurityException)
        {
            return new { ok = false, needsAdmin = true, message = "Для изменения TCP-реестра нужны права администратора — запустите Lumi Launcher от имени администратора." };
        }
        catch (Exception ex) { return new { ok = false, needsAdmin = false, message = ex.Message }; }
    }

    public object FlushDnsNow()
    {
        RunCmdOutput("ipconfig", "/flushdns");
        _log.Ok("Network", "Flushed Windows DNS cache");
        return new { ok = true, message = "Кэш DNS успешно сброшен (ipconfig /flushdns)" };
    }

    public object SetDnsPreset(string preset)
    {
        var (adapter, _) = BackupService.GetPrimaryAdapterDns();
        if (string.IsNullOrWhiteSpace(adapter))
            return new { ok = false, message = "Активный сетевой адаптер не найден" };
        if (!BackupService.IsAdmin())
            return new { ok = false, needsAdmin = true, message = "Для смены системного DNS нужны права администратора — запустите Lumi Launcher от имени администратора." };

        var p = (preset ?? "auto").ToLowerInvariant();
        if (p == "auto" || p == "dhcp")
        {
            BackupService.RunCmd("netsh", $"interface ip set dns name=\"{adapter}\" source=dhcp");
            RunCmdOutput("ipconfig", "/flushdns");
            _log.Ok("Network", $"DNS reset to DHCP on {adapter}");
            return new { ok = true, preset = "auto", adapter, message = $"DNS сброшен на Авто ({adapter})" };
        }
        var (primary, secondary, label) = p switch
        {
            "cloudflare" => ("1.1.1.1", "1.0.0.1", "Cloudflare"),
            "google" => ("8.8.8.8", "8.8.4.4", "Google DNS"),
            "quad9" => ("9.9.9.9", "149.112.112.112", "Quad9"),
            _ => ("", "", "")
        };
        if (string.IsNullOrEmpty(primary))
            return new { ok = false, message = "Неизвестный пресет DNS" };

        BackupService.RunCmd("netsh", $"interface ip set dns name=\"{adapter}\" static {primary} primary");
        BackupService.RunCmd("netsh", $"interface ip add dns name=\"{adapter}\" {secondary} index=2");
        RunCmdOutput("ipconfig", "/flushdns");
        _log.Ok("Network", $"DNS set to {label} ({primary}/{secondary}) on {adapter}");
        return new { ok = true, preset = p, adapter, message = $"DNS переключён на {label} ({primary}) — адаптер {adapter}" };
    }

    // Apply safe HKCU Windows Graphics & AppCompat registry tweaks for RobloxPlayerBeta.exe
    public void ApplyRegistryTweaks(string robloxExePath)
    {
        if (string.IsNullOrWhiteSpace(robloxExePath)) return;
        var opt = _cfg.Config.Optimizer;

        try
        {
            using var gpuKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
            var parts = new List<string>();
            if (opt.Enabled && opt.HighPerfGpuRegistry) parts.Add("GpuPreference=2");
            if (opt.Enabled && opt.WindowedGameOptimizations) parts.Add("SwapEffectUpgradeEnable=1");
            if (parts.Count > 0)
                gpuKey?.SetValue(robloxExePath, string.Join(";", parts) + ";", RegistryValueKind.String);
            else
                gpuKey?.DeleteValue(robloxExePath, false);
        }
        catch (Exception ex) { _log.Warn("Optimizer", $"GPU preference skipped: {ex.Message}"); }

        try
        {
            using var compatKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers");
            var flags = new List<string>();
            if (opt.Enabled && opt.DisableFullscreenOptimizations) flags.Add("DISABLEDXMAXIMIZEDWINDOWEDMODE");
            if (opt.Enabled && opt.HighDpiOverride) flags.Add("HIGHDPIAWARE");
            if (flags.Count > 0)
                compatKey?.SetValue(robloxExePath, "~ " + string.Join(" ", flags), RegistryValueKind.String);
            else
                compatKey?.DeleteValue(robloxExePath, false);
        }
        catch (Exception ex) { _log.Warn("Optimizer", $"AppCompat flags skipped: {ex.Message}"); }
    }

    public object ApplyMmcssGamingTweaks()
    {
        if (!BackupService.IsAdmin())
            return new { ok = false, needsAdmin = true, message = "Для MMCSS и NetworkThrottlingIndex нужны права администратора." };
        try
        {
            using var sp = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile");
            sp?.SetValue("SystemResponsiveness", 10, RegistryValueKind.DWord);
            sp?.SetValue("NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord);
            using var gm = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games");
            gm?.SetValue("GPU Priority", 8, RegistryValueKind.DWord);
            gm?.SetValue("Priority", 6, RegistryValueKind.DWord);
            gm?.SetValue("Scheduling Category", "High", RegistryValueKind.String);
            _log.Ok("Optimizer", "Applied MMCSS Gaming & NetworkThrottlingIndex=0xffffffff");
            return new { ok = true, message = "MMCSS (Games High / GPU 8) и снятие сетевого троттлинга применены" };
        }
        catch (Exception ex) { return new { ok = false, message = ex.Message }; }
    }

    public object ApplyQosDscp46(string robloxExePath, bool enable)
    {
        if (!BackupService.IsAdmin())
            return new { ok = false, needsAdmin = true, message = "Для QoS-политики DSCP 46 нужны права администратора." };
        try
        {
            const string qosPath = @"SOFTWARE\Policies\Microsoft\Windows\QoS\LumiRobloxQoS";
            if (!enable)
            {
                Registry.LocalMachine.DeleteSubKeyTree(qosPath, false);
                _log.Ok("Network", "Removed Roblox QoS DSCP 46 policy");
                return new { ok = true, message = "Политика QoS DSCP 46 удалена" };
            }
            var exeName = string.IsNullOrWhiteSpace(robloxExePath) ? "RobloxPlayerBeta.exe" : Path.GetFileName(robloxExePath);
            using var k = Registry.LocalMachine.CreateSubKey(qosPath);
            k?.SetValue("Version", "1.0", RegistryValueKind.String);
            k?.SetValue("Application Name", exeName, RegistryValueKind.String);
            k?.SetValue("Protocol", "*", RegistryValueKind.String);
            k?.SetValue("Local Port", "*", RegistryValueKind.String);
            k?.SetValue("Local IP", "*", RegistryValueKind.String);
            k?.SetValue("Local IP Prefix Length", "*", RegistryValueKind.String);
            k?.SetValue("Remote Port", "*", RegistryValueKind.String);
            k?.SetValue("Remote IP", "*", RegistryValueKind.String);
            k?.SetValue("Remote IP Prefix Length", "*", RegistryValueKind.String);
            k?.SetValue("DSCP Value", "46", RegistryValueKind.String);
            k?.SetValue("Throttle Rate", "-1", RegistryValueKind.String);
            _log.Ok("Network", $"Applied QoS DSCP 46 for {exeName}");
            return new { ok = true, message = $"QoS-политика DSCP 46 применена для {exeName}" };
        }
        catch (Exception ex) { return new { ok = false, message = ex.Message }; }
    }

    public object ApplyDeliveryOptP2p(bool disable)
    {
        if (!BackupService.IsAdmin())
            return new { ok = false, needsAdmin = true, message = "Для отключения Delivery Optimization P2P нужны права администратора." };
        try
        {
            using var k = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization");
            if (disable) k?.SetValue("DODownloadMode", 0, RegistryValueKind.DWord);
            else k?.DeleteValue("DODownloadMode", false);
            return new { ok = true, message = disable ? "Delivery Optimization P2P отключён (DODownloadMode=0)" : "Delivery Optimization возвращён по умолчанию" };
        }
        catch (Exception ex) { return new { ok = false, message = ex.Message }; }
    }

    public object ApplyWifiPowerMaxPerf(bool enable)
    {
        var val = enable ? 0 : 2;
        RunCmdOutput("powercfg", $"/setacvalueindex scheme_current 19cbb8fa-5279-450e-9fac-8a3d5fedd0c1 12bbebe6-58d6-4636-95bb-3217ef867c1a {val}");
        RunCmdOutput("powercfg", $"/setdcvalueindex scheme_current 19cbb8fa-5279-450e-9fac-8a3d5fedd0c1 12bbebe6-58d6-4636-95bb-3217ef867c1a {val}");
        RunCmdOutput("powercfg", "/setactive scheme_current");
        _log.Ok("Network", $"Wi-Fi power saving set to {(enable ? "Maximum Performance" : "Medium Power Saving")}");
        return new { ok = true, message = enable ? "Wi-Fi переведён в режим Максимальной производительности" : "Энергосбережение Wi-Fi возвращено в стандарт" };
    }

    public object ApplyCoreParking(bool disable)
    {
        var pct = disable ? 100 : 5;
        RunCmdOutput("powercfg", $"/setacvalueindex scheme_current 54533251-82be-4824-96c1-47b60b740d00 0cc5b647-c1df-4637-891a-dec35c318583 {pct}");
        RunCmdOutput("powercfg", "/setactive scheme_current");
        _log.Ok("Optimizer", $"Core parking min cores set to {pct}%");
        return new { ok = true, message = disable ? "Парковка ядер CPU отключена (100% активных ядер)" : "Парковка ядер возвращена в стандарт Windows" };
    }

    public object ApplyWeakLaptopVisuals(bool disableTransparency)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            k?.SetValue("EnableTransparency", disableTransparency ? 0 : 1, RegistryValueKind.DWord);
            return new { ok = true, message = disableTransparency ? "Прозрачность Windows отключена (экономия iGPU)" : "Прозрачность Windows включена" };
        }
        catch (Exception ex) { return new { ok = false, message = ex.Message }; }
    }

    private void SetWifiBackgroundScan(bool enable)
    {
        IntPtr hClient = IntPtr.Zero;
        IntPtr pList = IntPtr.Zero;
        try
        {
            if (WlanOpenHandle(2, IntPtr.Zero, out _, out hClient) != 0) return;
            if (!enable)
            {
                if (WlanEnumInterfaces(hClient, IntPtr.Zero, out pList) != 0 || pList == IntPtr.Zero) return;
                var count = Marshal.ReadInt32(pList);
                var valPtr = Marshal.AllocHGlobal(4);
                try
                {
                    Marshal.WriteInt32(valPtr, 0);
                    for (int i = 0; i < count; i++)
                    {
                        var itemPtr = IntPtr.Add(pList, 8 + i * 532);
                        var guid = Marshal.PtrToStructure<Guid>(itemPtr);
                        if (WlanSetInterface(hClient, ref guid, 13, 4, valPtr, IntPtr.Zero) == 0)
                            _wifiScanDisabledGuids.Add(guid);
                    }
                    if (_wifiScanDisabledGuids.Count > 0)
                        _log.Ok("Network", $"Paused Wi-Fi background scan on {_wifiScanDisabledGuids.Count} adapter(s)");
                }
                finally { Marshal.FreeHGlobal(valPtr); }
            }
            else if (_wifiScanDisabledGuids.Count > 0)
            {
                var valPtr = Marshal.AllocHGlobal(4);
                try
                {
                    Marshal.WriteInt32(valPtr, 1);
                    foreach (var g in _wifiScanDisabledGuids)
                    {
                        var guid = g;
                        WlanSetInterface(hClient, ref guid, 13, 4, valPtr, IntPtr.Zero);
                    }
                    _wifiScanDisabledGuids.Clear();
                    _log.Ok("Network", "Restored Wi-Fi background scan");
                }
                finally { Marshal.FreeHGlobal(valPtr); }
            }
        }
        catch { }
        finally
        {
            if (pList != IntPtr.Zero) try { WlanFreeMemory(pList); } catch { }
            if (hClient != IntPtr.Zero) try { WlanCloseHandle(hClient, IntPtr.Zero); } catch { }
        }
    }

    // Apply live process tweaks to running RobloxPlayerBeta.exe instances
    public int ApplyLiveProcessTweaks()
    {
        var opt = _cfg.Config.Optimizer;
        if (!opt.Enabled) return 0;

        if (!_mmTimer1MsActive)
        {
            try { if (timeBeginPeriod(1) == 0) _mmTimer1MsActive = true; } catch { }
        }
        if (opt.TimerResolution05Ms && !_timerActive) SetTimerResolution(true);
        if (opt.SwitchPowerPlan && _savedPowerPlanGuid == null) SwitchToHighPerfPowerPlan();
        if ((opt.LowerBrowserPriority || (opt.SessionPauseApps?.Count ?? 0) > 0) && _savedBrowserPrios.Count == 0) LowerHeavyBackgroundProcesses();
        if (opt.WifiDisableBgScan && _wifiScanDisabledGuids.Count == 0) SetWifiBackgroundScan(false);

        var procs = Process.GetProcessesByName("RobloxPlayerBeta");
        var applied = 0;
        if (opt.MultiAccountOptEnabled)
        {
            foreach (var p in procs) p.Dispose();
            return 0;
        }
        foreach (var p in procs)
        {
            try
            {
                p.PriorityClass = opt.ProcessPriority switch
                {
                    "AboveNormal" => ProcessPriorityClass.AboveNormal,
                    "High" => ProcessPriorityClass.High,
                    "RealTime" => ProcessPriorityClass.High,
                    _ => ProcessPriorityClass.Normal
                };
                if (opt.CustomAffinity && opt.AffinityMask > 0)
                    p.ProcessorAffinity = (IntPtr)opt.AffinityMask;
                applied++;
            }
            catch { }
            finally { p.Dispose(); }
        }
        if (applied > 0)
        {
            IsGameModeBoostActive = true;
            _log.Ok("Optimizer", $"Game Mode boost active on {applied} Roblox process(es)");
        }
        return applied;
    }

    public void RestoreSessionTweaks()
    {
        if (_mmTimer1MsActive)
        {
            try { timeEndPeriod(1); } catch { }
            _mmTimer1MsActive = false;
        }
        if (_timerActive) SetTimerResolution(false);
        if (_savedPowerPlanGuid != null) RestorePowerPlan();
        if (_wifiScanDisabledGuids.Count > 0) SetWifiBackgroundScan(true);
        RestoreHeavyBackgroundProcesses();
        IsGameModeBoostActive = false;
    }

    private void LowerHeavyBackgroundProcesses()
    {
        var opt = _cfg.Config.Optimizer;
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (opt.LowerBrowserPriority)
            foreach (var b in new[] { "chrome", "msedge", "opera", "firefox", "brave", "browser" }) targets.Add(b);
        if (opt.SessionPauseApps != null)
            foreach (var a in opt.SessionPauseApps)
                if (!string.IsNullOrWhiteSpace(a)) targets.Add(a.Trim().Replace(".exe", "", StringComparison.OrdinalIgnoreCase));

        foreach (var name in targets)
        {
            foreach (var p in Process.GetProcessesByName(name))
            {
                try
                {
                    var orig = p.PriorityClass;
                    if (orig != ProcessPriorityClass.BelowNormal && orig != ProcessPriorityClass.Idle)
                    {
                        p.PriorityClass = ProcessPriorityClass.BelowNormal;
                        _savedBrowserPrios.Add((p.Id, orig));
                    }
                }
                catch { }
                finally { p.Dispose(); }
            }
        }
    }

    private void RestoreHeavyBackgroundProcesses()
    {
        if (_savedBrowserPrios.Count == 0) return;
        foreach (var (pid, orig) in _savedBrowserPrios)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (!p.HasExited) p.PriorityClass = orig;
            }
            catch { }
        }
        _savedBrowserPrios.Clear();
    }

    public bool SetTimerResolution(bool enable)
    {
        try
        {
            var hr = NtSetTimerResolution(5000, enable, out _);
            _timerActive = enable && hr == 0;
            if (enable) _log.Info("Optimizer", _timerActive ? "0.5ms Windows timer resolution active" : "Timer resolution unchanged");
            return _timerActive;
        }
        catch { return false; }
    }

    private void SwitchToHighPerfPowerPlan()
    {
        try
        {
            var cur = RunCmdOutput("powercfg", "/getactivescheme");
            var m = Regex.Match(cur, @"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})");
            if (m.Success) _savedPowerPlanGuid = m.Groups[1].Value;
            var ult = RunCmdOutput("powercfg", "/setactive e9a42b02-d5df-448d-aa00-03f14749eb61");
            if (ult.Contains("GUID", StringComparison.OrdinalIgnoreCase) || ult.Contains("не существует", StringComparison.OrdinalIgnoreCase))
                RunCmdOutput("powercfg", "/setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
            _log.Info("Optimizer", "Switched Windows Power Plan -> High/Ultimate Performance");
        }
        catch { }
    }

    private void RestorePowerPlan()
    {
        if (string.IsNullOrEmpty(_savedPowerPlanGuid)) return;
        try
        {
            RunCmdOutput("powercfg", $"/setactive {_savedPowerPlanGuid}");
            _log.Info("Optimizer", "Restored original Windows Power Plan");
        }
        catch { }
        _savedPowerPlanGuid = null;
    }

    private static string GetActivePowerPlanName()
    {
        var outp = RunCmdOutput("powercfg", "/getactivescheme");
        var m = Regex.Match(outp, @"\((.+?)\)");
        return m.Success ? m.Groups[1].Value : "Balanced";
    }

    private static string RunCmdOutput(string file, string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(file, args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true });
            if (p == null) return "";
            var txt = p.StandardOutput.ReadToEnd();
            p.WaitForExit(2000);
            return txt;
        }
        catch { return ""; }
    }

    // Measure & clean Roblox HTTP/Temp/Log caches safely
    public object ScanRobloxCache()
    {
        var targets = GetCacheDirs();
        var items = targets.Select(t => new { t.name, t.path, bytes = DirBytes(t.path) }).ToList();
        return new { totalBytes = items.Sum(i => i.bytes), items };
    }

    public object CleanRobloxCache()
    {
        long freed = 0;
        int filesDeleted = 0;
        foreach (var (_, path) in GetCacheDirs())
        {
            if (!Directory.Exists(path)) continue;
            foreach (var f in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try
                {
                    var len = new FileInfo(f).Length;
                    File.Delete(f);
                    freed += len;
                    filesDeleted++;
                }
                catch { }
            }
        }
        _log.Ok("Cleaner", $"Cleaned {filesDeleted} cached files ({freed / 1048576.0:F2} MB freed)");
        return new { freedBytes = freed, filesDeleted };
    }

    // Comprehensive fix for missing images/thumbnails/textures in Roblox
    public object FixRobloxImages(string activeVersionDir, bool flushDns = true)
    {
        int removed = 0;
        long freed = 0;
        var httpDirs = new[]
        {
            Path.Combine(AppPaths.RobloxDir, "http"),
            Path.Combine(Path.GetTempPath(), "Roblox", "http")
        };
        foreach (var d in httpDirs)
        {
            if (!Directory.Exists(d)) continue;
            foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
            {
                try { freed += new FileInfo(f).Length; File.Delete(f); removed++; } catch { }
            }
        }

        // Restore textures folder if previously hidden by SmoothNoTextures
        var restoredTex = false;
        if (!string.IsNullOrEmpty(activeVersionDir))
        {
            var texDir = Path.Combine(activeVersionDir, @"PlatformContent\pc\textures");
            var texBak = Path.Combine(activeVersionDir, @"PlatformContent\pc\textures_aether_bak");
            if (Directory.Exists(texBak))
            {
                try
                {
                    if (Directory.Exists(texDir)) Directory.Delete(texDir, true);
                    Directory.Move(texBak, texDir);
                    _cfg.Config.Mods.SmoothNoTextures = false;
                    _cfg.Save();
                    restoredTex = true;
                }
                catch { }
            }
        }

        if (flushDns) RunCmdOutput("ipconfig", "/flushdns");
        var msg = $"Картинки исправлены: очищено {removed} файлов ({freed / 1048576.0:F1} MB){(restoredTex ? ", текстуры возвращены" : "")}{(flushDns ? ", DNS сброшен" : "")}";
        _log.Ok("ImageFix", msg);
        return new { ok = true, removedFiles = removed, freedBytes = freed, restoredTextures = restoredTex, dnsFlushed = flushDns, message = msg };
    }

    // Modern tr.rbxcdn.com hosts fix (clean stale 21-domain pins or pin only tr.rbxcdn.com to fastest IP) via normal UAC
    public async Task<object> FixHostsCdnAsync(string mode)
    {
        var hostsPath = @"C:\Windows\System32\drivers\etc\hosts";
        string bestIp = "2.20.245.170";
        long bestMs = 9999;

        if (mode == "pin")
        {
            foreach (var ip in new[] { "2.20.245.170", "2.16.238.23", "18.65.39.105" })
            {
                try
                {
                    using var tcp = new System.Net.Sockets.TcpClient();
                    var sw = Stopwatch.StartNew();
                    using var cts = new CancellationTokenSource(1200);
                    await tcp.ConnectAsync(ip, 443, cts.Token);
                    sw.Stop();
                    if (sw.ElapsedMilliseconds < bestMs) { bestMs = sw.ElapsedMilliseconds; bestIp = ip; }
                }
                catch { }
            }
        }

        try
        {
            var psBody = mode == "pin"
                ? $"$h='{hostsPath}'; $lines = Get-Content $h -ErrorAction SilentlyContinue | Where-Object {{ $_ -notmatch 'rbxcdn\\.com|cdn\\.images\\.roblox\\.com|Roblox CDN Fix' }}; $lines += '# Roblox CDN Fix (Zero Launcher)'; $lines += '{bestIp} tr.rbxcdn.com'; Set-Content -Path $h -Value $lines -Encoding ASCII; ipconfig /flushdns | Out-Null"
                : $"$h='{hostsPath}'; $lines = Get-Content $h -ErrorAction SilentlyContinue | Where-Object {{ $_ -notmatch 'rbxcdn\\.com|cdn\\.images\\.roblox\\.com|Roblox CDN Fix' }}; Set-Content -Path $h -Value $lines -Encoding ASCII; ipconfig /flushdns | Out-Null";

            var enc = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(psBody));
            using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {enc}")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            });
            p?.WaitForExit(10000);
            var msg = mode == "pin"
                ? $"hosts обновлён: только tr.rbxcdn.com → {bestIp} ({(bestMs < 9999 ? bestMs + " мс" : "OK")}), DNS сброшен"
                : "Старые записи rbxcdn из hosts удалены, DNS сброшен";
            _log.Ok("HostsFix", msg);
            return new { ok = true, message = msg, ip = bestIp };
        }
        catch (Exception ex)
        {
            return new { ok = false, message = "Отменено или нет прав администратора: " + ex.Message };
        }
    }

    // Network & ping fix: flush DNS, clear temp net cache, enable RakNet tuning
    public object FixRobloxNetwork()
    {
        RunCmdOutput("ipconfig", "/flushdns");
        int removed = 0;
        long freed = 0;
        // Never delete LocalStorage (contains RobloxCookies.dat login session!)
        var netDirs = new[] { Path.Combine(Path.GetTempPath(), "Roblox") };
        foreach (var d in netDirs)
        {
            if (!Directory.Exists(d)) continue;
            foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
            {
                try { freed += new FileInfo(f).Length; File.Delete(f); removed++; } catch { }
            }
        }
        _cfg.Config.Optimizer.NetworkTuning = false;
        _cfg.Save();
        var msg = $"Сеть очищена: DNS сброшен, удалено {removed} временных файлов";
        _log.Ok("NetFix", msg);
        return new { ok = true, removedFiles = removed, freedBytes = freed, message = msg };
    }

    // Crash, white-screen & freeze fix: kill stuck processes, clean logs/OTA/broken caches
    public object FixRobloxCrashes(string activeVersionDir)
    {
        int killed = 0;
        foreach (var name in new[] { "RobloxCrashHandler", "RobloxPlayerBeta", "RobloxPlayerLauncher" })
        {
            foreach (var p in Process.GetProcessesByName(name))
            {
                try { p.Kill(true); killed++; } catch { }
                finally { p.Dispose(); }
            }
        }
        int removed = 0;
        long freed = 0;
        // Never delete LocalStorage (contains RobloxCookies.dat login session!)
        var dirs = new[]
        {
            AppPaths.RobloxLogsDir,
            Path.Combine(AppPaths.RobloxDir, "downloads"),
            Path.Combine(AppPaths.RobloxDir, "OTAPatchApp")
        };
        foreach (var d in dirs)
        {
            if (!Directory.Exists(d)) continue;
            foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
            {
                try { freed += new FileInfo(f).Length; File.Delete(f); removed++; } catch { }
            }
        }
        if (!string.IsNullOrEmpty(activeVersionDir))
            ApplyRegistryTweaks(Path.Combine(activeVersionDir, "RobloxPlayerBeta.exe"));
        var msg = $"Краш-фикс готов: снято процессов {killed}, очищено {removed} файлов ({freed / 1048576.0:F1} MB)";
        _log.Ok("CrashFix", msg);
        return new { ok = true, killed, removedFiles = removed, freedBytes = freed, message = msg };
    }

    // Full 1-click repair: images + network + crashes + RAM trim
    public object FixAllRoblox(string activeVersionDir)
    {
        FixRobloxImages(activeVersionDir, flushDns: true);
        FixRobloxNetwork();
        FixRobloxCrashes(activeVersionDir);
        TrimRobloxMemoryNow();
        var msg = "Комплексный ремонт выполнен: картинки, текстуры, DNS, кэш крашей и RAM приведены в порядок";
        _log.Ok("FixAll", msg);
        return new { ok = true, message = msg };
    }

    // Detect active VPN / proxy and benchmark Roblox APIs for slow profiles/thumbnails
    public async Task<object> DiagnoseAndBoostNetworkAsync()
    {
        var vpnAdapters = new List<string>();
        var vpnKeys = new[] { "vpn", "wireguard", "wintun", "tap-", "tun", "openvpn", "proton", "nord", "mullvad", "warp", "amnezia", "v2ray", "clash", "xray", "shadowsocks", "zerotier", "tailscale", "radmin", "hamachi" };
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                var info = $"{ni.Name} {ni.Description}".ToLowerInvariant();
                if (vpnKeys.Any(k => info.Contains(k)))
                    vpnAdapters.Add(ni.Name);
            }
        }
        catch { }

        var proxyActive = false;
        try
        {
            var proxy = System.Net.WebRequest.GetSystemWebProxy();
            var uri = new Uri("https://thumbnails.roblox.com/");
            var pUri = proxy.GetProxy(uri);
            proxyActive = pUri != null && !string.Equals(pUri.Host, uri.Host, StringComparison.OrdinalIgnoreCase);
        }
        catch { }

        RunCmdOutput("ipconfig", "/flushdns");
        _cfg.Config.Optimizer.NetworkTuning = false;
        _cfg.Config.Optimizer.AutoFixImages = true;
        _cfg.Save();

        var urls = new[]
        {
            ("Thumbnails (картинки)", "https://thumbnails.roblox.com/v1/games/icons?universeIds=1&size=150x150&format=Png"),
            ("Users (профили)", "https://users.roblox.com/v1/users/1"),
            ("Games (игры)", "https://games.roblox.com/v1/games?universeIds=1"),
            ("APIs (общий)", "https://apis.roblox.com/")
        };
        var endpoints = new List<object>();
        var okTimes = new List<long>();
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
        foreach (var (label, url) in urls)
        {
            var sw = Stopwatch.StartNew();
            var ok = false;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
                ok = (int)resp.StatusCode < 500;
            }
            catch { }
            sw.Stop();
            if (ok) okTimes.Add(sw.ElapsedMilliseconds);
            endpoints.Add(new { name = label, url, ms = ok ? sw.ElapsedMilliseconds : -1, ok });
        }

        var avgMs = okTimes.Count > 0 ? (long)okTimes.Average() : -1;
        var vpnOn = vpnAdapters.Count > 0 || proxyActive;
        var rec = vpnOn
            ? "Обнаружен активный VPN/прокси — именно он часто замедляет профили и картинки Roblox. Добавьте *.roblox.com и *.rbxcdn.com в исключения (split tunneling) или выберите ближайший сервер."
            : avgMs > 450
                ? "Высокая задержка до серверов Roblox — попробуйте сменить DNS на 1.1.1.1 или 8.8.8.8."
                : avgMs > 0
                    ? "Соединение с Roblox стабильное. HTTP-ускорение и кэш FFlags активированы."
                    : "Не удалось достучаться до API Roblox — проверьте интернет, антивирус или настройки VPN.";
        var msg = vpnOn
            ? $"VPN обнаружен ({string.Join(", ", vpnAdapters.DefaultIfEmpty("System Proxy"))}) · ср. пинг {avgMs} мс · DNS сброшен"
            : $"DNS сброшен · HTTP-буст включён · ср. отклик Roblox API: {(avgMs > 0 ? avgMs + " мс" : "ошибка")}";
        _log.Ok("NetDiag", msg);
        return new { ok = true, vpnDetected = vpnOn, vpnAdapters, proxyActive, avgMs, endpoints, recommendation = rec, message = msg };
    }

    private static (string name, string path)[] GetCacheDirs() => new[]
    {
        ("Temp Roblox", Path.Combine(Path.GetTempPath(), "Roblox")),
        ("HTTP Cache", Path.Combine(AppPaths.RobloxDir, "http")),
        ("Roblox Logs", AppPaths.RobloxLogsDir),
        ("Downloads Cache", Path.Combine(AppPaths.RobloxDir, "downloads")),
        ("Lumi Cache", AppPaths.CacheDir)
    };

    private static long DirBytes(string dir)
    {
        if (!Directory.Exists(dir)) return 0;
        try { return Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length); }
        catch { return 0; }
    }

    // Inspect PC drives, all installed Roblox launchers/clients, active FFlags & live processes
    public object ScanPcEcosystem(string activeVersionDir)
    {
        var drives = DriveInfo.GetDrives()
            .Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable)
            .Select(d => new
            {
                name = d.Name.TrimEnd('\\'),
                label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Local Disk" : d.VolumeLabel,
                format = d.DriveFormat,
                totalBytes = d.TotalSize,
                freeBytes = d.AvailableFreeSpace,
                usedPct = d.TotalSize > 0 ? (int)((d.TotalSize - d.AvailableFreeSpace) * 100 / d.TotalSize) : 0
            }).ToList();

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var launcherDefs = new[]
        {
            ("Roblox Official", Path.Combine(local, "Roblox"), Path.Combine(local, "Roblox", "Versions"), ""),
            ("Lumi Launcher", AppPaths.BaseDir, AppPaths.VersionsDir, AppPaths.ModsDir),
            ("Bloxstrap", Path.Combine(local, "Bloxstrap"), Path.Combine(local, "Bloxstrap", "Versions"), Path.Combine(local, "Bloxstrap", "Modifications")),
            ("Fishstrap", Path.Combine(local, "Fishstrap"), Path.Combine(local, "Fishstrap", "Versions"), Path.Combine(local, "Fishstrap", "Modifications")),
            ("Voidstrap", Path.Combine(local, "Voidstrap"), Path.Combine(local, "Voidstrap", "Versions"), Path.Combine(local, "Voidstrap", "Modifications"))
        };

        var launchers = launcherDefs.Select(ld =>
        {
            var exists = Directory.Exists(ld.Item2);
            var verCount = exists && Directory.Exists(ld.Item3) ? Directory.GetDirectories(ld.Item3, "version-*").Length : 0;
            var modCount = exists && !string.IsNullOrEmpty(ld.Item4) && Directory.Exists(ld.Item4) ? Directory.EnumerateFiles(ld.Item4, "*", SearchOption.AllDirectories).Count() : 0;
            var ffPath = !string.IsNullOrEmpty(ld.Item4) ? Path.Combine(ld.Item4, @"ClientSettings\ClientAppSettings.json") : "";
            var hasFF = exists && !string.IsNullOrEmpty(ffPath) && File.Exists(ffPath);
            return new
            {
                name = ld.Item1,
                installed = exists,
                path = ld.Item2,
                sizeBytes = exists ? DirBytes(ld.Item2) : 0,
                versionCount = verCount,
                modFileCount = modCount,
                hasFFlags = hasFF,
                canImport = exists && ld.Item1 is "Bloxstrap" or "Fishstrap" or "Voidstrap"
            };
        }).ToList();

        var procs = new List<object>();
        foreach (var pn in new[] { "RobloxPlayerBeta", "RobloxStudioBeta" })
        {
            foreach (var p in Process.GetProcessesByName(pn))
            {
                try
                {
                    procs.Add(new
                    {
                        pid = p.Id,
                        name = p.ProcessName,
                        ramMb = p.WorkingSet64 / 1048576,
                        threads = p.Threads.Count,
                        handles = p.HandleCount,
                        priority = p.PriorityClass.ToString(),
                        started = p.StartTime.ToString("HH:mm:ss")
                    });
                }
                catch { }
                finally { p.Dispose(); }
            }
        }

        int activeFlags = 0;
        string exeVer = "";
        int customFonts = 0;
        if (!string.IsNullOrEmpty(activeVersionDir) && Directory.Exists(activeVersionDir))
        {
            var ffp = Path.Combine(activeVersionDir, @"ClientSettings\ClientAppSettings.json");
            if (File.Exists(ffp))
            {
                try
                {
                    var d = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(ffp));
                    activeFlags = d?.Count ?? 0;
                }
                catch { }
            }
            var exe = Path.Combine(activeVersionDir, "RobloxPlayerBeta.exe");
            if (File.Exists(exe)) exeVer = FileVersionInfo.GetVersionInfo(exe).FileVersion?.Replace(", ", ".") ?? "";
            var fdir = Path.Combine(activeVersionDir, @"content\fonts");
            if (Directory.Exists(fdir)) customFonts = Directory.EnumerateFiles(fdir, "AetherFont_*.*").Count();
        }

        var winFontCount = Directory.Exists(Environment.GetFolderPath(Environment.SpecialFolder.Fonts))
            ? Directory.EnumerateFiles(Environment.GetFolderPath(Environment.SpecialFolder.Fonts)).Count(f => f.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".otf", StringComparison.OrdinalIgnoreCase))
            : 0;

        return new
        {
            drives,
            launchers,
            processes = procs,
            activeInspect = new
            {
                path = activeVersionDir,
                hash = string.IsNullOrEmpty(activeVersionDir) ? "" : Path.GetFileName(activeVersionDir),
                exeVersion = exeVer,
                sizeBytes = DirBytes(activeVersionDir),
                activeFlags,
                customFonts,
                winFontCount,
                aetherFontCount = Directory.Exists(AppPaths.FontsDir) ? Directory.GetFiles(AppPaths.FontsDir).Length : 0
            }
        };
    }

    // Import FFlags & Modifications from Bloxstrap / Fishstrap / Voidstrap
    public (bool ok, string message) ImportFromExternalLauncher(string launcherName)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var modsSrc = Path.Combine(local, launcherName, "Modifications");
        if (!Directory.Exists(modsSrc)) return (false, $"Папка {launcherName}\\Modifications не найдена");

        int importedFlags = 0, importedFiles = 0;
        var ffFile = Path.Combine(modsSrc, @"ClientSettings\ClientAppSettings.json");
        if (File.Exists(ffFile))
        {
            try
            {
                var dict = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(ffFile));
                if (dict != null)
                {
                    foreach (var kv in dict) { _cfg.Config.FFlags.CustomFlags[kv.Key] = kv.Value; importedFlags++; }
                    _cfg.Save();
                }
            }
            catch { }
        }

        var dstMod = Path.Combine(AppPaths.ModsDir, $"Imported_{launcherName}");
        foreach (var f in Directory.EnumerateFiles(modsSrc, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(modsSrc, f);
            if (rel.StartsWith("ClientSettings", StringComparison.OrdinalIgnoreCase)) continue;
            var dst = Path.Combine(dstMod, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Copy(f, dst, true);
            importedFiles++;
        }

        _log.Ok("Import", $"Imported from {launcherName}: {importedFlags} FFlags, {importedFiles} mod files");
        return (true, $"Импортировано из {launcherName}: {importedFlags} FFlags и {importedFiles} файлов модов");
    }

    public bool ManageProcess(int pid, string action)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            if (action == "kill") { p.Kill(true); return true; }
            if (action == "boost") { p.PriorityClass = ProcessPriorityClass.High; EmptyWorkingSet(p.Handle); return true; }
            return false;
        }
        catch { return false; }
    }

    // Throttle all running Roblox windows so other games stay silky smooth
    public object SetAllRobloxPriority(string mode)
    {
        int cores = Environment.ProcessorCount;
        IntPtr fullMask = cores >= 64 ? new IntPtr(-1) : new IntPtr((1L << cores) - 1);
        int farmThreads = cores >= 12 ? 4 : cores >= 6 ? 2 : 1;
        long lastMask = 0;
        for (int i = Math.Max(0, cores - farmThreads); i < Math.Min(cores, 63); i++)
            lastMask |= (1L << i);
        IntPtr farmMask = lastMask != 0 ? new IntPtr(lastMask) : fullMask;

        int updated = 0;
        foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta"))
        {
            try
            {
                if (mode == "idle")
                {
                    p.PriorityClass = ProcessPriorityClass.Idle;
                    if (cores >= 4) p.ProcessorAffinity = farmMask;
                }
                else if (mode == "low")
                {
                    p.PriorityClass = ProcessPriorityClass.BelowNormal;
                    if (cores >= 6) p.ProcessorAffinity = farmMask;
                }
                else
                {
                    p.PriorityClass = ProcessPriorityClass.Normal;
                    p.ProcessorAffinity = fullMask;
                }
                updated++;
            }
            catch { }
            finally { p.Dispose(); }
        }

        var msg = mode switch
        {
            "idle" => $"Фарм-режим (Idle + последние {farmThreads} потока): обновлено окон {updated}",
            "low" => $"Низкий приоритет (BelowNormal + {farmThreads} потока): обновлено окон {updated}",
            _ => $"Обычный приоритет возвращён: обновлено окон {updated}"
        };
        _log.Ok("Optimizer", msg);
        return new { ok = true, updated, mode, message = msg };
    }
}
