using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Magic;

public static class SpellTargeting
{
    public const float Range = 700f;
    public const float MaxHeightDifference = 320f;

    /// <summary>Index of the nearest candidate in front of the caster, or -1 (MG-09).</summary>
    public static int Nearest(Vector2 origin, int facing, IReadOnlyList<Vector2> candidates)
    {
        int best = -1;
        float bestDistance = Range;
        for (int i = 0; i < candidates.Count; i++)
        {
            var d = candidates[i] - origin;
            if (d.X * facing < 0f || MathF.Abs(d.Y) > MaxHeightDifference || d.Length() > bestDistance) continue;
            best = i;
            bestDistance = d.Length();
        }

        return best;
    }
}

/// <summary>Giant music note: a growing shadow, then it crushes whatever stands below (MG-11).</summary>
public sealed class GiantNote
{
    public const float WarnDuration = 0.8f;
    public const float FallDuration = 0.25f;
    public const float RestDuration = 1.6f;
    public const float FallHeight = 1100f;
    public static readonly Vector2 Size = new(150f, 210f);

    private float _t;

    public GiantNote(Vector2 feet) => Feet = feet;

    public Vector2 Feet { get; }
    public bool HasLanded { get; private set; }
    public bool IsOver => _t > WarnDuration + FallDuration + RestDuration;
    /// <summary>0..1 while the shadow grows.</summary>
    public float Warning => Math.Clamp(_t / WarnDuration, 0f, 1f);
    /// <summary>0 = high in the sky, 1 = on the ground.</summary>
    public float Fall => Math.Clamp((_t - WarnDuration) / FallDuration, 0f, 1f);
    /// <summary>1 right after the landing, 0 when it vanishes.</summary>
    public float Fade => HasLanded ? 1f - Math.Clamp((_t - WarnDuration - FallDuration) / RestDuration, 0f, 1f) : 1f;
    public Aabb CrushZone => Aabb.FromFeet(Feet, Size);

    /// <summary>Returns true on the landing frame only.</summary>
    public bool Update(float dt)
    {
        _t += dt;
        if (HasLanded || _t < WarnDuration + FallDuration) return false;
        HasLanded = true;
        return true;
    }
}
