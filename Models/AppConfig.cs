namespace AetherStrap.Models;

public sealed class AppConfig
{
    public string Language { get; set; } = "ru";
    public VersionSettings Version { get; set; } = new();
    public OptimizerSettings Optimizer { get; set; } = new();
    public FFlagSettings FFlags { get; set; } = new();
    public FontSettings Fonts { get; set; } = new();
    public ModSettings Mods { get; set; } = new();
    public IntegrationSettings Integrations { get; set; } = new();
    public OverlaySettings Overlay { get; set; } = new();
    public AppearanceSettings Appearance { get; set; } = new();
    public SystemSettings System { get; set; } = new();
    public List<FavoriteGame> Favorites { get; set; } = new();
    public List<SessionRecord> History { get; set; } = new();
    public Dictionary<long, GamePlaytimeStat> Playtime { get; set; } = new();
    public bool PlaytimeMigrated { get; set; } = false;
    public Dictionary<string, int> SessionWatermarks { get; set; } = new();
    public List<FarmPreset> FarmPresets { get; set; } = new();
}

public sealed class FarmPreset
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public List<string> AccountIds { get; set; } = new();
    public string Link { get; set; } = "";
    public bool AutoTile { get; set; } = true;
    public bool TileBorderless { get; set; } = false;
    public int LaunchDelayMs { get; set; } = 3500;
}

