using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>
/// Golden kitten (Lum), Tacocat (hidden bonus) or defuse kit (pliers).
/// Each kind is drawn once into a shared texture, halo included, and shown as a single quad (spec 011, PF-14):
/// identical pickups batch together instead of costing ~25 draw calls each.
/// </summary>
public partial class PickupNode : Node2D
{
    /// <summary>Art-local area covered by every pickup drawing (largest halo: tacocat, 62 px).</summary>
    public static readonly Rect2 ArtBounds = new(-72f, -72f, 144f, 144f);

    private Vector2 _home;
    private float _time;
    private float _collectT = -1f;
    private Texture2D? _sprite;

    public PickupKind Kind { get; private set; }
    public bool IsCollected { get; private set; }
    public Vector2 Home => _home;
    public float Radius => Kind == PickupKind.GoldenKitten ? 46f : 56f;

    /// <summary>Baked texture shown by this pickup (null without a baker: vector fallback).</summary>
    public Texture2D? Sprite => _sprite;

    public static PickupNode Create(PickupDef def)
    {
        var node = new PickupNode { Kind = def.Kind, _home = new Vector2(def.Position.X, def.Position.Y), ZIndex = 2, Name = $"{def.Kind}" };
        node.Position = node._home;
        node.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; // bobbing is animated in _Process
        node._time = Toon.Hash((int)def.Position.X, (int)def.Position.Y) * 10f;
        return node;
    }

    public override void _Ready()
    {
        if (StaticArtBaker.Current is not { } baker) return;
        _sprite = baker.Sprite($"pickup_{Kind}", ArtBounds, c => DrawArt(c, Kind));
        Material = StaticArtBaker.Premultiplied;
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
            float a = Mathf.Clamp(1f - _collectT * 3f, 0f, 1f);
            // The baked sprite is premultiplied: fade every channel, not only alpha.
            Modulate = _sprite is null ? Modulate with { A = a } : new Color(a, a, a, a);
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
        if (_sprite is not null) DrawTextureRect(_sprite, ArtBounds, false);
        else DrawArt(this, Kind);
    }

    private static void DrawArt(CanvasItem c, PickupKind kind)
    {
        switch (kind)
        {
            case PickupKind.GoldenKitten: DrawKitten(c); break;
            case PickupKind.Tacocat: DrawTacocat(c); break;
            case PickupKind.DefuseKit: DrawPliers(c); break;
        }
    }

    private static void DrawKitten(CanvasItem c)
    {
        const float pulse = 0.5f; // baked once (PF-14): the pickup never redrew its pulse anyway
        Toon.Glow(c, Vector2.Zero, 46f, Palette.GoldGlow with { A = pulse * 0.65f });
        Toon.Glow(c, Vector2.Zero, 28f, Palette.Gold with { A = pulse * 0.48f });

        ReadOnlySpan<Vector2> earL = [new(-15f, -6f), new(-12f, -24f), new(-2f, -12f)];
        ReadOnlySpan<Vector2> earR = [new(15f, -6f), new(12f, -24f), new(2f, -12f)];
        c.SpanColoredPolygon(earL, Palette.Gold);
        c.SpanColoredPolygon(earR, Palette.Gold);
        Toon.Closed(c, earL, Palette.GoldInk, 2.0f);
        Toon.Closed(c, earR, Palette.GoldInk, 2.0f);

        var head = Toon.EllipsePoints(Vector2.Zero, new Vector2(17f, 15f), 22);
        c.SpanColoredPolygon(head, Palette.Gold.Lightened(0.08f));
        c.SpanColoredPolygon(Toon.EllipsePoints(new Vector2(0f, 3.5f), new Vector2(15.2f, 11.2f), 18), Palette.Gold);
        c.SpanColoredPolygon(Toon.EllipsePoints(new Vector2(-4f, -6f), new Vector2(9f, 5f), 12, -0.25f), Palette.GoldGlow with { A = 0.68f });
        Toon.Closed(c, head, Palette.GoldInk, 2.0f);

        // Delicate warm amber-brown cat face.
        c.DrawCircle(new Vector2(-6f, -1.5f), 2.3f, Palette.GoldInk);
        c.DrawCircle(new Vector2(6f, -1.5f), 2.3f, Palette.GoldInk);
        c.DrawArc(new Vector2(-2.2f, 4f), 2.8f, 0.1f, Mathf.Pi - 0.1f, 6, Palette.GoldInk, 1.7f, true);
        c.DrawArc(new Vector2(2.2f, 4f), 2.8f, 0.1f, Mathf.Pi - 0.1f, 6, Palette.GoldInk, 1.7f, true);
        c.DrawCircle(new Vector2(0f, 1.8f), 1.6f, Palette.GoldInk);
        Toon.Glint(c, new Vector2(-9f, -9f), new Vector2(-4f, -10.5f), 1.8f, 0.75f);
    }

