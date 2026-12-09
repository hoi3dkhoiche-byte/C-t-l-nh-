using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ClientAPP;

public static class TacticalIcons
{
    public static readonly Bitmap Trophy = CreateIcon(20, (g, s) =>
    {
        using var pen = new Pen(BattlefieldTheme.AccentBrass, 1.8f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(pen, 5, 3, 10, 9, 0, 180);
        g.DrawLine(pen, 5, 3, 15, 3);
        g.DrawLine(pen, 5, 3, 5, 7);
        g.DrawLine(pen, 15, 3, 15, 7);
        g.DrawArc(pen, 2.5f, 4, 3, 4, 90, 180);
        g.DrawArc(pen, 14.5f, 4, 3, 4, -90, 180);
        g.DrawLine(pen, 10, 12, 10, 16);
        g.DrawLine(pen, 6, 16.5f, 14, 16.5f);
    });

    public static readonly Bitmap HistoryClock = CreateIcon(20, (g, s) =>
    {
        using var pen = new Pen(BattlefieldTheme.AccentBrass, 1.8f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(pen, 3, 3, 14, 14, -135, 285);
        g.DrawLine(pen, 5, 5, 8.5f, 4.2f);
        g.DrawLine(pen, 5, 5, 4.4f, 1.8f);
        g.DrawLine(pen, 10, 6.5f, 10, 10);
        g.DrawLine(pen, 10, 10, 13.5f, 10);
    });

    public static readonly Bitmap Coin = CreateIcon(18, (g, s) =>
    {
        using var fill = new SolidBrush(BattlefieldTheme.AccentBrass);
        using var rim = new Pen(Color.FromArgb(254, 240, 158), 1.4f);
        using var inner = new Pen(Color.FromArgb(146, 86, 14), 1.3f);
        g.FillEllipse(fill, 2, 2, 14, 14);
        g.DrawEllipse(rim, 2, 2, 14, 14);
        g.DrawEllipse(inner, 5, 5, 8, 8);
    });

    public static readonly Bitmap Shield = CreateIcon(18, (g, s) =>
    {
        using var pen = new Pen(BattlefieldTheme.AccentBrass, 1.7f) { LineJoin = LineJoin.Round };
        var pts = new[]
        {
            new PointF(9, 2),
            new PointF(15, 4.5f),
            new PointF(14, 10.5f),
            new PointF(9, 16),
            new PointF(4, 10.5f),
            new PointF(3, 4.5f)
        };
        g.DrawPolygon(pen, pts);
    });

    public static readonly Bitmap Plus = CreateIcon(16, (g, s) =>
    {
        using var pen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pen, 8, 3, 8, 13);
        g.DrawLine(pen, 3, 8, 13, 8);
    });

    public static readonly Bitmap Refresh = CreateIcon(16, (g, s) =>
    {
        using var pen = new Pen(BattlefieldTheme.TextPrimary, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawArc(pen, 2.5f, 2.5f, 11, 11, -30, 295);
        g.DrawLine(pen, 12.5f, 5.2f, 13.8f, 2.2f);
        g.DrawLine(pen, 12.5f, 5.2f, 9.6f, 5.2f);
    });

    public static readonly Bitmap BackArrow = CreateIcon(16, (g, s) =>
    {
        using var pen = new Pen(BattlefieldTheme.TextPrimary, 1.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLine(pen, 13, 8, 3.5f, 8);
        g.DrawLine(pen, 7.5f, 4, 3.5f, 8);
        g.DrawLine(pen, 7.5f, 12, 3.5f, 8);
    });

    public static readonly Bitmap Check = CreateIcon(16, (g, s) =>
    {
        using var pen = new Pen(Color.White, 2.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLine(pen, 3, 8.5f, 6.5f, 12);
        g.DrawLine(pen, 6.5f, 12, 13, 4.5f);
    });

    public static readonly Bitmap Cross = CreateIcon(16, (g, s) =>
    {
        using var pen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pen, 4, 4, 12, 12);
        g.DrawLine(pen, 12, 4, 4, 12);
    });

    public static readonly Bitmap User = CreateIcon(18, (g, s) =>
    {
        using var pen = new Pen(BattlefieldTheme.AccentBrass, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawEllipse(pen, 6, 2.5f, 6, 6);
        g.DrawArc(pen, 3, 10, 12, 8, 180, 180);
    });

    public static readonly Bitmap Bot = CreateIcon(16, (g, s) =>
    {
        using var pen = new Pen(Color.White, 1.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawRectangle(pen, 3, 4.5f, 10, 8.5f);
        g.DrawLine(pen, 8, 2, 8, 4.5f);
        g.DrawEllipse(pen, 5.5f, 7.2f, 1.4f, 1.4f);
        g.DrawEllipse(pen, 9.2f, 7.2f, 1.4f, 1.4f);
        g.DrawLine(pen, 5.5f, 10.8f, 10.5f, 10.8f);
    });

    public static readonly Bitmap Send = CreateIcon(16, (g, s) =>
    {
        using var pen = new Pen(Color.White, 1.7f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        var pts = new[] { new PointF(2.5f, 3), new PointF(14, 8), new PointF(2.5f, 13), new PointF(5, 8) };
        g.DrawPolygon(pen, pts);
    });

    public static void ApplyButtonIcon(Button btn, Bitmap icon)
    {
        btn.Image = icon;
        btn.ImageAlign = ContentAlignment.MiddleLeft;
        btn.TextAlign = ContentAlignment.MiddleCenter;
        btn.TextImageRelation = TextImageRelation.ImageBeforeText;
        btn.Padding = new Padding(8, 0, 8, 0);
    }

    private static Bitmap CreateIcon(int size, Action<Graphics, int> draw)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        draw(g, size);
        return bmp;
    }
}

