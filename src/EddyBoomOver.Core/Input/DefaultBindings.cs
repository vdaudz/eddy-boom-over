namespace EddyBoomOver.Core.Input;

/// <summary>Values match Godot's JoyButton enum (SDL "position" layout).</summary>
public enum PadButton
{
    South = 0, East = 1, West = 2, North = 3,
    Back = 4, Guide = 5, Start = 6,
    LeftStick = 7, RightStick = 8, LeftShoulder = 9, RightShoulder = 10,
    DpadUp = 11, DpadDown = 12, DpadLeft = 13, DpadRight = 14,
}

/// <summary>Values match Godot's JoyAxis enum.</summary>
public enum PadAxis { LeftX = 0, LeftY = 1, RightX = 2, RightY = 3, TriggerLeft = 4, TriggerRight = 5 }

public readonly record struct AxisBinding(PadAxis Axis, float Direction);

/// <summary>Keys are Godot <c>Key</c> enum names, parsed on the Godot side.</summary>
public sealed record ActionBinding(string Action, string[] Keys, PadButton[] Buttons, AxisBinding[] Axes)
{
    public bool HasKeyboard => Keys.Length > 0;
    public bool HasGamepad => Buttons.Length > 0 || Axes.Length > 0;
}

/// <summary>Default keyboard + gamepad layout (spec 006).</summary>
public static class DefaultBindings
{
    public const float StickDeadzone = 0.25f;

    public static IReadOnlyList<ActionBinding> All { get; } =
    [
        new(GameActions.MoveLeft, ["Left", "A"], [PadButton.DpadLeft], [new(PadAxis.LeftX, -1f)]),
        new(GameActions.MoveRight, ["Right", "D"], [PadButton.DpadRight], [new(PadAxis.LeftX, 1f)]),
        new(GameActions.MoveUp, ["Up", "W"], [PadButton.DpadUp], [new(PadAxis.LeftY, -1f)]),
        new(GameActions.MoveDown, ["Down", "S"], [PadButton.DpadDown], [new(PadAxis.LeftY, 1f)]),
        new(GameActions.Jump, ["Space", "Z"], [PadButton.South], []),
        new(GameActions.Attack, ["J", "X"], [PadButton.West], []),
        new(GameActions.Defuse, ["K", "C"], [PadButton.East], []),
        new(GameActions.Magic, ["L", "V"], [PadButton.North], []),
        new(GameActions.Pause, ["Escape", "Enter"], [PadButton.Start], []),
        new(GameActions.Restart, ["R"], [PadButton.Back], []),
        // Gamepad quit = hold Back + Start (HoldCombo), see spec 006.
        new(GameActions.Quit, ["Q"], [], []),
        new(GameActions.Mute, ["M"], [], []),
    ];

    public static ActionBinding For(string action) => All.Single(b => b.Action == action);

    /// <summary>On-screen name of a face button action: gamepad / keyboard, e.g. "X / J" (AS-07).</summary>
    public static string Label(string action)
    {
        var b = For(action);
        string pad = b.Buttons[0] switch
        {
            PadButton.South => "A",
            PadButton.East => "B",
            PadButton.West => "X",
            PadButton.North => "Y",
            var other => other.ToString(),
        };
        return $"{pad} / {b.Keys[0]}";
    }
}
