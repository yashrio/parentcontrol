using parentcontrol.Models;

namespace parentcontrol.Forms;

/// <summary>
/// 更新对话框
/// </summary>
public class UpdateForm : Form
{
    private VersionInfo _versionInfo;
    private bool _isDownloading = false;

    // UI Controls
    private Label lblTitle = null!;
    private Label lblCurrentVersion = null!;
    private Label lblNewVersion = null!;
    private Label lblChangelogTitle = null!;
    private TextBox txtChangelog = null!;
    private Label lblFileSize = null!;
    private ProgressBar progressBar = null!;
    private Label lblProgress = null!;
    private Button btnUpdateNow = null!;
    private Button btnRemindLater = null!;
    private Button btnSkipVersion = null!;

    /// <summary>
    /// 用户选择的操作结果
    /// </summary>
    public UpdateAction ResultAction { get; private set; } = UpdateAction.RemindLater;

    /// <summary>
    /// 下载进度回调
    /// </summary>
    public IProgress<double>? DownloadProgress { get; private set; }

    public UpdateForm(VersionInfo versionInfo)
    {
        _versionInfo = versionInfo;
        InitializeComponent();
        SetupDownloadProgress();
    }

    private void InitializeComponent()
    {
        // Form settings
        Text = "发现新版本";
        Size = new Size(500, 450);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = SystemColors.Window;

        // Title label
        lblTitle = new Label
        {
            Text = "发现新版本可用",
            Font = new Font("Microsoft YaHei", 14, FontStyle.Bold),
            Location = new Point(20, 15),
            Size = new Size(440, 30),
            AutoSize = false
        };

        // Current version
        lblCurrentVersion = new Label
        {
            Text = $"当前版本：{Services.UpdateService.CurrentVersionString}",
            Location = new Point(20, 55),
            Size = new Size(440, 20),
            AutoSize = false
        };

        // New version
        lblNewVersion = new Label
        {
            Text = $"最新版本：{_versionInfo.Version}",
            Font = new Font("Microsoft YaHei", 9, FontStyle.Bold),
            ForeColor = Color.DodgerBlue,
            Location = new Point(20, 80),
            Size = new Size(440, 20),
            AutoSize = false
        };

        // File size
        var sizeText = _versionInfo.FileSize > 0
            ? Services.UpdateService.FormatFileSize(_versionInfo.FileSize)
            : "未知大小";
        lblFileSize = new Label
        {
            Text = $"更新大小：{sizeText}",
            Location = new Point(20, 105),
            Size = new Size(440, 20),
            AutoSize = false
        };

        // Changelog title
        lblChangelogTitle = new Label
        {
            Text = "更新日志：",
            Location = new Point(20, 135),
            Size = new Size(440, 20),
            AutoSize = false
        };

        // Changelog text box
        txtChangelog = new TextBox
        {
            Location = new Point(20, 160),
            Size = new Size(440, 120),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = SystemColors.Window,
            Text = _versionInfo.Changelog ?? "暂无更新日志",
            Font = new Font("Consolas", 9)
        };

        // Progress bar
        progressBar = new ProgressBar
        {
            Location = new Point(20, 295),
            Size = new Size(440, 20),
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Visible = false
        };

        // Progress label
        lblProgress = new Label
        {
            Text = "",
            Location = new Point(20, 320),
            Size = new Size(440, 20),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Visible = false
        };

        // Update now button
        btnUpdateNow = new Button
        {
            Text = "立即更新",
            Location = new Point(120, 360),
            Size = new Size(100, 32),
            DialogResult = DialogResult.None
        };
        btnUpdateNow.Click += BtnUpdateNow_Click;

        // Remind later button
        btnRemindLater = new Button
        {
            Text = "稍后提醒",
            Location = new Point(230, 360),
            Size = new Size(100, 32),
            DialogResult = DialogResult.Cancel
        };
        btnRemindLater.Click += BtnRemindLater_Click;

        // Skip version button
        btnSkipVersion = new Button
        {
            Text = "跳过此版本",
            Location = new Point(340, 360),
            Size = new Size(100, 32),
            DialogResult = DialogResult.None,
            Visible = !_versionInfo.IsMandatory
        };
        btnSkipVersion.Click += BtnSkipVersion_Click;

        // Handle mandatory update
        if (_versionInfo.IsMandatory)
        {
            btnRemindLater.Enabled = false;
            btnSkipVersion.Enabled = false;
            Text = "需要更新";
            lblTitle.Text = "此版本需要强制更新";
        }

        // Add controls
        Controls.AddRange(new Control[]
        {
            lblTitle,
            lblCurrentVersion,
            lblNewVersion,
            lblFileSize,
            lblChangelogTitle,
            txtChangelog,
            progressBar,
            lblProgress,
            btnUpdateNow,
            btnRemindLater,
            btnSkipVersion
        });
    }

