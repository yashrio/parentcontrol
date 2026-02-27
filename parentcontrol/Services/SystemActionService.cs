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

    [DllImport("user32.dll")]
    private static extern bool LockWorkStation();

    [DllImport("user32.dll")]
    private static extern int ExitWindowsEx(int uFlags, int dwReason);

    private const int EWX_SHUTDOWN = 0x00000001;
    private const int EWX_FORCE = 0x00000004;
    private const int EWX_POWEROFF = 0x00000008;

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
    /// 关机
    /// </summary>
    public static void Shutdown()
    {
        try
        {
            // 使用 Windows API 关机（需要管理员权限）
            ExitWindowsEx(EWX_SHUTDOWN | EWX_FORCE | EWX_POWEROFF, 0);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"API关机失败: {ex.Message}");
            // 备用方案：使用 shutdown 命令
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
            catch (Exception ex2)
            {
                Debug.WriteLine($"命令关机失败: {ex2.Message}");
            }
        }
    }
}
