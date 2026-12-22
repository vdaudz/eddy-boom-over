using EddyBoomOver.Core.Magic;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>The level's magic item, floating at the end of its detour (spec 012). Baked like other pickups (PF-14).</summary>
public partial class MagicPickupNode : Node2D
{
    public const float Radius = 62f;
    private static readonly Rect2 ArtBounds = new(-72f, -72f, 144f, 144f);

    private float _time;
    private float _twinkle;
    private Texture2D? _sprite;

    public MagicItemKind Kind { get; private set; }
    public Vector2 Home { get; private set; }
    public bool IsCollected { get; private set; }

    public static MagicPickupNode Create(MagicItemKind kind, Vector2 at) => new()
    {
        Kind = kind, Home = at, Position = at, ZIndex = 2, Name = "MagicPickup",
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off,
    };

    public override void _Ready()
    {
        if (StaticArtBaker.Current is not { } baker) return;
        _sprite = baker.Sprite($"magic_{Kind}", ArtBounds, DrawArt);
        Material = StaticArtBaker.Premultiplied;
    }

    public void Collect()
    {
        IsCollected = true;
        Visible = false;
        SetProcess(false);
        FxSystem.Current?.Sparkle(Home, MagicArt.Magenta, 14);
        FxSystem.Current?.Sparkle(Home, Palette.White, 8);
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        Position = Home + new Vector2(0f, 8f * MathF.Sin(_time * 2.4f));
        Rotation = 0.12f * MathF.Sin(_time * 1.7f);
        _twinkle -= (float)delta;
        if (_twinkle > 0f) return;
        _twinkle = 0.5f;
        if (OnScreen.IsVisible(this, ArtBounds)) FxSystem.Current?.Sparkle(Home, MagicArt.Magenta, 2);
    }

    public override void _Draw()
    {
        if (_sprite is not null) DrawTextureRect(_sprite, ArtBounds, false);
        else DrawArt(this);
    }

    private void DrawArt(CanvasItem c)
    {
        Toon.Glow(c, Vector2.Zero, 70f, MagicArt.Magenta with { A = 0.5f });
        Toon.Glow(c, Vector2.Zero, 42f, Palette.White with { A = 0.5f });
        MagicArt.Draw(c, Kind, new Vector2(0f, 4f), 1.2f);
    }
}
