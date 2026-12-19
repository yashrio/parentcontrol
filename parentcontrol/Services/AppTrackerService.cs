using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using parentcontrol.Models;

namespace parentcontrol.Services;

/// <summary>
/// Tracks interactive foreground application usage and diagnostic process runtime.
/// </summary>
public class AppTrackerService : IDisposable
{
    private const uint EventSystemForeground = 0x0003;
    private const uint WinEventOutOfContext = 0x0000;
    private const int ObjectIdWindow = 0;

    private readonly SettingsService _settingsService;
    private readonly System.Windows.Forms.Timer _trackTimer;
    private readonly ForegroundEventHook _foregroundEventHook;
    private readonly HashSet<string> _systemProcesses;
    private readonly Stopwatch _saveStopwatch = Stopwatch.StartNew();
    private readonly Stopwatch _backgroundStopwatch = Stopwatch.StartNew();

    private TrackedApp? _currentApp;
    private DateTime _segmentStartUtc;
    private bool _hasOpenSession;
    private bool _isRunning;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EnumChildWindows(IntPtr hWnd, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    public AppTrackerService(SettingsService settingsService)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _trackTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _trackTimer.Tick += OnTrackTick;
        _foregroundEventHook = new ForegroundEventHook();
        _foregroundEventHook.ForegroundChanged += hwnd =>
        {
            var app = GetAppFromWindow(hwnd);
            if (app is not null && !IsSystemProcess(app.ProcessName))
            {
                var trackedApp = new TrackedApp(
                    app,
                    UsageMath.GetUsageKey(app.ProcessName, app.ExecutablePath),
                    app.AppName);
                SwitchForegroundApp(trackedApp, DateTime.UtcNow);
            }
            else
            {
                SwitchForegroundApp(null, DateTime.UtcNow);
            }
        };

        _systemProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "svchost", "csrss", "winlogon", "services",
            "lsass", "smss", "System", "Registry", "Memory Compression",
            "SearchIndexer", "dwm", "fontdrvhost", "WmiPrvSE",
            "spoolsv", "taskhostw", "sihost", "ctfmon", "RuntimeBroker",
            "ShellExperienceHost", "SearchUI", "SecurityHealthService",
            "conhost", "dllhost", "backgroundTaskHost", "StartMenuExperienceHost",
            "LogonUI", "LockApp", "LockScreen", "AuthHost", "SignIn",
            "parentcontrol", "SysMonitorPct", "ApplicationFrameHost"
        };
    }

    public void Start()
    {
        if (_isRunning)
        {
            return;
        }

        _isRunning = true;
        var nowUtc = DateTime.UtcNow;
        _segmentStartUtc = nowUtc;
        _backgroundStopwatch.Restart();
        _currentApp = GetTrackableCurrentApp();
        _hasOpenSession = false;

        if (_currentApp is not null)
        {
            BeginSession(_currentApp, nowUtc);
        }

        _foregroundEventHook.Start();
        _trackTimer.Start();
        _settingsService.SaveUsage();
    }

    public void Stop() => PauseTracking();

    public void PauseTracking()
    {
        if (!_isRunning)
        {
            return;
        }

        _trackTimer.Stop();
        _foregroundEventHook.Stop();
        CloseCurrentSegment(DateTime.UtcNow, closeSession: true);
        foreach (var appUsage in _settingsService.Usage.AppUsages)
        {
            appUsage.IsActive = false;
        }
        _currentApp = null;
        _hasOpenSession = false;
        _isRunning = false;
        _settingsService.SaveUsage();
    }

    public void ResumeTracking() => Start();

    public TimeSpan GetIdleTime()
    {
        try
        {
            var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref info))
            {
                return TimeSpan.Zero;
            }

            return UsageMath.GetIdleTimeFromTickCounts(unchecked((uint)Environment.TickCount), info.dwTime);
        }
        catch
        {
            return TimeSpan.Zero;
        }
    }

    public TimeSpan GetIdleThreshold() =>
        TimeSpan.FromSeconds(Math.Max(0, _settingsService.GetEffectiveSettings().IdleTimeoutSeconds));

    private void OnTrackTick(object? sender, EventArgs e)
    {
        if (!_isRunning)
        {
            return;
        }

        var nowUtc = DateTime.UtcNow;
        if (_settingsService.Usage.Date != DateOnly.FromDateTime(DateTime.Today))
        {
            CloseCurrentSegment(nowUtc, closeSession: true);
            _currentApp = null;
            _settingsService.LoadUsage();
            _segmentStartUtc = nowUtc;
            _backgroundStopwatch.Restart();
        }

        var current = GetTrackableCurrentApp();
        if (!IsSameApp(_currentApp, current))
        {
            SwitchForegroundApp(current, nowUtc);
        }
        else if (current is not null)
        {
            // 同一个程序：窗口标题变了（浏览器换页面、换文档、换联系人）也记一条痕迹
            if (_hasOpenSession &&
                !string.IsNullOrWhiteSpace(current.WindowTitle) &&
                !string.Equals(current.WindowTitle, _currentApp?.WindowTitle, StringComparison.Ordinal))
            {
                RecordTitle(current, current.WindowTitle, nowUtc.ToLocalTime());
            }

            _currentApp = current;
            CloseCurrentSegment(nowUtc, closeSession: false);
        }

        TrackBackgroundRuntime();
        _segmentStartUtc = nowUtc;

        if (_saveStopwatch.Elapsed >= TimeSpan.FromSeconds(30))
        {
            _settingsService.SaveUsage();
            _saveStopwatch.Restart();
        }
    }

    private void SwitchForegroundApp(TrackedApp? nextApp, DateTime nowUtc)
    {
        if (IsSameApp(_currentApp, nextApp))
        {
            if (_currentApp is not null)
            {
                CloseCurrentSegment(nowUtc, closeSession: false);
            }
            _segmentStartUtc = nowUtc;
            return;
        }

        CloseCurrentSegment(nowUtc, closeSession: true);
        _currentApp = nextApp;
        _segmentStartUtc = nowUtc;

        if (_currentApp is not null)
        {
            BeginSession(_currentApp, nowUtc);
        }

        _settingsService.SaveUsage();
    }

    private void CloseCurrentSegment(DateTime nowUtc, bool closeSession)
    {
        if (_currentApp is null)
        {
            _segmentStartUtc = nowUtc;
            return;
        }

        var idle = GetIdleTime();
        var threshold = GetIdleThreshold();
        var (activeEndUtc, activeDuration) = UsageMath.GetActiveInterval(
            _segmentStartUtc, nowUtc, idle, threshold);

        if (activeDuration > TimeSpan.Zero)
        {
            var usage = GetUsageItem(_currentApp, activeEndUtc);
            usage.ForegroundMilliseconds += (long)activeDuration.TotalMilliseconds;
            usage.LastActiveTime = activeEndUtc.ToLocalTime();

            if (!_hasOpenSession)
            {
                BeginSession(_currentApp, _segmentStartUtc);
            }
        }

        var isIdle = threshold > TimeSpan.Zero && idle >= threshold;
        var currentUsage = GetUsageItem(_currentApp, activeEndUtc);
        currentUsage.IsActive = !closeSession && !isIdle;

        if (closeSession && _hasOpenSession)
        {
            EndSession(_currentApp, activeEndUtc);
        }
        else if (!closeSession && isIdle && _hasOpenSession)
        {
            EndSession(_currentApp, activeEndUtc);
        }

        _segmentStartUtc = nowUtc;
    }

    private void BeginSession(TrackedApp app, DateTime startUtc)
    {
        var usage = GetUsageItem(app, startUtc);
        usage.Sessions.Add(new AppUsageSession { StartTime = startUtc.ToLocalTime() });
        _hasOpenSession = true;

        // 新时段的第一条：一开始显示的窗口标题
        if (!string.IsNullOrWhiteSpace(app.WindowTitle))
        {
            RecordTitle(app, app.WindowTitle, startUtc.ToLocalTime());
        }
    }

    /// <summary>
    /// 在当前时段里记一条窗口标题变化。一个时段最多 MaxTitlesPerSession 条（超出后丢弃新的，保住最早的），
    /// 单条截断到 MaxTitleLength，防止标题把数据文件撑爆。
    /// </summary>
    private void RecordTitle(TrackedApp app, string title, DateTime localTime)
    {
        var usage = GetUsageItem(app, localTime.ToUniversalTime());
        var session = usage.Sessions.LastOrDefault(item => item.EndTime is null);
        if (session is null)
        {
            return;
        }

        if (session.Titles.Count > 0 &&
            string.Equals(session.Titles[^1].Title, title, StringComparison.Ordinal))
        {
            return; // 标题没变，不重复记
        }

        if (session.Titles.Count >= AppUsageSession.MaxTitlesPerSession)
        {
            return;
        }

        session.Titles.Add(new AppUsageTitle
        {
            Time = localTime,
            Title = title.Length > AppUsageSession.MaxTitleLength
                ? title[..AppUsageSession.MaxTitleLength]
                : title,
        });
    }

    private void EndSession(TrackedApp app, DateTime endUtc)
    {
        var usage = GetUsageItem(app, endUtc);
        var session = usage.Sessions.LastOrDefault(session => session.EndTime is null);
        if (session is not null)
        {
            var localEnd = endUtc.ToLocalTime();
            session.EndTime = localEnd > session.StartTime ? localEnd : session.StartTime;
        }
        _hasOpenSession = false;
    }

    private AppUsageItem GetUsageItem(TrackedApp app, DateTime timestampUtc)
    {
        var usageKey = UsageMath.GetUsageKey(app.Info.ProcessName, app.Info.ExecutablePath);
        var usage = _settingsService.Usage.AppUsages.FirstOrDefault(item =>
            string.Equals(item.UsageKey, usageKey, StringComparison.OrdinalIgnoreCase));

        if (usage is null)
        {
            usage = _settingsService.Usage.AppUsages.FirstOrDefault(item =>
                string.Equals(item.ProcessName, app.Info.ProcessName, StringComparison.OrdinalIgnoreCase) &&
                string.IsNullOrEmpty(item.UsageKey));

            if (usage is not null)
            {
                usage.UsageKey = usageKey;
            }
        }

        if (usage is null)
        {
            usage = new AppUsageItem
            {
                AppName = app.Info.AppName,
                ProcessName = app.Info.ProcessName,
                ExecutablePath = app.Info.ExecutablePath,
                UsageKey = usageKey,
                FirstStartTime = timestampUtc.ToLocalTime(),
                LastActiveTime = timestampUtc.ToLocalTime(),
                IsActive = true
            };
            _settingsService.Usage.AppUsages.Add(usage);
        }

        if (!string.IsNullOrWhiteSpace(app.Info.AppName))
        {
            usage.AppName = app.Info.AppName;
        }
        if (!string.IsNullOrWhiteSpace(app.Info.ExecutablePath))
        {
            usage.ExecutablePath = app.Info.ExecutablePath;
        }

        return usage;
    }

    private void TrackBackgroundRuntime()
    {
        if (_backgroundStopwatch.Elapsed <= TimeSpan.Zero)
        {
            return;
        }

        var runningProcessNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var processes = Process.GetProcesses();
        try
        {
            foreach (var process in processes)
            {
                runningProcessNames.Add(process.ProcessName);
            }
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }

        var foregroundKey = _currentApp is null
            ? null
            : UsageMath.GetUsageKey(_currentApp.Info.ProcessName, _currentApp.Info.ExecutablePath);

        foreach (var appUsage in _settingsService.Usage.AppUsages)
        {
            var key = string.IsNullOrEmpty(appUsage.UsageKey)
                ? UsageMath.GetUsageKey(appUsage.ProcessName, appUsage.ExecutablePath)
                : appUsage.UsageKey;
            appUsage.UsageKey = key;

            if (foregroundKey is not null &&
                string.Equals(key, foregroundKey, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            appUsage.IsActive = false;
            if (runningProcessNames.Contains(appUsage.ProcessName))
            {
                appUsage.BackgroundMilliseconds += _backgroundStopwatch.ElapsedMilliseconds;
            }
        }

        _backgroundStopwatch.Restart();
    }

    private TrackedApp? GetTrackableCurrentApp()
    {
        var app = GetCurrentActiveApp();
        if (app is null || IsSystemProcess(app.ProcessName))
        {
            return null;
        }

        return new TrackedApp(app, UsageMath.GetUsageKey(app.ProcessName, app.ExecutablePath), app.AppName);
    }

    private AppInfo? GetAppFromWindow(IntPtr hwnd) => GetAppFromWindowInternal(hwnd);

    private AppInfo? GetCurrentActiveApp()
    {
        var hwnd = GetForegroundWindow();
        return GetAppFromWindowInternal(hwnd);
    }

    private AppInfo? GetAppFromWindowInternal(IntPtr hwnd)
    {
        try
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd))
            {
                return null;
            }

            GetWindowThreadProcessId(hwnd, out uint processId);
            if (processId == 0)
            {
                return null;
            }

            using var process = Process.GetProcessById((int)processId);
            if (string.Equals(process.ProcessName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
            {
                var applicationWindow = FindApplicationFrameChildWindow(hwnd);
                if (applicationWindow != IntPtr.Zero)
                {
                    return GetAppFromWindowInternal(applicationWindow);
                }
            }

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

    private static IntPtr FindApplicationFrameChildWindow(IntPtr frameWindow)
    {
        var result = IntPtr.Zero;

        try
        {
            EnumChildWindows(frameWindow, (childWindow, _) =>
            {
                GetWindowThreadProcessId(childWindow, out uint childProcessId);
                if (childProcessId == 0)
                {
                    return true;
                }

                using var process = Process.GetProcessById((int)childProcessId);
                if (string.Equals(process.ProcessName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                var path = GetProcessPath(process);
                if (path?.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) == true)
                {
                    result = childWindow;
                    return false;
                }

                return true;
            }, IntPtr.Zero);
        }
        catch
        {
            // Fall back to the frame host process when UWP metadata cannot be read.
        }

        return result;
    }

    private bool IsSystemProcess(string processName) => _systemProcesses.Contains(processName);

    private static bool IsSameApp(TrackedApp? left, TrackedApp? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        return string.Equals(left.UsageKey, right.UsageKey, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose()
    {
        PauseTracking();
        _trackTimer.Dispose();
        _foregroundEventHook.Dispose();
    }

    private sealed record TrackedApp(AppInfo Info, string UsageKey, string WindowTitle);

    private sealed class AppInfo
    {
        public string AppName { get; init; } = string.Empty;
        public string ProcessName { get; init; } = string.Empty;
        public string? ExecutablePath { get; init; }
    }

    private sealed class ForegroundEventHook : IDisposable
    {
        private readonly WinEventDelegate _eventDelegate;
        private IntPtr _hook;

        public event Action<IntPtr>? ForegroundChanged;

        public ForegroundEventHook()
        {
            _eventDelegate = OnWinEvent;
        }

        public void Start()
        {
            if (_hook != IntPtr.Zero)
            {
                return;
            }

            _hook = SetWinEventHook(
                EventSystemForeground,
                EventSystemForeground,
                IntPtr.Zero,
                _eventDelegate,
                0,
                0,
                WinEventOutOfContext);
        }

        public void Stop()
        {
            if (_hook == IntPtr.Zero)
            {
                return;
            }

            UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }

        private void OnWinEvent(
            IntPtr hook, uint eventType, IntPtr hwnd, int idObject,
            int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (idObject != ObjectIdWindow || idChild != 0)
            {
                return;
            }

            ForegroundChanged?.Invoke(hwnd);
        }

        public void Dispose() => Stop();

        private delegate void WinEventDelegate(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject,
            int idChild, uint dwEventThread, uint dwmsEventTime);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWinEventHook(
            uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread,
            uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);
    }
}
