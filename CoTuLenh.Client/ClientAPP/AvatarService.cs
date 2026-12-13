using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ClientAPP;

public static class AvatarService
{
    public static readonly string[] PresetIds = ["air_force", "militia", "navy", "commander", "infantry"];

    private static readonly Dictionary<string, string> PresetFileMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["air_force"] = "pfp1.png",
        ["militia"] = "pfp2.png",
        ["navy"] = "pfp3.png",
        ["commander"] = "pfp4.png",
        ["infantry"] = "pfp5.png",
        ["pfp1"] = "pfp1.png",
        ["pfp2"] = "pfp2.png",
        ["pfp3"] = "pfp3.png",
        ["pfp4"] = "pfp4.png",
        ["pfp5"] = "pfp5.png",
    };

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly ConcurrentDictionary<string, byte[]> RemoteBytesCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, Bitmap> PresetCache = new(StringComparer.OrdinalIgnoreCase);

    public static bool IsPresetId(string? avatarId) =>
        !string.IsNullOrWhiteSpace(avatarId) && PresetFileMap.ContainsKey(avatarId.Trim());

    public static string GetAvatarCacheKey(UserModel? user)
    {
        if (user == null) return "default";
        if (!string.IsNullOrWhiteSpace(user.AvatarUrl))
        {
            return $"url:{user.AvatarUrl.Trim()}";
        }
        if (IsPresetId(user.AvatarId))
        {
            return $"preset:{user.AvatarId.Trim().ToLowerInvariant()}";
        }
        return "default";
    }

    public static string? GetPresetFilePath(string presetId)
    {
        if (string.IsNullOrWhiteSpace(presetId)) return null;
        string normalized = presetId.Trim();

        string fileName = PresetFileMap.TryGetValue(normalized, out var mapped)
            ? mapped
            : $"{normalized}.png";

        string baseCandidate = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "res", "img", fileName);
        if (File.Exists(baseCandidate)) return baseCandidate;

        string cwdCandidate = Path.Combine(Directory.GetCurrentDirectory(), "res", "img", fileName);
        if (File.Exists(cwdCandidate)) return cwdCandidate;

        return null;
    }

    public static Bitmap? LoadPresetBitmap(string presetId)
    {
        if (!IsPresetId(presetId)) return null;
        string normalized = presetId.Trim().ToLowerInvariant();

        if (PresetCache.TryGetValue(normalized, out var cached))
        {
            return new Bitmap(cached);
        }

        string? path = GetPresetFilePath(normalized);
        if (string.IsNullOrEmpty(path)) return null;

        try
        {
            using var fs = File.OpenRead(path);
            using var img = Image.FromStream(fs);
            var bmp = new Bitmap(img);
            PresetCache[normalized] = bmp;
            return new Bitmap(bmp);
        }
        catch
        {
            return null;
        }
    }

    public static void CacheUploadedAvatar(string avatarUrl, byte[] pngBytes)
    {
        if (string.IsNullOrWhiteSpace(avatarUrl) || pngBytes.Length == 0) return;
        string fullUrl = ResolveFullUrl(avatarUrl);
        RemoteBytesCache[fullUrl] = pngBytes;
    }

    public static async Task<Bitmap?> LoadUserAvatarAsync(UserModel? user)
    {
        if (user == null) return null;

        if (!string.IsNullOrWhiteSpace(user.AvatarUrl))
        {
            string fullUrl = ResolveFullUrl(user.AvatarUrl);
            if (RemoteBytesCache.TryGetValue(fullUrl, out var cachedBytes))
            {
                return DecodeBitmapFromBytes(cachedBytes);
            }

            try
            {
                byte[] data = await Http.GetByteArrayAsync(fullUrl);
                if (data.Length > 0)
                {
                    RemoteBytesCache[fullUrl] = data;
                    return DecodeBitmapFromBytes(data);
                }
            }
            catch
            {
                // Fallback to preset/initial if network fetch fails
            }
        }

        if (IsPresetId(user.AvatarId))
        {
            return LoadPresetBitmap(user.AvatarId.Trim());
        }

        return null;
    }

    public static Bitmap CreateSquareThumbnail(Image source, int size = 128)
    {
        int side = Math.Min(source.Width, source.Height);
        int srcX = Math.Max(0, (source.Width - side) / 2);
        int srcY = Math.Max(0, (source.Height - side) / 2);

        var thumb = new Bitmap(size, size);
        using var g = Graphics.FromImage(thumb);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(
            source,
            new Rectangle(0, 0, size, size),
            new Rectangle(srcX, srcY, side, side),
            GraphicsUnit.Pixel);
        return thumb;
    }

    public static Bitmap CreateDefaultInitialBitmap(string? username, int size = 128)
    {
        string initial = string.IsNullOrWhiteSpace(username)
            ? "?"
            : username.Trim().Substring(0, 1).ToUpperInvariant();

        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        var rect = new RectangleF(0, 0, size, size);
        using (var bg = new LinearGradientBrush(
            rect,
            Color.FromArgb(88, 102, 72),
            Color.FromArgb(46, 54, 38),
            LinearGradientMode.ForwardDiagonal))
        {
            g.FillRectangle(bg, rect);
        }

        using var font = new Font("Segoe UI", size * 0.36f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(Color.White);
        using var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        g.DrawString(initial, font, brush, rect, sf);
        return bmp;
    }

    public static Bitmap LoadBitmapWithExifOrientation(string filePath)
    {
        using var fs = File.OpenRead(filePath);
        using var img = Image.FromStream(fs);

        const int ExifOrientationId = 0x0112;
        RotateFlipType rotateFlip = RotateFlipType.RotateNoneFlipNone;
        if (img.PropertyIdList.Contains(ExifOrientationId))
        {
            var prop = img.GetPropertyItem(ExifOrientationId);
            if (prop?.Value != null && prop.Value.Length >= 2)
            {
                ushort orientation = BitConverter.ToUInt16(prop.Value, 0);
                rotateFlip = orientation switch
                {
                    2 => RotateFlipType.RotateNoneFlipX,
                    3 => RotateFlipType.Rotate180FlipNone,
                    4 => RotateFlipType.Rotate180FlipX,
                    5 => RotateFlipType.Rotate90FlipX,
                    6 => RotateFlipType.Rotate90FlipNone,
                    7 => RotateFlipType.Rotate270FlipX,
                    8 => RotateFlipType.Rotate270FlipNone,
                    _ => RotateFlipType.RotateNoneFlipNone
                };
            }
        }

        var bmp = new Bitmap(img);
        if (rotateFlip != RotateFlipType.RotateNoneFlipNone)
        {
            bmp.RotateFlip(rotateFlip);
        }
        return bmp;
    }

    private static string ResolveFullUrl(string avatarUrl)
    {
        if (Uri.TryCreate(avatarUrl, UriKind.Absolute, out var abs))
        {
            return abs.ToString();
        }
        return new Uri(ServerConfig.BaseUri, avatarUrl).ToString();
    }

    private static Bitmap? DecodeBitmapFromBytes(byte[] bytes)
    {
        try
        {
            using var ms = new MemoryStream(bytes);
            using var img = Image.FromStream(ms);
            return new Bitmap(img);
        }
        catch
        {
            return null;
        }
    }
}
