using System.Numerics;
using EddyBoomOver.Core.Geometry;
using EddyBoomOver.Core.Level;

namespace EddyBoomOver.Core.World;

public enum MapIslandId
{
    Swamp,
    SwampUpper,
    Beach,
    Volcano,
    VolcanoCaldera,
    Mystery,
}

/// <summary>Convex south-facing cliff quad ready for painter's-order rendering.</summary>
public readonly record struct CliffFacet(
    Vector2 TopA,
    Vector2 TopB,
    Vector2 BottomB,
    Vector2 BottomA,
    float LightBias,
    float SortY);

/// <summary>
/// Pure C# geometry for the flattened Super Mario-style world map (spec 012, Revision 2).
/// All contours are authored clockwise in screen space (Y-down) and star-shaped around their
/// interior so Catmull-Rom sampling and radial expansion never self-intersect.
/// </summary>
public static class WorldMapLayout
{
    // Normalized [0..1] clockwise control points (Y-down).
    private static readonly Vector2[] SwampControls =
    [
        new(0.065f, 0.36f),
        new(0.115f, 0.30f),
        new(0.195f, 0.31f),
        new(0.265f, 0.38f),
        new(0.295f, 0.47f),
        new(0.285f, 0.57f),
        new(0.290f, 0.67f),
        new(0.235f, 0.74f),
        new(0.155f, 0.755f),
        new(0.085f, 0.72f),
        new(0.048f, 0.62f),
        new(0.055f, 0.48f),
    ];

    private static readonly Vector2[] SwampUpperControls =
    [
        new(0.072f, 0.34f),
        new(0.120f, 0.305f),
        new(0.172f, 0.32f),
        new(0.186f, 0.385f),
        new(0.168f, 0.445f),
        new(0.115f, 0.455f),
        new(0.072f, 0.43f),
        new(0.060f, 0.385f),
    ];

    private static readonly Vector2[] BeachControls =
    [
        new(0.325f, 0.245f),
        new(0.395f, 0.205f),
        new(0.468f, 0.225f),
        new(0.515f, 0.295f),
        new(0.505f, 0.385f),
        new(0.455f, 0.425f),
        new(0.385f, 0.420f),
        new(0.325f, 0.415f),
        new(0.290f, 0.365f),
        new(0.295f, 0.295f),
    ];

    private static readonly Vector2[] VolcanoControls =
    [
        new(0.505f, 0.44f),
        new(0.595f, 0.405f),
        new(0.680f, 0.435f),
        new(0.730f, 0.525f),
        new(0.735f, 0.640f),
        new(0.695f, 0.745f),
        new(0.610f, 0.785f),
        new(0.520f, 0.765f),
        new(0.468f, 0.680f),
        new(0.465f, 0.555f),
    ];

    private static readonly Vector2[] VolcanoCalderaControls =
    [
        new(0.540f, 0.435f),
        new(0.595f, 0.415f),
        new(0.650f, 0.435f),
        new(0.675f, 0.485f),
        new(0.655f, 0.535f),
        new(0.595f, 0.555f),
        new(0.535f, 0.535f),
        new(0.518f, 0.485f),
    ];

    private static readonly Vector2[] MysteryControls =
    [
        new(0.775f, 0.315f),
        new(0.845f, 0.270f),
        new(0.920f, 0.305f),
        new(0.955f, 0.405f),
        new(0.945f, 0.535f),
        new(0.895f, 0.625f),
        new(0.815f, 0.635f),
        new(0.760f, 0.565f),
        new(0.752f, 0.430f),
    ];

    // Normalized inner control points (p1, p2) for cubic Bézier routes connecting MapNodes[i] -> MapNodes[i+1].
    private static readonly (Vector2 C1, Vector2 C2)[] RouteControls =
    [
        (new(0.255f, 0.530f), new(0.300f, 0.405f)), // 1-1 -> P-1 via wooden bridge around (0.285, 0.45)
        (new(0.455f, 0.460f), new(0.485f, 0.640f)), // P-1 -> 2-1 across strait onto lower basalt shelf
        (new(0.715f, 0.630f), new(0.750f, 0.510f)), // 2-1 -> 3-1 via broken bridge into mist
    ];

