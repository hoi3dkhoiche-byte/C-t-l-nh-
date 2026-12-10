using System.Drawing;
using System.Drawing.Drawing2D;

namespace ClientAPP;

public enum PieceKind
{
    Commander,    // Tư lệnh (*)
    Infantry,     // Bộ binh (B)
    Tank,         // Xe tăng (T)
    Militia,      // Dân quân tóc dài (D)
    Engineer,     // Công binh (C)
    Artillery,    // Pháo binh (P)
    AntiAir,      // Cao xạ (F)
    Rocket,       // Tên lửa (L)
    AirForce,     // Không quân (K)
    Warship,      // Hải quân (H)
    Headquarter   // Sở chỉ huy (S)
}

public class PieceView
{
    public string PieceId { get; set; } = "";
    public PieceKind Kind { get; set; } = PieceKind.Infantry;
    public string Side { get; set; } = "red"; // "red" or "blue"
    public int X { get; set; }
    public int Y { get; set; }
    public int Score { get; set; } = 10;
    public bool IsAlive { get; set; } = true;
    public string DisplayName { get; set; } = "Bộ Binh";
    public string Notation { get; set; } = "B";
    public bool IsHero { get; set; } = false; // Quân anh hùng (được cộng thêm 1 nấc đi/ăn và 10đ)
    public Point? AirportLocation { get; set; } // Vị trí sân bay ban đầu (đối với Không quân)

    public Color PrimaryColor => Side == "red" ? Color.FromArgb(192, 57, 43) : Color.FromArgb(41, 128, 185);
    public Color SecondaryColor => Side == "red" ? Color.FromArgb(146, 43, 33) : Color.FromArgb(27, 79, 114);
    public Color AccentColor => Side == "red" ? Color.FromArgb(231, 76, 60) : Color.FromArgb(52, 152, 219);

    public virtual void Draw(Graphics g, Rectangle rect)
    {
        DrawWithSkin(g, rect, InventoryService.Instance.EquippedSkinId);
    }

    public void DrawWithSkin(Graphics g, Rectangle rect, string skinId)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;

        switch (skinId)
        {
            case PieceSkinCatalog.CamoTacticalId:
                DrawCamoTacticalShell(g, rect);
                break;
            case PieceSkinCatalog.IroncladGoldId:
                DrawIroncladGoldShell(g, rect);
                break;
            case PieceSkinCatalog.ObsidianNeonId:
                DrawObsidianNeonShell(g, rect);
                break;
            default:
                DrawClassicShell(g, rect);
                break;
        }

        // 4. Vẽ biểu tượng quân cờ (Logo/Icon vector ở chính giữa quân)
        DrawPieceIcon(g, rect);

