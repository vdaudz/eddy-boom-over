namespace EddyBoomOver.Core.Fx;

/// <summary>
/// Continuous emitter driven by a rate (particles per second) instead of "N per tick", so the effect looks
/// the same at any physics tick rate (spec 011, PF-15). The fractional remainder carries over between steps.
/// </summary>
public sealed class RateEmitter
{
    private float _pending;

    /// <summary>Advances by <paramref name="dt"/> seconds and returns how many particles to emit now.</summary>
    public int Step(float dt, float perSecond)
    {
        if (dt <= 0f || perSecond <= 0f) return 0;
        _pending += dt * perSecond;
        int n = (int)MathF.Floor(_pending + 1e-4f);
        _pending = MathF.Max(0f, _pending - n);
        return n;
    }

    public void Reset() => _pending = 0f;
}
