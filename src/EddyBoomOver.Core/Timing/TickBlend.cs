using System.Numerics;

namespace EddyBoomOver.Core.Timing;

/// <summary>
/// A value sampled at each physics tick, blended for rendering with the engine's interpolation
/// fraction (spec 011, PF-10). Lets a drawing follow the same smooth timeline as interpolated transforms.
/// </summary>
public struct TickBlend
{
    public Vector2 Previous { get; private set; }
    public Vector2 Current { get; private set; }

    /// <summary>Records the value of a new physics tick.</summary>
    public void Push(Vector2 value)
    {
        Previous = Current;
        Current = value;
    }

    /// <summary>Snaps both samples (teleport, respawn): no blending across the discontinuity.</summary>
    public void Reset(Vector2 value)
    {
        Previous = value;
        Current = value;
    }

    /// <summary>Value at <paramref name="fraction"/> (0 = previous tick, 1 = current tick), clamped.</summary>
    public readonly Vector2 At(float fraction) => Vector2.Lerp(Previous, Current, Math.Clamp(fraction, 0f, 1f));
}
