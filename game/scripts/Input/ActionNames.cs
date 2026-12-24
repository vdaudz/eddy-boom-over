using EddyBoomOver.Core.Input;
using Godot;

namespace EddyBoomOver.Game.Input;

/// <summary>
/// <see cref="GameActions"/> as cached <see cref="StringName"/>s: passing a plain string to <c>Input.*</c> converts
/// it to a new StringName on every call (a managed allocation per call, every frame — spec 011, PF-06).
/// </summary>
public static class ActionNames
{
    public static readonly StringName MoveLeft = GameActions.MoveLeft;
    public static readonly StringName MoveRight = GameActions.MoveRight;
    public static readonly StringName MoveUp = GameActions.MoveUp;
    public static readonly StringName MoveDown = GameActions.MoveDown;
    public static readonly StringName Jump = GameActions.Jump;
    public static readonly StringName Attack = GameActions.Attack;
    public static readonly StringName Defuse = GameActions.Defuse;
    public static readonly StringName Magic = GameActions.Magic;
    public static readonly StringName Pause = GameActions.Pause;
    public static readonly StringName Restart = GameActions.Restart;
    public static readonly StringName Quit = GameActions.Quit;
    public static readonly StringName Mute = GameActions.Mute;
}
