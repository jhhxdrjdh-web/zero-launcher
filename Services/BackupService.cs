using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Security.Principal;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace AetherStrap.Services;

public sealed class SystemSnapshot
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public string Profile { get; set; } = "";
    public string PowerPlanGuid { get; set; } = "";
    public string PowerPlanName { get; set; } = "";
    public string RobloxExePath { get; set; } = "";
    public string? GpuPreferenceValue { get; set; }
    public string? AppCompatValue { get; set; }
    public int? AutoGameModeEnabled { get; set; }
    public int? AppCaptureEnabled { get; set; }
    public int? GameDvrEnabled { get; set; }
    public string AdapterName { get; set; } = "";
    public string DnsMode { get; set; } = "auto";
    public List<string> DnsServers { get; set; } = new();
}

public sealed class BackupService
{
    private readonly LogService _log;
    public static string BackupsRoot { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LumiLauncher", "Backups");

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public BackupService(LogService log)
    {
        _log = log;
        Directory.CreateDirectory(BackupsRoot);
    }

    public static bool IsAdmin()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    public SystemSnapshot CreateSnapshot(string label, string robloxExePath, string profile = "")
    {
        Directory.CreateDirectory(BackupsRoot);
        var ts = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        var safeLabel = Regex.Replace(label ?? "auto", @"[^a-zA-Z0-9_\-]", "_").Trim('_');
        if (string.IsNullOrEmpty(safeLabel)) safeLabel = "auto";
        var id = $"{ts}_{safeLabel}";
        var dir = Path.Combine(BackupsRoot, id);
        Directory.CreateDirectory(dir);

        var (planGuid, planName) = GetActivePowerPlan();
        var (adapterName, dnsServers) = GetPrimaryAdapterDns();

        var snap = new SystemSnapshot
        {
            Id = id,
            Label = string.IsNullOrWhiteSpace(label) ? "Авто-снапшот" : label,
            CreatedAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss"),
            Profile = profile,
            PowerPlanGuid = planGuid,
            PowerPlanName = planName,
            RobloxExePath = robloxExePath ?? "",
            GpuPreferenceValue = ReadRegString(Registry.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", robloxExePath),
            AppCompatValue = ReadRegString(Registry.CurrentUser, @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", robloxExePath),
            AutoGameModeEnabled = ReadRegInt(Registry.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled"),
            AppCaptureEnabled = ReadRegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled"),
            GameDvrEnabled = ReadRegInt(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled"),
            AdapterName = adapterName,
            DnsServers = dnsServers,
            DnsMode = dnsServers.Count == 0 ? "auto" : string.Join(",", dnsServers)
        };

        File.WriteAllText(Path.Combine(dir, "snapshot.json"), JsonSerializer.Serialize(snap, JsonOpts));
        _log.Ok("Backup", $"Snapshot created: {id}");
        PruneOldSnapshots(25);
        return snap;
    }

    public List<SystemSnapshot> ListSnapshots()
    {
        var list = new List<SystemSnapshot>();
        try
        {
            Directory.CreateDirectory(BackupsRoot);
            foreach (var dir in Directory.GetDirectories(BackupsRoot).OrderByDescending(d => d))
            {
                var file = Path.Combine(dir, "snapshot.json");
                if (!File.Exists(file)) continue;
                try
                {
                    var s = JsonSerializer.Deserialize<SystemSnapshot>(File.ReadAllText(file), JsonOpts);
                    if (s != null) list.Add(s);
                }
                catch { }
            }
        }
        catch { }
        return list;
    }

    public (bool ok, string message) RollbackSnapshot(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return (false, "Выберите снапшот");
        var file = Path.Combine(BackupsRoot, id, "snapshot.json");
        if (!File.Exists(file)) return (false, "Файл снапшота не найден");
        try
        {
            var snap = JsonSerializer.Deserialize<SystemSnapshot>(File.ReadAllText(file), JsonOpts);
            if (snap == null) return (false, "Не удалось прочитать снапшот");

            if (!string.IsNullOrWhiteSpace(snap.PowerPlanGuid))
                RunCmd("powercfg", $"/setactive {snap.PowerPlanGuid}");

            WriteRegInt(Registry.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", snap.AutoGameModeEnabled);
            WriteRegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", snap.AppCaptureEnabled);
            WriteRegInt(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", snap.GameDvrEnabled);

            if (!string.IsNullOrWhiteSpace(snap.RobloxExePath))
            {
                WriteRegString(Registry.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", snap.RobloxExePath, snap.GpuPreferenceValue);
                WriteRegString(Registry.CurrentUser, @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", snap.RobloxExePath, snap.AppCompatValue);
            }

            if (IsAdmin() && !string.IsNullOrWhiteSpace(snap.AdapterName))
            {
                if (snap.DnsServers == null || snap.DnsServers.Count == 0 || snap.DnsMode == "auto")
                    RunCmd("netsh", $"interface ip set dns name=\"{snap.AdapterName}\" source=dhcp");
                else
                {
                    RunCmd("netsh", $"interface ip set dns name=\"{snap.AdapterName}\" static {snap.DnsServers[0]} primary");
                    if (snap.DnsServers.Count > 1)
                        RunCmd("netsh", $"interface ip add dns name=\"{snap.AdapterName}\" {snap.DnsServers[1]} index=2");
                }
            }

            _log.Ok("Backup", $"Rolled back to snapshot: {id}");
            return (true, $"Откат к снапшоту «{snap.Label}» ({snap.CreatedAt}) выполнен");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public (bool ok, string message) RestoreWindowsDefaults(string robloxExePath)
    {
        try
        {
            // Balanced power scheme GUID (standard Windows)
            RunCmd("powercfg", "/setactive 381b4222-f694-41f0-9685-ff5bb260df2e");
            WriteRegInt(Registry.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1);
            WriteRegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 1);
            WriteRegInt(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 1);

            if (!string.IsNullOrWhiteSpace(robloxExePath))
            {
                WriteRegString(Registry.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", robloxExePath, null);
                WriteRegString(Registry.CurrentUser, @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", robloxExePath, null);
            }

            var dnsNote = "";
            if (IsAdmin())
            {
                var (adapter, _) = GetPrimaryAdapterDns();
                if (!string.IsNullOrWhiteSpace(adapter))
                {
                    RunCmd("netsh", $"interface ip set dns name=\"{adapter}\" source=dhcp");
                    dnsNote = ", DNS сброшен на Авто";
                }
            }
            else
            {
                dnsNote = " (для сброса DNS на Авто нужны права админа)";
            }

            _log.Ok("Backup", "Restored Windows gaming defaults");
            return (true, $"Параметры Windows и Roblox возвращены по умолчанию{dnsNote}");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public (bool ok, bool needsAdmin, string message) CreateWindowsRestorePoint(string description = "Lumi Launcher Backup")
    {
        if (!IsAdmin())
            return (false, true, "Для создания точки восстановления Windows запустите Lumi Launcher от имени администратора.");
        try
        {
            var safeDesc = description.Replace("'", "");
            var output = RunCmd("powershell", $"-NoProfile -Command \"Checkpoint-Computer -Description '{safeDesc}' -RestorePointType 'MODIFY_SETTINGS'\"");
            if (output.Contains("Error", StringComparison.OrdinalIgnoreCase) || output.Contains("Exception", StringComparison.OrdinalIgnoreCase))
                return (false, false, "Не удалось создать точку восстановления: проверьте, включена ли защита системы в Windows.");
            _log.Ok("Backup", $"Created Windows Restore Point: {safeDesc}");
            return (true, false, $"Точка восстановления «{safeDesc}» создана");
        }
        catch (Exception ex) { return (false, false, ex.Message); }
    }

    public static (string adapterName, List<string> dns) GetPrimaryAdapterDns()
    {
        try
        {
            var ni = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                    && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                    && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .OrderByDescending(n => n.GetIPProperties().GatewayAddresses.Count > 0)
                .FirstOrDefault();
            if (ni == null) return ("", new List<string>());
            var dns = ni.GetIPProperties().DnsAddresses
                .Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                .Select(a => a.ToString())
                .ToList();
            return (ni.Name, dns);
        }
        catch { return ("", new List<string>()); }
    }

    private static (string guid, string name) GetActivePowerPlan()
    {
        var outp = RunCmd("powercfg", "/getactivescheme");
        var m = Regex.Match(outp, @"([0-9a-fA-F]{8}-[0-9a-fA-F\-]{27})\s*\((.+?)\)");
        return m.Success ? (m.Groups[1].Value, m.Groups[2].Value.Trim()) : ("", "Balanced");
    }

    private static void PruneOldSnapshots(int keep)
    {
        try
        {
            var dirs = Directory.GetDirectories(BackupsRoot).OrderByDescending(d => d).Skip(keep);
            foreach (var d in dirs) try { Directory.Delete(d, true); } catch { }
        }
        catch { }
    }

    private static string? ReadRegString(RegistryKey root, string path, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        try { using var k = root.OpenSubKey(path); return k?.GetValue(name)?.ToString(); } catch { return null; }
    }

    private static int? ReadRegInt(RegistryKey root, string path, string name)
    {
        try { using var k = root.OpenSubKey(path); var v = k?.GetValue(name); return v == null ? null : Convert.ToInt32(v); } catch { return null; }
    }

    private static void WriteRegString(RegistryKey root, string path, string name, string? val)
    {
        try
        {
            using var k = root.CreateSubKey(path);
            if (val == null) k?.DeleteValue(name, false);
            else k?.SetValue(name, val, RegistryValueKind.String);
        }
        catch { }
    }

    private static void WriteRegInt(RegistryKey root, string path, string name, int? val)
    {
        try
        {
            using var k = root.CreateSubKey(path);
            if (val == null) k?.DeleteValue(name, false);
            else k?.SetValue(name, val.Value, RegistryValueKind.DWord);
        }
        catch { }
    }

    public static string RunCmd(string file, string args)
    {
        try
        {
            var psi = new ProcessStartInfo(file, args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p == null) return "";
            var text = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit(15000);
            return text;
        }
        catch { return ""; }
    }
}