public sealed class GamePlaytimeStat
{
    public long PlaceId { get; set; }
    public long UniverseId { get; set; }
    public string Name { get; set; } = "";
    public string Creator { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public string BannerUrl { get; set; } = "";
    public int TotalSeconds { get; set; }
    public int SessionCount { get; set; }
    public int LongestSessionSec { get; set; }
    public string FirstPlayedAt { get; set; } = "";
    public string LastPlayedAt { get; set; } = "";
    public Dictionary<string, int> DailySeconds { get; set; } = new();
    public Dictionary<string, AccountPlaytimeEntry> ByAccount { get; set; } = new();
}

public sealed class AccountPlaytimeEntry
{
    public string AccountKey { get; set; } = "";
    public string AccountId { get; set; } = "";
    public long UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string AvatarUrl { get; set; } = "";
    public int TotalSeconds { get; set; }
    public int SessionCount { get; set; }
    public int LongestSessionSec { get; set; }
    public string FirstPlayedAt { get; set; } = "";
    public string LastPlayedAt { get; set; } = "";
    public Dictionary<string, int> DailySeconds { get; set; } = new();
}

public sealed class VersionSettings
{
    public string ActiveVersionHash { get; set; } = "";
    public string ActiveVersionSource { get; set; } = "roblox";
    public bool PinActiveVersion { get; set; } = false;
    public bool AutoUpdate { get; set; } = true;
    public string CdnMirror { get; set; } = "https://setup-ak.rbxcdn.com";
    public string Channel { get; set; } = "LIVE";
    public int DownloadThreads { get; set; } = 12;
}

public sealed class OptimizerSettings
{
    public bool Enabled { get; set; } = true;
    public string Profile { get; set; } = "balanced";
    public string FpsPreset { get; set; } = "match_hz";
    public string ProcessPriority { get; set; } = "AboveNormal";
    public bool CustomAffinity { get; set; } = false;
    public ulong AffinityMask { get; set; } = 0;
    public bool TimerResolution05Ms { get; set; } = false;
    public bool HighPerfGpuRegistry { get; set; } = true;
    public bool DisableFullscreenOptimizations { get; set; } = true;
    public bool HighDpiOverride { get; set; } = true;
    public bool DisableGameDvr { get; set; } = true;
    public bool EnableGameMode { get; set; } = true;
    public bool NetworkTuning { get; set; } = false;
    public bool SwitchPowerPlan { get; set; } = false;
    public bool TrimMemoryOnLaunch { get; set; } = true;
    public bool AutoCleanTempOnLaunch { get; set; } = false;
    public bool AutoFixImages { get; set; } = true;
    public bool ReduceBackgroundBloat { get; set; } = true;
    public bool LowerBrowserPriority { get; set; } = false;
    public bool SleepLauncherInGame { get; set; } = false;
    public bool DisableCoreParking { get; set; } = false;
    public bool ApplyMmcssGaming { get; set; } = false;
    public bool WifiMaxPerf { get; set; } = false;
    public bool WifiDisableBgScan { get; set; } = false;
    public bool RobloxQosDscp46 { get; set; } = false;
    public bool DisableDeliveryOptP2p { get; set; } = false;
    public bool DisableWinTransparency { get; set; } = false;
    public bool WindowedGameOptimizations { get; set; } = false;
    public List<string> SessionPauseApps { get; set; } = new();
    public double LastFreedRamMb { get; set; } = 0;
    public double TotalFreedRamMb { get; set; } = 0;
    public bool AutoRamCleanEnabled { get; set; } = true;
    public int AutoRamCleanIntervalSec { get; set; } = 60;
    public int AutoRamCleanThresholdPct { get; set; } = 75;
    public bool SkipFocusedRamTrim { get; set; } = true;
    public bool MultiRobloxAntiLagEnabled { get; set; } = true;
    public string MultiRobloxBgPriority { get; set; } = "BelowNormal";
    public bool MultiAccountOptEnabled { get; set; } = false;
    public int MultiAccountOptFpsCap { get; set; } = 30;
}

public sealed class FFlagSettings
{
    public bool Enabled { get; set; } = true;
    public string ActiveProfileId { get; set; } = "default";
    public FFlagPresets Presets { get; set; } = new();
    public Dictionary<string, object> CustomFlags { get; set; } = new();
    public List<FFlagProfile> Profiles { get; set; } = new();
    public Dictionary<string, string> PerGameProfiles { get; set; } = new();
}

public sealed class FFlagPresets
{
    public string RenderingApi { get; set; } = "auto";
    public int FpsCap { get; set; } = 240;
    public bool UnlockFps { get; set; } = true;
    public string LightingMode { get; set; } = "default";
    public int TextureQuality { get; set; } = -1;
    public string MsaaLevel { get; set; } = "auto";
    public bool DisablePostFx { get; set; } = false;
    public bool DisablePlayerShadows { get; set; } = false;
    public bool DisableGrass { get; set; } = false;
    public bool GraySky { get; set; } = false;
    public bool LowPolyMeshes { get; set; } = false;
    public bool DisableTelemetry { get; set; } = true;
    public bool DisableDesktopApp { get; set; } = false;
    public bool AltEnterFullscreen { get; set; } = true;
    public bool PauseVoxelizer { get; set; } = false;
    public bool PreserveRenderingQuality { get; set; } = false;
    public bool DisableAds { get; set; } = true;
    public bool BetterDpiScaling { get; set; } = true;
    public string MenuStyle { get; set; } = "default";
    public int HideGuiGroupId { get; set; } = 0;
    public int MipmapBias { get; set; } = 0;
    public int MeshLodBias { get; set; } = 0;
    public int ShadowIntensity { get; set; } = 100;
    public int GrassDistance { get; set; } = 150;
    public int RenderDistance { get; set; } = 0;
    public bool DisableFog { get; set; } = false;
    public bool DisableMotionBlur { get; set; } = false;
    public string UiPreset { get; set; } = "default";
    public string ChatStyle { get; set; } = "default";
    public bool CompactTopBar { get; set; } = false;
    public bool HideVoiceIndicator { get; set; } = false;
    public bool DisablePlayerList { get; set; } = false;
    public bool DisableTextures { get; set; } = false;
    public bool DisableParticles { get; set; } = false;
    public bool DisableWind { get; set; } = false;
    public bool DisableVsync { get; set; } = false;
    public bool ShowDebugFps { get; set; } = false;
    public bool EnableMicroProfiler { get; set; } = false;
    public int MtuSize { get; set; } = 0;
    public int RakNetResendRtt { get; set; } = 0;
    public int MaxPacketsScaling { get; set; } = 0;
    public int PacketTimeoutMs { get; set; } = 0;
}

public sealed class FFlagProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "Custom";
    public string Description { get; set; } = "";
    public FFlagPresets Presets { get; set; } = new();
    public Dictionary<string, object> CustomFlags { get; set; } = new();
}

public sealed class FontSettings
{
    public bool Enabled { get; set; } = false;
    public string Mode { get; set; } = "global";
    public string GlobalFontPath { get; set; } = "";
    public string GlobalFontName { get; set; } = "";
    public Dictionary<string, string> FamilyOverrides { get; set; } = new();
    public string PreviewText { get; set; } = "Lumi Launcher 0123456789 — Съешь ещё этих мягких французских булок";
}

public sealed class ModSettings
{
    public bool Enabled { get; set; } = true;
    public List<ModEntry> Entries { get; set; } = new();
    public string DeathSoundMode { get; set; } = "default";
    public string CustomDeathSoundPath { get; set; } = "";
    public string CursorPreset { get; set; } = "default";
    public string CustomCursorPath { get; set; } = "";
    public string CustomShiftlockPath { get; set; } = "";
    public string SkyboxPreset { get; set; } = "default";
    public bool SmoothNoTextures { get; set; } = false;
    public bool DarkTextures { get; set; } = false;
}

public sealed class ModEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string FolderName { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public int Priority { get; set; } = 0;
    public string Description { get; set; } = "";
    public string AddedAt { get; set; } = DateTime.UtcNow.ToString("O");
}