    public static IReadOnlyList<Vector2> ControlPoints(MapIslandId id) => id switch
    {
        MapIslandId.Swamp => SwampControls,
        MapIslandId.SwampUpper => SwampUpperControls,
        MapIslandId.Beach => BeachControls,
        MapIslandId.Volcano => VolcanoControls,
        MapIslandId.VolcanoCaldera => VolcanoCalderaControls,
        MapIslandId.Mystery => MysteryControls,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    /// <summary>Samples a closed Catmull-Rom curve for an island scaled to <paramref name="viewportSize"/>.</summary>
    public static void SampleIsland(MapIslandId id, Vector2 viewportSize, Span<Vector2> dst)
    {
        if (dst.Length == 0) return;
        var ctrl = ControlPoints(id);
        int m = ctrl.Count;
        int n = dst.Length;
        const float tension = 0.45f;

        for (int i = 0; i < n; i++)
        {
            float u = i * m / (float)n;
            int seg = (int)MathF.Floor(u) % m;
            float t = u - MathF.Floor(u);

            var p0 = ctrl[(seg - 1 + m) % m];
            var p1 = ctrl[seg];
            var p2 = ctrl[(seg + 1) % m];
            var p3 = ctrl[(seg + 2) % m];

            float t2 = t * t;
            float t3 = t2 * t;
            var m1 = (p2 - p0) * tension;
            var m2 = (p3 - p1) * tension;

            var pos =
                (2f * t3 - 3f * t2 + 1f) * p1 +
                (t3 - 2f * t2 + t) * m1 +
                (-2f * t3 + 3f * t2) * p2 +
                (t3 - t2) * m2;

            dst[i] = new Vector2(pos.X * viewportSize.X, pos.Y * viewportSize.Y);
        }
    }

    public static Vector2[] SampleIsland(MapIslandId id, Vector2 viewportSize, int sampleCount = 48)
    {
        var pts = new Vector2[Math.Max(8, sampleCount)];
        SampleIsland(id, viewportSize, pts);
        return pts;
    }

    /// <summary>Radially expands a star-shaped contour around its centroid with elliptical padding and offset.</summary>
    public static void ExpandRadial(ReadOnlySpan<Vector2> contour, float padX, float padY, Vector2 offset, Span<Vector2> dst)
    {
        int n = contour.Length;
        if (n == 0) return;
        if (dst.Length < n) throw new ArgumentException("dst must be at least as long as contour", nameof(dst));

        var centroid = Vector2.Zero;
        for (int i = 0; i < n; i++) centroid += contour[i];
        centroid /= n;

        for (int i = 0; i < n; i++)
        {
            var d = contour[i] - centroid;
            float len = d.Length();
            if (len < 1e-4f)
            {
                dst[i] = contour[i] + offset;
                continue;
            }

            var dir = d / len;
            dst[i] = contour[i] + new Vector2(dir.X * padX, dir.Y * padY) + offset;
        }
    }

    /// <summary>
    /// Builds convex south-facing cliff quads extruded strictly downward by <paramref name="cliffHeight"/>,
    /// sorted back-to-front by <see cref="CliffFacet.SortY"/> for clean painter's-order rendering.
    /// </summary>
    public static List<CliffFacet> BuildCliffFacets(ReadOnlySpan<Vector2> topContour, float cliffHeight)
    {
        var result = new List<CliffFacet>();
        int n = topContour.Length;
        if (n < 3 || cliffHeight <= 0f) return result;

        bool flip = SignedArea(topContour) < 0f;
        for (int i = 0; i < n; i++)
        {
            var a = flip ? topContour[(n - i) % n] : topContour[i];
            var b = flip ? topContour[(n - i - 1 + n) % n] : topContour[(i + 1) % n];
            var edge = b - a;
            float len = edge.Length();
            if (len < 1e-4f) continue;

            // Outward normal for clockwise winding in Y-down screen space.
            var normal = new Vector2(edge.Y / len, -edge.X / len);
            if (normal.Y <= 0.04f) continue;

            var bottomA = new Vector2(a.X, a.Y + cliffHeight);
            var bottomB = new Vector2(b.X, b.Y + cliffHeight);
            float lightBias = -normal.X; // positive on sun-lit west face, negative on shaded east face
            float sortY = MathF.Min(a.Y, b.Y);
            result.Add(new CliffFacet(a, b, bottomB, bottomA, lightBias, sortY));
        }

        result.Sort((x, y) => x.SortY.CompareTo(y.SortY));
        return result;
    }

    /// <summary>Signed polygon area: positive when clockwise in Y-down screen coordinates.</summary>
    public static float SignedArea(ReadOnlySpan<Vector2> poly)
    {
        int n = poly.Length;
        if (n < 3) return 0f;
        float sum = 0f;
        for (int i = 0; i < n; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % n];
            sum += a.X * b.Y - b.X * a.Y;
        }

        return sum * 0.5f;
    }

