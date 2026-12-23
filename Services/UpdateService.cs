using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;

namespace AetherStrap.Services;

public sealed class UpdateInfo
{
    public bool Available { get; set; }
    public string CurrentVersion { get; set; } = UpdateService.CurrentVersion;
    public string LatestVersion { get; set; } = "";
    public string ReleaseUrl { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    public long SizeBytes { get; set; }
    public string PublishedAt { get; set; } = "";
    public bool IsZip { get; set; }
    public string Notes { get; set; } = "";
}

public sealed class UpdateService
{
    public const string RepoOwner = "jhhxdrjdh-web";
    public const string RepoName = "zero-launcher";
    public const string CurrentVersion = "4.1";

    public static object[] GetDetailedChangelog()
    {
        try
        {
            string md = "";
            var asm = typeof(UpdateService).Assembly;
            var resName = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("notes.md", StringComparison.OrdinalIgnoreCase));
            if (resName != null)
            {
                using var s = asm.GetManifestResourceStream(resName);
                if (s != null) using (var sr = new StreamReader(s)) md = sr.ReadToEnd();
            }
            if (string.IsNullOrWhiteSpace(md))
            {
                var disk = Path.Combine(AppContext.BaseDirectory, "notes.md");
                if (File.Exists(disk)) md = File.ReadAllText(disk);
            }
            if (!string.IsNullOrWhiteSpace(md))
            {
                var items = new List<object>();
                foreach (var raw in md.Replace("\r\n", "\n").Split('\n'))
                {
                    var line = raw.Trim();
                    if (!line.StartsWith("- ") && !line.StartsWith("* ")) continue;
                    var body = line[2..].Trim();
                    var m = System.Text.RegularExpressions.Regex.Match(body, @"^\*\*(.+?)\*\*\s*(?:[—\-–:]\s*)?(.*)$");
                    if (m.Success)
                        items.Add(new { title = m.Groups[1].Value.Trim(), desc = m.Groups[2].Value.Trim().Replace("`", "") });
                    else
                        items.Add(new { title = "Изменение", desc = body.Replace("**", "").Replace("`", "") });
                }
                if (items.Count > 0) return items.ToArray();
            }
        }
        catch { }

        return new object[]
        {
            new { title = $"Обновление v{CurrentVersion}", desc = "Актуальные изменения и исправления доступны на странице релиза GitHub." }
        };
    }

    private readonly LogService _log;
    private readonly HttpClient _http;
    private readonly HttpClient _noRedirectHttp;

