using System.Diagnostics;
using System.Runtime.InteropServices;
using parentcontrol.Models;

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
    /// 执行超时动作
    /// </summary>
    public static void ExecuteAction(TimeLimitAction action)
    {
        switch (action)
        {
            case TimeLimitAction.LockScreen:
                LockScreen();
                break;
            case TimeLimitAction.Shutdown:
                Shutdown();
                break;
        }
    }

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
    /// 关机 - 使用三层策略确保强制关闭
    /// </summary>
    public static void Shutdown()
    {
        // 第一层：启用关机权限后使用 ExitWindowsEx
        if (TryEnableShutdownPrivilege())
        {
            try
            {
                if (ExitWindowsEx(EWX_SHUTDOWN | EWX_FORCE | EWX_POWEROFF, 0))
                    return;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ExitWindowsEx关机失败: {ex.Message}");
            }
        }

        // 第二层：使用 InitiateShutdown API（强制关闭所有应用）
        try
        {
            var result = InitiateShutdown(null, null, 0, 0,
                SHUTDOWN_POWEROFF | SHUTDOWN_FORCE_OTHERS | SHUTDOWN_FORCE_SELF);
            if (result == 0)
                return;
            Debug.WriteLine($"InitiateShutdown返回错误: {result}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"InitiateShutdown关机失败: {ex.Message}");
        }

        // 第三层：使用 shutdown.exe 命令兜底
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "shutdown.exe",
                Arguments = "/s /t 0 /f",
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"命令关机失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 启用关机权限
    /// </summary>
    private static bool TryEnableShutdownPrivilege()
    {
        try
        {
            if (!OpenProcessToken(Process.GetCurrentProcess().Handle,
                TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out var tokenHandle))
                return false;

            try
            {
                var tp = new TOKEN_PRIVILEGES
                {
                    PrivilegeCount = 1,
                    Attributes = SE_PRIVILEGE_ENABLED
                };

                if (!LookupPrivilegeValue(null, SE_SHUTDOWN_NAME, ref tp.Luid))
                    return false;

                if (!AdjustTokenPrivileges(tokenHandle, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero))
                    return false;

                return Marshal.GetLastWin32Error() == 0;
            }
            finally
            {
                CloseHandle(tokenHandle);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"启用关机权限失败: {ex.Message}");
            return false;
        }
    }
}
