#nullable enable
namespace ClientAPP;

partial class SettingsForm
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
    private Label lblTitle = null!;
    private Label lblSubtitle = null!;

    private Panel pnlAnimCard = null!;
    private Label lblAnimTitle = null!;
    private Label lblAnimDesc = null!;
    private Button btnToggleAnim = null!;

    private Panel pnlSfxCard = null!;
    private Label lblSfxTitle = null!;
    private Label lblSfxDesc = null!;
    private Button btnToggleSfx = null!;
    private Button btnTestSfx = null!;

    private Panel pnlBgmCard = null!;
    private Label lblBgmTitle = null!;
    private Label lblBgmValue = null!;
    private TrackBar trkBgmVolume = null!;

    private Panel pnlStatusCard = null!;
    private Label lblServerStatus = null!;

    private Button btnResetDefault = null!;
    private Button btnLogout = null!;
    private Button btnSaveClose = null!;

    private void InitializeComponent()
    {
        pnlHeader = new Panel();
        lblTitle = new Label();
        lblSubtitle = new Label();

        pnlAnimCard = new Panel();
        lblAnimTitle = new Label();
        lblAnimDesc = new Label();
        btnToggleAnim = new Button();

        pnlSfxCard = new Panel();
        lblSfxTitle = new Label();
        lblSfxDesc = new Label();
        btnToggleSfx = new Button();
        btnTestSfx = new Button();

        pnlBgmCard = new Panel();
        lblBgmTitle = new Label();
        lblBgmValue = new Label();
        trkBgmVolume = new TrackBar();

        pnlStatusCard = new Panel();
        lblServerStatus = new Label();

        btnResetDefault = new Button();
        btnLogout = new Button();
        btnSaveClose = new Button();

        pnlHeader.SuspendLayout();
        pnlAnimCard.SuspendLayout();
        pnlSfxCard.SuspendLayout();
        pnlBgmCard.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)trkBgmVolume).BeginInit();
        pnlStatusCard.SuspendLayout();
        SuspendLayout();

        //
        // pnlHeader
        //
        pnlHeader.BackColor = Color.FromArgb(18, 21, 24);
        pnlHeader.Dock = DockStyle.Top;
        pnlHeader.Height = 72;
        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblSubtitle);

        lblTitle.Text = "CÀI ĐẶT HỆ THỐNG";
        lblTitle.Font = new Font("Segoe UI", 14.5F, FontStyle.Bold);
        lblTitle.ForeColor = Color.FromArgb(234, 194, 88);
        lblTitle.Location = new Point(24, 14);
        lblTitle.AutoSize = true;

        lblSubtitle.Text = "Tùy chỉnh hiệu ứng chiến trường và âm thanh giao diện";
        lblSubtitle.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
        lblSubtitle.ForeColor = Color.FromArgb(165, 174, 182);
        lblSubtitle.Location = new Point(25, 42);
        lblSubtitle.AutoSize = true;

        //
        // pnlAnimCard
        //
        pnlAnimCard.BackColor = Color.FromArgb(30, 34, 38);
        pnlAnimCard.Location = new Point(24, 92);
        pnlAnimCard.Size = new Size(472, 96);
        pnlAnimCard.Controls.Add(lblAnimTitle);
        pnlAnimCard.Controls.Add(lblAnimDesc);
        pnlAnimCard.Controls.Add(btnToggleAnim);

        lblAnimTitle.Text = "Hiệu ứng chuyển động (Animation)";
        lblAnimTitle.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        lblAnimTitle.ForeColor = Color.White;
        lblAnimTitle.Location = new Point(18, 16);
        lblAnimTitle.AutoSize = true;

        lblAnimDesc.Text = "Bật/tắt hiệu ứng di chuyển quân, cháy nổ trên bàn cờ\nvà chuyển động hover tăng tốc trên trang chủ.";
        lblAnimDesc.Font = new Font("Segoe UI", 8.8F);
        lblAnimDesc.ForeColor = Color.FromArgb(178, 186, 194);
        lblAnimDesc.Location = new Point(18, 44);
        lblAnimDesc.Size = new Size(320, 40);

        btnToggleAnim.Text = "BẬT";
        btnToggleAnim.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btnToggleAnim.FlatStyle = FlatStyle.Flat;
        btnToggleAnim.FlatAppearance.BorderSize = 1;
        btnToggleAnim.Size = new Size(96, 38);
        btnToggleAnim.Location = new Point(358, 29);
        btnToggleAnim.Cursor = Cursors.Hand;
        btnToggleAnim.Click += btnToggleAnim_Click;

        //
        // pnlSfxCard
        //
        pnlSfxCard.BackColor = Color.FromArgb(30, 34, 38);
        pnlSfxCard.Location = new Point(24, 202);
        pnlSfxCard.Size = new Size(472, 108);
        pnlSfxCard.Controls.Add(lblSfxTitle);
        pnlSfxCard.Controls.Add(lblSfxDesc);
        pnlSfxCard.Controls.Add(btnToggleSfx);
        pnlSfxCard.Controls.Add(btnTestSfx);

        lblSfxTitle.Text = "Âm thanh hiệu ứng (SFX)";
        lblSfxTitle.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        lblSfxTitle.ForeColor = Color.White;
        lblSfxTitle.Location = new Point(18, 16);
        lblSfxTitle.AutoSize = true;

        lblSfxDesc.Text = "Bật/tắt âm thanh khi nhấn nút, di chuyển quân\nvà tiếng nổ khi ăn quân trên bàn cờ.";
        lblSfxDesc.Font = new Font("Segoe UI", 8.8F);
        lblSfxDesc.ForeColor = Color.FromArgb(178, 186, 194);
        lblSfxDesc.Location = new Point(18, 44);
        lblSfxDesc.Size = new Size(255, 42);

        btnTestSfx.Text = "Thử âm";
        btnTestSfx.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        btnTestSfx.BackColor = Color.FromArgb(44, 48, 54);
        btnTestSfx.ForeColor = Color.FromArgb(222, 228, 234);
        btnTestSfx.FlatStyle = FlatStyle.Flat;
        btnTestSfx.FlatAppearance.BorderColor = Color.FromArgb(110, 120, 130);
        btnTestSfx.FlatAppearance.BorderSize = 1;
        btnTestSfx.Size = new Size(74, 38);
        btnTestSfx.Location = new Point(276, 35);
        btnTestSfx.Cursor = Cursors.Hand;
        btnTestSfx.Click += btnTestSfx_Click;

        btnToggleSfx.Text = "BẬT";
        btnToggleSfx.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btnToggleSfx.FlatStyle = FlatStyle.Flat;
        btnToggleSfx.FlatAppearance.BorderSize = 1;
        btnToggleSfx.Size = new Size(96, 38);
        btnToggleSfx.Location = new Point(358, 35);
        btnToggleSfx.Cursor = Cursors.Hand;
        btnToggleSfx.Click += btnToggleSfx_Click;

        //
        // pnlBgmCard
        //
        pnlBgmCard.BackColor = Color.FromArgb(30, 34, 38);
        pnlBgmCard.Location = new Point(24, 322);
        pnlBgmCard.Size = new Size(472, 90);
        pnlBgmCard.Controls.Add(lblBgmTitle);
        pnlBgmCard.Controls.Add(lblBgmValue);
        pnlBgmCard.Controls.Add(trkBgmVolume);

        lblBgmTitle.Text = "Âm lượng nhạc nền sảnh (BGM)";
        lblBgmTitle.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        lblBgmTitle.ForeColor = Color.White;
        lblBgmTitle.Location = new Point(18, 12);
        lblBgmTitle.AutoSize = true;

        lblBgmValue.Text = "60%";
        lblBgmValue.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        lblBgmValue.ForeColor = Color.FromArgb(234, 194, 88);
        lblBgmValue.Location = new Point(380, 13);
        lblBgmValue.Size = new Size(74, 22);
        lblBgmValue.TextAlign = ContentAlignment.MiddleRight;

        trkBgmVolume.Minimum = 0;
        trkBgmVolume.Maximum = 100;
        trkBgmVolume.TickFrequency = 10;
        trkBgmVolume.SmallChange = 5;
        trkBgmVolume.LargeChange = 10;
        trkBgmVolume.Location = new Point(16, 40);
        trkBgmVolume.Size = new Size(440, 42);
        trkBgmVolume.BackColor = Color.FromArgb(30, 34, 38);
        trkBgmVolume.Scroll += trkBgmVolume_Scroll;

        //
        // pnlStatusCard
        //
        pnlStatusCard.BackColor = Color.FromArgb(24, 27, 30);
        pnlStatusCard.Location = new Point(24, 424);
        pnlStatusCard.Size = new Size(472, 46);
        pnlStatusCard.Controls.Add(lblServerStatus);

        lblServerStatus.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
        lblServerStatus.ForeColor = Color.FromArgb(182, 192, 200);
        lblServerStatus.Location = new Point(16, 13);
        lblServerStatus.Size = new Size(440, 20);

        //
        // Footer Buttons
        //
        btnResetDefault.Text = "Mặc định";
        btnResetDefault.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnResetDefault.BackColor = Color.FromArgb(42, 46, 50);
        btnResetDefault.ForeColor = Color.FromArgb(215, 222, 228);
        btnResetDefault.FlatStyle = FlatStyle.Flat;
        btnResetDefault.FlatAppearance.BorderColor = Color.FromArgb(100, 110, 118);
        btnResetDefault.FlatAppearance.BorderSize = 1;
        btnResetDefault.Size = new Size(120, 38);
        btnResetDefault.Location = new Point(24, 486);
        btnResetDefault.Cursor = Cursors.Hand;
        btnResetDefault.Click += btnResetDefault_Click;

        btnLogout.Text = "Đăng xuất";
        btnLogout.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnLogout.BackColor = Color.FromArgb(168, 52, 46);
        btnLogout.ForeColor = Color.White;
        btnLogout.FlatStyle = FlatStyle.Flat;
        btnLogout.FlatAppearance.BorderColor = Color.FromArgb(220, 110, 100);
        btnLogout.FlatAppearance.BorderSize = 1;
        btnLogout.Size = new Size(135, 38);
        btnLogout.Location = new Point(156, 486);
        btnLogout.Cursor = Cursors.Hand;
        btnLogout.Click += btnLogout_Click;

        btnSaveClose.Text = "Lưu & Đóng";
        btnSaveClose.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btnSaveClose.BackColor = Color.FromArgb(194, 126, 26);
        btnSaveClose.ForeColor = Color.White;
        btnSaveClose.FlatStyle = FlatStyle.Flat;
        btnSaveClose.FlatAppearance.BorderColor = Color.FromArgb(242, 210, 110);
        btnSaveClose.FlatAppearance.BorderSize = 1;
        btnSaveClose.Size = new Size(155, 38);
        btnSaveClose.Location = new Point(341, 486);
        btnSaveClose.Cursor = Cursors.Hand;
        btnSaveClose.Click += btnSaveClose_Click;

        //
        // SettingsForm
        //
        ClientSize = new Size(520, 544);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(20, 23, 25);
        Text = "Cờ Tư Lệnh Online - Cài Đặt";
        Controls.Add(pnlHeader);
        Controls.Add(pnlAnimCard);
        Controls.Add(pnlSfxCard);
        Controls.Add(pnlBgmCard);
        Controls.Add(pnlStatusCard);
        Controls.Add(btnResetDefault);
        Controls.Add(btnLogout);
        Controls.Add(btnSaveClose);

        pnlHeader.ResumeLayout(false);
        pnlHeader.PerformLayout();
        pnlAnimCard.ResumeLayout(false);
        pnlAnimCard.PerformLayout();
        pnlSfxCard.ResumeLayout(false);
        pnlSfxCard.PerformLayout();
        pnlBgmCard.ResumeLayout(false);
        pnlBgmCard.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)trkBgmVolume).EndInit();
        pnlStatusCard.ResumeLayout(false);
        ResumeLayout(false);
    }
}

