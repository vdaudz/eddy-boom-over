using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Combat;

/// <summary>Crossed boss laser beam segment with thickness (spec 014, HL-08).</summary>
public readonly record struct LaserBeam(Vector2 Start, Vector2 End, float HalfWidth = 10f)
{
    /// <summary>Exact segment-vs-AABB intersection using Liang-Barsky slab clipping on the inflated box.</summary>
    public bool Hits(Aabb box)
    {
        var r = box.Inflate(HalfWidth);
        Vector2 d = End - Start;
        float tMin = 0f;
        float tMax = 1f;

        if (!Clip(Start.X, d.X, r.Left, r.Right, ref tMin, ref tMax)) return false;
        if (!Clip(Start.Y, d.Y, r.Top, r.Bottom, ref tMin, ref tMax)) return false;
        return tMax >= tMin;
    }

    private static bool Clip(float p, float d, float min, float max, ref float tMin, ref float tMax)
    {
        if (MathF.Abs(d) < 1e-6f) return p >= min && p <= max;
        float inv = 1f / d;
        float t1 = (min - p) * inv;
        float t2 = (max - p) * inv;
        if (t1 > t2) (t1, t2) = (t2, t1);
        tMin = MathF.Max(tMin, t1);
        tMax = MathF.Min(tMax, t2);
        return tMin <= tMax;
    }
}
