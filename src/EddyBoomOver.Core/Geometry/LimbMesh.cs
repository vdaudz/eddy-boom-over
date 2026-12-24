using System.Numerics;

namespace EddyBoomOver.Core.Geometry;

/// <summary>One vertex of a <see cref="LimbMesh"/>.</summary>
/// <param name="Position">Same space as the spine.</param>
/// <param name="Uv">Texture coordinates in pixels: X along the limb, Y across it.</param>
/// <param name="Normal">Direction from the spine to the surface, 0 on the spine: feeds the shading.</param>
/// <param name="Ink">1 on the outline, 0 on the fill.</param>
/// <param name="Alpha">0 on the outer feather that anti-aliases the silhouette.</param>
public readonly record struct LimbVertex(Vector2 Position, Vector2 Uv, Vector2 Normal, float Ink, float Alpha);

/// <summary>
/// Tapered limb (leg, arm, tail, tentacle) as a single triangle mesh: feather, ink, shaded fill and round caps
/// (spec 019, CP-03). Replaces one line and one disc per segment, times two for the outline.
/// Allocation-free: the caller owns the vertex buffer, index lists are cached per spine length.
/// </summary>
public static class LimbMesh
{
    /// <summary>Across the limb: feather, ink, ink, fill, fill (spine), fill, ink, ink, feather.</summary>
    public const int Columns = 9;

    /// <summary>Extra cross-sections rounding each end.</summary>
    private const int CapStations = 4;

    private const float Feather = 0.9f;
    private const float InnerBlend = 0.4f;

    private static readonly Dictionary<int, int[]> IndexCache = new();

    public static int StationCount(int spinePoints) => spinePoints + 2 * CapStations;
    public static int VertexCount(int spinePoints) => StationCount(spinePoints) * Columns;

    /// <summary>Triangle list for a spine of <paramref name="spinePoints"/> points (cached; main thread only).</summary>
    public static int[] Indices(int spinePoints)
    {
        if (IndexCache.TryGetValue(spinePoints, out var idx)) return idx;
        int stations = StationCount(spinePoints);
        idx = new int[(stations - 1) * (Columns - 1) * 6];
        int o = 0;
        for (int s = 0; s < stations - 1; s++)
        for (int c = 0; c < Columns - 1; c++)
        {
            int a = s * Columns + c, b = a + 1, d = a + Columns, e = d + 1;
            idx[o++] = a; idx[o++] = b; idx[o++] = e;
            idx[o++] = a; idx[o++] = e; idx[o++] = d;
        }

        IndexCache[spinePoints] = idx;
        return idx;
    }

    /// <summary>Smooth curve through three joints (hip, knee, foot): no pinched elbow. The middle joint is hit at the center.</summary>
    public static void Joint(Vector2 a, Vector2 joint, Vector2 b, Span<Vector2> dst) =>
        OrganicShape.SampleQuadratic(a, 2f * joint - (a + b) * 0.5f, b, dst);

    /// <summary>Spine samples per joint of a <see cref="Tube"/>.</summary>
    public const int TubeSteps = 6;

    public static int TubePoints(int joints) => (joints - 1) * TubeSteps + 1;

    /// <summary>Smooth spine through every joint, with the radius eased from one joint to the next (CP-23).</summary>
    /// <param name="spine">At least <see cref="TubePoints"/> long, like <paramref name="r"/>.</param>
    public static void Tube(ReadOnlySpan<Vector2> joints, ReadOnlySpan<float> radii, Span<Vector2> spine, Span<float> r)
    {
        int n = joints.Length;
        for (int i = 0; i < n - 1; i++)
        {
            Vector2 p1 = joints[i], p2 = joints[i + 1];
            var p0 = i > 0 ? joints[i - 1] : 2f * p1 - p2;
            var p3 = i < n - 2 ? joints[i + 2] : 2f * p2 - p1;
            for (int k = 0; k < TubeSteps; k++)
            {
                float t = k / (float)TubeSteps, t2 = t * t, t3 = t2 * t;
                spine[i * TubeSteps + k] = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
                r[i * TubeSteps + k] = radii[i] + (radii[i + 1] - radii[i]) * t2 * (3f - 2f * t);
            }
        }

        spine[(n - 1) * TubeSteps] = joints[n - 1];
        r[(n - 1) * TubeSteps] = radii[n - 1];
    }

