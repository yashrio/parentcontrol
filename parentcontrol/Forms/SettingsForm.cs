using System.Drawing;
using System.IO;
using System.Linq;
using parentcontrol.Models;
using parentcontrol.Services;

namespace parentcontrol.Forms;

/// <summary>
/// 设置主窗体
/// </summary>
public class SettingsForm : Form
{
    private readonly SettingsService _settingsService;
    private readonly MonitorService _monitorService;

    // TabControl
    private TabControl tabControl = null!;
    private TabPage tabGeneral = null!;
    private TabPage tabTimeSlots = null!;
    private TabPage tabBlockedApps = null!;
    private TabPage tabScheduledShutdown = null!;
    private TabPage tabAbout = null!;

    // 通用设置控件
    private NumericUpDown numMaxMinutes = null!;
    private CheckBox chkEnableDailyLimit = null!;
    private CheckBox chkEnableTimeSlotLimit = null!;
    private CheckBox chkEnableAppBlocking = null!;
    private CheckBox chkAllowRemoteScreenView = null!;
    private NumericUpDown numMonitorInterval = null!;
    private TextBox txtNewPassword = null!;
    private TextBox txtConfirmPassword = null!;
    private Button btnChangePassword = null!;
    private Label lblStatus = null!;
    private Label lblRemaining = null!;
    private ComboBox cmbActionOnLimit = null!;
    private NumericUpDown numWarningSeconds = null!;
    private NumericUpDown numActionDelaySeconds = null!;
    private NumericUpDown numIdleTimeoutSeconds = null!;

    // 定时关机控件
    private CheckBox chkEnableScheduledShutdown = null!;
    private DateTimePicker dtpShutdownTime = null!;
    private CheckedListBox lstShutdownDays = null!;
    private ListBox lstScheduledShutdowns = null!;
    private Button btnAddShutdown = null!;
    private Button btnRemoveShutdown = null!;
    private NumericUpDown numScheduledShutdownGraceSeconds = null!;

    // 时间段控件
    private CheckedListBox lstDays = null!;
    private DateTimePicker dtpStartTime = null!;
    private DateTimePicker dtpEndTime = null!;
    private TextBox txtSlotDescription = null!;
    private ListBox lstTimeSlots = null!;
    private Button btnAddSlot = null!;
    private Button btnRemoveSlot = null!;

    // 禁用程序控件
    private TextBox txtAppName = null!;
    private TextBox txtProcessName = null!;
    private TextBox txtExePath = null!;
    private Button btnBrowse = null!;
    private ListBox lstBlockedApps = null!;
    private Button btnAddApp = null!;
    private Button btnRemoveApp = null!;

    // 关于页面控件
    private Label lblVersion = null!;
    private Label lblCopyright = null!;
    private TextBox txtDescription = null!;
    private CheckBox chkAutoCheckUpdate = null!;
    private NumericUpDown numUpdateInterval = null!;
    private ComboBox cmbUpdateChannel = null!;
    private Button btnCheckUpdate = null!;
    private UpdateService? _updateService;

    private Button btnSave = null!;
    private Button btnClose = null!;

    public SettingsForm(SettingsService settingsService, MonitorService monitorService, UpdateService? updateService = null)
    {
        _settingsService = settingsService;
        _monitorService = monitorService;
        _updateService = updateService;

        SetupForm();
        InitializeComponents();
        LoadSettings();
        SetupEventHandlers();
    }

    private void SetupForm()
    {
        Text = "家长控制设置";
        Size = new Size(600, 580);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
    }

    private void InitializeComponents()
    {
        // TabControl
        tabControl = new TabControl
        {
            Location = new Point(10, 10),
            Size = new Size(565, 470)
        };

        InitializeGeneralTab();
        InitializeScheduledShutdownTab();
        InitializeTimeSlotsTab();
        InitializeBlockedAppsTab();
        InitializeAboutTab();

        tabControl.TabPages.AddRange(new[] { tabGeneral, tabScheduledShutdown, tabTimeSlots, tabBlockedApps, tabAbout });

        // 底部按钮
        btnSave = new Button
        {
            Text = "保存设置",
            Location = new Point(380, 490),
            Size = new Size(85, 28)
        };

        btnClose = new Button
        {
            Text = "关闭",
            Location = new Point(475, 490),
            Size = new Size(85, 28)
        };

        Controls.AddRange(new Control[] { tabControl, btnSave, btnClose });
    }