public sealed class IntegrationSettings
{
    public bool MultiInstance { get; set; } = false;
    public bool ActivityTracking { get; set; } = true;
    public bool ServerJoinToast { get; set; } = true;
    public bool DiscordRpcEnabled { get; set; } = true;
    public bool DiscordShowGame { get; set; } = true;
    public bool DiscordShowServerRegion { get; set; } = true;
    public bool DiscordShowJoinButton { get; set; } = true;
    public bool AntiAfkEnabled { get; set; } = false;
    public bool AutoRejoinEnabled { get; set; } = false;
    public bool AutoBestPingSuggest { get; set; } = true;
    public bool AlwaysBestPingFromBrowser { get; set; } = false;
    public bool RenameRobloxWindowTitles { get; set; } = true;
    public bool AutoRelaunchCrashed { get; set; } = false;
    public int TileCols { get; set; } = 0;
    public int TileRows { get; set; } = 0;
    public int TileMonitor { get; set; } = 0;
    public bool TileBorderless { get; set; } = false;
    public bool TileTopMost { get; set; } = false;
    public int TileGap { get; set; } = 0;
    public int MaxAcceptablePingMs { get; set; } = 120;
    public string DiscordCustomDetails { get; set; } = "";
    public string DiscordCustomState { get; set; } = "";
    public List<LaunchHook> Hooks { get; set; } = new();
}

public sealed class LaunchHook
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string Arguments { get; set; } = "";
    public int DelayMs { get; set; } = 0;
    public bool Enabled { get; set; } = true;
    public bool AutoCloseOnExit { get; set; } = false;
}

public sealed class OverlaySettings
{
    public bool Enabled { get; set; } = false;
    public bool AlwaysShowPreview { get; set; } = false;
    public string Position { get; set; } = "top-left";
    public double CustomX { get; set; } = -1;
    public double CustomY { get; set; } = -1;
    public bool UnlockDrag { get; set; } = false;
    public string Layout { get; set; } = "horizontal";
    public string Style { get; set; } = "mono";
    public int Opacity { get; set; } = 82;
    public int FontSize { get; set; } = 12;
    public string AccentColor { get; set; } = "#F4F4F5";
    public bool ShowFps { get; set; } = true;
    public bool ShowPing { get; set; } = true;
    public bool ShowCpu { get; set; } = true;
    public bool ShowRam { get; set; } = true;
    public bool ShowRegion { get; set; } = true;
    public bool ShowSessionTime { get; set; } = false;
    public bool ShowClock { get; set; } = true;
    public bool ShowGame { get; set; } = false;
}

public sealed class AppearanceSettings
{
    public string Theme { get; set; } = "zinc";
    public string AccentColor { get; set; } = "#FFFFFF";
    public string FrameStyle { get; set; } = "rounded";
    public int BorderRadius { get; set; } = 12;
    public double BorderWidth { get; set; } = 1;
    public int UiScale { get; set; } = 100;
    public string Density { get; set; } = "balanced";
    public string SidebarMode { get; set; } = "full";
    public string SidebarPosition { get; set; } = "left";
    public string AmbientStyle { get; set; } = "clean";
    public string LiveStyle { get; set; } = "aurora";
    public string LivePalette { get; set; } = "auto";
    public int LiveIntensity { get; set; } = 65;
    public string BgMode { get; set; } = "wave";
    public string IconVariant { get; set; } = "light";
    public string BgPreset { get; set; } = "silk_wave";
    public string BgCustomPath { get; set; } = "";
    public int BgBlur { get; set; } = 12;
    public int BgBrightness { get; set; } = 85;
    public int BgGlassOpacity { get; set; } = 72;
    public int BgWaveSpeed { get; set; } = 100;
    public string BrandTitle { get; set; } = "LUMI LAUNCHER";
    public string UiFont { get; set; } = "Onest";
    public string HeadingFont { get; set; } = "inherit";
    public string MonoFont { get; set; } = "JetBrains Mono";
    public string CustomFontPath { get; set; } = "";
    public string CustomFontName { get; set; } = "";
    public string CustomFontUrl { get; set; } = "";
    public int FontSize { get; set; } = 14;
    public int FontWeightBody { get; set; } = 400;
    public int FontWeightHeading { get; set; } = 700;
    public int LetterSpacing { get; set; } = 0;
    public int LineHeight { get; set; } = 145;
    public bool TabularNums { get; set; } = true;
    public int UiFontSize { get; set; } = 14;
    public bool GridPattern { get; set; } = false;
    public int GrainOpacity { get; set; } = 0;
    public int GlowIntensity { get; set; } = 0;
    public string SplashStyle { get; set; } = "aether";
    public bool Animations { get; set; } = true;
    public string CustomWallpaperPath { get; set; } = "";
    public int WallpaperOpacity { get; set; } = 18;
    public int WallpaperBlur { get; set; } = 4;
    public bool UseCustomColors { get; set; } = false;
    public string CustomBg { get; set; } = "#0B0D12";
    public string CustomSurface { get; set; } = "#161A24";
    public string CustomText { get; set; } = "#F2F5FA";
    public bool ShowHomeTelemetry { get; set; } = true;
    public bool ShowHomeStats { get; set; } = true;
    public bool ShowHomeFavorites { get; set; } = true;
    public string PlaytimeLayout { get; set; } = "list";
    public string PlaytimeTimeFormat { get; set; } = "hm";
    public bool PlaytimeShowProgress { get; set; } = true;
    public bool PlaytimeShowChart { get; set; } = true;
    public bool PlaytimeShowBanners { get; set; } = true;
}

