using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClientAPP;

public sealed class LootboxOpeningForm : Form
{
    private readonly LootboxDef _box;
    private readonly LootboxReward _reward;
    private readonly PieceView _previewRed;
    private readonly PieceView _previewBlue;
    private readonly Color _rewardGlowColor;

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private readonly Button _btnOk = new();
    private readonly Random _rng = new();

    private sealed class CrateSpark
    {
        public float X, Y, Vx, Vy, Size, Life, MaxLife;
        public Color Color;
    }

    private readonly List<CrateSpark> _sparks = new();
    private float _elapsed;
    private bool _opened;
    private float _shake;

    public bool EquipSelected { get; private set; }

    public LootboxOpeningForm(LootboxDef box, LootboxReward reward, PieceView previewRed, PieceView previewBlue)
    {
        _box = box;
        _reward = reward;
        _previewRed = previewRed;
        _previewBlue = previewBlue;
        _rewardGlowColor = ResolveRewardGlowColor(reward);

        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        DoubleBuffered = true;

        Text = $"Mở {box.Name}";
        ClientSize = new Size(560, 470);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 22);

        _btnOk.Text = reward.IsSkin && reward.Skin != null && !reward.IsDuplicate ? "Trang bị ngay" : "Xác nhận";
        _btnOk.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        _btnOk.BackColor = BattlefieldTheme.AccentOlive;
        _btnOk.ForeColor = Color.White;
        _btnOk.FlatStyle = FlatStyle.Flat;
        _btnOk.FlatAppearance.BorderColor = Color.FromArgb(146, 204, 126);
        _btnOk.FlatAppearance.BorderSize = 1;
        _btnOk.Size = new Size(190, 40);
        _btnOk.Location = new Point((ClientSize.Width - 190) / 2, ClientSize.Height - 60);
        _btnOk.Cursor = Cursors.Hand;
        _btnOk.Click += (_, _) =>
        {
            SfxService.PlayClick();
            EquipSelected = true;
            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(_btnOk);
        AcceptButton = _btnOk;

        if (!AppSettings.Instance.AnimationsEnabled)
        {
            _elapsed = 2.0f;
            _opened = true;
            PlayRewardSfx();
        }
        else
        {
            _timer.Tick += Timer_Tick;
            _timer.Start();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Stop();
            _timer.Dispose();
        }
        base.Dispose(disposing);
    }

    private static Color ResolveRewardGlowColor(LootboxReward reward)
    {
        if (reward.IsSkin && reward.Skin != null)
        {
            return reward.Skin.RarityColor;
        }
        if (reward.TokensGranted >= 120) return Color.FromArgb(245, 200, 66);
        if (reward.TokensGranted >= 45) return Color.FromArgb(96, 175, 248);
        return Color.FromArgb(134, 206, 118);
    }

    private void PlayRewardSfx()
    {
        if (_reward.IsSkin && _reward.Skin != null &&
            (_reward.Skin.Rarity == PieceSkinRarity.Epic || _reward.Skin.Rarity == PieceSkinRarity.Legendary))
        {
            SfxService.PlayBoxOpen();
            SfxService.PlayRankUp();
        }
        else
        {
            SfxService.PlayBoxOpen();
        }
    }

