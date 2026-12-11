using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClientAPP;

public enum MatchOutcome
{
    Victory,
    Defeat,
    Draw
}

public enum MatchEndReason
{
    CommanderCaptured,
    NoLegalMoves,
    SurrenderOrLeft,
    DisconnectTimeout,
    TimeExpired,
    DrawAgreement,
    Other
}

public sealed class MatchResultInfo
{
    public MatchOutcome Outcome { get; init; }
    public MatchEndReason Reason { get; init; }
    public string ReasonTitle { get; init; } = "";
    public string ReasonDetail { get; init; } = "";
    public string ModeLabel { get; init; } = "";
    public int? EloDelta { get; init; }
    public int? CurrentElo { get; init; }
    public string? ExtraSummary { get; init; }
    public RankInfo? OldRank { get; init; }
    public RankInfo? NewRank { get; init; }
    public bool HasRankChange => OldRank != null && NewRank != null && OldRank.Tier != NewRank.Tier;
}

public sealed class MatchResultForm : Form
{
    private const float RevealTime = 1.05f;
    private const float IntroEndTime = 1.15f;
    private const float RankBurstTime = 0.90f;

    private enum ScreenStage
    {
        MatchResult,
        RankCutscene
    }

    private readonly MatchResultInfo _info;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private readonly Button _btnRetreat = new();
    private readonly Random _rng = new();

    private sealed class Particle
    {
        public float X, Y, Vx, Vy, Size, Life, MaxLife, Angle, Spin;
        public Color Color;
        public bool IsShard;
    }

    private readonly List<Particle> _particles = new();
    private ScreenStage _stage = ScreenStage.MatchResult;
    private float _elapsed;
    private bool _revealed;
    private float _rankElapsed;
    private bool _rankBurstTriggered;
    private bool _rankIsPromotion;
    private float _shake;

    private Color _accentColor;
    private Color _secondaryColor;
    private Color _btnBaseColor;
    private Color _btnHoverColor;

    public MatchResultForm(MatchResultInfo info)
    {
        _info = info;

        (_accentColor, _secondaryColor, _btnBaseColor, _btnHoverColor) = info.Outcome switch
        {
            MatchOutcome.Victory => (
                BattlefieldTheme.AccentBrass,
                BattlefieldTheme.TextSuccess,
                BattlefieldTheme.AccentBrassBtn,
                Color.FromArgb(218, 146, 36)),
            MatchOutcome.Defeat => (
                Color.FromArgb(228, 76, 68),
                Color.FromArgb(148, 158, 168),
                BattlefieldTheme.AccentCrimson,
                Color.FromArgb(196, 66, 58)),
            _ => (
                Color.FromArgb(140, 178, 214),
                BattlefieldTheme.TextSecondary,
                BattlefieldTheme.AccentSteelBtn,
                Color.FromArgb(64, 72, 80))
        };

        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        DoubleBuffered = true;

        Text = info.Outcome switch
        {
            MatchOutcome.Victory => "Chiến thắng - Cờ Tư Lệnh",
            MatchOutcome.Defeat => "Thất bại - Cờ Tư Lệnh",
            _ => "Hòa trận - Cờ Tư Lệnh"
        };
        ClientSize = new Size(720, 520);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(12, 15, 20);
        KeyPreview = true;

        ConfigureRetreatButton();

        MouseDown += (_, _) => FastForwardIntro();
        KeyDown += HandleFormKeyDown;

        if (!AppSettings.Instance.AnimationsEnabled)
        {
            _elapsed = 1.6f;
            TriggerReveal(spawnBurst: false);
        }
        else
        {
            SeedIntroParticles();
            _timer.Tick += Timer_Tick;
            _timer.Start();
        }
    }

    private void ConfigureRetreatButton()
    {
        _btnRetreat.Text = "Rút lui";
        _btnRetreat.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        _btnRetreat.BackColor = _btnBaseColor;
        _btnRetreat.ForeColor = Color.White;
        _btnRetreat.FlatStyle = FlatStyle.Flat;
        _btnRetreat.FlatAppearance.BorderColor = _accentColor;
        _btnRetreat.FlatAppearance.BorderSize = 1;
        _btnRetreat.Size = new Size(210, 44);
        _btnRetreat.Location = new Point((ClientSize.Width - 210) / 2, ClientSize.Height - 68);
        _btnRetreat.Cursor = Cursors.Hand;
        _btnRetreat.Visible = false;
        TacticalIcons.ApplyButtonIcon(_btnRetreat, TacticalIcons.BackArrow);

        _btnRetreat.MouseEnter += (_, _) => _btnRetreat.BackColor = _btnHoverColor;
        _btnRetreat.MouseLeave += (_, _) => _btnRetreat.BackColor = _btnBaseColor;
        _btnRetreat.Click += (_, _) => OnActionButtonClicked();

        Controls.Add(_btnRetreat);
    }

    private void OnActionButtonClicked()
    {
        if (_stage == ScreenStage.MatchResult && _info.HasRankChange)
        {
            StartRankCutscene();
            return;
        }

        SfxService.PlayClick();
        DialogResult = DialogResult.OK;
        Close();
    }

    private void StartRankCutscene()
    {
        if (_info.OldRank == null || _info.NewRank == null) return;

        SfxService.StopMatchResultAudio();
        SfxService.PlayClick();
        _stage = ScreenStage.RankCutscene;
        _rankElapsed = 0f;
        _rankBurstTriggered = false;
        _rankIsPromotion = _info.NewRank.Tier > _info.OldRank.Tier;
        _shake = 0f;
        _particles.Clear();

        _accentColor = _info.OldRank.PrimaryColor;
        _secondaryColor = _info.NewRank.PrimaryColor;
        _btnBaseColor = _rankIsPromotion ? BattlefieldTheme.AccentBrassBtn : BattlefieldTheme.AccentSteelBtn;
        _btnHoverColor = _rankIsPromotion ? Color.FromArgb(218, 146, 36) : Color.FromArgb(64, 72, 80);

        _btnRetreat.Text = "Tiếp tục";
        _btnRetreat.Image = null;
        _btnRetreat.BackColor = _btnBaseColor;
        _btnRetreat.FlatAppearance.BorderColor = _info.NewRank.PrimaryColor;
        _btnRetreat.Visible = false;

        if (!AppSettings.Instance.AnimationsEnabled)
        {
            _rankElapsed = 1.6f;
            TriggerRankBurst(spawnBurst: false);
            Invalidate();
            return;
        }

        SeedRankBuildupParticles();
        if (!_timer.Enabled)
        {
            _timer.Tick += Timer_Tick;
            _timer.Start();
        }
        Invalidate();
    }

    private void HandleFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (_stage == ScreenStage.MatchResult)
        {
            if (!_revealed)
            {
                if (e.KeyCode is Keys.Space or Keys.Enter or Keys.Escape)
                {
                    e.Handled = true;
                    FastForwardIntro();
                }
                return;
            }

            if (e.KeyCode is Keys.Escape or Keys.Enter)
            {
                e.Handled = true;
                OnActionButtonClicked();
            }
            return;
        }

