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
        int n = Math.Max(1, segments);
        var pts = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            float u = 1f - t;
            pts[i] = u * u * a + 2f * u * t * ctrl + t * t * b;
        }

        pts[0] = a;
        pts[^1] = b;
        return pts;
    }

    public static Vector2[] SampleCubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, int segments)
    {
        int n = Math.Max(1, segments);
        var pts = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            float u = 1f - t;
            pts[i] =
                u * u * u * p0 +
                3f * u * u * t * p1 +
                3f * u * t * t * p2 +
                t * t * t * p3;
        }

        pts[0] = p0;
        pts[^1] = p3;
        return pts;
    }

    /// <summary>
    /// Builds a closed polygon (left side forward + right side backward) tapering from
    /// <paramref name="startWidth"/> to <paramref name="endWidth"/> along <paramref name="spine"/>.
    /// Safe against duplicate/very-close spine points.
    /// </summary>
    public static Vector2[] TaperedRibbon(ReadOnlySpan<Vector2> spine, float startWidth, float endWidth)
    {
        int n = spine.Length;
        if (n < 2) return [];

        var poly = new Vector2[n * 2];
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

        return poly;
    }

    /// <summary>
    /// Closed slightly-tufted organic ellipse/fur silhouette bounded inside
    /// [rx - tuftAmp, rx + tuftAmp] x [ry - tuftAmp, ry + tuftAmp].
    /// </summary>
    public static Vector2[] FurBlob(Vector2 center, float rx, float ry, int segments, float tuftAmp, int tuftCount, int seed)
    {
        int n = Math.Max(8, segments);
        var pts = new Vector2[n];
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

        return pts;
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
