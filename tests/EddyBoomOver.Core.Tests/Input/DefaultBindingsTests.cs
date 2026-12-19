using EddyBoomOver.Core.Input;

namespace EddyBoomOver.Core.Tests.Input;

public class DefaultBindingsTests
{
    private static IEnumerable<ActionBinding> Required =>
        DefaultBindings.All.Where(b => GameActions.Gameplay.Contains(b.Action) || b.Action == GameActions.Restart);

    [Fact]
    public void IP01_Every_action_has_keyboard_and_gamepad()
    {
        foreach (var name in GameActions.Gameplay.Append(GameActions.Restart))
        {
            var b = DefaultBindings.For(name);
            Assert.True(b.HasKeyboard, $"{name} keyboard");
            Assert.True(b.HasGamepad, $"{name} gamepad");
        }
    }

    [Fact]
    public void IP02_No_key_or_button_is_shared()
    {
        var keys = Required.SelectMany(b => b.Keys).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        var buttons = Required.SelectMany(b => b.Buttons).ToList();
        Assert.Equal(buttons.Count, buttons.Distinct().Count());
        var axes = Required.SelectMany(b => b.Axes).ToList();
        Assert.Equal(axes.Count, axes.Distinct().Count());
    }

    [Fact]
    public void IP03_Movement_works_on_stick_and_dpad()
    {
        foreach (var name in GameActions.Movement)
        {
            var b = DefaultBindings.For(name);
            Assert.Single(b.Axes);
            Assert.Contains(b.Buttons, x => x is PadButton.DpadLeft or PadButton.DpadRight or PadButton.DpadUp or PadButton.DpadDown);
        }
    }

    [Fact]
    public void IP03_Jump_is_the_south_face_button()
    {
        Assert.Equal([PadButton.South], DefaultBindings.For(GameActions.Jump).Buttons);
    }
}
