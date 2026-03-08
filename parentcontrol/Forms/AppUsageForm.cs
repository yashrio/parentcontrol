using System;
using System.Drawing;
using System.Linq;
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
        private Label _lblSummary = null!;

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

            // Summary label at top
            _lblSummary = new Label
            {
                Dock = DockStyle.Top,
                Height = 30,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 0, 0),
                Font = new Font(Font.FontFamily, 10, FontStyle.Regular)
            };
            Controls.Add(_lblSummary);

            // Refresh button at bottom
            var buttonPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 50
            };

            _btnRefresh = new Button
            {
                Text = "刷新",
                Width = 100,
                Height = 35,
                Location = new Point(10, 8)
            };
            _btnRefresh.Click += (s, e) => RefreshData();
            buttonPanel.Controls.Add(_btnRefresh);

            var btnClose = new Button
            {
                Text = "关闭",
                Width = 100,
                Height = 35,
                Location = new Point(120, 8),
                DialogResult = DialogResult.Cancel
            };
            buttonPanel.Controls.Add(btnClose);

            Controls.Add(buttonPanel);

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
            _appListView.Columns.Add("应用名称", 250, HorizontalAlignment.Left);
            _appListView.Columns.Add("进程名", 120, HorizontalAlignment.Left);
            _appListView.Columns.Add("使用时长", 100, HorizontalAlignment.Center);
            _appListView.Columns.Add("状态", 80, HorizontalAlignment.Center);
            _appListView.Columns.Add("首次使用", 120, HorizontalAlignment.Center);

            Controls.Add(_appListView);

            // Auto-refresh timer (every 5 seconds)
            _refreshTimer = new System.Windows.Forms.Timer { Interval = 5000 };
            _refreshTimer.Tick += (s, e) => RefreshData();
            _refreshTimer.Start();
        }

        private void RefreshData()
        {
            if (InvokeRequired)
            {
                Invoke(new Action(RefreshData));
                return;
            }

            _appListView.Items.Clear();

            var usage = _settingsService.Usage;
            var sortedApps = usage.AppUsages
                .OrderByDescending(a => a.TotalSeconds)
                .ToList();

            int rank = 1;
            foreach (var app in sortedApps)
            {
                var item = new ListViewItem(rank.ToString());
                item.SubItems.Add(app.AppName);
                item.SubItems.Add(app.ProcessName);
                item.SubItems.Add(app.FormattedUsage);
                item.SubItems.Add(app.IsActive ? "活跃" : "-");
                item.SubItems.Add(app.FirstStartTime.ToString("MM-dd HH:mm"));

                if (app.IsActive)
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
            int activeApps = sortedApps.Count(a => a.IsActive);
            int totalSeconds = sortedApps.Sum(a => a.TotalSeconds);
            var totalDuration = FormatDuration(totalSeconds);

            _lblSummary.Text = $"今日共使用 {totalApps} 个应用，当前活跃 {activeApps} 个，总时长 {totalDuration}";
            Text = $"应用使用统计 - 共 {totalApps} 个应用";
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
}
