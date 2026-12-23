namespace EddyBoomOver.Core.Player;

/// <summary>Temporary changes to the motor, e.g. from a potion (spec 016, MG-06).</summary>
public sealed record MotorModifiers
{
    public float SpeedScale { get; init; } = 1f;
    public float GravityScale { get; init; } = 1f;
    public bool InvertX { get; init; }

    public static MotorModifiers None { get; } = new();
}