    private void InitializeGeneralTab()
    {
        tabGeneral = new TabPage("通用设置");

        var lblDailyLimit = new Label
        {
            Text = "每日使用时长限制：",
            Location = new Point(20, 20),
            Size = new Size(120, 20),
            AutoSize = true
        };

        chkEnableDailyLimit = new CheckBox
        {
            Text = "启用每日时长限制",
            Location = new Point(20, 45),
            Size = new Size(220, 20),
            AutoSize = false
        };

        numMaxMinutes = new NumericUpDown
        {
            Location = new Point(250, 43),
            Size = new Size(80, 25),
            Minimum = 1,
            Maximum = 1440,
            Value = 120
        };

        var lblMinutes = new Label
        {
            Text = "分钟",
            Location = new Point(335, 45),
            Size = new Size(50, 20),
            AutoSize = true
        };

        var lblMonitorInterval = new Label
        {
            Text = "禁用程序监控间隔：",
            Location = new Point(20, 80),
            Size = new Size(120, 20),
            AutoSize = false
        };

        numMonitorInterval = new NumericUpDown
        {
            Location = new Point(140, 78),
            Size = new Size(60, 25),
            Minimum = 1,
            Maximum = 60,
            Value = 5
        };

        var lblSeconds = new Label
        {
            Text = "秒",
            Location = new Point(205, 80),
            Size = new Size(30, 20),
            AutoSize = true
        };

        chkEnableTimeSlotLimit = new CheckBox
        {
            Text = "启用时间段限制",
            Location = new Point(20, 115),
            Size = new Size(220, 20),
            AutoSize = false
        };

        chkEnableAppBlocking = new CheckBox
        {
            Text = "启用程序阻止",
            Location = new Point(20, 145),
            Size = new Size(220, 20),
            AutoSize = false
        };

        var lblAction = new Label
        {
            Text = "超时动作：",
            Location = new Point(20, 180),
            Size = new Size(80, 20),
            AutoSize = true
        };

        cmbActionOnLimit = new ComboBox
        {
            Location = new Point(100, 178),
            Size = new Size(100, 25),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        cmbActionOnLimit.Items.AddRange(new object[] { "锁定屏幕", "关闭电脑" });
        cmbActionOnLimit.SelectedIndex = 0;

        var lblWarning = new Label
        {
            Text = "提前提醒：",
            Location = new Point(220, 180),
            Size = new Size(80, 20),
            AutoSize = true
        };

        numWarningSeconds = new NumericUpDown
        {
            Location = new Point(310, 178),
            Size = new Size(60, 25),
            Minimum = SettingsNormalizer.MinWarningSeconds,
            Maximum = SettingsNormalizer.MaxWarningSeconds,
            Value = 60
        };

        var lblWarningSeconds = new Label
        {
            Text = "秒",
            Location = new Point(375, 180),
            Size = new Size(30, 20)
        };

        var lblActionDelay = new Label
        {
            Text = "执行倒计时：",
            Location = new Point(20, 215),
            Size = new Size(90, 20),
            AutoSize = true
        };

        numActionDelaySeconds = new NumericUpDown
        {
            Location = new Point(120, 213),
            Size = new Size(60, 25),
            Minimum = SettingsNormalizer.MinActionDelaySeconds,
            Maximum = SettingsNormalizer.MaxActionDelaySeconds,
            Value = 60
        };

        var lblActionDelayHint = new Label
        {
            Text = "秒（0表示立即执行）",
            Location = new Point(180, 215),
            Size = new Size(140, 20),
            AutoSize = true
        };

        var lblIdleTimeout = new Label
        {
            Text = "空闲不计入：",
            Location = new Point(20, 250),
            Size = new Size(90, 20),
            AutoSize = true
        };

        numIdleTimeoutSeconds = new NumericUpDown
        {
            Location = new Point(120, 248),
            Size = new Size(60, 25),
            Minimum = 0,
            Maximum = 3600,
            Value = 300
        };

        var lblIdleTimeoutHint = new Label
        {
            Text = "秒（0表示不启用）",
            Location = new Point(180, 250),
            Size = new Size(130, 20),
            AutoSize = true
        };

        var lblPassword = new Label
        {
            Text = "修改密码：",
            Location = new Point(20, 285),
            Size = new Size(90, 20),
            AutoSize = true
        };

        txtNewPassword = new TextBox
        {
            Location = new Point(110, 283),
            Size = new Size(150, 25),
            PasswordChar = '●',
            UseSystemPasswordChar = true
        };

        var lblConfirm = new Label
        {
            Text = "确认密码：",
            Location = new Point(20, 320),
            Size = new Size(90, 20),
            AutoSize = true
        };

        txtConfirmPassword = new TextBox
        {
            Location = new Point(110, 318),
            Size = new Size(150, 25),
            PasswordChar = '●',
            UseSystemPasswordChar = true
        };

        btnChangePassword = new Button
        {
            Text = "修改密码",
            Location = new Point(270, 316),
            Size = new Size(85, 28)
        };

        var lblCurrentStatus = new Label
        {
            Text = "当前状态：",
            Location = new Point(20, 360),
            Size = new Size(90, 20),
            AutoSize = true
        };

        lblStatus = new Label
        {
            Text = "",
            Location = new Point(110, 360),
            Size = new Size(420, 20),
            ForeColor = Color.Green
        };

        var lblRemainingText = new Label
        {
            Text = "剩余时间：",
            Location = new Point(20, 390),
            Size = new Size(90, 20),
            AutoSize = true
        };

        lblRemaining = new Label
        {
            Text = "",
            Location = new Point(110, 390),
            Size = new Size(200, 20)
        };

        var btnScenarioTemplates = new Button
        {
            Text = "场景模板管理...",
            Location = new Point(20, 425),
            Size = new Size(120, 30)
        };

        var lblCurrentScenario = new Label
        {
            Text = "",
            Location = new Point(150, 430),
            Size = new Size(230, 20),
            ForeColor = Color.Blue,
            Name = "lblCurrentScenario"
        };

        chkAllowRemoteScreenView = new CheckBox
        {
            Text = "允许从网页查看屏幕",
            Location = new Point(390, 429),
            Size = new Size(160, 20),
            AutoSize = false
        };

        tabGeneral.Controls.AddRange(new Control[]
        {
            lblDailyLimit, chkEnableDailyLimit, numMaxMinutes, lblMinutes,
            lblMonitorInterval, numMonitorInterval, lblSeconds,
            chkEnableTimeSlotLimit, chkEnableAppBlocking,
            lblAction, cmbActionOnLimit, lblWarning, numWarningSeconds, lblWarningSeconds,
            lblActionDelay, numActionDelaySeconds, lblActionDelayHint,
            lblIdleTimeout, numIdleTimeoutSeconds, lblIdleTimeoutHint,
            lblPassword, txtNewPassword, lblConfirm, txtConfirmPassword, btnChangePassword,
            lblCurrentStatus, lblStatus, lblRemainingText, lblRemaining,
            btnScenarioTemplates, lblCurrentScenario, chkAllowRemoteScreenView
        });
    }

    private void InitializeScheduledShutdownTab()
    {
        tabScheduledShutdown = new TabPage("定时关机");

        chkEnableScheduledShutdown = new CheckBox
        {
            Text = "启用定时关机",
            Location = new Point(20, 15),
            Size = new Size(220, 20),
            AutoSize = false
        };

        var lblShutdownTime = new Label
        {
            Text = "关机时间：",
            Location = new Point(20, 50),
            Size = new Size(70, 20),
            AutoSize = false
        };

        dtpShutdownTime = new DateTimePicker
        {
            Location = new Point(90, 48),
            Size = new Size(80, 25),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Value = DateTime.Today
        };

        var lblShutdownDays = new Label
        {
            Text = "适用日期：",
            Location = new Point(20, 85),
            Size = new Size(70, 20),
            AutoSize = false
        };

        lstShutdownDays = new CheckedListBox
        {
            Location = new Point(90, 83),
            Size = new Size(150, 100),
            CheckOnClick = true
        };
        lstShutdownDays.Items.AddRange(new object[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" });
        for (int i = 0; i < lstShutdownDays.Items.Count; i++)
        {
            lstShutdownDays.SetItemChecked(i, true);
        }

        btnAddShutdown = new Button
        {
            Text = "添加",
            Location = new Point(490, 48),
            Size = new Size(60, 28)
        };

        var lblShutdownGrace = new Label
        {
            Text = "开机宽限：",
            Location = new Point(260, 52),
            Size = new Size(70, 20),
            AutoSize = true
        };

        numScheduledShutdownGraceSeconds = new NumericUpDown
        {
            Location = new Point(335, 48),
            Size = new Size(60, 25),
            Minimum = 0,
            Maximum = 300,
            Value = 60
        };

        var lblShutdownGraceHint = new Label
        {
            Text = "秒",
            Location = new Point(400, 52),
            Size = new Size(80, 20),
            AutoSize = true
        };

        var lblShutdownList = new Label
        {
            Text = "已配置关机时间：",
            Location = new Point(20, 200),
            Size = new Size(120, 20),
            AutoSize = true
        };

        lstScheduledShutdowns = new ListBox
        {
            Location = new Point(20, 225),
            Size = new Size(450, 180)
        };

        btnRemoveShutdown = new Button
        {
            Text = "删除选中",
            Location = new Point(490, 225),
            Size = new Size(60, 28)
        };

        tabScheduledShutdown.Controls.AddRange(new Control[]
        {
            chkEnableScheduledShutdown,
            lblShutdownTime, dtpShutdownTime,
            lblShutdownDays, lstShutdownDays,
            btnAddShutdown,
            lblShutdownGrace, numScheduledShutdownGraceSeconds, lblShutdownGraceHint,
            lblShutdownList, lstScheduledShutdowns, btnRemoveShutdown
        });
    }

    private void InitializeTimeSlotsTab()
    {
        tabTimeSlots = new TabPage("时间段设置");

        var lblDays = new Label
        {
            Text = "适用日期：",
            Location = new Point(20, 15),
            Size = new Size(80, 20),
            AutoSize = true
        };

        lstDays = new CheckedListBox
        {
            Location = new Point(100, 15),
            Size = new Size(150, 100),
            CheckOnClick = true
        };
        lstDays.Items.AddRange(new object[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" });
        for (int i = 0; i < lstDays.Items.Count; i++)
        {
            lstDays.SetItemChecked(i, true);
        }

        var lblStart = new Label
        {
            Text = "开始时间：",
            Location = new Point(270, 20),
            Size = new Size(80, 20),
            AutoSize = true
        };

        dtpStartTime = new DateTimePicker
        {
            Location = new Point(360, 18),
            Size = new Size(100, 25),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true
        };

        var lblEnd = new Label
        {
            Text = "结束时间：",
            Location = new Point(270, 55),
            Size = new Size(80, 20),
            AutoSize = true
        };

        dtpEndTime = new DateTimePicker
        {
            Location = new Point(360, 53),
            Size = new Size(100, 25),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true
        };

        var lblDesc = new Label
        {
            Text = "描述：",
            Location = new Point(270, 90),
            Size = new Size(60, 20),
            AutoSize = true
        };

        txtSlotDescription = new TextBox
        {
            Location = new Point(340, 88),
            Size = new Size(140, 25)
        };

        btnAddSlot = new Button
        {
            Text = "添加",
            Location = new Point(490, 50),
            Size = new Size(70, 28)
        };

        var lblSlots = new Label
        {
            Text = "已配置时间段：",
            Location = new Point(20, 130),
            Size = new Size(100, 20),
            AutoSize = true
        };

        lstTimeSlots = new ListBox
        {
            Location = new Point(20, 155),
            Size = new Size(450, 180)
        };

        btnRemoveSlot = new Button
        {
            Text = "删除选中",
            Location = new Point(490, 155),
            Size = new Size(70, 28)
        };

        tabTimeSlots.Controls.AddRange(new Control[]
        {
            lblDays, lstDays, lblStart, dtpStartTime, lblEnd, dtpEndTime,
            lblDesc, txtSlotDescription, btnAddSlot,
            lblSlots, lstTimeSlots, btnRemoveSlot
        });
    }

    private void InitializeBlockedAppsTab()
    {
        tabBlockedApps = new TabPage("禁用程序");

        var lblName = new Label
        {
            Text = "程序名称：",
            Location = new Point(20, 20),
            Size = new Size(80, 20)
        };

        txtAppName = new TextBox
        {
            Location = new Point(100, 18),
            Size = new Size(150, 25)
        };

        var lblProcess = new Label
        {
            Text = "进程名：",
            Location = new Point(20, 55),
            Size = new Size(80, 20)
        };

        txtProcessName = new TextBox
        {
            Location = new Point(100, 53),
            Size = new Size(150, 25)
        };

        var lblExePath = new Label
        {
            Text = "可执行路径（可选）：",
            Location = new Point(20, 90),
            Size = new Size(130, 20)
        };

        txtExePath = new TextBox
        {
            Location = new Point(150, 88),
            Size = new Size(250, 25)
        };

        btnBrowse = new Button
        {
            Text = "浏览...",
            Location = new Point(410, 86),
            Size = new Size(70, 28)
        };

        btnAddApp = new Button
        {
            Text = "添加",
            Location = new Point(490, 50),
            Size = new Size(50, 28)
        };

        var lblApps = new Label
        {
            Text = "已禁用程序：",
            Location = new Point(20, 130),
            Size = new Size(100, 20)
        };

        lstBlockedApps = new ListBox
        {
            Location = new Point(20, 155),
            Size = new Size(420, 200)
        };

        btnRemoveApp = new Button
        {
            Text = "删除选中",
            Location = new Point(460, 155),
            Size = new Size(70, 28)
        };

        tabBlockedApps.Controls.AddRange(new Control[]
        {
            lblName, txtAppName, lblProcess, txtProcessName,
            lblExePath, txtExePath, btnBrowse, btnAddApp,
            lblApps, lstBlockedApps, btnRemoveApp
        });
    }

    private void InitializeAboutTab()
    {
        tabAbout = new TabPage("关于");

        // 软件图标/标题区域
        var lblTitle = new Label
        {
            Text = "ParentControl 家长控制",
            Font = new Font("Microsoft YaHei", 16, FontStyle.Bold),
            Location = new Point(20, 20),
            Size = new Size(400, 30),
            AutoSize = false
        };

        // 版本号
        lblVersion = new Label
        {
            Text = $"版本：{UpdateService.CurrentVersionString}",
            Location = new Point(20, 60),
            Size = new Size(400, 20),
            AutoSize = false
        };

        // 版权信息
        lblCopyright = new Label
        {
            Text = "Copyright © 2026 ParentControl Team",
            Location = new Point(20, 85),
            Size = new Size(400, 20),
            AutoSize = false,
            ForeColor = Color.Gray
        };

        // 软件说明
        var lblDescTitle = new Label
        {
            Text = "软件说明",
            Font = new Font("Microsoft YaHei", 9, FontStyle.Bold),
            Location = new Point(20, 120),
            Size = new Size(100, 20),
            AutoSize = false
        };

        txtDescription = new TextBox
        {
            Location = new Point(20, 145),
            Size = new Size(520, 120),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = SystemColors.Window,
            Text = "ParentControl 是一款家长控制软件，帮助家长管理孩子的电脑使用时间。\r\n\r" +
                   "主要功能：\r\n" +
                   "• 每日使用时长限制 - 设置孩子每天可以使用电脑的总时长\r\n" +
                   "• 时间段限制 - 设置允许使用电脑的具体时间段\r\n" +
                   "• 程序阻止 - 阻止指定程序的运行\r\n" +
                   "• 自动更新 - 自动检测并下载新版本\r\n" +
                   "• 远程控制 - 通过手机远程查看状态和控制电脑\r\n\r" +
                   "使用说明：\r\n" +
                   "1. 首次运行请设置管理员密码\r\n" +
                   "2. 配置每日使用时长和允许的时间段\r\n" +
                   "3. 如需阻止特定程序，添加到禁用程序列表\r\n" +
                   "4. 程序会在系统托盘运行，双击可打开设置",
            Font = new Font("Microsoft YaHei", 9)
        };

        // 自动更新设置区域
        var grpUpdate = new GroupBox
        {
            Text = "自动更新",
            Location = new Point(20, 280),
            Size = new Size(520, 120)
        };

        chkAutoCheckUpdate = new CheckBox
        {
            Text = "自动检查更新",
            Location = new Point(15, 25),
            Size = new Size(120, 20),
            AutoSize = false
        };

        var lblUpdateInterval = new Label
        {
            Text = "检查间隔：",
            Location = new Point(140, 27),
            Size = new Size(60, 20),
            AutoSize = false
        };

        numUpdateInterval = new NumericUpDown
        {
            Location = new Point(205, 25),
            Size = new Size(50, 25),
            Minimum = 1,
            Maximum = 1440,
            Value = 5
        };

        var lblHours = new Label
        {
            Text = "分钟",
            Location = new Point(260, 27),
            Size = new Size(40, 20),
            AutoSize = false
        };

        var lblUpdateChannel = new Label
        {
            Text = "更新通道：",
            Location = new Point(15, 55),
            Size = new Size(70, 20),
            AutoSize = false
        };

        cmbUpdateChannel = new ComboBox
        {
            Location = new Point(90, 53),
            Size = new Size(100, 25),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        cmbUpdateChannel.Items.AddRange(new object[] { "稳定版", "测试版" });
        cmbUpdateChannel.SelectedIndex = 0;

        btnCheckUpdate = new Button
        {
            Text = "立即检查更新",
            Location = new Point(15, 80),
            Size = new Size(120, 28)
        };

        grpUpdate.Controls.AddRange(new Control[]
        {
            chkAutoCheckUpdate, lblUpdateInterval,
            numUpdateInterval, lblHours, lblUpdateChannel,
            cmbUpdateChannel, btnCheckUpdate
        });

        tabAbout.Controls.AddRange(new Control[]
        {
            lblTitle, lblVersion, lblCopyright, lblDescTitle, txtDescription, grpUpdate
        });
    }

    private void LoadSettings()
    {
        var settings = _settingsService.Settings;

        numMaxMinutes.Value = SettingsNormalizer.ClampDailyMinutes(settings.MaxDailyMinutes);
        chkEnableDailyLimit.Checked = settings.EnableDailyLimit;
        chkEnableTimeSlotLimit.Checked = settings.EnableTimeSlotLimit;
        chkEnableAppBlocking.Checked = settings.EnableAppBlocking;
        numMonitorInterval.Value = SettingsNormalizer.ClampMonitorIntervalSeconds(settings.MonitorIntervalSeconds);
        
        // 加载超时动作设置
        cmbActionOnLimit.SelectedIndex = settings.ActionOnTimeLimit == TimeLimitAction.LockScreen ? 0 : 1;
        numWarningSeconds.Value = SettingsNormalizer.ClampWarningSeconds(settings.TimeLimitWarningSeconds);
        numActionDelaySeconds.Value = SettingsNormalizer.ClampActionDelaySeconds(settings.TimeLimitActionDelaySeconds);
        numIdleTimeoutSeconds.Value = SettingsNormalizer.ClampIdleTimeoutSeconds(settings.IdleTimeoutSeconds);
        chkAllowRemoteScreenView.Checked = settings.AllowRemoteScreenView;

        // 加载时间段
        lstTimeSlots.Items.Clear();
        foreach (var slot in settings.AllowedTimeSlots)
        {
            lstTimeSlots.Items.Add(slot);
        }

        // 加载禁用程序
        lstBlockedApps.Items.Clear();
        foreach (var app in settings.BlockedApps)
        {
            lstBlockedApps.Items.Add(app);
        }

        // 加载更新设置
        chkAutoCheckUpdate.Checked = settings.AutoCheckUpdate;
        numUpdateInterval.Value = SettingsNormalizer.ClampUpdateIntervalMinutes(settings.UpdateCheckIntervalMinutes);
        cmbUpdateChannel.SelectedIndex = settings.UpdateChannel == "beta" ? 1 : 0;

        // 加载定时关机
        chkEnableScheduledShutdown.Checked = settings.EnableScheduledShutdown;
        numScheduledShutdownGraceSeconds.Value = SettingsNormalizer.ClampShutdownGraceSeconds(settings.ScheduledShutdownGraceSeconds);
        lstScheduledShutdowns.Items.Clear();
        foreach (var item in settings.ScheduledShutdowns)
        {
            lstScheduledShutdowns.Items.Add(item);
        }

        // 更新状态
        UpdateStatusDisplay();
        UpdateCurrentScenarioLabel();
    }

    private void UpdateStatusDisplay()
    {
        if (_monitorService.IsLocked)
        {
            lblStatus.Text = "已锁定（超出限制或不在允许时间段）";
            lblStatus.ForeColor = Color.Red;
        }
        else
        {
            lblStatus.Text = "正常运行中";
            lblStatus.ForeColor = Color.Green;
        }

        lblRemaining.Text = _settingsService.GetRemainingTimeText();
    }

    private void SetupEventHandlers()
    {
        btnSave.Click += (s, e) => SaveSettings();
        btnClose.Click += (s, e) => Close();
        btnAddSlot.Click += BtnAddSlot_Click;
        btnRemoveSlot.Click += BtnRemoveSlot_Click;
        btnAddApp.Click += BtnAddApp_Click;
        btnRemoveApp.Click += BtnRemoveApp_Click;
        btnBrowse.Click += BtnBrowse_Click;
        btnChangePassword.Click += BtnChangePassword_Click;
        btnCheckUpdate.Click += BtnCheckUpdate_Click;
        btnAddShutdown.Click += BtnAddShutdown_Click;
        btnRemoveShutdown.Click += BtnRemoveShutdown_Click;

        // Find the scenario button we just added
        var btnScenarioTemplates = tabGeneral.Controls.OfType<Button>()
            .FirstOrDefault(b => b.Text == "场景模板管理...");
        if (btnScenarioTemplates != null)
        {
            btnScenarioTemplates.Click += (s, e) => OpenScenarioTemplateForm();
        }
    }

    private void OpenScenarioTemplateForm()
    {
        using var form = new ScenarioTemplateForm(_settingsService);
        form.ShowDialog(this);
        UpdateCurrentScenarioLabel();
    }

    private void UpdateCurrentScenarioLabel()
    {
        var lbl = tabGeneral.Controls.OfType<Label>()
            .FirstOrDefault(l => l.Name == "lblCurrentScenario");
        if (lbl != null)
        {
            var active = _settingsService.GetActiveScenario();
            lbl.Text = active != null ? $"当前使用: {active.Name}" : "当前使用: 全局默认配置";
            lbl.ForeColor = active != null ? Color.Blue : Color.Gray;
        }
    }

    private async void BtnCheckUpdate_Click(object? sender, EventArgs e)
    {
        if (_updateService == null)
        {
            MessageBox.Show("更新服务未初始化", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        btnCheckUpdate.Enabled = false;
        btnCheckUpdate.Text = "检查中...";

        try
        {
            var versionInfo = await _updateService.CheckForUpdateAsync();

            if (versionInfo == null)
            {
                MessageBox.Show("当前已是最新版本", "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else if (versionInfo.Version == _settingsService.Settings.SkippedVersion)
            {
                MessageBox.Show($"发现新版本 {versionInfo.Version}，但已选择跳过", "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                // 静默下载，不显示对话框
                await DownloadAndInstallUpdateAsync(versionInfo);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"检查更新失败：{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            btnCheckUpdate.Enabled = true;
            btnCheckUpdate.Text = "立即检查更新";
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

            MessageBox.Show(
                $"新版本 {versionInfo.Version} 已下载完成。\n\n" +
                "更新将在程序退出时自动安装。",
                "下载完成",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        else
        {
            MessageBox.Show("下载失败，请检查网络连接", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BtnAddSlot_Click(object? sender, EventArgs e)
    {
        var days = new List<int>();
        for (int i = 0; i < lstDays.Items.Count; i++)
        {
            if (lstDays.GetItemChecked(i))
            {
                days.Add(i);
            }
        }

        if (days.Count == 0)
        {
            MessageBox.Show("请选择至少一天", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var slot = new TimeSlot
        {
            StartTime = TimeOnly.FromDateTime(dtpStartTime.Value),
            EndTime = TimeOnly.FromDateTime(dtpEndTime.Value),
            DaysOfWeek = days,
            Description = txtSlotDescription.Text
        };

        _settingsService.Settings.AllowedTimeSlots.Add(slot);
        lstTimeSlots.Items.Add(slot);
        txtSlotDescription.Clear();
    }

    private void BtnRemoveSlot_Click(object? sender, EventArgs e)
    {
        if (lstTimeSlots.SelectedItem is TimeSlot slot)
        {
            _settingsService.Settings.AllowedTimeSlots.Remove(slot);
            lstTimeSlots.Items.Remove(slot);
        }
    }

    private void BtnAddApp_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(txtProcessName.Text))
        {
            MessageBox.Show("请输入进程名称", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var processName = SettingsNormalizer.NormalizeProcessName(txtProcessName.Text);
        var app = new BlockedApp
        {
            Name = string.IsNullOrWhiteSpace(txtAppName.Text) ? processName : txtAppName.Text.Trim(),
            ProcessName = processName,
            ExecutablePath = string.IsNullOrWhiteSpace(txtExePath.Text) ? null : txtExePath.Text.Trim(),
            IsEnabled = true
        };

        _settingsService.Settings.BlockedApps.Add(app);
        lstBlockedApps.Items.Add(app);

        txtAppName.Clear();
        txtProcessName.Clear();
        txtExePath.Clear();
    }

    private void BtnRemoveApp_Click(object? sender, EventArgs e)
    {
        if (lstBlockedApps.SelectedItem is BlockedApp app)
        {
            _settingsService.Settings.BlockedApps.Remove(app);
            lstBlockedApps.Items.Remove(app);
        }
    }

    private void BtnBrowse_Click(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "可执行文件|*.exe|所有文件|*.*",
            Title = "选择要阻止的程序"
        };

        if (dialog.ShowDialog() == DialogResult.OK)
        {
            txtExePath.Text = dialog.FileName;
            if (string.IsNullOrWhiteSpace(txtAppName.Text))
            {
                txtAppName.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
            }
            if (string.IsNullOrWhiteSpace(txtProcessName.Text))
            {
                txtProcessName.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
            }
        }
    }

    private void BtnAddShutdown_Click(object? sender, EventArgs e)
    {
        var days = new List<int>();
        for (int i = 0; i < lstShutdownDays.Items.Count; i++)
        {
            if (lstShutdownDays.GetItemChecked(i))
            {
                days.Add(i);
            }
        }

        if (days.Count == 0)
        {
            MessageBox.Show("请选择至少一天", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var time = dtpShutdownTime.Value.ToString("HH:mm");
        var dayNames = new[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
        var daysText = days.Count == 7 ? "每天" : string.Join("、", days.Select(d => dayNames[d]));

        var result = MessageBox.Show(
            $"确定添加定时关机？\n\n关机时间：{time}\n适用日期：{daysText}",
            "确认添加",
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Question);

        if (result != DialogResult.OK)
        {
            return;
        }

        var item = new ScheduledShutdownTime
        {
            Time = time,
            DaysOfWeek = days,
            IsEnabled = true
        };

        _settingsService.Settings.ScheduledShutdowns.Add(item);
        lstScheduledShutdowns.Items.Add(item);
    }

    private void BtnRemoveShutdown_Click(object? sender, EventArgs e)
    {
        if (lstScheduledShutdowns.SelectedItem is ScheduledShutdownTime item)
        {
            _settingsService.Settings.ScheduledShutdowns.Remove(item);
            lstScheduledShutdowns.Items.Remove(item);
        }
    }

    private void BtnChangePassword_Click(object? sender, EventArgs e)
    {
        var newPassword = txtNewPassword.Text;
        var confirmPassword = txtConfirmPassword.Text;

        if (string.IsNullOrEmpty(newPassword))
        {
            MessageBox.Show("请输入新密码", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (newPassword != confirmPassword)
        {
            MessageBox.Show("两次输入的密码不一致", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (newPassword.Length < 4)
        {
            MessageBox.Show("密码长度至少为4位", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _settingsService.SetPassword(newPassword);
        txtNewPassword.Clear();
        txtConfirmPassword.Clear();
        MessageBox.Show("密码修改成功", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void SaveSettings()
    {
        _settingsService.Settings.MaxDailyMinutes = (int)numMaxMinutes.Value;
        _settingsService.Settings.EnableDailyLimit = chkEnableDailyLimit.Checked;
        _settingsService.Settings.EnableTimeSlotLimit = chkEnableTimeSlotLimit.Checked;
        _settingsService.Settings.EnableAppBlocking = chkEnableAppBlocking.Checked;
        _settingsService.Settings.MonitorIntervalSeconds = (int)numMonitorInterval.Value;
        _settingsService.Settings.ActionOnTimeLimit = cmbActionOnLimit.SelectedIndex == 0
            ? TimeLimitAction.LockScreen
            : TimeLimitAction.Shutdown;
        _settingsService.Settings.TimeLimitWarningSeconds = (int)numWarningSeconds.Value;
        _settingsService.Settings.TimeLimitActionDelaySeconds = (int)numActionDelaySeconds.Value;
        _settingsService.Settings.IdleTimeoutSeconds = (int)numIdleTimeoutSeconds.Value;
        _settingsService.Settings.AllowRemoteScreenView = chkAllowRemoteScreenView.Checked;
        _settingsService.Settings.EnableScheduledShutdown = chkEnableScheduledShutdown.Checked;
        _settingsService.Settings.ScheduledShutdownGraceSeconds = (int)numScheduledShutdownGraceSeconds.Value;
        _settingsService.Settings.AutoCheckUpdate = chkAutoCheckUpdate.Checked;
        _settingsService.Settings.UpdateCheckIntervalMinutes = (int)numUpdateInterval.Value;
        _settingsService.Settings.UpdateChannel = cmbUpdateChannel.SelectedIndex == 1 ? "beta" : "stable";

        _settingsService.SaveSettings();

        // 更新监控间隔和重新检查状态，使设置立即生效
        _monitorService.UpdateMonitorInterval();
        _monitorService.RecheckStatus();

        MessageBox.Show("设置已保存", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
}

}
