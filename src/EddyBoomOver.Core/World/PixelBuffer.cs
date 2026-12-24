using System.Globalization;
using System.Numerics;

namespace EddyBoomOver.Core.World;

/// <summary>8-bit RGBA pixel color for deterministic retro pixel-art generation (spec 012, WM-12).</summary>
public readonly record struct Rgba32(byte R, byte G, byte B, byte A = 255)
{
    public static readonly Rgba32 Transparent = new(0, 0, 0, 0);

    public static Rgba32 FromHex(string hex, byte alpha = 255)
    {
        var s = hex.AsSpan().TrimStart('#');
        if (s.Length != 6) throw new ArgumentException($"Expected 6 hex digits, got '{hex}'", nameof(hex));
        byte r = byte.Parse(s[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        byte g = byte.Parse(s[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        byte b = byte.Parse(s[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Rgba32(r, g, b, alpha);
    }

    public Rgba32 Darken(float factor)
    {
        float k = 1f - Math.Clamp(factor, 0f, 1f);
        return new Rgba32((byte)(R * k), (byte)(G * k), (byte)(B * k), A);
    }

    public Rgba32 Lighten(float factor)
    {
        float k = Math.Clamp(factor, 0f, 1f);
        return new Rgba32(
            (byte)(R + (255 - R) * k),
            (byte)(G + (255 - G) * k),
            (byte)(B + (255 - B) * k),
            A);
    }

    public Rgba32 Lerp(Rgba32 to, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new Rgba32(
            (byte)(R + (to.R - R) * t),
            (byte)(G + (to.G - G) * t),
            (byte)(B + (to.B - B) * t),
            (byte)(A + (to.A - A) * t));
    }
}

/// <summary>
/// Pure C# RGBA8 software rasterizer for crisp 16-bit pixel-art world map baking and sprites
/// (spec 012, Revision 3). Zero anti-aliasing, zero Godot dependency, deterministic output.
/// </summary>
public sealed class PixelBuffer
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Bytes { get; }

    public PixelBuffer(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
        Height = height;
        Bytes = new byte[width * height * 4];
    }

    public bool InBounds(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height;

    public Rgba32 GetPixel(int x, int y)
    {
        if (!InBounds(x, y)) return Rgba32.Transparent;
        int i = (y * Width + x) * 4;
        return new Rgba32(Bytes[i], Bytes[i + 1], Bytes[i + 2], Bytes[i + 3]);
    }

    public void SetPixel(int x, int y, Rgba32 c)
    {
        if (!InBounds(x, y) || c.A == 0) return;
        int i = (y * Width + x) * 4;
        if (c.A == 255 || Bytes[i + 3] == 0)
        {
            Bytes[i] = c.R;
            Bytes[i + 1] = c.G;
            Bytes[i + 2] = c.B;
            Bytes[i + 3] = c.A;
            return;
        }

        float sa = c.A / 255f;
        float da = Bytes[i + 3] / 255f;
        float outA = sa + da * (1f - sa);
        Bytes[i] = (byte)Math.Clamp((c.R * sa + Bytes[i] * da * (1f - sa)) / outA, 0f, 255f);
        Bytes[i + 1] = (byte)Math.Clamp((c.G * sa + Bytes[i + 1] * da * (1f - sa)) / outA, 0f, 255f);
        Bytes[i + 2] = (byte)Math.Clamp((c.B * sa + Bytes[i + 2] * da * (1f - sa)) / outA, 0f, 255f);
        Bytes[i + 3] = (byte)Math.Clamp(outA * 255f, 0f, 255f);
    }

    public void FillRect(int x, int y, int w, int h, Rgba32 c)
    {
        int x0 = Math.Max(0, x);
        int y0 = Math.Max(0, y);
        int x1 = Math.Min(Width, x + w);
        int y1 = Math.Min(Height, y + h);
        for (int py = y0; py < y1; py++)
            for (int px = x0; px < x1; px++)
                SetPixel(px, py, c);
    }

    public void DrawRectOutline(int x, int y, int w, int h, Rgba32 c)
    {
        if (w <= 0 || h <= 0) return;
        for (int px = x; px < x + w; px++)
        {
            SetPixel(px, y, c);
            SetPixel(px, y + h - 1, c);
        }

        for (int py = y; py < y + h; py++)
        {
            SetPixel(x, py, c);
            SetPixel(x + w - 1, py, c);
        }
    }

    public void FillCircle(int cx, int cy, int r, Rgba32 c)
    {
        if (r < 0) return;
        int r2 = r * r;
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
                if (dx * dx + dy * dy <= r2)
                    SetPixel(cx + dx, cy + dy, c);
    }

    public void FillEllipse(int cx, int cy, int rx, int ry, Rgba32 c)
    {
        if (rx <= 0 || ry <= 0) return;
        float invRx2 = 1f / (rx * rx);
        float invRy2 = 1f / (ry * ry);
        for (int dy = -ry; dy <= ry; dy++)
            for (int dx = -rx; dx <= rx; dx++)
                if (dx * dx * invRx2 + dy * dy * invRy2 <= 1f)
                    SetPixel(cx + dx, cy + dy, c);
    }

    /// <summary>Exact Bresenham integer line (no anti-aliasing).</summary>
    public void DrawLine(int x0, int y0, int x1, int y1, Rgba32 c)
    {
        int dx = Math.Abs(x1 - x0);
        int dy = -Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;

        while (true)
        {
            SetPixel(x0, y0, c);
            if (x0 == x1 && y0 == y1) break;
            int e2 = err * 2;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    /// <summary>Solid rounded stroke by stamping a filled circle along a Bresenham line.</summary>
    public void DrawThickLine(int x0, int y0, int x1, int y1, int radius, Rgba32 c)
    {
        int dx = Math.Abs(x1 - x0);
        int dy = -Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;

        while (true)
        {
            if (radius <= 0) SetPixel(x0, y0, c);
            else FillCircle(x0, y0, radius, c);
            if (x0 == x1 && y0 == y1) break;
            int e2 = err * 2;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    /// <summary>Scanline-fills a polygon into a <c>Width × Height</c> boolean mask.</summary>
    public void FillPolygonMask(ReadOnlySpan<Vector2> poly, bool[] mask)
    {
        if (mask.Length < Width * Height) throw new ArgumentException("mask must be Width * Height", nameof(mask));
        Array.Clear(mask, 0, Width * Height);
        int n = poly.Length;
        if (n < 3) return;

        float minY = poly[0].Y, maxY = poly[0].Y;
        for (int i = 1; i < n; i++)
        {
            if (poly[i].Y < minY) minY = poly[i].Y;
            if (poly[i].Y > maxY) maxY = poly[i].Y;
        }

        int yStart = Math.Max(0, (int)MathF.Floor(minY));
        int yEnd = Math.Min(Height - 1, (int)MathF.Ceiling(maxY));
        Span<float> nodes = stackalloc float[Math.Max(8, n)];

        for (int y = yStart; y <= yEnd; y++)
        {
            float sy = y + 0.5f;
            int count = 0;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var pi = poly[i];
                var pj = poly[j];
                if ((pi.Y < sy && pj.Y >= sy) || (pj.Y < sy && pi.Y >= sy))
                {
                    float x = pi.X + (sy - pi.Y) / (pj.Y - pi.Y) * (pj.X - pi.X);
                    if (count < nodes.Length) nodes[count++] = x;
                }
            }

            // Small insertion sort (typically 2-6 intersections).
            for (int i = 1; i < count; i++)
            {
                float v = nodes[i];
                int k = i - 1;
                while (k >= 0 && nodes[k] > v) { nodes[k + 1] = nodes[k]; k--; }
                nodes[k + 1] = v;
            }

            int row = y * Width;
            for (int i = 0; i + 1 < count; i += 2)
            {
                int x0 = Math.Max(0, (int)MathF.Ceiling(nodes[i] - 0.5f));
                int x1 = Math.Min(Width - 1, (int)MathF.Floor(nodes[i + 1] - 0.5f));
                for (int x = x0; x <= x1; x++) mask[row + x] = true;
            }
        }
    }

    /// <summary>Draws an ASCII sprite grid using the supplied color map ('.' or space = transparent).</summary>
    public void DrawSpritePattern(int x, int y, ReadOnlySpan<string> rows, IReadOnlyDictionary<char, Rgba32> palette)
    {
        for (int r = 0; r < rows.Length; r++)
        {
            var line = rows[r];
            for (int c = 0; c < line.Length; c++)
            {
                char ch = line[c];
                if (ch is '.' or ' ') continue;
                if (palette.TryGetValue(ch, out var col))
                    SetPixel(x + c, y + r, col);
            }
        }
    }

    /// <summary>Adds a crisp 1 px outline around every opaque pixel (4-neighborhood).</summary>
    public void ApplyOutline(Rgba32 ink)
    {
        var outlineMask = new bool[Width * Height];
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (GetPixel(x, y).A > 0) continue;
                bool touch =
                    GetPixel(x - 1, y).A > 0 ||
                    GetPixel(x + 1, y).A > 0 ||
                    GetPixel(x, y - 1).A > 0 ||
                    GetPixel(x, y + 1).A > 0;
                if (touch) outlineMask[y * Width + x] = true;
            }
        }

        for (int y = 0; y < Height; y++)
        {
            int row = y * Width;
            for (int x = 0; x < Width; x++)
                if (outlineMask[row + x])
                    SetPixel(x, y, ink);
        }
    }

    /// <summary>Deterministic hash in [0, 1) for pixel dithering and terrain textures.</summary>
    public static float Hash(int x, int y, int seed = 0)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
