#nullable enable
namespace ClientAPP;

partial class ReputationForm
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
    private PictureBox picIcon = null!;
    private Label lblTitle = null!;

    private Panel pnlGaugeCard = null!;
    private Label lblTier = null!;
    private Label lblStatus = null!;

    private Panel pnlRulesCard = null!;
    private Label lblRulesTitle = null!;
    private Label lblRulesBody = null!;

    private Button btnClose = null!;

    private void InitializeComponent()
    {
        pnlHeader = new Panel();
        picIcon = new PictureBox();
        lblTitle = new Label();

        pnlGaugeCard = new Panel();
        lblTier = new Label();
        lblStatus = new Label();

        pnlRulesCard = new Panel();
        lblRulesTitle = new Label();
        lblRulesBody = new Label();

        btnClose = new Button();

        pnlHeader.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)picIcon).BeginInit();
        pnlGaugeCard.SuspendLayout();
        pnlRulesCard.SuspendLayout();
        SuspendLayout();

        // pnlHeader
        pnlHeader.Dock = DockStyle.Top;
        pnlHeader.Size = new Size(560, 64);
        pnlHeader.Controls.Add(picIcon);
        pnlHeader.Controls.Add(lblTitle);

        picIcon.Location = new Point(22, 22);
        picIcon.Size = new Size(20, 20);
        picIcon.SizeMode = PictureBoxSizeMode.CenterImage;
        picIcon.Image = TacticalIcons.Shield;

        lblTitle.Text = "ĐIỂM UY TÍN & THÁI ĐỘ THI ĐẤU";
        lblTitle.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
        lblTitle.ForeColor = Color.FromArgb(234, 194, 88);
        lblTitle.Location = new Point(48, 19);
        lblTitle.AutoSize = true;

        // pnlGaugeCard
        pnlGaugeCard.Location = new Point(24, 82);
        pnlGaugeCard.Size = new Size(512, 160);
        pnlGaugeCard.BorderStyle = BorderStyle.FixedSingle;
        pnlGaugeCard.Controls.Add(lblTier);
        pnlGaugeCard.Controls.Add(lblStatus);

        lblTier.Text = "Xếp loại: MẪU MỰC";
        lblTier.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
        lblTier.Location = new Point(176, 36);
        lblTier.Size = new Size(315, 28);

        lblStatus.Text = "Trạng thái: Bình thường";
        lblStatus.Font = new Font("Segoe UI", 9.8F);
        lblStatus.Location = new Point(176, 70);
        lblStatus.Size = new Size(315, 68);

        // pnlRulesCard
        pnlRulesCard.Location = new Point(24, 258);
        pnlRulesCard.Size = new Size(512, 168);
        pnlRulesCard.BorderStyle = BorderStyle.FixedSingle;
        pnlRulesCard.Controls.Add(lblRulesTitle);
        pnlRulesCard.Controls.Add(lblRulesBody);

        lblRulesTitle.Text = "QUY TẮC HỆ THỐNG UY TÍN";
        lblRulesTitle.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        lblRulesTitle.ForeColor = Color.FromArgb(234, 194, 88);
        lblRulesTitle.Location = new Point(18, 14);
        lblRulesTitle.AutoSize = true;

        lblRulesBody.Text =
            "• Điểm uy tín tối đa là 10/10.\n" +
            "• Khi uy tín dưới 6/10, việc vào phòng chờ cần được chủ phòng phê duyệt.\n" +
            "• Thoát trận giữa chừng sẽ bị trừ điểm (-2 / -3 / -4 điểm theo mức độ).\n" +
            "• Nếu điểm uy tín về 0, tài khoản sẽ bị tạm khóa thi đấu trong 7 ngày.\n" +
            "• Hoàn thành trọn vẹn các ván đấu để phục hồi điểm uy tín.";
        lblRulesBody.Font = new Font("Segoe UI", 9.2F);
        lblRulesBody.Location = new Point(18, 44);
        lblRulesBody.Size = new Size(476, 112);

        // btnClose
        btnClose.Text = "Đóng";
        btnClose.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btnClose.Location = new Point(406, 442);
        btnClose.Size = new Size(130, 38);
        btnClose.Click += (s, e) => this.Close();

        // ReputationForm
        ClientSize = new Size(560, 498);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Text = "Uy Tín - Cờ Tư Lệnh Online";
        Controls.Add(btnClose);
        Controls.Add(pnlRulesCard);
        Controls.Add(pnlGaugeCard);
        Controls.Add(pnlHeader);

        pnlHeader.ResumeLayout(false);
        pnlHeader.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)picIcon).EndInit();
        pnlGaugeCard.ResumeLayout(false);
        pnlRulesCard.ResumeLayout(false);
        pnlRulesCard.PerformLayout();
        ResumeLayout(false);
    }
}
