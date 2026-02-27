namespace parentcontrol.Forms;

/// <summary>
/// 密码输入对话框
/// </summary>
public class PasswordDialog : Form
{
    private readonly Func<string, bool> _verifyPassword;
    private TextBox txtPassword = null!;
    private Button btnOK = null!;
    private Button btnCancel = null!;
    private Label lblPrompt = null!;
    private Label lblError = null!;

    public bool IsAuthenticated { get; private set; }

    public PasswordDialog(Func<string, bool> verifyPassword, string title = "输入密码")
    {
        _verifyPassword = verifyPassword;
        IsAuthenticated = false;

        SetupForm(title);
        InitializeComponents();
    }

    private void SetupForm(string title)
    {
        Text = title;
        Size = new Size(320, 180);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AcceptButton = btnOK;
        CancelButton = btnCancel;
    }

    private void InitializeComponents()
    {
        lblPrompt = new Label
        {
            Text = "请输入管理员密码：",
            Location = new Point(20, 20),
            Size = new Size(260, 20)
        };

        txtPassword = new TextBox
        {
            Location = new Point(20, 50),
            Size = new Size(260, 25),
            PasswordChar = '●',
            UseSystemPasswordChar = true
        };
        txtPassword.KeyDown += TxtPassword_KeyDown;

        lblError = new Label
        {
            Text = "",
            Location = new Point(20, 80),
            Size = new Size(260, 20),
            ForeColor = Color.Red
        };

        btnOK = new Button
        {
            Text = "确定",
            Location = new Point(120, 105),
            Size = new Size(75, 28),
            DialogResult = DialogResult.None
        };
        btnOK.Click += BtnOK_Click;

        btnCancel = new Button
        {
            Text = "取消",
            Location = new Point(205, 105),
            Size = new Size(75, 28),
            DialogResult = DialogResult.Cancel
        };

        Controls.AddRange(new Control[] { lblPrompt, txtPassword, lblError, btnOK, btnCancel });

        ActiveControl = txtPassword;
    }

    private void TxtPassword_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            VerifyAndClose();
        }
    }

    private void BtnOK_Click(object? sender, EventArgs e)
    {
        VerifyAndClose();
    }

    private void VerifyAndClose()
    {
        var password = txtPassword.Text;
        
        if (string.IsNullOrEmpty(password))
        {
            lblError.Text = "请输入密码";
            return;
        }

        if (_verifyPassword(password))
        {
            IsAuthenticated = true;
            DialogResult = DialogResult.OK;
            Close();
        }
        else
        {
            lblError.Text = "密码错误，请重试";
            txtPassword.SelectAll();
            txtPassword.Focus();
        }
    }

    /// <summary>
    /// 显示密码对话框并验证
    /// </summary>
    public static bool ShowAndVerify(IWin32Window? owner, Func<string, bool> verifyPassword, string title = "输入密码")
    {
        using var dialog = new PasswordDialog(verifyPassword, title);
        return dialog.ShowDialog(owner) == DialogResult.OK && dialog.IsAuthenticated;
    }
}
