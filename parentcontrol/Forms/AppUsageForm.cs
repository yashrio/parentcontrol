using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using parentcontrol.Models;
using parentcontrol.Services;

namespace parentcontrol.Forms
{
    /// <summary>
    /// 应用使用统计窗体
    /// </summary>
    public class AppUsageForm : Form
    {
        private readonly SettingsService _settingsService;
        private ListView _appListView = null!;
        private System.Windows.Forms.Timer _refreshTimer = null!;
        private Button _btnRefresh = null!;
        private Button _btnHistory = null!;
        private Button _btnAddToBlocked = null!;
        private DateTimePicker _datePicker = null!;
        private Label _lblSummary = null!;
        private Label _lblDate = null!;
        private ContextMenuStrip _contextMenu = null!;
        private bool _isHistoryMode = false;

        public AppUsageForm(SettingsService settingsService)
        {
            _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
            InitializeComponents();
            RefreshData();
        }

        private void InitializeComponents()
        {
            Text = "应用使用统计";
            Size = new Size(800, 600);
            StartPosition = FormStartPosition.CenterScreen;
            MinimizeBox = false;
            MaximizeBox = true;
            FormBorderStyle = FormBorderStyle.Sizable;

            // Top panel with date picker and buttons
            var topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 45
            };

            // Date picker
            _lblDate = new Label
            {
                Text = "日期:",
                Location = new Point(10, 12),
                AutoSize = true
            };
            topPanel.Controls.Add(_lblDate);

            _datePicker = new DateTimePicker
            {
                Location = new Point(50, 8),
                Width = 120,
                Format = DateTimePickerFormat.Short,
                MaxDate = DateTime.Today,
                Value = DateTime.Today
            };
            _datePicker.ValueChanged += (s, e) => OnDateChanged();
            topPanel.Controls.Add(_datePicker);

            // History button
            _btnHistory = new Button
            {
                Text = "查看历史",
                Width = 90,
                Height = 30,
                Location = new Point(180, 8)
            };
            _btnHistory.Click += (s, e) => ToggleHistoryMode();
            topPanel.Controls.Add(_btnHistory);

            // Refresh button
            _btnRefresh = new Button
            {
                Text = "刷新",
                Width = 70,
                Height = 30,
                Location = new Point(280, 8)
            };
            _btnRefresh.Click += (s, e) => RefreshData();
            topPanel.Controls.Add(_btnRefresh);

            Controls.Add(topPanel);

            // Summary label
            _lblSummary = new Label
            {
                Dock = DockStyle.Top,
                Height = 40,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 5, 0, 5),
                Font = new Font(Font.FontFamily, 10, FontStyle.Regular)
            };
            Controls.Add(_lblSummary);

