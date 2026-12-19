namespace EddyBoomOver.Core.Geometry;

public static class MathUtil
{
    public static float MoveToward(float from, float to, float maxDelta)
    {
        if (MathF.Abs(to - from) <= maxDelta) return to;
        return from + MathF.Sign(to - from) * maxDelta;
    }

    /// <summary>Frame-rate independent exponential smoothing factor.</summary>
    public static float SmoothingFactor(float sharpness, float dt) => 1f - MathF.Exp(-sharpness * dt);

    public static float ApplyDeadzone(float value, float deadzone)
    {
        float a = MathF.Abs(value);
        if (a < deadzone) return 0f;
        // Rescale so output starts at 0 right after the deadzone.
        return MathF.Sign(value) * MathF.Min(1f, (a - deadzone) / (1f - deadzone));
    }
}
