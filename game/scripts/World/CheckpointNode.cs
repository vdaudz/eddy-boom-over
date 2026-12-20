using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Checkpoint flag: red and limp until reached, then golden and waving (spec 008 polish).</summary>
public partial class CheckpointNode : Node2D
{
    /// <summary>Local-space area covered by the drawing, for off-screen culling (PF-05). Flag pole and celebration star.</summary>
    public static readonly Rect2 CullBounds = new Rect2(-150f, -290f, 300f, 310f);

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
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    public override void _Draw()
    {
        Toon.GroundShadow(this, new Vector2(0f, 2f), 34f, 0.35f);
        Toon.ShadedEllipse(this, new Vector2(0f, -5f), new Vector2(30f, 9f), Palette.Gold, 3.8f, shade: 0.24f);
        Toon.Stroke(this, new Vector2(0f, -6f), new Vector2(0f, -150f), 8f, Palette.WoodDark, 3.5f);
        DrawLine(new Vector2(-2f, -10f), new Vector2(-2f, -146f), Palette.Wood, 2.2f, true);

        float wave = IsActive ? 8f * MathF.Sin(_time * 6f) : 0f;
        var color = IsActive ? Palette.Gold : Palette.TntRed;
        var flag = IsActive
            ? new[] { new Vector2(4f, -148f), new Vector2(72f, -136f + wave), new Vector2(64f, -122f - wave * 0.5f), new Vector2(4f, -108f) }
            : new[] { new Vector2(4f, -148f), new Vector2(40f, -128f), new Vector2(30f, -100f), new Vector2(4f, -112f) };

        this.SpanColoredPolygon(flag, color);
        // Subtle fold shadow & highlight strip.
        this.SpanColoredPolygon([flag[0], flag[1], flag[1].Lerp(flag[2], 0.45f), flag[0].Lerp(flag[3], 0.45f)], color.Lightened(0.18f));
        this.SpanColoredPolygon([flag[0].Lerp(flag[3], 0.65f), flag[1].Lerp(flag[2], 0.6f), flag[2], flag[3]], color.Darkened(0.22f));
        Toon.Closed(this, flag, Palette.Ink, 4f);

        Toon.ShadedEllipse(this, new Vector2(0f, -152f), new Vector2(7.5f, 7.5f), Palette.Gold, 3f, shade: 0.2f);
        Toon.Glint(this, new Vector2(-3f, -155f), new Vector2(-1f, -156f), 1.8f);
        if (_pop > 0f)
            Toon.Poly(this, Toon.Star(stackalloc Vector2[16],new Vector2(0f, -150f), 40f + 60f * (1f - _pop), 18f, _time), Palette.Spark with { A = _pop }, 0f);
    }
}