    private void SpawnOpenBurst()
    {
        float cx = ClientSize.Width * 0.5f;
        float cy = 225f;
        _shake = 7f;
        PlayRewardSfx();

        for (int i = 0; i < 48; i++)
        {
            float ang = -MathF.PI * 0.1f - (float)(_rng.NextDouble() * Math.PI * 0.8f);
            float spd = 90f + (float)_rng.NextDouble() * 230f;
            _sparks.Add(new CrateSpark
            {
                X = cx + (float)(_rng.NextDouble() * 44 - 22),
                Y = cy,
                Vx = MathF.Cos(ang) * spd,
                Vy = MathF.Sin(ang) * spd,
                Size = 3f + (float)_rng.NextDouble() * 4.5f,
                Life = 0.75f + (float)_rng.NextDouble() * 0.55f,
                MaxLife = 1.3f,
                Color = i % 3 == 0 ? Color.White : _rewardGlowColor
            });
        }
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        const float dt = 0.016f;
        _elapsed += dt;

        if (_elapsed < 0.85f)
        {
            _shake = 1.2f + (_elapsed / 0.85f) * 3.8f;
        }
        else if (!_opened)
        {
            _opened = true;
            SpawnOpenBurst();
        }
        else
        {
            _shake = _shake > 0.2f ? _shake * 0.85f : 0f;
        }

        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var s = _sparks[i];
            s.X += s.Vx * dt;
            s.Y += s.Vy * dt;
            s.Vy += 110f * dt;
            s.Vx *= 0.96f;
            s.Life -= dt;
            if (s.Life <= 0f) _sparks.RemoveAt(i);
        }

        if (_opened && _rng.NextDouble() < 0.30)
        {
            float cx = ClientSize.Width * 0.5f;
            _sparks.Add(new CrateSpark
            {
                X = cx + (float)(_rng.NextDouble() * 86 - 43),
                Y = 232f,
                Vx = (float)(_rng.NextDouble() * 20 - 10),
                Vy = -35f - (float)_rng.NextDouble() * 45f,
                Size = 2.5f + (float)_rng.NextDouble() * 2.5f,
                Life = 0.85f,
                MaxLife = 0.85f,
                Color = _rewardGlowColor
            });
        }

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var rect = ClientRectangle;
        float cx = rect.Width * 0.5f;
        float crateY = 240f;

        using (var bg = new LinearGradientBrush(rect, Color.FromArgb(18, 22, 28), Color.FromArgb(10, 12, 16), LinearGradientMode.Vertical))
        {
            g.FillRectangle(bg, rect);
        }

        // Ambient glow behind crate colored by reward tier
        Color ambientColor = _opened ? _rewardGlowColor : _box.AccentColor;
        using (var glowPath = new GraphicsPath())
        {
            glowPath.AddEllipse(cx - 220, 45, 440, 320);
            using var pgb = new PathGradientBrush(glowPath)
            {
                CenterColor = Color.FromArgb(_opened ? 115 : 48, ambientColor),
                SurroundColors = new[] { Color.FromArgb(0, 14, 17, 22) }
            };
            g.FillPath(pgb, glowPath);
        }

        var saved = g.Save();
        if (_shake > 0.2f)
        {
            g.TranslateTransform(
                (float)(_rng.NextDouble() * 2 - 1) * _shake,
                (float)(_rng.NextDouble() * 2 - 1) * _shake);
        }

        // Volumetric light rays emerging from inside the opened crate, colored by reward rarity
        if (_opened)
        {
            float openProg = Math.Clamp((_elapsed - 0.85f) / 0.45f, 0f, 1f);
            float rayAlpha = openProg;

            var beamPts = new[]
            {
                new PointF(cx - 54f, crateY - 14f),
                new PointF(cx - 175f * openProg, 36f),
                new PointF(cx + 175f * openProg, 36f),
                new PointF(cx + 54f, crateY - 14f)
            };
            using (var beamGrad = new LinearGradientBrush(
                new RectangleF(cx - 180, 36, 360, crateY - 36),
                Color.FromArgb(0, _rewardGlowColor),
                Color.FromArgb((int)(165 * rayAlpha), _rewardGlowColor),
                LinearGradientMode.Vertical))
            {
                g.FillPolygon(beamGrad, beamPts);
            }

            // Inner bright white-tinted core beam
            var corePts = new[]
            {
                new PointF(cx - 28f, crateY - 14f),
                new PointF(cx - 88f * openProg, 52f),
                new PointF(cx + 88f * openProg, 52f),
                new PointF(cx + 28f, crateY - 14f)
            };
            using (var coreGrad = new LinearGradientBrush(
                new RectangleF(cx - 90, 52, 180, crateY - 52),
                Color.FromArgb(0, Color.White),
                Color.FromArgb((int)(145 * rayAlpha), Color.White),
                LinearGradientMode.Vertical))
            {
                g.FillPolygon(coreGrad, corePts);
            }
        }

