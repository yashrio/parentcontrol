using System.Net;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using parentcontrol.Models;

namespace parentcontrol.Services;

/// <summary>
/// 更新服务 - 处理版本检查、下载和应用更新
/// </summary>
public class UpdateService
{
    private readonly ILogger<UpdateService>? _logger;
    private readonly HttpClient _httpClient;
    private string _updateServerUrl = string.Empty;
    private string _downloadedFilePath = string.Empty;
    private string _backupFilePath = string.Empty;

    /// <summary>
    /// 共享更新目录路径（parentcontrol 和 SysMonitorPct 都可以访问）
    /// </summary>
    public static readonly string SharedUpdateDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "ParentControl",
        "Updates"
    );

    /// <summary>
    /// 新版本标记文件路径
    /// </summary>
    public static readonly string UpdateFlagFilePath = Path.Combine(SharedUpdateDirectory, "update.pending");

    /// <summary>
    /// 当前应用程序版本
    /// </summary>
    public static Version CurrentVersion =>
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);

    /// <summary>
    /// 当前版本字符串
    /// </summary>
    public static string CurrentVersionString => CurrentVersion.ToString(3);

    /// <summary>
    /// 是否有已下载的更新包
    /// </summary>
    public bool HasDownloadedUpdate => !string.IsNullOrEmpty(_downloadedFilePath) && File.Exists(_downloadedFilePath);

    /// <summary>
    /// 检查是否有待安装的更新（由 SysMonitorPct 使用）
    /// </summary>
    public static bool HasPendingUpdate()
    {
        return File.Exists(UpdateFlagFilePath);
    }

    /// <summary>
    /// 获取待更新文件路径
    /// </summary>
    public static string? GetPendingUpdateFilePath()
    {
        if (!File.Exists(UpdateFlagFilePath))
            return null;

        try
        {
            var json = File.ReadAllText(UpdateFlagFilePath);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("updateFilePath", out var pathProp))
            {
                var path = pathProp.GetString();
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    return path;
            }
        }
        catch { }

        return null;
    }

    public UpdateService(ILogger<UpdateService>? logger = null)
    {
        _logger = logger;

        // 创建 HttpClientHandler，禁用自动解压缩
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.None
        };

        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromMinutes(10)
        };

        // 确保共享更新目录存在
        EnsureSharedUpdateDirectory();
    }

    /// <summary>
    /// 确保共享更新目录存在
    /// </summary>
    private static void EnsureSharedUpdateDirectory()
    {
        try
        {
            if (!Directory.Exists(SharedUpdateDirectory))
            {
                Directory.CreateDirectory(SharedUpdateDirectory);
            }
        }
        catch (Exception ex)
        {
            // 记录到系统事件日志
            System.Diagnostics.Debug.WriteLine($"Failed to create update directory: {ex.Message}");
        }
    }

    /// <summary>
    /// 设置更新服务器地址
    /// </summary>
    public void SetServerUrl(string url)
    {
        _updateServerUrl = url.TrimEnd('/', '\\');
    }

    /// <summary>
    /// 检查是否需要检查更新（基于间隔时间）
    /// </summary>
    public bool ShouldCheckUpdate(DateTime? lastCheck, int intervalMinutes)
    {
        if (lastCheck == null)
        {
            return true;
        }

        return DateTime.Now - lastCheck.Value >= TimeSpan.FromMinutes(intervalMinutes);
    }

    /// <summary>
    /// 异步检查更新
    /// </summary>
    public async Task<VersionInfo?> CheckForUpdateAsync()
    {
        if (string.IsNullOrEmpty(_updateServerUrl))
        {
            throw new InvalidOperationException("Update server URL not set");
        }

        try
        {
            _logger?.LogInformation("Checking for updates from {Url}", _updateServerUrl);

            var versionUrl = $"{_updateServerUrl}/api/update/version";
            var response = await _httpClient.GetAsync(versionUrl);

            if (!response.IsSuccessStatusCode)
            {
                _logger?.LogWarning("Failed to check for updates: HTTP {StatusCode}", response.StatusCode);
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<JsonElement>(json);

            if (result.TryGetProperty("success", out var successProp) &&
                successProp.GetBoolean() &&
                result.TryGetProperty("data", out var dataProp))
            {
                var versionInfo = JsonSerializer.Deserialize<VersionInfo>(dataProp.GetRawText(), new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (versionInfo == null)
                {
                    _logger?.LogWarning("Failed to parse version info");
                    return null;
                }

                // 检查版本是否需要更新
                if (!IsUpdateAvailable(versionInfo.Version))
                {
                    _logger?.LogInformation("No update available. Current: {Current}, Latest: {Latest}",
                        CurrentVersionString, versionInfo.Version);
                    return null;
                }

                // 检查最低兼容版本
                if (!string.IsNullOrEmpty(versionInfo.MinimumVersion) &&
                    !IsVersionCompatible(versionInfo.MinimumVersion))
                {
                    _logger?.LogWarning("Current version {Current} is below minimum required version {Minimum}",
                        CurrentVersionString, versionInfo.MinimumVersion);
                    versionInfo.IsMandatory = true;
                }

                _logger?.LogInformation("Update available: {Version}", versionInfo.Version);
                return versionInfo;
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error checking for updates");
            return null;
        }
    }

    /// <summary>
    /// 下载更新包
    /// </summary>
    public async Task<bool> DownloadUpdateAsync(VersionInfo versionInfo, IProgress<double>? progress = null)
    {
        try
        {
            _logger?.LogInformation("Downloading update {Version}", versionInfo.Version);

            // 清理之前的下载
            CleanupPreviousDownload();

            // 创建临时目录
            var tempDir = Path.Combine(Path.GetTempPath(), "ParentControl", "Updates");
            Directory.CreateDirectory(tempDir);

            // 下载文件名
            var fileName = $"ParentControl-{versionInfo.Version}.exe";
            _downloadedFilePath = Path.Combine(tempDir, fileName);

            var downloadUrl = $"{_updateServerUrl}/api/update/download";

            // 禁用自动解压缩，确保获取原始文件大小
            using var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
            request.Headers.Add("Accept-Encoding", "identity"); // 请求不压缩

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode)
            {
                _logger?.LogError("Failed to download update: HTTP {StatusCode}", response.StatusCode);
                return false;
            }

            _logger?.LogDebug("Content-Length: {ContentLength}, FileSize: {FileSize}",
                response.Content.Headers.ContentLength, versionInfo.FileSize);

            var totalBytes = response.Content.Headers.ContentLength ?? versionInfo.FileSize;
            var downloadedBytes = 0L;

            using var contentStream = await response.Content.ReadAsStreamAsync();
            using var fileStream = new FileStream(_downloadedFilePath, FileMode.Create, FileAccess.Write, FileShare.None);

            var buffer = new byte[8192];
            int bytesRead;

            while ((bytesRead = await contentStream.ReadAsync(buffer.AsMemory(0, buffer.Length))) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
                downloadedBytes += bytesRead;

                if (totalBytes > 0)
                {
                    progress?.Report((double)downloadedBytes / totalBytes);
                }
            }

            // 确保所有数据写入磁盘
            await fileStream.FlushAsync();
            fileStream.Close();

            // 验证下载完整性
            var actualSize = new FileInfo(_downloadedFilePath).Length;
            _logger?.LogInformation("Download complete. Expected: {Expected}, Actual: {Actual}",
                versionInfo.FileSize, actualSize);

            if (versionInfo.FileSize > 0 && actualSize != versionInfo.FileSize)
            {
                _logger?.LogError("Downloaded file size mismatch. Expected: {Expected}, Actual: {Actual}",
                    versionInfo.FileSize, actualSize);
                CleanupPreviousDownload();
                return false;
            }

            _logger?.LogInformation("Update downloaded successfully to {Path}", _downloadedFilePath);
            return true;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error downloading update");
            CleanupPreviousDownload();
            return false;
        }
    }

    /// <summary>
    /// 静默下载更新到共享目录（供 SysMonitorPct 后续安装）
    /// </summary>
    /// <param name="versionInfo">版本信息</param>
    /// <returns>下载成功返回文件路径，失败返回 null</returns>
    public async Task<string?> DownloadUpdateSilentAsync(VersionInfo versionInfo)
    {
        try
        {
            _logger?.LogInformation("Silent downloading update {Version} to shared directory", versionInfo.Version);

            // 确保共享目录存在
            EnsureSharedUpdateDirectory();

            // 清理之前的下载
            CleanupSharedUpdateDirectory();

            // 下载文件路径（共享目录）
            var fileName = $"ParentControl-{versionInfo.Version}.exe";
            var downloadPath = Path.Combine(SharedUpdateDirectory, fileName);
            var flagFilePath = Path.Combine(SharedUpdateDirectory, "update.pending");

            var downloadUrl = $"{_updateServerUrl}/api/update/download";

            // 禁用自动解压缩
            using var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
            request.Headers.Add("Accept-Encoding", "identity");

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode)
            {
                _logger?.LogError("Failed to download update: HTTP {StatusCode}", response.StatusCode);
                return null;
            }

            using var contentStream = await response.Content.ReadAsStreamAsync();
            using var fileStream = new FileStream(downloadPath, FileMode.Create, FileAccess.Write, FileShare.None);

            var buffer = new byte[8192];
            int bytesRead;

            while ((bytesRead = await contentStream.ReadAsync(buffer.AsMemory(0, buffer.Length))) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
            }

            // 确保所有数据写入磁盘
            await fileStream.FlushAsync();
            fileStream.Close();

            // 验证文件大小
            var actualSize = new FileInfo(downloadPath).Length;
            if (versionInfo.FileSize > 0 && actualSize != versionInfo.FileSize)
            {
                _logger?.LogError("Downloaded file size mismatch. Expected: {Expected}, Actual: {Actual}",
                    versionInfo.FileSize, actualSize);
                File.Delete(downloadPath);
                return null;
            }

            // 验证哈希
            if (!string.IsNullOrEmpty(versionInfo.FileHash))
            {
                using var sha256 = SHA256.Create();
                using var stream = File.OpenRead(downloadPath);
                var hash = await sha256.ComputeHashAsync(stream);
                var hashString = Convert.ToHexString(hash).ToLowerInvariant();

                if (hashString != versionInfo.FileHash.ToLowerInvariant())
                {
                    _logger?.LogError("Hash verification failed");
                    File.Delete(downloadPath);
                    return null;
                }
            }

            // 创建更新标记文件
            var flagData = new
            {
                version = versionInfo.Version,
                updateFilePath = downloadPath,
                targetExeName = "parentcontrol.exe",
                downloadTime = DateTime.Now,
                verified = true
            };

            var flagJson = JsonSerializer.Serialize(flagData, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(flagFilePath, flagJson);

            _logger?.LogInformation("Update silently downloaded and verified: {Path}", downloadPath);
            return downloadPath;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error during silent download");
            return null;
        }
    }

    /// <summary>
    /// 清理共享更新目录中的旧文件
    /// </summary>
    private static void CleanupSharedUpdateDirectory()
    {
        try
        {
            if (!Directory.Exists(SharedUpdateDirectory))
                return;

            // 删除所有 exe 文件和 pending 标记
            foreach (var file in Directory.GetFiles(SharedUpdateDirectory, "*.exe"))
            {
                try { File.Delete(file); } catch { }
            }

            var flagFile = Path.Combine(SharedUpdateDirectory, "update.pending");
            if (File.Exists(flagFile))
            {
                try { File.Delete(flagFile); } catch { }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to cleanup shared update directory: {ex.Message}");
        }
    }

    /// <summary>
    /// 验证下载文件的哈希
    /// </summary>
    public async Task<bool> VerifyDownloadAsync(VersionInfo versionInfo)
    {
        if (string.IsNullOrEmpty(_downloadedFilePath) || !File.Exists(_downloadedFilePath))
        {
            _logger?.LogError("No downloaded file to verify");
            return false;
        }

        if (string.IsNullOrEmpty(versionInfo.FileHash))
        {
            _logger?.LogWarning("No hash provided for verification, skipping");
            return true;
        }

        try
        {
            _logger?.LogInformation("Verifying download hash...");

            using var sha256 = SHA256.Create();
            using var stream = File.OpenRead(_downloadedFilePath);
            var hash = await sha256.ComputeHashAsync(stream);
            var hashString = Convert.ToHexString(hash).ToLowerInvariant();

            var expectedHash = versionInfo.FileHash.ToLowerInvariant();

            if (hashString == expectedHash)
            {
                _logger?.LogInformation("Hash verification passed");
                return true;
            }

            _logger?.LogError("Hash verification failed. Expected: {Expected}, Actual: {Actual}",
                expectedHash, hashString);
            return false;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error verifying download");
            return false;
        }
    }

    /// <summary>
    /// 应用更新 - 创建更新脚本并退出当前进程
    /// </summary>
    public bool ApplyUpdate()
    {
        if (!HasDownloadedUpdate)
        {
            _logger?.LogError("No update available to apply");
            return false;
        }

        try
        {
            _logger?.LogInformation("Applying update...");

            var currentExePath = Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(currentExePath))
            {
                _logger?.LogError("Could not determine current executable path");
                return false;
            }

            // 创建备份
            _backupFilePath = currentExePath + ".backup";
            File.Copy(currentExePath, _backupFilePath, true);

            // 生成更新脚本
            var scriptPath = GenerateUpdaterScript(currentExePath, _downloadedFilePath, _backupFilePath);

            // 启动更新脚本
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-ExecutionPolicy Bypass -File \"{scriptPath}\"",
                    WorkingDirectory = Path.GetDirectoryName(currentExePath),
                    UseShellExecute = true,
                    CreateNoWindow = true
                }
            };

            process.Start();

            _logger?.LogInformation("Updater started, exiting application...");
            return true;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error applying update");
            return false;
        }
    }

    /// <summary>
    /// 生成 PowerShell 更新脚本
    /// </summary>
    private string GenerateUpdaterScript(string currentExePath, string newExePath, string backupPath)
    {
        var scriptDir = Path.Combine(Path.GetTempPath(), "ParentControl", "Updates");
        Directory.CreateDirectory(scriptDir);

        var scriptPath = Path.Combine(scriptDir, "updater.ps1");
        var exeName = Path.GetFileName(currentExePath);
        var exeDir = Path.GetDirectoryName(currentExePath) ?? string.Empty;

        // Escape single quotes for PowerShell
        var currentExeEscaped = currentExePath.Replace("'", "''");
        var newExeEscaped = newExePath.Replace("'", "''");
        var backupExeEscaped = backupPath.Replace("'", "''");
        var exeDirEscaped = exeDir.Replace("'", "''");

        var scriptLines = new[]
        {
            "# ParentControl Auto-Updater Script",
            "$ErrorActionPreference = 'Stop'",
            "",
            $"$targetProcess = '{exeName}'",
            $"$currentExe = '{currentExeEscaped}'",
            $"$newExe = '{newExeEscaped}'",
            $"$backupExe = '{backupExeEscaped}'",
            $"$exeDir = '{exeDirEscaped}'",
            "",
            "Write-Host 'ParentControl Updater started'",
            "Write-Host 'Waiting for process to exit...'",
            "",
            "# Wait for original process to exit",
            "$maxWait = 30",
            "try {",
            "    $process = Get-Process -Name 'parentcontrol' -ErrorAction SilentlyContinue",
            "    if ($process) {",
            "        $process.WaitForExit($maxWait * 1000) | Out-Null",
            "    }",
            "} catch {}",
            "",
            "Start-Sleep -Seconds 2",
            "",
            "# Stop all related processes",
            "Get-Process | Where-Object { $_.ProcessName -like '*parentcontrol*' } | Stop-Process -Force -ErrorAction SilentlyContinue",
            "",
            "Start-Sleep -Seconds 1",
            "",
            "# Perform file replacement",
            "try {",
            "    Write-Host 'Replacing executable...'",
            "",
            "    if (Test-Path $currentExe) {",
            "        Remove-Item $currentExe -Force -ErrorAction Stop",
            "    }",
            "",
            "    Copy-Item $newExe $currentExe -Force -ErrorAction Stop",
            "",
            "    Write-Host 'Update applied successfully!'",
            "",
            "    # Start new version",
            "    Write-Host 'Starting new version...'",
            "    Start-Process $currentExe -WorkingDirectory $exeDir",
            "",
            "    # Cleanup temp files",
            "    Start-Sleep -Seconds 2",
            "    Remove-Item $backupExe -Force -ErrorAction SilentlyContinue",
            "    Remove-Item $newExe -Force -ErrorAction SilentlyContinue",
            "    Remove-Item $PSCommandPath -Force -ErrorAction SilentlyContinue",
            "",
            "} catch {",
            "    Write-Host \"Error during update: $_\"",
            "",
            "    # Try to restore from backup",
            "    if (Test-Path $backupExe) {",
            "        try {",
            "            Copy-Item $backupExe $currentExe -Force",
            "            Start-Process $currentExe -WorkingDirectory $exeDir",
            "            Write-Host 'Restored from backup'",
            "        } catch {",
            "            Write-Host \"Failed to restore backup: $_\"",
            "        }",
            "    }",
            "",
            "    # Keep script for error inspection",
            "    Read-Host 'Press Enter to exit'",
            "}"
        };

        var script = string.Join("\n", scriptLines);
        File.WriteAllText(scriptPath, script, Encoding.UTF8);
        return scriptPath;
    }

    /// <summary>
    /// 清理之前的下载文件
    /// </summary>
    private void CleanupPreviousDownload()
    {
        try
        {
            if (!string.IsNullOrEmpty(_downloadedFilePath) && File.Exists(_downloadedFilePath))
            {
                File.Delete(_downloadedFilePath);
            }

            var tempDir = Path.Combine(Path.GetTempPath(), "ParentControl", "Updates");
            if (Directory.Exists(tempDir))
            {
                foreach (var file in Directory.GetFiles(tempDir, "*.exe"))
                {
                    try { File.Delete(file); } catch { }
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Error cleaning up previous download");
        }
    }

    /// <summary>
    /// 比较版本号，检查是否有更新
    /// </summary>
    public static bool IsUpdateAvailable(string latestVersion)
    {
        if (!Version.TryParse(latestVersion, out var latest))
        {
            return false;
        }

        return latest > CurrentVersion;
    }

    /// <summary>
    /// 检查当前版本是否满足最低版本要求
    /// </summary>
    public static bool IsVersionCompatible(string minimumVersion)
    {
        if (!Version.TryParse(minimumVersion, out var minimum))
        {
            return true;
        }

        return CurrentVersion >= minimum;
    }

    /// <summary>
    /// 比较两个版本字符串
    /// </summary>
    public static int CompareVersions(string v1, string v2)
    {
        if (!Version.TryParse(v1, out var version1) || !Version.TryParse(v2, out var version2))
        {
            return string.Compare(v1, v2, StringComparison.OrdinalIgnoreCase);
        }

        return version1.CompareTo(version2);
    }

    /// <summary>
    /// 格式化文件大小
    /// </summary>
    public static string FormatFileSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }
}