public sealed class SystemSettings
{
    public bool ConfirmExitWhenRunning { get; set; } = true;
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool MinimizeToTrayOnLaunch { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
    public bool KeepBackups { get; set; } = true;
    public int MaxHistoryItems { get; set; } = 60;
    public string LastSeenVersion { get; set; } = "";
    public string SkippedVersion { get; set; } = "";
}

public sealed class FavoriteGame
{
    public long PlaceId { get; set; }
    public string Name { get; set; } = "";
    public string Creator { get; set; } = "";
    public string ThumbnailUrl { get; set; } = "";
    public string PrivateServerCode { get; set; } = "";
}

public sealed class SessionRecord
{
    public long PlaceId { get; set; }
    public string AccountKey { get; set; } = "";
    public string AccountName { get; set; } = "";
    public string GameName { get; set; } = "Roblox";
    public string ThumbnailUrl { get; set; } = "";
    public string ServerRegion { get; set; } = "";
    public string ServerIp { get; set; } = "";
    public string JobId { get; set; } = "";
    public string StartedAt { get; set; } = DateTime.UtcNow.ToString("O");
    public int DurationSec { get; set; }
    public string VersionHash { get; set; } = "";
    public string OptimizerProfile { get; set; } = "";
    public int AvgPingMs { get; set; } = 0;
    public int P95PingMs { get; set; } = 0;
    public int JitterMs { get; set; } = 0;
    public int MaxPingMs { get; set; } = 0;
    public int AvgFps { get; set; } = 0;
    public int Low1Fps { get; set; } = 0;
    public int AvgRamMb { get; set; } = 0;
    public int AvgCpuPct { get; set; } = 0;
    public string SnapshotLabel { get; set; } = "";
}

public sealed class RobloxVersionInfo
{
    public string Hash { get; set; } = "";
    public string FileVersion { get; set; } = "";
    public string Date { get; set; } = "";
    public long Timestamp { get; set; }
    public string Tag { get; set; } = "history";
    public bool IsInstalled { get; set; }
    public string InstallPath { get; set; } = "";
    public string Source { get; set; } = "";
    public long SizeBytes { get; set; }
}

public sealed class SystemSpecs
{
    public string CpuName { get; set; } = "";
    public int PhysicalCores { get; set; }
    public int LogicalCores { get; set; }
    public string GpuName { get; set; } = "";
    public long GpuVramMb { get; set; }
    public long TotalRamMb { get; set; }
    public long AvailableRamMb { get; set; }
    public int MonitorRefreshHz { get; set; } = 60;
    public string MonitorResolution { get; set; } = "1920x1080";
    public string OsVersion { get; set; } = "";
    public string ActivePowerPlan { get; set; } = "";
    public string RecommendedProfile { get; set; } = "balanced";
    public string RecommendationReason { get; set; } = "";
}

public sealed class LiveSessionState
{
    public bool IsRunning { get; set; }
    public int InstanceCount { get; set; }
    public int MainPid { get; set; }
    public long PlaceId { get; set; }
    public long UniverseId { get; set; }
    public string GameName { get; set; } = "";
    public string CreatorName { get; set; } = "";
    public string ThumbnailUrl { get; set; } = "";
    public int PlayingCount { get; set; }
    public string JobId { get; set; } = "";
    public string ServerIp { get; set; } = "";
    public int ServerPort { get; set; }
    public string ServerCity { get; set; } = "";
    public string ServerCountry { get; set; } = "";
    public string ServerIsp { get; set; } = "";
    public int ServerPingMs { get; set; } = -1;
    public long SessionStartUnix { get; set; }
    public string ActiveVersion { get; set; } = "";
    public bool DiscordConnected { get; set; }
    public bool TimerResActive { get; set; }
}
