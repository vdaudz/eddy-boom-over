using System.Numerics;

namespace EddyBoomOver.Core.Animation;

/// <summary>One foot over a full stride: planted, it goes back exactly with the ground; then it whips forward (CP-22).</summary>
public static class Stride
{
    /// <param name="u">Position in the cycle, 0..1; the foot lands at 0.</param>
    /// <param name="duty">Share of the cycle on the ground.</param>
    /// <param name="half">The foot lands this far ahead of its rest place, and leaves as far behind.</param>
    /// <param name="lift">Height of the swing.</param>
    /// <returns>Offset from the rest place, Y &lt;= 0.</returns>
    public static Vector2 Foot(float u, float duty, float half, float lift)
    {
        u -= MathF.Floor(u);
        if (u < duty) return new Vector2(half * (1f - 2f * u / duty), 0f);

        // Leaves and lands with part of the ground speed, so the leg whips instead of stopping.
        float s = (u - duty) / (1f - duty), s2 = s * s, s3 = s2 * s;
        float slope = -2f * half / duty * (1f - duty) * 0.4f;
        float x = -half * (2f * s3 - 3f * s2 + 1f) + slope * (s3 - 2f * s2 + s) + half * (3f * s2 - 2f * s3) + slope * (s3 - s2);
        return new Vector2(x, -lift * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(s, 0.85f)), 1.4f));
    }
}
