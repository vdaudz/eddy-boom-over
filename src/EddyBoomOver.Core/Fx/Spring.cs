namespace EddyBoomOver.Core.Fx;

/// <summary>Damped spring around 0 used for squash &amp; stretch (spec 007, VP-04). Sub-stepped, hence stable.</summary>
public sealed class Spring(float stiffness = 420f, float damping = 22f)
{
    private const float MaxStep = 1f / 120f;

    public float Value { get; private set; }
    public float Velocity { get; private set; }

    public void Kick(float velocity) => Velocity += velocity;

    public void Reset()
    {
        Value = 0f;
        Velocity = 0f;
    }

    public void Update(float dt)
    {
        dt = MathF.Min(dt, 0.25f);
        while (dt > 0f)
        {
            float h = MathF.Min(dt, MaxStep);
            // Semi-implicit Euler.
            Velocity += (-stiffness * Value - damping * Velocity) * h;
            Value += Velocity * h;
            dt -= h;
        }

        if (MathF.Abs(Value) < 1e-4f && MathF.Abs(Velocity) < 1e-3f) Reset();
    }
}
