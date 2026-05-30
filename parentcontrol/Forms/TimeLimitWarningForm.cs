using parentcontrol.Models;

namespace parentcontrol.Forms;

/// <summary>
/// 超时提醒窗体 - 显示在右下角
/// 使用 Show() 非阻塞方式显示，确保不影响其他计时器
/// </summary>
public class TimeLimitWarningForm : Form
{
    private static TimeLimitWarningForm? _currentInstance;

    private readonly TimeLimitAction _action;
    private readonly int _remainingSeconds;
    private int _countdown;

    private Label lblMessage = null!;
    private Label lblCountdown = null!;
    private System.Windows.Forms.Timer countdownTimer = null!;
    private ProgressBar progressBar = null!;

    public bool Cancelled { get; private set; }

    public TimeLimitWarningForm(TimeLimitAction action, int remainingSeconds)
    {
        _action = action;
        _remainingSeconds = remainingSeconds;
        _countdown = remainingSeconds;
        Cancelled = false;

        SetupForm();
        InitializeComponents();
        StartCountdown();
    }

    private void SetupForm()
    {
        var actionText = _action == TimeLimitAction.LockScreen ? "锁屏" : "关机";
        Text = "家长控制提醒";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        
        // 定位到右下角
        var screenBounds = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Location = new Point(screenBounds.Right - 320, screenBounds.Bottom - 160);
    }

    private void InitializeComponents()
    {
        Size = new Size(300, 120);
        BackColor = Color.FromArgb(255, 240, 240);
        
        var actionText = _action == TimeLimitAction.LockScreen ? "锁定屏幕" : "关闭电脑";

        var icon = new Label
        {
            Text = "⚠",
            Location = new Point(15, 15),
            Size = new Size(30, 30),
            Font = new Font("Segoe UI", 20),
            ForeColor = Color.Red
        };

        lblMessage = new Label
        {
            Text = $"使用时间即将用完\n将在 {actionText}",
            Location = new Point(50, 10),
            Size = new Size(230, 40),
            Font = new Font("微软雅黑", 10),
            ForeColor = Color.FromArgb(180, 0, 0)
        };

        lblCountdown = new Label
        {
            Text = FormatCountdown(),
            Location = new Point(50, 50),
            Size = new Size(230, 25),
            Font = new Font("微软雅黑", 12, FontStyle.Bold),
            ForeColor = Color.Red
        };

        progressBar = new ProgressBar
        {
            Location = new Point(15, 80),
            Size = new Size(270, 20),
            Maximum = _remainingSeconds,
            Value = _remainingSeconds,
            Style = ProgressBarStyle.Continuous
        };

        Controls.AddRange(new Control[] { icon, lblMessage, lblCountdown, progressBar });
    }

    private void StartCountdown()
    {
        countdownTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        countdownTimer.Tick += CountdownTimer_Tick;
        countdownTimer.Start();
    }

    private void CountdownTimer_Tick(object? sender, EventArgs e)
    {
        _countdown--;
        
        if (_countdown <= 0)
        {
            countdownTimer.Stop();
            Close();
            return;
        }

        lblCountdown.Text = FormatCountdown();
        progressBar.Value = _countdown;

        // 最后10秒闪烁效果
        if (_countdown <= 10)
        {
            lblCountdown.ForeColor = lblCountdown.ForeColor == Color.Red 
                ? Color.FromArgb(255, 200, 200) 
                : Color.Red;
        }
    }

    private string FormatCountdown()
    {
        var minutes = _countdown / 60;
        var seconds = _countdown % 60;
        
        if (minutes > 0)
        {
            return $"{minutes}分{seconds}秒后执行";
        }
        return $"{seconds}秒后执行";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            countdownTimer?.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>
    /// 显示警告（非阻塞），倒计时结束后自动关闭
    /// </summary>
    public static void ShowWarning(TimeLimitAction action, int remainingSeconds)
    {
        // 防止重复创建警告窗体
        if (_currentInstance != null && !_currentInstance.IsDisposed)
        {
            return;
        }

        var form = new TimeLimitWarningForm(action, remainingSeconds);
        _currentInstance = form;

        form.FormClosed += (s, e) =>
        {
            if (ReferenceEquals(_currentInstance, form))
            {
                _currentInstance = null;
            }
            form.Dispose();
        };

        form.Show();
    }
}
