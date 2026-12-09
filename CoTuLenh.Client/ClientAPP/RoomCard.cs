using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ClientAPP;

public class RoomCard : UserControl
{
    private readonly RoomModel _room;
    public event Action<RoomModel>? OnJoinClicked;

    private readonly Label lblRoomCode = new();
    private readonly Label lblHost = new();
    private readonly Label lblBet = new();
    private readonly Label lblPlayers = new();
    private readonly Button btnJoin = new();
    private bool _isHovered;

    public RoomCard(RoomModel room)
    {
        _room = room;
        InitializeCard();
    }

    private void InitializeCard()
    {
        this.Size = new Size(256, 148);
        this.BackColor = BattlefieldTheme.BgPanel;
        this.Margin = new Padding(10);
        this.Padding = new Padding(12);

        // Mã phòng
        lblRoomCode.Text = _room.RoomCode;
        lblRoomCode.Font = new Font("Segoe UI", 12.5F, FontStyle.Bold);
        lblRoomCode.ForeColor = BattlefieldTheme.AccentBrass;
        lblRoomCode.Location = new Point(14, 14);
        lblRoomCode.AutoSize = true;

        // Trạng thái người chơi
        lblPlayers.Text = $"{_room.PlayerCount}/2 kỳ thủ";
        lblPlayers.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        lblPlayers.ForeColor = _room.IsFull ? BattlefieldTheme.TextRedTeam : BattlefieldTheme.TextSuccess;
        lblPlayers.Location = new Point(162, 16);
        lblPlayers.AutoSize = true;

        // Chủ phòng & Uy tín
        lblHost.Text = $"Chủ phòng: {_room.HostUsername}  •  Uy tín {_room.HostReputation}/10";
        lblHost.Font = new Font("Segoe UI", 8.8F);
        lblHost.ForeColor = _room.HostReputation < 6 ? Color.FromArgb(245, 166, 92) : BattlefieldTheme.TextSecondary;
        lblHost.Location = new Point(14, 46);
        lblHost.Size = new Size(228, 22);

        // Mức cược (vẽ thêm icon đồng xu bên trái ở OnPaint)
        lblBet.Text = $"Cược: {_room.BetAmount:N0} Xu";
        lblBet.Font = new Font("Segoe UI", 9.8F, FontStyle.Bold);
        lblBet.ForeColor = BattlefieldTheme.AccentBrass;
        lblBet.Location = new Point(36, 72);
        lblBet.AutoSize = true;

        // Nút vào phòng
        btnJoin.Text = _room.IsFull ? "Đang đấu" : "Vào phòng";
        btnJoin.Enabled = !_room.IsFull && _room.Status != "playing";
        btnJoin.Location = new Point(14, 102);
        btnJoin.Size = new Size(228, 34);
        btnJoin.FlatStyle = FlatStyle.Flat;
        btnJoin.BackColor = btnJoin.Enabled ? BattlefieldTheme.AccentOlive : BattlefieldTheme.AccentSteelBtn;
        btnJoin.ForeColor = btnJoin.Enabled ? Color.White : BattlefieldTheme.TextSecondary;
        btnJoin.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnJoin.Cursor = btnJoin.Enabled ? Cursors.Hand : Cursors.Default;
        btnJoin.FlatAppearance.BorderSize = 1;
        btnJoin.FlatAppearance.BorderColor = btnJoin.Enabled ? Color.FromArgb(146, 204, 126) : BattlefieldTheme.BorderSteel;
        btnJoin.Click += (s, e) =>
        {
            SfxService.PlayClick();
            OnJoinClicked?.Invoke(_room);
        };

        this.MouseEnter += (_, _) => { _isHovered = true; Invalidate(); };
        this.MouseLeave += (_, _) => { _isHovered = false; Invalidate(); };

        this.Controls.Add(lblRoomCode);
        this.Controls.Add(lblPlayers);
        this.Controls.Add(lblHost);
        this.Controls.Add(lblBet);
        this.Controls.Add(btnJoin);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        // Top tactical status accent strip
        Color stripColor = _room.IsFull ? BattlefieldTheme.AccentCrimson : BattlefieldTheme.AccentOlive;
        using (var stripBrush = new SolidBrush(stripColor))
        {
            e.Graphics.FillRectangle(stripBrush, 0, 0, Width, 3);
        }

        // Coin icon next to bet
        e.Graphics.DrawImageUnscaled(TacticalIcons.Coin, 14, 72);

        Color border = _isHovered ? BattlefieldTheme.AccentBrass : BattlefieldTheme.BorderSteel;
        using var pen = new Pen(border, 1.4f);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}
