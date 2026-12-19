using EddyBoomOver.Core.Input;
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
        bool select = Godot.Input.IsActionPressed(GameActions.Restart);
        bool start = Godot.Input.IsActionPressed(GameActions.Pause);
        if (_world.UpdateQuitCombo(select, start, (float)delta) || (tree.Paused && Godot.Input.IsActionJustPressed(GameActions.Quit)))
        {
            tree.Quit();
            return;
        }

        if (_world.IsComplete)
        {
            if (_world.CompleteFor > 1f && Godot.Input.IsActionJustPressed(GameActions.Jump)) Restart(tree);
            return;
        }

        if (Godot.Input.IsActionJustPressed(GameActions.Pause) && !select) tree.Paused = !tree.Paused;
        else if (tree.Paused && Godot.Input.IsActionJustPressed(GameActions.Restart)) Restart(tree);
    }

    private static void Restart(SceneTree tree)
    {
        tree.Paused = false;
        tree.ReloadCurrentScene();
    }
}
