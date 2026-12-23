namespace EddyBoomOver.Game.Actors;

/// <summary>
/// Animation time of the enemies (spec 019, CP-11): advances once per rendered frame, not per physics tick,
/// and stops during the hit-stop, together with the simulation.
/// </summary>
public static class ActorClock
{
    /// <summary>Set by the world on every physics tick.</summary>
    public static bool Frozen { get; set; }

    /// <summary>Animation step for this rendered frame; capped so that a long hiccup does not teleport the poses.</summary>
    public static float Step(double delta) => Frozen ? 0f : MathF.Min((float)delta, 0.1f);
}

/// <summary>Character animated on the rendered-frame clock.</summary>
public interface IAnimatedActor
{
    /// <summary>Accumulated animation time, in seconds.</summary>
    float AnimTime { get; }
}
