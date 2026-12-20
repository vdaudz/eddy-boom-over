namespace EddyBoomOver.Core.World;

public readonly record struct StoneBlock(
    float X,
    float Y,
    float Width,
    float Height,
    float Tone,
    bool HasCrack,
    float MossTint);

public readonly record struct MossCushion(
    float X,
    float Width,
    float Depth,
    float DripLength);

public readonly record struct RootAnchor(
    float X,
    float Length,
    int Seed);

public readonly record struct StoneWallPlan(
    StoneBlock[] Blocks,
    MossCushion[] Moss,
    RootAnchor[] Roots,
    float[] LeftNotches,
    float[] RightNotches);

/// <summary>
/// Deterministic procedural layout for mossy stone cliff walls (spec 008, DA-01/DA-02).
/// Pure C# with no Godot dependency.
/// </summary>
public static class StoneWallLayout
{
    public const float TopCap = 18f;
    private const float SideMargin = 6f;
    private const float BottomMargin = 4f;
    private const float MinBlockSize = 10f;

    public static StoneWallPlan Build(float width, float height, int seed)
    {
        var blocks = new List<StoneBlock>();
        var moss = new List<MossCushion>();
        var roots = new List<RootAnchor>();

        float minX = SideMargin;
        float maxX = width - SideMargin;
        float maxY = height - BottomMargin;

        if (maxX - minX >= MinBlockSize && maxY - TopCap >= MinBlockSize)
        {
            float y = TopCap;
            int row = 0;
            while (y + MinBlockSize <= maxY)
            {
                float rowH = 44f + 10f * Hash(seed + row * 17, 1);
                if (maxY - (y + rowH) < MinBlockSize) rowH = maxY - y;
                float mortarY = row == 0 ? 3f : 4f;
                float bh = rowH - mortarY;
                if (bh < MinBlockSize)
                {
                    if (maxY - y >= MinBlockSize) bh = maxY - y;
                    else break;
                }

                float stagger = (row % 2 == 0 ? 0f : 0.48f) * (58f + 36f * Hash(seed + row * 23, 2));
                float x = minX - stagger;
                int col = 0;
                while (x < maxX - 2f)
                {
                    float targetW = 56f + 62f * Hash(seed + row * 37 + col * 13, 3);
                    float mortarX = 4.5f;
                    float bx0 = MathF.Max(x + mortarX * 0.5f, minX);
                    float bx1 = MathF.Min(x + targetW - mortarX * 0.5f, maxX);

                    // Merge tiny trailing sliver into the final stone when possible.
                    if (maxX - (x + targetW) > 0f && maxX - (x + targetW) < MinBlockSize + mortarX)
                        bx1 = maxX;

                    float bw = bx1 - bx0;
                    if (bw >= MinBlockSize)
                    {
                        float tone = Hash(seed + row * 53 + col * 19, 4);
                        bool hasCrack = Hash(seed + row * 67 + col * 29, 5) > 0.72f;
                        float mossTint = Hash(seed + row * 71 + col * 31, 6);
                        blocks.Add(new StoneBlock(bx0, y, bw, bh, tone, hasCrack, mossTint));
                    }

                    if (bx1 >= maxX - 0.01f) break;
                    x += targetW;
                    col++;
                }

                y += rowH;
                row++;
            }
        }

        // Moss cushions along the upper lip.
        float mx = 22f * Hash(seed + 101, 7);
        int mi = 0;
        while (mx < width - 16f)
        {
            float mw = 34f + 56f * Hash(seed + 113 + mi * 11, 8);
            if (mx + mw > width - 8f) mw = MathF.Max(18f, width - 8f - mx);
            float depth = 10f + 16f * Hash(seed + 127 + mi * 17, 9);
            float drip = Hash(seed + 131 + mi * 23, 10) > 0.42f
                ? 14f + 36f * Hash(seed + 139 + mi * 29, 11)
                : 0f;
            if (drip > height - 10f) drip = MathF.Max(0f, height - 10f);
            moss.Add(new MossCushion(mx + mw * 0.5f, mw, depth, drip));
            mx += mw + 16f + 64f * Hash(seed + 149 + mi * 31, 12);
            mi++;
        }

        // Knotted roots hanging from under the moss on substantial rock masses.
        if (width >= 300f && height >= 180f)
        {
            float rx = 70f + 110f * Hash(seed + 211, 13);
            int ri = 0;
            while (rx < width - 70f)
            {
                float maxLen = MathF.Min(height * 0.52f, 220f);
                float len = 95f + (maxLen - 95f) * Hash(seed + 223 + ri * 19, 14);
                roots.Add(new RootAnchor(rx, MathF.Max(60f, len), seed + 233 + ri * 37));
                rx += 220f + 260f * Hash(seed + 241 + ri * 41, 15);
                ri++;
            }
        }

        int vSteps = Math.Max(2, (int)MathF.Ceiling(height / 95f));
        var leftNotches = new float[vSteps + 1];
        var rightNotches = new float[vSteps + 1];
        leftNotches[0] = 0f;
        rightNotches[0] = 0f;
        for (int i = 1; i <= vSteps; i++)
        {
            if (i == vSteps)
            {
                leftNotches[i] = 0f;
                rightNotches[i] = 0f;
            }
            else
            {
                leftNotches[i] = -6f + 14f * Hash(seed + 307 + i * 17, 16);
                rightNotches[i] = -6f + 14f * Hash(seed + 311 + i * 19, 17);
            }
        }

        return new StoneWallPlan(blocks.ToArray(), moss.ToArray(), roots.ToArray(), leftNotches, rightNotches);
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
