using System.Drawing;
using System.Drawing.Drawing2D;

namespace ClientAPP;

public enum RankTier
{
    TanBinh = 0,
    QuanKyCuu = 1,
    QuanTinhNhue = 2,
    ThongLinh = 3
}

public sealed record RankInfo(
    RankTier Tier,
    string DisplayName,
    Color PrimaryColor,
    Color SecondaryColor,
    int Elo,
    int? ThongLinhPosition);

public static class RankSystem
{
    public static RankInfo Resolve(int elo, int? eliteTopPosition = null)
    {
        if (elo <= 1300)
        {
            return new RankInfo(
                RankTier.TanBinh,
                "Tân Binh",
                Color.FromArgb(180, 198, 168),
                Color.FromArgb(108, 124, 98),
                elo,
                null);
        }

        if (elo <= 1450)
        {
            return new RankInfo(
                RankTier.QuanKyCuu,
                "Quân Kỳ Cựu",
                Color.FromArgb(96, 175, 248),
                Color.FromArgb(37, 99, 185),
                elo,
                null);
        }

        if (eliteTopPosition.HasValue && eliteTopPosition.Value >= 1 && eliteTopPosition.Value <= 10)
        {
            return new RankInfo(
                RankTier.ThongLinh,
                $"Thống Lĩnh #{eliteTopPosition.Value}",
                Color.FromArgb(250, 208, 72),
                Color.FromArgb(196, 124, 18),
                elo,
                eliteTopPosition.Value);
        }

        return new RankInfo(
            RankTier.QuanTinhNhue,
            "Quân Tinh Nhuệ",
            Color.FromArgb(196, 138, 252),
            Color.FromArgb(126, 58, 212),
            elo,
            null);
    }

    public static void DrawRankIcon(Graphics g, RectangleF rect, RankTier tier)
    {
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float cx = rect.X + rect.Width * 0.5f;
        float cy = rect.Y + rect.Height * 0.5f;
        float r = MathF.Min(rect.Width, rect.Height) * 0.45f;

        switch (tier)
        {
            case RankTier.TanBinh:
                DrawTanBinhIcon(g, cx, cy, r);
                break;
            case RankTier.QuanKyCuu:
                DrawQuanKyCuuIcon(g, cx, cy, r);
                break;
            case RankTier.QuanTinhNhue:
                DrawQuanTinhNhueIcon(g, cx, cy, r);
                break;
            case RankTier.ThongLinh:
                DrawThongLinhIcon(g, cx, cy, r);
                break;
        }

        g.Restore(saved);
    }

    private static void DrawTanBinhIcon(Graphics g, float cx, float cy, float r)
    {
        // Single olive-silver tactical chevron
        var chevron = new[]
        {
            new PointF(cx - r * 0.78f, cy - r * 0.35f),
            new PointF(cx, cy + r * 0.55f),
            new PointF(cx + r * 0.78f, cy - r * 0.35f),
            new PointF(cx + r * 0.52f, cy - r * 0.58f),
            new PointF(cx, cy + r * 0.08f),
            new PointF(cx - r * 0.52f, cy - r * 0.58f)
        };
        using var fill = new SolidBrush(Color.FromArgb(180, 198, 168));
        using var rim = new Pen(Color.FromArgb(230, 240, 224), Math.Max(1f, r * 0.12f)) { LineJoin = LineJoin.Round };
        g.FillPolygon(fill, chevron);
        g.DrawPolygon(rim, chevron);
    }

