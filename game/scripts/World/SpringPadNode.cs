using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Red-spotted mushroom mounted on a coiled metal spring (spec 014, 03-boss-arena.jpg).</summary>
public partial class SpringPadNode : Node2D
{
    public static readonly Rect2 CullBounds = new(-90f, -110f, 180f, 130f);

    private readonly Spring _bounce = new(360f, 14f);
    private float _cooldown;

    public SpringPadDef Def { get; private set; }
    public bool ReadyToBounce => _cooldown <= 0f;

    public static SpringPadNode Create(SpringPadDef def) => new()
    {
        Def = def,
        Position = new Vector2(def.Feet.X, def.Feet.Y),
        Name = $"SpringPad_{(int)def.Feet.X}",
        ZIndex = 2,
    };

    public void TriggerBounce()
    {
        _bounce.Kick(-7.5f);
        _cooldown = 0.22f;
    }

    public void Tick(float dt)
    {
        if (_cooldown > 0f) _cooldown = MathF.Max(0f, _cooldown - dt);
        _bounce.Update(dt);
    }

    public override void _Process(double delta) => OnScreen.RedrawIfVisible(this, CullBounds);

    public override void _Draw()
    {
        float sq = Mathf.Clamp(_bounce.Value, -0.35f, 0.35f);
        float capY = -50f - sq * 46f;
        float capSx = 1f - sq * 0.42f;
        float capSy = 1f + sq * 0.38f;

        Toon.GroundShadow(this, new Vector2(0f, 2f), 44f, 0.36f);

        // Metal base plate.
        Toon.Rect(this, new Rect2(-32f, -9f, 64f, 10f), Palette.Metal.Darkened(0.25f), 2.4f);

        // Coiled spring zig-zag.
        Span<Vector2> coil = stackalloc Vector2[8];
        coil[0] = new Vector2(-18f, -8f);
        for (int i = 1; i <= 6; i++)
        {
            float t = i / 7f;
            coil[i] = new Vector2(i % 2 == 0 ? -18f : 18f, Mathf.Lerp(-8f, capY + 12f, t));
        }
        coil[7] = new Vector2(0f, capY + 12f);
        Toon.Polyline(this, coil, 7f, Palette.Metal, 2.2f);

        // Mushroom stalk.
        Toon.Rect(this, new Rect2(-12f, capY + 2f, 24f, 18f), Palette.White, 2.2f);

        // Bouncy red-spotted mushroom cap.
        DrawSetTransform(new Vector2(0f, capY + 4f), 0f, new Vector2(capSx, capSy));
        Span<Vector2> cap = stackalloc Vector2[17];
        for (int i = 0; i <= 16; i++)
        {
            float a = MathF.PI * i / 16f;
            cap[i] = new Vector2(-MathF.Cos(a) * 48f, -MathF.Sin(a) * 32f);
        }
        Toon.Poly(this, cap, Palette.TntRed, 3.0f);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[10], new Vector2(-20f, -15f), new Vector2(8f, 6f)), Palette.White);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[10], new Vector2(18f, -12f), new Vector2(7f, 5.5f)), Palette.White);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[10], new Vector2(2f, -24f), new Vector2(6f, 4.5f)), Palette.White);
        Toon.Glint(this, new Vector2(-30f, -18f), new Vector2(-12f, -26f), 3f, 0.55f);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