        if (!_rankBurstTriggered)
        {
            if (e.KeyCode is Keys.Space or Keys.Enter or Keys.Escape)
            {
                e.Handled = true;
                FastForwardIntro();
            }
            return;
        }

        if (e.KeyCode is Keys.Escape or Keys.Enter)
        {
            e.Handled = true;
            OnActionButtonClicked();
        }
    }

    private void FastForwardIntro()
    {
        if (_stage == ScreenStage.MatchResult)
        {
            if (_revealed) return;
            _elapsed = 1.6f;
            TriggerReveal(spawnBurst: AppSettings.Instance.AnimationsEnabled);
            Invalidate();
            return;
        }

        if (_rankBurstTriggered) return;
        _rankElapsed = 1.6f;
        TriggerRankBurst(spawnBurst: AppSettings.Instance.AnimationsEnabled);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SfxService.StopMatchResultAudio();
            _timer.Stop();
            _timer.Dispose();
        }
        base.Dispose(disposing);
    }

    private void SeedIntroParticles()
    {
        float cx = ClientSize.Width * 0.5f;
        float cy = 195f;

        if (_info.Reason == MatchEndReason.CommanderCaptured)
        {
            for (int i = 0; i < 18; i++)
            {
                float ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
                float dist = 95f + (float)_rng.NextDouble() * 90f;
                _particles.Add(new Particle
                {
                    X = cx + MathF.Cos(ang) * dist,
                    Y = cy + MathF.Sin(ang) * dist,
                    Vx = -MathF.Cos(ang) * 110f,
                    Vy = -MathF.Sin(ang) * 110f,
                    Size = 2.8f + (float)_rng.NextDouble() * 2.2f,
                    Life = 0.85f,
                    MaxLife = 0.85f,
                    Color = _accentColor
                });
            }
        }
    }

    private void TriggerReveal(bool spawnBurst)
    {
        if (_revealed) return;
        _revealed = true;
        _btnRetreat.Visible = true;
        AcceptButton = _btnRetreat;

        switch (_info.Outcome)
        {
            case MatchOutcome.Victory:
                SfxService.PlayVictory();
                break;
            case MatchOutcome.Defeat:
                SfxService.PlayDefeat();
                break;
            default:
                SfxService.PlayCapture();
                break;
        }

        if (!spawnBurst) return;

        float cx = ClientSize.Width * 0.5f;
        float cy = 195f;
        _shake = _info.Reason == MatchEndReason.CommanderCaptured ? 10f : 5f;

        int count = _info.Outcome == MatchOutcome.Victory ? 64 : 40;
        for (int i = 0; i < count; i++)
        {
            float ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float spd = _info.Outcome == MatchOutcome.Defeat
                ? 35f + (float)_rng.NextDouble() * 130f
                : 75f + (float)_rng.NextDouble() * 230f;

            Color c = _info.Outcome switch
            {
                MatchOutcome.Victory => i % 3 == 0 ? Color.FromArgb(255, 244, 178) : (i % 2 == 0 ? _accentColor : _secondaryColor),
                MatchOutcome.Defeat => i % 2 == 0 ? _accentColor : Color.FromArgb(140, 146, 154),
                _ => i % 2 == 0 ? _accentColor : Color.FromArgb(215, 224, 232)
            };

            _particles.Add(new Particle
            {
                X = cx,
                Y = cy,
                Vx = MathF.Cos(ang) * spd,
                Vy = MathF.Sin(ang) * spd,
                Size = 3f + (float)_rng.NextDouble() * 4.5f,
                Life = 0.85f + (float)_rng.NextDouble() * 0.7f,
                MaxLife = 1.55f,
                Angle = (float)(_rng.NextDouble() * 360.0),
                Spin = (float)(_rng.NextDouble() * 240.0 - 120.0),
                Color = c,
                IsShard = _info.Outcome == MatchOutcome.Victory && i % 3 == 0
            });
        }
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        const float dt = 0.016f;

        if (_stage == ScreenStage.RankCutscene)
        {
            TickRankCutscene(dt);
            return;
        }

        _elapsed += dt;

        if (_elapsed >= RevealTime && !_revealed)
        {
            TriggerReveal(spawnBurst: true);
        }

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Angle += p.Spin * dt;

            if (_revealed)
            {
                p.Vx *= 0.95f;
                p.Vy = _info.Outcome == MatchOutcome.Defeat
                    ? p.Vy * 0.94f + 28f * dt
                    : p.Vy * 0.95f - 8f * dt;
            }

            p.Life -= dt;
            if (p.Life <= 0f) _particles.RemoveAt(i);
        }

        if (_revealed && _rng.NextDouble() < 0.30)
        {
            SpawnAmbientParticle();
        }

        _shake = _shake > 0.2f ? _shake * 0.84f : 0f;
        Invalidate();
    }

    private void SeedRankBuildupParticles()
    {
        if (_info.OldRank == null) return;
        float cx = ClientSize.Width * 0.5f;
        float cy = 200f;
        int count = _rankIsPromotion ? 26 : 18;
        for (int i = 0; i < count; i++)
        {
            float ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float dist = _rankIsPromotion ? (90f + (float)_rng.NextDouble() * 110f) : (24f + (float)_rng.NextDouble() * 45f);
            float spd = _rankIsPromotion ? -135f : 55f;
            _particles.Add(new Particle
            {
                X = cx + MathF.Cos(ang) * dist,
                Y = cy + MathF.Sin(ang) * dist,
                Vx = MathF.Cos(ang) * spd,
                Vy = MathF.Sin(ang) * spd,
                Size = 2.8f + (float)_rng.NextDouble() * 2.6f,
                Life = 0.88f,
                MaxLife = 0.88f,
                Color = _rankIsPromotion ? _info.OldRank.PrimaryColor : Color.FromArgb(228, 86, 74)
            });
        }
    }

    private void TriggerRankBurst(bool spawnBurst)
    {
        if (_rankBurstTriggered || _info.OldRank == null || _info.NewRank == null) return;
        _rankBurstTriggered = true;
        _accentColor = _info.NewRank.PrimaryColor;
        _btnRetreat.Visible = true;
        AcceptButton = _btnRetreat;

        if (_rankIsPromotion)
        {
            SfxService.PlayRankUp();
        }
        else
        {
            SfxService.PlayRankDrop();
        }

        if (!spawnBurst) return;

        float cx = ClientSize.Width * 0.5f;
        float cy = 200f;
        _shake = _rankIsPromotion ? 9f : 7f;

        int count = _rankIsPromotion
            ? (_info.NewRank.Tier == RankTier.ThongLinh ? 72 : 56)
            : 44;

        for (int i = 0; i < count; i++)
        {
            float ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float spd = _rankIsPromotion
                ? (85f + (float)_rng.NextDouble() * 240f)
                : (45f + (float)_rng.NextDouble() * 145f);

            Color c = _rankIsPromotion
                ? (i % 3 == 0 ? Color.FromArgb(255, 244, 180) : _info.NewRank.PrimaryColor)
                : (i % 2 == 0 ? _info.OldRank.PrimaryColor : Color.FromArgb(142, 148, 156));

            _particles.Add(new Particle
            {
                X = cx,
                Y = cy,
                Vx = MathF.Cos(ang) * spd,
                Vy = _rankIsPromotion ? MathF.Sin(ang) * spd : MathF.Sin(ang) * spd * 0.7f - 30f,
                Size = 3f + (float)_rng.NextDouble() * 4.5f,
                Life = 0.85f + (float)_rng.NextDouble() * 0.7f,
                MaxLife = 1.55f,
                Angle = (float)(_rng.NextDouble() * 360.0),
                Spin = (float)(_rng.NextDouble() * 260.0 - 130.0),
                Color = c,
                IsShard = true
            });
        }
    }

    private void TickRankCutscene(float dt)
    {
        _rankElapsed += dt;

        if (_rankElapsed >= RankBurstTime && !_rankBurstTriggered)
        {
            TriggerRankBurst(spawnBurst: true);
        }

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Angle += p.Spin * dt;

            if (_rankBurstTriggered)
            {
                p.Vx *= 0.94f;
                p.Vy = _rankIsPromotion
                    ? p.Vy * 0.94f - 10f * dt
                    : p.Vy * 0.95f + 130f * dt;
            }

            p.Life -= dt;
            if (p.Life <= 0f) _particles.RemoveAt(i);
        }

        if (_rankBurstTriggered && _rng.NextDouble() < 0.34)
        {
            SpawnRankAmbientParticle();
        }

        _shake = _shake > 0.2f ? _shake * 0.84f : 0f;
        Invalidate();
    }

    private void SpawnRankAmbientParticle()
    {
        if (_info.NewRank == null || _info.OldRank == null) return;
        float cx = ClientSize.Width * 0.5f;
        float cy = 200f;

        if (_rankIsPromotion)
        {
            float ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float dist = 65f + (float)_rng.NextDouble() * 85f;
            _particles.Add(new Particle
            {
                X = cx + MathF.Cos(ang) * dist,
                Y = cy + MathF.Sin(ang) * dist,
                Vx = 0f,
                Vy = -28f - (float)_rng.NextDouble() * 32f,
                Size = 2.4f + (float)_rng.NextDouble() * 2.4f,
                Life = 0.95f,
                MaxLife = 0.95f,
                Color = _info.NewRank.PrimaryColor
            });
        }
        else
        {
            _particles.Add(new Particle
            {
                X = 60f + (float)_rng.NextDouble() * (ClientSize.Width - 120f),
                Y = 24f,
                Vx = (float)(_rng.NextDouble() * 18f - 9f),
                Vy = 28f + (float)_rng.NextDouble() * 34f,
                Size = 2.2f + (float)_rng.NextDouble() * 2.2f,
                Life = 1.4f,
                MaxLife = 1.4f,
                Color = _rng.NextDouble() < 0.3 ? _info.OldRank.PrimaryColor : Color.FromArgb(128, 134, 142)
            });
        }
    }

    private void SpawnAmbientParticle()
    {
        if (_info.Outcome == MatchOutcome.Victory)
        {
            _particles.Add(new Particle
            {
                X = 60f + (float)_rng.NextDouble() * (ClientSize.Width - 120f),
                Y = ClientSize.Height - 40f,
                Vx = (float)(_rng.NextDouble() * 24f - 12f),
                Vy = -40f - (float)_rng.NextDouble() * 40f,
                Size = 2.2f + (float)_rng.NextDouble() * 2.5f,
                Life = 1.4f,
                MaxLife = 1.4f,
                Color = _rng.NextDouble() < 0.6 ? _accentColor : _secondaryColor
            });
        }
        else if (_info.Outcome == MatchOutcome.Defeat)
        {
            _particles.Add(new Particle
            {
                X = 50f + (float)_rng.NextDouble() * (ClientSize.Width - 100f),
                Y = 24f,
                Vx = (float)(_rng.NextDouble() * 18f - 9f),
                Vy = 24f + (float)_rng.NextDouble() * 28f,
                Size = 2f + (float)_rng.NextDouble() * 2.2f,
                Life = 1.6f,
                MaxLife = 1.6f,
                Color = _rng.NextDouble() < 0.35 ? _accentColor : Color.FromArgb(125, 130, 138)
            });
        }
        else
        {
            _particles.Add(new Particle
            {
                X = 80f + (float)_rng.NextDouble() * (ClientSize.Width - 160f),
                Y = 90f + (float)_rng.NextDouble() * 220f,
                Vx = (float)(_rng.NextDouble() * 16f - 8f),
                Vy = -14f - (float)_rng.NextDouble() * 14f,
                Size = 2f + (float)_rng.NextDouble() * 2f,
                Life = 1.2f,
                MaxLife = 1.2f,
                Color = _accentColor
            });
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var rect = ClientRectangle;
        if (rect.Width <= 1 || rect.Height <= 1) return;

        float cx = rect.Width * 0.5f;
        float cy = 195f;

        DrawBackdrop(g, rect, cx, cy);

        var state = g.Save();
        if (_shake > 0.2f)
        {
            float sx = (float)(_rng.NextDouble() * 2 - 1) * _shake;
            float sy = (float)(_rng.NextDouble() * 2 - 1) * _shake;
            g.TranslateTransform(sx, sy);
        }

        DrawTacticalFrame(g, rect);

        if (_stage == ScreenStage.RankCutscene)
        {
            DrawRankCutscene(g, rect, cx, 200f);
            DrawParticles(g);
            g.Restore(state);
            return;
        }

        DrawModeBadge(g, cx);

        if (_elapsed < IntroEndTime)
        {
            float introT = Math.Clamp(_elapsed / IntroEndTime, 0f, 1f);
            DrawReasonOpeningAnimation(g, cx, cy, introT);
        }

        if (_revealed)
        {
            float revealT = Math.Clamp((_elapsed - RevealTime) / 0.45f, 0f, 1f);
            DrawOutcomeCeremony(g, rect, cx, cy, revealT);
        }

        DrawParticles(g);
        g.Restore(state);
    }

    private void DrawRankCutscene(Graphics g, Rectangle rect, float cx, float cy)
    {
        if (_info.OldRank == null || _info.NewRank == null) return;

        var oldRank = _info.OldRank;
        var newRank = _info.NewRank;

        // Tier-specific post-climax background aura
        if (_rankBurstTriggered)
        {
            DrawRankTierAura(g, cx, cy, _rankIsPromotion ? newRank.Tier : oldRank.Tier, _rankIsPromotion);
        }

        // Crest emblem (buildup -> climax)
        float crestSize;
        RankTier crestTier;
        float crestOffsetY = 0f;
        float crestJitterX = 0f;

        if (!_rankBurstTriggered)
        {
            float charge = Math.Clamp(_rankElapsed / RankBurstTime, 0f, 1f);
            crestTier = oldRank.Tier;
            if (_rankIsPromotion)
            {
                crestSize = 112f * (1f - charge * 0.22f);
            }
            else
            {
                crestSize = 116f;
                crestJitterX = MathF.Sin(_rankElapsed * 55f) * (2.5f + charge * 4f);
            }
        }
        else
        {
            float t = Math.Clamp((_rankElapsed - RankBurstTime) / 0.45f, 0f, 1f);
            crestTier = newRank.Tier;
            if (_rankIsPromotion)
            {
                float elastic = t < 0.6f
                    ? 0.35f + (t / 0.6f) * 0.83f
                    : 1.18f - ((t - 0.6f) / 0.4f) * 0.18f;
                crestSize = 148f * elastic;
            }
            else
            {
                float drop = EaseOutCubic(t);
                crestSize = 136f * (1.16f - 0.16f * drop);
                crestOffsetY = -14f * (1f - drop);
            }
        }

        Color ringColor = _rankBurstTriggered
            ? newRank.PrimaryColor
            : (_rankIsPromotion ? oldRank.PrimaryColor : Color.FromArgb(228, 76, 68));

        using (var ringPen = new Pen(Color.FromArgb(_rankIsPromotion ? 160 : 120, ringColor), 2.5f))
        {
            g.DrawEllipse(ringPen, cx + crestJitterX - crestSize * 0.62f, cy + crestOffsetY - crestSize * 0.62f, crestSize * 1.24f, crestSize * 1.24f);
        }

        RankSystem.DrawRankIcon(
            g,
            new RectangleF(cx + crestJitterX - crestSize * 0.5f, cy + crestOffsetY - crestSize * 0.5f, crestSize, crestSize),
            crestTier);

        // Fracture cracks on rank drop buildup or post-drop ring
        if (!_rankIsPromotion && (!_rankBurstTriggered || _rankElapsed < RankBurstTime + 0.55f))
        {
            float crackProg = !_rankBurstTriggered
                ? Math.Clamp(_rankElapsed / RankBurstTime, 0f, 1f)
                : Math.Clamp(1f - (_rankElapsed - RankBurstTime) / 0.55f, 0f, 1f);
            int crackAlpha = Math.Clamp((int)(230 * crackProg), 0, 255);
            if (crackAlpha > 0)
            {
                using var crackPen = new Pen(Color.FromArgb(crackAlpha, 255, 110, 90), 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLines(crackPen, new[]
                {
                    new PointF(cx + crestJitterX - 24f, cy - 38f),
                    new PointF(cx + crestJitterX + 6f, cy - 8f),
                    new PointF(cx + crestJitterX - 10f, cy + 14f),
                    new PointF(cx + crestJitterX + 18f, cy + 44f)
                });
            }
        }

        // Flash overlay at exact climax
        if (_rankBurstTriggered && _rankElapsed < RankBurstTime + 0.27f)
        {
            float flash = Math.Clamp(1f - (_rankElapsed - RankBurstTime) / 0.27f, 0f, 1f);
            Color flashColor = _rankIsPromotion ? Color.FromArgb(255, 250, 220) : Color.FromArgb(255, 110, 96);
            using var fb = new SolidBrush(Color.FromArgb(Math.Clamp((int)(flash * 140), 0, 200), flashColor));
            g.FillRectangle(fb, rect);
        }

        // Typography
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var headerFont = new Font("Segoe UI", 13F, FontStyle.Bold);
        Color headerColor = _rankIsPromotion ? BattlefieldTheme.AccentBrass : Color.FromArgb(228, 76, 68);
        string headerText = _rankIsPromotion ? "THĂNG HẠNG CHIẾN TRƯỜNG" : "GIÁNG HẠNG CHIẾN TRƯỜNG";
        using (var headerBrush = new SolidBrush(headerColor))
        {
            g.DrawString(headerText, headerFont, headerBrush, new RectangleF(20, 28, rect.Width - 40, 30), sf);
        }

        float textAlpha = _rankBurstTriggered ? Math.Clamp((_rankElapsed - RankBurstTime) * 3f, 0f, 1f) : 0.35f;
        int ta = Math.Clamp((int)(textAlpha * 255), 0, 255);

        using var rankFont = new Font("Segoe UI", 24F, FontStyle.Bold);
        Color titleColor = _rankBurstTriggered ? newRank.PrimaryColor : oldRank.PrimaryColor;
        string rankTitle = (_rankBurstTriggered ? newRank.DisplayName : oldRank.DisplayName).ToUpperInvariant();
        using (var rankBrush = new SolidBrush(Color.FromArgb(ta, titleColor)))
        {
            g.DrawString(rankTitle, rankFont, rankBrush, new RectangleF(20, 305, rect.Width - 40, 46), sf);
        }

        using var eloFont = new Font("Segoe UI", 11F, FontStyle.Bold);
        using (var eloBrush = new SolidBrush(Color.FromArgb(ta, 215, 224, 232)))
        {
            string eloText = _rankBurstTriggered
                ? $"{oldRank.DisplayName} ({oldRank.Elo} ELO)  ›  {newRank.DisplayName} ({newRank.Elo} ELO)"
                : (_rankIsPromotion ? "Đang thăng cấp quân hàm..." : "Cảnh báo mất bậc quân hàm...");
            g.DrawString(eloText, eloFont, eloBrush, new RectangleF(20, 358, rect.Width - 40, 28), sf);
        }
    }

    private void DrawRankTierAura(Graphics g, float cx, float cy, RankTier tier, bool isPromotion)
    {
        float sinceBurst = Math.Max(0f, _rankElapsed - RankBurstTime);
        float alphaFactor = Math.Clamp(sinceBurst * 2.5f, 0f, 1f);

        if (isPromotion)
        {
            switch (tier)
            {
                case RankTier.ThongLinh:
                {
                    // Vertical golden pillar + 16 rotating sunburst rays + double shockwave
                    using (var pillarBrush = new SolidBrush(Color.FromArgb(Math.Clamp((int)(24 * alphaFactor), 0, 255), 255, 224, 110)))
                    {
                        g.FillRectangle(pillarBrush, cx - 58f, 18f, 116f, 360f);
                    }
                    float rot = sinceBurst * 20f;
                    using (var rayBrush = new SolidBrush(Color.FromArgb(Math.Clamp((int)(34 * alphaFactor), 0, 255), 250, 208, 72)))
                    {
                        for (int i = 0; i < 16; i++)
                        {
                            float a0 = (rot + i * 22.5f) * (MathF.PI / 180f);
                            float a1 = (rot + i * 22.5f + 9f) * (MathF.PI / 180f);
                            g.FillPolygon(rayBrush, new[]
                            {
                                new PointF(cx, cy),
                                new PointF(cx + MathF.Cos(a0) * 310f, cy + MathF.Sin(a0) * 310f),
                                new PointF(cx + MathF.Cos(a1) * 310f, cy + MathF.Sin(a1) * 310f)
                            });
                        }
                    }
                    break;
                }
                case RankTier.QuanTinhNhue:
                {
                    // 10 violet-gold rays + twin wing arcs
                    float rot = sinceBurst * 16f;
                    using (var rayBrush = new SolidBrush(Color.FromArgb(Math.Clamp((int)(28 * alphaFactor), 0, 255), 196, 138, 252)))
                    {
                        for (int i = 0; i < 10; i++)
                        {
                            float a0 = (rot + i * 36f) * (MathF.PI / 180f);
                            float a1 = (rot + i * 36f + 12f) * (MathF.PI / 180f);
                            g.FillPolygon(rayBrush, new[]
                            {
                                new PointF(cx, cy),
                                new PointF(cx + MathF.Cos(a0) * 280f, cy + MathF.Sin(a0) * 280f),
                                new PointF(cx + MathF.Cos(a1) * 280f, cy + MathF.Sin(a1) * 280f)
                            });
                        }
                    }
                    using var wingPen = new Pen(Color.FromArgb(Math.Clamp((int)(140 * alphaFactor), 0, 255), 245, 204, 96), 2.5f);
                    g.DrawArc(wingPen, cx - 150f, cy - 95f, 120f, 190f, 115f, 130f);
                    g.DrawArc(wingPen, cx + 30f, cy - 95f, 120f, 190f, -65f, 130f);
                    break;
                }
                default:
                {
                    // QuanKyCuu / TanBinh: crisp concentric tactical rings
                    using var haloPen = new Pen(Color.FromArgb(Math.Clamp((int)(90 * alphaFactor), 0, 255), _accentColor), 2f);
                    g.DrawEllipse(haloPen, cx - 125f, cy - 125f, 250f, 250f);
                    break;
                }
            }

            float swProg = Math.Clamp(sinceBurst / 0.65f, 0f, 1f);
            if (swProg < 1f)
            {
                float r = 40f + swProg * 215f;
                int a = Math.Clamp((int)((1f - swProg) * 220), 0, 255);
                using var swPen = new Pen(Color.FromArgb(a, _accentColor), 4f * (1f - swProg) + 0.5f);
                g.DrawEllipse(swPen, cx - r, cy - r, r * 2f, r * 2f);
            }
        }
        else
        {
            // Rank Drop: fading dimmed ring of the lost tier
            float fade = Math.Clamp(1f - sinceBurst / 1.4f, 0.25f, 1f);
            Color lostColor = _info.OldRank?.PrimaryColor ?? _accentColor;
            using var dimPen = new Pen(Color.FromArgb(Math.Clamp((int)(95 * fade), 0, 255), lostColor), 2f) { DashStyle = DashStyle.Dash };
            g.DrawEllipse(dimPen, cx - 118f, cy - 118f, 236f, 236f);
        }
    }

    private void DrawBackdrop(Graphics g, Rectangle rect, float cx, float cy)
    {
        using (var bg = new LinearGradientBrush(rect, Color.FromArgb(14, 17, 24), Color.FromArgb(8, 10, 14), LinearGradientMode.Vertical))
        {
            g.FillRectangle(bg, rect);
        }

        using (var glowPath = new GraphicsPath())
        {
            glowPath.AddEllipse(cx - 280, cy - 220, 560, 440);
            using var pgb = new PathGradientBrush(glowPath)
            {
                CenterColor = Color.FromArgb(_revealed ? 78 : 48, _accentColor),
                SurroundColors = new[] { Color.FromArgb(0, _accentColor) }
            };
            g.FillPath(pgb, glowPath);
        }

        using var gridPen = new Pen(Color.FromArgb(16, 255, 255, 255), 1f);
        for (int x = 36; x < rect.Width; x += 36)
        {
            g.DrawLine(gridPen, x, 14, x, rect.Height - 14);
        }
        for (int y = 36; y < rect.Height; y += 36)
        {
            g.DrawLine(gridPen, 14, y, rect.Width - 14, y);
        }
    }

    private void DrawTacticalFrame(Graphics g, Rectangle rect)
    {
        using var outerPen = new Pen(Color.FromArgb(135, _accentColor), 1.5f);
        g.DrawRectangle(outerPen, 10, 10, rect.Width - 20, rect.Height - 20);

        using var innerPen = new Pen(Color.FromArgb(48, BattlefieldTheme.BorderSteel), 1f);
        g.DrawRectangle(innerPen, 18, 18, rect.Width - 36, rect.Height - 36);

        // Corner brackets
        using var bracketPen = new Pen(_accentColor, 2.5f);
        const int b = 22;
        int r = rect.Width - 10;
        int bt = rect.Height - 10;

        g.DrawLines(bracketPen, new[] { new Point(10, 10 + b), new Point(10, 10), new Point(10 + b, 10) });
        g.DrawLines(bracketPen, new[] { new Point(r - b, 10), new Point(r, 10), new Point(r, 10 + b) });
        g.DrawLines(bracketPen, new[] { new Point(10, bt - b), new Point(10, bt), new Point(10 + b, bt) });
        g.DrawLines(bracketPen, new[] { new Point(r - b, bt), new Point(r, bt), new Point(r, bt - b) });
    }

    private void DrawModeBadge(Graphics g, float cx)
    {
        if (string.IsNullOrWhiteSpace(_info.ModeLabel)) return;

        using var font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        var badgeRect = new RectangleF(cx - 110, 26, 220, 22);
        using var bg = new SolidBrush(Color.FromArgb(180, 22, 26, 32));
        using var border = new Pen(Color.FromArgb(110, _accentColor), 1f);
        using var textBrush = new SolidBrush(BattlefieldTheme.TextSecondary);

        g.FillRectangle(bg, badgeRect);
        g.DrawRectangle(border, badgeRect.X, badgeRect.Y, badgeRect.Width, badgeRect.Height);
        g.DrawString(_info.ModeLabel.ToUpperInvariant(), font, textBrush, badgeRect, sf);
    }

    private void DrawReasonOpeningAnimation(Graphics g, float cx, float cy, float t)
    {
        float fade = _revealed ? Math.Clamp(1f - (_elapsed - RevealTime) / 0.12f, 0f, 1f) : 1f;
        int alpha = Math.Clamp((int)(255 * fade), 0, 255);
        if (alpha <= 0) return;

        switch (_info.Reason)
        {
            case MatchEndReason.CommanderCaptured:
                DrawCommanderCapturedIntro(g, cx, cy, t, alpha);
                break;
            case MatchEndReason.NoLegalMoves:
                DrawNoLegalMovesIntro(g, cx, cy, t, alpha);
                break;
            case MatchEndReason.SurrenderOrLeft:
                DrawSurrenderIntro(g, cx, cy, t, alpha);
                break;
            case MatchEndReason.DisconnectTimeout:
                DrawDisconnectIntro(g, cx, cy, t, alpha);
                break;
            case MatchEndReason.TimeExpired:
                DrawTimeExpiredIntro(g, cx, cy, t, alpha);
                break;
            default:
                DrawClashIntro(g, cx, cy, t, alpha);
                break;
        }
    }

    private void DrawCommanderCapturedIntro(Graphics g, float cx, float cy, float t, int alpha)
    {
        // Central commander star target
        float starScale = 0.85f + 0.15f * MathF.Sin(t * MathF.PI);
        using (var starBrush = new SolidBrush(Color.FromArgb(alpha, _info.Outcome == MatchOutcome.Victory ? BattlefieldTheme.TextRedTeam : _accentColor)))
        {
            DrawStar(g, starBrush, cx, cy, 24f * starScale, 10f * starScale, 5);
        }

        // Converging crosshair & corner lock brackets
        float lockProgress = EaseOutCubic(Math.Clamp(t / 0.75f, 0f, 1f));
        float spread = 135f - 85f * lockProgress;
        float bracketLen = 20f;
        Color lockColor = t > 0.72f ? Color.FromArgb(alpha, 255, 92, 72) : Color.FromArgb(alpha, _accentColor);

        using var lockPen = new Pen(lockColor, 2.5f);
        g.DrawLines(lockPen, new[] { new PointF(cx - spread, cy - spread + bracketLen), new PointF(cx - spread, cy - spread), new PointF(cx - spread + bracketLen, cy - spread) });
        g.DrawLines(lockPen, new[] { new PointF(cx + spread - bracketLen, cy - spread), new PointF(cx + spread, cy - spread), new PointF(cx + spread, cy - spread + bracketLen) });
        g.DrawLines(lockPen, new[] { new PointF(cx - spread, cy + spread - bracketLen), new PointF(cx - spread, cy + spread), new PointF(cx - spread + bracketLen, cy + spread) });
        g.DrawLines(lockPen, new[] { new PointF(cx + spread - bracketLen, cy + spread), new PointF(cx + spread, cy + spread), new PointF(cx + spread, cy + spread - bracketLen) });

        using var aimPen = new Pen(Color.FromArgb((int)(alpha * 0.7f), lockColor), 1.4f);
        float gap = 14f;
        float lineOut = spread + 18f;
        g.DrawLine(aimPen, cx - lineOut, cy, cx - gap, cy);
        g.DrawLine(aimPen, cx + gap, cy, cx + lineOut, cy);
        g.DrawLine(aimPen, cx, cy - lineOut, cx, cy - gap);
        g.DrawLine(aimPen, cx, cy + gap, cx, cy + lineOut);
        g.DrawEllipse(aimPen, cx - spread * 0.7f, cy - spread * 0.7f, spread * 1.4f, spread * 1.4f);

        // Impact shockwave at climax
        if (t > 0.78f)
        {
            float boomT = Math.Clamp((t - 0.78f) / 0.22f, 0f, 1f);
            float r = 18f + boomT * 165f;
            int boomAlpha = Math.Clamp((int)(alpha * (1f - boomT)), 0, 255);
            using var boomPen = new Pen(Color.FromArgb(boomAlpha, _accentColor), 5f * (1f - boomT) + 1f);
            g.DrawEllipse(boomPen, cx - r, cy - r, r * 2, r * 2);
        }
    }

    private void DrawNoLegalMovesIntro(Graphics g, float cx, float cy, float t, int alpha)
    {
        float converge = EaseOutCubic(Math.Clamp(t / 0.82f, 0f, 1f));
        float ringR = 145f - 85f * converge;

        using var ringPen = new Pen(Color.FromArgb((int)(alpha * 0.55f), _accentColor), 2f);
        g.DrawEllipse(ringPen, cx - ringR, cy - ringR, ringR * 2, ringR * 2);

        // 6 tactical pincer arrows closing in
        using var arrowPen = new Pen(Color.FromArgb(alpha, _accentColor), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        for (int i = 0; i < 6; i++)
        {
            float ang = i * (MathF.PI * 2f / 6f) + converge * 0.35f;
            float tipDist = 115f - 78f * converge;
            float tailDist = tipDist + 34f;
            float tx = cx + MathF.Cos(ang) * tipDist;
            float ty = cy + MathF.Sin(ang) * tipDist;
            float sx = cx + MathF.Cos(ang) * tailDist;
            float sy = cy + MathF.Sin(ang) * tailDist;
            g.DrawLine(arrowPen, sx, sy, tx, ty);

            float wingA = ang + 2.65f;
            float wingB = ang - 2.65f;
            g.DrawLine(arrowPen, tx, ty, tx + MathF.Cos(wingA) * 11f, ty + MathF.Sin(wingA) * 11f);
            g.DrawLine(arrowPen, tx, ty, tx + MathF.Cos(wingB) * 11f, ty + MathF.Sin(wingB) * 11f);
        }

        // Central lock octagon
        if (t > 0.65f)
        {
            float lockA = Math.Clamp((t - 0.65f) / 0.25f, 0f, 1f);
            using var lockPen = new Pen(Color.FromArgb((int)(alpha * lockA), 255, 220, 130), 2.2f);
            DrawPolygonRing(g, lockPen, cx, cy, 34f, 8);
        }
    }

    private void DrawSurrenderIntro(Graphics g, float cx, float cy, float t, int alpha)
    {
        float poleT = EaseOutCubic(Math.Clamp(t / 0.4f, 0f, 1f));
        float baseY = cy + 68f;
        float topY = baseY - 128f * poleT;

        using var polePen = new Pen(Color.FromArgb(alpha, 210, 218, 226), 3.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(polePen, cx - 24f, baseY, cx - 24f, topY);

        // Retreating tactical dots
        using var blipBrush = new SolidBrush(Color.FromArgb((int)(alpha * 0.5f), _accentColor));
        for (int i = -1; i <= 1; i++)
        {
            float bx = cx - 70f - t * 140f - Math.Abs(i) * 20f;
            float by = cy + i * 30f;
            g.FillEllipse(blipBrush, bx - 4, by - 4, 8, 8);
        }

        // Unfurling waving white flag
        if (t > 0.3f)
        {
            float unfurl = EaseOutCubic(Math.Clamp((t - 0.3f) / 0.55f, 0f, 1f));
            float flagW = 78f * unfurl;
            float flagH = 44f;
            float fx = cx - 22f;
            float fy = topY + 6f;

            var pts = new PointF[12];
            for (int i = 0; i < 6; i++)
            {
                float u = i / 5f;
                float wave = MathF.Sin(u * 5f - t * 14f) * 5f * unfurl;
                pts[i] = new PointF(fx + flagW * u, fy + wave);
                pts[11 - i] = new PointF(fx + flagW * u, fy + flagH + wave);
            }

            using var flagBrush = new SolidBrush(Color.FromArgb((int)(alpha * 0.92f), 238, 242, 246));
            using var flagBorder = new Pen(Color.FromArgb(alpha, 175, 184, 194), 1.5f);
            g.FillPolygon(flagBrush, pts);
            g.DrawPolygon(flagBorder, pts);
        }
    }

    private void DrawDisconnectIntro(Graphics g, float cx, float cy, float t, int alpha)
    {
        bool glitchPhase = t > 0.48f;
        float jitterX = glitchPhase ? (float)(_rng.NextDouble() * 8 - 4) : 0f;

        // Radio signal arcs
        for (int i = 1; i <= 3; i++)
        {
            float r = 26f * i + (t * 25f) % 14f;
            Color arcColor = glitchPhase
                ? Color.FromArgb((int)(alpha * 0.75f), 235, 85, 75)
                : Color.FromArgb((int)(alpha * 0.8f), 118, 184, 240);
            using var arcPen = new Pen(arcColor, 2.5f);
            g.DrawArc(arcPen, cx + jitterX - r, cy - r, r * 2, r * 2, -145, 110);
        }

        // Center node
        using var nodeBrush = new SolidBrush(Color.FromArgb(alpha, glitchPhase ? Color.FromArgb(235, 85, 75) : Color.FromArgb(118, 184, 240)));
        g.FillEllipse(nodeBrush, cx + jitterX - 7, cy - 7, 14, 14);

        // Jagged signal break slash
        if (glitchPhase)
        {
            float cutT = Math.Clamp((t - 0.48f) / 0.35f, 0f, 1f);
            using var slashPen = new Pen(Color.FromArgb(alpha, 255, 196, 80), 3.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var slashPts = new[]
            {
                new PointF(cx - 56f, cy - 52f),
                new PointF(cx - 8f, cy - 6f),
                new PointF(cx + 12f, cy - 16f),
                new PointF(cx - 56f + 112f * cutT, cy - 52f + 104f * cutT)
            };
            g.DrawLines(slashPen, slashPts);
        }
    }

    private void DrawTimeExpiredIntro(Graphics g, float cx, float cy, float t, int alpha)
    {
        float sweep = Math.Clamp(t / 0.85f, 0f, 1f);
        float r = 64f;

        using var dialPen = new Pen(Color.FromArgb((int)(alpha * 0.45f), BattlefieldTheme.BorderSteel), 4f);
        g.DrawEllipse(dialPen, cx - r, cy - r, r * 2, r * 2);

        using var arcPen = new Pen(Color.FromArgb(alpha, _accentColor), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(arcPen, cx - r, cy - r, r * 2, r * 2, -90f, 360f * (1f - sweep));

        // Rotating hand
        float ang = -MathF.PI / 2f + sweep * MathF.PI * 2f;
        using var handPen = new Pen(Color.FromArgb(alpha, Color.White), 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(handPen, cx, cy, cx + MathF.Cos(ang) * (r - 12f), cy + MathF.Sin(ang) * (r - 12f));

        using var font = new Font("Consolas", 13F, FontStyle.Bold);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var txtBrush = new SolidBrush(Color.FromArgb(alpha, _accentColor));
        string label = sweep >= 0.92f ? "00:00" : $"00:{Math.Max(1, (int)((1f - sweep) * 15)):D2}";
        g.DrawString(label, font, txtBrush, cx, cy + 22f, sf);
    }

    private void DrawClashIntro(Graphics g, float cx, float cy, float t, int alpha)
    {
        float slide = EaseOutCubic(Math.Clamp(t / 0.8f, 0f, 1f));
        float offset = 150f * (1f - slide);

        using var redPen = new Pen(Color.FromArgb(alpha, BattlefieldTheme.TextRedTeam), 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var bluePen = new Pen(Color.FromArgb(alpha, BattlefieldTheme.TextBlueTeam), 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        g.DrawLines(redPen, new[]
        {
            new PointF(cx - 32f - offset, cy - 26f),
            new PointF(cx - 6f - offset, cy),
            new PointF(cx - 32f - offset, cy + 26f)
        });

        g.DrawLines(bluePen, new[]
        {
            new PointF(cx + 32f + offset, cy - 26f),
            new PointF(cx + 6f + offset, cy),
            new PointF(cx + 32f + offset, cy + 26f)
        });
    }

    private void DrawOutcomeCeremony(Graphics g, Rectangle rect, float cx, float cy, float revealT)
    {
        float eased = EaseOutBack(revealT);
        int alpha = Math.Clamp((int)(255 * Math.Clamp(revealT * 1.4f, 0f, 1f)), 0, 255);

        DrawHeroEmblem(g, cx, cy - 34f, eased, alpha);

        string titleText = _info.Outcome switch
        {
            MatchOutcome.Victory => "CHIẾN THẮNG",
            MatchOutcome.Defeat => "THẤT BẠI",
            _ => "HÒA TRẬN"
        };

        using (var titleFont = new Font("Segoe UI", 30F, FontStyle.Bold))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            var titleRect = new RectangleF(40, cy + 38f, rect.Width - 80, 52);
            using var shadowBrush = new SolidBrush(Color.FromArgb((int)(alpha * 0.65f), 0, 0, 0));
            using var titleBrush = new SolidBrush(Color.FromArgb(alpha, _accentColor));
            g.DrawString(titleText, titleFont, shadowBrush, new RectangleF(titleRect.X + 2, titleRect.Y + 3, titleRect.Width, titleRect.Height), sf);
            g.DrawString(titleText, titleFont, titleBrush, titleRect, sf);
        }

        // Reason pill
        if (!string.IsNullOrWhiteSpace(_info.ReasonTitle))
        {
            using var tagFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            var pillRect = new RectangleF(cx - 145, cy + 94f, 290, 26);
            using var pillBg = new SolidBrush(Color.FromArgb((int)(alpha * 0.22f), _accentColor));
            using var pillPen = new Pen(Color.FromArgb((int)(alpha * 0.8f), _accentColor), 1.2f);
            using var tagBrush = new SolidBrush(Color.FromArgb(alpha, Color.White));
            g.FillRectangle(pillBg, pillRect);
            g.DrawRectangle(pillPen, pillRect.X, pillRect.Y, pillRect.Width, pillRect.Height);
            g.DrawString(_info.ReasonTitle, tagFont, tagBrush, pillRect, sf);
        }

        // Reason detail
        using (var detailFont = new Font("Segoe UI", 10.5F, FontStyle.Regular))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near })
        using (var detailBrush = new SolidBrush(Color.FromArgb(alpha, BattlefieldTheme.TextPrimary)))
        {
            var detailRect = new RectangleF(64, cy + 128f, rect.Width - 128, 52);
            g.DrawString(_info.ReasonDetail, detailFont, detailBrush, detailRect, sf);
        }

        DrawSummaryCard(g, rect, cx, cy + 186f, alpha);
    }

    private void DrawHeroEmblem(Graphics g, float cx, float cy, float scale, int alpha)
    {
        float r = 46f * Math.Max(0.2f, scale);
        var state = g.Save();
        g.TranslateTransform(cx, cy);

        // Outer ring
        using (var ringPen = new Pen(Color.FromArgb(alpha, _accentColor), 2.6f))
        {
            g.DrawEllipse(ringPen, -r, -r, r * 2, r * 2);
        }
        using (var fillBrush = new SolidBrush(Color.FromArgb((int)(alpha * 0.24f), _accentColor)))
        {
            g.FillEllipse(fillBrush, -r * 0.84f, -r * 0.84f, r * 1.68f, r * 1.68f);
        }

        if (_info.Outcome == MatchOutcome.Victory)
        {
            using var starBrush = new SolidBrush(Color.FromArgb(alpha, 255, 232, 145));
            using var starPen = new Pen(Color.FromArgb(alpha, _accentColor), 1.6f);
            DrawStar(g, starBrush, 0, 0, r * 0.62f, r * 0.28f, 5);
            DrawStarOutline(g, starPen, 0, 0, r * 0.62f, r * 0.28f, 5);
        }
        else if (_info.Outcome == MatchOutcome.Defeat)
        {
            using var shieldPen = new Pen(Color.FromArgb(alpha, _accentColor), 2.4f) { LineJoin = LineJoin.Round };
            var shield = new[]
            {
                new PointF(0, -r * 0.56f),
                new PointF(r * 0.44f, -r * 0.34f),
                new PointF(r * 0.36f, r * 0.20f),
                new PointF(0, r * 0.58f),
                new PointF(-r * 0.36f, r * 0.20f),
                new PointF(-r * 0.44f, -r * 0.34f)
            };
            g.DrawPolygon(shieldPen, shield);

            // Crack line
            using var crackPen = new Pen(Color.FromArgb(alpha, 255, 190, 180), 2f);
            g.DrawLines(crackPen, new[]
            {
                new PointF(-r * 0.14f, -r * 0.36f),
                new PointF(r * 0.08f, -r * 0.06f),
                new PointF(-r * 0.06f, r * 0.12f),
                new PointF(r * 0.14f, r * 0.38f)
            });
        }
        else
        {
            using var eqPen = new Pen(Color.FromArgb(alpha, _accentColor), 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(eqPen, -r * 0.38f, -r * 0.14f, r * 0.38f, -r * 0.14f);
            g.DrawLine(eqPen, -r * 0.38f, r * 0.14f, r * 0.38f, r * 0.14f);
        }

        g.Restore(state);
    }

    private void DrawSummaryCard(Graphics g, Rectangle rect, float cx, float topY, int alpha)
    {
        var cardRect = new RectangleF(cx - 210, topY, 420, 52);
        using var cardBg = new SolidBrush(Color.FromArgb((int)(alpha * 0.85f), BattlefieldTheme.BgPanel));
        using var cardBorder = new Pen(Color.FromArgb((int)(alpha * 0.7f), BattlefieldTheme.BorderSteel), 1f);
        g.FillRectangle(cardBg, cardRect);
        g.DrawRectangle(cardBorder, cardRect.X, cardRect.Y, cardRect.Width, cardRect.Height);

        using var font = new Font("Segoe UI", 10F, FontStyle.Bold);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        if (_info.EloDelta.HasValue)
        {
            int delta = _info.EloDelta.Value;
            string sign = delta >= 0 ? "+" : "";
            string eloText = _info.CurrentElo.HasValue
                ? $"Biến động ELO: {sign}{delta}   •   ELO hiện tại: {_info.CurrentElo.Value}"
                : $"Biến động ELO: {sign}{delta}";
            Color eloColor = delta > 0
                ? BattlefieldTheme.TextSuccess
                : (delta < 0 ? BattlefieldTheme.TextRedTeam : BattlefieldTheme.TextSecondary);

            using var eloBrush = new SolidBrush(Color.FromArgb(alpha, eloColor));
            g.DrawString(eloText, font, eloBrush, cardRect, sf);
        }
        else if (!string.IsNullOrWhiteSpace(_info.ExtraSummary))
        {
            using var txtBrush = new SolidBrush(Color.FromArgb(alpha, BattlefieldTheme.TextSecondary));
            g.DrawString(_info.ExtraSummary, font, txtBrush, cardRect, sf);
        }
    }

    private void DrawParticles(Graphics g)
    {
        foreach (var p in _particles)
        {
            float ratio = Math.Clamp(p.Life / Math.Max(0.01f, p.MaxLife), 0f, 1f);
            int alpha = Math.Clamp((int)(255 * ratio), 0, 255);
            using var brush = new SolidBrush(Color.FromArgb(alpha, p.Color));

            if (p.IsShard)
            {
                var st = g.Save();
                g.TranslateTransform(p.X, p.Y);
                g.RotateTransform(p.Angle);
                g.FillRectangle(brush, -p.Size * 0.7f, -p.Size * 0.35f, p.Size * 1.4f, p.Size * 0.7f);
                g.Restore(st);
            }
            else
            {
                g.FillEllipse(brush, p.X - p.Size * 0.5f, p.Y - p.Size * 0.5f, p.Size, p.Size);
            }
        }
    }

    private static void DrawStar(Graphics g, Brush brush, float cx, float cy, float outerR, float innerR, int points)
    {
        var pts = BuildStarPoints(cx, cy, outerR, innerR, points);
        g.FillPolygon(brush, pts);
    }

    private static void DrawStarOutline(Graphics g, Pen pen, float cx, float cy, float outerR, float innerR, int points)
    {
        var pts = BuildStarPoints(cx, cy, outerR, innerR, points);
        g.DrawPolygon(pen, pts);
    }

    private static PointF[] BuildStarPoints(float cx, float cy, float outerR, float innerR, int points)
    {
        var pts = new PointF[points * 2];
        for (int i = 0; i < points * 2; i++)
        {
            float r = (i % 2 == 0) ? outerR : innerR;
            float ang = -MathF.PI / 2f + i * MathF.PI / points;
            pts[i] = new PointF(cx + MathF.Cos(ang) * r, cy + MathF.Sin(ang) * r);
        }
        return pts;
    }

    private static void DrawPolygonRing(Graphics g, Pen pen, float cx, float cy, float r, int sides)
    {
        var pts = new PointF[sides];
        for (int i = 0; i < sides; i++)
        {
            float ang = i * (MathF.PI * 2f / sides);
            pts[i] = new PointF(cx + MathF.Cos(ang) * r, cy + MathF.Sin(ang) * r);
        }
        g.DrawPolygon(pen, pts);
    }

    private static float EaseOutCubic(float x) => 1f - MathF.Pow(1f - Math.Clamp(x, 0f, 1f), 3f);

    private static float EaseOutBack(float x)
    {
        float t = Math.Clamp(x, 0f, 1f);
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * MathF.Pow(t - 1f, 3f) + c1 * MathF.Pow(t - 1f, 2f);
    }
}
