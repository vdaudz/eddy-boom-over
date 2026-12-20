using System.Numerics;

namespace EddyBoomOver.Core.World;

public readonly record struct BranchSegment(Vector2 A, Vector2 B, float WidthA, float WidthB, int Depth);

public readonly record struct LeafTuft(Vector2 Pos, float Rx, float Ry, float Rotation, float Shade);

public readonly record struct CanopyPlan(BranchSegment[] Branches, LeafTuft[] Leaves, Vector2[] MossAnchors);

/// <summary>
/// Deterministic gnarled swamp-tree skeleton generator: twisting trunk, primary limbs,
/// secondary twigs, shaded clustered leaf tufts, and hanging Spanish-moss anchors (spec 010).
/// Pure C# with zero Godot dependency.
/// </summary>
public static class FoliageCanopy
{
    public static CanopyPlan Build(Vector2 root, float height, float spread, int facing, int seed)
    {
        var branches = new List<BranchSegment>();
        var leaves = new List<LeafTuft>();
        var moss = new List<Vector2>();
        float f = facing >= 0 ? 1f : -1f;
        float h = MathF.Max(120f, height);
        float sp = MathF.Max(80f, spread);
        float baseW = MathF.Max(18f, h * 0.145f);

        // Twisted curved trunk in 4 segments tapering upward.
        var p0 = root;
        var p1 = root + new Vector2(f * sp * (0.06f + 0.08f * Hash(seed, 1)), -h * 0.25f);
        var p2 = p1 + new Vector2(f * sp * (0.14f + 0.12f * Hash(seed, 2)), -h * 0.28f);
        var p3 = p2 + new Vector2(f * sp * (0.18f + 0.1f * Hash(seed, 3)), -h * 0.25f);
        var p4 = p3 + new Vector2(f * sp * (0.08f + 0.1f * Hash(seed, 4)), -h * 0.20f);

        branches.Add(new BranchSegment(p0, p1, baseW, baseW * 0.76f, 0));
        branches.Add(new BranchSegment(p1, p2, baseW * 0.76f, baseW * 0.56f, 0));
        branches.Add(new BranchSegment(p2, p3, baseW * 0.56f, baseW * 0.36f, 0));
        branches.Add(new BranchSegment(p3, p4, baseW * 0.36f, baseW * 0.18f, 1));

        // Primary limbs fanning out left and right like real swamp oaks/cypresses.
        AddLimb(branches, leaves, moss, p2, new Vector2(-f * sp * (0.68f + 0.22f * Hash(seed, 5)), -h * (0.18f + 0.08f * Hash(seed, 6))), baseW * 0.38f, 1, seed + 101);
        AddLimb(branches, leaves, moss, Vector2.Lerp(p2, p3, 0.55f), new Vector2(f * sp * (0.72f + 0.24f * Hash(seed, 7)), -h * (0.16f + 0.08f * Hash(seed, 8))), baseW * 0.34f, 1, seed + 211);
        AddLimb(branches, leaves, moss, p3, new Vector2(-f * sp * (0.42f + 0.18f * Hash(seed, 9)), -h * (0.16f + 0.07f * Hash(seed, 10))), baseW * 0.24f, 1, seed + 307);

        // Crown cluster at top of main trunk.
        AddLeafCluster(leaves, moss, p4, sp * 0.34f, h * 0.14f, 10, seed + 409);

        return new CanopyPlan(branches.ToArray(), leaves.ToArray(), moss.ToArray());
    }

    private static void AddLimb(
        List<BranchSegment> branches,
        List<LeafTuft> leaves,
        List<Vector2> moss,
        Vector2 start,
        Vector2 delta,
        float startW,
        int depth,
        int seed)
    {
        var mid = start + delta * 0.52f + new Vector2((Hash(seed, 1) - 0.5f) * 26f, -18f - 20f * Hash(seed, 2));
        var tip = start + delta;
        float midW = startW * 0.68f;
        float tipW = MathF.Max(2.8f, startW * 0.28f);

        branches.Add(new BranchSegment(start, mid, startW, midW, depth));
        branches.Add(new BranchSegment(mid, tip, midW, tipW, depth + 1));

        moss.Add(mid + new Vector2(0f, 3f));

        // Secondary crooked twigs shooting off the main limb.
        float dirX = delta.X >= 0f ? 1f : -1f;
        var twigA = mid + new Vector2(dirX * (38f + 36f * Hash(seed, 3)), -32f - 28f * Hash(seed, 4));
        var twigB = tip + new Vector2(-dirX * (26f + 28f * Hash(seed, 5)), -26f - 24f * Hash(seed, 6));
        branches.Add(new BranchSegment(mid, twigA, midW * 0.65f, MathF.Max(2f, midW * 0.22f), depth + 1));
        branches.Add(new BranchSegment(tip, twigB, tipW, MathF.Max(1.6f, tipW * 0.42f), Math.Min(3, depth + 2)));

        AddLeafCluster(leaves, moss, tip, 72f + 28f * Hash(seed, 7), 34f + 16f * Hash(seed, 8), 8, seed + 17);
        AddLeafCluster(leaves, moss, twigA, 58f + 24f * Hash(seed, 9), 28f + 14f * Hash(seed, 10), 6, seed + 29);
        AddLeafCluster(leaves, moss, twigB, 46f + 20f * Hash(seed, 11), 24f + 10f * Hash(seed, 12), 5, seed + 41);
    }

    private static void AddLeafCluster(
        List<LeafTuft> leaves,
        List<Vector2> moss,
        Vector2 center,
        float rx,
        float ry,
        int count,
        int seed)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (Hash(seed + i * 13, 1) - 0.5f) * MathF.Tau;
            float dist = MathF.Sqrt(Hash(seed + i * 17, 2));
            var pos = center + new Vector2(MathF.Cos(angle) * rx * dist, MathF.Sin(angle) * ry * dist - ry * 0.16f);
            float lr = 18f + 20f * Hash(seed + i * 19, 3);
            float lry = lr * (0.58f + 0.28f * Hash(seed + i * 23, 4));
            float rot = (Hash(seed + i * 29, 5) - 0.5f) * 0.7f;
            // Higher tufts are sunlit (shade -> 1), lower tufts stay shadowed (shade -> 0).
            float normY = Math.Clamp((center.Y + ry * 0.8f - pos.Y) / MathF.Max(1f, ry * 1.9f), 0f, 1f);
            float shade = Math.Clamp(normY * 0.82f + Hash(seed + i * 31, 6) * 0.18f, 0f, 1f);
            leaves.Add(new LeafTuft(pos, lr, lry, rot, shade));
        }

        moss.Add(center + new Vector2((Hash(seed, 47) - 0.5f) * rx * 0.55f, ry * 0.22f));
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
