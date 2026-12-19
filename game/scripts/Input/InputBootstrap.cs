using EddyBoomOver.Core.Input;
using Godot;

namespace EddyBoomOver.Game.Input;

/// <summary>
/// Autoload: registers the InputMap from <see cref="DefaultBindings"/> (spec 006).
/// Device = -1 so every connected gamepad (and the keyboard) drives the hero.
/// </summary>
public partial class InputBootstrap : Node
{
    public override void _EnterTree()
    {
        Register();
        Godot.Input.JoyConnectionChanged += (device, connected) =>
            GD.Print($"[input] pad {device} {(connected ? "connecté" : "débranché")} : {Godot.Input.GetJoyName((int)device)}");
        foreach (var pad in Godot.Input.GetConnectedJoypads())
            GD.Print($"[input] pad {pad} : {Godot.Input.GetJoyName(pad)} ({Godot.Input.GetJoyGuid(pad)})");
    }

    public static void Register()
    {
        foreach (var b in DefaultBindings.All)
        {
            if (InputMap.HasAction(b.Action)) InputMap.ActionEraseEvents(b.Action);
            else InputMap.AddAction(b.Action, DefaultBindings.StickDeadzone);

            foreach (var key in b.Keys)
            {
                InputMap.ActionAddEvent(b.Action, new InputEventKey { PhysicalKeycode = Enum.Parse<Key>(key) });
            }

            foreach (var button in b.Buttons)
            {
                InputMap.ActionAddEvent(b.Action, new InputEventJoypadButton { ButtonIndex = (JoyButton)(int)button, Device = -1 });
            }

            foreach (var axis in b.Axes)
            {
                InputMap.ActionAddEvent(b.Action, new InputEventJoypadMotion { Axis = (JoyAxis)(int)axis.Axis, AxisValue = axis.Direction, Device = -1 });
            }
        }
    }
}
