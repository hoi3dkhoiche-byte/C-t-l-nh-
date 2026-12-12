using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace ClientAPP;

public readonly struct Vec3
{
    public float X { get; }
    public float Y { get; }
    public float Z { get; }

    public Vec3(float x, float y, float z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator *(Vec3 a, float s) => new(a.X * s, a.Y * s, a.Z * s);

    public Vec3 RotateX(float deg)
    {
        if (Math.Abs(deg) < 0.001f) return this;
        float rad = deg * (MathF.PI / 180f);
        float c = MathF.Cos(rad);
        float s = MathF.Sin(rad);
        return new Vec3(X, Y * c - Z * s, Y * s + Z * c);
    }

    public Vec3 RotateY(float deg)
    {
        if (Math.Abs(deg) < 0.001f) return this;
        float rad = deg * (MathF.PI / 180f);
        float c = MathF.Cos(rad);
        float s = MathF.Sin(rad);
        return new Vec3(X * c + Z * s, Y, -X * s + Z * c);
    }
}

public class Hud3DCamera
{
    public float Fov { get; set; } = 960f;
    public float Distance { get; set; } = 960f;
    public PointF ViewportCenter { get; set; }

    public PointF Project(Vec3 p)
    {
        float denom = MathF.Max(80f, Distance + p.Z);
        float scale = Fov / denom;
        return new PointF(
            ViewportCenter.X + p.X * scale,
            ViewportCenter.Y + p.Y * scale);
    }
}

public enum Hud3DShape
{
    Box,
    Cylinder
}

public class Hud3DWidget
{
    public string Id { get; set; } = string.Empty;
    public Hud3DShape Shape { get; set; } = Hud3DShape.Box;
    public bool IsFlat { get; set; }
    public bool IsInteractive { get; set; } = true;
    public bool KeepFillOnHover { get; set; } = false;

    // Flat mode uses Center; 3D tilted mode uses PlanePivot + (LocalX, LocalY) on a shared plane
    public Vec3 Center { get; set; }
    public Vec3 PlanePivot { get; set; }
    public float LocalX { get; set; }
    public float LocalY { get; set; }

    public float Width { get; set; }
    public float Height { get; set; }
    public float RotYDeg { get; set; }
    public float RotXDeg { get; set; }

    public Color FillColorTop { get; set; } = Color.FromArgb(215, 22, 34, 56);
    public Color FillColorBottom { get; set; } = Color.FromArgb(230, 13, 21, 37);
    public Color BorderColor { get; set; } = Color.FromArgb(170, 96, 175, 235);
    public Color GlowColor { get; set; } = Color.FromArgb(110, 56, 189, 248);

    public float HoverProgress { get; private set; }
    public float PressProgress { get; private set; }
    public bool IsHovered { get; set; }
    public bool IsPressed { get; set; }

    public PointF[] ProjectedFrontPoly { get; private set; } = Array.Empty<PointF>();
    public Action? OnClick { get; set; }
    public Action<Graphics, RectangleF, Hud3DWidget>? CustomFrontDraw { get; set; }

    private const int CylinderSegments = 36;

    // Offscreen source & perspective-warped bitmap caches
    private int _contentVersion = 1;
    private int _cachedSourceVersion = -1;
    private int _cachedSupersample = -1;
    private Bitmap? _sourceBitmap;
    private byte[]? _sourcePixels;
    private int _sourceW;
    private int _sourceH;

    private Bitmap? _warpedBitmap;
    private RectangleF _warpedBounds;
    private PointF[] _cachedQuad = Array.Empty<PointF>();
    private int _cachedWarpVersion = -1;

    public void InvalidateContent()
    {
        _contentVersion++;
    }

    public void DisposeResources()
    {
        _sourceBitmap?.Dispose();
        _sourceBitmap = null;
        _sourcePixels = null;
        _warpedBitmap?.Dispose();
        _warpedBitmap = null;
    }

    public bool UpdateAnimation(float dt)
    {
        if (!IsInteractive)
        {
            HoverProgress = 0f;
            PressProgress = 0f;
            return false;
        }

        float prevH = HoverProgress;
        float prevP = PressProgress;

        float targetH = IsHovered ? 1f : 0f;
        float targetP = IsPressed ? 1f : 0f;

        if (!AppSettings.Instance.AnimationsEnabled)
        {
            HoverProgress = targetH;
            PressProgress = targetP;
            return MathF.Abs(prevH - HoverProgress) > 0.0005f || MathF.Abs(prevP - PressProgress) > 0.0005f;
        }

        float speedH = MathF.Min(1f, dt * 15f);
        float speedP = MathF.Min(1f, dt * 24f);

        HoverProgress += (targetH - HoverProgress) * speedH;
        PressProgress += (targetP - PressProgress) * speedP;

        if (MathF.Abs(targetH - HoverProgress) < 0.002f) HoverProgress = targetH;
        if (MathF.Abs(targetP - PressProgress) < 0.002f) PressProgress = targetP;

        return MathF.Abs(prevH - HoverProgress) > 0.0005f || MathF.Abs(prevP - PressProgress) > 0.0005f;
    }

    private Vec3 TransformOnSharedPlane(float dx, float dy, float layoutScale)
    {
        var planePoint = new Vec3(LocalX + dx, LocalY + dy, 0f)
            .RotateX(RotXDeg)
            .RotateY(RotYDeg);
        return (PlanePivot + planePoint) * layoutScale;
    }

    public void Render(Graphics g, Hud3DCamera cam, float layoutScale)
    {
        if (IsFlat)
        {
            RenderFlat(g, cam, layoutScale);
            return;
        }

        float halfW = Width * 0.5f;
        float halfH = Height * 0.5f;

        if (Shape == Hud3DShape.Box)
        {
            RenderTiltedBoxPlane(g, cam, layoutScale, halfW, halfH);
        }
        else
        {
            RenderTiltedCirclePlane(g, cam, layoutScale, halfW, halfH);
        }
    }

    private void RenderFlat(Graphics g, Hud3DCamera cam, float layoutScale)
    {
        float w = Width * layoutScale;
        float h = Height * layoutScale;
        float cx = cam.ViewportCenter.X + Center.X * layoutScale;
        float cy = cam.ViewportCenter.Y + Center.Y * layoutScale;
        float left = cx - w * 0.5f;
        float top = cy - h * 0.5f;

        PointF[] poly;
        if (Shape == Hud3DShape.Box)
        {
            poly = new[]
            {
                new PointF(left, top),
                new PointF(left + w, top),
                new PointF(left + w, top + h),
                new PointF(left, top + h)
            };
        }
        else
        {
            poly = new PointF[CylinderSegments];
            float rx = w * 0.5f;
            float ry = h * 0.5f;
            for (int i = 0; i < CylinderSegments; i++)
            {
                float ang = i * (2f * MathF.PI / CylinderSegments);
                poly[i] = new PointF(cx + MathF.Cos(ang) * rx, cy + MathF.Sin(ang) * ry);
            }
        }

        ProjectedFrontPoly = poly;
        DrawOuterGlow(g, poly);
        DrawFrontFace(g, poly);

        if (CustomFrontDraw != null)
        {
            var saved = g.Save();
            try
            {
                g.TranslateTransform(left, top);
                g.ScaleTransform(w / Width, h / Height);
                CustomFrontDraw(g, new RectangleF(0, 0, Width, Height), this);
            }
            finally
            {
                g.Restore(saved);
            }
        }

        DrawHoverCornerHighlights(g, poly);
    }

    private void RenderTiltedBoxPlane(Graphics g, Hud3DCamera cam, float layoutScale, float halfW, float halfH)
    {
        PointF[] poly =
        {
            cam.Project(TransformOnSharedPlane(-halfW, -halfH, layoutScale)),
            cam.Project(TransformOnSharedPlane(halfW, -halfH, layoutScale)),
            cam.Project(TransformOnSharedPlane(halfW, halfH, layoutScale)),
            cam.Project(TransformOnSharedPlane(-halfW, halfH, layoutScale)),
        };

        ProjectedFrontPoly = poly;
        DrawOuterGlow(g, poly);
        DrawFrontFace(g, poly);

        if (CustomFrontDraw != null)
        {
            DrawFrontContentWithHomography(g, poly[0], poly[1], poly[2], poly[3], layoutScale);
        }

        DrawHoverCornerHighlights(g, poly);
    }

    private void RenderTiltedCirclePlane(Graphics g, Hud3DCamera cam, float layoutScale, float halfW, float halfH)
    {
        var poly = new PointF[CylinderSegments];
        for (int i = 0; i < CylinderSegments; i++)
        {
            float ang = i * (2f * MathF.PI / CylinderSegments);
            float lx = MathF.Cos(ang) * halfW;
            float ly = MathF.Sin(ang) * halfH;
            poly[i] = cam.Project(TransformOnSharedPlane(lx, ly, layoutScale));
        }

        ProjectedFrontPoly = poly;
        DrawOuterGlow(g, poly);
        DrawFrontFace(g, poly);

        if (CustomFrontDraw != null)
        {
            PointF tl = cam.Project(TransformOnSharedPlane(-halfW, -halfH, layoutScale));
            PointF tr = cam.Project(TransformOnSharedPlane(halfW, -halfH, layoutScale));
            PointF br = cam.Project(TransformOnSharedPlane(halfW, halfH, layoutScale));
            PointF bl = cam.Project(TransformOnSharedPlane(-halfW, halfH, layoutScale));
            DrawFrontContentWithHomography(g, tl, tr, br, bl, layoutScale);
        }
    }

    private void DrawOuterGlow(Graphics g, PointF[] poly)
    {
        if (!IsInteractive || HoverProgress <= 0.02f) return;

        int alpha = Math.Clamp((int)(GlowColor.A * (0.25f + 0.65f * HoverProgress)), 0, 175);
        if (alpha <= 2) return;

        using var glowPen = new Pen(Color.FromArgb(alpha, GlowColor.R, GlowColor.G, GlowColor.B), 4.5f + HoverProgress * 5f)
        {
            LineJoin = LineJoin.Round
        };
        g.DrawPolygon(glowPen, poly);
    }

    private void DrawFrontFace(Graphics g, PointF[] poly)
    {
        RectangleF bounds = GetBounds(poly);
        if (bounds.Width < 1 || bounds.Height < 1) return;

        Color top = KeepFillOnHover ? FillColorTop : BlendColor(FillColorTop, GlowColor, HoverProgress * 0.28f);
        Color bot = KeepFillOnHover ? FillColorBottom : BlendColor(FillColorBottom, GlowColor, HoverProgress * 0.16f);

        if (PressProgress > 0.01f)
        {
            top = BlendColor(top, Color.Black, PressProgress * 0.25f);
            bot = BlendColor(bot, Color.Black, PressProgress * 0.25f);
        }

        using (var brush = new LinearGradientBrush(bounds, top, bot, LinearGradientMode.Vertical))
        {
            g.FillPolygon(brush, poly);
        }

        // Subtle glass sheen across upper half
        using (var path = new GraphicsPath())
        {
            path.AddPolygon(poly);
            var oldClip = g.Clip;
            g.SetClip(path, CombineMode.Intersect);
            var sheenRect = new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height * 0.45f);
            using (var sheen = new LinearGradientBrush(
                sheenRect,
                Color.FromArgb((int)(20 + 26 * HoverProgress), 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255),
                LinearGradientMode.Vertical))
            {
                g.FillRectangle(sheen, sheenRect);
            }
            g.Clip = oldClip;
        }

        Color border = BlendColor(BorderColor, Color.White, HoverProgress * 0.45f);
        float borderWidth = 1.35f + HoverProgress * 1.15f;
        using var borderPen = new Pen(border, borderWidth) { LineJoin = LineJoin.Round };
        g.DrawPolygon(borderPen, poly);
    }

    private void DrawHoverCornerHighlights(Graphics g, PointF[] poly)
    {
        if (!IsInteractive || HoverProgress <= 0.05f || Shape != Hud3DShape.Box || poly.Length != 4)
            return;

        int alpha = Math.Clamp((int)(230 * HoverProgress), 0, 255);
        using var accentPen = new Pen(Color.FromArgb(alpha, 255, 255, 255), 2.2f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        for (int i = 0; i < 4; i++)
        {
            PointF curr = poly[i];
            PointF prev = poly[(i + 3) % 4];
            PointF next = poly[(i + 1) % 4];

            PointF pPrev = Lerp(curr, prev, 0.14f);
            PointF pNext = Lerp(curr, next, 0.14f);
            g.DrawLine(accentPen, pPrev, curr);
            g.DrawLine(accentPen, curr, pNext);
        }
    }

    private static PointF Lerp(PointF a, PointF b, float t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private void EnsureSourceBitmap(float layoutScale)
    {
        int supersample = Math.Clamp((int)MathF.Ceiling(MathF.Max(1f, layoutScale) * 2f), 2, 4);
        if (_sourceBitmap != null && _cachedSourceVersion == _contentVersion && _cachedSupersample == supersample)
            return;

        _sourceBitmap?.Dispose();
        _sourceW = Math.Max(4, (int)MathF.Ceiling(Width * supersample));
        _sourceH = Math.Max(4, (int)MathF.Ceiling(Height * supersample));

        var bmp = new Bitmap(_sourceW, _sourceH, PixelFormat.Format32bppArgb);
        bmp.SetResolution(96f, 96f);
        using (var sg = Graphics.FromImage(bmp))
        {
            sg.Clear(Color.Transparent);
            sg.SmoothingMode = SmoothingMode.AntiAlias;
            sg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
            sg.ScaleTransform(supersample, supersample);
            CustomFrontDraw?.Invoke(sg, new RectangleF(0, 0, Width, Height), this);
        }

        var rect = new Rectangle(0, 0, _sourceW, _sourceH);
        var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int byteCount = data.Stride * _sourceH;
        var pixels = new byte[byteCount];
        Marshal.Copy(data.Scan0, pixels, 0, byteCount);
        bmp.UnlockBits(data);

        _sourceBitmap = bmp;
        _sourcePixels = pixels;
        _cachedSourceVersion = _contentVersion;
        _cachedSupersample = supersample;
        _cachedWarpVersion = -1;
    }

    private bool QuadMatches(PointF[] quad)
    {
        if (_cachedQuad.Length != 4) return false;
        for (int i = 0; i < 4; i++)
        {
            if (MathF.Abs(_cachedQuad[i].X - quad[i].X) > 0.15f ||
                MathF.Abs(_cachedQuad[i].Y - quad[i].Y) > 0.15f)
            {
                return false;
            }
        }
        return true;
    }

    private void DrawFrontContentWithHomography(Graphics g, PointF p0, PointF p1, PointF p2, PointF p3, float layoutScale)
    {
        EnsureSourceBitmap(layoutScale);
        if (_sourcePixels == null) return;

        var quad = new[] { p0, p1, p2, p3 };
        if (_warpedBitmap == null || _cachedWarpVersion != _contentVersion || !QuadMatches(quad))
        {
            _warpedBitmap?.Dispose();
            _warpedBitmap = WarpQuadPerspective(_sourcePixels, _sourceW, _sourceH, p0, p1, p2, p3, out _warpedBounds);
            _cachedQuad = quad;
            _cachedWarpVersion = _contentVersion;
        }

        if (_warpedBitmap != null)
        {
            g.DrawImageUnscaled(_warpedBitmap, (int)_warpedBounds.X, (int)_warpedBounds.Y);
        }
    }

    private static Bitmap? WarpQuadPerspective(
        byte[] srcPixels, int srcW, int srcH,
        PointF p0, PointF p1, PointF p2, PointF p3,
        out RectangleF outBounds)
    {
        float minX = MathF.Floor(MathF.Min(MathF.Min(p0.X, p1.X), MathF.Min(p2.X, p3.X)));
        float minY = MathF.Floor(MathF.Min(MathF.Min(p0.Y, p1.Y), MathF.Min(p2.Y, p3.Y)));
        float maxX = MathF.Ceiling(MathF.Max(MathF.Max(p0.X, p1.X), MathF.Max(p2.X, p3.X)));
        float maxY = MathF.Ceiling(MathF.Max(MathF.Max(p0.Y, p1.Y), MathF.Max(p2.Y, p3.Y)));

        int dstW = (int)(maxX - minX) + 1;
        int dstH = (int)(maxY - minY) + 1;
        outBounds = new RectangleF(minX, minY, dstW, dstH);

        if (dstW <= 1 || dstH <= 1 || dstW > 4096 || dstH > 4096)
            return null;

        float x0 = p0.X - minX, y0 = p0.Y - minY;
        float x1 = p1.X - minX, y1 = p1.Y - minY;
        float x2 = p2.X - minX, y2 = p2.Y - minY;
        float x3 = p3.X - minX, y3 = p3.Y - minY;

        float dx1 = x1 - x2, dy1 = y1 - y2;
        float dx2 = x3 - x2, dy2 = y3 - y2;
        float dx3 = x0 - x1 + x2 - x3;
        float dy3 = y0 - y1 + y2 - y3;

        float det = dx1 * dy2 - dx2 * dy1;
        if (MathF.Abs(det) < 1e-4f) return null;

        float gCoeff = (dx3 * dy2 - dx2 * dy3) / det;
        float hCoeff = (dx1 * dy3 - dx3 * dy1) / det;

        float a = x1 - x0 + gCoeff * x1;
        float b = x3 - x0 + hCoeff * x3;
        float c = x0;
        float d = y1 - y0 + gCoeff * y1;
        float e = y3 - y0 + hCoeff * y3;
        float f = y0;

        float invA = e - f * hCoeff;
        float invB = c * hCoeff - b;
        float invC = b * f - c * e;
        float invD = f * gCoeff - d;
        float invE = a - c * gCoeff;
        float invF = c * d - a * f;
        float invG = d * hCoeff - e * gCoeff;
        float invH = b * gCoeff - a * hCoeff;
        float invI = a * e - b * d;

        int srcStride = srcW * 4;
        int dstStride = dstW * 4;
        var dstPixels = new byte[dstStride * dstH];

        float maxSrcX = srcW - 1.001f;
        float maxSrcY = srcH - 1.001f;

        for (int y = 0; y < dstH; y++)
        {
            float rowU = invB * y + invC;
            float rowV = invE * y + invF;
            float rowW = invH * y + invI;
            int dstRowOffset = y * dstStride;

            for (int x = 0; x < dstW; x++)
            {
                float ww = invG * x + rowW;
                if (MathF.Abs(ww) < 1e-6f) continue;

                float u = (invA * x + rowU) / ww;
                if (u < 0f || u > 1f) continue;

                float v = (invD * x + rowV) / ww;
                if (v < 0f || v > 1f) continue;

                float sx = u * maxSrcX;
                float sy = v * maxSrcY;
                int ix = (int)sx;
                int iy = (int)sy;
                float fx = sx - ix;
                float fy = sy - iy;
                float ifx = 1f - fx;
                float ify = 1f - fy;

                int i00 = iy * srcStride + ix * 4;
                int i10 = i00 + 4;
                int i01 = i00 + srcStride;
                int i11 = i01 + 4;

                float w00 = ifx * ify;
                float w10 = fx * ify;
                float w01 = ifx * fy;
                float w11 = fx * fy;

                int di = dstRowOffset + x * 4;
                dstPixels[di] = (byte)(srcPixels[i00] * w00 + srcPixels[i10] * w10 + srcPixels[i01] * w01 + srcPixels[i11] * w11);
                dstPixels[di + 1] = (byte)(srcPixels[i00 + 1] * w00 + srcPixels[i10 + 1] * w10 + srcPixels[i01 + 1] * w01 + srcPixels[i11 + 1] * w11);
                dstPixels[di + 2] = (byte)(srcPixels[i00 + 2] * w00 + srcPixels[i10 + 2] * w10 + srcPixels[i01 + 2] * w01 + srcPixels[i11 + 2] * w11);
                dstPixels[di + 3] = (byte)(srcPixels[i00 + 3] * w00 + srcPixels[i10 + 3] * w10 + srcPixels[i01 + 3] * w01 + srcPixels[i11 + 3] * w11);
            }
        }

        var dstBmp = new Bitmap(dstW, dstH, PixelFormat.Format32bppArgb);
        var dstData = dstBmp.LockBits(new Rectangle(0, 0, dstW, dstH), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(dstPixels, 0, dstData.Scan0, dstPixels.Length);
        dstBmp.UnlockBits(dstData);
        return dstBmp;
    }

    public bool HitTest(PointF pt)
    {
        if (!IsInteractive || ProjectedFrontPoly.Length < 3) return false;
        bool inside = false;
        int n = ProjectedFrontPoly.Length;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            PointF pi = ProjectedFrontPoly[i];
            PointF pj = ProjectedFrontPoly[j];
            if (((pi.Y > pt.Y) != (pj.Y > pt.Y)) &&
                (pt.X < (pj.X - pi.X) * (pt.Y - pi.Y) / (pj.Y - pi.Y + 1e-6f) + pi.X))
            {
                inside = !inside;
            }
        }
        return inside;
    }

    private static RectangleF GetBounds(PointF[] pts)
    {
        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;
        foreach (var p in pts)
        {
            if (p.X < minX) minX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.X > maxX) maxX = p.X;
            if (p.Y > maxY) maxY = p.Y;
        }
        return new RectangleF(minX, minY, maxX - minX, maxY - minY);
    }

    public static Color BlendColor(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            a.A,
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }
}
