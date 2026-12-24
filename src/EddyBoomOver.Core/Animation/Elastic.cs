namespace EddyBoomOver.Core.Animation;

/// <summary>
/// One number pulled towards a target by a springy body: it starts late, overshoots, then rests (spec 019, CP-19).
/// Solved in closed form: same motion at any frame rate, never blows up.
/// </summary>
/// <param name="frequency">Oscillations per second.</param>
/// <param name="damping">Damping ratio in (0, 1): lower = bouncier.</param>
public struct Elastic(float frequency, float damping, float value = 0f)
{
    private readonly float _w0 = MathF.Tau * frequency;
    private readonly float _zeta = Math.Clamp(damping, 0.05f, 0.95f);

    public float Value { get; private set; } = value;
    public float Velocity { get; private set; }

    public void Set(float value)
    {
        Value = value;
        Velocity = 0f;
    }

    public void Kick(float velocity) => Velocity += velocity;

    public void Update(float dt, float target)
    {
        if (dt <= 0f) return;
        float decay = _zeta * _w0, wd = _w0 * MathF.Sqrt(1f - _zeta * _zeta);
        float e = MathF.Exp(-decay * dt), c = MathF.Cos(wd * dt), s = MathF.Sin(wd * dt);
        float x = Value - target, k = (Velocity + decay * x) / wd;
        Value = target + e * (x * c + k * s);
        Velocity = e * (Velocity * c - (decay * k + wd * x) * s);
    }
}
