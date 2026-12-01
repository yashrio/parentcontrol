using System.Diagnostics;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace SysMonitorPct;

/// <summary>
/// 监控服务 - 监控ParentControl程序文件和进程状态
/// </summary>
public class MonitorService
{
    private readonly ILogger<MonitorService> _logger;
    private readonly string _targetExePath;
    private readonly string _targetExeName = "parentcontrol.exe";
    private readonly string _backupPath;
    private readonly FileSystemWatcher? _fileWatcher;
    
    private DateTime _lastRestoreTime = DateTime.MinValue;
    private DateTime _lastProcessCheckTime = DateTime.MinValue;
    private bool _pendingUpdateStartNoticeLogged;
    
    /// <summary>
    /// 监控间隔（秒）
    /// </summary>
    public int MonitorIntervalSeconds { get; set; } = 3;
    
    /// <summary>
    /// 最小恢复间隔（秒）- 防止频繁恢复
    /// </summary>
    public int MinRestoreIntervalSeconds { get; set; } = 5;
    
    /// <summary>
    /// 进程检查间隔（秒）
    /// </summary>
    public int ProcessCheckIntervalSeconds { get; set; } = 3;

    public MonitorService(ILogger<MonitorService> logger)
    {
        _logger = logger;
        
        _targetExePath = FindTargetExecutable();
        
        // 备份目录
        var backupDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "ParentControl",
            "Backup"
        );
        _backupPath = Path.Combine(backupDir, _targetExeName);
        
        // 初始化文件监控器
        try
        {
            var watchDir = Path.GetDirectoryName(_targetExePath);
            if (!string.IsNullOrEmpty(watchDir) && Directory.Exists(watchDir))
            {
                _fileWatcher = new FileSystemWatcher(watchDir)
                {
                    Filter = _targetExeName,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite,
                    IncludeSubdirectories = false
                };
                _fileWatcher.Deleted += OnFileDeleted;
                _fileWatcher.Changed += OnFileChanged;
                _fileWatcher.Renamed += OnFileRenamed;
                _fileWatcher.EnableRaisingEvents = true;
                
                _logger.LogInformation("文件监控已启动: {Path}", _targetExePath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "初始化文件监控失败");
        }
        
        // 确保备份目录存在并创建备份
        EnsureBackupExists();
    }

    private void OnFileDeleted(object sender, FileSystemEventArgs e)
    {
        _logger.LogWarning("检测到文件被删除: {Path}", e.FullPath);
        if (IsUpdateInProgress())
        {
            _logger.LogInformation("检测到更新进行中，跳过恢复");
            return;
        }
        RestoreAndStart();
    }

    private void OnFileChanged(object sender, FileSystemEventArgs e)
    {
        _logger.LogInformation("检测到文件变更: {Path}", e.FullPath);
        // 更新进行中时，延迟更新备份到新版本（不恢复旧版本）
        var delay = IsUpdateInProgress() ? 5000 : 1000;
        Task.Delay(delay).ContinueWith(_ =>
        {
            if (IsUpdateInProgress())
            {
                _logger.LogInformation("更新仍在进行中，延迟更新备份");
                return;
            }
            CreateBackup();
        });
    }

    private void OnFileRenamed(object sender, RenamedEventArgs e)
    {
        _logger.LogWarning("检测到文件被重命名: {OldName} -> {NewName}", e.OldFullPath, e.FullPath);
        if (e.OldFullPath.Equals(_targetExePath, StringComparison.OrdinalIgnoreCase))
        {
            if (IsUpdateInProgress())
            {
                _logger.LogInformation("检测到更新进行中，跳过恢复");
                return;
            }
            RestoreAndStart();
        }
    }

    /// <summary>
    /// 执行监控检查
    /// </summary>
    public void PerformCheck()
    {
        var updateInProgress = IsUpdateInProgress();
        if (updateInProgress && IsPendingUpdateFresh())
        {
            // The flag may still be being written by the downloader; do not race it.
            return;
        }

        if (updateInProgress)
        {
            if (!_pendingUpdateStartNoticeLogged)
            {
                RuntimeLog.Write(
                    "session-agent",
                    "Pending update found; starting ParentControl so its startup updater can apply it");
                _pendingUpdateStartNoticeLogged = true;
            }

            // A valid pending update must be applied by ParentControl at startup.
            // Do not restore the backup while the updater may be replacing files.
            if (!File.Exists(_targetExePath))
            {
                if (!IsPendingUpdateStuck())
                {
                    return;
                }

                DeletePendingUpdateFlag("update is stuck and target executable is missing");
            }
            else
            {
                CheckAndStartProcess();
                return;
            }
        }

        // 检查文件是否存在
        if (!File.Exists(_targetExePath))
        {
            _logger.LogWarning("目标文件不存在: {Path}", _targetExePath);
            RestoreAndStart();
            return;
        }

        // 定期检查进程状态
        if ((DateTime.Now - _lastProcessCheckTime).TotalSeconds >= ProcessCheckIntervalSeconds)
        {
            _lastProcessCheckTime = DateTime.Now;
            CheckAndStartProcess();
        }
    }

