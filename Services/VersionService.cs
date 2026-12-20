using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using AetherStrap.Models;
using Microsoft.Win32;

namespace AetherStrap.Services;

public sealed class VersionService
{
    private readonly ConfigService _cfg;
    private readonly RobloxApiService _api;
    private readonly LogService _log;
    private readonly ConcurrentDictionary<string, long> _sizeCache = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _dlCts;
    private bool _isDownloading;

    public event Action<object>? OnDownloadProgress;

    private static readonly Dictionary<string, string> PackageMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RobloxApp.zip"] = "",
        ["WebView2.zip"] = "",
        ["shaders.zip"] = "shaders",
        ["ssl.zip"] = "ssl",
        ["WebView2RuntimeInstaller.zip"] = "WebView2RuntimeInstaller",
        ["content-avatar.zip"] = @"content\avatar",
        ["content-configs.zip"] = @"content\configs",
        ["content-fonts.zip"] = @"content\fonts",
        ["content-sky.zip"] = @"content\sky",
        ["content-sounds.zip"] = @"content\sounds",
        ["content-textures2.zip"] = @"content\textures",
        ["content-models.zip"] = @"content\models",
        ["content-platform-fonts.zip"] = @"PlatformContent\pc\fonts",
        ["content-platform-dictionaries.zip"] = @"PlatformContent\pc\shared_compression_dictionaries",
        ["content-terrain.zip"] = @"PlatformContent\pc\terrain",
        ["content-textures3.zip"] = @"PlatformContent\pc\textures",
        ["extracontent-luapackages.zip"] = @"ExtraContent\LuaPackages",
        ["extracontent-translations.zip"] = @"ExtraContent\translations",
        ["extracontent-models.zip"] = @"ExtraContent\models",
        ["extracontent-textures.zip"] = @"ExtraContent\textures",
        ["extracontent-places.zip"] = @"ExtraContent\places"
    };

    public VersionService(ConfigService cfg, RobloxApiService api, LogService log)
    {
        _cfg = cfg;
        _api = api;
        _log = log;
        AutoSelectIfNeeded();
    }

    // Scan locally installed versions in both AetherStrap vault & official Roblox folder
    public List<RobloxVersionInfo> GetInstalledVersions()
    {
        var list = new List<RobloxVersionInfo>();
        ScanRoot(AppPaths.VersionsDir, "aether", list);
        ScanRoot(AppPaths.RobloxVersionsDir, "roblox", list);
        return list.OrderByDescending(v => v.Source == "aether").ThenByDescending(v => v.Timestamp).ToList();
    }

    private void ScanRoot(string root, string source, List<RobloxVersionInfo> target)
    {
        if (!Directory.Exists(root)) return;
        foreach (var dir in Directory.GetDirectories(root, "version-*"))
        {
            var exe = Path.Combine(dir, "RobloxPlayerBeta.exe");
            if (!File.Exists(exe)) continue;
            var hash = Path.GetFileName(dir);
            if (target.Any(x => x.Hash.Equals(hash, StringComparison.OrdinalIgnoreCase) && x.Source == source)) continue;
            var fvi = FileVersionInfo.GetVersionInfo(exe);
            var dt = Directory.GetLastWriteTime(dir);
            target.Add(new RobloxVersionInfo
            {
                Hash = hash,
                FileVersion = string.IsNullOrWhiteSpace(fvi.FileVersion) ? "" : fvi.FileVersion.Replace(", ", "."),
                Date = dt.ToString("yyyy-MM-dd HH:mm"),
                Timestamp = new DateTimeOffset(dt).ToUnixTimeSeconds(),
                Tag = "installed",
                IsInstalled = true,
                InstallPath = dir,
                Source = source,
                SizeBytes = GetDirSizeFast(dir)
            });
        }
    }

    private long GetDirSizeFast(string dir)
    {
        return _sizeCache.GetOrAdd(dir, d =>
        {
            try { return Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length); }
            catch { return 0; }
        });
    }

    public void AutoSelectIfNeeded()
    {
        var cur = GetActiveVersionDir();
        if (!string.IsNullOrEmpty(cur)) return;
        var installed = GetInstalledVersions();
        if (installed.Count == 0) return;
        _cfg.Config.Version.ActiveVersionHash = installed[0].Hash;
        _cfg.Config.Version.ActiveVersionSource = installed[0].Source;
        _cfg.Save();
    }

    public string GetActiveVersionDir()
    {
        var hash = _cfg.Config.Version.ActiveVersionHash;
        var src = _cfg.Config.Version.ActiveVersionSource;
        if (!string.IsNullOrWhiteSpace(hash))
        {
            var primary = Path.Combine(src == "aether" ? AppPaths.VersionsDir : AppPaths.RobloxVersionsDir, hash);
            if (File.Exists(Path.Combine(primary, "RobloxPlayerBeta.exe"))) return primary;
            var alt = Path.Combine(src == "aether" ? AppPaths.RobloxVersionsDir : AppPaths.VersionsDir, hash);
            if (File.Exists(Path.Combine(alt, "RobloxPlayerBeta.exe"))) return alt;
        }
        var installed = GetInstalledVersions();
        return installed.FirstOrDefault()?.InstallPath ?? "";
    }

    // Read the actual active Roblox version currently registered in Windows Registry
    public string GetSystemRegisteredVersion()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\ROBLOX Corporation\Environments\roblox-player");
            var v = k?.GetValue("version")?.ToString() ?? "";
            if (!string.IsNullOrWhiteSpace(v)) return v;
            using var p = Registry.CurrentUser.OpenSubKey(@"Software\Classes\roblox-player\shell\open\command");
            return p?.GetValue("version")?.ToString() ?? "";
        }
        catch { return ""; }
    }

    // True system-wide version switch: isolates active build inside %LOCALAPPDATA%\Roblox\Versions & updates ALL Registry keys
    public (bool ok, string message, string activePath) SetActiveVersion(string hash, string source)
    {
        hash = hash.Trim();
        var srcInRoblox = Path.Combine(AppPaths.RobloxVersionsDir, hash);
        var srcInAether = Path.Combine(AppPaths.VersionsDir, hash);
        var sourcePath = File.Exists(Path.Combine(srcInRoblox, "RobloxPlayerBeta.exe")) ? srcInRoblox
            : File.Exists(Path.Combine(srcInAether, "RobloxPlayerBeta.exe")) ? srcInAether : "";

        if (string.IsNullOrEmpty(sourcePath))
            return (false, $"Версия {hash} не найдена на диске", "");

        // Stop any running Roblox client so folder swap cannot be blocked
        foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta"))
        {
            try { p.Kill(true); p.WaitForExit(2000); } catch { }
            finally { p.Dispose(); }
        }

        Directory.CreateDirectory(AppPaths.RobloxVersionsDir);
        Directory.CreateDirectory(AppPaths.VersionsDir);

        // 1. Archive every OTHER version-* folder out of %LOCALAPPDATA%\Roblox\Versions into AetherStrap\Versions
        foreach (var dir in Directory.GetDirectories(AppPaths.RobloxVersionsDir, "version-*"))
        {
            var name = Path.GetFileName(dir);
            if (name.Equals(hash, StringComparison.OrdinalIgnoreCase)) continue;
            var archiveDst = Path.Combine(AppPaths.VersionsDir, name);
            try
            {
                if (!Directory.Exists(archiveDst))
                    Directory.Move(dir, archiveDst);
                else
                    Directory.Delete(dir, true);
            }
            catch (Exception ex) { _log.Warn("Versions", $"Could not archive {name}: {ex.Message}"); }
        }

        // 2. Move selected version into %LOCALAPPDATA%\Roblox\Versions\<hash> so Roblox & external tools see ONLY this build
        var finalDir = Path.Combine(AppPaths.RobloxVersionsDir, hash);
        if (!sourcePath.Equals(finalDir, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                if (Directory.Exists(finalDir)) Directory.Delete(finalDir, true);
                Directory.Move(sourcePath, finalDir);
            }
            catch (Exception ex)
            {
                _log.Error("Versions", $"Failed to move {hash} to Roblox\\Versions: {ex.Message}");
                finalDir = sourcePath;
            }
        }

        // 3. Neutralize RobloxPlayerInstaller.exe inside active build to block silent forced rollback/update
        var installer = Path.Combine(finalDir, "RobloxPlayerInstaller.exe");
        var installerDis = installer + ".disabled";
        if (File.Exists(installer))
            try { if (File.Exists(installerDis)) File.Delete(installerDis); File.Move(installer, installerDis); } catch { }

        // 4. Sync ALL 3 Windows Registry keys so browser, roblox.com & third-party tools all see this exact version
        var exePath = Path.Combine(finalDir, "RobloxPlayerBeta.exe");
        SyncSystemRegistryToVersion(hash, exePath, installer);

        _sizeCache.Clear();
        _cfg.Config.Version.ActiveVersionHash = hash;
        _cfg.Config.Version.ActiveVersionSource = "roblox";
        _cfg.Config.Version.PinActiveVersion = true;
        _cfg.Save();

        _log.Ok("Versions", $"System Roblox switched -> {hash} ({finalDir})");
        return (true, $"Версия Roblox переключена на {hash}", finalDir);
    }

    private void SyncSystemRegistryToVersion(string hash, string exePath, string installerPath)
    {
        try
        {
            using var envKey = Registry.CurrentUser.CreateSubKey(@"Software\ROBLOX Corporation\Environments\roblox-player");
            envKey?.SetValue("", installerPath, RegistryValueKind.String);
            envKey?.SetValue("version", hash, RegistryValueKind.String);
            envKey?.SetValue("clientExe", exePath, RegistryValueKind.String);
        }
        catch (Exception ex) { _log.Warn("Registry", $"Environments sync: {ex.Message}"); }

        var launcherExe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "LumiLauncher.exe");
        foreach (var proto in new[] { "roblox-player", "roblox" })
        {
            try
            {
                using var rootKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{proto}");
                rootKey?.SetValue("", "URL:Lumi Launcher Roblox Protocol");
                rootKey?.SetValue("URL Protocol", "");
                using var iconKey = rootKey?.CreateSubKey("DefaultIcon");
                iconKey?.SetValue("", $"\"{launcherExe}\",0");
                using var cmdKey = rootKey?.CreateSubKey(@"shell\open\command");
                cmdKey?.SetValue("version", hash, RegistryValueKind.String);
                cmdKey?.SetValue("", $"\"{launcherExe}\" --protocol \"%1\"", RegistryValueKind.String);
            }
            catch (Exception ex) { _log.Warn("Registry", $"{proto} sync: {ex.Message}"); }
        }
    }

    // Merge installed local versions with 970+ downloadable remote history
    public async Task<object> GetCombinedCatalogAsync(bool forceRefresh = false)
    {
        var installed = GetInstalledVersions();
        var remote = await _api.FetchAllVersionsAsync(_cfg.Config.Version.CdnMirror, forceRefresh);

        var installedByHash = installed
            .GroupBy(v => v.Hash, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var merged = new List<RobloxVersionInfo>();
        foreach (var rv in remote)
        {
            var copy = new RobloxVersionInfo
            {
                Hash = rv.Hash, FileVersion = rv.FileVersion, Date = rv.Date,
                Timestamp = rv.Timestamp, Tag = rv.Tag, Source = rv.Source
            };
            if (installedByHash.TryGetValue(rv.Hash, out var loc))
            {
                copy.IsInstalled = true;
                copy.InstallPath = loc.InstallPath;
                copy.SizeBytes = loc.SizeBytes;
                if (string.IsNullOrEmpty(copy.FileVersion)) copy.FileVersion = loc.FileVersion;
            }
            merged.Add(copy);
        }

        // Include any local versions not present in remote feed and keep strict descending order
        var remoteSet = new HashSet<string>(remote.Select(r => r.Hash), StringComparer.OrdinalIgnoreCase);
        foreach (var loc in installed)
            if (!remoteSet.Contains(loc.Hash))
                merged.Add(loc);

        merged = merged
            .OrderByDescending(v => ParseVerRank(v.FileVersion))
            .ThenByDescending(v => v.Timestamp)
            .ToList();

        return new
        {
            activeHash = _cfg.Config.Version.ActiveVersionHash,
            activeSource = _cfg.Config.Version.ActiveVersionSource,
            activePath = GetActiveVersionDir(),
            systemRegisteredHash = GetSystemRegisteredVersion(),
            partialDownloads = GetPartialDownloads(),
            installed,
            catalog = merged
        };
    }

    public List<object> GetPartialDownloads()
    {
        var list = new List<object>();
        if (!Directory.Exists(AppPaths.CacheDir)) return list;
        foreach (var d in Directory.GetDirectories(AppPaths.CacheDir, "dl_version-*"))
        {
            var hash = Path.GetFileName(d)[3..];
            long bytes = 0;
            try { bytes = Directory.EnumerateFiles(d).Where(f => !f.EndsWith(".tmp")).Sum(f => new FileInfo(f).Length); } catch { }
            if (bytes > 0) list.Add(new { hash, cachedBytes = bytes });
        }
        return list;
    }

    public void ClearPartialDownload(string hash)
    {
        var dir = Path.Combine(AppPaths.CacheDir, $"dl_{hash}");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
    }

    private static long ParseVerRank(string? fv)
    {
        if (string.IsNullOrWhiteSpace(fv)) return 0;
        var parts = fv.Split('.');
        long rank = 0;
        for (int i = 0; i < Math.Min(4, parts.Length); i++)
        {
            long.TryParse(parts[i], out var n);
            rank = rank * 10000000L + Math.Clamp(n, 0, 9999999);
        }
        for (int i = parts.Length; i < 4; i++) rank *= 10000000L;
        return rank;
    }

    public void CancelDownload() => _dlCts?.Cancel();

    // High-speed Multi-Part Range Downloader with 100% atomic disk Resume across exits
    public async Task<(bool ok, string message, string path)> DownloadVersionAsync(string hash, bool activateAfter = true)
    {
        if (_isDownloading) return (false, "Уже идёт загрузка другой версии", "");
        hash = hash.Trim();
        if (!hash.StartsWith("version-", StringComparison.OrdinalIgnoreCase))
            hash = "version-" + hash;

        _isDownloading = true;
        _dlCts = new CancellationTokenSource();
        var ct = _dlCts.Token;

        var targetDir = Path.Combine(AppPaths.VersionsDir, hash);
        var tempDir = Path.Combine(AppPaths.CacheDir, $"dl_{hash}");
        bool completedSuccessfully = false;

        try
        {
            EmitProgress(hash, "manifest", 1, 0, 0, 0, "Выбор быстрейшего зеркала CDN...", true);
            var (mirror, manifestText) = await FetchManifestAndFastestMirrorAsync(hash, ct);
            var pkgs = ParseManifest(manifestText);
            if (pkgs.Count == 0) return (false, "Пустой манифест пакетов", "");

            Directory.CreateDirectory(tempDir);
            Directory.CreateDirectory(targetDir);

            // Clean stale unfinished .tmp files from crashed sessions (keep completed .zip & .cNNN chunks!)
            foreach (var tmp in Directory.EnumerateFiles(tempDir, "*.tmp"))
                try { File.Delete(tmp); } catch { }

            long totalBytes = pkgs.Sum(p => p.PackedSize);
            long doneBytes = 0;
            long sessionNetBytes = 0;
            long lastEmitTick = 0;
            long speedWindowTick = Environment.TickCount64;
            long speedWindowBytes = 0;
            double liveSpeedBps = 0;

            void AddProgress(long delta, bool fromNet, string label, bool force = false)
            {
                var cur = Interlocked.Add(ref doneBytes, delta);
                if (fromNet)
                {
                    Interlocked.Add(ref sessionNetBytes, delta);
                    Interlocked.Add(ref speedWindowBytes, delta);
                }
                var now = Environment.TickCount64;
                if (!force && now - Volatile.Read(ref lastEmitTick) < 120) return;
                Interlocked.Exchange(ref lastEmitTick, now);

                var dt = now - Volatile.Read(ref speedWindowTick);
                if (dt >= 500)
                {
                    var sb = Interlocked.Exchange(ref speedWindowBytes, 0);
                    liveSpeedBps = sb * 1000.0 / Math.Max(1, dt);
                    Interlocked.Exchange(ref speedWindowTick, now);
                }

                var pct = totalBytes > 0 ? Math.Min(86, (int)(cur * 86 / totalBytes)) : 40;
                EmitProgress(hash, "downloading", pct, cur, totalBytes, liveSpeedBps, label, true);
            }

            // Build work queue: split big packages (>= 4 MB) into 4 MB resumable Range chunks!
            const long ChunkSize = 4 * 1024 * 1024;
            var chunkJobs = new List<Func<Task>>();
            var reassembleList = new List<(PkgInfo pkg, int chunkCount)>();
            var readyZips = new ConcurrentBag<(PkgInfo pkg, string zipPath)>();
            long resumedBytes = 0;
            int donePkgs = 0;

            foreach (var pkg in pkgs)
            {
                var finalZip = Path.Combine(tempDir, pkg.Name);
                if (File.Exists(finalZip) && new FileInfo(finalZip).Length == pkg.PackedSize)
                {
                    resumedBytes += pkg.PackedSize;
                    donePkgs++;
                    readyZips.Add((pkg, finalZip));
                    continue;
                }

                if (pkg.PackedSize >= ChunkSize)
                {
                    int parts = (int)((pkg.PackedSize + ChunkSize - 1) / ChunkSize);
                    reassembleList.Add((pkg, parts));
                    for (int i = 0; i < parts; i++)
                    {
                        long start = i * ChunkSize;
                        long end = Math.Min(pkg.PackedSize - 1, start + ChunkSize - 1);
                        long expectedLen = end - start + 1;
                        string partPath = Path.Combine(tempDir, $"{pkg.Name}.c{i:D3}");

                        if (File.Exists(partPath) && new FileInfo(partPath).Length == expectedLen)
                        {
                            resumedBytes += expectedLen;
                            continue;
                        }

                        var pLocal = pkg; var sLocal = start; var eLocal = end; var pathLocal = partPath;
                        chunkJobs.Add(() => DownloadRangeChunkAsync(mirror, hash, pLocal, sLocal, eLocal, pathLocal,
                            n => AddProgress(n, true, $"{mirror.Replace("https://", "")} · {pLocal.Name} ({donePkgs}/{pkgs.Count})"), ct));
                    }
                }
                else
                {
                    var pLocal = pkg;
                    chunkJobs.Add(async () =>
                    {
                        await DownloadSmallZipAsync(mirror, hash, pLocal, finalZip,
                            n => AddProgress(n, true, $"{mirror.Replace("https://", "")} · {pLocal.Name} ({donePkgs}/{pkgs.Count})"), ct);
                        Interlocked.Increment(ref donePkgs);
                        readyZips.Add((pLocal, finalZip));
                    });
                }
            }

            if (resumedBytes > 0)
            {
                AddProgress(resumedBytes, false, $"Докачка: уже загружено {resumedBytes / 1048576.0:F1} МБ", true);
                _log.Ok("Downloader", $"Resumed {hash}: skipped {resumedBytes / 1048576.0:F1} MB already cached");
            }

            _log.Info("Downloader", $"Downloading {hash} via {mirror} ({chunkJobs.Count} tasks, {(totalBytes - resumedBytes) / 1048576.0:F1} MB left)");

            var maxConc = Math.Clamp(_cfg.Config.Version.DownloadThreads, 4, 16);
            using var sem = new SemaphoreSlim(maxConc);
            var running = chunkJobs.Select(async job =>
            {
                await sem.WaitAsync(ct);
                try { await job(); }
                finally { sem.Release(); }
            }).ToList();
            await Task.WhenAll(running);

            // Reassemble chunked big archives locally (pure SSD sequential write ~0.2s)
            foreach (var (pkg, parts) in reassembleList)
            {
                ct.ThrowIfCancellationRequested();
                var finalZip = Path.Combine(tempDir, pkg.Name);
                var tmpZip = finalZip + ".tmp";
                EmitProgress(hash, "assembling", 88, totalBytes, totalBytes, 0, $"Сборка {pkg.Name}...", true);
                await using (var outFs = new FileStream(tmpZip, FileMode.Create, FileAccess.Write, FileShare.None, 262144, useAsync: true))
                {
                    for (int i = 0; i < parts; i++)
                    {
                        var partPath = Path.Combine(tempDir, $"{pkg.Name}.c{i:D3}");
                        await using var inFs = new FileStream(partPath, FileMode.Open, FileAccess.Read, FileShare.Read, 262144, useAsync: true);
                        await inFs.CopyToAsync(outFs, 262144, ct);
                    }
                }
                File.Move(tmpZip, finalZip, true);
                for (int i = 0; i < parts; i++)
                    try { File.Delete(Path.Combine(tempDir, $"{pkg.Name}.c{i:D3}")); } catch { }
                readyZips.Add((pkg, finalZip));
            }

            // Parallel extraction (4 threads) into target directory
            var extracted = 0;
            var totalPkgs = readyZips.Count;
            await Parallel.ForEachAsync(readyZips, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, async (item, token) =>
            {
                var relSub = PackageMap.TryGetValue(item.pkg.Name, out var mapped) ? mapped : "";
                var outSub = string.IsNullOrEmpty(relSub) ? targetDir : Path.Combine(targetDir, relSub);
                Directory.CreateDirectory(outSub);
                await Task.Run(() => ExtractZipSafe(item.zipPath, outSub), token);
                var exNow = Interlocked.Increment(ref extracted);
                var pct = 89 + (int)(exNow * 10.0 / Math.Max(1, totalPkgs));
                EmitProgress(hash, "extracting", pct, totalBytes, totalBytes, 0, $"Распаковка ({exNow}/{totalPkgs}): {item.pkg.Name}", true);
            });

            // Write AppSettings.xml
            File.WriteAllText(Path.Combine(targetDir, "AppSettings.xml"),
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Settings>\n\t<ContentFolder>content</ContentFolder>\n\t<BaseUrl>http://www.roblox.com</BaseUrl>\n</Settings>\n");

            if (!File.Exists(Path.Combine(targetDir, "RobloxPlayerBeta.exe")))
                return (false, "RobloxPlayerBeta.exe отсутствует после распаковки", "");

            completedSuccessfully = true;
            if (activateAfter) SetActiveVersion(hash, "aether");

            EmitProgress(hash, "done", 100, totalBytes, totalBytes, 0, $"Версия {hash} установлена!", true);
            _log.Ok("Downloader", $"Installed {hash} -> {targetDir}");
            return (true, $"Установлена версия {hash}", targetDir);
        }
        catch (OperationCanceledException)
        {
            EmitProgress(hash, "cancelled", 0, 0, 0, 0, "Пауза — скачанные файлы сохранены для докачки", true);
            _log.Warn("Downloader", $"Paused download for {hash} (partial files kept for resume)");
            return (false, "Загрузка приостановлена (файлы сохранены для докачки)", "");
        }
        catch (Exception ex)
        {
            EmitProgress(hash, "error", 0, 0, 0, 0, ex.Message, true);
            _log.Error("Downloader", $"Download failed for {hash}: {ex.Message}");
            return (false, ex.Message, "");
        }
        finally
        {
            // Keep partial cache on cancel/exit/error so resume works 100%! Delete only after complete install.
            if (completedSuccessfully)
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            _isDownloading = false;
            _dlCts?.Dispose();
            _dlCts = null;
        }
    }

    private async Task DownloadRangeChunkAsync(string mirror, string hash, PkgInfo pkg, long start, long end, string destPath, Action<long> onBytes, CancellationToken ct)
    {
        var url = $"{mirror}/{hash}-{pkg.Name}";
        var tmp = destPath + ".tmp";
        var expected = end - start + 1;
        for (int attempt = 1; attempt <= 4; attempt++)
        {
            long written = 0;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Range = new RangeHeaderValue(start, end);
                using var resp = await _api.DownloadHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                resp.EnsureSuccessStatusCode();

                await using var src = await resp.Content.ReadAsStreamAsync(ct);
                await using (var dst = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 131072, useAsync: true))
                {
                    var buf = new byte[131072];
                    int read;
                    while ((read = await src.ReadAsync(buf, ct)) > 0)
                    {
                        await dst.WriteAsync(buf.AsMemory(0, read), ct);
                        written += read;
                        onBytes(read);
                    }
                }
                if (new FileInfo(tmp).Length == expected)
                {
                    File.Move(tmp, destPath, true);
                    return;
                }
                throw new IOException($"Incomplete chunk {written}/{expected}");
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                if (written > 0) onBytes(-written);
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                if (attempt == 4) throw;
                await Task.Delay(350 * attempt, ct);
            }
        }
    }

    private async Task DownloadSmallZipAsync(string mirror, string hash, PkgInfo pkg, string destPath, Action<long> onBytes, CancellationToken ct)
    {
        var url = $"{mirror}/{hash}-{pkg.Name}";
        var tmp = destPath + ".tmp";
        for (int attempt = 1; attempt <= 4; attempt++)
        {
            long written = 0;
            try
            {
                using var resp = await _api.DownloadHttp.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                resp.EnsureSuccessStatusCode();
                await using var src = await resp.Content.ReadAsStreamAsync(ct);
                await using (var dst = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 131072, useAsync: true))
                {
                    var buf = new byte[131072];
                    int read;
                    while ((read = await src.ReadAsync(buf, ct)) > 0)
                    {
                        await dst.WriteAsync(buf.AsMemory(0, read), ct);
                        written += read;
                        onBytes(read);
                    }
                }
                File.Move(tmp, destPath, true);
                return;
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                if (written > 0) onBytes(-written);
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                if (attempt == 4) throw;
                await Task.Delay(350 * attempt, ct);
            }
        }
    }

    // Race CDN mirrors on a 64KB Range probe to always pick the fastest working mirror automatically
    private async Task<(string mirror, string manifest)> FetchManifestAndFastestMirrorAsync(string hash, CancellationToken ct)
    {
        var pref = _cfg.Config.Version.CdnMirror.TrimEnd('/');
        var candidates = new[] { "https://setup-ak.rbxcdn.com", pref, "https://setup.rbxcdn.com" }
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Race mirrors for manifest + latency
        var probeTasks = candidates.Select(async m =>
        {
            var sw = Stopwatch.StartNew();
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(5000);
                var txt = await _api.RawHttp.GetStringAsync($"{m}/{hash}-rbxPkgManifest.txt", cts.Token);
                if (!txt.Contains(".zip", StringComparison.OrdinalIgnoreCase)) return (ok: false, ms: 99999L, m, txt: "");
                // Quick 32KB range probe to measure actual throughput
                using var req = new HttpRequestMessage(HttpMethod.Get, $"{m}/{hash}-RobloxApp.zip");
                req.Headers.Range = new RangeHeaderValue(0, 32767);
                using var resp = await _api.DownloadHttp.SendAsync(req, HttpCompletionOption.ResponseContentRead, cts.Token);
                if (!resp.IsSuccessStatusCode) return (ok: false, ms: 99999L, m, txt: "");
                sw.Stop();
                return (ok: true, ms: sw.ElapsedMilliseconds, m, txt);
            }
            catch { return (ok: false, ms: 99999L, m, txt: ""); }
        }).ToList();

        var results = await Task.WhenAll(probeTasks);
        var winner = results.Where(r => r.ok).OrderBy(r => r.ms).FirstOrDefault();
        if (winner.ok)
        {
            _log.Ok("CDN", $"Auto-selected fastest mirror: {winner.m} ({winner.ms}ms)");
            return (winner.m, winner.txt);
        }
        throw new Exception($"Манифест недоступен для {hash} ни на одном зеркале CDN");
    }

    private sealed record PkgInfo(string Name, string Md5, long PackedSize);

    private static List<PkgInfo> ParseManifest(string text)
    {
        var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var list = new List<PkgInfo>();
        for (var i = 1; i + 3 < lines.Length; i += 4)
        {
            var name = lines[i].Trim();
            if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
            var md5 = lines[i + 1].Trim();
            long.TryParse(lines[i + 2].Trim(), out var packed);
            if (!PackageMap.ContainsKey(name)) continue;
            list.Add(new PkgInfo(name, md5, packed));
        }
        return list;
    }

    private static void ExtractZipSafe(string zipPath, string destDir)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            var cleanRel = entry.FullName.Replace('/', '\\').TrimStart('\\');
            var destPath = Path.Combine(destDir, cleanRel);
            var parent = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            entry.ExtractToFile(destPath, overwrite: true);
        }
    }

    public (bool ok, string msg) DeleteInstalledVersion(string hash, string source)
    {
        var root = source == "aether" ? AppPaths.VersionsDir : AppPaths.RobloxVersionsDir;
        var dir = Path.Combine(root, hash);
        if (!Directory.Exists(dir)) return (false, "Folder not found");
        try
        {
            Directory.Delete(dir, true);
            if (_cfg.Config.Version.ActiveVersionHash.Equals(hash, StringComparison.OrdinalIgnoreCase))
            {
                _cfg.Config.Version.ActiveVersionHash = "";
                AutoSelectIfNeeded();
            }
            _log.Ok("Versions", $"Deleted {hash} ({source})");
            return (true, $"Deleted {hash}");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    // Remove every installed version-* from both Roblox\Versions and AetherStrap\Versions
    public (bool ok, int removedCount, string message) DeleteAllInstalledVersions()
    {
        foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta"))
        {
            try { p.Kill(true); p.WaitForExit(1500); } catch { }
            finally { p.Dispose(); }
        }

        int removed = 0;
        foreach (var root in new[] { AppPaths.RobloxVersionsDir, AppPaths.VersionsDir })
        {
            if (!Directory.Exists(root)) continue;
            foreach (var dir in Directory.GetDirectories(root, "version-*"))
            {
                try { Directory.Delete(dir, true); removed++; }
                catch (Exception ex) { _log.Warn("Versions", $"Delete skipped {dir}: {ex.Message}"); }
            }
        }
        _sizeCache.Clear();
        _cfg.Config.Version.ActiveVersionHash = "";
        _cfg.Save();
        _log.Ok("Versions", $"Removed all installed Roblox versions ({removed})");
        return (true, removed, $"Удалено версий: {removed}");
    }

    public object VerifyVersionIntegrity(string versionDir)
    {
        if (string.IsNullOrEmpty(versionDir) || !Directory.Exists(versionDir))
            return new { ok = false, missing = new[] { "Version directory missing" }, fileCount = 0 };

        string[] required = { "RobloxPlayerBeta.exe", "AppSettings.xml", @"content\fonts\families", @"content\sounds", @"content\textures" };
        var missing = required.Where(r => !File.Exists(Path.Combine(versionDir, r)) && !Directory.Exists(Path.Combine(versionDir, r))).ToList();
        var count = Directory.EnumerateFiles(versionDir, "*", SearchOption.AllDirectories).Count();
        return new { ok = missing.Count == 0, missing, fileCount = count, path = versionDir };
    }

    public bool IsInstallerBlocked(string versionDir)
    {
        if (string.IsNullOrEmpty(versionDir)) return false;
        return File.Exists(Path.Combine(versionDir, "RobloxPlayerInstaller.exe.disabled")) && !File.Exists(Path.Combine(versionDir, "RobloxPlayerInstaller.exe"));
    }

    public (bool ok, bool blocked) ToggleInstallerBlock(string versionDir, bool block)
    {
        if (string.IsNullOrEmpty(versionDir) || !Directory.Exists(versionDir)) return (false, false);
        var orig = Path.Combine(versionDir, "RobloxPlayerInstaller.exe");
        var dis = orig + ".disabled";
        try
        {
            if (block && File.Exists(orig)) { if (File.Exists(dis)) File.Delete(dis); File.Move(orig, dis); }
            else if (!block && File.Exists(dis)) { if (File.Exists(orig)) File.Delete(orig); File.Move(dis, orig); }
            var nowBlocked = IsInstallerBlocked(versionDir);
            _log.Ok("Versions", nowBlocked ? "Auto-update installer blocked" : "Auto-update installer re-enabled");
            return (true, nowBlocked);
        }
        catch { return (false, IsInstallerBlocked(versionDir)); }
    }

    // One-click repair of AppSettings.xml, corrupt FFlags JSON & Windows Registry sync
    public object RepairActiveVersion()
    {
        var dir = GetActiveVersionDir();
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            return new { ok = false, actions = new[] { "Активная версия не найдена" } };

        var actions = new List<string>();
        var appSet = Path.Combine(dir, "AppSettings.xml");
        if (!File.Exists(appSet))
        {
            File.WriteAllText(appSet, "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Settings>\n\t<ContentFolder>content</ContentFolder>\n\t<BaseUrl>http://www.roblox.com</BaseUrl>\n</Settings>\n");
            actions.Add("Восстановлен AppSettings.xml");
        }

        var ffFile = Path.Combine(dir, @"ClientSettings\ClientAppSettings.json");
        if (File.Exists(ffFile))
        {
            try { System.Text.Json.JsonDocument.Parse(File.ReadAllText(ffFile)); }
            catch { File.Delete(ffFile); actions.Add("Удалён повреждённый ClientAppSettings.json"); }
        }

        var hash = Path.GetFileName(dir);
        SyncSystemRegistryToVersion(hash, Path.Combine(dir, "RobloxPlayerBeta.exe"), Path.Combine(dir, "RobloxPlayerInstaller.exe"));
        actions.Add($"Реестр синхронизирован с {hash}");

        _log.Ok("Repair", string.Join("; ", actions));
        return new { ok = true, actions };
    }

    private void EmitProgress(string hash, string stage, int percent, long bytesDone, long bytesTotal, double bytesPerSec, string message, bool _ = false)
    {
        OnDownloadProgress?.Invoke(new
        {
            hash, stage, percent, bytesDone, bytesTotal,
            speedMbps = Math.Round(bytesPerSec / 1048576.0, 2),
            message
        });
    }
}