    /// <summary>Ray-casting point-in-polygon check.</summary>
    public static bool PointInPolygon(ReadOnlySpan<Vector2> poly, Vector2 point)
    {
        int n = poly.Length;
        if (n < 3) return false;
        bool inside = false;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            var pi = poly[i];
            var pj = poly[j];
            bool intersects = ((pi.Y > point.Y) != (pj.Y > point.Y)) &&
                              (point.X < (pj.X - pi.X) * (point.Y - pi.Y) / (pj.Y - pi.Y) + pi.X);
            if (intersects) inside = !inside;
        }

        return inside;
    }

    public static int RouteSegmentCount => RouteControls.Length;

    /// <summary>Evaluates a point along the cubic Bézier route between MapNodes[segmentIndex] and [segmentIndex + 1].</summary>
    public static Vector2 SampleRoutePoint(int segmentIndex, float t, Vector2 viewportSize)
    {
        if (segmentIndex < 0 || segmentIndex >= RouteControls.Length)
            throw new ArgumentOutOfRangeException(nameof(segmentIndex));

        t = Math.Clamp(t, 0f, 1f);
        var nodes = LevelCatalog.MapNodes;
        var p0 = Scale(nodes[segmentIndex].MapNormPos, viewportSize);
        var p3 = Scale(nodes[segmentIndex + 1].MapNormPos, viewportSize);
        var (c1Norm, c2Norm) = RouteControls[segmentIndex];
        var p1 = Scale(c1Norm, viewportSize);
        var p2 = Scale(c2Norm, viewportSize);

        float u = 1f - t;
        return
            u * u * u * p0 +
            3f * u * u * t * p1 +
            3f * u * t * t * p2 +
            t * t * t * p3;
    }

    /// <summary>Allocation-free sampling of a route segment into <paramref name="dst"/>.</summary>
    public static void SampleRoute(int segmentIndex, Vector2 viewportSize, Span<Vector2> dst)
    {
        if (segmentIndex < 0 || segmentIndex >= RouteControls.Length)
            throw new ArgumentOutOfRangeException(nameof(segmentIndex));
        if (dst.Length == 0) return;

        var nodes = LevelCatalog.MapNodes;
        var p0 = Scale(nodes[segmentIndex].MapNormPos, viewportSize);
        var p3 = Scale(nodes[segmentIndex + 1].MapNormPos, viewportSize);
        var (c1Norm, c2Norm) = RouteControls[segmentIndex];
        var p1 = Scale(c1Norm, viewportSize);
        var p2 = Scale(c2Norm, viewportSize);
        OrganicShape.SampleCubic(p0, p1, p2, p3, dst);
    }

    /// <summary>Moves continuously along the route chain between any two node indices (forward or backward).</summary>
    public static Vector2 EvalHeroPosition(int fromIndex, int toIndex, float t, Vector2 viewportSize)
    {
        var nodes = LevelCatalog.MapNodes;
        fromIndex = Math.Clamp(fromIndex, 0, nodes.Count - 1);
        toIndex = Math.Clamp(toIndex, 0, nodes.Count - 1);
        t = Math.Clamp(t, 0f, 1f);

        if (fromIndex == toIndex)
            return Scale(nodes[fromIndex].MapNormPos, viewportSize);

        int steps = Math.Abs(toIndex - fromIndex);
        int dir = toIndex > fromIndex ? 1 : -1;
        float scaled = t * steps;
        int hop = Math.Min(steps - 1, (int)MathF.Floor(scaled));
        float localT = scaled - hop;

        int a = fromIndex + hop * dir;
        int b = a + dir;
        int seg = Math.Min(a, b);
        float segT = dir > 0 ? localT : 1f - localT;
        return SampleRoutePoint(seg, segT, viewportSize);
    }

    private static Vector2 Scale(Vector2 norm, Vector2 size) => new(norm.X * size.X, norm.Y * size.Y);
}
