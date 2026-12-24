namespace EddyBoomOver.Core.Fx;

/// <summary>What a character part is made of (spec 019). Grain runs along +X.</summary>
public enum CharacterMaterial { Skin, Fur, Cloth, Leather, Metal, Wood, Horn, Leaf, Slick }

/// <summary>
/// Hand-painted looking luminance tiles for characters (spec 019, CP-01/02): multiplied by the flat color of a shape.
/// Pure, deterministic and seamless: every noise lattice and every brush stroke wraps around the tile.
/// </summary>
public static class MaterialTexture
{
    public const int Size = 128;

    /// <summary>Luminance in [0, 1], row by row, <see cref="Size"/> × <see cref="Size"/>.</summary>
    public static float[] Build(CharacterMaterial material)
    {
        var t = new float[Size * Size];
        Array.Fill(t, 0.93f);
        switch (material)
        {
            case CharacterMaterial.Skin:
                Wash(t, 3, 3, 0.06f, 11);
                Strokes(t, 26, 5f, 10f, 1.0f, -0.07f, MathF.PI * 0.25f, 0.2f, 12);
                break;
            case CharacterMaterial.Fur:
                Wash(t, 3, 4, 0.10f, 21);
                Strokes(t, 210, 9f, 20f, 1.5f, -0.20f, 0f, 0.5f, 22);
                Strokes(t, 120, 7f, 15f, 1.3f, 0.10f, 0f, 0.5f, 23);
                break;
            case CharacterMaterial.Cloth:
                Wash(t, 4, 3, 0.12f, 31);
                Weave(t, 0.045f);
                Strokes(t, 34, 14f, 34f, 1.4f, -0.17f, MathF.PI * 0.5f, 0.22f, 32); // folds
                Strokes(t, 20, 10f, 24f, 1.6f, 0.08f, MathF.PI * 0.5f, 0.22f, 33);
                break;
            case CharacterMaterial.Leather:
                Wash(t, 4, 4, 0.12f, 41);
                Cells(t, 9, -0.20f, 0f, 42);
                Strokes(t, 30, 6f, 16f, 1.2f, 0.09f, 0.5f, 1.2f, 43); // scuffs
                break;
            case CharacterMaterial.Metal:
                Wash(t, 2, 3, 0.08f, 51);
                Cells(t, 7, -0.10f, 0.10f, 52); // hammer dents
                Strokes(t, 26, 8f, 22f, 0.9f, -0.18f, 0.6f, 0.9f, 53);
                break;
            case CharacterMaterial.Wood:
                Wash(t, 2, 6, 0.10f, 61);
                Rings(t, 9, 0.17f, 5f, 62);
                Strokes(t, 60, 14f, 40f, 1.2f, -0.18f, 0f, 0.08f, 63);
                break;
            case CharacterMaterial.Horn:
                Wash(t, 4, 2, 0.08f, 71);
                Strokes(t, 46, 10f, 30f, 1.5f, -0.18f, MathF.PI * 0.5f, 0.18f, 72); // growth rings, across
                break;
            case CharacterMaterial.Leaf:
                Wash(t, 4, 4, 0.13f, 81);
                Strokes(t, 70, 8f, 22f, 1.2f, -0.15f, 0f, 0.7f, 82);
                Spots(t, 26, 1.5f, 3.6f, -0.17f, 83);
                break;
            case CharacterMaterial.Slick:
                Wash(t, 3, 3, 0.12f, 91);
                Spots(t, 22, 2.5f, 7f, -0.13f, 92);
                Spots(t, 26, 1.2f, 2.6f, 0.12f, 93); // wet pearls
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(material), material, null);
        }

