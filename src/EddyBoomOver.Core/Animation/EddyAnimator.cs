namespace EddyBoomOver.Core.Animation;

/// <summary>
/// Turns the state of the body into a displayed pose (spec 019, CP-06/07). Legs and upper body blend separately:
/// swinging while running does not disturb the stride. Advances once per rendered frame.
/// </summary>
public sealed class EddyAnimator
{
    private enum Legs { Ground, Air, Climb }
    private enum Arms { Free, Swing, Defuse, Cheer }

    /// <summary>Shorter than <see cref="Combat.SwingAction.ActiveStart"/>: the bat is in place before it can hit (CP-07).</summary>
    private const float SwingBlend = 0.035f;

    private readonly PoseBlend _lower = new(EddyPose.LowerChannels);
    private readonly PoseBlend _upper = new(EddyPose.Channels - EddyPose.LowerChannels);
    private Legs _legs;
    private Arms _arms;

    public float RunPhase { get; private set; }
    public float Time { get; private set; }
    public EddyPose Pose { get; private set; }

    /// <summary>Respawn or teleport: the next pose is shown without a transition.</summary>
    public void Reset()
    {
        _lower.Snap();
        _upper.Snap();
        RunPhase = 0f;
        Time = 0f;
    }

    public EddyPose Update(float dt, in EddyAnimInput input)
    {
        Time += dt;
        RunPhase += input.Climbing ? MathF.Abs(input.Velocity.Y) * dt * 0.045f : MathF.Abs(input.Velocity.X) * dt * RunCycle.PhasePerPixel;

        var legs = input.Climbing ? Legs.Climb : input.OnFloor ? Legs.Ground : Legs.Air;
        var arms = input.IsSwinging ? Arms.Swing : input.IsDefusing ? Arms.Defuse : input.Cheering ? Arms.Cheer : Arms.Free;
        if (legs != _legs || arms != _arms)
        {
            // Taking off is snappy, landing a bit softer.
            _lower.Start(legs == Legs.Air ? 0.09f : legs == Legs.Climb ? 0.12f : 0.11f);
            if (arms == Arms.Swing) { if (_arms != Arms.Swing) _upper.Start(SwingBlend); }
            else _upper.Start(arms != _arms ? 0.16f : 0.12f);
            _legs = legs;
            _arms = arms;
        }

        var pose = EddyPoser.Evaluate(input, RunPhase, Time);
        var channels = EddyPose.AsFloats(ref pose);
        _lower.Apply(channels[..EddyPose.LowerChannels], channels[..EddyPose.LowerChannels], dt);
        _upper.Apply(channels[EddyPose.LowerChannels..], channels[EddyPose.LowerChannels..], dt);
        Pose = pose;
        return pose;
    }
}
