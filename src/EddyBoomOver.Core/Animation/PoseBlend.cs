namespace EddyBoomOver.Core.Animation;

/// <summary>
/// Smooth pose transitions without lag (spec 019, CP-04), a.k.a. inertialization: when a transition starts, the gap between
/// what is displayed and the new target is captured, then faded out. The target itself is never filtered, so once the
/// transition is over the pose is exactly the authored one, whatever the frame rate.
/// </summary>
public sealed class PoseBlend(int channels)
{
    private readonly float[] _shown = new float[channels];
    private readonly float[] _gap = new float[channels];
    private float _elapsed, _duration, _pending;
    private bool _hasShown;

    /// <summary>The next <see cref="Apply"/> starts from the displayed pose and reaches the target after <paramref name="duration"/> seconds.</summary>
    public void Start(float duration) => _pending = MathF.Max(duration, 1e-4f);

    /// <summary>Forgets the displayed pose: the next target is shown at once (respawn).</summary>
    public void Snap()
    {
        _hasShown = false;
        _pending = 0f;
        _duration = 0f;
    }

    public void Apply(ReadOnlySpan<float> target, Span<float> output, float dt)
    {
        if (_pending > 0f)
        {
            _duration = _hasShown ? _pending : 0f;
            _elapsed = 0f;
            _pending = 0f;
            for (int i = 0; i < channels; i++) _gap[i] = _shown[i] - target[i];
        }

        _elapsed += dt;
        float keep = 0f;
        if (_elapsed < _duration)
        {
            float x = _elapsed / _duration;
            keep = 1f - x * x * (3f - 2f * x);
        }

        for (int i = 0; i < channels; i++)
        {
            float v = keep > 0f ? target[i] + _gap[i] * keep : target[i];
            output[i] = v;
            _shown[i] = v;
        }

        _hasShown = true;
    }
}
