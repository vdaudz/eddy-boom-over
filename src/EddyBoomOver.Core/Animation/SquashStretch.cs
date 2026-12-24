namespace EddyBoomOver.Core.Animation;

/// <summary>Cartoon flesh (spec 019, CP-19): taller = thinner, flatter = wider, always the same volume.</summary>
public sealed class SquashStretch(float frequency = 3.4f, float damping = 0.3f)
{
    public const float Min = 0.55f, Max = 1.6f;

    private Elastic _height = new(frequency, damping, 1f);

    public float Height => Math.Clamp(_height.Value, Min, Max);
    public float Width => 1f / Height;

    /// <summary>Sudden shove, in heights per second (&lt; 0: squashes).</summary>
    public void Kick(float velocity) => _height.Kick(velocity);

    public void Update(float dt, float target = 1f) => _height.Update(dt, target);

    public void Reset() => _height.Set(1f);
}
