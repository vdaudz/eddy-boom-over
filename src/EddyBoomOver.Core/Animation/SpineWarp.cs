using System.Numerics;

namespace EddyBoomOver.Core.Animation;

/// <summary>
/// Soft torso (spec 019, CP-15): bends every point of the upper body along an arc going from the hips to the neck, instead of
/// turning it as one stiff piece. Below the waist and above the neck the body follows the end of the arc rigidly.
/// Drawn facing right, Y down; an angle &gt; 0 leans forward.
/// </summary>
/// <param name="waist">Bottom of the spine at rest.</param>
/// <param name="length">Spine length at rest, straight up from the waist.</param>
/// <param name="shift">Displacement of the hips.</param>
/// <param name="hips">Angle at the waist.</param>
/// <param name="chest">Angle at the neck.</param>
/// <param name="stretch">1 at rest; the waist gets thinner as the spine gets longer.</param>
public readonly struct SpineWarp(Vector2 waist, float length, Vector2 shift, float hips, float chest, float stretch = 1f)
{
    private readonly float _thin = 1f / MathF.Sqrt(MathF.Max(0.25f, stretch)) - 1f;

    private float Along(float y) => Math.Clamp((waist.Y - y) / length, 0f, 1f);

    /// <summary>Lean of the body at the rest height <paramref name="y"/>.</summary>
    public float AngleAt(float y) => hips + (chest - hips) * Along(y);

    public Vector2 Map(Vector2 p)
    {
        float t = Along(p.Y);
        float turn = (chest - hips) * t;
        float angle = hips + turn;

        // The spine is an arc of circle: its chord has the mean direction, shortened by sinc(half the turn).
        float half = turn * 0.5f, mean = hips + half;
        float sinc = MathF.Abs(half) < 1e-3f ? 1f : MathF.Sin(half) / half;
        var spine = new Vector2(MathF.Sin(mean), -MathF.Cos(mean)) * (length * stretch * t * sinc);

        float x = (p.X - waist.X) * (1f + _thin * MathF.Sin(MathF.PI * t));
        float y = p.Y - (waist.Y - t * length); // beyond the ends of the spine
        float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
        return waist + shift + spine + new Vector2(x * cos - y * sin, x * sin + y * cos);
    }
}
