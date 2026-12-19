using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Flag: red and limp until reached, then golden and waving.</summary>
public partial class CheckpointNode : Node2D
{
    private float _time;
    private float _pop;

    public int Index { get; private set; }
    public bool IsActive { get; private set; }

    public static CheckpointNode Create(int index, Vector2 feet) =>
        new() { Index = index, Position = feet, Name = $"Checkpoint{index}", ZIndex = 2 };

    public void Activate()
    {
        IsActive = true;
        _pop = 1f;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        _pop = MathF.Max(0f, _pop - (float)delta * 2f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        Toon.Ellipse(this, new Vector2(0f, -4f), new Vector2(30f, 9f), Palette.Gold, 4f);
        Toon.Stroke(this, new Vector2(0f, -6f), new Vector2(0f, -150f), 7f, Palette.WoodDark, 3.5f);
        float wave = IsActive ? 8f * MathF.Sin(_time * 6f) : 0f;
        var color = IsActive ? Palette.Gold : Palette.TntRed;
        var flag = IsActive
            ? new[] { new Vector2(4f, -148f), new Vector2(70f, -136f + wave), new Vector2(64f, -122f - wave * 0.5f), new Vector2(4f, -108f) }
            : new[] { new Vector2(4f, -148f), new Vector2(40f, -128f), new Vector2(30f, -100f), new Vector2(4f, -112f) };
        Toon.Poly(this, flag, color, 4f);
        Toon.Circle(this, new Vector2(0f, -152f), 7f, Palette.Gold, 3f);
        if (_pop > 0f)
        {
            Toon.Poly(this, Toon.Star(new Vector2(0f, -150f), 40f + 60f * (1f - _pop), 18f, 8, _time), Palette.Spark with { A = _pop }, 0f);
        }
    }
}
