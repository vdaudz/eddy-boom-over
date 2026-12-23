using System.Numerics;

namespace EddyBoomOver.Core.Animation;

/// <summary>
/// Foot path of a run (spec 019, CP-05). The planted foot goes back exactly as fast as the body goes forward, so it does
/// not slide; between two steps it kicks up behind, then swings forward. Phase in radians, one full stride per 2π.
/// </summary>
public static class RunCycle
{
    /// <summary>Stride phase per pixel travelled.</summary>
    public const float PhasePerPixel = 0.032f;

    /// <summary>Share of the stride with the foot on the ground (a sprint).</summary>
    public const float Duty = 0.224f;

    /// <summary>The foot lands this far ahead of the hip, and leaves as far behind.</summary>
    public const float HalfStance = Duty * MathF.Tau / PhasePerPixel * 0.5f;

    private const float Lift = 17f;

    private static float Unit(float phase)
    {
        float u = phase / MathF.Tau;
        return u - MathF.Floor(u);
    }

    public static bool IsPlanted(float phase) => Unit(phase) < Duty;

    /// <summary>Foot offset from its rest place under the hip (Y ≤ 0: lifted) and its pitch in radians (> 0: toe down).</summary>
    public static (Vector2 Offset, float Tilt) Foot(float phase)
    {
        float u = Unit(phase);
        if (u < Duty)
        {
            float k = u / Duty;
            return (new Vector2(HalfStance * (1f - 2f * k), 0f), -0.18f * (1f - Damp.Step(0f, 0.4f, k)) + 0.45f * Damp.Step(0.55f, 1f, k));
        }

        // Swing: Hermite curve leaving and landing with part of the ground speed, so the leg whips instead of stopping.
        float s = (u - Duty) / (1f - Duty);
        float slope = -2f * HalfStance / Duty * (1f - Duty) * 0.35f;
        float s2 = s * s, s3 = s2 * s;
        float x = -HalfStance * (2f * s3 - 3f * s2 + 1f) + slope * (s3 - 2f * s2 + s) + HalfStance * (3f * s2 - 2f * s3) + slope * (s3 - s2);
        float up = MathF.Sin(MathF.PI * MathF.Pow(s, 0.8f));
        float tilt = float.Lerp(0.45f, -0.18f, Damp.Step(0.15f, 1f, s)) + 0.45f * MathF.Sin(MathF.PI * MathF.Min(1f, s * 1.5f)) * (1f - s);
        return (new Vector2(x, -Lift * up * up), tilt);
    }
}
