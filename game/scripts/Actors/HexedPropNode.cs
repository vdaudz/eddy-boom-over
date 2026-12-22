using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.Actors;

/// <summary>What is left of an enemy after a Métamorphose: a bucket, a pair of notes, or a rubber duck (spec 012, MG-10).</summary>
public partial class HexedPropNode : Node2D
{
    private int _shape;
    private float _t;

    public static HexedPropNode Create(Vector2 feet, int shape) => new()
    {
        Position = feet, _shape = shape % 3, ZIndex = 3, Name = "HexedProp",
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off,
    };

    public override void _Process(double delta)
    {
        _t += (float)delta;
        Scale = Vector2.One * Toon.Pop(_t, 10f);
        if (_t < 1.5f) return;
        Scale = Vector2.One;
        SetProcess(false);
    }

    public override void _Draw()
    {
        Toon.GroundShadow(this, new Vector2(0f, 2f), 34f, 0.3f);
        switch (_shape)
        {
            case 0:
                PropArt.Bucket(this, Vector2.Zero);
                break;
            case 1:
                Toon.Ellipse(this, new Vector2(-26f, -13f), new Vector2(17f, 13f), Palette.Ink, 0f, -0.2f);
                Toon.Ellipse(this, new Vector2(24f, -13f), new Vector2(17f, 13f), Palette.Ink, 0f, -0.2f);
                DrawRect(new Rect2(-16f, -82f, 7f, 70f), Palette.Ink);
                DrawRect(new Rect2(34f, -82f, 7f, 70f), Palette.Ink);
                DrawRect(new Rect2(-16f, -88f, 57f, 15f), Palette.Ink);
                break;
            default:
                Toon.Ellipse(this, new Vector2(-4f, -20f), new Vector2(34f, 20f), Palette.Gold, 2.8f);
                Toon.Poly(this, [new(-34f, -26f), new(-46f, -42f), new(-26f, -36f)], Palette.Gold, 2.4f);
                Toon.Circle(this, new Vector2(18f, -48f), 18f, Palette.Gold, 2.8f);
                Toon.Poly(this, [new(32f, -52f), new(50f, -45f), new(32f, -40f)], Palette.SparkHot, 2.2f);
                Toon.Circle(this, new Vector2(23f, -53f), 5f, Palette.White, 1.8f);
                DrawCircle(new Vector2(24f, -53f), 2.4f, Palette.Ink);
                break;
        }
    }
}
