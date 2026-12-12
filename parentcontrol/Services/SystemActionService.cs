using System.Diagnostics;
using System.Runtime.InteropServices;

namespace parentcontrol.Services;

/// <summary>
/// 系统操作服务 - 锁屏、关机等
/// </summary>
public static class SystemActionService
{
    #region Windows API

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool LockWorkStation();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ExitWindowsEx(uint uFlags, uint dwReason);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int InitiateShutdown(
        string? lpMachineName, string? lpMessage,
        uint dwGracefulTimeout, uint dwForceTimeout,
        uint dwShutdownFlags);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(
        IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool LookupPrivilegeValue(
        string? lpSystemName, string lpName, ref long lpLuid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(
        IntPtr TokenHandle, bool DisableAllPrivileges,
        ref TOKEN_PRIVILEGES NewState, int BufferLength,
        IntPtr PreviousState, IntPtr ReturnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [System.Runtime.InteropServices.StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_PRIVILEGES
    {
        public uint PrivilegeCount;
        public long Luid;
        public uint Attributes;
    }

    private const uint EWX_SHUTDOWN = 0x00000001;
    private const uint EWX_FORCE = 0x00000004;
    private const uint EWX_POWEROFF = 0x00000008;

    private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
    private const uint TOKEN_QUERY = 0x0008;
    private const uint SE_PRIVILEGE_ENABLED = 0x00000002;
    private const string SE_SHUTDOWN_NAME = "SeShutdownPrivilege";

    private const uint SHUTDOWN_FORCE_OTHERS = 0x00000001;
    private const uint SHUTDOWN_FORCE_SELF = 0x00000002;
    private const uint SHUTDOWN_POWEROFF = 0x00000008;

    #endregion

    /// <summary>
    /// 锁定屏幕
    /// </summary>
    public static void LockScreen()
    {
        try
        {
            LockWorkStation();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"锁屏失败: {ex.Message}");
            // 备用方案：使用 rundll32
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "rundll32.exe",
                    Arguments = "user32.dll,LockWorkStation",
                    UseShellExecute = true
                });
            }
            catch (Exception ex2)
            {
                Debug.WriteLine($"备用锁屏失败: {ex2.Message}");
            }
        }
    }

    /// <summary>
    /// 发起一次强制关机请求 - 使用三层策略确保强制关闭
    /// </summary>
    /// <remarks>
    /// 返回值只表示 Windows 是否受理了请求，不代表电脑已经关闭。需要保证执行的关机必须通过
    /// <see cref="ShutdownEnforcementService"/> 发起，由它持续重试直到电脑真正关机。
    /// </remarks>
    public static ShutdownAttemptResult TryShutdown()
    {
        var exitWindowsError = EnableShutdownPrivilege();
        if (exitWindowsError == 0)
        {
            // 第一层：启用关机权限后使用 ExitWindowsEx
            try
            {
                if (ExitWindowsEx(EWX_SHUTDOWN | EWX_FORCE | EWX_POWEROFF, 0))
                {
                    return ShutdownAttemptResult.AcceptedBy("ExitWindowsEx");
                }

                exitWindowsError = Marshal.GetLastWin32Error();
                Debug.WriteLine($"ExitWindowsEx关机失败，错误码: {exitWindowsError}");
            }
            catch (Exception ex)
            {
                exitWindowsError = -1;
                Debug.WriteLine($"ExitWindowsEx关机失败: {ex.Message}");
            }
        }
        else
        {
            Debug.WriteLine($"启用关机权限失败，错误码: {exitWindowsError}");
        }

        // 第二层：使用 InitiateShutdown API（强制关闭所有应用）
        var initiateShutdownError = -1;
        try
        {
            initiateShutdownError = InitiateShutdown(null, null, 0, 0,
                SHUTDOWN_POWEROFF | SHUTDOWN_FORCE_OTHERS | SHUTDOWN_FORCE_SELF);
            if (initiateShutdownError == 0)
            {
                return ShutdownAttemptResult.AcceptedBy("InitiateShutdown");
            }

            Debug.WriteLine($"InitiateShutdown返回错误: {initiateShutdownError}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"InitiateShutdown关机失败: {ex.Message}");
        }

        // 第三层：使用 shutdown.exe 命令兜底
        int? shutdownExExitCode = null;
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "shutdown.exe",
                Arguments = "/s /t 0 /f",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (process != null && process.WaitForExit(3000))
            {
                shutdownExExitCode = process.ExitCode;
                if (shutdownExExitCode == 0)
                {
                    return ShutdownAttemptResult.AcceptedBy("shutdown.exe");
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"命令关机失败: {ex.Message}");
        }

        var detail = $"ExitWindowsEx={exitWindowsError}, InitiateShutdown={initiateShutdownError}, " +
                     $"shutdown.exe={shutdownExExitCode?.ToString() ?? "无结果"}";
        var errorCode = exitWindowsError != 0 ? exitWindowsError : shutdownExExitCode ?? initiateShutdownError;
        return ShutdownAttemptResult.Failed("shutdown.exe", errorCode, detail);
    }

    /// <summary>
    /// 启用关机权限。成功返回 0，失败返回 Win32 错误码。
    /// </summary>
    private static int EnableShutdownPrivilege()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            if (!OpenProcessToken(process.Handle, TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out var tokenHandle))
            {
                return Marshal.GetLastWin32Error();
            }

            try
            {
                var tp = new TOKEN_PRIVILEGES
                {
                    PrivilegeCount = 1,
                    Attributes = SE_PRIVILEGE_ENABLED
                };

                if (!LookupPrivilegeValue(null, SE_SHUTDOWN_NAME, ref tp.Luid))
                {
                    return Marshal.GetLastWin32Error();
                }

                // AdjustTokenPrivileges 在权限未分配时也返回 true，所以还要检查错误码。
                if (!AdjustTokenPrivileges(tokenHandle, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero))
                {
                    return Marshal.GetLastWin32Error();
                }

                return Marshal.GetLastWin32Error();
            }
            finally
            {
                CloseHandle(tokenHandle);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"启用关机权限失败: {ex.Message}");
            return -1;
        }
    }
}
