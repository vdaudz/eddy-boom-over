namespace EddyBoomOver.Core.Player;

/// <summary>One frame of player intent, already read from keyboard / gamepad / script.</summary>
public readonly record struct PlayerInput(
    float MoveX = 0f,
    float MoveY = 0f,
    bool JumpPressed = false,
    bool JumpHeld = false,
    bool AttackPressed = false,
    bool DefusePressed = false,
    bool MagicPressed = false)
{
    public static PlayerInput None => default;
}
