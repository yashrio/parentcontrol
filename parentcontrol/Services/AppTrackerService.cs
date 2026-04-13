using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using parentcontrol.Models;

namespace parentcontrol.Services
{
    /// <summary>
    /// 应用跟踪服务 - 跟踪前台应用程序使用情况
    /// </summary>
    public class AppTrackerService : IDisposable
    {
        private readonly SettingsService _settingsService;
        private readonly System.Windows.Forms.Timer _trackTimer;
        private string? _lastProcessName;
        private DateTime _lastActiveTime;
        private readonly HashSet<string> _systemProcesses;
        private int _saveCounter;
        private int _bgCheckCounter;

        // Win32 API declarations
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool IsWindow(IntPtr hWnd);

        public AppTrackerService(SettingsService settingsService)
        {
            _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
            _trackTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _trackTimer.Tick += OnTrackTick;
            _lastActiveTime = DateTime.Now;

            _systemProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "explorer", "svchost", "csrss", "winlogon", "services",
                "lsass", "smss", "System", "Registry", "Memory Compression",
                "SearchIndexer", "dwm", "fontdrvhost", "WmiPrvSE",
                "spoolsv", "taskhostw", "sihost", "ctfmon", "RuntimeBroker",
                "ShellExperienceHost", "SearchUI", "SecurityHealthService",
                "conhost", "dllhost", "backgroundTaskHost", "StartMenuExperienceHost",
                // 锁屏/登录相关进程
                "LogonUI", "LockApp", "LockScreen", "AuthHost", "SignIn"
            };
        }

        public void Start()
        {
            _lastActiveTime = DateTime.Now;
            _trackTimer.Start();
        }
        public void Stop() => _trackTimer.Stop();

        private void OnTrackTick(object? sender, EventArgs e)
        {
            var foregroundAppInfo = GetCurrentActiveApp();
            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(now);
            var usage = _settingsService.Usage;

            // Check for date change
            if (usage.Date != today)
            {
                _settingsService.LoadUsage();
                usage = _settingsService.Usage;
            }

            // Track background time for all running apps (excluding foreground app)
            TrackBackgroundTime(foregroundAppInfo, now, ++_bgCheckCounter % 10 == 0);

            // Skip if no foreground app or it's a system process
            if (foregroundAppInfo == null || IsSystemProcess(foregroundAppInfo.ProcessName))
            {
                _lastProcessName = foregroundAppInfo?.ProcessName;
                _lastActiveTime = now;
                return;
            }

            // Track foreground app
            TrackForegroundApp(foregroundAppInfo, now);

            _lastProcessName = foregroundAppInfo.ProcessName;
            _lastActiveTime = now;

            // Save every 30 seconds or on app switch
            MaybeSaveUsage();
        }

        private void TrackForegroundApp(AppInfo appInfo, DateTime now)
        {
            var usage = _settingsService.Usage;

            // Find or create app usage record
            var appUsage = usage.AppUsages.FirstOrDefault(a =>
                a.ProcessName.Equals(appInfo.ProcessName, StringComparison.OrdinalIgnoreCase));

            if (appUsage == null)
            {
                appUsage = new AppUsageItem
                {
                    AppName = appInfo.AppName,
                    ProcessName = appInfo.ProcessName,
                    ExecutablePath = appInfo.ExecutablePath,
                    FirstStartTime = now,
                    LastActiveTime = now,
                    IsActive = true
                };
                usage.AppUsages.Add(appUsage);
            }

            // Handle app switch - end previous app's session
            if (_lastProcessName != null && _lastProcessName != appInfo.ProcessName)
            {
                EndAppSession(_lastProcessName, now);
            }

            // Update current app
            appUsage.LastActiveTime = now;
            appUsage.IsActive = true;

            // Get or create current session
            var currentSession = appUsage.Sessions.LastOrDefault(s => s.EndTime == null);
            if (currentSession == null)
            {
                currentSession = new AppUsageSession { StartTime = now };
                appUsage.Sessions.Add(currentSession);
            }

            // Calculate elapsed time for foreground
            var elapsed = (int)(now - _lastActiveTime).TotalSeconds;
            if (elapsed > 0 && elapsed < 60)
            {
                appUsage.ForegroundSeconds += elapsed;
            }
        }

        private void TrackBackgroundTime(AppInfo? foregroundApp, DateTime now, bool fullCheck)
        {
            var usage = _settingsService.Usage;
            var elapsed = (int)(now - _lastActiveTime).TotalSeconds;

            if (elapsed <= 0 || elapsed >= 60)
                return;

            // Get all running processes that are tracked apps
            foreach (var appUsage in usage.AppUsages)
            {
                // Skip the foreground app (handled separately)
                if (foregroundApp != null &&
                    appUsage.ProcessName.Equals(foregroundApp.ProcessName, StringComparison.OrdinalIgnoreCase))
                {
                    appUsage.IsActive = true;
                    continue;
                }

                // Check if this app is still running (full check every 10 ticks)
                if (fullCheck)
                {
                    if (IsProcessRunning(appUsage.ProcessName))
                    {
                        appUsage.BackgroundSeconds += elapsed;
                        appUsage.IsActive = false;
                    }
                    else
                    {
                        appUsage.IsActive = false;
                    }
                }
                else
                {
                    // Skip process check, just accumulate background time
                    appUsage.BackgroundSeconds += elapsed;
                }
            }
        }

        private bool IsProcessRunning(string processName)
        {
            try
            {
                var processes = Process.GetProcessesByName(processName);
                var isRunning = processes.Length > 0;
                foreach (var p in processes) p.Dispose();
                return isRunning;
            }
            catch
            {
                return false;
            }
        }

        private void EndAppSession(string processName, DateTime endTime)
        {
            var usage = _settingsService.Usage;
            var appUsage = usage.AppUsages.FirstOrDefault(a =>
                a.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase));

            if (appUsage != null)
            {
                appUsage.IsActive = false;
                var session = appUsage.Sessions.LastOrDefault(s => s.EndTime == null);
                if (session != null)
                {
                    session.EndTime = endTime;
                }
            }
        }

        private void MaybeSaveUsage()
        {
            _saveCounter++;
            if (_saveCounter >= 30) // Save every 30 seconds
            {
                _settingsService.SaveUsage();
                _saveCounter = 0;
            }
        }

        private AppInfo? GetCurrentActiveApp()
        {
            try
            {
                var hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero || !IsWindow(hwnd))
                    return null;

                GetWindowThreadProcessId(hwnd, out uint processId);
                if (processId == 0)
                    return null;

                using var process = Process.GetProcessById((int)processId);
                var windowText = new StringBuilder(256);
                GetWindowText(hwnd, windowText, windowText.Capacity);

                var appName = windowText.ToString().Trim();
                if (string.IsNullOrEmpty(appName))
                {
                    appName = process.ProcessName;
                }

                return new AppInfo
                {
                    AppName = appName,
                    ProcessName = process.ProcessName,
                    ExecutablePath = GetProcessPath(process)
                };
            }
            catch
            {
                return null;
            }
        }

        private static string? GetProcessPath(Process process)
        {
            try
            {
                return process.MainModule?.FileName;
            }
            catch
            {
                return null;
            }
        }

        private bool IsSystemProcess(string processName) =>
            _systemProcesses.Contains(processName);

        public void Dispose()
        {
            _trackTimer?.Stop();
            _trackTimer?.Dispose();
        }

        private class AppInfo
        {
            public string AppName { get; set; } = string.Empty;
            public string ProcessName { get; set; } = string.Empty;
            public string? ExecutablePath { get; set; }
        }
    }
}
