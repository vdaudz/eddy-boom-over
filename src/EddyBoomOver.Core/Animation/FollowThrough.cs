using System.Numerics;

namespace EddyBoomOver.Core.Animation;

/// <summary>
/// Secondary motion of a soft part (hair, backpack, tunic hem, tail): a damped spring trailing behind the body
/// (spec 019, CP-08). Solved in closed form, so the motion is the same at any frame rate and never blows up.
/// </summary>
/// <param name="frequency">Oscillations per second.</param>
/// <param name="damping">Damping ratio in (0, 1): lower = bouncier.</param>
/// <param name="gain">Trailing distance per unit of body speed (px per px/s).</param>
/// <param name="max">Trailing distance at rest speed limit (px); the overshoot is capped at 1.5 × this value.</param>
public sealed class FollowThrough(float frequency, float damping, float gain, float max)
{
    private readonly float _w0 = MathF.Tau * frequency;
    private readonly float _zeta = Math.Clamp(damping, 0.05f, 0.95f);
    private Vector2 _velocity;

    public Vector2 Offset { get; private set; }

    public void Reset()
    {
        Offset = Vector2.Zero;
        _velocity = Vector2.Zero;
    }

    /// <summary>Extra shove, in px/s (landing, hit).</summary>
    public void Kick(Vector2 velocity) => _velocity += velocity;

    public void Update(float dt, Vector2 bodyVelocity)
    {
        if (dt <= 0f) return;
        var target = Limit(-bodyVelocity * gain, max);

        // Exact solution of x'' = -w0² (x - target) - 2 zeta w0 x' over dt, for a constant target.
        float decay = _zeta * _w0;
        float wd = _w0 * MathF.Sqrt(1f - _zeta * _zeta);
        float e = MathF.Exp(-decay * dt);
        float c = MathF.Cos(wd * dt), s = MathF.Sin(wd * dt);
        var x = Offset - target;
        var k = (_velocity + decay * x) / wd;
        Offset = target + e * (x * c + k * s);
        _velocity = e * (_velocity * c - (decay * k + wd * x) * s);

        var limited = Limit(Offset, max * 1.5f);
        if (limited != Offset)
        {
            Offset = limited;
            _velocity = Vector2.Zero;
        }
    }

    private static Vector2 Limit(Vector2 v, float length)
    {
        float l = v.Length();
        return l > length ? v * (length / l) : v;
    }
}
