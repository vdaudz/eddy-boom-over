using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Golden kitten (Lum), Tacocat (hidden bonus) or defuse kit (pliers).</summary>
public partial class PickupNode : Node2D
{
    private Vector2 _home;
    private float _time;
    private float _collectT = -1f;

    public PickupKind Kind { get; private set; }
    public bool IsCollected { get; private set; }
    public Vector2 Home => _home;
    public float Radius => Kind == PickupKind.GoldenKitten ? 46f : 56f;

    public static PickupNode Create(PickupDef def)
    {
        var node = new PickupNode { Kind = def.Kind, _home = new Vector2(def.Position.X, def.Position.Y), ZIndex = 2, Name = $"{def.Kind}" };
        node.Position = node._home;
        node._time = Toon.Hash((int)def.Position.X, (int)def.Position.Y) * 10f;
        return node;
    }

    public void Collect()
    {
        IsCollected = true;
        _collectT = 0f;
        var color = Kind switch { PickupKind.Tacocat => Palette.Taco, PickupKind.DefuseKit => Palette.TntRed, _ => Palette.Gold };
        FxSystem.Current?.Sparkle(_home, color, Kind == PickupKind.GoldenKitten ? 5 : 10);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        if (_collectT >= 0f)
        {
            _collectT += dt;
            Scale = Vector2.One * (1f + _collectT * 3f);
            Modulate = Modulate with { A = 1f - _collectT * 3f };
            Position = _home + new Vector2(0f, -_collectT * 120f);
            if (_collectT > 0.33f)
            {
                Visible = false;
                SetProcess(false);
            }
            return;
        }

        Position = _home + new Vector2(0f, 6f * MathF.Sin(_time * 3f));
        Rotation = Kind == PickupKind.DefuseKit ? 0.25f * MathF.Sin(_time * 2f) : 0f;
    }

    public override void _Draw()
    {
        switch (Kind)
        {
            case PickupKind.GoldenKitten: DrawKitten(); break;
            case PickupKind.Tacocat: DrawTacocat(); break;
            case PickupKind.DefuseKit: DrawPliers(); break;
        }
    }

    private void DrawKitten()
    {
        Toon.Glow(this, Vector2.Zero, 44f, Palette.Gold with { A = 0.5f });
        Toon.Poly(this, [new(-15f, -6f), new(-12f, -24f), new(-2f, -12f)], Palette.Gold, 3.5f);
        Toon.Poly(this, [new(15f, -6f), new(12f, -24f), new(2f, -12f)], Palette.Gold, 3.5f);
        Toon.ShadedEllipse(this, Vector2.Zero, new Vector2(17f, 15f), Palette.Gold, 3.5f, shade: 0.14f);
        DrawCircle(new Vector2(-6f, -2f), 2.6f, Palette.Ink);
        DrawCircle(new Vector2(6f, -2f), 2.6f, Palette.Ink);
        DrawArc(new Vector2(-2f, 4f), 3f, 0f, Mathf.Pi, 6, Palette.Ink, 2f, true);
        DrawArc(new Vector2(2f, 4f), 3f, 0f, Mathf.Pi, 6, Palette.Ink, 2f, true);
    }

    private void DrawTacocat()
    {
        Toon.Glow(this, Vector2.Zero, 58f, Palette.Taco with { A = 0.55f });
        var shell = new List<Vector2>();
        for (int i = 0; i <= 14; i++)
        {
            float a = Mathf.Pi * i / 14f;
            shell.Add(new Vector2(-Mathf.Cos(a) * 30f, 12f - Mathf.Sin(a) * 30f));
        }

        // Lettuce zigzag along the opening.
        var lettuce = new List<Vector2>();
        for (int i = 0; i <= 10; i++) lettuce.Add(new Vector2(-28f + i * 5.6f, 12f + (i % 2 == 0 ? 0f : 8f)));
        Toon.Polyline(this, lettuce.ToArray(), 6f, Palette.Lettuce, 2.5f);
        Toon.Poly(this, shell.ToArray(), Palette.Taco, 4f);
        Toon.Poly(this, [new(-22f, -8f), new(-20f, -30f), new(-8f, -16f)], Palette.Taco, 3.5f);
        DrawCircle(new Vector2(-8f, -4f), 3f, Palette.Ink);
        DrawCircle(new Vector2(6f, -4f), 3f, Palette.Ink);
        DrawArc(new Vector2(-1f, 3f), 5f, 0.2f, Mathf.Pi - 0.2f, 8, Palette.Ink, 2.5f, true);
    }

    private void DrawPliers()
    {
        Toon.Glow(this, Vector2.Zero, 54f, Palette.White with { A = 0.5f });
        Toon.Polyline(this, [new(-4f, -4f), new(-14f, 14f), new(-12f, 28f)], 8f, Palette.TntRed, 3.5f);
        Toon.Polyline(this, [new(4f, -4f), new(14f, 14f), new(12f, 28f)], 8f, Palette.TntRed, 3.5f);
        Toon.Poly(this, [new(-4f, -2f), new(-7f, -26f), new(-1f, -30f), new(2f, -4f)], Palette.Metal, 3.5f);
        Toon.Poly(this, [new(4f, -2f), new(7f, -26f), new(1f, -30f), new(-2f, -4f)], Palette.Metal, 3.5f);
        Toon.Circle(this, new Vector2(0f, -4f), 5f, Palette.Metal, 3f);
        Toon.Glint(this, new Vector2(-5f, -22f), new Vector2(-4f, -12f), 2f);
        Toon.Glint(this, new Vector2(-11f, 10f), new Vector2(-12f, 20f), 2.5f, 0.4f);
    }
}
