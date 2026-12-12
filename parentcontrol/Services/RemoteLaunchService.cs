using System.ComponentModel;
using System.Diagnostics;

namespace parentcontrol.Services;

public sealed record RemoteLaunchResult(bool Success, string Message);

/// <summary>
/// 按应用 Id 启动开始菜单里的快捷方式。效果等同于在本机点开始菜单里的那一项，
/// 电脑锁屏时同样会在该用户的登录会话里启动，解锁后可见。
/// </summary>
public sealed class RemoteLaunchService
{
    /// <summary>
    /// 启动调用最多等待这么久。需要管理员权限的程序会停在系统确认框上，直到有人在电脑前处理。
    /// </summary>
    public static readonly TimeSpan DefaultStartTimeout = TimeSpan.FromSeconds(5);

    private readonly InstalledAppCatalog _catalog;
    private readonly Action<ProcessStartInfo> _start;
    private readonly Func<bool> _isSessionLocked;
    private readonly Action<string> _log;
    private readonly TimeSpan _startTimeout;

    public RemoteLaunchService(
        InstalledAppCatalog catalog,
        Action<ProcessStartInfo> start,
        Func<bool>? isSessionLocked = null,
        Action<string>? log = null,
        TimeSpan? startTimeout = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _start = start ?? throw new ArgumentNullException(nameof(start));
        _isSessionLocked = isSessionLocked ?? (() => false);
        _log = log ?? (_ => { });
        _startTimeout = startTimeout ?? DefaultStartTimeout;
    }

    public RemoteLaunchResult Launch(string? appId)
    {
        var entry = _catalog.Find(appId);
        if (entry is null)
        {
            return new RemoteLaunchResult(false, "找不到这个应用，它可能已经被卸载");
        }

        // Id 只能对应本机开始菜单目录里的快捷方式，任何路径都不接受自网络。
        if (!_catalog.IsShortcutPathAllowed(entry.ShortcutPath))
        {
            _log($"拒绝启动不在开始菜单目录内的快捷方式：{entry.Name}");
            return new RemoteLaunchResult(false, $"无法启动“{entry.Name}”：它不在开始菜单里");
        }

        if (!File.Exists(entry.ShortcutPath))
        {
            return new RemoteLaunchResult(false, $"“{entry.Name}”的快捷方式已经不存在，可能已被卸载");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = entry.ShortcutPath,
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(entry.ShortcutPath) ?? string.Empty
        };

        Exception? failure = null;
        var worker = new Thread(() =>
        {
            try
            {
                _start(startInfo);
            }
            catch (Exception ex)
            {
                // 线程里的异常必须在这里接住，否则会结束整个进程。
                failure = ex;
            }
        })
        {
            IsBackground = true,
            Name = "ParentControl.RemoteLaunch"
        };

        // 通过外壳打开快捷方式，放在 STA 线程上执行。
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();

        if (!worker.Join(_startTimeout))
        {
            return new RemoteLaunchResult(
                true,
                $"已发起启动“{entry.Name}”，可能需要在电脑上确认权限提示{GetLockHint()}");
        }

        if (failure is not null)
        {
            var reason = failure is Win32Exception win32Error
                ? $"{win32Error.Message}（错误码 {win32Error.NativeErrorCode}）"
                : failure.Message;
            _log($"启动应用失败：{entry.Name}，{reason}");
            return new RemoteLaunchResult(false, $"启动“{entry.Name}”失败：{reason}");
        }

        _log($"已启动应用：{entry.Name}");
        return new RemoteLaunchResult(true, $"已启动“{entry.Name}”{GetLockHint()}");
    }

    private string GetLockHint() =>
        _isSessionLocked() ? "。电脑当前处于锁屏状态，解锁后可见" : string.Empty;
}