        DrawThemedCrate(g, cx, crateY);

        // Reward rising out of the opened crate
        if (_opened)
        {
            float riseProg = Math.Clamp((_elapsed - 0.90f) / 0.48f, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - riseProg, 3f);
            float rewardCenterY = crateY - 10f - ease * 102f;

            if (_reward.IsSkin && _reward.Skin != null)
            {
                int sz = Math.Max(16, (int)(62 * (0.4f + 0.6f * ease)));
                _previewRed.DrawWithSkin(g, new Rectangle((int)(cx - sz - 10), (int)(rewardCenterY - sz * 0.5f), sz, sz), _reward.Skin.Id);
                _previewBlue.DrawWithSkin(g, new Rectangle((int)(cx + 10), (int)(rewardCenterY - sz * 0.5f), sz, sz), _reward.Skin.Id);
            }
            else
            {
                float r = 30f * (0.4f + 0.6f * ease);
                using var coinFill = new SolidBrush(_rewardGlowColor);
                using var coinRim = new Pen(Color.FromArgb(255, 245, 190), 2.5f);
                g.FillEllipse(coinFill, cx - r, rewardCenterY - r, r * 2f, r * 2f);
                g.DrawEllipse(coinRim, cx - r, rewardCenterY - r, r * 2f, r * 2f);
            }
        }

        // Sparks
        foreach (var s in _sparks)
        {
            float t = Math.Clamp(s.Life / s.MaxLife, 0f, 1f);
            using var sb = new SolidBrush(Color.FromArgb((int)(t * 240), s.Color));
            g.FillEllipse(sb, s.X - s.Size * 0.5f, s.Y - s.Size * 0.5f, s.Size, s.Size);
        }

        g.Restore(saved);

        // Typography
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var boxFont = new Font("Segoe UI", 11.5F, FontStyle.Bold);
        using var boxBrush = new SolidBrush(_box.AccentColor);
        g.DrawString(_box.Name, boxFont, boxBrush, new RectangleF(0, 18, rect.Width, 24), sf);

        if (_opened)
        {
            string headline = _reward.IsSkin && _reward.Skin != null
                ? (_reward.IsDuplicate ? $"TRÙNG SKIN: {_reward.Skin.Name}" : $"MỞ KHÓA SKIN: {_reward.Skin.Name}")
                : $"+{_reward.TokensGranted} TOKEN";
            string detail = _reward.IsSkin && _reward.Skin != null
                ? (_reward.IsDuplicate
                    ? $"Đã quy đổi thành +{_reward.TokensGranted} Token!"
                    : $"Phẩm chất: {_reward.Skin.RarityLabel}  •  Đã thêm vào Kho Skin")
                : "Dùng Token để đổi trực tiếp Skin quân cờ trong Cửa hàng.";

            using var headFont = new Font("Segoe UI", 15F, FontStyle.Bold);
            using var detFont = new Font("Segoe UI", 9.5F);
            using var headBrush = new SolidBrush(_rewardGlowColor);
            using var detBrush = new SolidBrush(BattlefieldTheme.TextSecondary);

            g.DrawString(headline, headFont, headBrush, new RectangleF(24, 312, rect.Width - 48, 34), sf);
            g.DrawString(detail, detFont, detBrush, new RectangleF(24, 348, rect.Width - 48, 40), sf);
        }
        else
        {
            using var waitFont = new Font("Segoe UI", 12F, FontStyle.Bold);
            using var waitBrush = new SolidBrush(BattlefieldTheme.TextSecondary);
            g.DrawString("Đang mở hòm tiếp tế...", waitFont, waitBrush, new RectangleF(24, 330, rect.Width - 48, 28), sf);
        }

