using System.Drawing;
using System.Drawing.Drawing2D;

namespace ClientAPP;

public partial class BoardControl
{
    private void StartUnitMoveAnimation(PieceView piece, int fromX, int fromY, int toX, int toY, List<PieceView> carriedPieces, Action onComplete)
    {
        SelectedPiece = null;
        ValidMoves.Clear();
        currentAnimation = BoardAnimationType.UnitMove;
        currentAnimationDurationMs = piece.Kind switch
        {
            PieceKind.Infantry or PieceKind.Militia or PieceKind.Commander => 360,
            PieceKind.AntiAir or PieceKind.Engineer or PieceKind.Headquarter => 420,
            PieceKind.Tank or PieceKind.Rocket or PieceKind.Artillery or PieceKind.AirForce => 460,
            PieceKind.Warship => 480,
            _ => 400
        };
        isAnimatingExplosion = true;
        animationStartTime = DateTime.Now;
        explosionGridPos = null;
        blinkingFireRingPieces.Clear();
        animAttacker = piece;
        animFromGrid = new Point(fromX, fromY);
        animToGrid = new Point(toX, toY);
        animCarriedPieces = carriedPieces.ToList();
        animTargetPieces.Clear();
        animTargetKind = null;
        animImpactProgress = 1.0f;
        pendingPostExplosionAction = onComplete;
        StartBoardAnimation(isCombat: false);
        Invalidate();
    }

    private void StartUnitOccupyCaptureAnimation(PieceView attacker, int fromX, int fromY, int toX, int toY,
        List<PieceView> carriedPieces, List<PieceView> targets, PieceKind? targetKind, Action onComplete)
    {
        SelectedPiece = null;
        ValidMoves.Clear();
        currentAnimation = BoardAnimationType.UnitOccupyCapture;
        currentAnimationDurationMs = attacker.Kind switch
        {
            PieceKind.Commander or PieceKind.Infantry or PieceKind.Militia => 700,
            PieceKind.Engineer or PieceKind.Headquarter => 760,
            PieceKind.AntiAir => 820,
            PieceKind.Tank => 880,
            PieceKind.Warship => 900,
            PieceKind.Artillery => 950,
            PieceKind.Rocket => 980,
            _ => 750
        };
        animImpactProgress = attacker.Kind switch
        {
            PieceKind.Tank => 0.38f,
            PieceKind.Warship => 0.42f,
            PieceKind.AntiAir => 0.42f,
            PieceKind.Artillery => 0.50f,
            PieceKind.Rocket => 0.52f,
            _ => 0.55f
        };
        isAnimatingExplosion = true;
        animationStartTime = DateTime.Now;
        explosionGridPos = new Point(toX, toY);
        blinkingFireRingPieces.Clear();
        animAttacker = attacker;
        animFromGrid = new Point(fromX, fromY);
        animToGrid = new Point(toX, toY);
        animCarriedPieces = carriedPieces.ToList();
        animTargetPieces = targets.ToList();
        animTargetKind = targetKind;
        pendingPostExplosionAction = onComplete;
        StartBoardAnimation(isCombat: true);
        Invalidate();
    }

    private void StartAntiAirInterceptAnimation(PieceView attacker, int fromX, int fromY, int toX, int toY, List<PieceView> targets, Action onComplete)
    {
        SelectedPiece = null;
        ValidMoves.Clear();
        currentAnimation = BoardAnimationType.AntiAirIntercept;
        currentAnimationDurationMs = 1200;
        isAnimatingExplosion = true;
        animationStartTime = DateTime.Now;
        explosionGridPos = new Point(toX, toY);
        blinkingFireRingPieces = new List<PieceView> { attacker };
        animAttacker = attacker;
        animFromGrid = new Point(fromX, fromY);
        animToGrid = new Point(toX, toY);
        animCarriedPieces.Clear();
        animTargetPieces = targets.ToList();
        animTargetKind = targets.FirstOrDefault()?.Kind;
        animImpactProgress = 0.42f;
        pendingPostExplosionAction = onComplete;
        StartBoardAnimation(isCombat: true);
        Invalidate();
    }

    private static float EaseInOut(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float EaseOut(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float inv = 1f - t;
        return 1f - inv * inv;
    }

    private void DrawMovingPieceWithPassengers(Graphics g, PieceView mainPiece, List<PieceView> passengers,
        float cx, float cy, float scale = 1f, float shadowOffset = 0f)
    {
        int size = Math.Max(20, (int)(Math.Min(cellWidth, cellHeight) * 0.86f * scale));
        var rect = new Rectangle((int)(cx - size / 2f), (int)(cy - size / 2f), size, size);

        if (shadowOffset > 0.5f)
        {
            using var shadowBrush = new SolidBrush(Color.FromArgb(85, 0, 0, 0));
            g.FillEllipse(shadowBrush,
                rect.X + shadowOffset * 0.7f,
                rect.Y + shadowOffset,
                rect.Width * 0.92f,
                rect.Height * 0.92f);
        }

        if (passengers.Count > 0)
        {
            using var stackUnderPen = new Pen(Color.FromArgb(220, 243, 156, 18), 3f);
            g.DrawEllipse(stackUnderPen, rect.X - 2, rect.Y - 2, rect.Width + 4, rect.Height + 4);
        }

        if (Math.Abs(scale - 1f) > 0.01f)
        {
            mainPiece.DrawScaled(g, rect, GetSkinForSide(mainPiece.Side));
        }
        else
        {
            mainPiece.DrawWithSkin(g, rect, GetSkinForSide(mainPiece.Side));
        }

        if (passengers.Count > 0)
        {
            int miniSize = Math.Max(16, (int)(rect.Width * 0.52));
            for (int i = 0; i < passengers.Count; i++)
            {
                Rectangle miniRect = i switch
                {
                    0 => new Rectangle(rect.Right - miniSize + 5, rect.Top - 5, miniSize, miniSize),
                    1 => new Rectangle(rect.Right - miniSize + 5, rect.Bottom - miniSize + 5, miniSize, miniSize),
                    _ => new Rectangle(rect.Left - 5, rect.Top - 5, miniSize, miniSize)
                };
                passengers[i].DrawScaled(g, miniRect, GetSkinForSide(passengers[i].Side));
            }
        }
    }

    private static void DrawTrackMarks(Graphics g, PointF pFrom, PointF pCur, float spacing, float width, Color color, bool dashed)
    {
        float dx = pCur.X - pFrom.X;
        float dy = pCur.Y - pFrom.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist < 0.001f) return;

        float nx = -dy / dist;
        float ny = dx / dist;

        using var pen = new Pen(color, width);
        if (dashed)
        {
            pen.DashStyle = DashStyle.Dot;
        }

        foreach (float side in new[] { -spacing, spacing })
        {
            g.DrawLine(pen,
                pFrom.X + nx * side, pFrom.Y + ny * side,
                pCur.X + nx * side, pCur.Y + ny * side);
        }
    }

    private static void DrawWaterWake(Graphics g, PointF pFrom, PointF pCur, float progress)
    {
        float dx = pCur.X - pFrom.X;
        float dy = pCur.Y - pFrom.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist < 0.001f) return;

        float ux = dx / dist;
        float uy = dy / dist;
        float nx = -uy;
        float ny = ux;

        float wakeLen = Math.Min(dist, 46f);
        PointF tailCenter = new(pCur.X - ux * wakeLen, pCur.Y - uy * wakeLen);

        int wakeAlpha = Math.Clamp((int)(190 * (1f - progress * 0.35f)), 0, 255);
        using var wakePen = new Pen(Color.FromArgb(wakeAlpha, 235, 250, 255), 2.4f);
        g.DrawLine(wakePen, pCur, new PointF(tailCenter.X + nx * 13f, tailCenter.Y + ny * 13f));
        g.DrawLine(wakePen, pCur, new PointF(tailCenter.X - nx * 13f, tailCenter.Y - ny * 13f));

