using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClientAPP;

public sealed class RankUpForm : Form
{
    private readonly RankInfo _oldRank;
    private readonly RankInfo _newRank;

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private readonly Button _btnContinue = new();
    private readonly Random _rng = new();

    private sealed class Spark
    {
        public float X, Y, Vx, Vy, Size, Life, MaxLife;
        public Color Color;
    }

    private readonly List<Spark> _sparks = new();
    private float _elapsed;
    private bool _burstTriggered;
    private float _shake;

    public RankUpForm(RankInfo oldRank, RankInfo newRank)
    {
        _oldRank = oldRank;
        _newRank = newRank;

        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        DoubleBuffered = true;

        Text = "Thăng Hạng - Cờ Tư Lệnh Online";
        ClientSize = new Size(680, 520);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(12, 15, 20);

        _btnContinue.Text = "TIẾP TỤC";
        _btnContinue.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        _btnContinue.BackColor = BattlefieldTheme.AccentBrassBtn;
        _btnContinue.ForeColor = Color.White;
        _btnContinue.FlatStyle = FlatStyle.Flat;
        _btnContinue.FlatAppearance.BorderColor = BattlefieldTheme.AccentBrass;
        _btnContinue.FlatAppearance.BorderSize = 1;
        _btnContinue.Size = new Size(200, 42);
        _btnContinue.Location = new Point((ClientSize.Width - 200) / 2, ClientSize.Height - 66);
        _btnContinue.Cursor = Cursors.Hand;
        _btnContinue.Click += (_, _) =>
        {
            SfxService.PlayClick();
            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(_btnContinue);
        AcceptButton = _btnContinue;

        if (!AppSettings.Instance.AnimationsEnabled)
        {
            _elapsed = 2.0f;
            _burstTriggered = true;
            SfxService.PlayRankUp();
        }
        else
        {
            SeedChargeSparks();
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

    private void SeedChargeSparks()
    {
        float cx = ClientSize.Width * 0.5f;
        float cy = 205f;
        for (int i = 0; i < 24; i++)
        {
            float ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float dist = 90f + (float)_rng.NextDouble() * 110f;
            _sparks.Add(new Spark
            {
                X = cx + MathF.Cos(ang) * dist,
                Y = cy + MathF.Sin(ang) * dist,
                Vx = -MathF.Cos(ang) * 140f,
                Vy = -MathF.Sin(ang) * 140f,
                Size = 3f + (float)_rng.NextDouble() * 3f,
                Life = 0.85f,
                MaxLife = 0.85f,
                Color = _oldRank.PrimaryColor
            });
        }
    }

    private void SpawnPromotionBurst()
    {
        float cx = ClientSize.Width * 0.5f;
        float cy = 205f;
        _shake = 8f;
        SfxService.PlayRankUp();

        for (int i = 0; i < 56; i++)
        {
            float ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float spd = 80f + (float)_rng.NextDouble() * 240f;
            _sparks.Add(new Spark
            {
                X = cx,
                Y = cy,
                Vx = MathF.Cos(ang) * spd,
                Vy = MathF.Sin(ang) * spd,
                Size = 3.5f + (float)_rng.NextDouble() * 5f,
                Life = 0.8f + (float)_rng.NextDouble() * 0.6f,
                MaxLife = 1.4f,
                Color = i % 2 == 0 ? _newRank.PrimaryColor : Color.FromArgb(255, 244, 180)
            });
        }
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        const float dt = 0.016f;
        _elapsed += dt;

        if (_elapsed >= 0.85f && !_burstTriggered)
        {
            _burstTriggered = true;
            SpawnPromotionBurst();
        }

        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var s = _sparks[i];
            s.X += s.Vx * dt;
            s.Y += s.Vy * dt;
            if (_burstTriggered)
            {
                s.Vx *= 0.94f;
                s.Vy *= 0.94f;
            }
            s.Life -= dt;
            if (s.Life <= 0f) _sparks.RemoveAt(i);
        }

        if (_burstTriggered && _rng.NextDouble() < 0.35)
        {
            float cx = ClientSize.Width * 0.5f;
            float cy = 205f;
            float ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float dist = 70f + (float)_rng.NextDouble() * 75f;
            _sparks.Add(new Spark
            {
                X = cx + MathF.Cos(ang) * dist,
                Y = cy + MathF.Sin(ang) * dist,
                Vx = 0f,
                Vy = -26f - (float)_rng.NextDouble() * 25f,
                Size = 2.5f + (float)_rng.NextDouble() * 2.5f,
                Life = 0.9f,
                MaxLife = 0.9f,
                Color = _newRank.PrimaryColor
            });
        }

        _shake = _shake > 0.2f ? _shake * 0.84f : 0f;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var rect = ClientRectangle;
        float cx = rect.Width * 0.5f;
        float cy = 205f;

        // 1. Dark radial ceremony backdrop
        using (var bg = new LinearGradientBrush(rect, Color.FromArgb(14, 17, 24), Color.FromArgb(8, 10, 14), LinearGradientMode.Vertical))
        {
            g.FillRectangle(bg, rect);
        }

        var glowColor = _burstTriggered ? _newRank.PrimaryColor : _oldRank.PrimaryColor;
        using (var glowPath = new GraphicsPath())
        {
            glowPath.AddEllipse(cx - 260, cy - 220, 520, 440);
            using var pgb = new PathGradientBrush(glowPath)
            {
                CenterColor = Color.FromArgb(_burstTriggered ? 95 : 55, glowColor),
                SurroundColors = new[] { Color.FromArgb(0, 12, 15, 20) }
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

        // 2. Rotating sunburst rays after promotion burst
        if (_burstTriggered)
        {
            float rot = (_elapsed - 0.85f) * 18f;
            float rayAlpha = Math.Clamp((_elapsed - 0.85f) * 2.5f, 0f, 1f);
            using var rayBrush = new SolidBrush(Color.FromArgb((int)(28 * rayAlpha), _newRank.PrimaryColor));
            for (int i = 0; i < 12; i++)
            {
                float a0 = (rot + i * 30f) * (MathF.PI / 180f);
                float a1 = (rot + i * 30f + 11f) * (MathF.PI / 180f);
                g.FillPolygon(rayBrush, new[]
                {
                    new PointF(cx, cy),
                    new PointF(cx + MathF.Cos(a0) * 290f, cy + MathF.Sin(a0) * 290f),
                    new PointF(cx + MathF.Cos(a1) * 290f, cy + MathF.Sin(a1) * 290f)
                });
            }

            // Expanding shockwave rings
            float swProg = Math.Clamp((_elapsed - 0.85f) / 0.65f, 0f, 1f);
            if (swProg < 1f)
            {
                float r = 40f + swProg * 210f;
                int a = (int)((1f - swProg) * 220);
                using var swPen = new Pen(Color.FromArgb(a, _newRank.PrimaryColor), 4f * (1f - swProg));
                g.DrawEllipse(swPen, cx - r, cy - r, r * 2f, r * 2f);
            }
        }

        // 3. Crest emblem (old rank charging -> new rank elastic slam)
        float crestSize;
        RankTier crestTier;
        if (!_burstTriggered)
        {
            float charge = Math.Clamp(_elapsed / 0.85f, 0f, 1f);
            crestSize = 112f * (1f - charge * 0.22f);
            crestTier = _oldRank.Tier;
        }
        else
        {
            float t = Math.Clamp((_elapsed - 0.85f) / 0.45f, 0f, 1f);
            // Elastic overshoot: 0.35 -> 1.18 -> 1.0
            float elastic = t < 0.6f
                ? 0.35f + (t / 0.6f) * 0.83f
                : 1.18f - ((t - 0.6f) / 0.4f) * 0.18f;
            crestSize = 148f * elastic;
            crestTier = _newRank.Tier;
        }

        // Hexagonal pedestal ring behind crest
        using (var ringPen = new Pen(Color.FromArgb(145, glowColor), 2.5f))
        {
            g.DrawEllipse(ringPen, cx - crestSize * 0.62f, cy - crestSize * 0.62f, crestSize * 1.24f, crestSize * 1.24f);
        }
        RankSystem.DrawRankIcon(g, new RectangleF(cx - crestSize * 0.5f, cy - crestSize * 0.5f, crestSize, crestSize), crestTier);

        // 4. Sparks
        foreach (var s in _sparks)
        {
            float t = Math.Clamp(s.Life / s.MaxLife, 0f, 1f);
            using var sb = new SolidBrush(Color.FromArgb((int)(t * 240), s.Color));
            g.FillEllipse(sb, s.X - s.Size * 0.5f, s.Y - s.Size * 0.5f, s.Size, s.Size);
        }

        // Flash overlay at exact burst moment
        if (_burstTriggered && _elapsed < 1.12f)
        {
            float flash = 1f - (_elapsed - 0.85f) / 0.27f;
            using var fb = new SolidBrush(Color.FromArgb(Math.Clamp((int)(flash * 145), 0, 200), 255, 250, 220));
            g.FillRectangle(fb, rect);
        }

        g.Restore(saved);

        // 5. Typography: Header + Rank Name + ELO Delta
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var headerFont = new Font("Segoe UI", 13F, FontStyle.Bold);
        using var headerBrush = new SolidBrush(BattlefieldTheme.AccentBrass);
        g.DrawString("THĂNG HẠNG CHIẾN TRƯỜNG", headerFont, headerBrush, new RectangleF(0, 24, rect.Width, 30), sf);

        float textAlpha = _burstTriggered ? Math.Clamp((_elapsed - 0.90f) * 3f, 0f, 1f) : 0.25f;
        int ta = Math.Clamp((int)(textAlpha * 255), 0, 255);

        using var rankFont = new Font("Segoe UI", 24F, FontStyle.Bold);
        using var rankBrush = new SolidBrush(Color.FromArgb(ta, _burstTriggered ? _newRank.PrimaryColor : _oldRank.PrimaryColor));
        string rankTitle = _burstTriggered ? _newRank.DisplayName.ToUpperInvariant() : _oldRank.DisplayName.ToUpperInvariant();
        g.DrawString(rankTitle, rankFont, rankBrush, new RectangleF(20, 310, rect.Width - 40, 44), sf);

        using var eloFont = new Font("Segoe UI", 11F, FontStyle.Bold);
        using var eloBrush = new SolidBrush(Color.FromArgb(ta, 215, 224, 232));
        string eloText = _burstTriggered
            ? $"{_oldRank.DisplayName} ({_oldRank.Elo} ELO)  ›  {_newRank.DisplayName} ({_newRank.Elo} ELO)"
            : "Đang thăng cấp quân hàm...";
        g.DrawString(eloText, eloFont, eloBrush, new RectangleF(20, 360, rect.Width - 40, 28), sf);

        // Outer metallic border
        using var framePen = new Pen(BattlefieldTheme.AccentBrass, 2f);
        g.DrawRectangle(framePen, 1, 1, rect.Width - 3, rect.Height - 3);
    }
}
