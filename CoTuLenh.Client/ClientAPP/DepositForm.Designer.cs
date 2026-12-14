#nullable enable
namespace ClientAPP;

partial class DepositForm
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
    private Label lblCurrentBalance = null!;
    private GroupBox grpPackages = null!;
    private RadioButton rad20k = null!;
    private RadioButton rad50k = null!;
    private RadioButton rad100k = null!;
    private RadioButton rad200k = null!;
    private RadioButton rad500k = null!;

    private GroupBox grpMethods = null!;
    private RadioButton radQR = null!;
    private RadioButton radMomo = null!;
    private RadioButton radATM = null!;

    private Button btnConfirm = null!;
    private Button btnClose = null!;
    private Label lblHistoryTitle = null!;
    private ListBox lstDepositHistory = null!;

    private void InitializeComponent()
    {
        pnlHeader = new Panel();
        picIcon = new PictureBox();
        lblTitle = new Label();
        lblCurrentBalance = new Label();
        grpPackages = new GroupBox();
        rad20k = new RadioButton();
        rad50k = new RadioButton();
        rad100k = new RadioButton();
        rad200k = new RadioButton();
        rad500k = new RadioButton();

        grpMethods = new GroupBox();
        radQR = new RadioButton();
        radMomo = new RadioButton();
        radATM = new RadioButton();

        btnConfirm = new Button();
        btnClose = new Button();
        lblHistoryTitle = new Label();
        lstDepositHistory = new ListBox();

        pnlHeader.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)picIcon).BeginInit();
        grpPackages.SuspendLayout();
        grpMethods.SuspendLayout();
        SuspendLayout();

        // pnlHeader
        pnlHeader.Dock = DockStyle.Top;
        pnlHeader.Height = 64;
        pnlHeader.Controls.Add(picIcon);
        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblCurrentBalance);

        picIcon.Location = new Point(22, 21);
        picIcon.Size = new Size(22, 22);
        picIcon.SizeMode = PictureBoxSizeMode.CenterImage;
        picIcon.Image = TacticalIcons.Coin;

        lblTitle.Text = "NẠP XU TÀI KHOẢN";
        lblTitle.Font = new Font("Segoe UI", 13.5F, FontStyle.Bold);
        lblTitle.ForeColor = Color.FromArgb(234, 194, 88);
        lblTitle.Location = new Point(50, 18);
        lblTitle.AutoSize = true;

        lblCurrentBalance.Text = "Số dư hiện tại: 0 Xu";
        lblCurrentBalance.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        lblCurrentBalance.ForeColor = Color.FromArgb(234, 194, 88);
        lblCurrentBalance.Location = new Point(365, 21);
        lblCurrentBalance.Size = new Size(265, 24);
        lblCurrentBalance.TextAlign = ContentAlignment.MiddleRight;

        // grpPackages
        grpPackages.Text = "Chọn gói nạp";
        grpPackages.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        grpPackages.Location = new Point(24, 82);
        grpPackages.Size = new Size(344, 168);
        grpPackages.Controls.Add(rad20k);
        grpPackages.Controls.Add(rad50k);
        grpPackages.Controls.Add(rad100k);
        grpPackages.Controls.Add(rad200k);
        grpPackages.Controls.Add(rad500k);

        rad20k.Text = "20,000 Xu (20.000 VNĐ)";
        rad20k.Font = new Font("Segoe UI", 9.5F);
        rad20k.Location = new Point(18, 28);
        rad20k.AutoSize = true;

        rad50k.Text = "50,000 Xu (50.000 VNĐ)";
        rad50k.Font = new Font("Segoe UI", 9.5F);
        rad50k.Location = new Point(18, 54);
        rad50k.AutoSize = true;

        rad100k.Text = "100,000 Xu + tặng 10,000 Xu";
        rad100k.Font = new Font("Segoe UI", 9.5F);
        rad100k.Location = new Point(18, 80);
        rad100k.Checked = true;
        rad100k.AutoSize = true;

        rad200k.Text = "200,000 Xu + tặng 30,000 Xu";
        rad200k.Font = new Font("Segoe UI", 9.5F);
        rad200k.Location = new Point(18, 106);
        rad200k.AutoSize = true;

        rad500k.Text = "500,000 Xu + tặng 100,000 Xu";
        rad500k.Font = new Font("Segoe UI", 9.5F);
        rad500k.Location = new Point(18, 132);
        rad500k.AutoSize = true;

        // grpMethods
        grpMethods.Text = "Phương thức thanh toán";
        grpMethods.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        grpMethods.Location = new Point(386, 82);
        grpMethods.Size = new Size(242, 168);
        grpMethods.Controls.Add(radQR);
        grpMethods.Controls.Add(radMomo);
        grpMethods.Controls.Add(radATM);

        radQR.Text = "Quét mã QR Ngân hàng";
        radQR.Font = new Font("Segoe UI", 9.5F);
        radQR.Location = new Point(18, 34);
        radQR.Checked = true;
        radQR.AutoSize = true;

        radMomo.Text = "Ví điện tử MoMo";
        radMomo.Font = new Font("Segoe UI", 9.5F);
        radMomo.Location = new Point(18, 72);
        radMomo.AutoSize = true;

        radATM.Text = "Thẻ ATM Nội địa";
        radATM.Font = new Font("Segoe UI", 9.5F);
        radATM.Location = new Point(18, 110);
        radATM.AutoSize = true;

        // btnConfirm
        btnConfirm.Text = "Xác nhận nạp ngay";
        btnConfirm.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        btnConfirm.BackColor = Color.FromArgb(39, 174, 96);
        btnConfirm.ForeColor = Color.White;
        btnConfirm.FlatStyle = FlatStyle.Flat;
        btnConfirm.Location = new Point(24, 266);
        btnConfirm.Size = new Size(344, 42);
        TacticalIcons.ApplyButtonIcon(btnConfirm, TacticalIcons.Check);
        btnConfirm.Click += btnConfirm_Click;

        // btnClose
        btnClose.Text = "Đóng";
        btnClose.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btnClose.Location = new Point(386, 266);
        btnClose.Size = new Size(242, 42);
        btnClose.Click += (s, e) => this.Close();

        // History
        lblHistoryTitle.Text = "Lịch sử nạp gần đây:";
        lblHistoryTitle.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        lblHistoryTitle.Location = new Point(24, 324);
        lblHistoryTitle.AutoSize = true;

        lstDepositHistory.Location = new Point(24, 352);
        lstDepositHistory.Size = new Size(604, 128);

        // Form
        AutoScaleDimensions = new SizeF(96F, 96F);  
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(652, 502);
        Controls.Add(lstDepositHistory);
        Controls.Add(lblHistoryTitle);
        Controls.Add(btnClose);
        Controls.Add(btnConfirm);
        Controls.Add(grpMethods);
        Controls.Add(grpPackages);
        Controls.Add(pnlHeader);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Text = "Nạp Xu - Cờ Tư Lệnh Online";

        pnlHeader.ResumeLayout(false);
        pnlHeader.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)picIcon).EndInit();
        grpPackages.ResumeLayout(false);
        grpPackages.PerformLayout();
        grpMethods.ResumeLayout(false);
        grpMethods.PerformLayout();
        ResumeLayout(false);
        PerformLayout();
    }
}
