namespace EddyBoomOver.Core.Player;

/// <summary>Movement constants in pixels and seconds. See spec 001.</summary>
public sealed record PlayerTuning
{
    public float MaxRunSpeed { get; init; } = 540f;
    public float GroundAcceleration { get; init; } = 5200f;
    public float GroundDeceleration { get; init; } = 6400f;
    public float AirAcceleration { get; init; } = 3400f;
    public float Gravity { get; init; } = 2800f;
    public float FallGravityMultiplier { get; init; } = 1.35f;
    public float MaxFallSpeed { get; init; } = 1600f;
    public float JumpVelocity { get; init; } = 1050f;
    public float DoubleJumpVelocity { get; init; } = 900f;
    public float JumpCutMultiplier { get; init; } = 0.45f;
    public float CoyoteTime { get; init; } = 0.10f;
    public float JumpBufferTime { get; init; } = 0.12f;
    public int MaxAirJumps { get; init; } = 1;
    public float ClimbSpeed { get; init; } = 340f;
    public float StickDeadzone { get; init; } = 0.25f;

    public static PlayerTuning Default { get; } = new();

    public float JumpApexHeight => JumpVelocity * JumpVelocity / (2f * Gravity);
    public float DoubleJumpApexHeight => DoubleJumpVelocity * DoubleJumpVelocity / (2f * Gravity);

    /// <summary>Best-case height reached with jump + double jump at apex.</summary>
    public float MaxReachHeight => JumpApexHeight + DoubleJumpApexHeight;
}