    /// <param name="dst">At least <see cref="VertexCount"/> vertices.</param>
    public static void Build(ReadOnlySpan<Vector2> spine, float widthStart, float widthEnd, float outline, Span<LimbVertex> dst)
    {
        int n = spine.Length;
        if (n < 2) throw new ArgumentException("a limb needs at least 2 points", nameof(spine));
        Span<float> radii = n <= 64 ? stackalloc float[n] : new float[n];
        for (int i = 0; i < n; i++) radii[i] = (widthStart + (widthEnd - widthStart) * (i / (float)(n - 1))) * 0.5f;
        Build(spine, radii, outline, dst);
    }

    /// <param name="radii">Half width of the limb at each point of the spine.</param>
    public static void Build(ReadOnlySpan<Vector2> spine, ReadOnlySpan<float> radii, float outline, Span<LimbVertex> dst)
    {
        int n = spine.Length;
        if (n < 2) throw new ArgumentException("a limb needs at least 2 points", nameof(spine));
        if (radii.Length < n) throw new ArgumentException("one radius per point", nameof(radii));
        if (dst.Length < VertexCount(n)) throw new ArgumentException("vertex buffer too small", nameof(dst));

        // Unit normals, safe against coincident points.
        Span<Vector2> ribbon = n <= 64 ? stackalloc Vector2[n * 2] : new Vector2[n * 2];
        OrganicShape.TaperedRibbon(spine, 2f, 2f, ribbon);

        int station = 0;
        float along = 0f;
        for (int i = 0; i < n; i++)
        {
            var normal = ribbon[n * 2 - 1 - i] - spine[i];
            var forward = new Vector2(normal.Y, -normal.X);
            float r = MathF.Max(0.25f, radii[i]);
            if (i > 0) along += Vector2.Distance(spine[i - 1], spine[i]);

            if (i == 0)
                for (int k = CapStations; k > 0; k--)
                    Station(spine[0], normal, -forward, r, outline, along, -1f, k / (float)CapStations, dst[(station++ * Columns)..]);
            Station(spine[i], normal, forward, r, outline, along, 1f, 0f, dst[(station++ * Columns)..]);
            if (i == n - 1)
                for (int k = 1; k <= CapStations; k++)
                    Station(spine[i], normal, forward, r, outline, along, 1f, k / (float)CapStations, dst[(station++ * Columns)..]);
        }
    }

    /// <param name="cap">0 = flat cross-section, 1 = tip of the round cap in the direction <paramref name="outward"/>.</param>
    private static void Station(Vector2 center, Vector2 normal, Vector2 outward, float r, float outline, float along, float way, float cap, Span<LimbVertex> dst)
    {
        float sin = MathF.Sin(cap * MathF.PI * 0.5f), cos = MathF.Cos(cap * MathF.PI * 0.5f);
        float inner = MathF.Min(InnerBlend, r * 0.4f);
        float ink = r + outline;
        Span<float> radius = [ink + Feather, ink, r + inner, r - inner, 0f, r - inner, r + inner, ink, ink + Feather];
        for (int c = 0; c < Columns; c++)
        {
            float side = c < 4 ? -1f : c > 4 ? 1f : 0f;
            // The spine column follows the cap of the fill, so the middle stays covered up to the tip.
            float ahead = (c == 4 ? r - inner : radius[c]) * sin;
            var dir = normal * (side * cos) + outward * sin;
            dst[c] = new LimbVertex(
                center + normal * (side * cos * radius[c]) + outward * ahead,
                new Vector2(along + way * ahead, side * cos * radius[c]),
                dir,
                c is 3 or 4 or 5 || outline <= 0f ? 0f : 1f,
                c is 0 or Columns - 1 ? 0f : 1f);
        }
    }
}