    /// <summary>
    /// 检查是否有更新正在进行（通过共享目录的标记文件判断）
    /// </summary>
    private bool IsUpdateInProgress()
    {
        try
        {
            if (!File.Exists(PendingUpdateFilePath))
            {
                return false;
            }

            // Never inspect or delete a flag that may still be in the middle of a write.
            if (IsPendingUpdateFresh())
            {
                return true;
            }

            var json = File.ReadAllText(PendingUpdateFilePath);
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("updateFilePath", out var pathProperty))
            {
                DeletePendingUpdateFlag("updateFilePath is missing");
                return false;
            }

            var updateFilePath = pathProperty.GetString();
            if (string.IsNullOrWhiteSpace(updateFilePath) || !File.Exists(updateFilePath))
            {
                DeletePendingUpdateFlag("update file is missing");
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            DeletePendingUpdateFlag($"flag is invalid: {ex.Message}");
            return false;
        }
    }

    private static string PendingUpdateFilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "ParentControl",
        "Updates",
        "update.pending");

    private static bool IsPendingUpdateFresh()
    {
        try
        {
            return File.Exists(PendingUpdateFilePath) &&
                   DateTime.Now - File.GetLastWriteTime(PendingUpdateFilePath) < TimeSpan.FromSeconds(10);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsPendingUpdateStuck()
    {
        try
        {
            return File.Exists(PendingUpdateFilePath) &&
                   DateTime.Now - File.GetLastWriteTime(PendingUpdateFilePath) > TimeSpan.FromMinutes(2);
        }
        catch
        {
            return true;
        }
    }

    private static void DeletePendingUpdateFlag(string reason)
    {
        try
        {
            if (File.Exists(PendingUpdateFilePath))
            {
                File.Delete(PendingUpdateFilePath);
            }
            RuntimeLog.Write("session-agent", $"Removed pending update flag: {reason}");
        }
        catch (Exception ex)
        {
            RuntimeLog.Write("session-agent", $"Failed to remove pending update flag: {ex.Message}");
        }
    }

    private void CheckAndStartProcess()
    {
        try
        {
            // A session agent only owns the parentcontrol process in its own session.
            var currentSessionId = Process.GetCurrentProcess().SessionId;
            var processes = Process.GetProcessesByName("parentcontrol")
                .Where(process => process.SessionId == currentSessionId)
                .ToArray();
            if (processes.Length == 0)
            {
                _logger.LogInformation("ParentControl 进程未运行，尝试启动...");
                StartTargetProcess();
            }
            else
            {
                foreach (var p in processes)
                {
                    p.Dispose();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "检查进程状态失败");
        }
    }

    private void RestoreAndStart()
    {
        // 检查是否在最小恢复间隔内
        if ((DateTime.Now - _lastRestoreTime).TotalSeconds < MinRestoreIntervalSeconds)
        {
            _logger.LogDebug("恢复操作过于频繁，跳过");
            return;
        }
        
        _lastRestoreTime = DateTime.Now;
        
        try
        {
            // 恢复文件
            RestoreFile();
            
            // 启动进程
            StartTargetProcess();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "恢复并启动失败");
        }
    }

    private void RestoreFile()
    {
        if (!File.Exists(_backupPath))
        {
            _logger.LogError("备份文件不存在: {BackupPath}", _backupPath);
            return;
        }
        
        var targetDir = Path.GetDirectoryName(_targetExePath);
        if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
        {
            Directory.CreateDirectory(targetDir);
        }
        
        File.Copy(_backupPath, _targetExePath, overwrite: true);
        _logger.LogInformation("文件已从备份恢复: {Path}", _targetExePath);
    }

    private void StartTargetProcess()
    {
        if (!File.Exists(_targetExePath))
        {
            _logger.LogError("无法启动，目标文件不存在: {Path}", _targetExePath);
            return;
        }
        
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = _targetExePath,
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Normal
            };
            
            Process.Start(startInfo);
            _logger.LogInformation("已启动 ParentControl 进程");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "启动进程失败");
        }
    }

    private void EnsureBackupExists()
    {
        try
        {
            var backupDir = Path.GetDirectoryName(_backupPath);
            if (!string.IsNullOrEmpty(backupDir) && !Directory.Exists(backupDir))
            {
                Directory.CreateDirectory(backupDir);
            }
            
            if (File.Exists(_targetExePath))
            {
                CreateBackup();
            }
            else if (!File.Exists(_backupPath))
            {
                _logger.LogWarning("目标文件和备份文件都不存在");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "确保备份存在时出错");
        }
    }

    private void CreateBackup()
    {
        try
        {
            if (!File.Exists(_targetExePath))
            {
                return;
            }
            
            var backupDir = Path.GetDirectoryName(_backupPath);
            if (!string.IsNullOrEmpty(backupDir) && !Directory.Exists(backupDir))
            {
                Directory.CreateDirectory(backupDir);
            }
            
            File.Copy(_targetExePath, _backupPath, overwrite: true);
            _logger.LogInformation("已创建备份: {BackupPath}", _backupPath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "创建备份失败");
        }
    }

    public void Dispose()
    {
        _fileWatcher?.Dispose();
    }

    private static string FindTargetExecutable()
    {
        var searchDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        var candidates = new List<string>();

        // The normal publish layout is publish\parentcontrol\parentcontrol.exe.
        candidates.Add(Path.Combine(searchDirectory.FullName, "parentcontrol", "parentcontrol.exe"));

        // Also support SysMonitorPct and parentcontrol installed as sibling directories.
        for (var directory = searchDirectory; directory is not null; directory = directory.Parent)
        {
            candidates.Add(Path.Combine(directory.FullName, "parentcontrol", "parentcontrol.exe"));

            if (directory.Parent is not null)
            {
                candidates.Add(Path.Combine(directory.Parent.FullName, "parentcontrol", "parentcontrol.exe"));
            }
        }

        return candidates.FirstOrDefault(File.Exists)
            ?? candidates[0];
    }
}