            // Button panel at bottom
            var buttonPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 50
            };

            _btnAddToBlocked = new Button
            {
                Text = "添加到禁用列表",
                Width = 120,
                Height = 35,
                Location = new Point(10, 8)
            };
            _btnAddToBlocked.Click += (s, e) => AddSelectedToBlockedList();
            buttonPanel.Controls.Add(_btnAddToBlocked);

            var btnClose = new Button
            {
                Text = "关闭",
                Width = 100,
                Height = 35,
                Location = new Point(140, 8),
                DialogResult = DialogResult.Cancel
            };
            buttonPanel.Controls.Add(btnClose);

            Controls.Add(buttonPanel);

            // ListView container panel with padding
            var listContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 85, 0, 0)
            };

            // ListView in the middle
            _appListView = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false
            };

            _appListView.Columns.Add("排名", 50, HorizontalAlignment.Center);
            _appListView.Columns.Add("应用名称", 200, HorizontalAlignment.Left);
            _appListView.Columns.Add("进程名", 100, HorizontalAlignment.Left);
            _appListView.Columns.Add("前台时长", 80, HorizontalAlignment.Center);
            _appListView.Columns.Add("后台时长", 80, HorizontalAlignment.Center);
            _appListView.Columns.Add("总时长", 80, HorizontalAlignment.Center);
            _appListView.Columns.Add("状态", 60, HorizontalAlignment.Center);
            _appListView.Columns.Add("首次使用", 110, HorizontalAlignment.Center);

            // Context menu
            _contextMenu = new ContextMenuStrip();
            var addToBlockedItem = new ToolStripMenuItem("添加到禁用列表");
            addToBlockedItem.Click += (s, e) => AddSelectedToBlockedList();

            var copyNameItem = new ToolStripMenuItem("复制应用名称");
            copyNameItem.Click += (s, e) => CopyAppName();
            var copyProcessItem = new ToolStripMenuItem("复制进程名称");
            copyProcessItem.Click += (s, e) => CopyProcessName();

            _contextMenu.Items.Add(addToBlockedItem);
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add(copyNameItem);
            _contextMenu.Items.Add(copyProcessItem);

            _appListView.ContextMenuStrip = _contextMenu;
            _appListView.MouseUp += (s, e) =>
            {
                if (e.Button == MouseButtons.Right && _appListView.SelectedItems.Count > 0)
                {
                    addToBlockedItem.Enabled = true;
                }
            };

            listContainer.Controls.Add(_appListView);
            Controls.Add(listContainer);

            // Auto-refresh timer (every 5 seconds) - only for today
            _refreshTimer = new System.Windows.Forms.Timer { Interval = 5000 };
            _refreshTimer.Tick += (s, e) =>
            {
                if (!_isHistoryMode)
                {
                    RefreshData();
                }
            };
            _refreshTimer.Start();
        }

        private void OnDateChanged()
        {
            var selectedDate = _datePicker.Value.Date;
            var today = DateTime.Today;

            _isHistoryMode = selectedDate < today;
            UpdateUIState();
            RefreshData();
        }

        private void ToggleHistoryMode()
        {
            if (_isHistoryMode)
            {
                // Switch back to today
                _datePicker.Value = DateTime.Today;
                _isHistoryMode = false;
            }
            else
            {
                // Open history picker dialog
                using var dialog = new HistoryPickerDialog(_settingsService);
                if (dialog.ShowDialog(this) == DialogResult.OK && dialog.SelectedDate.HasValue)
                {
                    _datePicker.Value = dialog.SelectedDate.Value;
                    _isHistoryMode = dialog.SelectedDate.Value < DateTime.Today;
                }
            }
            UpdateUIState();
            RefreshData();
        }

        private void UpdateUIState()
        {
            if (_isHistoryMode)
            {
                _btnHistory.Text = "返回今天";
                _lblDate.Text = "历史日期:";
                Text = $"应用使用统计 - {_datePicker.Value:yyyy-MM-dd} (历史)";
            }
            else
            {
                _btnHistory.Text = "查看历史";
                _lblDate.Text = "日期:";
                Text = "应用使用统计 - 今日";
            }
        }

        private void RefreshData()
        {
            if (InvokeRequired)
            {
                Invoke(new Action(RefreshData));
                return;
            }

            _appListView.Items.Clear();

            DailyUsageRecord usage;

            if (_isHistoryMode)
            {
                // Load historical data
                var selectedDate = DateOnly.FromDateTime(_datePicker.Value);
                usage = _settingsService.GetUsageByDate(selectedDate) ?? new DailyUsageRecord { Date = selectedDate };
            }
            else
            {
                // Use today's data
                usage = _settingsService.Usage;
            }

            var sortedApps = usage.AppUsages
                .OrderByDescending(a => a.TotalSeconds)
                .ToList();

            int rank = 1;
            foreach (var app in sortedApps)
            {
                var item = new ListViewItem(rank.ToString());
                item.SubItems.Add(app.AppName);
                item.SubItems.Add(app.ProcessName);
                item.SubItems.Add(app.FormattedForegroundUsage);
                item.SubItems.Add(app.FormattedBackgroundUsage);
                item.SubItems.Add(app.FormattedUsage);
                item.SubItems.Add(app.IsActive && !_isHistoryMode ? "活跃" : "-");
                item.SubItems.Add(app.FirstStartTime.ToString("MM-dd HH:mm"));

                if (app.IsActive && !_isHistoryMode)
                {
                    item.BackColor = Color.LightGreen;
                    item.ForeColor = Color.DarkGreen;
                }
                else if (rank % 2 == 0)
                {
                    item.BackColor = Color.WhiteSmoke;
                }

                _appListView.Items.Add(item);
                rank++;
            }

            // Update summary
            int totalApps = sortedApps.Count;
            int activeApps = _isHistoryMode ? 0 : sortedApps.Count(a => a.IsActive);
            int totalSeconds = sortedApps.Sum(a => a.TotalSeconds);
            int totalForegroundSeconds = sortedApps.Sum(a => a.ForegroundSeconds);
            int totalBackgroundSeconds = sortedApps.Sum(a => a.BackgroundSeconds);
            var totalDuration = FormatDuration(totalSeconds);
            var foregroundDuration = FormatDuration(totalForegroundSeconds);
            var backgroundDuration = FormatDuration(totalBackgroundSeconds);

            if (_isHistoryMode)
            {
                _lblSummary.Text = $"{_datePicker.Value:yyyy-MM-dd} 共使用 {totalApps} 个应用，总时长 {totalDuration} (前台{foregroundDuration}/后台{backgroundDuration})";
            }
            else
            {
                _lblSummary.Text = $"今日共 {totalApps} 个应用，当前活跃 {activeApps} 个，总时长 {totalDuration} (前台{foregroundDuration}/后台{backgroundDuration})";
            }

            if (!_isHistoryMode)
            {
                Text = $"应用使用统计 - 共 {totalApps} 个应用";
            }
        }

        private void AddSelectedToBlockedList()
        {
            if (_appListView.SelectedItems.Count == 0)
            {
                MessageBox.Show("请先选择一个应用", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Get the selected app's data from the usage record
            var selectedItem = _appListView.SelectedItems[0];
            var appName = selectedItem.SubItems[1].Text;
            var processName = selectedItem.SubItems[2].Text;

            // Find the app in usage to get executable path
            DailyUsageRecord usage;
            if (_isHistoryMode)
            {
                var selectedDate = DateOnly.FromDateTime(_datePicker.Value);
                usage = _settingsService.GetUsageByDate(selectedDate) ?? new DailyUsageRecord { Date = selectedDate };
            }
            else
            {
                usage = _settingsService.Usage;
            }

            var appUsage = usage.AppUsages.FirstOrDefault(a =>
                a.AppName == appName && a.ProcessName == processName);
            var executablePath = appUsage?.ExecutablePath;

            // Confirm with user
            var result = MessageBox.Show(
                $"确定要将以下应用添加到禁用列表吗？\n\n应用名称: {appName}\n进程名: {processName}",
                "确认添加",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (result == DialogResult.Yes)
            {
                _settingsService.AddBlockedApp(appName, processName, executablePath);
                MessageBox.Show("已添加到禁用列表", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void CopyAppName()
        {
            if (_appListView.SelectedItems.Count > 0)
            {
                var appName = _appListView.SelectedItems[0].SubItems[1].Text;
                Clipboard.SetText(appName);
            }
        }

        private void CopyProcessName()
        {
            if (_appListView.SelectedItems.Count > 0)
            {
                var processName = _appListView.SelectedItems[0].SubItems[2].Text;
                Clipboard.SetText(processName);
            }
        }

        private static string FormatDuration(int seconds)
        {
            var ts = TimeSpan.FromSeconds(seconds);
            if (ts.Hours > 0) return $"{ts.Hours}小时{ts.Minutes}分";
            return $"{ts.Minutes}分钟";
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _refreshTimer?.Stop();
            _refreshTimer?.Dispose();
            base.OnFormClosing(e);
        }
    }

    /// <summary>
    /// 历史日期选择对话框
    /// </summary>
    public class HistoryPickerDialog : Form
    {
        private readonly SettingsService _settingsService;
        private ListBox _historyListBox = null!;

        public DateTime? SelectedDate { get; private set; }

        public HistoryPickerDialog(SettingsService settingsService)
        {
            _settingsService = settingsService;
            InitializeComponents();
            LoadHistoryDates();
        }

        private void InitializeComponents()
        {
            Text = "选择历史日期";
            Size = new Size(350, 450);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            // Label
            var lbl = new Label
            {
                Text = "可用的历史记录日期:",
                Location = new Point(10, 10),
                AutoSize = true
            };
            Controls.Add(lbl);

            // ListBox for dates
            _historyListBox = new ListBox
            {
                Location = new Point(10, 35),
                Size = new Size(310, 300),
                Font = new Font(Font.FontFamily, 11)
            };
            _historyListBox.DoubleClick += (s, e) => SelectAndClose();
            Controls.Add(_historyListBox);

            // Buttons panel
            var buttonPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 50
            };

            var btnSelect = new Button
            {
                Text = "选择",
                Width = 80,
                Height = 30,
                Location = new Point(10, 10)
            };
            btnSelect.Click += (s, e) => SelectAndClose();
            buttonPanel.Controls.Add(btnSelect);

            var btnCancel = new Button
            {
                Text = "取消",
                Width = 80,
                Height = 30,
                Location = new Point(100, 10),
                DialogResult = DialogResult.Cancel
            };
            buttonPanel.Controls.Add(btnCancel);

            // Custom date button
            var btnCustom = new Button
            {
                Text = "自定义日期...",
                Width = 110,
                Height = 30,
                Location = new Point(200, 10)
            };
            btnCustom.Click += (s, e) => ShowCustomDatePicker();
            buttonPanel.Controls.Add(btnCustom);

            Controls.Add(buttonPanel);
        }

        private void LoadHistoryDates()
        {
            _historyListBox.Items.Clear();

            var historyDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ParentControl",
                "history"
            );

            if (!Directory.Exists(historyDir))
            {
                _historyListBox.Items.Add("(暂无历史记录)");
                return;
            }

            var files = Directory.GetFiles(historyDir, "usage_*.json")
                .Select(f => Path.GetFileNameWithoutExtension(f))
                .Where(f => f.StartsWith("usage_") && f.Length == 14)
                .Select(f =>
                {
                    if (DateOnly.TryParseExact(f.Substring(6), "yyyyMMdd", out var date))
                    {
                        return date;
                    }
                    return (DateOnly?)null;
                })
                .Where(d => d.HasValue)
                .Select(d => d!.Value)
                .OrderByDescending(d => d)
                .ToList();

            foreach (var date in files)
            {
                _historyListBox.Items.Add(new HistoryDateItem(date));
            }

            if (_historyListBox.Items.Count == 0)
            {
                _historyListBox.Items.Add("(暂无历史记录)");
            }
        }

        private void SelectAndClose()
        {
            if (_historyListBox.SelectedItem is HistoryDateItem item)
            {
                SelectedDate = item.Date.ToDateTime(TimeOnly.MinValue);
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                MessageBox.Show("请选择一个日期", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void ShowCustomDatePicker()
        {
            using var dateDialog = new Form
            {
                Text = "选择日期",
                Size = new Size(300, 150),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };

            var picker = new DateTimePicker
            {
                Location = new Point(20, 20),
                Width = 240,
                Format = DateTimePickerFormat.Short,
                MaxDate = DateTime.Today.AddDays(-1) // Only past dates
            };
            dateDialog.Controls.Add(picker);

            var btnOk = new Button
            {
                Text = "确定",
                DialogResult = DialogResult.OK,
                Location = new Point(60, 60)
            };
            dateDialog.Controls.Add(btnOk);

            var btnCancel = new Button
            {
                Text = "取消",
                DialogResult = DialogResult.Cancel,
                Location = new Point(160, 60)
            };
            dateDialog.Controls.Add(btnCancel);

            dateDialog.AcceptButton = btnOk;
            dateDialog.CancelButton = btnCancel;

            if (dateDialog.ShowDialog(this) == DialogResult.OK)
            {
                SelectedDate = picker.Value.Date;
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        private class HistoryDateItem
        {
            public DateOnly Date { get; }

            public HistoryDateItem(DateOnly date)
            {
                Date = date;
            }

            public override string ToString()
            {
                var daysAgo = DateOnly.FromDateTime(DateTime.Today).DayNumber - Date.DayNumber;
                var daysText = daysAgo switch
                {
                    1 => "昨天",
                    2 => "前天",
                    _ => $"{daysAgo}天前"
                };
                return $"{Date:yyyy-MM-dd} ({daysText})";
            }
        }
    }
}
