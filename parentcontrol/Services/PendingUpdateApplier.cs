using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace parentcontrol.Services;

public enum PendingUpdateApplyResult
{
    /// <summary>没有待安装的更新</summary>
    NoPendingUpdate,
    /// <summary>标记文件损坏或更新包不完整，已丢弃</summary>
    InvalidPendingUpdate,
    /// <summary>更新包的版本不比当前新，说明早已装好</summary>
    AlreadyApplied,
    /// <summary>已替换成新版本并启动了它</summary>
    Applied,
    /// <summary>替换失败，更新包保留到下次启动再试</summary>
    Failed
}

/// <summary>
/// 在程序刚启动、还没有开始工作之前，把自己替换成已下载好的新版本。
/// 只在启动阶段调用：替换完成后由调用方结束当前进程，由新版本接着运行。
/// </summary>
public sealed class PendingUpdateApplier
{
    private readonly string _flagFilePath;
    private readonly Func<string?> _currentExecutablePathProvider;
    private readonly Action<ProcessStartInfo> _startProcess;
    private readonly Action<string> _deleteFileLater;
    private readonly Action<string> _log;
    private readonly Func<Version> _currentVersion;

    public PendingUpdateApplier(
        string? flagFilePath = null,
        Func<string?>? currentExecutablePathProvider = null,
        Action<ProcessStartInfo>? startProcess = null,
        Action<string>? deleteFileLater = null,
        Action<string>? log = null,
        Func<Version>? currentVersion = null)
    {
        _flagFilePath = flagFilePath ?? UpdateService.UpdateFlagFilePath;
        _currentExecutablePathProvider = currentExecutablePathProvider
            ?? (() => Process.GetCurrentProcess().MainModule?.FileName);
        _startProcess = startProcess ?? (startInfo => Process.Start(startInfo));
        _deleteFileLater = deleteFileLater ?? (path => DeleteFileLater(path));
        _log = log ?? (_ => { });
        _currentVersion = currentVersion ?? (() => UpdateService.CurrentVersion);
    }

    public PendingUpdateApplyResult TryApply(out string detail)
    {
        detail = string.Empty;
        try
        {
            if (!File.Exists(_flagFilePath))
            {
                return PendingUpdateApplyResult.NoPendingUpdate;
            }

            var pending = UpdateService.ReadPendingUpdate(_flagFilePath);
            if (pending is null)
            {
                detail = "待安装更新的标记文件无效";
                TryDeleteFile(_flagFilePath);
                _log($"未安装更新：{detail}");
                return PendingUpdateApplyResult.InvalidPendingUpdate;
            }

            // 版本不比当前新：说明早已装好，或者是不该装的包。绝不降级。
            var runningVersion = _currentVersion();
            if (Version.TryParse(pending.Version, out var targetVersion) &&
                targetVersion <= runningVersion)
            {
                // 更新器装好新版本后故意把标记和更新包留到这里：新版本第一次启动时走到这一步，
                // 由它自己清掉。在它清掉之前标记一直在，守护服务看到标记就知道“正在更新”，不会去动文件。
                detail = targetVersion == runningVersion
                    ? $"版本 {pending.Version} 已经装好，清理更新标记和更新包"
                    : $"目标版本 {pending.Version} 不比当前的 {runningVersion.ToString(3)} 新";
                DiscardPendingUpdate(pending);
                _log(detail);
                return PendingUpdateApplyResult.AlreadyApplied;
            }

            if (!IsUpdateFileIntact(pending, out detail))
            {
                DiscardPendingUpdate(pending);
                _log($"未安装更新：{detail}");
                return PendingUpdateApplyResult.InvalidPendingUpdate;
            }

            var currentExePath = _currentExecutablePathProvider();
            if (string.IsNullOrEmpty(currentExePath) || !File.Exists(currentExePath))
            {
                detail = "无法确定当前程序的位置";
                _log($"未安装更新：{detail}");
                return PendingUpdateApplyResult.Failed;
            }

            var currentExeDir = Path.GetDirectoryName(currentExePath) ?? string.Empty;
            var currentExeName = Path.GetFileName(currentExePath);
            var backupPath = Path.Combine(currentExeDir, $"{currentExeName}.old");
            var stagedPath = Path.Combine(currentExeDir, $"{currentExeName}.new");
            var updateFileSize = new FileInfo(pending.FilePath).Length;

            try
            {
                // 清理上次更新可能留下的中间文件
                TryDeleteFile(backupPath);
                TryDeleteFile(stagedPath);

                // 先在目标目录生成完整的新文件，避免复制中断留下半成品
                File.Copy(pending.FilePath, stagedPath, true);
                EnsureFileSize(stagedPath, updateFileSize);

                // 运行中的 exe 不能删除，但可以重命名
                File.Move(currentExePath, backupPath);

                // 只有已经确认完整的新文件才能占用正式文件名
                File.Move(stagedPath, currentExePath);
                EnsureFileSize(currentExePath, updateFileSize);
            }
            catch (Exception ex)
            {
                detail = ex.Message;
                Rollback(currentExePath, backupPath, stagedPath);
                // 更新包和标记文件都保留，下次启动再试
                _log($"未安装更新（下次启动再试）：{detail}");
                return PendingUpdateApplyResult.Failed;
            }

            // 更新标记和更新包都不在这里删：守护服务（SysMonitorPct）靠这个标记分辨“正在更新”和
            // “程序文件被人改名/删除”。之前在这里就删掉，守护服务收到文件改名的通知时标记已经不在，
            // 就当成破坏，用它备份的旧版本把刚装好的新版本盖回去，再把旧版本启动起来。
            // 现在留给新版本在它自己启动时清掉（上面“版本已经装好”那一步）。
            _startProcess(new ProcessStartInfo
            {
                FileName = currentExePath,
                UseShellExecute = true,
                WorkingDirectory = currentExeDir
            });

            // 旧文件正在被当前进程使用，等进程结束后再删除
            _deleteFileLater(backupPath);

            detail = $"已升级到 {pending.Version}";
            _log(detail);
            return PendingUpdateApplyResult.Applied;
        }
        catch (Exception ex)
        {
            detail = ex.Message;
            _log($"未安装更新：{detail}");
            return PendingUpdateApplyResult.Failed;
        }
    }

