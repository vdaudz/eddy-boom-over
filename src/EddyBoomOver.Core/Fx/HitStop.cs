namespace EddyBoomOver.Core.Fx;

/// <summary>Freeze frames on impact (spec 007, VP-03). The world skips its step while <see cref="Consume"/> is true.</summary>
public sealed class HitStop
{
    public const float MaxDuration = 0.12f;

    public float Remaining { get; private set; }

    public void Request(float seconds) => Remaining = MathF.Max(Remaining, MathF.Min(seconds, MaxDuration));

    /// <summary>Returns true when this frame must be frozen.</summary>
    public bool Consume(float dt)
    {
        if (Remaining <= 0f) return false;
        Remaining -= dt;
        if (Remaining < 1e-4f) Remaining = 0f;
        return true;
    }
}
