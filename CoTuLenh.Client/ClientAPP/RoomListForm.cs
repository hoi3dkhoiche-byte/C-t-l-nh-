using System.Reflection;
using System.Windows.Forms;

namespace ClientAPP;

public partial class RoomListForm : BaseForm
{
    public RoomModel? SelectedRoom { get; private set; }
    private Image? _bgImage;

    public RoomListForm()
    {
        InitializeComponent();
        _bgImage = BattlefieldTheme.LoadBackgroundImage("rooms_bg.jpg");
        typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(flowRooms, true);
        flowRooms.Paint += (_, e) => BattlefieldTheme.DrawCoverBackground(e.Graphics, flowRooms.ClientRectangle, _bgImage, 130);
        flowRooms.Resize += (_, _) => flowRooms.Invalidate();

        this.Load += RoomListForm_Load;
        this.FormClosed += RoomListForm_FormClosed;
        SessionService.Instance.OnUserDataChanged += UpdateUserSummary;
    }

    private async void RoomListForm_Load(object? sender, EventArgs e)
    {
        UpdateUserSummary();
        await LoadRoomsAsync();
    }

    private void RoomListForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        _bgImage?.Dispose();
        _bgImage = null;
        SessionService.Instance.OnUserDataChanged -= UpdateUserSummary;
    }

    private void UpdateUserSummary()
    {
        if (InvokeRequired)
        {
            try { BeginInvoke(UpdateUserSummary); } catch { }
            return;
        }

        var user = SessionService.Instance.CurrentUser;
        if (user != null)
        {
            lblUserSummary.Text = $"{user.Username}  •  ELO {user.EloRating}  •  {user.Coins:N0} Xu";
        }
        else
        {
            lblUserSummary.Text = "Khách  •  0 Xu";
        }
    }

    private async Task LoadRoomsAsync()
    {
        ShowLoading(true);
        flowRooms.Controls.Clear();

        var rooms = await GameApiService.Instance.GetRoomsAsync();
        ShowLoading(false);

        if (!string.IsNullOrEmpty(GameApiService.Instance.LastError) && rooms.Count == 0)
        {
            var lblErr = new Label
            {
                Text = $"[Lỗi] {GameApiService.Instance.LastError}\nHãy kiểm tra lại IP máy chủ hoặc quay lại trang chủ để đấu với máy.",
                Font = new Font("Segoe UI", 10.5F, FontStyle.Italic),
                ForeColor = BattlefieldTheme.TextRedTeam,
                AutoSize = true,
                Margin = new Padding(20)
            };
            flowRooms.Controls.Add(lblErr);
            return;
        }

        if (rooms.Count == 0)
        {
            var lblEmpty = new Label
            {
                Text = "Hiện chưa có phòng chờ nào trên máy chủ. Hãy nhấn 'Tạo phòng mới' để mời bạn cùng LAN vào đấu!",
                Font = new Font("Segoe UI", 11F, FontStyle.Italic),
                ForeColor = BattlefieldTheme.TextSecondary,
                AutoSize = true,
                Margin = new Padding(20)
            };
            flowRooms.Controls.Add(lblEmpty);
            return;
        }

        foreach (var room in rooms)
        {
            var card = new RoomCard(room);
            card.OnJoinClicked += Card_OnJoinClicked;
            flowRooms.Controls.Add(card);
        }
    }

    private void Card_OnJoinClicked(RoomModel room)
    {
        SelectRoomAndClose(room);
    }

    private void SelectRoomAndClose(RoomModel room)
    {
        SelectedRoom = room;
        DialogResult = DialogResult.OK;
        Close();
    }

    private async void btnCreateRoom_Click(object? sender, EventArgs e)
    {
        int bet = 1000;
        using (var dlg = new Form())
        {
            dlg.Text = "Tạo phòng thi đấu LAN / Online";
            dlg.Size = new Size(340, 210);
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;

            var lblPrompt = new Label
            {
                Text = "Chọn mức cược (Xu):",
                Location = new Point(20, 20),
                AutoSize = true,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold)
            };
            var cmbBet = new ComboBox
            {
                Location = new Point(20, 52),
                Width = 280,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbBet.Items.AddRange(new object[]
            {
                "0 Xu (Giao hữu)",
                "500 Xu",
                "1,000 Xu",
                "2,000 Xu",
                "5,000 Xu",
                "10,000 Xu",
                "50,000 Xu"
            });
            cmbBet.SelectedIndex = 2;

            var btnOk = new Button
            {
                Text = "Tạo ngay",
                DialogResult = DialogResult.OK,
                Location = new Point(20, 108),
                Width = 130,
                Height = 36,
                BackColor = Color.FromArgb(39, 174, 96),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnOk.FlatAppearance.BorderSize = 0;

            var btnCancel = new Button
            {
                Text = "Huỷ",
                DialogResult = DialogResult.Cancel,
                Location = new Point(170, 108),
                Width = 130,
                Height = 36,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };

            dlg.Controls.AddRange(new Control[] { lblPrompt, cmbBet, btnOk, btnCancel });
            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;
            BattlefieldTheme.Apply(dlg);

            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                var betStr = cmbBet.SelectedItem?.ToString()?.Split(' ')[0].Replace(",", "").Trim();
                int.TryParse(betStr, out bet);
            }
            else
            {
                return;
            }
        }

        ShowLoading(true);
        var created = await GameApiService.Instance.CreateRoomAsync(bet);
        ShowLoading(false);

        if (created != null)
        {
            SelectRoomAndClose(created);
        }
        else
        {
            ShowError(GameApiService.Instance.LastError ?? "Không thể tạo phòng trên máy chủ!");
        }
    }

    private void btnJoinByCode_Click(object? sender, EventArgs e)
    {
        string code = txtRoomCode.Text.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(code))
        {
            ShowError("Vui lòng nhập mã phòng (6 ký tự)!");
            return;
        }

        var room = new RoomModel
        {
            RoomCode = code,
            HostUsername = "Chủ phòng",
            BetAmount = 1000,
            IsOfflinePractice = false
        };
        SelectRoomAndClose(room);
    }

    private async void btnRefresh_Click(object? sender, EventArgs e)
    {
        await LoadRoomsAsync();
    }

    private void btnBack_Click(object? sender, EventArgs e)
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }
}

