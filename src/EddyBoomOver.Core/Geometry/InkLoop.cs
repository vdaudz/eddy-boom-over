using System.Numerics;

namespace EddyBoomOver.Core.Geometry;

/// <summary>
/// Closed ink outline as a single ring mesh with mitred corners and feathered edges (spec 019, CP-12): one draw call and
/// an even line, where a polyline plus one disc per joint looked like a string of beads up close.
/// Columns: feather, ink, ink, feather.
/// </summary>
public static class InkLoop
{
    public const int Columns = 4;
    private const float Feather = 0.9f;

    /// <summary>Longest corner, relative to the half width: pointed like a pen stroke, never a needle.</summary>
    private const float MiterLimit = 2f;

    private static readonly Dictionary<int, int[]> IndexCache = new();

    public static int VertexCount(int points) => points * Columns;

    /// <summary>Triangle list for a loop of <paramref name="points"/> points (cached; main thread only).</summary>
    public static int[] Indices(int points)
    {
        if (IndexCache.TryGetValue(points, out var idx)) return idx;
        idx = new int[points * (Columns - 1) * 6];
        int o = 0;
        for (int i = 0; i < points; i++)
        for (int c = 0; c < Columns - 1; c++)
        {
            int a = i * Columns + c, b = a + 1, d = (i + 1) % points * Columns + c, e = d + 1;
            idx[o++] = a; idx[o++] = b; idx[o++] = e;
            idx[o++] = a; idx[o++] = e; idx[o++] = d;
        }

        IndexCache[points] = idx;
        return idx;
    }

    public static void Build(ReadOnlySpan<Vector2> loop, float width, Span<Vector2> dst)
    {
        int n = loop.Length;
        float half = width * 0.5f;
        var into = Direction(loop, n - 1);
        for (int i = 0; i < n; i++)
        {
            var from = Vector2.DistanceSquared(loop[i], loop[(i + 1) % n]) > 1e-6f ? Direction(loop, i) : into;
            var n0 = new Vector2(-into.Y, into.X);
            var n1 = new Vector2(-from.Y, from.X);
            var sum = n0 + n1;
            var normal = sum.LengthSquared() > 1e-4f ? Vector2.Normalize(sum) : n1;
            float miter = MathF.Min(MiterLimit, 1f / MathF.Max(0.1f, Vector2.Dot(normal, n1)));
            var side = normal * miter;
            dst[i * Columns] = loop[i] - side * (half + Feather * 0.5f);
            dst[i * Columns + 1] = loop[i] - side * MathF.Max(0f, half);
            dst[i * Columns + 2] = loop[i] + side * MathF.Max(0f, half);
            dst[i * Columns + 3] = loop[i] + side * (half + Feather * 0.5f);
            into = from;
        }
    }

    /// <summary>Unit direction of the first non-empty side starting at <paramref name="i"/>.</summary>
    private static Vector2 Direction(ReadOnlySpan<Vector2> loop, int i)
    {
        int n = loop.Length;
        for (int k = 0; k < n; k++)
        {
            var d = loop[(i + k + 1) % n] - loop[(i + k) % n];
            float l = d.LengthSquared();
            if (l > 1e-6f) return d / MathF.Sqrt(l);
        }

        return Vector2.UnitX;
    }
}