    private static void DrawQuanKyCuuIcon(Graphics g, float cx, float cy, float r)
    {
        // Steel-blue shield with double chevrons
        var shield = new[]
        {
            new PointF(cx - r * 0.75f, cy - r * 0.80f),
            new PointF(cx + r * 0.75f, cy - r * 0.80f),
            new PointF(cx + r * 0.75f, cy + r * 0.10f),
            new PointF(cx, cy + r * 0.92f),
            new PointF(cx - r * 0.75f, cy + r * 0.10f)
        };
        using var bg = new SolidBrush(Color.FromArgb(30, 64, 118));
        using var rim = new Pen(Color.FromArgb(96, 175, 248), Math.Max(1.2f, r * 0.14f)) { LineJoin = LineJoin.Round };
        g.FillPolygon(bg, shield);
        g.DrawPolygon(rim, shield);

        using var chevPen = new Pen(Color.FromArgb(196, 228, 255), Math.Max(1.3f, r * 0.17f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        g.DrawLines(chevPen, new[]
        {
            new PointF(cx - r * 0.44f, cy - r * 0.34f),
            new PointF(cx, cy + r * 0.04f),
            new PointF(cx + r * 0.44f, cy - r * 0.34f)
        });
        g.DrawLines(chevPen, new[]
        {
            new PointF(cx - r * 0.44f, cy + r * 0.04f),
            new PointF(cx, cy + r * 0.42f),
            new PointF(cx + r * 0.44f, cy + r * 0.04f)
        });
    }

    private static void DrawQuanTinhNhueIcon(Graphics g, float cx, float cy, float r)
    {
        // Winged violet-gold shield + star
        using var wingBrush = new SolidBrush(Color.FromArgb(196, 138, 252));
        g.FillPolygon(wingBrush, new[]
        {
            new PointF(cx - r * 0.55f, cy - r * 0.25f),
            new PointF(cx - r * 1.05f, cy - r * 0.65f),
            new PointF(cx - r * 0.95f, cy + r * 0.10f),
            new PointF(cx - r * 0.50f, cy + r * 0.25f)
        });
        g.FillPolygon(wingBrush, new[]
        {
            new PointF(cx + r * 0.55f, cy - r * 0.25f),
            new PointF(cx + r * 1.05f, cy - r * 0.65f),
            new PointF(cx + r * 0.95f, cy + r * 0.10f),
            new PointF(cx + r * 0.50f, cy + r * 0.25f)
        });

        var shield = new[]
        {
            new PointF(cx - r * 0.60f, cy - r * 0.72f),
            new PointF(cx + r * 0.60f, cy - r * 0.72f),
            new PointF(cx + r * 0.60f, cy + r * 0.12f),
            new PointF(cx, cy + r * 0.88f),
            new PointF(cx - r * 0.60f, cy + r * 0.12f)
        };
        using var fill = new SolidBrush(Color.FromArgb(64, 28, 108));
        using var rim = new Pen(Color.FromArgb(245, 204, 96), Math.Max(1.2f, r * 0.14f)) { LineJoin = LineJoin.Round };
        g.FillPolygon(fill, shield);
        g.DrawPolygon(rim, shield);

        DrawStar(g, cx, cy - r * 0.05f, r * 0.36f, r * 0.16f, Color.FromArgb(250, 218, 108));
    }

    private static void DrawThongLinhIcon(Graphics g, float cx, float cy, float r)
    {
        // Imperial golden wings + crown + star crest
        using var wingBrush = new SolidBrush(Color.FromArgb(234, 184, 58));
        g.FillPolygon(wingBrush, new[]
        {
            new PointF(cx - r * 0.45f, cy - r * 0.10f),
            new PointF(cx - r * 1.12f, cy - r * 0.62f),
            new PointF(cx - r * 0.98f, cy + r * 0.20f),
            new PointF(cx - r * 0.42f, cy + r * 0.35f)
        });
        g.FillPolygon(wingBrush, new[]
        {
            new PointF(cx + r * 0.45f, cy - r * 0.10f),
            new PointF(cx + r * 1.12f, cy - r * 0.62f),
            new PointF(cx + r * 0.98f, cy + r * 0.20f),
            new PointF(cx + r * 0.42f, cy + r * 0.35f)
        });

        // Crowned crest
        var crown = new[]
        {
            new PointF(cx - r * 0.62f, cy + r * 0.45f),
            new PointF(cx - r * 0.72f, cy - r * 0.35f),
            new PointF(cx - r * 0.32f, cy - r * 0.02f),
            new PointF(cx, cy - r * 0.78f),
            new PointF(cx + r * 0.32f, cy - r * 0.02f),
            new PointF(cx + r * 0.72f, cy - r * 0.35f),
            new PointF(cx + r * 0.62f, cy + r * 0.45f),
            new PointF(cx, cy + r * 0.85f)
        };
        using var crestFill = new SolidBrush(Color.FromArgb(92, 54, 12));
        using var crestRim = new Pen(Color.FromArgb(255, 226, 110), Math.Max(1.3f, r * 0.14f)) { LineJoin = LineJoin.Round };
        g.FillPolygon(crestFill, crown);
        g.DrawPolygon(crestRim, crown);

        DrawStar(g, cx, cy + r * 0.12f, r * 0.34f, r * 0.15f, Color.FromArgb(255, 240, 160));
    }

    private static void DrawStar(Graphics g, float cx, float cy, float outerR, float innerR, Color color)
    {
        var pts = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            float rad = (-90f + i * 36f) * (MathF.PI / 180f);
            float rr = i % 2 == 0 ? outerR : innerR;
            pts[i] = new PointF(cx + MathF.Cos(rad) * rr, cy + MathF.Sin(rad) * rr);
        }
        using var b = new SolidBrush(color);
        g.FillPolygon(b, pts);
    }
}

public static class RankProgressionTracker
{
    private static RankInfo? _pendingMatchStartRank;

    public static bool HasPending => _pendingMatchStartRank != null;

    public static RankInfo? PeekPending() => _pendingMatchStartRank;

    public static void OnMatchStarted(RankInfo currentRank)
    {
        _pendingMatchStartRank = currentRank;
    }

    public static bool ConsumeRankUpIfAny(RankInfo newRank, out RankInfo? oldRank)
    {
        oldRank = _pendingMatchStartRank;
        _pendingMatchStartRank = null;
        return oldRank != null && newRank.Tier > oldRank.Tier;
    }

    public static bool ConsumeRankChangeIfAny(RankInfo newRank, out RankInfo? oldRank)
    {
        oldRank = _pendingMatchStartRank;
        _pendingMatchStartRank = null;
        return oldRank != null && newRank.Tier != oldRank.Tier;
    }

    public static void Reset()
    {
        _pendingMatchStartRank = null;
    }
}