    private static void DrawTacocat(CanvasItem c)
    {
        Toon.Glow(c, Vector2.Zero, 62f, Palette.GoldGlow with { A = 0.45f });
        var shell = new List<Vector2>();
        for (int i = 0; i <= 14; i++)
        {
            float a = Mathf.Pi * i / 14f;
            shell.Add(new Vector2(-Mathf.Cos(a) * 30f, 12f - Mathf.Sin(a) * 30f));
        }

        var lettuce = new List<Vector2>();
        for (int i = 0; i <= 10; i++) lettuce.Add(new Vector2(-28f + i * 5.6f, 12f + (i % 2 == 0 ? 0f : 8f)));
        Toon.Polyline(c, lettuce.ToArray(), 6f, Palette.Lettuce, 2.0f);
        c.SpanColoredPolygon(shell.ToArray(), Palette.Taco);
        Toon.Closed(c, shell.ToArray(), Palette.GoldInk, 2.4f);

        c.DrawCircle(new Vector2(-18f, -1f), 2.4f, Palette.GoldDark with { A = 0.55f });
        c.DrawCircle(new Vector2(15f, 3f), 2.8f, Palette.GoldDark with { A = 0.55f });
        c.DrawCircle(new Vector2(8f, -12f), 2.0f, Palette.GoldDark with { A = 0.5f });
        Toon.Glint(c, new Vector2(-12f, -13f), new Vector2(-2f, -15f), 2.2f, 0.52f);
        ReadOnlySpan<Vector2> ear = [new(-22f, -8f), new(-20f, -30f), new(-8f, -16f)];
        c.SpanColoredPolygon(ear, Palette.Taco);
        Toon.Closed(c, ear, Palette.GoldInk, 2.2f);
        c.DrawCircle(new Vector2(-8f, -4f), 2.6f, Palette.Ink);
        c.DrawCircle(new Vector2(6f, -4f), 2.6f, Palette.Ink);
        c.DrawArc(new Vector2(-1f, 3f), 5f, 0.2f, Mathf.Pi - 0.2f, 8, Palette.Ink, 2.0f, true);
    }

    private static void DrawPliers(CanvasItem c)
    {
        Toon.Glow(c, Vector2.Zero, 52f, Palette.White with { A = 0.42f });
        Toon.Polyline(c, [new(-4f, -4f), new(-14f, 14f), new(-12f, 28f)], 8f, Palette.TntRed, 2.4f);
        Toon.Polyline(c, [new(4f, -4f), new(14f, 14f), new(12f, 28f)], 8f, Palette.TntRed, 2.4f);
        Toon.Poly(c, [new(-4f, -2f), new(-7f, -26f), new(-1f, -30f), new(2f, -4f)], Palette.Metal, 2.2f);
        Toon.Poly(c, [new(4f, -2f), new(7f, -26f), new(1f, -30f), new(-2f, -4f)], Palette.Metal, 2.2f);
        Toon.Circle(c, new Vector2(0f, -4f), 5f, Palette.Metal, 2.0f);
        Toon.Glint(c, new Vector2(-5f, -22f), new Vector2(-4f, -12f), 2f);
        Toon.Glint(c, new Vector2(-11f, 10f), new Vector2(-12f, 20f), 2.2f, 0.42f);
    }
}
