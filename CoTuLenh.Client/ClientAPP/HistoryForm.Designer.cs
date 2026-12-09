#nullable enable
namespace ClientAPP;

partial class HistoryForm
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
    private DataGridView dgvHistory = null!;
    private Button btnViewMoves = null!;
    private Button btnClose = null!;

    private void InitializeComponent()
    {
        pnlHeader = new Panel();
        picIcon = new PictureBox();
        lblTitle = new Label();
        dgvHistory = new DataGridView();
        btnViewMoves = new Button();
        btnClose = new Button();

        pnlHeader.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)picIcon).BeginInit();
        ((System.ComponentModel.ISupportInitialize)dgvHistory).BeginInit();
        SuspendLayout();

        //
        // pnlHeader
        //
        pnlHeader.Dock = DockStyle.Top;
        pnlHeader.Height = 64;
        pnlHeader.Controls.Add(picIcon);
        pnlHeader.Controls.Add(lblTitle);

        picIcon.Location = new Point(22, 20);
        picIcon.Size = new Size(24, 24);
        picIcon.SizeMode = PictureBoxSizeMode.CenterImage;
        picIcon.Image = TacticalIcons.HistoryClock;

        lblTitle.Text = "LỊCH SỬ CÁC TRẬN ĐÃ ĐẤU";
        lblTitle.Font = new Font("Segoe UI", 13.5F, FontStyle.Bold);
        lblTitle.ForeColor = Color.FromArgb(234, 194, 88);
        lblTitle.Location = new Point(52, 18);
        lblTitle.AutoSize = true;

        //
        // dgvHistory
        //
        dgvHistory.Location = new Point(22, 82);
        dgvHistory.Size = new Size(736, 355);
        dgvHistory.RowHeadersVisible = false;
        dgvHistory.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        dgvHistory.MultiSelect = false;
        dgvHistory.AllowUserToAddRows = false;
        dgvHistory.AllowUserToDeleteRows = false;
        dgvHistory.ReadOnly = true;
        dgvHistory.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

        //
        // btnViewMoves
        //
        btnViewMoves.Text = "Xem biên bản";
        btnViewMoves.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btnViewMoves.BackColor = Color.FromArgb(243, 114, 44);
        btnViewMoves.ForeColor = Color.White;
        btnViewMoves.FlatStyle = FlatStyle.Flat;
        btnViewMoves.Location = new Point(468, 452);
        btnViewMoves.Size = new Size(165, 38);
        btnViewMoves.Click += btnViewMoves_Click;

        //
        // btnClose
        //
        btnClose.Text = "Đóng";
        btnClose.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btnClose.Location = new Point(645, 452);
        btnClose.Size = new Size(113, 38);
        btnClose.Click += (s, e) => this.Close();

        //
        // HistoryForm
        //
        ClientSize = new Size(780, 510);
        Controls.Add(btnClose);
        Controls.Add(btnViewMoves);
        Controls.Add(dgvHistory);
        Controls.Add(pnlHeader);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Text = "Lịch Sử Đấu - Cờ Tư Lệnh Online";

        pnlHeader.ResumeLayout(false);
        pnlHeader.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)picIcon).EndInit();
        ((System.ComponentModel.ISupportInitialize)dgvHistory).EndInit();
        ResumeLayout(false);
        PerformLayout();
    }
}
