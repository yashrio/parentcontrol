using System.Diagnostics;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace SysMonitorPct;

/// <summary>
/// 守护服务要保护的文件都在哪里。生产环境是真实的共享目录（见 <see cref="Default"/>）；
/// 测试里换成临时目录，这样真实的守护逻辑可以在不碰真实文件的情况下跑。
/// </summary>
public sealed class GuardPaths
{
    /// <summary>被保护的程序（parentcontrol.exe）</summary>
    public required string TargetExePath { get; init; }

    /// <summary>守护服务自己留的一份备份，程序文件丢失或被破坏时用它恢复</summary>
    public required string BackupPath { get; init; }

    /// <summary>“有已下载、等待安装的更新”的标记文件</summary>
    public required string PendingUpdateFlagPath { get; init; }

    /// <summary>生产环境的路径</summary>
    public static GuardPaths Default(string targetExePath, string targetExeName)
    {
        var dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "ParentControl");

        return new GuardPaths
        {
            TargetExePath = targetExePath,
            BackupPath = Path.Combine(dataDirectory, "Backup", targetExeName),
            PendingUpdateFlagPath = Path.Combine(dataDirectory, "Updates", "update.pending"),
        };
    }
}

/// <summary>
/// 一个程序文件的“身份”：版本，以及它是哪个程序。
/// </summary>
public readonly record struct BuildIdentity(Version Version, string Product);

/// <summary>
/// 监控服务 - 监控ParentControl程序文件和进程状态
///
/// 关于自动更新的约定。更新器安装新版本时也要给运行中的程序文件改名，这和“程序文件被人改名、删除”
/// 在文件事件上分不开，所以这里这样区分：
/// 1. 有更新标记（update.pending）期间不动程序文件：这是更新器在换文件。
/// 2. 没有更新标记时，只在程序文件丢失、或者它不是正规的客户端程序（读不出版本、和备份不是同一个程序、
///    版本比备份低）时才用备份恢复。它是正规的、不低于备份版本的客户端程序就保留，并把备份更新成它，
///    这样以后恢复时不会把很旧的版本恢复回来。
/// 3. 文件事件来了不立刻下结论，等一会儿再检查；看起来不对要连续两次才恢复，免得撞上文件写到一半。
/// </summary>
public class MonitorService : IDisposable
{
    private readonly ILogger<MonitorService> _logger;
    private readonly string _targetExePath;
    private readonly string _targetExeName = "parentcontrol.exe";
    private readonly string _backupPath;
    private readonly string _pendingUpdateFlagPath;
    private readonly FileSystemWatcher? _fileWatcher;
    private readonly Action<ProcessStartInfo> _startProcess;
    private readonly Action<string, string> _runtimeLog;

    private DateTime _lastRestoreTime = DateTime.MinValue;
    private DateTime _lastBackupSyncTime = DateTime.MinValue;
    private DateTime _lastProcessCheckTime = DateTime.MinValue;
    private bool _pendingUpdateStartNoticeLogged;
    private int _untrustedLooks;
    private readonly object _recoveryLock = new();
    private CancellationTokenSource? _recoveryCheck;
    private Task _recoveryTask = Task.CompletedTask;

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

    /// <summary>
    /// 看到程序文件被改动后，等多久再检查它（秒）。更新器换文件只要一瞬间，等一会儿就不会撞上换到一半。
    /// </summary>
    public double RecoveryDelaySeconds { get; set; } = 3;

    public MonitorService(ILogger<MonitorService> logger)
        : this(logger, DefaultPaths(), startProcess: null, runtimeLog: null)
    {
    }

