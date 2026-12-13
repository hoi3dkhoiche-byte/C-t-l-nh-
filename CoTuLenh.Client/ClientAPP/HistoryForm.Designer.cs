#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace ClientAPP;

partial class HistoryForm
{
    private System.ComponentModel.IContainer? components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            components?.Dispose();
            DisposeAvatarCache();
        }
        base.Dispose(disposing);
    }

    private DoubleBufferedPanel pnlHeader = null!;
    private DoubleBufferedPanel pnlToolbar = null!;
    private DoubleBufferedPanel pnlSearch = null!;
    private TextBox txtSearch = null!;
    private ComboBox cmbSort = null!;
    private ComboBox cmbTime = null!;
    private Button btnRefresh = null!;
    private DoubleBufferedPanel pnlList = null!;
    private DoubleBufferedPanel pnlFooter = null!;
    private Label lblShowing = null!;
    private FlowLayoutPanel flowPagination = null!;

    private void InitializeComponent()
    {
        pnlHeader = new DoubleBufferedPanel();
        pnlToolbar = new DoubleBufferedPanel();
        pnlSearch = new DoubleBufferedPanel();
        txtSearch = new TextBox();
        cmbSort = new ComboBox();
        cmbTime = new ComboBox();
        btnRefresh = new Button();
        pnlList = new DoubleBufferedPanel();
        pnlFooter = new DoubleBufferedPanel();
        lblShowing = new Label();
        flowPagination = new FlowLayoutPanel();

        SuspendLayout();
        pnlToolbar.SuspendLayout();
        pnlSearch.SuspendLayout();
        pnlFooter.SuspendLayout();

        //
        // pnlHeader
        //
        pnlHeader.Dock = DockStyle.Top;
        pnlHeader.Height = 78;
        pnlHeader.BackColor = BattlefieldTheme.BgHeader;
        pnlHeader.Paint += PnlHeader_Paint;

        //
        // pnlToolbar
        //
        pnlToolbar.Dock = DockStyle.Top;
        pnlToolbar.Height = 52;
        pnlToolbar.BackColor = BattlefieldTheme.BgDark;
        pnlToolbar.Padding = new Padding(24, 10, 24, 6);

        //
        // pnlSearch
        //
        pnlSearch.Size = new Size(250, 34);
        pnlSearch.BackColor = BattlefieldTheme.BgInput;
        pnlSearch.Paint += PnlSearch_Paint;
        pnlSearch.Controls.Add(txtSearch);

        txtSearch.BorderStyle = BorderStyle.None;
        txtSearch.BackColor = BattlefieldTheme.BgInput;
        txtSearch.ForeColor = BattlefieldTheme.TextPrimary;
        txtSearch.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        txtSearch.PlaceholderText = "Tìm mã trận, đối thủ...";
        txtSearch.Location = new Point(34, 8);
        txtSearch.Size = new Size(204, 20);
        txtSearch.TextChanged += (_, _) =>
        {
            _currentPage = 1;
            ApplyFilterAndBind();
        };

        //
        // cmbSort
        //
        cmbSort.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbSort.FlatStyle = FlatStyle.Flat;
        cmbSort.BackColor = BattlefieldTheme.BgInput;
        cmbSort.ForeColor = BattlefieldTheme.TextPrimary;
        cmbSort.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        cmbSort.Size = new Size(190, 32);
        cmbSort.Items.AddRange(new object[]
        {
            "Sắp xếp: Mới nhất",
            "Sắp xếp: Cũ nhất",
            "Sắp xếp: ELO cao nhất",
            "Sắp xếp: Tiền cược cao nhất"
        });
        cmbSort.SelectedIndex = 0;
        cmbSort.SelectedIndexChanged += (_, _) =>
        {
            SfxService.PlayClick();
            _currentPage = 1;
            ApplyFilterAndBind();
        };

        //
        // cmbTime
        //
        cmbTime.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbTime.FlatStyle = FlatStyle.Flat;
        cmbTime.BackColor = BattlefieldTheme.BgInput;
        cmbTime.ForeColor = BattlefieldTheme.TextPrimary;
        cmbTime.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        cmbTime.Size = new Size(150, 32);
        cmbTime.Items.AddRange(new object[]
        {
            "Thời gian: Tất cả",
            "Hôm nay",
            "7 ngày qua",
            "30 ngày qua"
        });
        cmbTime.SelectedIndex = 0;
        cmbTime.SelectedIndexChanged += (_, _) =>
        {
            SfxService.PlayClick();
            _currentPage = 1;
            ApplyFilterAndBind();
        };

        //
        // btnRefresh
        //
        btnRefresh.Size = new Size(34, 34);
        btnRefresh.FlatStyle = FlatStyle.Flat;
        btnRefresh.FlatAppearance.BorderSize = 1;
        btnRefresh.FlatAppearance.BorderColor = BattlefieldTheme.BorderSteel;
        btnRefresh.FlatAppearance.MouseOverBackColor = Color.FromArgb(54, 60, 68);
        btnRefresh.FlatAppearance.MouseDownBackColor = Color.FromArgb(30, 34, 38);
        btnRefresh.BackColor = BattlefieldTheme.AccentSteelBtn;
        btnRefresh.Image = TacticalIcons.Refresh;
        btnRefresh.ImageAlign = ContentAlignment.MiddleCenter;
        btnRefresh.Cursor = Cursors.Hand;
        btnRefresh.Click += async (_, _) =>
        {
            SfxService.PlayClick();
            await LoadHistoryAsync();
        };

        pnlToolbar.Controls.Add(pnlSearch);
        pnlToolbar.Controls.Add(cmbSort);
        pnlToolbar.Controls.Add(cmbTime);
        pnlToolbar.Controls.Add(btnRefresh);
        pnlToolbar.Resize += (_, _) => LayoutToolbarControls();

        //
        // pnlList
        //
        pnlList.Dock = DockStyle.Fill;
        pnlList.BackColor = BattlefieldTheme.BgDark;
        pnlList.Padding = new Padding(24, 4, 24, 4);
        pnlList.Paint += PnlList_Paint;
        pnlList.Resize += (_, _) => LayoutMatchCards();

        //
        // pnlFooter
        //
        pnlFooter.Dock = DockStyle.Bottom;
        pnlFooter.Height = 54;
        pnlFooter.BackColor = BattlefieldTheme.BgDark;
        pnlFooter.Paint += PnlFooter_Paint;

        lblShowing.AutoSize = true;
        lblShowing.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
        lblShowing.ForeColor = BattlefieldTheme.TextSecondary;
        lblShowing.BackColor = Color.Transparent;
        lblShowing.Location = new Point(24, 17);

        flowPagination.FlowDirection = FlowDirection.LeftToRight;
        flowPagination.WrapContents = false;
        flowPagination.AutoSize = true;
        flowPagination.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        flowPagination.Size = Size.Empty;
        flowPagination.Padding = Padding.Empty;
        flowPagination.BackColor = Color.Transparent;
        flowPagination.Margin = Padding.Empty;

        pnlFooter.Controls.Add(lblShowing);
        pnlFooter.Controls.Add(flowPagination);
        pnlFooter.Resize += (_, _) => LayoutFooterControls();

        //
        // HistoryForm
        //
        ClientSize = new Size(1120, 690);
        BackColor = BattlefieldTheme.BgDark;
        ForeColor = BattlefieldTheme.TextPrimary;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Text = "Lịch Sử Đấu - Cờ Tư Lệnh Online";

        Controls.Add(pnlList);
        Controls.Add(pnlToolbar);
        Controls.Add(pnlHeader);
        Controls.Add(pnlFooter);

        pnlToolbar.ResumeLayout(false);
        pnlSearch.ResumeLayout(false);
        pnlSearch.PerformLayout();
        pnlFooter.ResumeLayout(false);
        pnlFooter.PerformLayout();
        ResumeLayout(false);
    }
}