    /// <summary>
    /// 更新包是否完整：文件存在、大小一致、哈希一致。
    /// </summary>
    private static bool IsUpdateFileIntact(PendingUpdateInfo pending, out string problem)
    {
        problem = string.Empty;
        if (!File.Exists(pending.FilePath))
        {
            problem = "更新包文件已经不存在";
            return false;
        }

        var length = new FileInfo(pending.FilePath).Length;
        if (length <= 0)
        {
            problem = "更新包是空文件";
            return false;
        }

        if (pending.FileSize > 0 && pending.FileSize != length)
        {
            problem = $"更新包大小不符（应为 {pending.FileSize}，实际 {length}）";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(pending.FileHash))
        {
            var actualHash = UpdateService.ComputeSha256(pending.FilePath);
            if (!string.Equals(actualHash, pending.FileHash.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                problem = "更新包校验值不符";
                return false;
            }
        }

        return true;
    }

    private void DiscardPendingUpdate(PendingUpdateInfo pending)
    {
        TryDeleteFile(_flagFilePath);
        TryDeleteFile(pending.FilePath);
    }

    /// <summary>
    /// 替换中途失败时恢复原样：正式文件不在就用备份顶回去，并清掉半成品。
    /// </summary>
    private static void Rollback(string currentExePath, string backupPath, string stagedPath)
    {
        if (!File.Exists(currentExePath) && File.Exists(backupPath))
        {
            TryFileAction(() => File.Move(backupPath, currentExePath));
        }

        if (File.Exists(stagedPath))
        {
            TryFileAction(() => File.Delete(stagedPath));
        }
    }

    private static void EnsureFileSize(string path, long expectedSize)
    {
        var actualSize = new FileInfo(path).Length;
        if (actualSize != expectedSize)
        {
            throw new IOException($"文件大小不匹配: 期望 {expectedSize}, 实际 {actualSize}");
        }
    }

    private static void TryDeleteFile(string path)
    {
        if (File.Exists(path))
        {
            TryFileAction(() => File.Delete(path));
        }
    }

    private static void TryFileAction(Action action)
    {
        try
        {
            action();
        }
        catch
        {
            // 清理失败不影响主流程
        }
    }

    /// <summary>
    /// 用 cmd 延迟删除：等当前进程退出、文件不再被占用之后再删。
    /// </summary>
    public static void DeleteFileLater(string path, int delaySeconds = 3)
    {
        try
        {
            // 用系统目录里的 timeout。按名称查找时，PATH 里其它软件的同名程序
            // （例如 Git 自带的 timeout）会抢先匹配，导致后面的删除不执行。
            var systemTimeout = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System), "timeout.exe");
            var waitCommand = File.Exists(systemTimeout)
                ? $"\"{systemTimeout}\" /t {delaySeconds} /nobreak"
                : $"timeout /t {delaySeconds} /nobreak";

            // 整条命令外面再包一层引号：cmd 会去掉最外层的两个引号，里面的写法保持原样
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/C \"{waitCommand} >nul && del \"{path}\" /F /Q\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        catch
        {
        }
    }
}
