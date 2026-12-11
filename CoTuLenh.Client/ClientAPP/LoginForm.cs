using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text.Json;

namespace ClientAPP;

public partial class LoginForm : BaseForm
{
    private static readonly string rememberFilePath = Path.Combine(AppContext.BaseDirectory, "remember.json");
    private Image? _bgImage;

    public LoginForm()
    {
        InitializeComponent();
        DoubleBuffered = true;
        _bgImage = BattlefieldTheme.LoadBackgroundImage("auth_bg.jpg");
        pnlCard.BackColor = Color.FromArgb(195, 24, 28, 32);
        this.FormClosed += (_, _) =>
        {
            _bgImage?.Dispose();
            _bgImage = null;
        };
    }

    public static void ClearRememberedSession()
    {
        try
        {
            if (File.Exists(rememberFilePath)) File.Delete(rememberFilePath);
            if (File.Exists("remember.json")) File.Delete("remember.json");
        }
        catch { }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        BattlefieldTheme.DrawCoverBackground(e.Graphics, ClientRectangle, _bgImage, 130);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        float cx = ClientSize.Width * 0.5f;
        string title = "CỜ TƯ LỆNH";

        using var titleFont = new Font("Segoe UI", 32F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        var titleRect = new RectangleF(0, 16, ClientSize.Width, 62);

        // Tactical gold wing lines flanking the title
        using (var wingPen = new Pen(Color.FromArgb(190, 234, 194, 88), 2f))
        {
            g.DrawLine(wingPen, cx - 260, 48, cx - 165, 48);
            g.DrawLine(wingPen, cx + 165, 48, cx + 260, 48);
        }

        // 3D drop shadow + dark metallic outline + brass-gold gradient fill
        using (var shadowPath = new GraphicsPath())
        {
            shadowPath.AddString(title, titleFont.FontFamily, (int)FontStyle.Bold, 42f, new RectangleF(titleRect.X + 3, titleRect.Y + 4, titleRect.Width, titleRect.Height), sf);
            using var shadowBrush = new SolidBrush(Color.FromArgb(195, 8, 10, 12));
            g.FillPath(shadowBrush, shadowPath);
        }

        using (var path = new GraphicsPath())
        {
            path.AddString(title, titleFont.FontFamily, (int)FontStyle.Bold, 42f, titleRect, sf);
            using var outlinePen = new Pen(Color.FromArgb(230, 28, 20, 8), 5f) { LineJoin = LineJoin.Round };
            g.DrawPath(outlinePen, path);

            using var goldGrad = new LinearGradientBrush(
                new RectangleF(0, 20, ClientSize.Width, 54),
                Color.FromArgb(255, 238, 152),
                Color.FromArgb(204, 146, 36),
                LinearGradientMode.Vertical);
            g.FillPath(goldGrad, path);
        }

        using var subBrush = new SolidBrush(Color.FromArgb(225, 224, 212, 178));
        g.DrawString("CHIẾN TRƯỜNG CHỈ HUY TRỰC TUYẾN", subFont, subBrush, new RectangleF(0, 80, ClientSize.Width, 22), sf);
    }

    // 1. Tự động đọc phiên đăng nhập đã ghi nhớ và đăng nhập thẳng nếu Token còn hiệu lực
    private async void Form1_Load(object sender, EventArgs e)
    {
        txtServerUrl.Text = ServerConfig.BaseUrl;

        try
        {
            string? path = File.Exists(rememberFilePath) ? rememberFilePath : (File.Exists("remember.json") ? "remember.json" : null);
            if (path != null)
            {
                string json = File.ReadAllText(path);
                var data = JsonSerializer.Deserialize<RememberData>(json);

                if (data != null && data.IsRemember)
                {
                    if (!string.IsNullOrWhiteSpace(data.ServerUrl))
                    {
                        ServerConfig.TrySetBaseUrl(data.ServerUrl, out _);
                        txtServerUrl.Text = ServerConfig.BaseUrl;
                    }

                    if (!string.IsNullOrWhiteSpace(data.Token))
                    {
                        btnLogin.Enabled = false;
                        btnLogin.Text = "Đang tự động đăng nhập...";
                        var verifiedUser = await AuthService.GetMeAsync(data.Token);
                        if (verifiedUser != null)
                        {
                            SessionService.Instance.SetCurrentUser(verifiedUser, data.Token);
                            GameApiService.Instance.CacheUser(verifiedUser.Id, verifiedUser.Username);
                            await RealtimeService.Instance.ConnectAsync(forceReconnect: true);

                            LobbyForm.ShowOrActivate(refreshState: false);
                            this.Hide();
                            return;
                        }

                        ClearRememberedSession();
                    }

                    if (!string.IsNullOrWhiteSpace(data.Username))
                    {
                        txtUsername.Text = data.Username;
                        chkRememberMe.Checked = true;
                    }
                }
            }
        }
        catch
        {
            // Bỏ qua nếu file hỏng
        }
        finally
        {
            btnLogin.Enabled = true;
            btnLogin.Text = "Đăng nhập";
        }
    }

    private bool ApplyServerUrlInput()
    {
        if (!ServerConfig.TrySetBaseUrl(txtServerUrl.Text, out string err))
        {
            lblErrorMessage.Text = err;
            txtServerUrl.Focus();
            return false;
        }

        txtServerUrl.Text = ServerConfig.BaseUrl;
        return true;
    }

    // 2. Đăng nhập và khởi tạo kết nối Socket.IO xác thực JWT
    private async void btnLogin_Click(object sender, EventArgs e)
    {
        lblErrorMessage.Text = "";

        if (!ApplyServerUrlInput()) return;

        string username = txtUsername.Text.Trim();
        string password = txtPassword.Text;

        if (string.IsNullOrEmpty(username))
        {
            lblErrorMessage.Text = "Vui lòng nhập tên đăng nhập hay email của bạn!";
            txtUsername.Focus();
            return;
        }

        if (string.IsNullOrEmpty(password))
        {
            lblErrorMessage.Text = "Vui lòng nhập mật khẩu!";
            txtPassword.Focus();
            return;
        }

        btnLogin.Enabled = false;
        btnLogin.Text = "Đang kết nối...";

        try
        {
            var result = await AuthService.LoginAsync(username, password);

            if (result.Success)
            {
                // === XỬ LÝ GHI NHỚ ĐĂNG NHẬP HOÀN CHỈNH (LƯU JWT TOKEN + SERVER) ===
                if (chkRememberMe.Checked && !string.IsNullOrWhiteSpace(result.Token))
                {
                    var data = new RememberData
                    {
                        Username = username,
                        Token = result.Token,
                        ServerUrl = ServerConfig.BaseUrl,
                        IsRemember = true
                    };
                    string json = JsonSerializer.Serialize(data);
                    File.WriteAllText(rememberFilePath, json);
                }
                else
                {
                    ClearRememberedSession();
                }

                var currentUser = result.User ?? new UserModel
                {
                    Username = username,
                    Email = username.Contains("@") ? username : $"{username}@cotulenh.vn",
                    Coins = 0,
                    EloRating = 1200,
                    Reputation = 10
                };

                SessionService.Instance.SetCurrentUser(currentUser, result.Token);
                GameApiService.Instance.CacheUser(currentUser.Id, currentUser.Username);

                // Kết nối Socket.IO kèm JWT token của tài khoản vừa đăng nhập
                await RealtimeService.Instance.ConnectAsync(forceReconnect: true);

                LobbyForm.ShowOrActivate(refreshState: false);
                this.Hide();
            }
            else
            {
                lblErrorMessage.Text = result.Message;
            }
        }
        catch (Exception ex)
        {
            lblErrorMessage.Text = $"Lỗi: {ex.Message}";
        }
        finally
        {
            btnLogin.Enabled = true;
            btnLogin.Text = "Đăng nhập";
        }
    }

    private void txtUsername_TextChanged(object sender, EventArgs e)
    {
        lblErrorMessage.Text = "";
    }

    private void txtPassword_TextChanged(object sender, EventArgs e)
    {
        lblErrorMessage.Text = "";
    }

    private void btnRegister_Click(object sender, EventArgs e)
    {
        if (!ApplyServerUrlInput()) return;

        RegisterForm registerForm = new RegisterForm();
        registerForm.FormClosed += (s, args) => this.Show();
        registerForm.Show();
        this.Hide();
    }

    private void lnkForgotPassword_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
    {
        if (!ApplyServerUrlInput()) return;

        ForgotPasswordForm forgotForm = new ForgotPasswordForm();
        forgotForm.FormClosed += (s, args) => this.Show();
        forgotForm.Show();
        this.Hide();
    }

    private void label2_Click(object sender, EventArgs e) { }
    private void label1_Click(object sender, EventArgs e) { }
    private void chkRememberMe_CheckedChanged(object sender, EventArgs e) { }
    private void lblErrorMessage_Click(object sender, EventArgs e) { }
    private void lblTitle_Click(object sender, EventArgs e) { }
}

public class RememberData
{
    public string Username { get; set; } = "";
    public string? Token { get; set; }
    public string? ServerUrl { get; set; }
    public bool IsRemember { get; set; }
}
