using System.Diagnostics;
using parentcontrol.Forms;
using parentcontrol.Models;
using parentcontrol.Services;

namespace parentcontrol;

/// <summary>
/// 主窗体 - 负责系统托盘和程序控制
/// </summary>
public class MainForm : Form
{
    private readonly SettingsService _settingsService;
    private readonly MonitorService _monitorService;
    private readonly RemoteControlService? _remoteControlService;
    private readonly UpdateService? _updateService;
    private NotifyIcon? _notifyIcon;
    private ContextMenuStrip? _contextMenu;
    private bool _isExitRequested;
    private bool? _lastNotifiedConnectionState;  // 上次通知的连接状态
    private DateTime _lastErrorNotificationTime = DateTime.MinValue;  // 上次错误通知时间
    private string _lastErrorMessage = string.Empty;  // 上次错误消息
    private System.Windows.Forms.Timer? _autoUpdateTimer;
    private DateTime _lastAutoCheckTime = DateTime.MinValue;

    public MainForm(SettingsService settingsService, MonitorService monitorService, RemoteControlService? remoteControlService = null, UpdateService? updateService = null)
    {
        _settingsService = settingsService;
        _monitorService = monitorService;
        _remoteControlService = remoteControlService;
        _updateService = updateService;

        SetupForm();
        InitializeNotifyIcon();
        SetupEventHandlers();

        // 订阅远程控制事件
        if (_remoteControlService != null)
        {
            _remoteControlService.ConnectionStateChanged += OnRemoteConnectionStateChanged;
            _remoteControlService.ConnectionError += OnRemoteConnectionError;
        }

        // 订阅事件（必须在 Start 之前）
        _monitorService.TimeLimitReached += OnTimeLimitReached;
        _monitorService.OutsideAllowedTime += OnOutsideAllowedTime;
        _monitorService.AppBlocked += OnAppBlocked;
        _monitorService.UsageUpdated += OnUsageUpdated;
        _monitorService.TimeLimitWarning += OnTimeLimitWarning;
        _monitorService.TimeSlotWarning += OnTimeSlotWarning;
        _monitorService.LockReleased += OnLockReleased;
        _monitorService.ScheduledShutdownDue += OnScheduledShutdownDue;
        _settingsService.ScenarioActivated += OnScenarioActivated;

        // 启动监控
        _monitorService.Start();

        // 启动定期自动检查更新
        StartAutoUpdateTimer();
    }

    private void SetupForm()
    {
        Text = "家长控制";
        Size = new Size(1, 1);
        FormBorderStyle = FormBorderStyle.None;
        Opacity = 0;
        ShowInTaskbar = false;
        WindowState = FormWindowState.Minimized;
        Load += (s, e) => Hide();
    }

    private void InitializeNotifyIcon()
    {
        _contextMenu = new ContextMenuStrip();

        // 显示远程控制状态
        var remoteStatusText = _remoteControlService?.IsConnected == true ? "远程: 在线" : "远程: 离线";
        var remoteStatusItem = new ToolStripMenuItem(remoteStatusText)
        {
            Enabled = false
        };
        _contextMenu.Items.Add(remoteStatusItem);

        // 显示状态
        var statusItem = new ToolStripMenuItem("状态: 运行中");
        statusItem.Enabled = false;
        _contextMenu.Items.Add(statusItem);

        // 剩余时间
        var remainingItem = new ToolStripMenuItem($"剩余: {_settingsService.GetRemainingTimeText()}");
        remainingItem.Enabled = false;
        _contextMenu.Items.Add(remainingItem);

        // 下一次自动关机
        var scheduledShutdownItem = new ToolStripMenuItem("自动关机: 未启用")
        {
            Enabled = false
        };
        _contextMenu.Items.Add(scheduledShutdownItem);

        _contextMenu.Items.Add(new ToolStripSeparator());

        // 打开设置（需要密码）
        var settingsItem = new ToolStripMenuItem("设置...");
        settingsItem.Click += OnSettingsClick;
        _contextMenu.Items.Add(settingsItem);

        // 应用使用统计
        var appUsageItem = new ToolStripMenuItem("应用使用统计...");
        appUsageItem.Click += OnAppUsageClick;
        _contextMenu.Items.Add(appUsageItem);

        // 重新启用限制（需要密码）
        var resetLimitItem = new ToolStripMenuItem("重新启用限制...");
        resetLimitItem.Click += OnResetLimitClick;
        _contextMenu.Items.Add(resetLimitItem);

        _contextMenu.Items.Add(new ToolStripSeparator());

        // 检查更新
        var checkUpdateItem = new ToolStripMenuItem("检查更新...");
        checkUpdateItem.Click += OnCheckUpdateClick;
        _contextMenu.Items.Add(checkUpdateItem);

        _contextMenu.Items.Add(new ToolStripSeparator());

        // 退出（需要密码）
        var exitItem = new ToolStripMenuItem("退出");
        exitItem.Click += OnExitClick;
        _contextMenu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = CreateDefaultIcon(),
            Text = "家长控制",
            Visible = true,
            ContextMenuStrip = _contextMenu
        };
        _notifyIcon.DoubleClick += OnSettingsClick;

