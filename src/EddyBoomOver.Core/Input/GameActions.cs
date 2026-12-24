namespace EddyBoomOver.Core.Input;

/// <summary>InputMap action names shared by Core and Godot.</summary>
public static class GameActions
{
    public const string MoveLeft = "move_left";
    public const string MoveRight = "move_right";
    public const string MoveUp = "move_up";
    public const string MoveDown = "move_down";
    public const string Jump = "jump";
    public const string Attack = "attack";
    public const string Defuse = "defuse";
    public const string Magic = "magic";
    public const string Pause = "pause";
    public const string Restart = "restart";
    public const string Quit = "quit";
    public const string Mute = "mute";

    public static readonly string[] Movement = [MoveLeft, MoveRight, MoveUp, MoveDown];
    public static readonly string[] Gameplay = [MoveLeft, MoveRight, MoveUp, MoveDown, Jump, Attack, Defuse, Magic, Pause];
}