        for (int i = 0; i < t.Length; i++) t[i] = Math.Clamp(t[i], 0.38f, 1f);
        return t;
    }

    /// <summary>Two octaves of value noise: uneven watercolor pigment.</summary>
    private static void Wash(float[] t, int fx, int fy, float amount, int seed)
    {
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float u = x / (float)Size, v = y / (float)Size;
            float n = 0.65f * Noise(u * fx, v * fy, fx, fy, seed) + 0.35f * Noise(u * fx * 3, v * fy * 3, fx * 3, fy * 3, seed + 1);
            t[y * Size + x] += (n - 0.6f) * 2f * amount;
        }
    }

    private static void Weave(float[] t, float amount)
    {
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            bool over = ((x >> 2) + (y >> 2)) % 2 == 0;
            int along = over ? y & 3 : x & 3;
            t[y * Size + x] += along == 0 ? -amount : over ? amount * 0.35f : 0f;
        }
    }

    /// <summary>Wood grain: wavy lines along X.</summary>
    private static void Rings(float[] t, int lines, float amount, float wobble, int seed)
    {
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float u = x / (float)Size, v = y / (float)Size;
            float warp = (Noise(u * 3, v * 4, 3, 4, seed) - 0.5f) * wobble;
            float s = 0.5f + 0.5f * MathF.Sin((v * lines + warp * 0.35f) * MathF.Tau);
            t[y * Size + x] -= amount * s * s * s;
        }
    }

    /// <summary>Worley cells: creases on the borders (<paramref name="edge"/>), a lift or a dent at the centers (<paramref name="center"/>).</summary>
    private static void Cells(float[] t, int count, float edge, float center, int seed)
    {
        float cell = Size / (float)count;
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            int cx = (int)(x / cell), cy = (int)(y / cell);
            float d1 = float.MaxValue, d2 = float.MaxValue;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int wx = Mod(cx + i, count), wy = Mod(cy + j, count);
                float px = (cx + i + 0.15f + 0.7f * Hash(wx, wy, seed)) * cell;
                float py = (cy + j + 0.15f + 0.7f * Hash(wx, wy, seed + 7)) * cell;
                float d = MathF.Sqrt((px - x) * (px - x) + (py - y) * (py - y)) / cell;
                if (d < d1) { d2 = d1; d1 = d; }
                else if (d < d2) d2 = d;
            }

            float border = Math.Clamp(1f - (d2 - d1) * 5f, 0f, 1f);
            t[y * Size + x] += edge * border * border + center * MathF.Max(0f, 1f - d1 * 2f);
        }
    }

    /// <summary>Short tapered brush strokes (hair, creases, scratches), wrapping around the tile.</summary>
    private static void Strokes(float[] t, int count, float minLen, float maxLen, float width, float amount, float angle, float spread, int seed)
    {
        for (int s = 0; s < count; s++)
        {
            float x = Hash(s, 1, seed) * Size, y = Hash(s, 2, seed) * Size;
            float len = minLen + (maxLen - minLen) * Hash(s, 3, seed);
            float a = angle + (Hash(s, 4, seed) - 0.5f) * spread;
            float bend = (Hash(s, 5, seed) - 0.5f) * 0.5f;
            float strength = amount * (0.55f + 0.45f * Hash(s, 6, seed));
            int steps = (int)(len * 1.5f);
            for (int i = 0; i <= steps; i++)
            {
                float k = i / (float)steps;
                float w = width * MathF.Sin(MathF.PI * (0.12f + 0.88f * k)) + 0.3f;
                Dab(t, x, y, w, strength / 1.6f);
                x += MathF.Cos(a + bend * k) * len / steps;
                y += MathF.Sin(a + bend * k) * len / steps;
            }
        }
    }

    private static void Spots(float[] t, int count, float minR, float maxR, float amount, int seed)
    {
        for (int s = 0; s < count; s++)
            Dab(t, Hash(s, 1, seed) * Size, Hash(s, 2, seed) * Size, minR + (maxR - minR) * Hash(s, 3, seed), amount);
    }

    /// <summary>Soft-edged disc added to the tile, wrapping on both axes.</summary>
    private static void Dab(float[] t, float cx, float cy, float r, float amount)
    {
        int x0 = (int)MathF.Floor(cx - r - 1f), x1 = (int)MathF.Ceiling(cx + r + 1f);
        int y0 = (int)MathF.Floor(cy - r - 1f), y1 = (int)MathF.Ceiling(cy + r + 1f);
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            float d = MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            float cover = Math.Clamp(r + 0.5f - d, 0f, 1f);
            if (cover > 0f) t[Mod(y, Size) * Size + Mod(x, Size)] += amount * cover;
        }
    }

    private static float Noise(float x, float y, int px, int py, int seed)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int x0 = Mod(ix, px), x1 = Mod(ix + 1, px), y0 = Mod(iy, py), y1 = Mod(iy + 1, py);
        return float.Lerp(
            float.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx),
            float.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
    }

    private static int Mod(int a, int n) => (a % n + n) % n;

    private static float Hash(int a, int b, int seed)
    {
        unchecked
        {
            uint h = (uint)(a * 374761393 + b * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            h = (h ^ (h >> 11)) * 2654435761u;
            return ((h ^ (h >> 15)) & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