        using var framePen = new Pen(_opened ? _rewardGlowColor : _box.AccentColor, 2f);
        g.DrawRectangle(framePen, 1, 1, rect.Width - 3, rect.Height - 3);
    }

    private void DrawThemedCrate(Graphics g, float cx, float crateY)
    {
        float w = 136f;
        float h = 76f;
        float left = cx - w * 0.5f;
        float top = crateY - 12f;

        Color bodyTop;
        Color bodyBot;
        Color trim = _box.AccentColor;

        if (_box.Id == "commander_vault")
        {
            bodyTop = Color.FromArgb(62, 46, 22);
            bodyBot = Color.FromArgb(28, 20, 10);
        }
        else if (_box.Id == "tactical_crate")
        {
            bodyTop = Color.FromArgb(32, 48, 72);
            bodyBot = Color.FromArgb(16, 24, 38);
        }
        else
        {
            bodyTop = Color.FromArgb(46, 56, 38);
            bodyBot = Color.FromArgb(24, 30, 20);
        }

        // Crate body
        var bodyRect = new RectangleF(left, top, w, h);
        using (var bodyGrad = new LinearGradientBrush(bodyRect, bodyTop, bodyBot, LinearGradientMode.Vertical))
        {
            g.FillRectangle(bodyGrad, bodyRect);
        }

        using var trimPen = new Pen(trim, 2f) { LineJoin = LineJoin.Round };
        g.DrawRectangle(trimPen, bodyRect.X, bodyRect.Y, bodyRect.Width, bodyRect.Height);

        if (_box.Id == "supply_crate")
        {
            // Cross military straps
            using var strapPen = new Pen(Color.FromArgb(140, trim), 2f);
            g.DrawLine(strapPen, left + 18, top, left + 18, top + h);
            g.DrawLine(strapPen, left + w - 18, top, left + w - 18, top + h);
        }
        else if (_box.Id == "tactical_crate")
        {
            // Diagonal tech stripe
            using var techPen = new Pen(Color.FromArgb(140, trim), 2f);
            g.DrawLine(techPen, left + 10, top + 14, left + w - 10, top + 14);
            g.DrawLine(techPen, left + 26, top + h - 14, left + w - 26, top + h - 14);
        }
        else
        {
            // Commander Vault imperial diamond & rivets
            var diamond = new[]
            {
                new PointF(cx, top + 16),
                new PointF(cx + 16, top + h * 0.5f),
                new PointF(cx, top + h - 16),
                new PointF(cx - 16, top + h * 0.5f)
            };
            using var dBrush = new SolidBrush(Color.FromArgb(150, trim));
            g.FillPolygon(dBrush, diamond);
        }

        // Seam light leak before opening
        if (!_opened)
        {
            float charge = Math.Clamp(_elapsed / 0.85f, 0f, 1f);
            using var seamPen = new Pen(Color.FromArgb((int)(80 + 175 * charge), _rewardGlowColor), 2.5f + charge * 2.5f);
            g.DrawLine(seamPen, left + 4, top, left + w - 4, top);
        }

        // Animated lid lifting up & tilting back when opened
        float lidLift = _opened ? Math.Clamp((_elapsed - 0.85f) / 0.35f, 0f, 1f) : 0f;
        var lidState = g.Save();
        g.TranslateTransform(left, top);
        g.RotateTransform(-24f * lidLift);
        g.TranslateTransform(0, -14f * lidLift);

        var lidRect = new RectangleF(-4f, -22f, w + 8f, 22f);
        using (var lidBrush = new SolidBrush(bodyTop))
        {
            g.FillRectangle(lidBrush, lidRect);
        }
        g.DrawRectangle(trimPen, lidRect.X, lidRect.Y, lidRect.Width, lidRect.Height);
        g.DrawRectangle(trimPen, w * 0.5f - 14f, -8f, 28f, 12f);
        g.Restore(lidState);
    }
}