    /// <summary>
    /// 路径、启动进程和写运行日志的方式都可以从外面传入（测试用）；不传就用生产环境的行为。
    /// </summary>
    internal MonitorService(
        ILogger<MonitorService> logger,
        GuardPaths paths,
        Action<ProcessStartInfo>? startProcess,
        Action<string, string>? runtimeLog)
    {
        _logger = logger;
        _targetExePath = paths.TargetExePath;
        _backupPath = paths.BackupPath;
        _pendingUpdateFlagPath = paths.PendingUpdateFlagPath;
        _startProcess = startProcess ?? (startInfo => Process.Start(startInfo));
        _runtimeLog = runtimeLog ?? (RuntimeLog.Write);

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

    private static GuardPaths DefaultPaths()
    {
        var targetExePath = FindTargetExecutable();
        return GuardPaths.Default(targetExePath, Path.GetFileName(targetExePath));
    }

    private void OnFileDeleted(object sender, FileSystemEventArgs e)
    {
        _logger.LogWarning("检测到文件被删除: {Path}", e.FullPath);
        ScheduleRecoveryCheck();
    }

    private void OnFileChanged(object sender, FileSystemEventArgs e)
    {
        _logger.LogInformation("检测到文件变更: {Path}", e.FullPath);
        ScheduleRecoveryCheck();
    }

    private void OnFileRenamed(object sender, RenamedEventArgs e)
    {
        _logger.LogWarning("检测到文件被重命名: {OldName} -> {NewName}", e.OldFullPath, e.FullPath);
        if (e.OldFullPath.Equals(_targetExePath, StringComparison.OrdinalIgnoreCase) ||
            e.FullPath.Equals(_targetExePath, StringComparison.OrdinalIgnoreCase))
        {
            ScheduleRecoveryCheck();
        }
    }

    /// <summary>
    /// 程序文件刚被改动。不立刻下结论：等一会儿（期间又有改动就重新计时）再去检查它。
    /// </summary>
    private void ScheduleRecoveryCheck()
    {
        lock (_recoveryLock)
        {
            _recoveryCheck?.Cancel();
            _recoveryCheck?.Dispose();
            _recoveryCheck = new CancellationTokenSource();
            _recoveryTask = RecoverAfterDelayAsync(_recoveryCheck.Token);
        }
    }

    private async Task RecoverAfterDelayAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(0, RecoveryDelaySeconds)), token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            RecoverTargetIfNeeded();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "检查程序文件失败");
        }
    }

    /// <summary>最近一次排定的检查（测试等它做完）。</summary>
    internal Task RecoveryCheckTask
    {
        get
        {
            lock (_recoveryLock)
            {
                return _recoveryTask;
            }
        }
    }

    /// <summary>
    /// 看一眼程序文件，必要时恢复。见类开头的约定。
    /// </summary>
    internal void RecoverTargetIfNeeded()
    {
        if (IsUpdateInProgress())
        {
            _logger.LogInformation("更新进行中，不动程序文件");
            _untrustedLooks = 0;
            return;
        }

        if (!File.Exists(_targetExePath))
        {
            _logger.LogWarning("目标文件不存在: {Path}", _targetExePath);
            _untrustedLooks = 0;
            RestoreAndStart();
            return;
        }

        if (!IsTargetTrusted(out var reason))
        {
            // 刚换上的文件可能还在写：连续两次看起来都不对才恢复
            _untrustedLooks++;
            if (_untrustedLooks < 2)
            {
                _logger.LogInformation("程序文件看起来不对（{Reason}），稍后再看一次", reason);
                ScheduleRecoveryCheck();
                return;
            }

            _untrustedLooks = 0;
            _logger.LogWarning("程序文件不是正规的客户端程序（{Reason}），用备份恢复", reason);
            RestoreAndStart();
            return;
        }

        _untrustedLooks = 0;
        KeepBackupInSync();
    }

    /// <summary>
    /// 程序文件是不是正规的、不低于备份版本的客户端程序。
    /// </summary>
    private bool IsTargetTrusted(out string reason)
    {
        reason = string.Empty;
        var installed = ReadBuildIdentity(_targetExePath);
        if (installed is null)
        {
            reason = "读不出版本信息";
            return false;
        }

        // 没有备份，或备份自己都读不出版本：没有可比的，也没有可恢复的，认了
        if (!File.Exists(_backupPath))
        {
            return true;
        }

        var backup = ReadBuildIdentity(_backupPath);
        if (backup is null)
        {
            return true;
        }

        if (!string.Equals(installed.Value.Product, backup.Value.Product, StringComparison.OrdinalIgnoreCase))
        {
            reason = "和备份不是同一个程序";
            return false;
        }

        if (installed.Value.Version < backup.Value.Version)
        {
            reason = $"版本 {installed.Value.Version} 比备份的 {backup.Value.Version} 低";
            return false;
        }

        return true;
    }

    /// <summary>
    /// 读一个程序文件的身份。读不出（不是带版本信息的程序、文件损坏）返回 null。
    /// </summary>
    protected virtual BuildIdentity? ReadBuildIdentity(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var info = FileVersionInfo.GetVersionInfo(path);
            // 文件版本优先；没有就用产品版本（形如 "1.0.35+提交号"）
            if (!TryReadVersion(info.FileVersion, out var version) &&
                !TryReadVersion(info.ProductVersion, out version))
            {
                return null;
            }

            return new BuildIdentity(version, $"{info.InternalName}|{info.OriginalFilename}");
        }
        catch
        {
            return null;
        }
    }

    private static bool TryReadVersion(string? text, out Version version)
    {
        version = new Version(0, 0);
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        // 形如 "1.0.35.0"、"1.0.35+提交号"、"10.0.26100.9949 (WinBuild.160101.0800)"：取开头的一段
        var head = text.Trim().Split(' ', '+')[0];
        return Version.TryParse(head, out version);
    }

    /// <summary>
    /// 备份要跟上已经装好的版本：否则以后恢复时会把很旧的版本恢复回来。
    /// </summary>
    private void KeepBackupInSync()
    {
        try
        {
            if (!File.Exists(_targetExePath))
            {
                return;
            }

            if (File.Exists(_backupPath))
            {
                var installed = new FileInfo(_targetExePath);
                var backup = new FileInfo(_backupPath);
                if (installed.Length == backup.Length && installed.LastWriteTimeUtc == backup.LastWriteTimeUtc)
                {
                    return;
                }
            }

            if (_lastBackupSyncTime != DateTime.MinValue &&
                (DateTime.Now - _lastBackupSyncTime).TotalSeconds < MinRestoreIntervalSeconds)
            {
                return;
            }

            _lastBackupSyncTime = DateTime.Now;
            CreateBackup();
            _runtimeLog("session-agent", "Backup updated to the installed version");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "更新备份失败");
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
                _runtimeLog(
                    "session-agent",
                    "Pending update found; starting ParentControl so its startup updater can apply it");
                _pendingUpdateStartNoticeLogged = true;
            }

            if (RemoveFlagIfAlreadyInstalled())
            {
                // 新版本已经在磁盘上，只是标记还没被清掉：按“没有更新”继续往下检查
                updateInProgress = false;
            }
            else if (!File.Exists(_targetExePath))
            {
                // A valid pending update must be applied by ParentControl at startup.
                // Do not restore the backup while the updater may be replacing files.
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

        KeepBackupInSync();
    }

    /// <summary>
    /// 标记指向的版本已经装在磁盘上（新版本装好后、它自己清掉标记之前的那一小段时间）：
    /// 替它把标记和更新包清掉。清掉了返回 true。
    /// </summary>
    private bool RemoveFlagIfAlreadyInstalled()
    {
        try
        {
            if (!File.Exists(_targetExePath) || !File.Exists(_pendingUpdateFlagPath))
            {
                return false;
            }

            var pending = ReadPendingUpdate();
            if (pending is null || pending.Value.Version is null)
            {
                return false;
            }

            var installed = ReadBuildIdentity(_targetExePath);
            if (installed is null || installed.Value.Version < pending.Value.Version)
            {
                return false;
            }

            DeletePendingUpdateFlag($"version {pending.Value.Version} is already installed");
            if (File.Exists(pending.Value.PackagePath))
            {
                File.Delete(pending.Value.PackagePath);
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "检查已安装版本时出错");
            return false;
        }
    }

    /// <summary>
    /// 检查是否有更新正在进行（通过共享目录的标记文件判断）
    /// </summary>
    private bool IsUpdateInProgress()
    {
        try
        {
            if (!File.Exists(_pendingUpdateFlagPath))
            {
                return false;
            }

            // Never inspect or delete a flag that may still be in the middle of a write.
            if (IsPendingUpdateFresh())
            {
                return true;
            }

            var pending = ReadPendingUpdate();
            if (pending is null)
            {
                DeletePendingUpdateFlag("updateFilePath is missing");
                return false;
            }

            if (!File.Exists(pending.Value.PackagePath))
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

    /// <summary>
    /// 读标记文件：等着的版本（读不出时为 null）和更新包的位置。没有更新包位置返回 null。
    /// </summary>
    private (Version? Version, string PackagePath)? ReadPendingUpdate()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(_pendingUpdateFlagPath));
        if (!document.RootElement.TryGetProperty("updateFilePath", out var pathProperty))
        {
            return null;
        }

        var packagePath = pathProperty.GetString();
        if (string.IsNullOrWhiteSpace(packagePath))
        {
            return null;
        }

        var versionText = document.RootElement.TryGetProperty("version", out var versionProperty)
            ? versionProperty.GetString()
            : null;

        return (TryReadVersion(versionText, out var version) ? version : null, packagePath);
    }

    private bool IsPendingUpdateFresh()
    {
        try
        {
            return File.Exists(_pendingUpdateFlagPath) &&
                   DateTime.Now - File.GetLastWriteTime(_pendingUpdateFlagPath) < TimeSpan.FromSeconds(10);
        }
        catch
        {
            return false;
        }
    }

    private bool IsPendingUpdateStuck()
    {
        try
        {
            return File.Exists(_pendingUpdateFlagPath) &&
                   DateTime.Now - File.GetLastWriteTime(_pendingUpdateFlagPath) > TimeSpan.FromMinutes(2);
        }
        catch
        {
            return true;
        }
    }

    private void DeletePendingUpdateFlag(string reason)
    {
        try
        {
            if (File.Exists(_pendingUpdateFlagPath))
            {
                File.Delete(_pendingUpdateFlagPath);
            }
            _runtimeLog("session-agent", $"Removed pending update flag: {reason}");
        }
        catch (Exception ex)
        {
            _runtimeLog("session-agent", $"Failed to remove pending update flag: {ex.Message}");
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

            _startProcess(startInfo);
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
        lock (_recoveryLock)
        {
            _recoveryCheck?.Cancel();
            _recoveryCheck?.Dispose();
            _recoveryCheck = null;
        }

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
