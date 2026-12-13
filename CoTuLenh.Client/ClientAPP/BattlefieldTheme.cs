using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace ClientAPP;

public static class BattlefieldTheme
{
    public static readonly Color BgDark = Color.FromArgb(20, 23, 25);
    public static readonly Color BgHeader = Color.FromArgb(16, 19, 22);
    public static readonly Color BgPanel = Color.FromArgb(30, 34, 38);
    public static readonly Color BgInput = Color.FromArgb(24, 28, 32);
    public static readonly Color BgAltRow = Color.FromArgb(34, 38, 43);
    public static readonly Color BorderSteel = Color.FromArgb(88, 96, 104);

    public static readonly Color AccentBrass = Color.FromArgb(234, 194, 88);
    public static readonly Color AccentBrassBtn = Color.FromArgb(194, 126, 26);
    public static readonly Color AccentOlive = Color.FromArgb(72, 124, 62);
    public static readonly Color AccentCrimson = Color.FromArgb(168, 52, 46);
    public static readonly Color AccentSteelBtn = Color.FromArgb(46, 51, 56);

    public static readonly Color TextPrimary = Color.FromArgb(238, 241, 244);
    public static readonly Color TextSecondary = Color.FromArgb(175, 184, 192);
    public static readonly Color TextRedTeam = Color.FromArgb(240, 118, 108);
    public static readonly Color TextBlueTeam = Color.FromArgb(118, 184, 240);
    public static readonly Color TextSuccess = Color.FromArgb(134, 206, 118);

    private static readonly ConditionalWeakTable<Control, object> _wiredControls = new();
    private static readonly ConditionalWeakTable<Control, object> _customSfxControls = new();

    public static void MarkCustomSfx(Control control) => _customSfxControls.GetOrCreateValue(control);

    public static void Apply(Form form)
    {
        if (form is LobbyForm || form is SettingsForm || form is HistoryForm) return;

        form.BackColor = BgDark;
        form.ForeColor = TextPrimary;

        ApplyToChildren(form.Controls);
    }

    private static void ApplyToChildren(Control.ControlCollection controls)
    {
        foreach (Control c in controls)
        {
            if (c is BoardControl) continue;

            ApplyToControl(c);

            if (c.HasChildren && c is not RoomCard)
            {
                ApplyToChildren(c.Controls);
            }
        }
    }

    private static void ApplyToControl(Control c)
    {
        switch (c)
        {
            case FlowLayoutPanel flow:
                flow.BackColor = BgDark;
                flow.ForeColor = TextPrimary;
                break;

            case Panel pnl:
                if (pnl.Dock == DockStyle.Top && pnl.Height <= 80)
                {
                    pnl.BackColor = BgHeader;
                    WireHeaderPaint(pnl);
                }
                else
                {
                    if (pnl.BorderStyle == BorderStyle.FixedSingle)
                    {
                        pnl.BorderStyle = BorderStyle.None;
                        WireSteelBorderPaint(pnl);
                    }
                    if (pnl.BackColor != Color.Transparent && pnl.BackColor.A == 255)
                    {
                        pnl.BackColor = BgPanel;
                    }
                }
                pnl.ForeColor = TextPrimary;
                break;

            case GroupBox grp:
                grp.BackColor = BgPanel;
                grp.ForeColor = AccentBrass;
                break;

            case LinkLabel lnk:
                lnk.LinkColor = AccentBrass;
                lnk.ActiveLinkColor = Color.White;
                lnk.VisitedLinkColor = AccentBrass;
                lnk.BackColor = Color.Transparent;
                break;

            case Label lbl:
                StyleLabel(lbl);
                break;

            case TextBox txt:
                txt.BackColor = BgInput;
                txt.ForeColor = TextPrimary;
                txt.BorderStyle = BorderStyle.FixedSingle;
                break;

            case ComboBox cmb:
                cmb.BackColor = BgInput;
                cmb.ForeColor = TextPrimary;
                cmb.FlatStyle = FlatStyle.Flat;
                break;

            case ListBox lst:
                lst.BackColor = BgInput;
                lst.ForeColor = TextPrimary;
                lst.BorderStyle = BorderStyle.FixedSingle;
                break;

            case CheckBox chk:
                chk.ForeColor = TextPrimary;
                chk.BackColor = Color.Transparent;
                break;

            case RadioButton rad:
                rad.ForeColor = TextPrimary;
                rad.BackColor = Color.Transparent;
                break;

            case Button btn:
                StyleButton(btn);
                break;

            case DataGridView dgv:
                StyleDataGridView(dgv);
                break;

            case PictureBox pic:
                pic.BackColor = BgInput;
                break;
        }
    }

    private static void StyleLabel(Label lbl)
    {
        if (lbl.Dock == DockStyle.Top)
        {
            lbl.BackColor = BgHeader;
            lbl.ForeColor = AccentBrass;
            return;
        }

        Color fc = lbl.ForeColor;
        int sum = fc.R + fc.G + fc.B;

        if (fc.R > 160 && fc.G < 110 && fc.B < 110)
        {
            lbl.ForeColor = TextRedTeam;
        }
        else if (fc.B > 150 && fc.R < 90)
        {
            lbl.ForeColor = TextBlueTeam;
        }
        else if (fc.G > 140 && fc.R < 90 && fc.B < 120)
        {
            lbl.ForeColor = TextSuccess;
        }
        else if (fc.R > 180 && fc.G > 140 && fc.B < 90)
        {
            lbl.ForeColor = AccentBrass;
        }
        else if (fc == Color.Gray || fc == Color.DimGray)
        {
            lbl.ForeColor = TextSecondary;
        }
        else if (sum < 260)
        {
            lbl.ForeColor = lbl.Font.Bold && lbl.Font.Size >= 12.5F ? AccentBrass : TextPrimary;
        }
    }