        // 更新托盘图标提示
        UpdateNotifyIconText();
    }

    private Icon CreateDefaultIcon()
    {
        // 创建一个简单的盾牌图标
        using var bitmap = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bitmap);
        
        // 绘制盾牌形状
        g.Clear(Color.Transparent);
        using var brush = new SolidBrush(Color.RoyalBlue);
        var points = new Point[]
        {
            new(16, 2),
            new(28, 8),
            new(28, 18),
            new(16, 30),
            new(4, 18),
            new(4, 8)
        };
        g.FillPolygon(brush, points);
        
        // 添加白色勾选
        using var pen = new Pen(Color.White, 3);
        g.DrawLines(pen, new Point[]
        {
            new(10, 15),
            new(14, 20),
            new(22, 10)
        });

        var hIcon = bitmap.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    private void SetupEventHandlers()
    {
        // 阻止通过 Alt+F4 或任务管理器关闭
        FormClosing += OnFormClosing;
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_isExitRequested)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void OnSettingsClick(object? sender, EventArgs e)
    {
        // 需要输入密码才能打开设置
        if (PasswordDialog.ShowAndVerify(this, _settingsService.VerifyPassword, "输入密码以访问设置"))
        {
            using var settingsForm = new SettingsForm(_settingsService, _monitorService, _updateService);
            settingsForm.ShowDialog(this);
            UpdateNotifyIconText();
        }
    }

    private void OnAppUsageClick(object? sender, EventArgs e)
    {
        // 不需要密码，直接打开应用使用统计
        using var appUsageForm = new AppUsageForm(_settingsService);
        appUsageForm.ShowDialog(this);
    }

    private void OnExitClick(object? sender, EventArgs e)
    {
        // 需要输入密码才能退出
        if (PasswordDialog.ShowAndVerify(this, _settingsService.VerifyPassword, "输入密码以退出程序"))
        {
            _isExitRequested = true;
            _monitorService.Stop();
            StopAutoUpdateTimer();

            // 尝试应用待安装的更新
            TryApplyPendingUpdate();

            _notifyIcon!.Visible = false;
            _notifyIcon.Dispose();
            Application.Exit();
        }
    }

    /// <summary>
    /// 尝试应用待安装的更新
    /// </summary>
    private void TryApplyPendingUpdate()
    {
        try
        {
            if (!_settingsService.Settings.HasPendingUpdate ||
                string.IsNullOrEmpty(_settingsService.Settings.UpdateFilePath) ||
                !File.Exists(_settingsService.Settings.UpdateFilePath))
            {
                return;
            }

            var currentExePath = Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(currentExePath))
                return;

            var updateFilePath = _settingsService.Settings.UpdateFilePath;
            var updateFileSize = new FileInfo(updateFilePath).Length;
            var currentExeDir = Path.GetDirectoryName(currentExePath) ?? string.Empty;
            var currentExeName = Path.GetFileName(currentExePath);
            var backupPath = Path.Combine(currentExeDir, $"{currentExeName}.old");

            try
            {
                // 1. 如果已存在旧备份，尝试删除
                if (File.Exists(backupPath))
                {
                    try { File.Delete(backupPath); } catch { }
                }

                // 2. 重命名当前 exe 为 .old（运行中的程序可以被重命名）
                File.Move(currentExePath, backupPath);

                // 3. 复制新版本为正式文件名
                File.Copy(updateFilePath, currentExePath, true);

                // 4. 验证复制结果
                var copiedSize = new FileInfo(currentExePath).Length;
                if (copiedSize != updateFileSize)
                {
                    throw new IOException($"文件大小不匹配: 期望 {updateFileSize}, 实际 {copiedSize}");
                }

                // 5. 清理更新标记和文件
                _settingsService.Settings.HasPendingUpdate = false;
                _settingsService.SaveSettings();
                try { File.Delete(updateFilePath); } catch { }
                // 删除 update.pending 标记文件，防止启动时重复更新
                try
                {
                    var flagFile = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                        "ParentControl", "Updates", "update.pending");
                    if (File.Exists(flagFile)) File.Delete(flagFile);
                }
                catch { }

                // 6. 延迟启动新版本（等待当前进程退出释放 Mutex）
                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/C timeout /t 3 /nobreak >nul && start \"\" \"{currentExePath}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);

                // 7. 后台清理旧文件
                CleanupOldFileDelayed(backupPath);
            }
            catch (IOException)
            {
                // 文件被占用，标记为下次启动时更新
                System.Diagnostics.Debug.WriteLine("File in use, update will be applied on next startup");
            }
            catch (UnauthorizedAccessException)
            {
                // 权限不足
                System.Diagnostics.Debug.WriteLine("Access denied, update will be applied on next startup");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to apply pending update: {ex.Message}");
        }
    }

    /// <summary>
    /// 延迟清理旧文件
    /// </summary>
    private void CleanupOldFileDelayed(string oldFilePath)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/C timeout /t 3 /nobreak >nul && del \"{oldFilePath}\" /F /Q",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            Process.Start(psi);
        }
        catch { }
    }

    private void OnResetLimitClick(object? sender, EventArgs e)
    {
        if (PasswordDialog.ShowAndVerify(this, _settingsService.VerifyPassword, "输入密码以重新启用限制"))
        {
            _monitorService.ResetLockState();
            UpdateNotifyIconText();
            _notifyIcon?.ShowBalloonTip(3000, "家长控制", "限制已重新启用，将继续检测是否超时", ToolTipIcon.Info);
        }
    }

    private void StartAutoUpdateTimer()
    {
        if (_updateService == null || !_settingsService.Settings.AutoCheckUpdate)
            return;

        _autoUpdateTimer = new System.Windows.Forms.Timer { Interval = 60_000 }; // 每分钟检查一次是否到达间隔
        _autoUpdateTimer.Tick += OnAutoUpdateTimerTick;
        _autoUpdateTimer.Start();
    }

    private async void OnAutoUpdateTimerTick(object? sender, EventArgs e)
    {
        if (_updateService == null)
            return;

        var intervalMinutes = _settingsService.Settings.UpdateCheckIntervalMinutes;
        if (DateTime.Now - _lastAutoCheckTime < TimeSpan.FromMinutes(intervalMinutes))
            return;

        _lastAutoCheckTime = DateTime.Now;

        try
        {
            var versionInfo = await _updateService.CheckForUpdateAsync();

            if (versionInfo != null && versionInfo.Version != _settingsService.Settings.SkippedVersion)
            {
                _settingsService.Settings.LastUpdateCheck = DateTime.Now;
                _settingsService.SaveSettings();

                // 如果本地已下载过该版本，跳过重复下载
                if (_settingsService.Settings.HasPendingUpdate &&
                    _settingsService.Settings.DownloadedVersion == versionInfo.Version &&
                    !string.IsNullOrEmpty(_settingsService.Settings.UpdateFilePath) &&
                    File.Exists(_settingsService.Settings.UpdateFilePath))
                {
                    return;
                }

                // 静默下载
                var downloadedPath = await _updateService.DownloadUpdateSilentAsync(versionInfo);
                if (!string.IsNullOrEmpty(downloadedPath))
                {
                    _settingsService.Settings.HasPendingUpdate = true;
                    _settingsService.Settings.DownloadedVersion = versionInfo.Version;
                    _settingsService.Settings.UpdateFilePath = downloadedPath;
                    _settingsService.SaveSettings();

                    _notifyIcon?.ShowBalloonTip(3000, "更新就绪",
                        $"新版本 {versionInfo.Version} 已下载，将在下次退出时自动安装。", ToolTipIcon.Info);
                }
            }
            else
            {
                _settingsService.Settings.LastUpdateCheck = DateTime.Now;
                _settingsService.SaveSettings();
            }
        }
        catch { }
    }

    private void StopAutoUpdateTimer()
    {
        _autoUpdateTimer?.Stop();
        _autoUpdateTimer?.Dispose();
        _autoUpdateTimer = null;
    }

    private async void OnCheckUpdateClick(object? sender, EventArgs e)
    {
        if (_updateService == null)
        {
            _notifyIcon?.ShowBalloonTip(3000, "检查更新", "更新服务未初始化", ToolTipIcon.Warning);
            return;
        }

        try
        {
            _notifyIcon?.ShowBalloonTip(2000, "检查更新", "正在检查更新...", ToolTipIcon.Info);

            var versionInfo = await _updateService.CheckForUpdateAsync();

            if (versionInfo == null)
            {
                _notifyIcon?.ShowBalloonTip(3000, "检查更新", "当前已是最新版本", ToolTipIcon.Info);
            }
            else if (versionInfo.Version == _settingsService.Settings.SkippedVersion)
            {
                _notifyIcon?.ShowBalloonTip(3000, "检查更新", $"发现新版本 {versionInfo.Version}，但已选择跳过", ToolTipIcon.Info);
            }
            else
            {
                // 如果本地已下载过该版本，提示已就绪
                if (_settingsService.Settings.HasPendingUpdate &&
                    _settingsService.Settings.DownloadedVersion == versionInfo.Version &&
                    !string.IsNullOrEmpty(_settingsService.Settings.UpdateFilePath) &&
                    File.Exists(_settingsService.Settings.UpdateFilePath))
                {
                    _notifyIcon?.ShowBalloonTip(3000, "检查更新",
                        $"新版本 {versionInfo.Version} 已下载，将在下次退出时自动安装。", ToolTipIcon.Info);
                    return;
                }

                // 直接静默下载，不显示对话框
                _notifyIcon?.ShowBalloonTip(2000, "检查更新", $"发现新版本 {versionInfo.Version}，开始后台下载...", ToolTipIcon.Info);
                await DownloadAndInstallUpdateAsync(versionInfo);
            }
        }
        catch (Exception ex)
        {
            _notifyIcon?.ShowBalloonTip(5000, "检查更新失败", ex.Message, ToolTipIcon.Error);
        }
    }

    private async void ShowUpdateDialog(VersionInfo versionInfo)
    {
        var result = UpdateForm.ShowUpdateDialog(this, versionInfo);

        if (result == UpdateAction.UpdateNow)
        {
            await DownloadAndInstallUpdateAsync(versionInfo);
        }
        else if (result == UpdateAction.SkipVersion)
        {
            _settingsService.Settings.SkippedVersion = versionInfo.Version;
            _settingsService.SaveSettings();
        }
    }

    private async Task DownloadAndInstallUpdateAsync(VersionInfo versionInfo)
    {
        // 静默下载到共享目录
        var downloadedPath = await _updateService!.DownloadUpdateSilentAsync(versionInfo);

        if (!string.IsNullOrEmpty(downloadedPath))
        {
            // 更新设置，标记有待安装更新
            _settingsService.Settings.HasPendingUpdate = true;
            _settingsService.Settings.DownloadedVersion = versionInfo.Version;
            _settingsService.Settings.UpdateFilePath = downloadedPath;
            _settingsService.SaveSettings();

            _notifyIcon?.ShowBalloonTip(5000, "更新就绪",
                $"新版本 {versionInfo.Version} 已下载，将在下次启动时自动安装。",
                ToolTipIcon.Info);
        }
        else
        {
            _notifyIcon?.ShowBalloonTip(5000, "下载失败", "下载更新失败，请检查网络连接", ToolTipIcon.Error);
        }
    }

    private void OnTimeLimitReached(object? sender, TimeLimitEventArgs e)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnTimeLimitReached(sender, e));
            return;
        }

        // 使用生效的配置（考虑场景模板）决定超时动作和倒计时
        var settings = _settingsService.GetEffectiveSettings();
        ShowLimitCountdown(settings.ActionOnTimeLimit, settings.TimeLimitActionDelaySeconds, timeSlot: false);

        UpdateNotifyIconText();
    }

    private void OnOutsideAllowedTime(object? sender, TimeSlotEventArgs e)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnOutsideAllowedTime(sender, e));
            return;
        }

        var settings = _settingsService.GetEffectiveSettings();
        ShowLimitCountdown(e.Action, settings.TimeLimitActionDelaySeconds, timeSlot: true);

        UpdateNotifyIconText();
    }

    /// <summary>
    /// 显示超时倒计时，结束后执行超时动作。关机通过关机监督服务执行：
    /// 只要电脑没有真正关机就会每秒重试，直到关机成功或家长调整了限制。
    /// </summary>
    private void ShowLimitCountdown(TimeLimitAction action, int countdownSeconds, bool timeSlot)
    {
        TimeLimitActionForm.ShowAndExecute(
            action,
            () =>
            {
                if (action != TimeLimitAction.Shutdown)
                {
                    SystemActionService.LockScreen();
                }
                else if (timeSlot)
                {
                    _monitorService.DemandTimeSlotShutdown();
                }
                else
                {
                    _monitorService.DemandDailyLimitShutdown();
                }
            },
            _settingsService.VerifyPassword,
            countdownSeconds);
    }

    private void OnScheduledShutdownDue(object? sender, ScheduledShutdownEventArgs e)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnScheduledShutdownDue(sender, e));
            return;
        }

        var remainingSeconds = Math.Max(0, e.RemainingSeconds);
        TimeLimitActionForm.ShowAndExecute(
            TimeLimitAction.Shutdown,
            () => _monitorService.DemandScheduledShutdown(e.Schedule),
            _settingsService.VerifyPassword,
            remainingSeconds,
            "家长控制 - 自动关机",
            $"已到自动关机时间 {e.Schedule.Time}\n将在{remainingSeconds}秒后关闭电脑",
            () => _monitorService.CancelScheduledShutdown(e.Schedule));
    }

    private void OnAppBlocked(object? sender, BlockedAppEventArgs e)
    {
        _notifyIcon?.ShowBalloonTip(3000, "程序已被阻止", 
            $"程序 \"{e.BlockedApp.Name}\" 已被阻止运行", 
            ToolTipIcon.Warning);
    }

    private void OnUsageUpdated(object? sender, UsageUpdateEventArgs e)
    {
        UpdateNotifyIconText();
    }

    private void OnTimeLimitWarning(object? sender, TimeLimitWarningEventArgs e)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnTimeLimitWarning(sender, e));
            return;
        }

        // 显示倒计时警告窗体
        TimeLimitWarningForm.ShowWarning(e.Action, e.RemainingSeconds);
    }

    private void OnTimeSlotWarning(object? sender, TimeSlotWarningEventArgs e)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnTimeSlotWarning(sender, e));
            return;
        }

        // 显示倒计时警告窗体（时间段即将结束）
        TimeLimitWarningForm.ShowWarning(e.Action, e.RemainingSeconds);
    }

    private void OnLockReleased(object? sender, EventArgs e)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnLockReleased(sender, e));
            return;
        }

        // 锁定已解除，显示提示
        _notifyIcon?.ShowBalloonTip(3000, "家长控制", "限制已解除，可以继续使用电脑", ToolTipIcon.Info);
        UpdateNotifyIconText();
    }

    private void OnScenarioActivated(object? sender, ScenarioActivatedEventArgs e)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnScenarioActivated(sender, e));
            return;
        }

        // 场景切换成功，显示托盘提示
        var message = $"已切换到场景: {e.ScenarioName}";
        _notifyIcon?.ShowBalloonTip(3000, "家长控制", message, ToolTipIcon.Info);
        UpdateNotifyIconText();
    }

    private void ShowLockScreen(string message)
    {
        // 显示锁屏提示
        if (InvokeRequired)
        {
            Invoke(() => ShowLockScreen(message));
            return;
        }

        MessageBox.Show(message, "家长控制", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        // 锁定屏幕
        SystemActionService.LockScreen();

        // 1分钟后再次提醒
        var lockTimer = new System.Windows.Forms.Timer { Interval = 60000 };
        lockTimer.Tick += (s, e) =>
        {
            if (_monitorService.IsLocked)
            {
                MessageBox.Show("电脑仍处于锁定状态\n" + message, "家长控制", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SystemActionService.LockScreen();
            }
            else
            {
                lockTimer.Stop();
                lockTimer.Dispose();
            }
        };
        lockTimer.Start();
    }

    private void UpdateNotifyIconText()
    {
        if (_notifyIcon == null || _contextMenu == null)
        {
            return;
        }

        var status = _monitorService.IsLocked ? "已锁定" : "运行中";
        var remaining = _settingsService.GetRemainingTimeText();
        var remoteStatus = _remoteControlService?.IsConnected == true ? "✓" : "✗";
        
        // 构建托盘提示文本（显示规则摘要）
        var rules = new List<string>();

        // 使用生效的配置（考虑场景模板）
        var effectiveSettings = _settingsService.GetEffectiveSettings();
        var scheduledShutdownText = GetScheduledShutdownToolTipText(effectiveSettings);

        if (effectiveSettings.EnableDailyLimit)
        {
            rules.Add($"每日{effectiveSettings.MaxDailyMinutes}分钟");
        }

        if (effectiveSettings.EnableTimeSlotLimit)
        {
            var timeSlots = effectiveSettings.AllowedTimeSlots;
            if (timeSlots.Count > 0)
            {
                var slotTexts = timeSlots.Select(s => $"{s.StartTime:HH:mm}-{s.EndTime:HH:mm}").ToList();
                rules.Add($"时段: {string.Join(", ", slotTexts)}");
            }
            else
            {
                rules.Add("时段限制");
            }
        }

        if (effectiveSettings.EnableAppBlocking)
        {
            var count = effectiveSettings.BlockedApps.Count(a => a.IsEnabled);
            if (count > 0)
            {
                rules.Add($"禁用{count}个程序");
            }
        }

        var rulesText = rules.Count > 0 ? string.Join(" | ", rules) : "无限制";

        // 获取当前场景
        var scenario = _settingsService.GetActiveScenario();
        var scenarioText = scenario != null ? $"场景: {scenario.Name}" : "场景: 默认";

        // 托盘提示（限制127字符）
        var version = UpdateService.CurrentVersionString;
        var toolTipText = $"家长控制 v{version} [{remoteStatus}]\n状态: {status}\n剩余: {remaining}\n{scheduledShutdownText}\n{scenarioText}\n{rulesText}";
        _notifyIcon.Text = toolTipText.Length > 127 ? toolTipText.Substring(0, 124) + "..." : toolTipText;
        
        // 更新菜单项
        if (_contextMenu.Items.Count > 0)
        {
            var index = 0;
            // 远程状态项
            if (_contextMenu.Items.Count > index)
            {
                _contextMenu.Items[index].Text = $"远程: {(_remoteControlService?.IsConnected == true ? "在线" : "离线")}";
                index++;
            }
            // 状态项
            if (_contextMenu.Items.Count > index)
            {
                _contextMenu.Items[index].Text = $"状态: {status}";
                index++;
            }
            // 剩余时间项
            if (_contextMenu.Items.Count > index)
            {
                _contextMenu.Items[index].Text = $"剩余: {remaining}";
                index++;
            }
            // 自动关机时间
            if (_contextMenu.Items.Count > index)
            {
                _contextMenu.Items[index].Text = GetScheduledShutdownMenuText(effectiveSettings);
            }
        }
    }

    private static string GetScheduledShutdownToolTipText(AppSettings settings)
    {
        if (!settings.EnableScheduledShutdown)
        {
            return "自动关机: 未启用";
        }

        var next = GetNextScheduledShutdown(settings);
        if (next is null)
        {
            return "自动关机: 未配置";
        }

        return $"自动关机: {FormatScheduledShutdownForToolTip(next.Value)}";
    }

    private static string GetScheduledShutdownMenuText(AppSettings settings)
    {
        if (!settings.EnableScheduledShutdown)
        {
            return "自动关机: 未启用";
        }

        var enabledSchedules = settings.ScheduledShutdowns
            .Where(schedule => schedule.IsEnabled)
            .ToList();
        if (enabledSchedules.Count == 0)
        {
            return "自动关机: 未配置";
        }

        var next = GetNextScheduledShutdown(settings);
        if (next is null)
        {
            return "自动关机: 未配置";
        }

        var suffix = enabledSchedules.Count > 1 ? $"（等 {enabledSchedules.Count} 个时间点）" : string.Empty;
        return $"自动关机: {next.Value:yyyy-MM-dd HH:mm}{suffix}";
    }

    private static DateTime? GetNextScheduledShutdown(AppSettings settings)
    {
        if (!settings.EnableScheduledShutdown)
        {
            return null;
        }

        var now = DateTime.Now;
        DateTime? next = null;

        foreach (var schedule in settings.ScheduledShutdowns.Where(schedule => schedule.IsEnabled))
        {
            if (!TimeOnly.TryParse(schedule.Time, out var time))
            {
                continue;
            }

            for (var dayOffset = 0; dayOffset <= 7; dayOffset++)
            {
                var date = now.Date.AddDays(dayOffset);
                var dayOfWeek = (int)date.DayOfWeek;
                if (schedule.DaysOfWeek.Count > 0 && !schedule.DaysOfWeek.Contains(dayOfWeek))
                {
                    continue;
                }

                var candidate = date.Add(time.ToTimeSpan());
                if (candidate < now)
                {
                    continue;
                }

                next = next is null || candidate < next.Value ? candidate : next;
                break;
            }
        }

        return next;
    }

    private static string FormatScheduledShutdownForToolTip(DateTime value)
    {
        var today = DateTime.Today;
        if (value.Date == today)
        {
            return $"今天 {value:HH:mm}";
        }
        if (value.Date == today.AddDays(1))
        {
            return $"明天 {value:HH:mm}";
        }

        return $"{value:M/d HH:mm}";
    }

    private void OnRemoteConnectionStateChanged(object? sender, bool connected)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnRemoteConnectionStateChanged(sender, connected));
            return;
        }

        UpdateNotifyIconText();

        // 只在状态真正变化时通知，避免重复通知
        if (_lastNotifiedConnectionState != connected)
        {
            _lastNotifiedConnectionState = connected;
            var status = connected ? "在线" : "离线";
            _notifyIcon?.ShowBalloonTip(3000, "远程控制", $"远程控制已{status}", ToolTipIcon.Info);
        }
    }

    private void OnRemoteConnectionError(object? sender, string error)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnRemoteConnectionError(sender, error));
            return;
        }

        // 限制错误通知频率：同一错误5分钟内只通知一次
        var now = DateTime.Now;
        if (error != _lastErrorMessage || (now - _lastErrorNotificationTime).TotalMinutes >= 5)
        {
            _lastErrorMessage = error;
            _lastErrorNotificationTime = now;
            _notifyIcon?.ShowBalloonTip(5000, "远程控制错误", $"连接错误: {error}", ToolTipIcon.Error);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_remoteControlService != null)
            {
                _remoteControlService.ConnectionStateChanged -= OnRemoteConnectionStateChanged;
                _remoteControlService.ConnectionError -= OnRemoteConnectionError;
            }
            _settingsService.ScenarioActivated -= OnScenarioActivated;
            _remoteControlService?.Dispose();
            StopAutoUpdateTimer();
            _notifyIcon?.Dispose();
            _contextMenu?.Dispose();
            _monitorService?.Dispose();
        }
        base.Dispose(disposing);
    }
}
