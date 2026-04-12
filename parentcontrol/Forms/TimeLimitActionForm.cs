using parentcontrol.Models;

namespace parentcontrol.Forms;

/// <summary>
/// 超时执行窗体 - 显示60秒倒计时后自动执行动作
/// </summary>
public class TimeLimitActionForm : Form
{
    private readonly TimeLimitAction _action;
    private readonly Action _onExecute;
    private readonly Func<string, bool> _verifyPassword;
    private readonly int _countdownSeconds;
    private int _countdown;
    private bool _isCancelled;
    private bool _hasExecuted;

    private Label lblMessage = null!;
    private Label lblCountdown = null!;
    private System.Windows.Forms.Timer countdownTimer = null!;
    private System.Windows.Forms.Timer taskMgrTimer = null!;
    private ProgressBar progressBar = null!;
    private Button btnCancel = null!;

    public bool IsCancelled => _isCancelled;
    public bool HasExecuted => _hasExecuted;

    public TimeLimitActionForm(TimeLimitAction action, Action onExecute, Func<string, bool> verifyPassword, int countdownSeconds)
    {
        _action = action;
        _onExecute = onExecute;
        _verifyPassword = verifyPassword;
        _countdownSeconds = countdownSeconds;
        _countdown = countdownSeconds;
        _isCancelled = false;
        _hasExecuted = false;

        SetupForm();
        InitializeComponents();
        StartCountdown();
    }

    private void SetupForm()
    {
        var actionText = _action == TimeLimitAction.LockScreen ? "锁屏" : "关机";
        Text = "家长控制 - 使用时间已到";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
    }

    private void InitializeComponents()
    {
        Size = new Size(400, 200);
        BackColor = Color.FromArgb(255, 245, 245);

        var actionText = _action == TimeLimitAction.LockScreen ? "锁定屏幕" : "关闭电脑";

        var icon = new Label
        {
            Text = "⚠",
            Location = new Point(20, 20),
            Size = new Size(40, 40),
            Font = new Font("Segoe UI", 28),
            ForeColor = Color.Red
        };

        lblMessage = new Label
        {
            Text = $"今日使用时间已达上限\n将在{_countdownSeconds}秒后{actionText}",
            Location = new Point(70, 20),
            Size = new Size(300, 45),
            Font = new Font("微软雅黑", 11),
            ForeColor = Color.FromArgb(180, 0, 0)
        };

        lblCountdown = new Label
        {
            Text = FormatCountdown(),
            Location = new Point(70, 65),
            Size = new Size(300, 30),
            Font = new Font("微软雅黑", 16, FontStyle.Bold),
            ForeColor = Color.Red
        };

        progressBar = new ProgressBar
        {
            Location = new Point(20, 105),
            Size = new Size(360, 25),
            Maximum = _countdownSeconds,
            Value = _countdownSeconds,
            Style = ProgressBarStyle.Continuous
        };

        var lblHint = new Label
        {
            Text = "如有紧急情况，请输入密码取消",
            Location = new Point(20, 135),
            Size = new Size(260, 20),
            Font = new Font("微软雅黑", 9),
            ForeColor = Color.Gray
        };

        btnCancel = new Button
        {
            Text = "取消 (需要密码)",
            Location = new Point(290, 132),
            Size = new Size(90, 30),
            DialogResult = DialogResult.None
        };
        btnCancel.Click += BtnCancel_Click;

        Controls.AddRange(new Control[] { icon, lblMessage, lblCountdown, progressBar, lblHint, btnCancel });
    }

    private void BtnCancel_Click(object? sender, EventArgs e)
    {
        // 临时禁用置顶，允许密码弹窗聚焦
        var wasTopMost = TopMost;
        TopMost = false;
        
        try
        {
            if (PasswordDialog.ShowAndVerify(this, _verifyPassword, "输入密码以取消执行"))
            {
                _isCancelled = true;
                DialogResult = DialogResult.Cancel;
                Close();
            }
        }
        finally
        {
            // 恢复置顶状态
            if (!IsDisposed)
            {
                TopMost = wasTopMost;
            }
        }
    }

    private void StartCountdown()
    {
        countdownTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        countdownTimer.Tick += CountdownTimer_Tick;
        countdownTimer.Start();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        StartTaskManagerBlocker();
    }

    private void StartTaskManagerBlocker()
    {
        // 立即关闭一次已存在的任务管理器
        KillTaskManagerProcesses();

        taskMgrTimer = new System.Windows.Forms.Timer { Interval = 500 };
        taskMgrTimer.Tick += (s, e) => KillTaskManagerProcesses();
        taskMgrTimer.Start();
    }

    private void StopTaskManagerBlocker()
    {
        taskMgrTimer?.Stop();
        taskMgrTimer?.Dispose();
        taskMgrTimer = null!;
    }

    private static void KillTaskManagerProcesses()
    {
        try
        {
            foreach (var process in System.Diagnostics.Process.GetProcessesByName("Taskmgr"))
            {
                try
                {
                    process.Kill();
                }
                catch { }
                finally
                {
                    process.Dispose();
                }
            }
        }
        catch { }
    }

    private void CountdownTimer_Tick(object? sender, EventArgs e)
    {
        _countdown--;

        if (_countdown <= 0)
        {
            countdownTimer.Stop();
            
            // 更新 UI 显示最后的状态
            lblCountdown.Text = "正在执行...";
            progressBar.Value = 0;
            btnCancel.Enabled = false;
            
            // 立即执行动作
            _hasExecuted = true;
            
            // 临时禁用置顶，确保窗体能正常关闭
            TopMost = false;
            
            // 强制处理所有挂起的 UI 消息
            Application.DoEvents();
            
            // 关闭窗体（Dispose 中会执行动作）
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
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // 如果不是因为取消或已执行而关闭，则防止关闭
        if (!_isCancelled && !_hasExecuted)
        {
            e.Cancel = true;
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopTaskManagerBlocker();
            countdownTimer?.Dispose();

            // 窗体关闭后执行动作
            if (_hasExecuted && !_isCancelled)
            {
                try
                {
                    _onExecute?.Invoke();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"执行动作失败: {ex.Message}");
                }
            }
        }
        base.Dispose(disposing);
    }
    /// <summary>
    /// 显示倒计时窗体并等待执行
    /// </summary>
    public static void ShowAndExecute(TimeLimitAction action, Action onExecute, Func<string, bool> verifyPassword, int countdownSeconds)
    {
        // 如果倒计时为0，直接执行不显示弹窗
        if (countdownSeconds <= 0)
        {
            onExecute?.Invoke();
            return;
        }

        using var form = new TimeLimitActionForm(action, onExecute, verifyPassword, countdownSeconds);
        form.ShowDialog();
    }
}
