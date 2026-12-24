using System.Numerics;

namespace EddyBoomOver.Core.Animation;

/// <summary>Frame-rate independent exponential smoothing: <c>rate</c> is roughly 1 / time constant.</summary>
public static class Damp
{
    public static float To(float current, float target, float rate, float dt) =>
        target + (current - target) * MathF.Exp(-rate * dt);

    public static Vector2 To(Vector2 current, Vector2 target, float rate, float dt) =>
        target + (current - target) * MathF.Exp(-rate * dt);

    /// <summary>0 below <paramref name="a"/>, 1 above <paramref name="b"/>, smooth in between.</summary>
    public static float Step(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
