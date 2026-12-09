#nullable enable
namespace ClientAPP;

partial class LeaderboardForm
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
    private ComboBox cmbSort = null!;
    private DataGridView dgvLeaderboard = null!;
    private Label lblMyRank = null!;
    private Button btnRefresh = null!;
    private Button btnClose = null!;

    private void InitializeComponent()
    {
        pnlHeader = new Panel();
        picIcon = new PictureBox();
        lblTitle = new Label();
        cmbSort = new ComboBox();
        dgvLeaderboard = new DataGridView();
        lblMyRank = new Label();
        btnRefresh = new Button();
        btnClose = new Button();

        pnlHeader.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)picIcon).BeginInit();
        ((System.ComponentModel.ISupportInitialize)dgvLeaderboard).BeginInit();
        SuspendLayout();

        //
        // pnlHeader
        //
        pnlHeader.Dock = DockStyle.Top;
        pnlHeader.Height = 64;
        pnlHeader.Controls.Add(picIcon);
        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(cmbSort);

        picIcon.Location = new Point(22, 20);
        picIcon.Size = new Size(24, 24);
        picIcon.SizeMode = PictureBoxSizeMode.CenterImage;
        picIcon.Image = TacticalIcons.Trophy;

        lblTitle.Text = "BẢNG XẾP HẠNG CAO THỦ";
        lblTitle.Font = new Font("Segoe UI", 13.5F, FontStyle.Bold);
        lblTitle.ForeColor = Color.FromArgb(234, 194, 88);
        lblTitle.Location = new Point(52, 18);
        lblTitle.AutoSize = true;

        cmbSort.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbSort.Font = new Font("Segoe UI", 9.5F);
        cmbSort.Items.AddRange(new object[] { "Sắp xếp theo Điểm ELO", "Sắp xếp theo Số trận thắng" });
        cmbSort.SelectedIndex = 0;
        cmbSort.Location = new Point(495, 19);
        cmbSort.Size = new Size(205, 28);
        cmbSort.SelectedIndexChanged += cmbSort_SelectedIndexChanged;

        //
        // dgvLeaderboard
        //
        dgvLeaderboard.Location = new Point(22, 82);
        dgvLeaderboard.Size = new Size(678, 345);
        dgvLeaderboard.RowHeadersVisible = false;
        dgvLeaderboard.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        dgvLeaderboard.MultiSelect = false;
        dgvLeaderboard.AllowUserToAddRows = false;
        dgvLeaderboard.AllowUserToDeleteRows = false;
        dgvLeaderboard.ReadOnly = true;
        dgvLeaderboard.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

        //
        // lblMyRank
        //
        lblMyRank.Text = "Vị trí của bạn: --";
        lblMyRank.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        lblMyRank.ForeColor = Color.FromArgb(234, 194, 88);
        lblMyRank.Location = new Point(22, 448);
        lblMyRank.AutoSize = true;

        //
        // btnRefresh
        //
        btnRefresh.Text = "Làm mới";
        btnRefresh.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnRefresh.Location = new Point(458, 442);
        btnRefresh.Size = new Size(120, 36);
        TacticalIcons.ApplyButtonIcon(btnRefresh, TacticalIcons.Refresh);
        btnRefresh.Click += btnRefresh_Click;

        //
        // btnClose
        //
        btnClose.Text = "Đóng";
        btnClose.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnClose.Location = new Point(590, 442);
        btnClose.Size = new Size(110, 36);
        btnClose.Click += (s, e) => this.Close();

        //
        // LeaderboardForm
        //
        ClientSize = new Size(722, 496);
        Controls.Add(btnClose);
        Controls.Add(btnRefresh);
        Controls.Add(lblMyRank);
        Controls.Add(dgvLeaderboard);
        Controls.Add(pnlHeader);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Text = "Bảng Xếp Hạng - Cờ Tư Lệnh Online";

        pnlHeader.ResumeLayout(false);
        pnlHeader.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)picIcon).EndInit();
        ((System.ComponentModel.ISupportInitialize)dgvLeaderboard).EndInit();
        ResumeLayout(false);
        PerformLayout();
    }
}
