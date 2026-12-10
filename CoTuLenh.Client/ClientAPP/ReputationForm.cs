using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ClientAPP;

public partial class ReputationForm : BaseForm
{
    private int _reputation = 10;

    public ReputationForm()
    {
        InitializeComponent();
        this.Load += ReputationForm_Load;
        pnlGaugeCard.Paint += PnlGaugeCard_Paint;
    }

    private void ReputationForm_Load(object? sender, EventArgs e)
    {
        var user = SessionService.Instance.CurrentUser;
        _reputation = Math.Clamp(user?.Reputation ?? 10, 0, 10);

        if (_reputation >= 8)
        {
            lblTier.Text = "Xếp loại: MẪU MỰC";
            lblTier.ForeColor = BattlefieldTheme.TextSuccess;
        }
        else if (_reputation >= 6)
        {
            lblTier.Text = "Xếp loại: ỔN ĐỊNH";
            lblTier.ForeColor = BattlefieldTheme.AccentBrass;
        }
        else if (_reputation >= 3)
        {
            lblTier.Text = "Xếp loại: CẢNH BÁO";
            lblTier.ForeColor = Color.FromArgb(245, 166, 92);
        }
        else
        {
            lblTier.Text = "Xếp loại: NGUY HIỂM";
            lblTier.ForeColor = BattlefieldTheme.TextRedTeam;
        }

        if (user?.BannedUntil != null && user.BannedUntil.Value > DateTime.UtcNow)
        {
            lblStatus.Text = $"Tài khoản đang bị tạm khóa thi đấu đến:\n{user.BannedUntil.Value.ToLocalTime():dd/MM/yyyy HH:mm}";
            lblStatus.ForeColor = BattlefieldTheme.TextRedTeam;
        }
        else if (_reputation < 6)
        {
            lblStatus.Text = "Uy tín thấp (< 6): Khi vào phòng của người khác, chủ phòng sẽ nhận thông báo xác nhận trước khi cho bạn vào.";
            lblStatus.ForeColor = Color.FromArgb(245, 166, 92);
        }
        else
        {
            lblStatus.Text = "Trạng thái: Đủ điều kiện tham gia mọi phòng đấu và ghép nhanh bình thường.";
            lblStatus.ForeColor = BattlefieldTheme.TextSecondary;
        }

        pnlGaugeCard.Invalidate();
    }

    private void PnlGaugeCard_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var arcRect = new RectangleF(28, 22, 116, 116);
        float ratio = Math.Clamp(_reputation / 10f, 0f, 1f);
        Color gaugeColor = _reputation >= 6
            ? Color.FromArgb(134, 206, 118)
            : (_reputation >= 3 ? Color.FromArgb(245, 166, 92) : BattlefieldTheme.TextRedTeam);

        using var bgArc = new Pen(Color.FromArgb(55, 255, 255, 255), 8f);
        using var fgArc = new Pen(gaugeColor, 8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawEllipse(bgArc, arcRect);
        if (ratio > 0f)
        {
            g.DrawArc(fgArc, arcRect, -90f, 360f * ratio);
        }

        using var valFont = new Font("Segoe UI", 22F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        using var valBrush = new SolidBrush(Color.White);
        using var subBrush = new SolidBrush(BattlefieldTheme.TextSecondary);

        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString($"{_reputation}/10", valFont, valBrush, new RectangleF(arcRect.X, arcRect.Y + 12, arcRect.Width, 64), sf);
        g.DrawString("UY TÍN", subFont, subBrush, new RectangleF(arcRect.X, arcRect.Y + 70, arcRect.Width, 24), sf);
    }
}
