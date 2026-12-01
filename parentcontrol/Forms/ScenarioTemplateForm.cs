using System.Drawing;
using parentcontrol.Models;
using parentcontrol.Services;

namespace parentcontrol.Forms;

/// <summary>
/// 场景模板管理窗体
/// </summary>
public class ScenarioTemplateForm : Form
{
    private readonly SettingsService _settingsService;
    private ListBox _scenarioListBox = null!;
    private Panel _configPanel = null!;

    // Basic info controls
    private TextBox _txtName = null!;
    private TextBox _txtDescription = null!;
    private CheckBox _chkEnabled = null!;

    // Time limit controls
    private CheckBox _chkEnableDailyLimit = null!;
    private NumericUpDown _numMaxDailyMinutes = null!;
    private CheckBox _chkEnableTimeSlotLimit = null!;
    private ListView _timeSlotsListView = null!;

    // Action controls
    private ComboBox _cmbActionOnTimeLimit = null!;
    private NumericUpDown _numWarningSeconds = null!;
    private NumericUpDown _numActionDelaySeconds = null!;

    // Blocked apps controls
    private ListView _blockedAppsListView = null!;

    private TabControl _tabControl = null!;
    private ScenarioTemplate? _currentScenario;
    private bool _isUpdating;

    public ScenarioTemplateForm(SettingsService settingsService)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        InitializeComponents();
        LoadScenarios();
    }

    private void InitializeComponents()
    {
        Text = "场景模板管理";
        Size = new Size(1200, 700);
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        MaximizeBox = true;
        FormBorderStyle = FormBorderStyle.Sizable;

        // Use TableLayoutPanel for better layout control
        var tableLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2
        };
        tableLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200F));
        tableLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        tableLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));

        // Left panel with buttons and list
        var leftPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(5)
        };

        // Title
        var lblTitle = new Label
        {
            Text = "场景模板",
            Font = new Font(Font.FontFamily, 12, FontStyle.Bold),
            Location = new Point(5, 5),
            AutoSize = true
        };
        leftPanel.Controls.Add(lblTitle);

        // Buttons
        var btnAdd = new Button
        {
            Text = "添加场景",
            Width = 85,
            Height = 28,
            Location = new Point(5, 35)
        };
        btnAdd.Click += (s, e) => AddScenario();
        leftPanel.Controls.Add(btnAdd);

        var btnDelete = new Button
        {
            Text = "删除场景",
            Width = 85,
            Height = 28,
            Location = new Point(95, 35)
        };
        btnDelete.Click += (s, e) => DeleteScenario();
        leftPanel.Controls.Add(btnDelete);

        var btnActivate = new Button
        {
            Text = "激活场景",
            Width = 85,
            Height = 28,
            Location = new Point(5, 68)
        };
        btnActivate.Click += (s, e) => ActivateScenario();
        leftPanel.Controls.Add(btnActivate);

        var btnDeactivate = new Button
        {
            Text = "关闭场景",
            Width = 85,
            Height = 28,
            Location = new Point(95, 68)
        };
        btnDeactivate.Click += (s, e) => DeactivateScenario();
        leftPanel.Controls.Add(btnDeactivate);

        var lblActive = new Label
        {
            Text = "当前: 全局默认",
            ForeColor = Color.Green,
            Location = new Point(5, 100),
            AutoSize = true,
            Name = "lblActive"
        };
        leftPanel.Controls.Add(lblActive);

        // Scenario list
        _scenarioListBox = new ListBox
        {
            Location = new Point(5, 125),
            Size = new Size(190, 480),
            Font = new Font(Font.FontFamily, 10),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        _scenarioListBox.SelectedIndexChanged += (s, e) => OnScenarioSelected();
        leftPanel.Controls.Add(_scenarioListBox);

        tableLayout.Controls.Add(leftPanel, 0, 0);

        // Right panel (config)
        _configPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };

        // Tab control
        _tabControl = new TabControl
        {
            Dock = DockStyle.Fill
        };

        // Create tabs
        _tabControl.TabPages.Add(CreateBasicInfoTab());
        _tabControl.TabPages.Add(CreateTimeLimitTab());
        _tabControl.TabPages.Add(CreateActionTab());
        _tabControl.TabPages.Add(CreateBlockedAppsTab());

        _configPanel.Controls.Add(_tabControl);
        tableLayout.Controls.Add(_configPanel, 1, 0);

        // Bottom buttons panel
        var bottomPanel = new Panel
        {
            Dock = DockStyle.Fill
        };

        var btnSave = new Button
        {
            Text = "保存",
            Width = 100,
            Height = 35,
            Location = new Point(10, 8)
        };
        btnSave.Click += (s, e) => SaveCurrentScenario();
        bottomPanel.Controls.Add(btnSave);

        var btnClose = new Button
        {
            Text = "关闭",
            Width = 100,
            Height = 35,
            Location = new Point(120, 8),
            DialogResult = DialogResult.Cancel
        };
        bottomPanel.Controls.Add(btnClose);

        AcceptButton = btnSave;
        CancelButton = btnClose;

        tableLayout.SetColumnSpan(bottomPanel, 2);
        tableLayout.Controls.Add(bottomPanel, 0, 1);

        Controls.Add(tableLayout);

        UpdateActiveLabel();
    }

    private TabPage CreateBasicInfoTab()
    {
        var tab = new TabPage("基本信息")
        {
            Size = new Size(900, 500)
        };

        var lblName = new Label
        {
            Text = "场景名称:",
            Location = new Point(20, 20),
            AutoSize = true
        };
        tab.Controls.Add(lblName);

        _txtName = new TextBox
        {
            Location = new Point(120, 17),
            Width = 300,
            Name = "txtName"
        };
        tab.Controls.Add(_txtName);

        var lblDesc = new Label
        {
            Text = "场景描述:",
            Location = new Point(20, 55),
            AutoSize = true
        };
        tab.Controls.Add(lblDesc);

        _txtDescription = new TextBox
        {
            Location = new Point(120, 52),
            Width = 300,
            Height = 60,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Name = "txtDescription"
        };
        tab.Controls.Add(_txtDescription);

        _chkEnabled = new CheckBox
        {
            Text = "启用此场景",
            Location = new Point(120, 120),
            AutoSize = true,
            Name = "chkEnabled"
        };
        tab.Controls.Add(_chkEnabled);

        return tab;
    }

    private TabPage CreateTimeLimitTab()
    {
        var tab = new TabPage("时间限制")
        {
            Size = new Size(900, 500)
        };

        // Daily limit
        _chkEnableDailyLimit = new CheckBox
        {
            Text = "启用每日时长限制",
            Location = new Point(20, 20),
            AutoSize = true,
            Name = "chkEnableDailyLimit"
        };
        _chkEnableDailyLimit.CheckedChanged += (s, e) =>
        {
            _numMaxDailyMinutes.Enabled = _chkEnableDailyLimit.Checked;
        };
        tab.Controls.Add(_chkEnableDailyLimit);

        var lblMaxMinutes = new Label
        {
            Text = "每日最大使用时长（分钟）:",
            Location = new Point(80, 50),
            AutoSize = true
        };
        tab.Controls.Add(lblMaxMinutes);

        _numMaxDailyMinutes = new NumericUpDown
        {
            Location = new Point(280, 48),
            Width = 80,
            Minimum = 1,
            Maximum = 1440,
            Value = 120,
            Name = "numMaxDailyMinutes"
        };
        tab.Controls.Add(_numMaxDailyMinutes);

        // Time slot limit
        _chkEnableTimeSlotLimit = new CheckBox
        {
            Text = "启用时间段限制",
            Location = new Point(20, 85),
            AutoSize = true,
            Name = "chkEnableTimeSlotLimit"
        };
        _chkEnableTimeSlotLimit.CheckedChanged += (s, e) =>
        {
            _timeSlotsListView.Enabled = _chkEnableTimeSlotLimit.Checked;
        };
        tab.Controls.Add(_chkEnableTimeSlotLimit);

        // Time slots list
        _timeSlotsListView = new ListView
        {
            Location = new Point(20, 115),
            Size = new Size(600, 250),
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Enabled = false,
            Name = "timeSlotsListView"
        };
        _timeSlotsListView.Columns.Add("开始时间", 80);
        _timeSlotsListView.Columns.Add("结束时间", 80);
        _timeSlotsListView.Columns.Add("适用日期", 150);
        _timeSlotsListView.Columns.Add("描述", 200);
        _timeSlotsListView.Columns.Add("操作", 80);

        var btnAddSlot = new Button
        {
            Text = "添加时段",
            Width = 80,
            Height = 25,
            Location = new Point(20, 375)
        };
        btnAddSlot.Click += (s, e) => AddTimeSlot();
        tab.Controls.Add(btnAddSlot);

        var btnRemoveSlot = new Button
        {
            Text = "删除时段",
            Width = 80,
            Height = 25,
            Location = new Point(110, 375)
        };
        btnRemoveSlot.Click += (s, e) => RemoveTimeSlot();
        tab.Controls.Add(btnRemoveSlot);

        var btnEditSlot = new Button
        {
            Text = "编辑时段",
            Width = 80,
            Height = 25,
            Location = new Point(200, 375)
        };
        btnEditSlot.Click += (s, e) => EditTimeSlot();
        tab.Controls.Add(btnEditSlot);

        tab.Controls.Add(_timeSlotsListView);

        return tab;
    }

    private TabPage CreateActionTab()
    {
        var tab = new TabPage("执行操作")
        {
            Size = new Size(900, 500)
        };

        var lblAction = new Label
        {
            Text = "超时后执行操作:",
            Location = new Point(20, 20),
            AutoSize = true
        };
        tab.Controls.Add(lblAction);

        _cmbActionOnTimeLimit = new ComboBox
        {
            Location = new Point(150, 17),
            Width = 150,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Name = "cmbActionOnTimeLimit"
        };
        _cmbActionOnTimeLimit.Items.Add(new ComboBoxItem("锁定屏幕", TimeLimitAction.LockScreen));
        _cmbActionOnTimeLimit.Items.Add(new ComboBoxItem("关机", TimeLimitAction.Shutdown));
        _cmbActionOnTimeLimit.SelectedIndex = 0;
        tab.Controls.Add(_cmbActionOnTimeLimit);

        var lblWarning = new Label
        {
            Text = "超时前提醒时间（秒）:",
            Location = new Point(20, 60),
            AutoSize = true
        };
        tab.Controls.Add(lblWarning);

        _numWarningSeconds = new NumericUpDown
        {
            Location = new Point(200, 58),
            Width = 80,
            Minimum = 0,
            Maximum = 600,
            Value = 60,
            Name = "numWarningSeconds"
        };
        tab.Controls.Add(_numWarningSeconds);

        var lblDelay = new Label
        {
            Text = "超时后延迟执行时间（秒）:",
            Location = new Point(20, 100),
            AutoSize = true
        };
        tab.Controls.Add(lblDelay);

        _numActionDelaySeconds = new NumericUpDown
        {
            Location = new Point(220, 98),
            Width = 80,
            Minimum = 0,
            Maximum = 3600,
            Value = 60,
            Name = "numActionDelaySeconds"
        };
        tab.Controls.Add(_numActionDelaySeconds);

        var lblNote = new Label
        {
            Text = "提示: 延迟时间为0表示立即执行，不弹窗倒计时",
            Location = new Point(20, 140),
            ForeColor = Color.Gray,
            AutoSize = true
        };
        tab.Controls.Add(lblNote);

        return tab;
    }

    private TabPage CreateBlockedAppsTab()
    {
        var tab = new TabPage("禁用应用")
        {
            Size = new Size(900, 500)
        };

        var lblInfo = new Label
        {
            Text = "场景特定的禁用应用列表（可设置时间段）:",
            Location = new Point(20, 15),
            AutoSize = true
        };
        tab.Controls.Add(lblInfo);

        // Blocked apps list
        _blockedAppsListView = new ListView
        {
            Location = new Point(20, 40),
            Size = new Size(600, 300),
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Name = "blockedAppsListView"
        };
        _blockedAppsListView.Columns.Add("应用名称", 150);
        _blockedAppsListView.Columns.Add("进程名", 100);
        _blockedAppsListView.Columns.Add("时间段限制", 150);
        _blockedAppsListView.Columns.Add("已阻止次数", 80);
        _blockedAppsListView.Columns.Add("启用", 50);
        _blockedAppsListView.Columns.Add("操作", 60);

        tab.Controls.Add(_blockedAppsListView);

        var btnAdd = new Button
        {
            Text = "添加应用",
            Width = 90,
            Height = 30,
            Location = new Point(20, 350)
        };
        btnAdd.Click += (s, e) => AddBlockedApp();
        tab.Controls.Add(btnAdd);

        var btnAddFromUsage = new Button
        {
            Text = "从统计添加",
            Width = 100,
            Height = 30,
            Location = new Point(120, 350)
        };
        btnAddFromUsage.Click += (s, e) => AddBlockedAppFromUsage();
        tab.Controls.Add(btnAddFromUsage);

        var btnRemove = new Button
        {
            Text = "删除应用",
            Width = 90,
            Height = 30,
            Location = new Point(230, 350)
        };
        btnRemove.Click += (s, e) => RemoveBlockedApp();
        tab.Controls.Add(btnRemove);

        var btnEditTimeSlots = new Button
        {
            Text = "配置时间段",
            Width = 100,
            Height = 30,
            Location = new Point(330, 350)
        };
        btnEditTimeSlots.Click += (s, e) => EditBlockedAppTimeSlots();
        tab.Controls.Add(btnEditTimeSlots);

        return tab;
    }

    private void LoadScenarios()
    {
        _scenarioListBox.Items.Clear();
        foreach (var scenario in _settingsService.Settings.ScenarioTemplates)
        {
            _scenarioListBox.Items.Add(new ScenarioListItem(scenario));
        }
        UpdateActiveLabel();
    }

    private void UpdateActiveLabel()
    {
        var lbl = _configPanel.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<Label>())
            .FirstOrDefault(l => l.Name == "lblActive");
        if (lbl != null)
        {
            var active = _settingsService.GetActiveScenario();
            lbl.Text = active != null ? $"当前: {active.Name}" : "当前: 全局默认";
            lbl.ForeColor = active != null ? Color.Blue : Color.Green;
        }
    }

    private void OnScenarioSelected()
    {
        if (_scenarioListBox.SelectedItem is ScenarioListItem item)
        {
            _currentScenario = item.Scenario;
            LoadScenarioToUI(_currentScenario);
        }
        else
        {
            _currentScenario = null;
            ClearUI();
        }
    }

    private void LoadScenarioToUI(ScenarioTemplate scenario)
    {
        _isUpdating = true;

        // Basic info
        _txtName.Text = scenario.Name;
        _txtDescription.Text = scenario.Description ?? string.Empty;
        _chkEnabled.Checked = scenario.IsEnabled;

        // Time limit
        _chkEnableDailyLimit.Checked = scenario.EnableDailyLimit;
        _numMaxDailyMinutes.Value = SettingsNormalizer.ClampDailyMinutes(scenario.MaxDailyMinutes);
        _numMaxDailyMinutes.Enabled = scenario.EnableDailyLimit;
        _chkEnableTimeSlotLimit.Checked = scenario.EnableTimeSlotLimit;
        _timeSlotsListView.Enabled = scenario.EnableTimeSlotLimit;

        // Load time slots
        _timeSlotsListView.Items.Clear();
        foreach (var slot in scenario.AllowedTimeSlots)
        {
            var item = new ListViewItem(slot.StartTime.ToString("HH:mm"));
            item.SubItems.Add(slot.EndTime.ToString("HH:mm"));
            item.SubItems.Add(FormatDaysOfWeek(slot.DaysOfWeek));
            item.SubItems.Add(slot.Description);
            item.SubItems.Add("删除");
            item.Tag = slot;
            _timeSlotsListView.Items.Add(item);
        }

        // Action
        _cmbActionOnTimeLimit.SelectedIndex = scenario.ActionOnTimeLimit == TimeLimitAction.LockScreen ? 0 : 1;
        _numWarningSeconds.Value = SettingsNormalizer.ClampWarningSeconds(scenario.TimeLimitWarningSeconds);
        _numActionDelaySeconds.Value = SettingsNormalizer.ClampActionDelaySeconds(scenario.TimeLimitActionDelaySeconds);

        // Blocked apps
        _blockedAppsListView.Items.Clear();
        foreach (var app in scenario.BlockedApps)
        {
            var item = new ListViewItem(app.Name);
            item.SubItems.Add(app.ProcessName);
            item.SubItems.Add(app.EnableBlockTimeSlots ? FormatTimeSlots(app.BlockTimeSlots) : "全天");
            item.SubItems.Add(app.BlockCount.ToString());
            item.SubItems.Add(app.IsEnabled ? "是" : "否");
            item.SubItems.Add("删除");
            item.Tag = app;
            _blockedAppsListView.Items.Add(item);
        }

        _isUpdating = false;
    }

    private void ClearUI()
    {
        _isUpdating = true;
        _txtName.Text = string.Empty;
        _txtDescription.Text = string.Empty;
        _chkEnabled.Checked = true;
        _chkEnableDailyLimit.Checked = true;
        _numMaxDailyMinutes.Value = 120;
        _chkEnableTimeSlotLimit.Checked = false;
        _timeSlotsListView.Items.Clear();
        _cmbActionOnTimeLimit.SelectedIndex = 0;
        _numWarningSeconds.Value = 60;
        _numActionDelaySeconds.Value = 60;
        _blockedAppsListView.Items.Clear();
        _isUpdating = false;
    }

    private void AddScenario()
    {
        var scenario = new ScenarioTemplate
        {
            Name = $"新场景 {_settingsService.Settings.ScenarioTemplates.Count + 1}",
            AllowedTimeSlots = new List<TimeSlot>
            {
                new() { StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(22, 0), Description = "默认时段" }
            }
        };
        _settingsService.AddScenario(scenario);
        LoadScenarios();
        _scenarioListBox.SelectedIndex = _scenarioListBox.Items.Count - 1;
    }

    private void DeleteScenario()
    {
        if (_currentScenario == null) return;

        var result = MessageBox.Show(
            $"确定要删除场景 \"{_currentScenario.Name}\" 吗？",
            "确认删除",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (result == DialogResult.Yes)
        {
            _settingsService.DeleteScenario(_currentScenario.Id);
            LoadScenarios();
            _currentScenario = null;
            ClearUI();
        }
    }

    private void ActivateScenario()
    {
        if (_currentScenario == null) return;

        _settingsService.ActivateScenario(_currentScenario.Id);
        UpdateActiveLabel();
        MessageBox.Show($"已激活场景: {_currentScenario.Name}", "激活成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void DeactivateScenario()
    {
        var activeScenario = _settingsService.GetActiveScenario();
        if (activeScenario == null)
        {
            MessageBox.Show("当前没有激活的场景", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var result = MessageBox.Show(
            $"确定要关闭场景 \"{activeScenario.Name}\" 并切换回全局默认配置吗？",
            "确认关闭场景",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (result == DialogResult.Yes)
        {
            _settingsService.ActivateScenario(null); // null 表示使用默认配置
            UpdateActiveLabel();
            MessageBox.Show("已切换回全局默认配置", "关闭成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void SaveCurrentScenario()
    {
        if (_currentScenario == null)
        {
            MessageBox.Show("请先选择一个场景", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Validate
        if (string.IsNullOrWhiteSpace(_txtName.Text))
        {
            MessageBox.Show("请输入场景名称", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _tabControl.SelectedIndex = 0;
            _txtName.Focus();
            return;
        }

        // Save basic info
        _currentScenario.Name = _txtName.Text.Trim();
        _currentScenario.Description = _txtDescription.Text.Trim();
        _currentScenario.IsEnabled = _chkEnabled.Checked;

        // Save time limit
        _currentScenario.EnableDailyLimit = _chkEnableDailyLimit.Checked;
        _currentScenario.MaxDailyMinutes = (int)_numMaxDailyMinutes.Value;
        _currentScenario.EnableTimeSlotLimit = _chkEnableTimeSlotLimit.Checked;

        // Save action
        if (_cmbActionOnTimeLimit.SelectedItem is ComboBoxItem actionItem)
        {
            _currentScenario.ActionOnTimeLimit = (TimeLimitAction)actionItem.Value;
        }
        _currentScenario.TimeLimitWarningSeconds = (int)_numWarningSeconds.Value;
        _currentScenario.TimeLimitActionDelaySeconds = (int)_numActionDelaySeconds.Value;

        _settingsService.UpdateScenario(_currentScenario);
        LoadScenarios();
        MessageBox.Show("保存成功", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void AddTimeSlot()
    {
        if (_currentScenario == null) return;

        var slot = new TimeSlot
        {
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(22, 0),
            Description = "新时段"
        };

        _currentScenario.AllowedTimeSlots.Add(slot);
        var item = new ListViewItem(slot.StartTime.ToString("HH:mm"));
        item.SubItems.Add(slot.EndTime.ToString("HH:mm"));
        item.SubItems.Add(FormatDaysOfWeek(slot.DaysOfWeek));
        item.SubItems.Add(slot.Description);
        item.SubItems.Add("删除");
        item.Tag = slot;
        _timeSlotsListView.Items.Add(item);
    }

    private void RemoveTimeSlot()
    {
        if (_currentScenario == null) return;

        foreach (ListViewItem item in _timeSlotsListView.SelectedItems)
        {
            if (item.Tag is TimeSlot slot)
            {
                _currentScenario.AllowedTimeSlots.Remove(slot);
            }
            _timeSlotsListView.Items.Remove(item);
        }
    }

    private void EditTimeSlot()
    {
        if (_currentScenario == null) return;

        if (_timeSlotsListView.SelectedItems.Count == 0)
        {
            MessageBox.Show("请先选择一个时段", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (_timeSlotsListView.SelectedItems[0].Tag is not TimeSlot slot) return;

        // 创建编辑对话框
        var form = new Form
        {
            Text = "编辑时段",
            Size = new Size(400, 350),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var lblStart = new Label { Text = "开始时间:", Location = new Point(20, 20), AutoSize = true };
        var dtpStart = new DateTimePicker
        {
            Location = new Point(120, 17),
            Size = new Size(100, 25),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Value = DateTime.Today.Add(slot.StartTime.ToTimeSpan())
        };

        var lblEnd = new Label { Text = "结束时间:", Location = new Point(20, 55), AutoSize = true };
        var dtpEnd = new DateTimePicker
        {
            Location = new Point(120, 52),
            Size = new Size(100, 25),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Value = DateTime.Today.Add(slot.EndTime.ToTimeSpan())
        };

        var lblDesc = new Label { Text = "描述:", Location = new Point(20, 90), AutoSize = true };
        var txtDesc = new TextBox
        {
            Location = new Point(120, 87),
            Size = new Size(200, 25),
            Text = slot.Description
        };

        var lblDays = new Label { Text = "适用日期:", Location = new Point(20, 125), AutoSize = true };
        var lstDays = new CheckedListBox
        {
            Location = new Point(120, 125),
            Size = new Size(120, 120),
            CheckOnClick = true
        };
        lstDays.Items.AddRange(new object[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" });
        for (int i = 0; i < 7; i++)
        {
            lstDays.SetItemChecked(i, slot.DaysOfWeek.Contains(i));
        }

        var btnOk = new Button { Text = "确定", DialogResult = DialogResult.OK, Location = new Point(120, 260), Width = 80 };
        var btnCancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(220, 260), Width = 80 };

        form.Controls.AddRange(new Control[] { lblStart, dtpStart, lblEnd, dtpEnd, lblDesc, txtDesc, lblDays, lstDays, btnOk, btnCancel });
        form.AcceptButton = btnOk;
        form.CancelButton = btnCancel;

        if (form.ShowDialog(this) == DialogResult.OK)
        {
            // 更新时间槽
            slot.StartTime = TimeOnly.FromDateTime(dtpStart.Value);
            slot.EndTime = TimeOnly.FromDateTime(dtpEnd.Value);
            slot.Description = txtDesc.Text;
            slot.DaysOfWeek = new List<int>();
            for (int i = 0; i < lstDays.Items.Count; i++)
            {
                if (lstDays.GetItemChecked(i))
                {
                    slot.DaysOfWeek.Add(i);
                }
            }

            // 更新列表显示
            var item = _timeSlotsListView.SelectedItems[0];
            item.SubItems[0].Text = slot.StartTime.ToString("HH:mm");
            item.SubItems[1].Text = slot.EndTime.ToString("HH:mm");
            item.SubItems[2].Text = FormatDaysOfWeek(slot.DaysOfWeek);
            item.SubItems[3].Text = slot.Description;
        }
    }

    private void AddBlockedApp()
    {
        if (_currentScenario == null)
        {
            MessageBox.Show("请先选择一个场景", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Use a simple input dialog
        var form = new Form
        {
            Text = "添加禁用应用",
            Size = new Size(400, 200),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var lblName = new Label { Text = "应用名称:", Location = new Point(20, 20) };
        var txtName = new TextBox { Location = new Point(120, 17), Width = 240 };

        var lblProcess = new Label { Text = "进程名称:", Location = new Point(20, 55) };
        var txtProcess = new TextBox { Location = new Point(120, 52), Width = 240 };

        var btnOk = new Button { Text = "确定", DialogResult = DialogResult.OK, Location = new Point(120, 100) };
        var btnCancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(220, 100) };

        form.Controls.AddRange(new Control[] { lblName, txtName, lblProcess, txtProcess, btnOk, btnCancel });
        form.AcceptButton = btnOk;
        form.CancelButton = btnCancel;

        if (form.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(txtProcess.Text))
        {
            var processName = SettingsNormalizer.NormalizeProcessName(txtProcess.Text);
            var app = new BlockedAppInScenario
            {
                Name = string.IsNullOrWhiteSpace(txtName.Text) ? processName : txtName.Text.Trim(),
                ProcessName = processName,
                IsEnabled = true
            };
            _currentScenario.BlockedApps.Add(app);

            var item = new ListViewItem(app.Name);
            item.SubItems.Add(app.ProcessName);
            item.SubItems.Add("全天");
            item.SubItems.Add("0");
            item.SubItems.Add("是");
            item.SubItems.Add("删除");
            item.Tag = app;
            _blockedAppsListView.Items.Add(item);
        }
    }

    private void RemoveBlockedApp()
    {
        if (_currentScenario == null) return;

        foreach (ListViewItem item in _blockedAppsListView.SelectedItems)
        {
            if (item.Tag is BlockedAppInScenario app)
            {
                _currentScenario.BlockedApps.Remove(app);
            }
            _blockedAppsListView.Items.Remove(item);
        }
    }

    private void AddBlockedAppFromUsage()
    {
        if (_currentScenario == null)
        {
            MessageBox.Show("请先选择一个场景", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // 创建应用选择对话框
        var form = new Form
        {
            Text = "从应用统计添加",
            Size = new Size(700, 500),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.Sizable,
            MinimizeBox = false,
            MaximizeBox = true
        };

        var lblInfo = new Label
        {
            Text = "选择要添加到禁用列表的应用（可多选）：",
            Location = new Point(20, 15),
            AutoSize = true
        };
        form.Controls.Add(lblInfo);

        // 应用列表
        var listView = new ListView
        {
            Location = new Point(20, 40),
            Size = new Size(640, 340),
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        listView.Columns.Add("应用名称", 200);
        listView.Columns.Add("进程名", 150);
        listView.Columns.Add("总时长", 100);
        listView.Columns.Add("前台", 80);
        listView.Columns.Add("后台", 80);

        // 加载应用使用数据
        var usage = _settingsService.Usage;
        var sortedApps = usage.AppUsages
            .OrderByDescending(a => a.TotalSeconds)
            .ToList();

        foreach (var app in sortedApps)
        {
            var item = new ListViewItem(app.AppName);
            item.SubItems.Add(app.ProcessName);
            item.SubItems.Add(FormatDuration(app.TotalSeconds));
            item.SubItems.Add(FormatDuration(app.ForegroundSeconds));
            item.SubItems.Add(FormatDuration(app.BackgroundSeconds));
            item.Tag = app;
            listView.Items.Add(item);
        }

        form.Controls.Add(listView);

        // 按钮
        var btnOk = new Button
        {
            Text = "添加选中",
            Width = 100,
            Height = 30,
            Location = new Point(20, 400),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };
        btnOk.Click += (s, e) =>
        {
            if (listView.SelectedItems.Count == 0)
            {
                MessageBox.Show("请至少选择一个应用", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int addedCount = 0;
            foreach (ListViewItem selectedItem in listView.SelectedItems)
            {
                if (selectedItem.Tag is AppUsageItem appUsage)
                {
                    // 检查是否已存在
                    var existing = _currentScenario.BlockedApps.FirstOrDefault(a =>
                        a.ProcessName.Equals(appUsage.ProcessName, StringComparison.OrdinalIgnoreCase));
                    if (existing == null)
                    {
                        var app = new BlockedAppInScenario
                        {
                            Name = appUsage.AppName,
                            ProcessName = appUsage.ProcessName,
                            ExecutablePath = appUsage.ExecutablePath,
                            IsEnabled = true
                        };
                        _currentScenario.BlockedApps.Add(app);

                        // 添加到列表视图
                        var item = new ListViewItem(app.Name);
                        item.SubItems.Add(app.ProcessName);
                        item.SubItems.Add(app.EnableBlockTimeSlots ? "特定时段" : "全天");
                        item.SubItems.Add(app.BlockCount.ToString());
                        item.SubItems.Add(app.IsEnabled ? "是" : "否");
                        item.SubItems.Add("删除");
                        item.Tag = app;
                        _blockedAppsListView.Items.Add(item);

                        addedCount++;
                    }
                }
            }

            MessageBox.Show($"已添加 {addedCount} 个应用到禁用列表", "添加成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            form.DialogResult = DialogResult.OK;
            form.Close();
        };
        form.Controls.Add(btnOk);

        var btnCancel = new Button
        {
            Text = "取消",
            Width = 100,
            Height = 30,
            Location = new Point(140, 400),
            DialogResult = DialogResult.Cancel,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };
        form.Controls.Add(btnCancel);

        form.AcceptButton = btnOk;
        form.CancelButton = btnCancel;

        form.ShowDialog(this);
    }

    private void EditBlockedAppTimeSlots()
    {
        if (_currentScenario == null || _blockedAppsListView.SelectedItems.Count == 0)
        {
            MessageBox.Show("请先选择一个应用", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (_blockedAppsListView.SelectedItems[0].Tag is BlockedAppInScenario app)
        {
            var form = new TimeSlotEditForm(app.BlockTimeSlots);
            if (form.ShowDialog(this) == DialogResult.OK)
            {
                app.EnableBlockTimeSlots = form.EnableTimeSlots;
                app.BlockTimeSlots = form.TimeSlots;

                // Update list view
                var item = _blockedAppsListView.SelectedItems[0];
                item.SubItems[2].Text = app.EnableBlockTimeSlots ? FormatTimeSlots(app.BlockTimeSlots) : "全天";
            }
        }
    }

    private static string FormatDaysOfWeek(List<int> days)
    {
        var dayNames = new[] { "日", "一", "二", "三", "四", "五", "六" };
        var ordered = days.OrderBy(d => d).ToList();
        if (ordered.Count == 7) return "每天";
        if (ordered.SequenceEqual(new[] { 1, 2, 3, 4, 5 })) return "工作日";
        if (ordered.SequenceEqual(new[] { 0, 6 })) return "周末";
        return string.Join(",", ordered.Select(d => dayNames[d]));
    }

    private static string FormatDuration(int seconds)
    {
        var hours = seconds / 3600;
        var minutes = (seconds % 3600) / 60;
        if (hours > 0)
        {
            return $"{hours}小时{minutes}分";
        }
        return $"{minutes}分钟";
    }

    private static string FormatTimeSlots(List<TimeSlot> slots)
    {
        if (slots.Count == 0) return "无";
        return string.Join(", ", slots.Select(s => $"{s.StartTime:HH:mm}-{s.EndTime:HH:mm}"));
    }

    private class ScenarioListItem
    {
        public ScenarioTemplate Scenario { get; }

        public ScenarioListItem(ScenarioTemplate scenario)
        {
            Scenario = scenario;
        }

        public override string ToString()
        {
            return Scenario.Name + (Scenario.IsEnabled ? "" : " (已禁用)");
        }
    }

    private class ComboBoxItem
    {
        public string Text { get; }
        public object Value { get; }

        public ComboBoxItem(string text, object value)
        {
            Text = text;
            Value = value;
        }

        public override string ToString() => Text;
    }
}

/// <summary>
/// 时间段编辑表单
/// </summary>
public class TimeSlotEditForm : Form
{
    private ListView _timeSlotsListView = null!;
    private CheckBox _chkEnableTimeSlots = null!;
    public bool EnableTimeSlots { get; private set; }
    public List<TimeSlot> TimeSlots { get; } = new();

    public TimeSlotEditForm(List<TimeSlot> existingSlots)
    {
        Text = "配置禁用时间段";
        Size = new Size(500, 400);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        _chkEnableTimeSlots = new CheckBox
        {
            Text = "启用时间段限制（仅在指定时间段内禁用）",
            Location = new Point(20, 20),
            AutoSize = true
        };
        _chkEnableTimeSlots.CheckedChanged += (s, e) =>
        {
            _timeSlotsListView.Enabled = _chkEnableTimeSlots.Checked;
        };
        Controls.Add(_chkEnableTimeSlots);

        // Time slots list
        _timeSlotsListView = new ListView
        {
            Location = new Point(20, 50),
            Size = new Size(440, 220),
            View = View.Details,
            FullRowSelect = true,
            GridLines = true
        };
        _timeSlotsListView.Columns.Add("开始时间", 80);
        _timeSlotsListView.Columns.Add("结束时间", 80);
        _timeSlotsListView.Columns.Add("适用日期", 150);
        _timeSlotsListView.Columns.Add("描述", 120);

        // Load existing slots
        if (existingSlots.Count > 0)
        {
            _chkEnableTimeSlots.Checked = true;
            foreach (var slot in existingSlots)
            {
                var item = new ListViewItem(slot.StartTime.ToString("HH:mm"));
                item.SubItems.Add(slot.EndTime.ToString("HH:mm"));
                item.SubItems.Add(FormatDaysOfWeek(slot.DaysOfWeek));
                item.SubItems.Add(slot.Description);
                item.Tag = slot;
                _timeSlotsListView.Items.Add(item);
                TimeSlots.Add(slot);
            }
        }
        else
        {
            _chkEnableTimeSlots.Checked = false;
        }
        _timeSlotsListView.Enabled = _chkEnableTimeSlots.Checked;

        Controls.Add(_timeSlotsListView);

        var btnAdd = new Button
        {
            Text = "添加时段",
            Width = 80,
            Height = 30,
            Location = new Point(20, 280)
        };
        btnAdd.Click += (s, e) => AddTimeSlot();
        Controls.Add(btnAdd);

        var btnRemove = new Button
        {
            Text = "删除时段",
            Width = 80,
            Height = 30,
            Location = new Point(110, 280)
        };
        btnRemove.Click += (s, e) => RemoveTimeSlot();
        Controls.Add(btnRemove);

        var btnOk = new Button
        {
            Text = "确定",
            Width = 80,
            Height = 30,
            Location = new Point(200, 320),
            DialogResult = DialogResult.OK
        };
        Controls.Add(btnOk);

        var btnCancel = new Button
        {
            Text = "取消",
            Width = 80,
            Height = 30,
            Location = new Point(290, 320),
            DialogResult = DialogResult.Cancel
        };
        Controls.Add(btnCancel);

        AcceptButton = btnOk;
        CancelButton = btnCancel;
    }

    private void AddTimeSlot()
    {
        var slot = new TimeSlot
        {
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(22, 0),
            Description = "新时段"
        };
        TimeSlots.Add(slot);

        var item = new ListViewItem(slot.StartTime.ToString("HH:mm"));
        item.SubItems.Add(slot.EndTime.ToString("HH:mm"));
        item.SubItems.Add(FormatDaysOfWeek(slot.DaysOfWeek));
        item.SubItems.Add(slot.Description);
        item.Tag = slot;
        _timeSlotsListView.Items.Add(item);
    }

    private void RemoveTimeSlot()
    {
        foreach (ListViewItem item in _timeSlotsListView.SelectedItems)
        {
            if (item.Tag is TimeSlot slot)
            {
                TimeSlots.Remove(slot);
            }
            _timeSlotsListView.Items.Remove(item);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.OK)
        {
            EnableTimeSlots = _chkEnableTimeSlots.Checked;
        }
        base.OnFormClosing(e);
    }

    private static string FormatDaysOfWeek(List<int> days)
    {
        var dayNames = new[] { "日", "一", "二", "三", "四", "五", "六" };
        var ordered = days.OrderBy(d => d).ToList();
        if (ordered.Count == 7) return "每天";
        if (ordered.SequenceEqual(new[] { 1, 2, 3, 4, 5 })) return "工作日";
        if (ordered.SequenceEqual(new[] { 0, 6 })) return "周末";
        return string.Join(",", ordered.Select(d => dayNames[d]));
    }
}