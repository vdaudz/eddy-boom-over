using System.Numerics;

namespace EddyBoomOver.Core.Geometry;

/// <summary>
/// Pure C# organic curve, tapered ribbon, and fur-silhouette helpers for cartoon character rendering
/// (spec 009, CA-01..CA-03). Zero Godot dependency.
/// </summary>
public static class OrganicShape
{
    public static Vector2[] SampleQuadratic(Vector2 a, Vector2 ctrl, Vector2 b, int segments)
    {
        var pts = new Vector2[Math.Max(1, segments) + 1];
        SampleQuadratic(a, ctrl, b, pts);
        return pts;
    }

    /// <summary>Allocation-free variant (PF-06): fills <paramref name="dst"/> with <c>dst.Length - 1</c> segments.</summary>
    public static void SampleQuadratic(Vector2 a, Vector2 ctrl, Vector2 b, Span<Vector2> dst)
    {
        if (dst.Length == 0) return;
        int n = Math.Max(1, dst.Length - 1);
        for (int i = 0; i < dst.Length; i++)
        {
            float t = i / (float)n;
            float u = 1f - t;
            dst[i] = u * u * a + 2f * u * t * ctrl + t * t * b;
        }

        dst[0] = a;
        dst[^1] = b;
    }

    public static Vector2[] SampleCubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, int segments)
    {
        var pts = new Vector2[Math.Max(1, segments) + 1];
        SampleCubic(p0, p1, p2, p3, pts);
        return pts;
    }

    /// <summary>Allocation-free variant (PF-06): fills <paramref name="dst"/> with <c>dst.Length - 1</c> segments.</summary>
    public static void SampleCubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Span<Vector2> dst)
    {
        if (dst.Length == 0) return;
        int n = Math.Max(1, dst.Length - 1);
        for (int i = 0; i < dst.Length; i++)
        {
            float t = i / (float)n;
            float u = 1f - t;
            dst[i] =
                u * u * u * p0 +
                3f * u * u * t * p1 +
                3f * u * t * t * p2 +
                t * t * t * p3;
        }

        dst[0] = p0;
        dst[^1] = p3;
    }

    /// <summary>
    /// Builds a closed polygon (left side forward + right side backward) tapering from
    /// <paramref name="startWidth"/> to <paramref name="endWidth"/> along <paramref name="spine"/>.
    /// Safe against duplicate/very-close spine points.
    /// </summary>
    public static Vector2[] TaperedRibbon(ReadOnlySpan<Vector2> spine, float startWidth, float endWidth)
    {
        if (spine.Length < 2) return [];
        var poly = new Vector2[spine.Length * 2];
        TaperedRibbon(spine, startWidth, endWidth, poly);
        return poly;
    }

    /// <summary>Allocation-free variant (PF-06): <paramref name="poly"/> must hold <c>2 × spine.Length</c> points.</summary>
    public static void TaperedRibbon(ReadOnlySpan<Vector2> spine, float startWidth, float endWidth, Span<Vector2> poly)
    {
        int n = spine.Length;
        if (n < 2) return;
        if (poly.Length < n * 2) throw new ArgumentException("poly must hold 2 x spine.Length points", nameof(poly));

        var lastNormal = new Vector2(1f, 0f);

        for (int i = 0; i < n; i++)
        {
            Vector2 tangent = Vector2.Zero;
            if (i == 0)
                tangent = FindForward(spine, 0);
            else if (i == n - 1)
                tangent = FindBackward(spine, n - 1);
            else
            {
                var prev = FindBackward(spine, i);
                var next = FindForward(spine, i);
                var sum = prev + next;
                tangent = sum.LengthSquared() > 1e-6f ? sum : (next.LengthSquared() > 1e-6f ? next : prev);
            }

            Vector2 normal = lastNormal;
            float lenSq = tangent.LengthSquared();
            if (lenSq > 1e-6f)
            {
                var d = tangent / MathF.Sqrt(lenSq);
                normal = new Vector2(-d.Y, d.X);
                lastNormal = normal;
            }

            float t = i / (float)(n - 1);
            float hw = MathF.Max(0f, startWidth + (endWidth - startWidth) * t) * 0.5f;
            poly[i] = spine[i] - normal * hw;
            poly[n * 2 - 1 - i] = spine[i] + normal * hw;
        }
    }

    /// <summary>
    /// Closed slightly-tufted organic ellipse/fur silhouette bounded inside
    /// [rx - tuftAmp, rx + tuftAmp] x [ry - tuftAmp, ry + tuftAmp].
    /// </summary>
    public static Vector2[] FurBlob(Vector2 center, float rx, float ry, int segments, float tuftAmp, int tuftCount, int seed)
    {
        var pts = new Vector2[Math.Max(8, segments)];
        FurBlob(center, rx, ry, tuftAmp, tuftCount, seed, pts);
        return pts;
    }

    /// <summary>Allocation-free variant (PF-06): <c>dst.Length</c> is the number of segments.</summary>
    public static void FurBlob(Vector2 center, float rx, float ry, float tuftAmp, int tuftCount, int seed, Span<Vector2> pts)
    {
        int n = pts.Length;
        float amp = MathF.Max(0f, tuftAmp);
        float minR = MathF.Max(1f, MathF.Min(rx, ry));
        float phaseA = Hash(seed, 1) * MathF.Tau;
        float phaseB = Hash(seed, 2) * MathF.Tau;
        int freq = Math.Max(2, tuftCount);

        for (int i = 0; i < n; i++)
        {
            float a = MathF.Tau * i / n;
            float wave =
                0.68f * MathF.Sin(a * freq + phaseA) +
                0.32f * MathF.Sin(a * (freq + 3) + phaseB);
            float radialScale = 1f + (wave * amp) / minR;
            pts[i] = center + new Vector2(MathF.Cos(a) * rx * radialScale, MathF.Sin(a) * ry * radialScale);
        }
    }

    /// <summary>
    /// Rounds a closed polygon with a Catmull-Rom curve through every authored point: <c>dst.Length / points.Length</c>
    /// samples per side (spec 019). Allocation-free.
    /// </summary>
    public static void SmoothClosed(ReadOnlySpan<Vector2> points, Span<Vector2> dst)
    {
        int n = points.Length;
        if (n < 3) return;
        int per = dst.Length / n;
        for (int i = 0; i < n; i++)
        {
            var p0 = points[(i + n - 1) % n];
            var p1 = points[i];
            var p2 = points[(i + 1) % n];
            var p3 = points[(i + 2) % n];
            for (int k = 0; k < per; k++)
            {
                float t = k / (float)per, t2 = t * t, t3 = t2 * t;
                dst[i * per + k] = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
            }
        }
    }

    private static Vector2 FindForward(ReadOnlySpan<Vector2> spine, int index)
    {
        for (int j = index + 1; j < spine.Length; j++)
        {
            var d = spine[j] - spine[index];
            if (d.LengthSquared() > 1e-6f) return Vector2.Normalize(d);
        }

        return Vector2.Zero;
    }

    private static Vector2 FindBackward(ReadOnlySpan<Vector2> spine, int index)
    {
        for (int j = index - 1; j >= 0; j--)
        {
            var d = spine[index] - spine[j];
            if (d.LengthSquared() > 1e-6f) return Vector2.Normalize(d);
        }

        return Vector2.Zero;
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
