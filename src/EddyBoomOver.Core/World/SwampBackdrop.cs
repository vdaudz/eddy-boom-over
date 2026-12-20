namespace EddyBoomOver.Core.World;

public readonly record struct SwampTreeDef(
    float X,
    float Height,
    float TrunkWidth,
    float Lean,
    float CanopyRadius,
    int MossCount,
    int Seed);

/// <summary>
/// Pure math helpers for seamless parallax ridges and spaced swamp trees (spec 008, DA-03/DA-04).
/// </summary>
public static class SwampBackdrop
{
    /// <summary>Strict Euclidean wrap into (-tileWidth, 0] for seamless parallax scrolling.</summary>
    public static float WrapOffset(float cameraX, float factor, float tileWidth)
    {
        if (tileWidth <= 0f) return 0f;
        float raw = cameraX * factor;
        float mod = raw % tileWidth;
        if (mod < 0f) mod += tileWidth;
        return mod == 0f ? 0f : -mod;
    }

    /// <summary>Smooth periodic multi-harmonic ridge with samples+1 entries where [0] == [^1].</summary>
    public static float[] BuildRidge(float tileWidth, float baseHeight, float amplitude, int samples, int seed)
    {
        int n = Math.Max(4, samples);
        var heights = new float[n + 1];
        float p1 = Hash(seed, 1) * MathF.Tau;
        float p2 = Hash(seed, 2) * MathF.Tau;
        float p3 = Hash(seed, 3) * MathF.Tau;
        float p4 = Hash(seed, 4) * MathF.Tau;

        for (int i = 0; i <= n; i++)
        {
            float t = i == n ? 0f : i / (float)n;
            float angle = t * MathF.Tau;
            float wave =
                0.50f * MathF.Sin(angle * 2f + p1) +
                0.28f * MathF.Sin(angle * 3f + p2) +
                0.15f * MathF.Sin(angle * 5f + p3) +
                0.07f * MathF.Sin(angle * 8f + p4);
            heights[i] = baseHeight + wave * amplitude;
        }

        // Guarantee exact closure even under floating-point quirks.
        heights[^1] = heights[0];
        return heights;
    }

    /// <summary>Places swamp trees deterministically around [0, tileWidth) respecting circular minSpacing.</summary>
    public static SwampTreeDef[] BuildTrees(float tileWidth, int seed, int count, float minSpacing)
    {
        if (tileWidth <= 0f || count <= 0) return [];
        float maxFit = minSpacing > 0f ? MathF.Floor(tileWidth / minSpacing) : count;
        int target = Math.Min(count, Math.Max(1, (int)maxFit));
        var trees = new List<SwampTreeDef>(target);

        float cell = tileWidth / target;
        int attempt = 0;
        while (trees.Count < target && attempt < target * 40)
        {
            float x;
            if (attempt < target)
            {
                float jitter = (Hash(seed + attempt * 17, 11) - 0.5f) * cell * 0.65f;
                x = (attempt + 0.5f) * cell + jitter;
            }
            else
            {
                x = Hash(seed + attempt * 23, 12) * tileWidth;
            }

            x %= tileWidth;
            if (x < 0f) x += tileWidth;

            bool ok = true;
            foreach (var existing in trees)
            {
                float dx = MathF.Abs(x - existing.X);
                float circular = MathF.Min(dx, tileWidth - dx);
                if (circular < minSpacing)
                {
                    ok = false;
                    break;
                }
            }

            if (ok)
            {
                int ts = seed * 97 + trees.Count * 31 + 13;
                float height = 340f + 220f * Hash(ts, 1);
                float trunkW = 36f + 44f * Hash(ts, 2);
                float lean = (Hash(ts, 3) - 0.5f) * 90f;
                float canopyR = 110f + 85f * Hash(ts, 4);
                int mossCount = 3 + (int)(Hash(ts, 5) * 5f);
                trees.Add(new SwampTreeDef(x, height, trunkW, lean, canopyR, mossCount, ts));
            }

            attempt++;
        }

        trees.Sort((a, b) => a.X.CompareTo(b.X));
        return trees.ToArray();
    }

    private static float Hash(int a, int b)
    {
        unchecked
        {
            uint h = (uint)(a * 374761393 + b * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