        // 5. Huy hiệu Quân Anh Hùng: khung vòng nguyệt quế màu vàng + ngôi sao ở giữa dưới
        if (IsHero)
        {
            DrawHeroLaurelWreath(g, rect);
        }
    }

    private void DrawClassicShell(Graphics g, Rectangle rect)
    {
        using (var shadowBrush = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
        {
            g.FillEllipse(shadowBrush, rect.X + 2, rect.Y + 3, rect.Width - 4, rect.Height - 4);
        }

        using (var path = new GraphicsPath())
        {
            path.AddEllipse(rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4);
            using (var gradientBrush = new LinearGradientBrush(rect, AccentColor, SecondaryColor, LinearGradientMode.ForwardDiagonal))
            {
                g.FillPath(gradientBrush, path);
            }

            Color rimColor = IsHero ? Color.FromArgb(241, 196, 15) : (Side == "red" ? Color.FromArgb(218, 165, 32) : Color.FromArgb(189, 195, 199));
            using (var borderPen = new Pen(rimColor, IsHero ? 2.5f : 2.0f))
            {
                g.DrawPath(borderPen, path);
            }
        }

        using (var innerPen = new Pen(Color.FromArgb(190, 255, 255, 255), 1.2f))
        {
            g.DrawEllipse(innerPen, rect.X + 5, rect.Y + 5, rect.Width - 10, rect.Height - 10);
        }
    }

    private void DrawCamoTacticalShell(Graphics g, Rectangle rect)
    {
        var shadowPoly = CreateRegularPolygon(rect, 6, -90f, 1.5f, 2.5f, -2f);
        using (var shadowBrush = new SolidBrush(Color.FromArgb(75, 0, 0, 0)))
        {
            g.FillPolygon(shadowBrush, shadowPoly);
        }

        var poly = CreateRegularPolygon(rect, 6, -90f, 0f, 0f, -2f);
        Color topCol = Side == "red" ? Color.FromArgb(148, 52, 44) : Color.FromArgb(46, 94, 128);
        Color botCol = Side == "red" ? Color.FromArgb(84, 34, 30) : Color.FromArgb(26, 52, 74);

        using (var path = new GraphicsPath())
        {
            path.AddPolygon(poly);
            using (var grad = new LinearGradientBrush(rect, topCol, botCol, LinearGradientMode.Vertical))
            {
                g.FillPath(grad, path);
            }

            // Diagonal camo tactical stripe
            var oldClip = g.Clip;
            g.SetClip(path, CombineMode.Intersect);
            using (var camoBrush = new SolidBrush(Color.FromArgb(45, 76, 92, 54)))
            {
                g.FillPolygon(camoBrush, new[]
                {
                    new PointF(rect.X, rect.Y + rect.Height * 0.35f),
                    new PointF(rect.Right, rect.Y + rect.Height * 0.12f),
                    new PointF(rect.Right, rect.Y + rect.Height * 0.50f),
                    new PointF(rect.X, rect.Y + rect.Height * 0.72f)
                });
            }
            g.Clip = oldClip;

            Color rim = IsHero ? Color.FromArgb(245, 204, 72) : Color.FromArgb(156, 186, 128);
            using (var borderPen = new Pen(rim, IsHero ? 2.4f : 1.9f) { LineJoin = LineJoin.Round })
            {
                g.DrawPolygon(borderPen, poly);
            }
        }

        var innerPoly = CreateRegularPolygon(rect, 6, -90f, 0f, 0f, -5.2f);
        using var innerPen = new Pen(Color.FromArgb(120, 220, 232, 205), 1f);
        g.DrawPolygon(innerPen, innerPoly);
    }

    private void DrawIroncladGoldShell(Graphics g, Rectangle rect)
    {
        var shadowPoly = CreateRegularPolygon(rect, 8, -67.5f, 1.5f, 2.8f, -2f);
        using (var shadowBrush = new SolidBrush(Color.FromArgb(85, 0, 0, 0)))
        {
            g.FillPolygon(shadowBrush, shadowPoly);
        }

        var poly = CreateRegularPolygon(rect, 8, -67.5f, 0f, 0f, -2f);
        Color topCol = Side == "red" ? Color.FromArgb(182, 48, 38) : Color.FromArgb(36, 108, 168);
        Color botCol = Side == "red" ? Color.FromArgb(98, 22, 18) : Color.FromArgb(18, 48, 84);

        using (var grad = new LinearGradientBrush(rect, topCol, botCol, LinearGradientMode.ForwardDiagonal))
        {
            g.FillPolygon(grad, poly);
        }

        Color brass = Color.FromArgb(238, 198, 86);
        using (var outerPen = new Pen(brass, IsHero ? 2.6f : 2.1f) { LineJoin = LineJoin.Round })
        {
            g.DrawPolygon(outerPen, poly);
        }

        var innerPoly = CreateRegularPolygon(rect, 8, -67.5f, 0f, 0f, -5f);
        using (var innerPen = new Pen(Color.FromArgb(170, 250, 224, 130), 1.1f))
        {
            g.DrawPolygon(innerPen, innerPoly);
        }

        // Brass corner rivets
        using var rivetBrush = new SolidBrush(Color.FromArgb(250, 228, 130));
        for (int i = 0; i < poly.Length; i += 2)
        {
            g.FillEllipse(rivetBrush, poly[i].X - 1.4f, poly[i].Y - 1.4f, 2.8f, 2.8f);
        }
    }

    private void DrawObsidianNeonShell(Graphics g, Rectangle rect)
    {
        var shadowPoly = CreateRegularPolygon(rect, 8, -67.5f, 1.5f, 2.8f, -2f);
        using (var shadowBrush = new SolidBrush(Color.FromArgb(95, 0, 0, 0)))
        {
            g.FillPolygon(shadowBrush, shadowPoly);
        }

        var poly = CreateRegularPolygon(rect, 8, -67.5f, 0f, 0f, -2f);
        Color neon = Side == "red" ? Color.FromArgb(255, 92, 82) : Color.FromArgb(64, 212, 255);
        Color coreTop = Side == "red" ? Color.FromArgb(52, 22, 26) : Color.FromArgb(18, 36, 52);
        Color coreBot = Color.FromArgb(16, 18, 22);

        using (var grad = new LinearGradientBrush(rect, coreTop, coreBot, LinearGradientMode.Vertical))
        {
            g.FillPolygon(grad, poly);
        }

        // Outer neon aura + crisp rim
        using (var glowPen = new Pen(Color.FromArgb(95, neon), 4.2f) { LineJoin = LineJoin.Round })
        {
            g.DrawPolygon(glowPen, poly);
        }
        using (var rimPen = new Pen(IsHero ? Color.FromArgb(250, 220, 90) : neon, 1.9f) { LineJoin = LineJoin.Round })
        {
            g.DrawPolygon(rimPen, poly);
        }

        var innerPoly = CreateRegularPolygon(rect, 8, -67.5f, 0f, 0f, -5.5f);
        using var innerPen = new Pen(Color.FromArgb(135, neon), 1f);
        g.DrawPolygon(innerPen, innerPoly);
    }

    private static PointF[] CreateRegularPolygon(Rectangle rect, int sides, float startDeg, float offsetX, float offsetY, float inset)
    {
        float cx = rect.X + rect.Width * 0.5f + offsetX;
        float cy = rect.Y + rect.Height * 0.5f + offsetY;
        float rx = Math.Max(4f, rect.Width * 0.5f + inset);
        float ry = Math.Max(4f, rect.Height * 0.5f + inset);

        var pts = new PointF[sides];
        for (int i = 0; i < sides; i++)
        {
            float rad = (startDeg + i * (360f / sides)) * (MathF.PI / 180f);
            pts[i] = new PointF(cx + MathF.Cos(rad) * rx, cy + MathF.Sin(rad) * ry);
        }
        return pts;
    }

    private void DrawHeroLaurelWreath(Graphics g, Rectangle rect)
    {
        float cx = rect.X + rect.Width / 2f;
        float cy = rect.Y + rect.Height / 2f;
        float radius = (Math.Min(rect.Width, rect.Height) - 13f) / 2f;
        if (radius <= 4f) return;

        Color goldYellow = Color.FromArgb(248, 228, 48);

        using var stemPen = new Pen(goldYellow, 1.1f);
        using var leafBrush = new SolidBrush(goldYellow);

        // Hai nhánh vòng nguyệt quế đối xứng trái/phải nằm gọn trong vòng tròn quân cờ
        RectangleF arcRect = new(cx - radius, cy - radius, radius * 2f, radius * 2f);
        g.DrawArc(stemPen, arcRect, 118f, 134f);  // Nhánh trái: từ dưới lên gần đỉnh
        g.DrawArc(stemPen, arcRect, 62f, -134f);  // Nhánh phải: từ dưới lên gần đỉnh

        // Vẽ các cặp lá chữ V đối xứng dọc theo 2 nhánh
        int pairCount = 9;
        for (int i = 0; i < pairCount; i++)
        {
            float t = i / (float)(pairCount - 1);
            double leftAngle = 122.0 + t * 124.0;
            // Tiếp tuyến hướng lên của nhánh trái = leftAngle + 90°, quy đổi sang RotateTransform (+90°) => leftAngle + 180°
            DrawLaurelLeafPair(g, cx, cy, radius, leftAngle, (float)(leftAngle + 180.0), leafBrush);

            double rightAngle = 58.0 - t * 124.0;
            // Tiếp tuyến hướng lên của nhánh phải = rightAngle - 90°, quy đổi sang RotateTransform (+90°) => rightAngle
            DrawLaurelLeafPair(g, cx, cy, radius, rightAngle, (float)rightAngle, leafBrush);
        }

        // Ngôi sao vàng nằm chính giữa khoảng trống 2 cuống lá phía dưới
        float starY = cy + radius * 0.96f;
        DrawStar(g, cx, starY, 4.2f, 1.8f, goldYellow);
    }

    private static void DrawLaurelLeafPair(Graphics g, float cx, float cy, float radius, double angleDeg, float forwardRotateDeg, Brush fill)
    {
        double rad = angleDeg * Math.PI / 180.0;
        float lx = cx + (float)(Math.Cos(rad) * radius);
        float ly = cy + (float)(Math.Sin(rad) * radius);

        foreach (float offset in new[] { -34f, 34f })
        {
            var state = g.Save();
            g.TranslateTransform(lx, ly);
            g.RotateTransform(forwardRotateDeg + offset);
            g.FillEllipse(fill, -1.2f, -4.2f, 2.4f, 4.4f);
            g.Restore(state);
        }
    }

    /// <summary>
    /// Vẽ quân cờ thu nhỏ (giữ nguyên tỉ lệ logo vector sắc nét)
    /// </summary>
    public void DrawScaled(Graphics g, Rectangle targetRect, string? skinId = null)
    {
        var state = g.Save();
        const float baseSize = 40f;
        g.TranslateTransform(targetRect.X, targetRect.Y);
        g.ScaleTransform(targetRect.Width / baseSize, targetRect.Height / baseSize);
        DrawWithSkin(g, new Rectangle(0, 0, (int)baseSize, (int)baseSize), skinId ?? InventoryService.Instance.EquippedSkinId);
        g.Restore(state);
    }

    private void DrawPieceIcon(Graphics g, Rectangle rect)
    {
        int cx = rect.X + rect.Width / 2;
        int cy = rect.Y + rect.Height / 2; // Căn chính xác giữa tâm quân cờ

        using var iconPen = new Pen(Color.White, 2.0f);
        using var iconBrush = new SolidBrush(Color.White);

        switch (Kind)
        {
            case PieceKind.Commander: // Ngôi sao Tư Lệnh lớn nổi bật
                DrawStar(g, cx, cy, 13, 6.5f, Color.FromArgb(255, 215, 0));
                break;

            case PieceKind.Infantry: // Mũ sắt Bộ Binh
                g.FillPie(iconBrush, cx - 10, cy - 8, 20, 16, 180, 180);
                g.DrawLine(iconPen, cx - 12, cy, cx + 12, cy);
                g.DrawLine(iconPen, cx - 5, cy + 3, cx + 5, cy + 3);
                break;

            case PieceKind.Tank: // Xe Tăng
                g.FillRectangle(iconBrush, cx - 11, cy - 1, 22, 7);
                g.FillEllipse(iconBrush, cx - 6, cy - 7, 12, 8);
                g.DrawLine(new Pen(Color.White, 2.5f), cx, cy - 3, cx + 13, cy - 5);
                // Bánh xích
                g.DrawEllipse(new Pen(Color.FromArgb(120, 0, 0, 0), 1.3f), cx - 9, cy, 5, 5);
                g.DrawEllipse(new Pen(Color.FromArgb(120, 0, 0, 0), 1.3f), cx - 2.5f, cy, 5, 5);
                g.DrawEllipse(new Pen(Color.FromArgb(120, 0, 0, 0), 1.3f), cx + 4, cy, 5, 5);
                break;

            case PieceKind.Militia: // Dân Quân Tóc Dài (Nón lá & dải tóc)
                Point[] hat = { new Point(cx, cy - 10), new Point(cx - 11, cy), new Point(cx + 11, cy) };
                g.FillPolygon(iconBrush, hat);
                // Dải tóc dài
                using (var hairPen = new Pen(Color.White, 2.2f))
                {
                    g.DrawArc(hairPen, cx + 2, cy, 7, 10, 270, 180);
                }
                break;

            case PieceKind.Engineer: // Công Binh (Cầu phao & sóng nước)
                g.DrawLine(new Pen(Color.White, 2.5f), cx - 11, cy - 3, cx + 11, cy - 3);
                g.DrawLine(iconPen, cx - 8, cy - 3, cx - 8, cy + 3);
                g.DrawLine(iconPen, cx, cy - 3, cx, cy + 3);
                g.DrawLine(iconPen, cx + 8, cy - 3, cx + 8, cy + 3);
                g.DrawArc(iconPen, cx - 10, cy + 2, 10, 5, 0, 180);
                g.DrawArc(iconPen, cx, cy + 2, 10, 5, 0, 180);
                break;

            case PieceKind.Artillery: // Pháo Binh (Nòng pháo dã chiến)
                g.FillEllipse(iconBrush, cx - 8, cy - 1, 8, 8); // Bánh xe
                g.DrawLine(new Pen(Color.White, 3f), cx - 6, cy + 1, cx + 11, cy - 8); // Nòng pháo
                g.DrawLine(iconPen, cx - 7, cy + 3, cx - 2, cy + 6); // Chân pháo
                break;

            case PieceKind.AntiAir: // Cao Xạ (Nòng pháo chĩa lên trời 55 độ)
                g.FillRectangle(iconBrush, cx - 8, cy + 2, 16, 5);
                g.DrawLine(new Pen(Color.White, 2.4f), cx - 3, cy + 2, cx + 6, cy - 9);
                g.DrawLine(new Pen(Color.White, 2.4f), cx + 1, cy + 2, cx + 10, cy - 9);
                break;

            case PieceKind.Rocket: // Dàn Tên Lửa Phòng Không
                g.FillRectangle(iconBrush, cx - 8, cy + 3, 16, 5);
                g.DrawLine(new Pen(Color.White, 3.5f), cx - 4, cy + 3, cx + 7, cy - 7);
                g.FillPolygon(iconBrush, new[] { new Point(cx + 9, cy - 9), new Point(cx + 4, cy - 6), new Point(cx + 6, cy - 11) });
                break;

            case PieceKind.AirForce: // Không Quân (Máy bay phản lực)
                Point[] plane = {
                    new Point(cx, cy - 10),
                    new Point(cx + 2, cy - 4),
                    new Point(cx + 11, cy + 1),
                    new Point(cx + 3, cy + 2),
                    new Point(cx + 4, cy + 7),
                    new Point(cx, cy + 5),
                    new Point(cx - 4, cy + 7),
                    new Point(cx - 3, cy + 2),
                    new Point(cx - 11, cy + 1),
                    new Point(cx - 2, cy - 4)
                };
                g.FillPolygon(iconBrush, plane);
                break;

            case PieceKind.Warship: // Tàu Chiến (Chiến hạm & sóng nước)
                Point[] ship = {
                    new Point(cx - 11, cy + 2),
                    new Point(cx + 9, cy + 2),
                    new Point(cx + 11, cy - 2),
                    new Point(cx - 9, cy - 2)
                };
                g.FillPolygon(iconBrush, ship);
                g.FillRectangle(iconBrush, cx - 4, cy - 7, 8, 5); // Đài chỉ huy
                g.DrawLine(iconPen, cx, cy - 7, cx, cy - 11); // Cột cờ/radar
                // Sóng nước
                g.DrawArc(iconPen, cx - 10, cy + 3, 10, 5, 0, 180);
                g.DrawArc(iconPen, cx, cy + 3, 10, 5, 0, 180);
                break;

            case PieceKind.Headquarter: // Sở Chỉ Huy (Lô cốt / Công sự)
                g.FillRectangle(iconBrush, cx - 10, cy - 2, 20, 10);
                g.FillRectangle(iconBrush, cx - 10, cy - 7, 5, 5);
                g.FillRectangle(iconBrush, cx - 2, cy - 7, 5, 5);
                g.FillRectangle(iconBrush, cx + 5, cy - 7, 5, 5);
                break;
        }
    }

    private static void DrawStar(Graphics g, float cx, float cy, float rOuter, float rInner, Color starColor)
    {
        PointF[] pts = new PointF[10];
        double step = Math.PI / 5;
        double startAngle = -Math.PI / 2;

        for (int i = 0; i < 10; i++)
        {
            double r = (i % 2 == 0) ? rOuter : rInner;
            double angle = startAngle + i * step;
            pts[i] = new PointF((float)(cx + r * Math.Cos(angle)), (float)(cy + r * Math.Sin(angle)));
        }

        using var brush = new SolidBrush(starColor);
        using var pen = new Pen(Color.FromArgb(200, 140, 0), 1.2f);
        g.FillPolygon(brush, pts);
        g.DrawPolygon(pen, pts);
    }
}