    public UpdateService(LogService log)
    {
        _log = log;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"LumiLauncher/{CurrentVersion}");
        _noRedirectHttp = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(4) };
        _noRedirectHttp.DefaultRequestHeaders.UserAgent.ParseAdd($"LumiLauncher/{CurrentVersion}");
    }

    public async Task<UpdateInfo> CheckForUpdateAsync()
    {
        var info = new UpdateInfo();
        try
        {
            // 1. Ultra-fast (~150ms): read Location header from releases/latest without downloading full HTML
            var latestUrl = $"https://github.com/{RepoOwner}/{RepoName}/releases/latest";
            using var resp = await _noRedirectHttp.GetAsync(latestUrl);
            var finalUri = resp.Headers.Location?.ToString() ?? "";
            if (!finalUri.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(finalUri))
                finalUri = "https://github.com" + finalUri;

            var marker = "/releases/tag/";
            var idx = finalUri.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                var rawTag = finalUri[(idx + marker.Length)..].Trim().Split('?', '#')[0];
                var tag = rawTag.TrimStart('v', 'V').Replace(',', '.');
                if (!string.IsNullOrEmpty(tag))
                {
                    info.LatestVersion = tag;
                    info.ReleaseUrl = finalUri;
                    if (IsNewer(tag, CurrentVersion))
                    {
                        info.DownloadUrl = $"https://github.com/{RepoOwner}/{RepoName}/releases/download/{rawTag}/LumiLauncher-update.zip";
                        info.IsZip = true;
                        info.Available = true;

                        // Fetch clean release notes & exact asset size via JSON API first, HTML/HEAD fallback
                        var tMeta = Task.Run(async () =>
                        {
                            try
                            {
                                using var cts = new CancellationTokenSource(3000);
                                var json = await _http.GetStringAsync($"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest", cts.Token);
                                using var doc = JsonDocument.Parse(json);
                                var root = doc.RootElement;
                                if (root.TryGetProperty("body", out var bEl))
                                    info.Notes = CleanNotes(bEl.GetString() ?? "");
                                if (root.TryGetProperty("published_at", out var pEl))
                                    info.PublishedAt = pEl.GetString() ?? "";
                                if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                                {
                                    foreach (var a in assets.EnumerateArray())
                                    {
                                        var nm = a.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "" : "";
                                        if (nm.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                                        {
                                            if (a.TryGetProperty("browser_download_url", out var dEl) && !string.IsNullOrWhiteSpace(dEl.GetString()))
                                                info.DownloadUrl = dEl.GetString()!;
                                            if (a.TryGetProperty("size", out var sEl) && sEl.TryGetInt64(out var sz) && sz > 0)
                                                info.SizeBytes = sz;
                                            break;
                                        }
                                    }
                                }
                            }
                            catch { }

                            if (info.SizeBytes <= 0)
                            {
                                try
                                {
                                    using var cts = new CancellationTokenSource(2500);
                                    using var hReq = new HttpRequestMessage(HttpMethod.Head, info.DownloadUrl);
                                    using var hResp = await _http.SendAsync(hReq, cts.Token);
                                    if (hResp.Content.Headers.ContentLength is long cl && cl > 0) info.SizeBytes = cl;
                                }
                                catch { }
                            }
                            if (string.IsNullOrWhiteSpace(info.Notes))
                            {
                                try
                                {
                                    using var cts = new CancellationTokenSource(3000);
                                    var html = await _http.GetStringAsync(finalUri, cts.Token);
                                    var m = System.Text.RegularExpressions.Regex.Match(
                                        html,
                                        @"<div[^>]*class=""[^""]*markdown-body[^""]*""[^>]*>([\s\S]*?)</div>\s*</div>",
                                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                    if (m.Success)
                                    {
                                        var text = m.Groups[1].Value;
                                        text = System.Text.RegularExpressions.Regex.Replace(text, @"<h[1-6][^>]*>([\s\S]*?)</h[1-6]>", "\n### $1\n", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                        text = System.Text.RegularExpressions.Regex.Replace(text, @"<(strong|b)[^>]*>([\s\S]*?)</(strong|b)>", "**$2**", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                        text = System.Text.RegularExpressions.Regex.Replace(text, @"<code[^>]*>([\s\S]*?)</code>", "`$1`", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                        text = System.Text.RegularExpressions.Regex.Replace(text, @"<li[^>]*>", "- ");
                                        text = System.Text.RegularExpressions.Regex.Replace(text, @"</(p|li|div|br)>", "\n");
                                        text = System.Text.RegularExpressions.Regex.Replace(text, @"<[^>]+>", "");
                                        text = System.Net.WebUtility.HtmlDecode(text);
                                        var lines = text.Split('\n').Select(l => l.Trim()).Where(l => !string.IsNullOrWhiteSpace(l));
                                        info.Notes = string.Join("\n", lines);
                                    }
                                }
                                catch { }
                            }
                        });
                        await tMeta;
                        _log.Info("Update", $"New release found: v{tag} (current v{CurrentVersion})");
                    }
                    return info;
                }
            }
        }
        catch { }

        // 2. Fallback: GitHub REST API
        try
        {
            var url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
            var json = await _http.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var tag = (root.TryGetProperty("tag_name", out var tEl) ? tEl.GetString() ?? "" : "").Trim().TrimStart('v', 'V').Replace(',', '.');
            if (string.IsNullOrEmpty(tag)) return info;

            info.LatestVersion = tag;
            info.ReleaseUrl = root.TryGetProperty("html_url", out var hEl) ? hEl.GetString() ?? "" : "";
            info.PublishedAt = root.TryGetProperty("published_at", out var pubEl) ? pubEl.GetString() ?? "" : "";
            info.Notes = root.TryGetProperty("body", out var bEl) ? bEl.GetString() ?? "" : "";
            if (!IsNewer(tag, CurrentVersion)) return info;

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                string zipUrl = "", exeUrl = "";
                foreach (var a in assets.EnumerateArray())
                {
                    var name = a.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "" : "";
                    var dl = a.TryGetProperty("browser_download_url", out var dEl) ? dEl.GetString() ?? "" : "";
                    if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(zipUrl)) zipUrl = dl;
                    else if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(exeUrl)) exeUrl = dl;
                }
                if (!string.IsNullOrEmpty(zipUrl)) { info.DownloadUrl = zipUrl; info.IsZip = true; }
                else if (!string.IsNullOrEmpty(exeUrl)) { info.DownloadUrl = exeUrl; info.IsZip = false; }
            }
            info.Available = !string.IsNullOrEmpty(info.DownloadUrl);
        }
        catch { }
        return info;
    }

    public async Task<(bool ok, string message)> DownloadAndApplyAsync(string downloadUrl, bool isZip, Action<int, long, long>? onProgress = null, Action<string>? onStage = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(downloadUrl)) return (false, "Нет ссылки на файл обновления");
        try
        {
            onStage?.Invoke("Скачивание архива...");
            var tmpFile = Path.Combine(Path.GetTempPath(), isZip ? "lumi_update.zip" : "LumiLauncherSetup_new.exe");
            using (var resp = await _http.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? -1;
                await using var netStream = await resp.Content.ReadAsStreamAsync(ct);
                await using var fs = new FileStream(tmpFile, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
                var buf = new byte[81920];
                long done = 0;
                int read;
                while ((read = await netStream.ReadAsync(buf, ct)) > 0)
                {
                    await fs.WriteAsync(buf.AsMemory(0, read), ct);
                    done += read;
                    var pct = total > 0 ? (int)Math.Clamp(done * 100 / total, 0, 100) : 50;
                    onProgress?.Invoke(pct, done, total);
                }
            }

            onStage?.Invoke("Проверка архива...");
            var currentExe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "LumiLauncher.exe");
            var appDir = Path.GetDirectoryName(currentExe)!;
            var lumiExe = Path.Combine(appDir, "LumiLauncher.exe");

            if (isZip)
            {
                onStage?.Invoke("Распаковка файлов обновления...");
                var stageDir = Path.Combine(Path.GetTempPath(), "lumi_update_stage");
                if (Directory.Exists(stageDir)) Directory.Delete(stageDir, true);
                await Task.Run(() => ZipFile.ExtractToDirectory(tmpFile, stageDir, true));
                onStage?.Invoke("Установка новой версии...");

                var bat = Path.Combine(Path.GetTempPath(), "lumi_apply_update.bat");
                var lines = new[]
                {
                    "@echo off",
                    "chcp 65001 >nul",
                    "timeout /t 2 /nobreak >nul",
                    "taskkill /F /IM LumiLauncher.exe >nul 2>&1",
                    "taskkill /F /IM ZeroLauncher.exe >nul 2>&1",
                    $"xcopy /E /Y /I \"{stageDir}\\*\" \"{appDir}\\\" >nul",
                    "ie4uinit.exe -ClearIconCache >nul 2>&1",
                    "ie4uinit.exe -show >nul 2>&1",
                    $"if exist \"{lumiExe}\" (start \"\" \"{lumiExe}\") else (start \"\" \"{currentExe}\")",
                    $"rmdir /s /q \"{stageDir}\" >nul 2>&1",
                    $"del \"{tmpFile}\" >nul 2>&1",
                    "del \"%~f0\" >nul 2>&1"
                };
                await File.WriteAllLinesAsync(bat, lines, new System.Text.UTF8Encoding(false));
                Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{bat}\"") { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
            }
            else
            {
                Process.Start(new ProcessStartInfo(tmpFile) { UseShellExecute = true });
            }
            _log.Ok("Update", "Update downloaded — restarting...");
            return (true, "Обновление скачано — перезапускаем лаунчер!");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    private static string CleanNotes(string md)
    {
        var lines = md.Replace("\r\n", "\n").Split('\n')
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l) && !l.StartsWith("```"))
            .ToArray();
        return string.Join("\n", lines);
    }

    private static bool IsNewer(string latest, string current)
    {
        static bool TryParseVer(string s, out Version? v)
        {
            var clean = s.Trim().TrimStart('v', 'V').Replace(',', '.');
            if (!clean.Contains('.')) clean += ".0";
            return Version.TryParse(clean, out v);
        }
        if (TryParseVer(latest, out var lv) && TryParseVer(current, out var cv))
            return lv! > cv!;
        return false;
    }
}
