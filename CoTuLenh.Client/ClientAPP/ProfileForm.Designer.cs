#nullable enable
namespace ClientAPP;

partial class ProfileForm
{
    private System.ComponentModel.IContainer? components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private Panel pnlHeader = null!;
    private PictureBox picHeaderIcon = null!;
    private Label lblHeaderTitle = null!;

    private PictureBox picAvatar = null!;
    private Button btnChangeAvatar = null!;

    private Label lblUsername = null!;
    private Label lblEmail = null!;
    private Label lblElo = null!;
    private Label lblCoins = null!;

    private GroupBox grpStats = null!;
    private Label lblTotalMatches = null!;
    private Label lblWins = null!;
    private Label lblLosses = null!;
    private Label lblDraws = null!;
    private Label lblWinRate = null!;

    private GroupBox grpChangePassword = null!;
    private TextBox txtOldPassword = null!;
    private TextBox txtNewPassword = null!;
    private TextBox txtConfirmPassword = null!;
    private Button btnUpdatePassword = null!;

    private Button btnClose = null!;

    private void InitializeComponent()
    {
        pnlHeader = new Panel();
        picHeaderIcon = new PictureBox();
        lblHeaderTitle = new Label();

        picAvatar = new PictureBox();
        btnChangeAvatar = new Button();

        lblUsername = new Label();
        lblEmail = new Label();
        lblElo = new Label();
        lblCoins = new Label();

        grpStats = new GroupBox();
        lblTotalMatches = new Label();
        lblWins = new Label();
        lblLosses = new Label();
        lblDraws = new Label();
        lblWinRate = new Label();

        grpChangePassword = new GroupBox();
        txtOldPassword = new TextBox();
        txtNewPassword = new TextBox();
        txtConfirmPassword = new TextBox();
        btnUpdatePassword = new Button();

        btnClose = new Button();

        pnlHeader.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)picHeaderIcon).BeginInit();
        ((System.ComponentModel.ISupportInitialize)picAvatar).BeginInit();
        grpStats.SuspendLayout();
        grpChangePassword.SuspendLayout();
        SuspendLayout();

        // pnlHeader
        pnlHeader.Dock = DockStyle.Top;
        pnlHeader.Height = 60;
        pnlHeader.Controls.Add(picHeaderIcon);
        pnlHeader.Controls.Add(lblHeaderTitle);

        picHeaderIcon.Location = new Point(22, 19);
        picHeaderIcon.Size = new Size(22, 22);
        picHeaderIcon.SizeMode = PictureBoxSizeMode.CenterImage;
        picHeaderIcon.Image = TacticalIcons.User;

        lblHeaderTitle.Text = "HỒ SƠ CHỈ HUY";
        lblHeaderTitle.Font = new Font("Segoe UI", 13.5F, FontStyle.Bold);
        lblHeaderTitle.ForeColor = Color.FromArgb(234, 194, 88);
        lblHeaderTitle.Location = new Point(50, 16);
        lblHeaderTitle.AutoSize = true;

        // picAvatar
        picAvatar.Location = new Point(28, 78);
        picAvatar.Size = new Size(116, 116);
        picAvatar.BorderStyle = BorderStyle.FixedSingle;

        // btnChangeAvatar
        btnChangeAvatar.Text = "Đổi Avatar";
        btnChangeAvatar.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnChangeAvatar.Location = new Point(28, 202);
        btnChangeAvatar.Size = new Size(116, 32);
        btnChangeAvatar.FlatStyle = FlatStyle.Flat;
        btnChangeAvatar.Click += btnChangeAvatar_Click;

        // User info
        lblUsername.Text = "Tài khoản: --";
        lblUsername.Font = new Font("Segoe UI", 13.5F, FontStyle.Bold);
        lblUsername.ForeColor = Color.FromArgb(234, 194, 88);
        lblUsername.Location = new Point(168, 82);
        lblUsername.AutoSize = true;

        lblEmail.Text = "Email: --";
        lblEmail.Font = new Font("Segoe UI", 10F);
        lblEmail.Location = new Point(168, 116);
        lblEmail.AutoSize = true;

        lblElo.Text = "Điểm ELO: 1200";
        lblElo.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        lblElo.ForeColor = Color.FromArgb(240, 118, 108);
        lblElo.Location = new Point(168, 148);
        lblElo.AutoSize = true;

        lblCoins.Text = "Số dư: 0 Xu";
        lblCoins.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        lblCoins.ForeColor = Color.FromArgb(234, 194, 88);
        lblCoins.Location = new Point(168, 178);
        lblCoins.AutoSize = true;

        // grpStats
        grpStats.Text = "Thành tích thi đấu";
        grpStats.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        grpStats.Location = new Point(28, 250);
        grpStats.Size = new Size(584, 84);
        grpStats.Controls.Add(lblTotalMatches);
        grpStats.Controls.Add(lblWins);
        grpStats.Controls.Add(lblLosses);
        grpStats.Controls.Add(lblDraws);
        grpStats.Controls.Add(lblWinRate);

        lblTotalMatches.Text = "Tổng trận: 0";
        lblTotalMatches.Font = new Font("Segoe UI", 10F);
        lblTotalMatches.Location = new Point(16, 36);
        lblTotalMatches.AutoSize = true;

        lblWins.Text = "Thắng: 0";
        lblWins.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        lblWins.ForeColor = Color.FromArgb(39, 174, 96);
        lblWins.Location = new Point(132, 36);
        lblWins.AutoSize = true;

        lblLosses.Text = "Thua: 0";
        lblLosses.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        lblLosses.ForeColor = Color.FromArgb(192, 57, 43);
        lblLosses.Location = new Point(236, 36);
        lblLosses.AutoSize = true;

        lblDraws.Text = "Hòa: 0";
        lblDraws.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        lblDraws.ForeColor = Color.FromArgb(52, 152, 219);
        lblDraws.Location = new Point(332, 36);
        lblDraws.AutoSize = true;

        lblWinRate.Text = "Tỉ lệ thắng: 0%";
        lblWinRate.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        lblWinRate.ForeColor = Color.FromArgb(234, 194, 88);
        lblWinRate.Location = new Point(428, 36);
        lblWinRate.AutoSize = true;

        // grpChangePassword
        grpChangePassword.Text = "Đổi mật khẩu";
        grpChangePassword.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        grpChangePassword.Location = new Point(28, 348);
        grpChangePassword.Size = new Size(584, 160);
        grpChangePassword.Controls.Add(txtOldPassword);
        grpChangePassword.Controls.Add(txtNewPassword);
        grpChangePassword.Controls.Add(txtConfirmPassword);
        grpChangePassword.Controls.Add(btnUpdatePassword);

        txtOldPassword.PlaceholderText = "Mật khẩu hiện tại";
        txtOldPassword.UseSystemPasswordChar = true;
        txtOldPassword.Location = new Point(20, 30);
        txtOldPassword.Size = new Size(320, 27);

        txtNewPassword.PlaceholderText = "Mật khẩu mới";
        txtNewPassword.UseSystemPasswordChar = true;
        txtNewPassword.Location = new Point(20, 68);
        txtNewPassword.Size = new Size(320, 27);

        txtConfirmPassword.PlaceholderText = "Xác nhận mật khẩu mới";
        txtConfirmPassword.UseSystemPasswordChar = true;
        txtConfirmPassword.Location = new Point(20, 106);
        txtConfirmPassword.Size = new Size(320, 27);

        btnUpdatePassword.Text = "Cập nhật";
        btnUpdatePassword.BackColor = Color.FromArgb(243, 114, 44);
        btnUpdatePassword.ForeColor = Color.White;
        btnUpdatePassword.FlatStyle = FlatStyle.Flat;
        btnUpdatePassword.Location = new Point(370, 65);
        btnUpdatePassword.Size = new Size(185, 38);
        btnUpdatePassword.Click += btnUpdatePassword_Click;

        // btnClose
        btnClose.Text = "Đóng";
        btnClose.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btnClose.Location = new Point(482, 522);
        btnClose.Size = new Size(130, 36);
        btnClose.Click += (s, e) => this.Close();

        // ProfileForm
        ClientSize = new Size(640, 576);
        Controls.Add(btnClose);
        Controls.Add(grpChangePassword);
        Controls.Add(grpStats);
        Controls.Add(lblCoins);
        Controls.Add(lblElo);
        Controls.Add(lblEmail);
        Controls.Add(lblUsername);
        Controls.Add(btnChangeAvatar);
        Controls.Add(picAvatar);
        Controls.Add(pnlHeader);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Text = "Hồ Sơ Cá Nhân - Cờ Tư Lệnh Online";

        pnlHeader.ResumeLayout(false);
        pnlHeader.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)picHeaderIcon).EndInit();
        ((System.ComponentModel.ISupportInitialize)picAvatar).EndInit();
        grpStats.ResumeLayout(false);
        grpStats.PerformLayout();
        grpChangePassword.ResumeLayout(false);
        grpChangePassword.PerformLayout();
        ResumeLayout(false);
        PerformLayout();
    }
}