    private void SetupDownloadProgress()
    {
        DownloadProgress = new Progress<double>(progress =>
        {
            if (InvokeRequired)
            {
                Invoke(() => UpdateProgress(progress));
            }
            else
            {
                UpdateProgress(progress);
            }
        });
    }

    private void UpdateProgress(double progress)
    {
        var percentage = (int)(progress * 100);
        progressBar.Value = Math.Min(percentage, 100);
        lblProgress.Text = $"正在下载... {percentage}%";

        if (percentage >= 100)
        {
            lblProgress.Text = "下载完成，准备安装...";
        }
    }

    /// <summary>
    /// 显示下载进度
    /// </summary>
    public void ShowDownloadProgress()
    {
        if (InvokeRequired)
        {
            Invoke(ShowDownloadProgress);
            return;
        }

        _isDownloading = true;
        progressBar.Visible = true;
        lblProgress.Visible = true;
        btnUpdateNow.Enabled = false;
        btnRemindLater.Enabled = false;
        btnSkipVersion.Enabled = false;
    }

    /// <summary>
    /// 设置下载完成状态
    /// </summary>
    public void SetDownloadComplete()
    {
        if (InvokeRequired)
        {
            Invoke(SetDownloadComplete);
            return;
        }

        _isDownloading = false;
        lblProgress.Text = "下载完成！";
        lblProgress.ForeColor = Color.Green;
        btnUpdateNow.Enabled = true;
        btnUpdateNow.Text = "安装更新";
    }

    /// <summary>
    /// 设置下载失败状态
    /// </summary>
    public void SetDownloadFailed(string error)
    {
        if (InvokeRequired)
        {
            Invoke(() => SetDownloadFailed(error));
            return;
        }

        _isDownloading = false;
        progressBar.Visible = false;
        lblProgress.Text = $"下载失败：{error}";
        lblProgress.ForeColor = Color.Red;
        lblProgress.Visible = true;
        btnUpdateNow.Enabled = true;
        btnUpdateNow.Text = "重试下载";
        btnRemindLater.Enabled = !_versionInfo.IsMandatory;
        btnSkipVersion.Enabled = !_versionInfo.IsMandatory;
    }

    /// <summary>
    /// 设置安装状态
    /// </summary>
    public void SetInstalling()
    {
        if (InvokeRequired)
        {
            Invoke(SetInstalling);
            return;
        }

        lblProgress.Text = "正在应用更新，程序将自动重启...";
        lblProgress.ForeColor = Color.DodgerBlue;
        btnUpdateNow.Enabled = false;
        btnRemindLater.Enabled = false;
        btnSkipVersion.Enabled = false;
    }

    private void BtnUpdateNow_Click(object? sender, EventArgs e)
    {
        if (_isDownloading)
        {
            // 已经在下载中，忽略
            return;
        }

        if (btnUpdateNow.Text == "安装更新" || btnUpdateNow.Text == "立即更新")
        {
            ResultAction = UpdateAction.UpdateNow;
            DialogResult = DialogResult.OK;
            Close();
        }
        else if (btnUpdateNow.Text == "重试下载")
        {
            // 重新触发下载
            ResultAction = UpdateAction.RetryDownload;
            DialogResult = DialogResult.Retry;
            Close();
        }
    }

    private void BtnRemindLater_Click(object? sender, EventArgs e)
    {
        ResultAction = UpdateAction.RemindLater;
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void BtnSkipVersion_Click(object? sender, EventArgs e)
    {
        ResultAction = UpdateAction.SkipVersion;
        DialogResult = DialogResult.Ignore;
        Close();
    }

    /// <summary>
    /// 显示更新对话框
    /// </summary>
    public static UpdateAction ShowUpdateDialog(IWin32Window? owner, VersionInfo versionInfo)
    {
        using var dialog = new UpdateForm(versionInfo);
        dialog.ShowDialog(owner);
        return dialog.ResultAction;
    }
}

/// <summary>
/// 更新操作类型
/// </summary>
public enum UpdateAction
{
    /// <summary>
    /// 立即更新
    /// </summary>
    UpdateNow,

    /// <summary>
    /// 稍后提醒
    /// </summary>
    RemindLater,

    /// <summary>
    /// 跳过此版本
    /// </summary>
    SkipVersion,

    /// <summary>
    /// 重试下载
    /// </summary>
    RetryDownload
}
