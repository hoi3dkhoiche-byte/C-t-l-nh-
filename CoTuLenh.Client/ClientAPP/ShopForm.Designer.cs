#nullable enable
namespace ClientAPP;

partial class ShopForm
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
    private Label lblTitle = null!;
    private Label lblCoinsBalance = null!;
    private Label lblTokensBalance = null!;
    private Button btnClose = null!;

    private Label lblLootboxSection = null!;
    private FlowLayoutPanel flowLootboxes = null!;
    private Label lblSkinsSection = null!;
    private FlowLayoutPanel flowSkins = null!;

    private void InitializeComponent()
    {
        pnlHeader = new Panel();
        picHeaderIcon = new PictureBox();
        lblTitle = new Label();
        lblCoinsBalance = new Label();
        lblTokensBalance = new Label();
        btnClose = new Button();

        lblLootboxSection = new Label();
        flowLootboxes = new FlowLayoutPanel();
        lblSkinsSection = new Label();
        flowSkins = new FlowLayoutPanel();

        pnlHeader.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)picHeaderIcon).BeginInit();
        SuspendLayout();

        //
        // pnlHeader
        //
        pnlHeader.Dock = DockStyle.Top;
        pnlHeader.Size = new Size(940, 68);
        pnlHeader.Controls.Add(picHeaderIcon);
        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblCoinsBalance);
        pnlHeader.Controls.Add(lblTokensBalance);
        pnlHeader.Controls.Add(btnClose);

        picHeaderIcon.Location = new Point(22, 22);
        picHeaderIcon.Size = new Size(24, 24);
        picHeaderIcon.SizeMode = PictureBoxSizeMode.CenterImage;
        picHeaderIcon.Image = TacticalIcons.Coin;

        lblTitle.Text = "CỬA HÀNG QUÂN TRANG";
        lblTitle.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
        lblTitle.ForeColor = Color.FromArgb(234, 194, 88);
        lblTitle.Location = new Point(52, 20);
        lblTitle.AutoSize = true;

        lblCoinsBalance.Text = "0 Xu";
        lblCoinsBalance.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        lblCoinsBalance.ForeColor = Color.FromArgb(234, 194, 88);
        lblCoinsBalance.Location = new Point(430, 23);
        lblCoinsBalance.Size = new Size(185, 22);
        lblCoinsBalance.TextAlign = ContentAlignment.MiddleRight;

        lblTokensBalance.Text = "0 Token";
        lblTokensBalance.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        lblTokensBalance.ForeColor = Color.FromArgb(118, 184, 240);
        lblTokensBalance.Location = new Point(625, 23);
        lblTokensBalance.Size = new Size(165, 22);
        lblTokensBalance.TextAlign = ContentAlignment.MiddleRight;

        btnClose.Text = "Đóng";
        btnClose.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnClose.Location = new Point(808, 17);
        btnClose.Size = new Size(106, 34);
        btnClose.Click += (s, e) => this.Close();

        //
        // Sections
        //
        lblLootboxSection.Text = "HÒM TIẾP TẾ & LOOTBOX (MỞ SKIN HOẶC TOKEN)";
        lblLootboxSection.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        lblLootboxSection.ForeColor = Color.FromArgb(234, 194, 88);
        lblLootboxSection.Location = new Point(24, 84);
        lblLootboxSection.AutoSize = true;

        flowLootboxes.Location = new Point(20, 112);
        flowLootboxes.Size = new Size(900, 250);
        flowLootboxes.WrapContents = false;

        lblSkinsSection.Text = "KHO SKIN QUÂN CỜ";
        lblSkinsSection.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        lblSkinsSection.ForeColor = Color.FromArgb(234, 194, 88);
        lblSkinsSection.Location = new Point(24, 376);
        lblSkinsSection.AutoSize = true;

        flowSkins.Location = new Point(20, 404);
        flowSkins.Size = new Size(900, 252);
        flowSkins.WrapContents = false;

        //
        // ShopForm
        //
        ClientSize = new Size(940, 676);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Text = "Cửa Hàng - Cờ Tư Lệnh Online";
        Controls.Add(flowSkins);
        Controls.Add(lblSkinsSection);
        Controls.Add(flowLootboxes);
        Controls.Add(lblLootboxSection);
        Controls.Add(pnlHeader);

        pnlHeader.ResumeLayout(false);
        pnlHeader.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)picHeaderIcon).EndInit();
        ResumeLayout(false);
        PerformLayout();
    }
}