    private static void StyleButton(Button btn)
    {
        Color orig = btn.BackColor;
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 1;
        btn.Cursor = Cursors.Hand;

        if (orig.R > 180 && orig.G > 90 && orig.B < 90)
        {
            btn.BackColor = AccentBrassBtn;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.BorderColor = AccentBrass;
        }
        else if (orig.G > 140 && orig.R < 90)
        {
            btn.BackColor = AccentOlive;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.BorderColor = Color.FromArgb(146, 204, 126);
        }
        else if (orig.R > 160 && orig.G < 90 && orig.B < 90)
        {
            btn.BackColor = AccentCrimson;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.BorderColor = Color.FromArgb(220, 110, 100);
        }
        else
        {
            btn.BackColor = AccentSteelBtn;
            btn.ForeColor = TextPrimary;
            btn.FlatAppearance.BorderColor = BorderSteel;
        }

        btn.FlatAppearance.MouseOverBackColor = AdjustColor(btn.BackColor, 18);
        btn.FlatAppearance.MouseDownBackColor = AdjustColor(btn.BackColor, -18);

        if (!_wiredControls.TryGetValue(btn, out _))
        {
            _wiredControls.Add(btn, new object());
            btn.Click += (_, _) =>
            {
                if (!_customSfxControls.TryGetValue(btn, out _))
                {
                    SfxService.PlayClick();
                }
            };
        }
    }

    private static Color AdjustColor(Color c, int delta) =>
        Color.FromArgb(c.A, Math.Clamp(c.R + delta, 0, 255), Math.Clamp(c.G + delta, 0, 255), Math.Clamp(c.B + delta, 0, 255));

    private static void StyleDataGridView(DataGridView dgv)
    {
        dgv.EnableHeadersVisualStyles = false;
        dgv.BackgroundColor = BgInput;
        dgv.GridColor = BorderSteel;
        dgv.BorderStyle = BorderStyle.FixedSingle;
        dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        dgv.RowTemplate.Height = 34;

        dgv.ColumnHeadersDefaultCellStyle.BackColor = BgHeader;
        dgv.ColumnHeadersDefaultCellStyle.ForeColor = AccentBrass;
        dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = BgHeader;
        dgv.ColumnHeadersDefaultCellStyle.SelectionForeColor = AccentBrass;
        dgv.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
        dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        dgv.ColumnHeadersHeight = 36;

        dgv.DefaultCellStyle.BackColor = BgInput;
        dgv.DefaultCellStyle.ForeColor = TextPrimary;
        dgv.DefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
        dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(62, 74, 58);
        dgv.DefaultCellStyle.SelectionForeColor = Color.White;

        dgv.AlternatingRowsDefaultCellStyle.BackColor = BgAltRow;
        dgv.AlternatingRowsDefaultCellStyle.ForeColor = TextPrimary;
    }

    private static void WireHeaderPaint(Panel pnl)
    {
        if (_wiredControls.TryGetValue(pnl, out _)) return;
        _wiredControls.Add(pnl, new object());
        pnl.Paint += (s, e) =>
        {
            if (s is not Panel p || p.Width <= 0 || p.Height <= 0) return;
            using var grad = new LinearGradientBrush(p.ClientRectangle, Color.FromArgb(26, 30, 35), BgHeader, LinearGradientMode.Vertical);
            e.Graphics.FillRectangle(grad, p.ClientRectangle);
            using var pen = new Pen(Color.FromArgb(170, AccentBrass.R, AccentBrass.G, AccentBrass.B), 2f);
            e.Graphics.DrawLine(pen, 0, p.Height - 1, p.Width, p.Height - 1);
        };
    }

    private static void WireSteelBorderPaint(Panel pnl)
    {
        if (_wiredControls.TryGetValue(pnl, out _)) return;
        _wiredControls.Add(pnl, new object());
        pnl.Paint += (s, e) =>
        {
            if (s is not Panel p) return;
            using var pen = new Pen(BorderSteel, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
        };
    }

    public static Image? LoadBackgroundImage(string fileName)
    {
        string[] candidates =
        {
            Path.Combine(AppContext.BaseDirectory, "res", fileName),
            Path.Combine(Directory.GetCurrentDirectory(), "res", fileName),
            Path.Combine(AppContext.BaseDirectory, fileName),
            Path.Combine(Directory.GetCurrentDirectory(), fileName)
        };

        foreach (var path in candidates)
        {
            if (File.Exists(path))
            {
                try
                {
                    return Image.FromFile(path);
                }
                catch
                {
                    // Ignore unreadable image
                }
            }
        }
        return null;
    }

    public static void DrawCoverBackground(Graphics g, Rectangle rect, Image? img, int dimAlpha = 115)
    {
        if (rect.Width <= 0 || rect.Height <= 0) return;

        if (img != null)
        {
            float scale = MathF.Max((float)rect.Width / img.Width, (float)rect.Height / img.Height);
            float drawW = img.Width * scale;
            float drawH = img.Height * scale;
            float drawX = (rect.Width - drawW) * 0.5f;
            float drawY = (rect.Height - drawH) * 0.5f;
            g.DrawImage(img, drawX, drawY, drawW, drawH);

            using var dimBrush = new SolidBrush(Color.FromArgb(Math.Clamp(dimAlpha, 0, 230), 10, 12, 14));
            g.FillRectangle(dimBrush, rect);
        }
        else
        {
            using var bgBrush = new SolidBrush(BgDark);
            g.FillRectangle(bgBrush, rect);
        }
    }
}
