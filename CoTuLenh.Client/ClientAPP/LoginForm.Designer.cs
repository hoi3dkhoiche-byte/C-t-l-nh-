#nullable disable
namespace ClientAPP;

partial class LoginForm
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    private void InitializeComponent()
    {
        label1 = new Label();
        txtUsername = new TextBox();
        label2 = new Label();
        txtPassword = new TextBox();
        chkRememberMe = new CheckBox();
        btnLogin = new Button();
        btnRegister = new Button();
        lnkForgotPassword = new LinkLabel();
        lblErrorMessage = new Label();
        lblTitle = new Label();
        lblServerUrl = new Label();
        txtServerUrl = new TextBox();
        lblServerHint = new Label();
        pnlCard = new Panel();
        pnlCard.SuspendLayout();
        SuspendLayout();

        //
        // lblTitle
        //
        lblTitle.BackColor = Color.FromArgb(16, 19, 22);
        lblTitle.Dock = DockStyle.Top;
        lblTitle.Font = new Font("Segoe UI", 16F, FontStyle.Bold);
        lblTitle.ForeColor = Color.FromArgb(234, 194, 88);
        lblTitle.Location = new Point(0, 0);
        lblTitle.Name = "lblTitle";
        lblTitle.Size = new Size(760, 68);
        lblTitle.TabIndex = 8;
        lblTitle.Text = "CỜ TƯ LỆNH ONLINE — ĐĂNG NHẬP HỆ THỐNG";
        lblTitle.TextAlign = ContentAlignment.MiddleCenter;
        lblTitle.Click += lblTitle_Click;

        //
        // pnlCard
        //
        pnlCard.BackColor = Color.FromArgb(30, 34, 38);
        pnlCard.BorderStyle = BorderStyle.FixedSingle;
        pnlCard.Location = new Point(120, 100);
        pnlCard.Name = "pnlCard";
        pnlCard.Size = new Size(520, 330);
        pnlCard.Controls.Add(lblServerUrl);
        pnlCard.Controls.Add(txtServerUrl);
        pnlCard.Controls.Add(lblServerHint);
        pnlCard.Controls.Add(label1);
        pnlCard.Controls.Add(txtUsername);
        pnlCard.Controls.Add(label2);
        pnlCard.Controls.Add(txtPassword);
        pnlCard.Controls.Add(chkRememberMe);
        pnlCard.Controls.Add(lnkForgotPassword);
        pnlCard.Controls.Add(btnLogin);
        pnlCard.Controls.Add(btnRegister);
        pnlCard.Controls.Add(lblErrorMessage);

        //
        // lblServerUrl
        //
        lblServerUrl.AutoSize = true;
        lblServerUrl.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        lblServerUrl.Location = new Point(32, 28);
        lblServerUrl.Name = "lblServerUrl";
        lblServerUrl.TabIndex = 9;
        lblServerUrl.Text = "Máy chủ (IP / LAN):";

        //
        // txtServerUrl
        //
        txtServerUrl.Font = new Font("Segoe UI", 10F);
        txtServerUrl.Location = new Point(185, 25);
        txtServerUrl.Name = "txtServerUrl";
        txtServerUrl.PlaceholderText = "http://192.168.1.x:5000";
        txtServerUrl.Size = new Size(300, 25);
        txtServerUrl.TabIndex = 0;

        //
        // lblServerHint
        //
        lblServerHint.AutoSize = true;
        lblServerHint.Font = new Font("Segoe UI", 8.2F, FontStyle.Italic);
        lblServerHint.ForeColor = Color.DimGray;
        lblServerHint.Location = new Point(185, 53);
        lblServerHint.Name = "lblServerHint";
        lblServerHint.Text = "Ví dụ: http://192.168.1.15:5000 hoặc http://localhost:5000";

        //
        // label1
        //
        label1.AutoSize = true;
        label1.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        label1.Location = new Point(32, 88);
        label1.Name = "label1";
        label1.TabIndex = 0;
        label1.Text = "Tài khoản / Email:";
        label1.Click += label1_Click;

        //
        // txtUsername
        //
        txtUsername.Font = new Font("Segoe UI", 10F);
        txtUsername.Location = new Point(185, 85);
        txtUsername.Name = "txtUsername";
        txtUsername.PlaceholderText = "Nhập tên đăng nhập hoặc email";
        txtUsername.Size = new Size(300, 25);
        txtUsername.TabIndex = 1;
        txtUsername.TextChanged += txtUsername_TextChanged;

        //
        // label2
        //
        label2.AutoSize = true;
        label2.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        label2.Location = new Point(32, 133);
        label2.Name = "label2";
        label2.TabIndex = 2;
        label2.Text = "Mật khẩu:";
        label2.Click += label2_Click;

        //
        // txtPassword
        //
        txtPassword.Font = new Font("Segoe UI", 10F);
        txtPassword.Location = new Point(185, 130);
        txtPassword.Name = "txtPassword";
        txtPassword.PlaceholderText = "Nhập mật khẩu";
        txtPassword.Size = new Size(300, 25);
        txtPassword.TabIndex = 3;
        txtPassword.UseSystemPasswordChar = true;
        txtPassword.TextChanged += txtPassword_TextChanged;

        //
        // chkRememberMe
        //
        chkRememberMe.AutoSize = true;
        chkRememberMe.Font = new Font("Segoe UI", 9.5F);
        chkRememberMe.Location = new Point(185, 174);
        chkRememberMe.Name = "chkRememberMe";
        chkRememberMe.TabIndex = 4;
        chkRememberMe.Text = "Ghi nhớ đăng nhập";
        chkRememberMe.UseVisualStyleBackColor = true;
        chkRememberMe.CheckedChanged += chkRememberMe_CheckedChanged;

        //
        // lnkForgotPassword
        //
        lnkForgotPassword.AutoSize = true;
        lnkForgotPassword.Font = new Font("Segoe UI", 9.5F);
        lnkForgotPassword.Location = new Point(378, 176);
        lnkForgotPassword.Name = "lnkForgotPassword";
        lnkForgotPassword.TabIndex = 6;
        lnkForgotPassword.TabStop = true;
        lnkForgotPassword.Text = "Quên mật khẩu?";
        lnkForgotPassword.LinkClicked += lnkForgotPassword_LinkClicked;

        //
        // btnLogin
        //
        btnLogin.BackColor = Color.FromArgb(243, 114, 44);
        btnLogin.FlatStyle = FlatStyle.Flat;
        btnLogin.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        btnLogin.ForeColor = Color.White;
        btnLogin.Location = new Point(185, 222);
        btnLogin.Name = "btnLogin";
        btnLogin.Size = new Size(145, 40);
        btnLogin.TabIndex = 5;
        btnLogin.Text = "Đăng nhập";
        btnLogin.UseVisualStyleBackColor = false;
        btnLogin.Click += btnLogin_Click;

        //
        // btnRegister
        //
        btnRegister.BackColor = Color.FromArgb(46, 204, 113);
        btnRegister.FlatStyle = FlatStyle.Flat;
        btnRegister.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        btnRegister.ForeColor = Color.White;
        btnRegister.Location = new Point(340, 222);
        btnRegister.Name = "btnRegister";
        btnRegister.Size = new Size(145, 40);
        btnRegister.TabIndex = 6;
        btnRegister.Text = "Đăng ký";
        btnRegister.UseVisualStyleBackColor = false;
        btnRegister.Click += btnRegister_Click;

        //
        // lblErrorMessage
        //
        lblErrorMessage.ForeColor = Color.Red;
        lblErrorMessage.Location = new Point(32, 276);
        lblErrorMessage.Name = "lblErrorMessage";
        lblErrorMessage.Size = new Size(455, 36);
        lblErrorMessage.TabIndex = 7;
        lblErrorMessage.TextAlign = ContentAlignment.MiddleCenter;

        //
        // LoginForm
        //
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(760, 468);
        Controls.Add(pnlCard);
        Controls.Add(lblTitle);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        Name = "LoginForm";
        Text = "Cờ Tư Lệnh Online - Đăng Nhập";
        Load += Form1_Load;
        pnlCard.ResumeLayout(false);
        pnlCard.PerformLayout();
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private Panel pnlCard = null!;
    private Label lblServerUrl = null!;
    private TextBox txtServerUrl = null!;
    private Label lblServerHint = null!;
    private Label label1 = null!;
    private TextBox txtUsername = null!;
    private Label label2 = null!;
    private TextBox txtPassword = null!;
    private CheckBox chkRememberMe = null!;
    private Button btnLogin = null!;
    private Button btnRegister = null!;
    private LinkLabel lnkForgotPassword = null!;
    private Label lblErrorMessage = null!;
    private Label lblTitle = null!;
}
