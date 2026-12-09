#nullable enable
namespace ClientAPP;

partial class RoomListForm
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
    private Button btnBack = null!;
    private Label lblTitle = null!;
    private Label lblUserSummary = null!;

    private Panel pnlActionBar = null!;
    private Label lblSectionTitle = null!;
    private Button btnCreateRoom = null!;
    private TextBox txtRoomCode = null!;
    private Button btnJoinByCode = null!;
    private Button btnRefresh = null!;
    private FlowLayoutPanel flowRooms = null!;

    private void InitializeComponent()
    {
        pnlHeader = new Panel();
        btnBack = new Button();
        lblTitle = new Label();
        lblUserSummary = new Label();

        pnlActionBar = new Panel();
        lblSectionTitle = new Label();
        btnCreateRoom = new Button();
        txtRoomCode = new TextBox();
        btnJoinByCode = new Button();
        btnRefresh = new Button();
        flowRooms = new FlowLayoutPanel();

        pnlHeader.SuspendLayout();
        pnlActionBar.SuspendLayout();
        SuspendLayout();

        //
        // pnlHeader
        //
        pnlHeader.BackColor = Color.FromArgb(16, 25, 42);
        pnlHeader.Dock = DockStyle.Top;
        pnlHeader.Size = new Size(1050, 68);
        pnlHeader.Controls.Add(btnBack);
        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblUserSummary);

        // btnBack
        btnBack.Text = "Trang chủ";
        btnBack.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnBack.BackColor = Color.FromArgb(30, 48, 76);
        btnBack.ForeColor = Color.White;
        btnBack.FlatStyle = FlatStyle.Flat;
        btnBack.FlatAppearance.BorderColor = Color.FromArgb(72, 130, 190);
        btnBack.FlatAppearance.BorderSize = 1;
        btnBack.Size = new Size(125, 34);
        btnBack.Location = new Point(20, 17);
        btnBack.Cursor = Cursors.Hand;
        TacticalIcons.ApplyButtonIcon(btnBack, TacticalIcons.BackArrow);
        btnBack.Click += btnBack_Click;

        // lblTitle
        lblTitle.Text = "DANH SÁCH PHÒNG ĐẤU";
        lblTitle.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
        lblTitle.ForeColor = Color.FromArgb(241, 196, 15);
        lblTitle.Location = new Point(165, 20);
        lblTitle.AutoSize = true;

        // lblUserSummary
        lblUserSummary.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        lblUserSummary.ForeColor = Color.FromArgb(210, 226, 245);
        lblUserSummary.Location = new Point(560, 23);
        lblUserSummary.Size = new Size(470, 24);
        lblUserSummary.TextAlign = ContentAlignment.MiddleRight;
        lblUserSummary.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        //
        // pnlActionBar
        //
        pnlActionBar.Dock = DockStyle.Top;
        pnlActionBar.Size = new Size(1050, 64);
        pnlActionBar.BackColor = Color.White;
        pnlActionBar.Padding = new Padding(20, 14, 20, 14);
        pnlActionBar.Controls.Add(lblSectionTitle);
        pnlActionBar.Controls.Add(btnCreateRoom);
        pnlActionBar.Controls.Add(txtRoomCode);
        pnlActionBar.Controls.Add(btnJoinByCode);
        pnlActionBar.Controls.Add(btnRefresh);

        // lblSectionTitle
        lblSectionTitle.Text = "Phòng chờ trực tuyến";
        lblSectionTitle.Font = new Font("Segoe UI", 11.5F, FontStyle.Bold);
        lblSectionTitle.ForeColor = Color.FromArgb(31, 58, 95);
        lblSectionTitle.Location = new Point(20, 20);
        lblSectionTitle.AutoSize = true;

        // btnCreateRoom
        btnCreateRoom.Text = "Tạo phòng mới";
        btnCreateRoom.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btnCreateRoom.BackColor = Color.FromArgb(39, 174, 96);
        btnCreateRoom.ForeColor = Color.White;
        btnCreateRoom.FlatStyle = FlatStyle.Flat;
        btnCreateRoom.FlatAppearance.BorderSize = 0;
        btnCreateRoom.Size = new Size(165, 36);
        btnCreateRoom.Location = new Point(405, 14);
        btnCreateRoom.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnCreateRoom.Cursor = Cursors.Hand;
        TacticalIcons.ApplyButtonIcon(btnCreateRoom, TacticalIcons.Plus);
        btnCreateRoom.Click += btnCreateRoom_Click;

        // txtRoomCode
        txtRoomCode.PlaceholderText = "Nhập mã phòng...";
        txtRoomCode.Font = new Font("Segoe UI", 10F);
        txtRoomCode.Size = new Size(155, 30);
        txtRoomCode.Location = new Point(582, 17);
        txtRoomCode.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        // btnJoinByCode
        btnJoinByCode.Text = "Vào bằng mã";
        btnJoinByCode.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnJoinByCode.BackColor = Color.FromArgb(243, 114, 44);
        btnJoinByCode.ForeColor = Color.White;
        btnJoinByCode.FlatStyle = FlatStyle.Flat;
        btnJoinByCode.FlatAppearance.BorderSize = 0;
        btnJoinByCode.Size = new Size(125, 32);
        btnJoinByCode.Location = new Point(747, 16);
        btnJoinByCode.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnJoinByCode.Cursor = Cursors.Hand;
        btnJoinByCode.Click += btnJoinByCode_Click;

        // btnRefresh
        btnRefresh.Text = "Reset danh sách";
        btnRefresh.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnRefresh.BackColor = Color.FromArgb(235, 240, 245);
        btnRefresh.ForeColor = Color.FromArgb(31, 58, 95);
        btnRefresh.FlatStyle = FlatStyle.Flat;
        btnRefresh.FlatAppearance.BorderSize = 1;
        btnRefresh.FlatAppearance.BorderColor = Color.LightGray;
        btnRefresh.Size = new Size(148, 32);
        btnRefresh.Location = new Point(882, 16);
        btnRefresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnRefresh.Cursor = Cursors.Hand;
        TacticalIcons.ApplyButtonIcon(btnRefresh, TacticalIcons.Refresh);
        btnRefresh.Click += btnRefresh_Click;

        //
        // flowRooms
        //
        flowRooms.Dock = DockStyle.Fill;
        flowRooms.AutoScroll = true;
        flowRooms.BackColor = Color.FromArgb(244, 246, 249);
        flowRooms.Padding = new Padding(15);

        //
        // RoomListForm
        //
        ClientSize = new Size(1050, 650);
        MinimumSize = new Size(880, 520);
        Controls.Add(flowRooms);
        Controls.Add(pnlActionBar);
        Controls.Add(pnlHeader);
        Text = "Cờ Tư Lệnh Online - Danh sách phòng & Tạo phòng";
        StartPosition = FormStartPosition.CenterParent;

        pnlHeader.ResumeLayout(false);
        pnlHeader.PerformLayout();
        pnlActionBar.ResumeLayout(false);
        pnlActionBar.PerformLayout();
        ResumeLayout(false);
    }
}