        for (int i = 1; i <= 4; i++)
        {
            float back = i * 9f;
            if (back > dist) break;
            float fx = pCur.X - ux * back;
            float fy = pCur.Y - uy * back;
            int fAlpha = Math.Clamp(165 - i * 32, 0, 255);
            float fr = 3.2f + i * 1.1f;
            using var foamPen = new Pen(Color.FromArgb(fAlpha, 190, 245, 255), 1.4f);
            g.DrawArc(foamPen, fx - fr, fy - fr, fr * 2, fr * 2, 0, 180);
        }
    }

    private static void DrawJetContrails(Graphics g, PointF pFrom, PointF pCur, float progress)
    {
        float dx = pCur.X - pFrom.X;
        float dy = pCur.Y - pFrom.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist < 0.001f) return;

        float nx = -dy / dist;
        float ny = dx / dist;

        int alpha = Math.Clamp((int)(155 * (1f - progress * 0.25f)), 0, 255);
        using var contrailPen = new Pen(Color.FromArgb(alpha, 240, 248, 255), 2.0f) { DashStyle = DashStyle.Dash };
        foreach (float offset in new[] { -7f, 7f })
        {
            g.DrawLine(contrailPen,
                pFrom.X + nx * offset, pFrom.Y + ny * offset,
                pCur.X + nx * offset, pCur.Y + ny * offset);
        }

        for (int i = 1; i <= 4; i++)
        {
            float frac = Math.Max(0f, 1f - i * 0.11f);
            float sx = pFrom.X + dx * frac;
            float sy = pFrom.Y + dy * frac;
            int pAlpha = Math.Clamp(135 - i * 26, 0, 255);
            float sr = 5.5f - i * 0.8f;
            using var puffBrush = new SolidBrush(Color.FromArgb(pAlpha, 235, 245, 255));
            g.FillEllipse(puffBrush, sx - sr, sy - sr, sr * 2, sr * 2);
        }
    }

    private static PointF EvalQuadBezier(PointF p0, PointF ctrl, PointF p1, float t)
    {
        float u = 1f - t;
        return new PointF(
            u * u * p0.X + 2f * u * t * ctrl.X + t * t * p1.X,
            u * u * p0.Y + 2f * u * t * ctrl.Y + t * t * p1.Y);
    }

    private void DrawParabolicProjectile(Graphics g, PointF pFrom, PointF pTo, float t, float arcHeight,
        Color trailColor, Color coreColor, bool thickSmoke)
    {
        t = Math.Clamp(t, 0f, 1f);
        PointF ctrl = new((pFrom.X + pTo.X) * 0.5f, Math.Min(pFrom.Y, pTo.Y) - arcHeight);

        PointF head = EvalQuadBezier(pFrom, ctrl, pTo, t);
        float tailStart = Math.Max(0f, t - 0.30f);

        int segments = 8;
        PointF prev = EvalQuadBezier(pFrom, ctrl, pTo, tailStart);
        for (int i = 1; i <= segments; i++)
        {
            float st = tailStart + (t - tailStart) * (i / (float)segments);
            PointF next = EvalQuadBezier(pFrom, ctrl, pTo, st);
            int sAlpha = Math.Clamp((int)(trailColor.A * (i / (float)segments)), 0, 255);
            using var segPen = new Pen(Color.FromArgb(sAlpha, trailColor), thickSmoke ? 4.5f : 3.2f);
            g.DrawLine(segPen, prev, next);
            prev = next;
        }

        if (thickSmoke)
        {
            for (int i = 1; i <= 4; i++)
            {
                float smokeT = Math.Max(0f, t - i * 0.06f);
                PointF sp = EvalQuadBezier(pFrom, ctrl, pTo, smokeT);
                int a = Math.Clamp(160 - i * 32, 0, 255);
                float r = 4.2f + i * 0.9f;
                using var smokeBrush = new SolidBrush(Color.FromArgb(a, 220, 220, 225));
                g.FillEllipse(smokeBrush, sp.X - r, sp.Y - r, r * 2, r * 2);
            }
        }

        using var coreBrush = new SolidBrush(coreColor);
        g.FillEllipse(coreBrush, head.X - 4.5f, head.Y - 4.5f, 9f, 9f);
    }

    private static void DrawMissileTrail(Graphics g, PointF pFrom, PointF pTo, float t, float curveHeight, Color smokeColor)
    {
        t = Math.Clamp(t, 0f, 1f);
        PointF ctrl = new((pFrom.X + pTo.X) * 0.5f + 16f, (pFrom.Y + pTo.Y) * 0.5f - curveHeight);
        PointF head = EvalQuadBezier(pFrom, ctrl, pTo, t);
        float tailStart = Math.Max(0f, t - 0.38f);

        PointF prev = EvalQuadBezier(pFrom, ctrl, pTo, tailStart);
        for (int i = 1; i <= 10; i++)
        {
            float st = tailStart + (t - tailStart) * (i / 10f);
            PointF next = EvalQuadBezier(pFrom, ctrl, pTo, st);
            int a = Math.Clamp((int)(220 * (i / 10f)), 0, 255);
            using var smokePen = new Pen(Color.FromArgb(a, smokeColor), 5.0f);
            g.DrawLine(smokePen, prev, next);
            prev = next;
        }

        for (int i = 1; i <= 5; i++)
        {
            float ptT = Math.Max(0f, t - i * 0.065f);
            PointF sp = EvalQuadBezier(pFrom, ctrl, pTo, ptT);
            int pAlpha = Math.Clamp(175 - i * 30, 0, 255);
            float sr = 4.5f + i * 1.1f;
            using var puffBrush = new SolidBrush(Color.FromArgb(pAlpha, smokeColor));
            g.FillEllipse(puffBrush, sp.X - sr, sp.Y - sr, sr * 2, sr * 2);
        }

        // Luồng lửa động cơ tên lửa & đầu đạn đỏ trắng
        PointF tailFlame = EvalQuadBezier(pFrom, ctrl, pTo, Math.Max(0f, t - 0.07f));
        using (var flamePen = new Pen(Color.FromArgb(245, 255, 130, 30), 4.0f))
        {
            g.DrawLine(flamePen, tailFlame, head);
        }
        using (var headBrush = new SolidBrush(Color.FromArgb(255, 255, 245, 190)))
        {
            g.FillEllipse(headBrush, head.X - 4.5f, head.Y - 4.5f, 9f, 9f);
        }
    }

    private static void DrawTracerBurst(Graphics g, PointF pFrom, PointF pTo, float t, int burstCount, Color color)
    {
        float dx = pTo.X - pFrom.X;
        float dy = pTo.Y - pFrom.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float nx = dist > 0.001f ? -dy / dist : 0f;
        float ny = dist > 0.001f ? dx / dist : 0f;

        for (int i = 0; i < burstCount; i++)
        {
            float startT = i * 0.18f;
            float span = 0.45f;
            float localT = (t - startT) / span;
            if (localT < 0f || localT > 1f) continue;

            float latOffset = (i % 2 == 0 ? -1f : 1f) * 3.5f;
            float headT = localT;
            float tailT = Math.Max(0f, localT - 0.28f);

            PointF head = new(pFrom.X + dx * headT + nx * latOffset, pFrom.Y + dy * headT + ny * latOffset);
            PointF tail = new(pFrom.X + dx * tailT + nx * latOffset, pFrom.Y + dy * tailT + ny * latOffset);

            using var outerPen = new Pen(Color.FromArgb(220, color), 3.2f);
            using var corePen = new Pen(Color.FromArgb(255, 255, 255, 230), 1.5f);
            g.DrawLine(outerPen, tail, head);
            g.DrawLine(corePen, tail, head);
        }
    }

    private void DrawWaterSplash(Graphics g, Point gridPos, float progress)
    {
        var pt = GridToScreen(gridPos.X, gridPos.Y);
        float baseSize = Math.Min(cellWidth, cellHeight);
        float fade = 1f - (float)Math.Pow(progress, 1.3);
        int alpha = Math.Clamp((int)(230 * fade), 0, 255);

        float ringR = baseSize * (0.22f + progress * 0.85f);
        using (var ripplePen = new Pen(Color.FromArgb(alpha, 160, 235, 255), 2.5f))
        {
            g.DrawEllipse(ripplePen, pt.X - ringR, pt.Y - ringR * 0.65f, ringR * 2f, ringR * 1.3f);
        }

        for (int i = -2; i <= 2; i++)
        {
            float spreadX = i * baseSize * 0.14f * (0.3f + progress);
            float heightY = baseSize * (0.55f - Math.Abs(i) * 0.08f) * (float)Math.Sin(Math.Clamp(progress, 0f, 1f) * Math.PI);
            float r = baseSize * 0.12f * (1f - progress * 0.4f);
            using var dropBrush = new SolidBrush(Color.FromArgb(alpha, 235, 252, 255));
            g.FillEllipse(dropBrush, pt.X + spreadX - r, pt.Y - heightY - r, r * 2, r * 2);
        }
    }

    private static void DrawFlakCloud(Graphics g, PointF center, float baseSize, float progress)
    {
        if (progress < 0f || progress > 1f) return;
        int alpha = Math.Clamp((int)(210 * (1f - progress)), 0, 255);
        float r = baseSize * (0.14f + progress * 0.22f);
        using var smokeBrush = new SolidBrush(Color.FromArgb(alpha, 60, 62, 68));
        g.FillEllipse(smokeBrush, center.X - r, center.Y - r, r * 2, r * 2);

        if (progress < 0.45f)
        {
            int fAlpha = Math.Clamp((int)(240 * (1f - progress / 0.45f)), 0, 255);
            DrawStarburst(g, Point.Round(center), 6, r * 0.85f, r * 0.35f, Color.FromArgb(fAlpha, 255, 200, 60));
        }
    }

    private void DrawUnitMove2D(Graphics g, PieceView piece, List<PieceView> carriedPieces, Point fromGrid, Point toGrid, float progress)
    {
        var pFrom = GridToScreen(fromGrid.X, fromGrid.Y);
        var pTo = GridToScreen(toGrid.X, toGrid.Y);
        float dx = pTo.X - pFrom.X;
        float dy = pTo.Y - pFrom.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float nx = dist > 0.001f ? -dy / dist : 0f;
        float ny = dist > 0.001f ? dx / dist : 0f;

        float t = piece.Kind is PieceKind.Tank or PieceKind.Artillery or PieceKind.Rocket or PieceKind.Warship
            ? EaseInOut(progress)
            : EaseOut(progress);

        float curX = pFrom.X + dx * t;
        float curY = pFrom.Y + dy * t;
        float scale = 1f;
        float shadowOffset = 0f;

        switch (piece.Kind)
        {
            case PieceKind.Infantry:
                curY -= MathF.Abs(MathF.Sin(t * MathF.PI * 3f)) * 5f;
                for (int i = 1; i <= 3; i++)
                {
                    float lag = Math.Max(0f, t - i * 0.12f);
                    float px = pFrom.X + dx * lag;
                    float py = pFrom.Y + dy * lag + 6f;
                    int a = Math.Clamp((int)(110 * (1f - progress) - i * 18), 0, 255);
                    using var dust = new SolidBrush(Color.FromArgb(a, 185, 165, 125));
                    g.FillEllipse(dust, px - 4, py - 3, 8, 6);
                }
                break;

            case PieceKind.Militia:
                float weave = MathF.Sin(t * MathF.PI * 2f) * 5.5f;
                curX += nx * weave;
                curY += ny * weave;
                for (int i = 1; i <= 3; i++)
                {
                    float lag = Math.Max(0f, t - i * 0.12f);
                    float lw = MathF.Sin(lag * MathF.PI * 2f) * 5.5f;
                    float px = pFrom.X + dx * lag + nx * lw;
                    float py = pFrom.Y + dy * lag + ny * lw;
                    int a = Math.Clamp((int)(115 * (1f - progress) - i * 20), 0, 255);
                    using var dust = new SolidBrush(Color.FromArgb(a, 120, 155, 95));
                    g.FillEllipse(dust, px - 4, py - 4, 8, 8);
                }
                break;

            case PieceKind.Commander:
                using (var cmdPen = new Pen(Color.FromArgb(Math.Clamp((int)(180 * (1f - progress * 0.5f)), 0, 255), 241, 196, 15), 2.2f) { DashStyle = DashStyle.Dash })
                {
                    g.DrawLine(cmdPen, pFrom, new PointF(curX, curY));
                }
                float auraR = Math.Min(cellWidth, cellHeight) * (0.48f + 0.08f * MathF.Sin(progress * MathF.PI));
                using (var auraPen = new Pen(Color.FromArgb(165, 255, 215, 0), 2.0f))
                {
                    g.DrawEllipse(auraPen, curX - auraR, curY - auraR, auraR * 2, auraR * 2);
                }
                break;

            case PieceKind.Engineer:
                DrawTrackMarks(g, pFrom, new PointF(curX, curY), 5.5f, 1.8f, Color.FromArgb(140, 110, 95, 70), dashed: true);
                if (Math.Min(fromGrid.Y, toGrid.Y) <= 5 && Math.Max(fromGrid.Y, toGrid.Y) >= 6)
                {
                    // Bắc cầu phao qua sông Triều Dương (giữa hàng 5 và hàng 6)
                    var riverA = GridToScreen(fromGrid.X, 5);
                    var riverB = GridToScreen(toGrid.X, 6);
                    PointF bridgeMid = new((riverA.X + riverB.X) * 0.5f, (riverA.Y + riverB.Y) * 0.5f);
                    int bAlpha = Math.Clamp((int)(210 * MathF.Sin(progress * MathF.PI)), 60, 220);
                    using var pontoonBrush = new SolidBrush(Color.FromArgb(bAlpha, 165, 115, 65));
                    using var pontoonPen = new Pen(Color.FromArgb(bAlpha, 240, 215, 160), 1.6f);
                    g.FillRectangle(pontoonBrush, bridgeMid.X - 11, bridgeMid.Y - 16, 22, 32);
                    g.DrawRectangle(pontoonPen, bridgeMid.X - 11, bridgeMid.Y - 16, 22, 32);
                }
                break;

            case PieceKind.Tank:
                DrawTrackMarks(g, pFrom, new PointF(curX, curY), 8.5f, 3.2f, Color.FromArgb(160, 75, 60, 45), dashed: true);
                if (dist > 0.001f)
                {
                    float exX = curX - (dx / dist) * 14f;
                    float exY = curY - (dy / dist) * 14f;
                    int exAlpha = Math.Clamp((int)(130 * (1f - progress * 0.4f)), 0, 255);
                    using var exhaust = new SolidBrush(Color.FromArgb(exAlpha, 80, 82, 85));
                    g.FillEllipse(exhaust, exX - 5, exY - 5, 10, 10);
                }
                break;

            case PieceKind.Artillery:
                DrawTrackMarks(g, pFrom, new PointF(curX, curY), 7.5f, 2.2f, Color.FromArgb(145, 95, 80, 60), dashed: false);
                break;

            case PieceKind.AntiAir:
                DrawTrackMarks(g, pFrom, new PointF(curX, curY), 7.0f, 2.0f, Color.FromArgb(135, 90, 95, 80), dashed: true);
                float radarR = Math.Min(cellWidth, cellHeight) * 0.52f;
                using (var radarPen = new Pen(Color.FromArgb(170, 46, 204, 113), 1.8f))
                {
                    g.DrawArc(radarPen, curX - radarR, curY - radarR, radarR * 2, radarR * 2, progress * 360f, 95f);
                }
                break;

            case PieceKind.Rocket:
                DrawTrackMarks(g, pFrom, new PointF(curX, curY), 9.0f, 2.8f, Color.FromArgb(150, 75, 78, 82), dashed: true);
                break;

            case PieceKind.AirForce:
                float alt = MathF.Sin(t * MathF.PI);
                scale = 1f + 0.18f * alt;
                shadowOffset = 4f + 10f * alt;
                DrawJetContrails(g, pFrom, new PointF(curX, curY), progress);
                break;

            case PieceKind.Warship:
                DrawWaterWake(g, pFrom, new PointF(curX, curY), progress);
                break;

            case PieceKind.Headquarter:
                float hqR = Math.Min(cellWidth, cellHeight) * 0.48f;
                using (var hqPen = new Pen(Color.FromArgb(170, 241, 196, 15), 2.2f))
                {
                    g.DrawEllipse(hqPen, curX - hqR, curY - hqR, hqR * 2, hqR * 2);
                }
                break;
        }

        DrawMovingPieceWithPassengers(g, piece, carriedPieces, curX, curY, scale, shadowOffset);
    }

    private void DrawUnitOccupyCapture2D(Graphics g, PieceView attacker, List<PieceView> carriedPieces,
        Point fromGrid, Point toGrid, PieceKind? targetKind, float progress)
    {
        var pFrom = GridToScreen(fromGrid.X, fromGrid.Y);
        var pTo = GridToScreen(toGrid.X, toGrid.Y);
        float dx = pTo.X - pFrom.X;
        float dy = pTo.Y - pFrom.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float baseSize = Math.Min(cellWidth, cellHeight);

        float curX = pFrom.X;
        float curY = pFrom.Y;
        float nx = dist > 0.001f ? -dy / dist : 0f;
        float ny = dist > 0.001f ? dx / dist : 0f;

        switch (attacker.Kind)
        {
            case PieceKind.Tank:
                if (progress <= 0.38f)
                {
                    float p1 = progress / 0.38f;
                    // Giật lùi nhẹ khi khai hỏa
                    float recoil = dist > 0.001f ? MathF.Sin(p1 * MathF.PI) * 4f : 0f;
                    curX = pFrom.X - (dist > 0.001f ? (dx / dist) * recoil : 0f);
                    curY = pFrom.Y - (dist > 0.001f ? (dy / dist) * recoil : 0f);

                    DrawStarburst(g, Point.Round(pFrom), 8, baseSize * 0.34f * (1f - p1 * 0.4f), baseSize * 0.14f,
                        Color.FromArgb(Math.Clamp((int)(240 * (1f - p1)), 0, 255), 255, 210, 60));

                    float shellT = Math.Clamp(p1 / 0.85f, 0f, 1f);
                    float tailT = Math.Max(0f, shellT - 0.35f);
                    PointF sh = new(pFrom.X + dx * shellT, pFrom.Y + dy * shellT);
                    PointF st = new(pFrom.X + dx * tailT, pFrom.Y + dy * tailT);
                    using var apPen = new Pen(Color.FromArgb(245, 255, 160, 40), 4.2f);
                    using var corePen = new Pen(Color.White, 1.8f);
                    g.DrawLine(apPen, st, sh);
                    g.DrawLine(corePen, st, sh);
                }
                else
                {
                    float p2 = EaseInOut((progress - 0.38f) / 0.62f);
                    curX = pFrom.X + dx * p2;
                    curY = pFrom.Y + dy * p2;
                    DrawTrackMarks(g, pFrom, new PointF(curX, curY), 8.5f, 3.2f, Color.FromArgb(165, 75, 60, 45), dashed: true);
                    DrawExplosion2D(g, toGrid, (progress - 0.38f) / 0.62f, "XUNG KÍCH TĂNG!");
                }
                break;

            case PieceKind.Artillery:
                if (progress <= 0.50f)
                {
                    float p1 = progress / 0.50f;
                    float recoil = MathF.Sin(Math.Min(p1 * 2f, 1f) * MathF.PI) * 5f;
                    curX = pFrom.X - (dist > 0.001f ? (dx / dist) * recoil : 0f);
                    curY = pFrom.Y - (dist > 0.001f ? (dy / dist) * recoil : 0f);
                    DrawParabolicProjectile(g, pFrom, pTo, p1, Math.Max(42f, dist * 0.35f),
                        Color.FromArgb(225, 255, 140, 30), Color.FromArgb(255, 255, 235, 160), thickSmoke: true);
                }
                else
                {
                    float p2 = EaseInOut((progress - 0.50f) / 0.50f);
                    curX = pFrom.X + dx * p2;
                    curY = pFrom.Y + dy * p2;
                    DrawTrackMarks(g, pFrom, new PointF(curX, curY), 7.5f, 2.2f, Color.FromArgb(145, 95, 80, 60), dashed: false);
                    DrawExplosion2D(g, toGrid, (progress - 0.50f) / 0.50f, "PHÁO KÍCH!");
                }
                break;

            case PieceKind.Rocket:
                if (progress <= 0.52f)
                {
                    float p1 = progress / 0.52f;
                    DrawStarburst(g, Point.Round(pFrom), 8, baseSize * 0.36f * (1f - p1 * 0.5f), baseSize * 0.16f,
                        Color.FromArgb(Math.Clamp((int)(220 * (1f - p1)), 0, 255), 255, 160, 50));
                    DrawMissileTrail(g, pFrom, pTo, p1, Math.Max(32f, dist * 0.28f), Color.FromArgb(230, 235, 240, 245));
                }
                else
                {
                    float p2 = EaseInOut((progress - 0.52f) / 0.48f);
                    curX = pFrom.X + dx * p2;
                    curY = pFrom.Y + dy * p2;
                    DrawTrackMarks(g, pFrom, new PointF(curX, curY), 9.0f, 2.8f, Color.FromArgb(150, 75, 78, 82), dashed: true);
                    DrawExplosion2D(g, toGrid, (progress - 0.52f) / 0.48f, "TÊN LỬA!");
                }
                break;

            case PieceKind.Warship:
                bool torpedoMode = targetKind == PieceKind.Warship;
                if (progress <= 0.42f)
                {
                    float p1 = progress / 0.42f;
                    if (torpedoMode)
                    {
                        float torpT = p1;
                        PointF head = new(pFrom.X + dx * torpT, pFrom.Y + dy * torpT);
                        using var foamPen = new Pen(Color.FromArgb(220, 215, 250, 255), 4.0f) { DashStyle = DashStyle.Dot };
                        using var torpBrush = new SolidBrush(Color.FromArgb(255, 45, 75, 95));
                        g.DrawLine(foamPen, pFrom, head);
                        g.FillEllipse(torpBrush, head.X - 4, head.Y - 4, 8, 8);
                    }
                    else
                    {
                        DrawParabolicProjectile(g, pFrom, pTo, p1, Math.Max(32f, dist * 0.25f),
                            Color.FromArgb(220, 255, 165, 50), Color.FromArgb(255, 255, 245, 180), thickSmoke: true);
                    }
                }
                else
                {
                    float p2 = EaseInOut((progress - 0.42f) / 0.58f);
                    curX = pFrom.X + dx * p2;
                    curY = pFrom.Y + dy * p2;
                    DrawWaterWake(g, pFrom, new PointF(curX, curY), p2);
                    if (torpedoMode)
                    {
                        DrawWaterSplash(g, toGrid, (progress - 0.42f) / 0.58f);
                    }
                    DrawExplosion2D(g, toGrid, (progress - 0.42f) / 0.58f, torpedoMode ? "NGƯ LÔI!" : "HẢI PHÁO!");
                }
                break;

            case PieceKind.AntiAir:
                if (progress <= 0.42f)
                {
                    float p1 = progress / 0.42f;
                    DrawTracerBurst(g, pFrom, pTo, p1, 3, Color.FromArgb(255, 215, 60));
                }
                else
                {
                    float p2 = EaseOut((progress - 0.42f) / 0.58f);
                    curX = pFrom.X + dx * p2;
                    curY = pFrom.Y + dy * p2;
                    DrawTrackMarks(g, pFrom, new PointF(curX, curY), 7.0f, 2.0f, Color.FromArgb(135, 90, 95, 80), dashed: true);
                    DrawExplosion2D(g, toGrid, (progress - 0.42f) / 0.58f, "HẠ NÒNG BẮN THẲNG!");
                }
                break;

            case PieceKind.Infantry:
                if (progress <= 0.58f)
                {
                    float p1 = EaseOut(progress / 0.58f);
                    curX = pFrom.X + dx * p1;
                    curY = pFrom.Y + dy * p1 - MathF.Abs(MathF.Sin(p1 * MathF.PI * 2f)) * 4f;
                    DrawTracerBurst(g, new PointF(curX, curY), pTo, p1, 3, Color.FromArgb(255, 195, 50));
                }
                else
                {
                    curX = pTo.X;
                    curY = pTo.Y;
                    float expP = (progress - 0.58f) / 0.42f;
                    if (expP < 0.45f)
                    {
                        using var slashPen = new Pen(Color.FromArgb(235, 240, 248, 255), 3.0f);
                        g.DrawLine(slashPen, pTo.X - 14, pTo.Y - 14, pTo.X + 14, pTo.Y + 14);
                    }
                    DrawExplosion2D(g, toGrid, expP, "XUNG PHONG!");
                }
                break;

            case PieceKind.Militia:
                if (progress <= 0.55f)
                {
                    float p1 = EaseOut(progress / 0.55f);
                    float weave = MathF.Sin(p1 * MathF.PI * 2f) * 6f;
                    curX = pFrom.X + dx * p1 + nx * weave;
                    curY = pFrom.Y + dy * p1 + ny * weave;
                    DrawTracerBurst(g, new PointF(curX, curY), pTo, p1, 3, Color.FromArgb(120, 230, 120));
                }
                else
                {
                    curX = pTo.X;
                    curY = pTo.Y;
                    DrawExplosion2D(g, toGrid, (progress - 0.55f) / 0.45f, "PHỤC KÍCH!");
                }
                break;

            case PieceKind.Engineer:
                if (progress <= 0.45f)
                {
                    float p1 = EaseOut(progress / 0.45f);
                    curX = pFrom.X + dx * p1;
                    curY = pFrom.Y + dy * p1;
                    DrawTrackMarks(g, pFrom, new PointF(curX, curY), 5.5f, 1.8f, Color.FromArgb(140, 110, 95, 70), dashed: true);
                }
                else if (progress <= 0.56f)
                {
                    curX = pTo.X;
                    curY = pTo.Y;
                    bool blink = ((int)(progress * 40)) % 2 == 0;
                    using var satchelBrush = new SolidBrush(blink ? Color.FromArgb(255, 231, 76, 60) : Color.FromArgb(255, 241, 196, 15));
                    g.FillRectangle(satchelBrush, pTo.X + 8, pTo.Y + 4, 10, 8);
                }
                else
                {
                    curX = pTo.X;
                    curY = pTo.Y;
                    DrawExplosion2D(g, toGrid, (progress - 0.56f) / 0.44f, "BỘC PHÁ!");
                }
                break;

            case PieceKind.Commander:
                if (progress <= 0.55f)
                {
                    float p1 = EaseOut(progress / 0.55f);
                    curX = pFrom.X + dx * p1;
                    curY = pFrom.Y + dy * p1;
                    using var cmdPen = new Pen(Color.FromArgb(200, 255, 215, 0), 2.5f);
                    g.DrawLine(cmdPen, pFrom, new PointF(curX, curY));
                }
                else
                {
                    curX = pTo.X;
                    curY = pTo.Y;
                    DrawExplosion2D(g, toGrid, (progress - 0.55f) / 0.45f, "TƯ LỆNH ĐỘT KÍCH!");
                }
                break;

            default:
                float defP = EaseOut(Math.Min(progress / 0.55f, 1f));
                curX = pFrom.X + dx * defP;
                curY = pFrom.Y + dy * defP;
                if (progress >= 0.55f)
                {
                    DrawExplosion2D(g, toGrid, (progress - 0.55f) / 0.45f, "PHẢN CÔNG!");
                }
                break;
        }

        DrawMovingPieceWithPassengers(g, attacker, carriedPieces, curX, curY);
    }

    private void DrawUnitRangedShot2D(Graphics g, PieceView attacker, Point fromGrid, Point toGrid, PieceKind? targetKind, float progress)
    {
        var pFrom = GridToScreen(fromGrid.X, fromGrid.Y);
        var pTo = GridToScreen(toGrid.X, toGrid.Y);
        float dx = pTo.X - pFrom.X;
        float dy = pTo.Y - pFrom.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float baseSize = Math.Min(cellWidth, cellHeight);
        bool targetAtSea = IsSea(toGrid.X);

        if (progress <= 0.45f)
        {
            float muzzleT = progress / 0.45f;
            int mAlpha = Math.Clamp((int)(240 * (1f - muzzleT)), 0, 255);
            float recoilR = baseSize * (0.35f + muzzleT * 0.42f);
            using var recoilPen = new Pen(Color.FromArgb(mAlpha, 255, 200, 60), 2.4f);
            g.DrawEllipse(recoilPen, pFrom.X - recoilR, pFrom.Y - recoilR, recoilR * 2, recoilR * 2);
            DrawStarburst(g, pFrom, 8, baseSize * 0.34f * (1f - muzzleT * 0.5f), baseSize * 0.15f, Color.FromArgb(mAlpha, 255, 220, 80));
        }

        string msg = "TRÚNG ĐÍCH!";
        if (progress <= 0.42f)
        {
            float projT = Math.Clamp(progress / 0.40f, 0f, 1f);
            switch (attacker.Kind)
            {
                case PieceKind.Artillery:
                    DrawParabolicProjectile(g, pFrom, pTo, projT, Math.Max(46f, dist * 0.38f),
                        Color.FromArgb(230, 255, 130, 30), Color.FromArgb(255, 255, 240, 170), thickSmoke: true);
                    break;
                case PieceKind.Rocket:
                    DrawMissileTrail(g, pFrom, pTo, projT, Math.Max(34f, dist * 0.28f), Color.FromArgb(230, 235, 240, 245));
                    break;
                case PieceKind.Warship:
                    float nx = dist > 0.001f ? -dy / dist : 0f;
                    float ny = dist > 0.001f ? dx / dist : 0f;
                    foreach (float s in new[] { -4f, 4f })
                    {
                        DrawParabolicProjectile(g,
                            new PointF(pFrom.X + nx * s, pFrom.Y + ny * s),
                            new PointF(pTo.X + nx * s * 0.5f, pTo.Y + ny * s * 0.5f),
                            projT, Math.Max(30f, dist * 0.24f),
                            Color.FromArgb(215, 255, 175, 50), Color.White, thickSmoke: false);
                    }
                    break;
                case PieceKind.AntiAir:
                    DrawTracerBurst(g, pFrom, pTo, projT, 4, Color.FromArgb(255, 210, 60));
                    break;
                case PieceKind.Infantry:
                case PieceKind.Militia:
                    DrawTracerBurst(g, pFrom, pTo, projT, 3, Color.FromArgb(255, 195, 50));
                    break;
                case PieceKind.Engineer:
                    DrawParabolicProjectile(g, pFrom, pTo, projT, Math.Max(22f, dist * 0.20f),
                        Color.FromArgb(210, 231, 76, 60), Color.FromArgb(255, 255, 220, 80), thickSmoke: true);
                    break;
                default:
                    float tailT = Math.Max(0f, projT - 0.35f);
                    PointF headPt = new(pFrom.X + dx * projT, pFrom.Y + dy * projT);
                    PointF tailPt = new(pFrom.X + dx * tailT, pFrom.Y + dy * tailT);
                    using (var apPen = new Pen(Color.FromArgb(235, 255, 140, 30), 4.2f))
                    using (var corePen = new Pen(Color.FromArgb(255, 255, 255, 220), 2.0f))
                    {
                        g.DrawLine(apPen, tailPt, headPt);
                        g.DrawLine(corePen, tailPt, headPt);
                    }
                    break;
            }
        }

        msg = attacker.Kind switch
        {
            PieceKind.Artillery => "PHÁO KÍCH!",
            PieceKind.Rocket => "PHÓNG TÊN LỬA!",
            PieceKind.Tank => "PHÁO TĂNG!",
            PieceKind.Warship => targetKind == PieceKind.Warship ? "HẢI CHIẾN!" : "HẢI PHÁO!",
            PieceKind.AntiAir => "CAO XẠ!",
            PieceKind.Infantry or PieceKind.Militia => "XẠ KÍCH!",
            PieceKind.Engineer => "BỘC PHÁ!",
            _ => "HỎA LỰC!"
        };

        if (progress >= 0.40f)
        {
            float expProg = Math.Clamp((progress - 0.40f) / 0.60f, 0f, 1f);
            if (targetAtSea)
            {
                DrawWaterSplash(g, toGrid, expProg);
            }
            DrawExplosion2D(g, toGrid, expProg, msg);
        }
    }

    private void DrawAntiAirIntercept2D(Graphics g, PieceView attacker, Point fromGrid, Point toGrid, float progress)
    {
        var pFrom = GridToScreen(fromGrid.X, fromGrid.Y);
        var pTo = GridToScreen(toGrid.X, toGrid.Y);
        float dx = pTo.X - pFrom.X;
        float dy = pTo.Y - pFrom.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float baseSize = Math.Min(cellWidth, cellHeight);

        if (progress <= 0.44f)
        {
            float t = Math.Clamp(progress / 0.42f, 0f, 1f);
            if (attacker.Kind == PieceKind.Rocket)
            {
                DrawMissileTrail(g, pFrom, pTo, t, Math.Max(30f, dist * 0.28f), Color.FromArgb(235, 240, 248, 255));
            }
            else if (attacker.Kind == PieceKind.Warship)
            {
                float nx = dist > 0.001f ? -dy / dist : 0f;
                float ny = dist > 0.001f ? dx / dist : 0f;
                DrawTracerBurst(g, new PointF(pFrom.X + nx * 4f, pFrom.Y + ny * 4f), pTo, t, 4, Color.FromArgb(120, 230, 255));
                DrawTracerBurst(g, new PointF(pFrom.X - nx * 4f, pFrom.Y - ny * 4f), pTo, t, 4, Color.FromArgb(255, 220, 70));
            }
            else
            {
                DrawTracerBurst(g, pFrom, pTo, t, 5, Color.FromArgb(255, 220, 70));
            }
        }

        // Các cụm đạn nổ cao xạ (flak) quanh mục tiêu trên không
        if (progress >= 0.25f)
        {
            float flakT = Math.Clamp((progress - 0.25f) / 0.55f, 0f, 1f);
            DrawFlakCloud(g, new PointF(pTo.X - 14f, pTo.Y - 12f), baseSize, flakT);
            DrawFlakCloud(g, new PointF(pTo.X + 15f, pTo.Y - 6f), baseSize, Math.Max(0f, flakT - 0.15f));
            DrawFlakCloud(g, new PointF(pTo.X + 2f, pTo.Y + 13f), baseSize, Math.Max(0f, flakT - 0.25f));
        }

        if (progress >= 0.42f)
        {
            float expProg = Math.Clamp((progress - 0.42f) / 0.58f, 0f, 1f);
            string label = attacker.Kind switch
            {
                PieceKind.Rocket => "TÊN LỬA PHÒNG KHÔNG!",
                PieceKind.Warship => "PHÒNG KHÔNG HẠM TÀU!",
                _ => "PHÒNG KHÔNG BẮN HẠ!"
            };
            DrawExplosion2D(g, toGrid, expProg, label);
        }
    }

    private void DrawFireRingShootDown2D(Graphics g, PieceView? plane, Point fromGrid, Point edgeGrid, List<PieceView> defenders, float progress)
    {
        var pFrom = GridToScreen(fromGrid.X, fromGrid.Y);
        var pEdge = GridToScreen(edgeGrid.X, edgeGrid.Y);
        float baseSize = Math.Min(cellWidth, cellHeight);

        // 1. Máy bay bay từ ô xuất phát đến rìa vành đai lửa (0.00 -> 0.46)
        if (progress <= 0.46f)
        {
            float tFly = EaseOut(Math.Clamp(progress / 0.34f, 0f, 1f));
            float curX = pFrom.X + (pEdge.X - pFrom.X) * tFly;
            float curY = pFrom.Y + (pEdge.Y - pFrom.Y) * tFly;

            using (var pathPen = new Pen(Color.FromArgb(135, 248, 113, 113), 2.0f) { DashStyle = DashStyle.Dash })
            {
                g.DrawLine(pathPen, pFrom, new PointF(curX, curY));
            }

            float scale = 1.08f;
            if (progress > 0.34f)
            {
                // Khi chạm vành đai lửa, máy bay chao đảo nhẹ trước khi phát nổ
                float hitT = Math.Clamp((progress - 0.34f) / 0.12f, 0f, 1f);
                curX += MathF.Sin(hitT * 42f) * 3.5f;
                curY += MathF.Cos(hitT * 36f) * 2.5f;
                scale = 1.08f - 0.18f * hitT;
            }

            if (plane != null)
            {
                int size = Math.Max(20, (int)(baseSize * 0.86f * scale));
                using (var shadowBrush = new SolidBrush(Color.FromArgb(80, 0, 0, 0)))
                {
                    g.FillEllipse(shadowBrush, curX - size * 0.42f + 4f, curY - size * 0.42f + 8f, size * 0.84f, size * 0.84f);
                }
                var rect = new Rectangle((int)(curX - size / 2f), (int)(curY - size / 2f), size, size);
                plane.DrawWithSkin(g, rect, GetSkinForSide(plane.Side));
            }
        }

        // 2. Ngay khi máy bay chạm vành đai lửa (0.24 -> 0.48), các đơn vị giữ vành đai lửa đồng loạt khai hỏa bắn rơi máy bay
        if (progress >= 0.24f && progress <= 0.48f)
        {
            float fireT = Math.Clamp((progress - 0.24f) / 0.24f, 0f, 1f);
            foreach (var defender in defenders)
            {
                var pDef = GridToScreen(defender.X, defender.Y);
                float dx = pEdge.X - pDef.X;
                float dy = pEdge.Y - pDef.Y;
                float dist = MathF.Sqrt(dx * dx + dy * dy);

                if (defender.Kind == PieceKind.Rocket)
                {
                    DrawMissileTrail(g, pDef, pEdge, fireT, Math.Max(28f, dist * 0.26f), Color.FromArgb(235, 240, 248, 255));
                }
                else if (defender.Kind == PieceKind.Warship)
                {
                    float nx = dist > 0.001f ? -dy / dist : 0f;
                    float ny = dist > 0.001f ? dx / dist : 0f;
                    DrawTracerBurst(g, new PointF(pDef.X + nx * 4f, pDef.Y + ny * 4f), pEdge, fireT, 4, Color.FromArgb(120, 230, 255));
                    DrawTracerBurst(g, new PointF(pDef.X - nx * 4f, pDef.Y - ny * 4f), pEdge, fireT, 4, Color.FromArgb(255, 220, 70));
                }
                else
                {
                    DrawTracerBurst(g, pDef, pEdge, fireT, 5, Color.FromArgb(255, 220, 70));
                }
            }
        }

        // 3. Cụm đạn nổ cao xạ (flak) quanh ô rìa vành đai lửa (0.32 -> 0.68)
        if (progress >= 0.32f && progress <= 0.68f)
        {
            float flakT = Math.Clamp((progress - 0.32f) / 0.36f, 0f, 1f);
            DrawFlakCloud(g, new PointF(pEdge.X - 14f, pEdge.Y - 12f), baseSize, flakT);
            DrawFlakCloud(g, new PointF(pEdge.X + 15f, pEdge.Y - 6f), baseSize, Math.Max(0f, flakT - 0.15f));
            DrawFlakCloud(g, new PointF(pEdge.X + 2f, pEdge.Y + 13f), baseSize, Math.Max(0f, flakT - 0.25f));
        }

        // 4. Vụ nổ bắn hạ máy bay tại rìa vành đai lửa (0.46 -> 1.00)
        if (progress >= 0.46f)
        {
            float expProg = Math.Clamp((progress - 0.46f) / 0.54f, 0f, 1f);
            string label = defenders.FirstOrDefault()?.Kind switch
            {
                PieceKind.Rocket => "TÊN LỬA BẮN HẠ!",
                PieceKind.Warship => "HẠM TÀU BẮN HẠ!",
                _ => "VÀNH ĐAI LỬA BẮN HẠ!"
            };
            DrawExplosion2D(g, edgeGrid, expProg, label);
        }
    }

    private void StartHeroPromotionAnimation(List<PieceView> promotedPieces, Action onComplete)
    {
        SelectedPiece = null;
        ValidMoves.Clear();
        currentAnimation = BoardAnimationType.HeroPromotion;
        currentAnimationDurationMs = 1350;
        isAnimatingExplosion = true;
        animationStartTime = DateTime.Now;
        explosionGridPos = null;
        blinkingFireRingPieces.Clear();
        animAttacker = null;
        animCarriedPieces.Clear();
        animTargetPieces.Clear();
        animHeroPromotedPieces = promotedPieces.Distinct().ToList();
        animExecutionShooters.Clear();
        animTargetKind = null;
        animImpactProgress = 1.0f;
        pendingPostExplosionAction = onComplete;
        StartBoardAnimation(isCombat: true);
        Invalidate();
    }

    private void StartCommanderExecutionAnimation(List<PieceView> shooters, PieceView victimCmd, Action onComplete)
    {
        SelectedPiece = null;
        ValidMoves.Clear();
        currentAnimation = BoardAnimationType.CommanderCheckExecution;
        currentAnimationDurationMs = 1400;
        isAnimatingExplosion = true;
        animationStartTime = DateTime.Now;
        explosionGridPos = new Point(victimCmd.X, victimCmd.Y);
        blinkingFireRingPieces.Clear();
        animAttacker = shooters.FirstOrDefault();
        if (animAttacker != null)
        {
            animFromGrid = new Point(animAttacker.X, animAttacker.Y);
        }
        animToGrid = new Point(victimCmd.X, victimCmd.Y);
        animCarriedPieces.Clear();
        animTargetPieces = new List<PieceView> { victimCmd };
        animHeroPromotedPieces.Clear();
        animExecutionShooters = shooters.ToList();
        animTargetKind = PieceKind.Commander;
        animImpactProgress = 0.45f;
        pendingPostExplosionAction = onComplete;
        StartBoardAnimation(isCombat: true);
        Invalidate();
    }

    private (PointF Center, float Size) GetPieceVisualCenterAndSize(PieceView piece)
    {
        var rect = GetPieceRect(piece.X, piece.Y);
        var group = GetPiecesAt(piece.X, piece.Y);
        if (group.Count <= 1)
        {
            return (new PointF(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f), Math.Min(rect.Width, rect.Height));
        }

        var mainPiece = GetPrimaryCarrierInGroup(group);
        if (piece == mainPiece)
        {
            return (new PointF(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f), Math.Min(rect.Width, rect.Height));
        }

        var passengers = group.Where(p => p != mainPiece).ToList();
        int idx = passengers.IndexOf(piece);
        int miniSize = Math.Max(18, (int)(rect.Width * 0.52));
        Rectangle miniRect = idx switch
        {
            0 => new Rectangle(rect.Right - miniSize + 5, rect.Top - 5, miniSize, miniSize),
            1 => new Rectangle(rect.Right - miniSize + 5, rect.Bottom - miniSize + 5, miniSize, miniSize),
            _ => new Rectangle(rect.Left - 5, rect.Top - 5, miniSize, miniSize)
        };
        return (new PointF(miniRect.X + miniRect.Width / 2f, miniRect.Y + miniRect.Height / 2f), miniSize);
    }

    private static float EaseOutBack(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float tm1 = t - 1f;
        return 1f + c3 * tm1 * tm1 * tm1 + c1 * tm1 * tm1;
    }

    private void DrawHeroPromotion2D(Graphics g, List<PieceView> promotedPieces, float progress)
    {
        float minBadgeSize = Math.Min(cellWidth, cellHeight) * 0.72f;

        foreach (var piece in promotedPieces)
        {
            if (!piece.IsAlive) continue;

            var (center, rawSize) = GetPieceVisualCenterAndSize(piece);
            float cx = center.X;
            float cy = center.Y;
            float badgeSize = Math.Max(rawSize, minBadgeSize);
            float radius = Math.Max(10f, (badgeSize - 10f) / 2f);

            // 1. Luồng hào quang xoay & sóng xung kích vàng rực (0.0 -> 0.88)
            if (progress <= 0.88f)
            {
                float auraT = progress / 0.88f;
                int auraAlpha = Math.Clamp((int)(160 * MathF.Sin(auraT * MathF.PI)), 0, 255);
                float rayR = badgeSize * (0.72f + 0.18f * MathF.Sin(auraT * MathF.PI));
                float baseAngle = progress * 1.8f;

                using var rayBrush = new SolidBrush(Color.FromArgb(auraAlpha, 255, 224, 90));
                for (int i = 0; i < 8; i++)
                {
                    double a = baseAngle + i * (Math.PI / 4.0);
                    double spread = 0.13;
                    PointF[] tri =
                    {
                        new(cx, cy),
                        new(cx + (float)Math.Cos(a - spread) * rayR, cy + (float)Math.Sin(a - spread) * rayR),
                        new(cx + (float)Math.Cos(a + spread) * rayR, cy + (float)Math.Sin(a + spread) * rayR)
                    };
                    g.FillPolygon(rayBrush, tri);
                }

                float ringR = badgeSize * (0.48f + auraT * 0.45f);
                int ringAlpha = Math.Clamp((int)(220 * (1f - auraT)), 0, 255);
                using var ringPen = new Pen(Color.FromArgb(ringAlpha, 255, 215, 0), 2.5f);
                g.DrawEllipse(ringPen, cx - ringR, cy - ringR, ringR * 2f, ringR * 2f);
            }

            // 2. Hai nhánh vòng nguyệt quế vàng bay từ 2 bên vào khóa chặt (0.10 -> 0.62, giữ khóa đến 1.0)
            if (progress >= 0.10f)
            {
                float wreathT = Math.Clamp((progress - 0.10f) / 0.50f, 0f, 1f);
                float easeW = EaseOutBack(wreathT);
                float inv = 1f - wreathT;
                float slideX = 28f * (1f - easeW);
                float wreathScale = 1f + 0.50f * Math.Max(0f, 1f - easeW * 0.92f);
                float tiltDeg = 22f * Math.Max(0f, inv);
                int wreathAlpha = Math.Clamp((int)(255 * Math.Min(1f, wreathT * 2.2f)), 0, 255);

                DrawAnimatedLaurelBranch(g, cx - slideX, cy, radius, wreathScale, -tiltDeg, isLeft: true, wreathAlpha);
                DrawAnimatedLaurelBranch(g, cx + slideX, cy, radius, wreathScale, tiltDeg, isLeft: false, wreathAlpha);
            }

            // 3. Ngôi sao vàng lao xuống gài vào giữa 2 cuống lá + lóe sáng va chạm (0.46 -> 1.0)
            if (progress >= 0.46f)
            {
                float starT = Math.Clamp((progress - 0.46f) / 0.24f, 0f, 1f);
                float easeStar = EaseOut(starT);
                float starScale = starT < 1f ? (2.5f - 1.5f * easeStar) : 1f;
                float starY = cy + radius * 0.96f - (1f - easeStar) * 14f;
                int starAlpha = Math.Clamp((int)(255 * Math.Min(1f, starT * 2.5f)), 0, 255);

                float lockProgress = Math.Clamp((progress - 0.62f) / 0.26f, 0f, 1f);
                if (progress >= 0.62f && progress <= 0.88f)
                {
                    int flashAlpha = Math.Clamp((int)(245 * (1f - lockProgress)), 0, 255);
                    float flashR = badgeSize * (0.18f + lockProgress * 0.42f);
                    DrawStarburst(g, Point.Round(new PointF(cx, cy + radius * 0.96f)), 8, flashR, flashR * 0.35f,
                        Color.FromArgb(flashAlpha, 255, 245, 160));

                    float lockRingR = badgeSize * (0.45f + lockProgress * 0.50f);
                    using var lockPen = new Pen(Color.FromArgb(flashAlpha, 248, 228, 48), 2.8f);
                    g.DrawEllipse(lockPen, cx - lockRingR, cy - lockRingR, lockRingR * 2f, lockRingR * 2f);
                }

                float rOuter = Math.Max(4.2f, radius * 0.32f) * starScale;
                float rInner = rOuter * 0.44f;
                DrawRankUpStar(g, cx, starY, rOuter, rInner, Color.FromArgb(starAlpha, 255, 225, 45), starAlpha);
            }

            // 4. Các hạt sao lấp lánh quanh vòng nguyệt quế
            if (progress >= 0.30f)
            {
                float sparkPhase = (progress - 0.30f) / 0.70f;
                int spAlpha = Math.Clamp((int)(240 * MathF.Sin(sparkPhase * MathF.PI)), 0, 255);
                for (int i = 0; i < 6; i++)
                {
                    double a = i * (Math.PI / 3.0) + progress * 2.2;
                    float sr = radius * (1.22f + 0.14f * MathF.Sin(progress * 14f + i));
                    float sx = cx + (float)Math.Cos(a) * sr;
                    float sy = cy + (float)Math.Sin(a) * sr;
                    float d = 3.5f + 1.5f * MathF.Sin(progress * 18f + i * 1.3f);
                    using var spPen = new Pen(Color.FromArgb(spAlpha, 255, 250, 190), 1.6f);
                    g.DrawLine(spPen, sx - d, sy, sx + d, sy);
                    g.DrawLine(spPen, sx, sy - d, sx, sy + d);
                }
            }

            // 5. Nhãn thăng cấp "PHONG ANH HÙNG!"
            if (progress >= 0.20f)
            {
                float labelT = Math.Clamp((progress - 0.20f) / 0.80f, 0f, 1f);
                int alpha = Math.Clamp((int)(255 * (labelT < 0.75f ? 1f : (1f - (labelT - 0.75f) / 0.25f))), 0, 255);
                float liftY = labelT * 10f;
                string msg = "PHONG ANH HÙNG!";
                using var font = new Font("Segoe UI", 8.2F, FontStyle.Bold);
                var sz = g.MeasureString(msg, font);
                var rect = new RectangleF(cx - sz.Width / 2f - 5f, cy - badgeSize * 0.65f - sz.Height - liftY, sz.Width + 10f, sz.Height + 3f);
                using var bg = new SolidBrush(Color.FromArgb(Math.Clamp((int)(alpha * 0.90f), 0, 230), 40, 28, 8));
                using var border = new Pen(Color.FromArgb(alpha, 248, 228, 48), 1.5f);
                using var txt = new SolidBrush(Color.FromArgb(alpha, 255, 236, 95));
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.FillRectangle(bg, rect);
                g.DrawRectangle(border, rect.X, rect.Y, rect.Width, rect.Height);
                g.DrawString(msg, font, txt, rect, sf);
            }
        }
    }

    private static void DrawAnimatedLaurelBranch(Graphics g, float cx, float cy, float radius,
        float scale, float rotateDeg, bool isLeft, int alpha)
    {
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.ScaleTransform(scale, scale);
        g.RotateTransform(rotateDeg);

        Color goldYellow = Color.FromArgb(alpha, 248, 228, 48);
        using var stemPen = new Pen(goldYellow, 1.35f);
        using var leafBrush = new SolidBrush(goldYellow);

        RectangleF arcRect = new(-radius, -radius, radius * 2f, radius * 2f);
        g.DrawArc(stemPen, arcRect, isLeft ? 118f : 62f, isLeft ? 134f : -134f);

        const int pairCount = 9;
        for (int i = 0; i < pairCount; i++)
        {
            float t = i / (float)(pairCount - 1);
            double angleDeg = isLeft ? (122.0 + t * 124.0) : (58.0 - t * 124.0);
            float forwardRotateDeg = isLeft ? (float)(angleDeg + 180.0) : (float)angleDeg;
            double rad = angleDeg * Math.PI / 180.0;
            float lx = (float)(Math.Cos(rad) * radius);
            float ly = (float)(Math.Sin(rad) * radius);

            foreach (float offset in new[] { -34f, 34f })
            {
                var leafState = g.Save();
                g.TranslateTransform(lx, ly);
                g.RotateTransform(forwardRotateDeg + offset);
                g.FillEllipse(leafBrush, -1.2f, -4.2f, 2.4f, 4.4f);
                g.Restore(leafState);
            }
        }

        g.Restore(state);
    }

    private static void DrawRankUpStar(Graphics g, float cx, float cy, float rOuter, float rInner, Color fill, int alpha)
    {
        PointF[] pts = new PointF[10];
        double step = Math.PI / 5.0;
        double startAngle = -Math.PI / 2.0;
        for (int i = 0; i < 10; i++)
        {
            double r = (i % 2 == 0) ? rOuter : rInner;
            double angle = startAngle + i * step;
            pts[i] = new PointF(cx + (float)(r * Math.Cos(angle)), cy + (float)(r * Math.Sin(angle)));
        }

        using var brush = new SolidBrush(fill);
        using var pen = new Pen(Color.FromArgb(alpha, 180, 120, 0), 1.3f);
        g.FillPolygon(brush, pts);
        g.DrawPolygon(pen, pts);
    }

    private void DrawCommanderExecution2D(Graphics g, List<PieceView> shooters, Point targetGrid, float progress)
    {
        var pTo = GridToScreen(targetGrid.X, targetGrid.Y);
        float baseSize = Math.Min(cellWidth, cellHeight);

        foreach (var shooter in shooters)
        {
            if (!shooter.IsAlive) continue;
            var pFrom = GridToScreen(shooter.X, shooter.Y);
            float dx = pTo.X - pFrom.X;
            float dy = pTo.Y - pFrom.Y;
            float dist = MathF.Sqrt(dx * dx + dy * dy);

            if (progress <= 0.50f)
            {
                using var aimPen = new Pen(Color.FromArgb(145, 231, 76, 60), 2.0f) { DashStyle = DashStyle.Dash };
                g.DrawLine(aimPen, pFrom, pTo);
            }

            if (progress <= 0.46f)
            {
                float projT = Math.Clamp(progress / 0.44f, 0f, 1f);
                float muzzleAlpha = Math.Clamp((int)(245 * (1f - projT * 0.7f)), 0, 255);
                DrawStarburst(g, pFrom, 10, baseSize * 0.36f * (1f - projT * 0.4f), baseSize * 0.16f,
                    Color.FromArgb((int)muzzleAlpha, 255, 215, 0));

                switch (shooter.Kind)
                {
                    case PieceKind.Artillery:
                        DrawParabolicProjectile(g, pFrom, pTo, projT, Math.Max(42f, dist * 0.35f),
                            Color.FromArgb(235, 255, 130, 30), Color.FromArgb(255, 255, 240, 170), thickSmoke: true);
                        break;
                    case PieceKind.Rocket:
                        DrawMissileTrail(g, pFrom, pTo, projT, Math.Max(32f, dist * 0.28f), Color.FromArgb(235, 235, 240, 245));
                        break;
                    case PieceKind.Warship:
                        float nx = dist > 0.001f ? -dy / dist : 0f;
                        float ny = dist > 0.001f ? dx / dist : 0f;
                        foreach (float s in new[] { -4f, 4f })
                        {
                            DrawParabolicProjectile(g,
                                new PointF(pFrom.X + nx * s, pFrom.Y + ny * s),
                                new PointF(pTo.X + nx * s * 0.4f, pTo.Y + ny * s * 0.4f),
                                projT, Math.Max(28f, dist * 0.22f),
                                Color.FromArgb(225, 255, 175, 50), Color.White, thickSmoke: false);
                        }
                        break;
                    case PieceKind.Infantry:
                    case PieceKind.Militia:
                    case PieceKind.AntiAir:
                        DrawTracerBurst(g, pFrom, pTo, projT, 4, Color.FromArgb(255, 200, 50));
                        break;
                    case PieceKind.AirForce:
                        DrawJetContrails(g, pFrom, new PointF(pFrom.X + dx * projT, pFrom.Y + dy * projT), projT);
                        float airTail = Math.Max(0f, projT - 0.32f);
                        using (var airBeam = new Pen(Color.FromArgb(245, 255, 95, 45), 4.5f))
                        {
                            g.DrawLine(airBeam,
                                new PointF(pFrom.X + dx * airTail, pFrom.Y + dy * airTail),
                                new PointF(pFrom.X + dx * projT, pFrom.Y + dy * projT));
                        }
                        break;
                    default:
                        float tailT = Math.Max(0f, projT - 0.35f);
                        PointF headPt = new(pFrom.X + dx * projT, pFrom.Y + dy * projT);
                        PointF tailPt = new(pFrom.X + dx * tailT, pFrom.Y + dy * tailT);
                        using (var beamPen = new Pen(Color.FromArgb(245, 255, 80, 40), 5.0f))
                        using (var corePen = new Pen(Color.FromArgb(255, 255, 245, 180), 2.2f))
                        {
                            g.DrawLine(beamPen, tailPt, headPt);
                            g.DrawLine(corePen, tailPt, headPt);
                        }
                        break;
                }
            }
        }

        if (progress >= 0.42f)
        {
            float expProg = Math.Clamp((progress - 0.42f) / 0.58f, 0f, 1f);
            if (IsSea(targetGrid.X))
            {
                DrawWaterSplash(g, targetGrid, expProg);
            }
            DrawExplosion2D(g, targetGrid, expProg, "KẾT LIỄU TƯ LỆNH!");
        }
    }
}
