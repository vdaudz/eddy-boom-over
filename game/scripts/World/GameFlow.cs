using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Input;
using EddyBoomOver.Game.Audio;
using EddyBoomOver.Game.Input;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Pause / restart / quit, processed even while the tree is paused (spec 006).</summary>
public partial class GameFlow : Node
{
    private readonly GameWorld _world;

    public GameFlow(GameWorld world)
    {
        _world = world;
        Name = "GameFlow";
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Process(double delta)
    {
        var tree = GetTree();
        bool select = Godot.Input.IsActionPressed(ActionNames.Restart);
        bool start = Godot.Input.IsActionPressed(ActionNames.Pause);
        if (_world.UpdateQuitCombo(select, start, (float)delta) || (tree.Paused && Godot.Input.IsActionJustPressed(ActionNames.Quit)))
        {
            tree.Quit();
            return;
        }

        if (_world.IsComplete)
        {
            if (_world.CompleteFor > 1f)
            {
                if (Godot.Input.IsActionJustPressed(ActionNames.Jump)) _world.ReturnToMap();
                else if (Godot.Input.IsActionJustPressed(ActionNames.Restart)) _world.RestartLevel();
            }
            return;
        }

        if (Godot.Input.IsActionJustPressed(ActionNames.Pause) && !select)
        {
            tree.Paused = !tree.Paused;
            AudioManager.Sfx(tree.Paused ? SfxId.UiPause : SfxId.UiUnpause);
        }
        else if (tree.Paused && Godot.Input.IsActionJustPressed(ActionNames.Restart)) _world.RestartLevel();
        else if (tree.Paused && Godot.Input.IsActionJustPressed(ActionNames.Defuse)) _world.ReturnToMap();
    }
}
