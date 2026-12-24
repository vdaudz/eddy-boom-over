namespace EddyBoomOver.Core.Animation;

/// <summary>What a body wants to do right now.</summary>
/// <param name="Lean">-1 = thrown back, 0 = upright, +1 = thrown forward (towards its target).</param>
/// <param name="Height">1 at rest, less = crouched, more = stretched.</param>
public readonly record struct Cue(float Lean, float Height);

/// <summary>
/// Whole-body acting (spec 019, CP-20): a movement starts in the hips, drags the chest, and the head follows last. Each part
/// overshoots, then settles. No part of a character may move on its own while the rest of the body stays frozen.
/// </summary>
public sealed class BodyMotion(float frequency = 4.2f, float damping = 0.52f, float jelly = 3.4f)
{
    private const float Limit = 2f;

    private Elastic _hips = new(frequency, damping), _chest = new(frequency, damping), _head = new(frequency, damping);
    private readonly SquashStretch _flesh = new(jelly);

    public float Hips => Math.Clamp(_hips.Value, -Limit, Limit);
    public float Chest => Math.Clamp(_chest.Value, -Limit, Limit);
    public float Head => Math.Clamp(_head.Value, -Limit, Limit);
    public float Height => _flesh.Height;
    public float Width => _flesh.Width;

    /// <summary>0 = hips, 1 = chest, 2 = head.</summary>
    public float this[int part] => part switch { 0 => Hips, 1 => Chest, _ => Head };

    public void Kick(float lean, float height)
    {
        _hips.Kick(lean);
        _flesh.Kick(height);
    }

    public void Update(float dt, Cue cue)
    {
        _hips.Update(dt, cue.Lean);
        _chest.Update(dt, _hips.Value);
        _head.Update(dt, _chest.Value);
        _flesh.Update(dt, cue.Height);
    }

    public void Reset()
    {
        _hips.Set(0f);
        _chest.Set(0f);
        _head.Set(0f);
        _flesh.Reset();
    }
}
