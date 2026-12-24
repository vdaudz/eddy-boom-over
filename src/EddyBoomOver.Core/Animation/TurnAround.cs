namespace EddyBoomOver.Core.Animation;

/// <summary>Quick paper-puppet turn (spec 019, CP-09): horizontal scale from one side to the other in at most 0.1 s. Drawing only.</summary>
public sealed class TurnAround(int facing = 1)
{
    public const float Duration = 0.1f;

    /// <summary>The silhouette never gets thinner than this: the flat instant in the middle is skipped.</summary>
    public const float MinWidth = 0.4f;

    private float _t = facing >= 0 ? 1f : -1f; // -1 .. 1

    public float ScaleX => _t is 1f or -1f ? _t : MathF.CopySign(MinWidth + (1f - MinWidth) * MathF.Sin(MathF.Abs(_t) * MathF.PI * 0.5f), _t);

    public void Update(float dt, int facing, bool instant = false)
    {
        float goal = facing >= 0 ? 1f : -1f;
        float step = 2f * dt / Duration;
        _t = instant || MathF.Abs(goal - _t) <= step + 1e-4f ? goal : _t + MathF.CopySign(step, goal - _t);
    }
}
