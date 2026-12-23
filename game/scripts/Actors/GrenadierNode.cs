using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Beach monster in a duck ring and an army cap, throwing grenades (spec 017).</summary>
public partial class GrenadierNode : Node2D
{
    public static readonly Rect2 CullBounds = new(-130f, -190f, 260f, 210f);
    private static readonly Color[] Skins = [new("8fae45"), new("d9774f"), new("9a7bb8"), new("d8b64a")];

    private float _time;
    private float _throwT;
    private NVec _target;

    public Grenadier Model { get; private set; } = null!;
    public int Id { get; private set; }
    public Color Skin => Skins[Id % Skins.Length];

    public static GrenadierNode Create(int id, GrenadierDef def) => new()
    {
        Id = id, Model = new Grenadier(def.Feet), Position = def.Feet.ToGodot(), Name = $"Grenadier{id}", ZIndex = 3, _time = id * 1.3f,
    };

    public GrenadierEvent Tick(float dt, NVec playerFeet, bool alive, bool grenadeReady)
    {
        _target = playerFeet;
        var ev = Model.Update(dt, playerFeet, alive, grenadeReady);
        if (ev == GrenadierEvent.Throw) _throwT = 1f;
        if (!Model.IsActive) Visible = false;
        return ev;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        _throwT = MathF.Max(0f, _throwT - (float)delta * 4f);
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    public override void _Draw()
    {
        bool stunned = Model.State == GrenadierState.Stunned;
        float aim = Model.AimProgress;
        int f = Model.Facing;
        Toon.GroundShadow(this, new Vector2(0f, 2f), 48f, 0.38f);

        // Anticipation: leans back while aiming, whips forward on the throw.
        float lean = (stunned ? 0.12f * MathF.Sin(_time * 9f) : -0.16f * aim + 0.24f * _throwT);
        DrawSetTransform(Vector2.Zero, lean * f, new Vector2(f, 1f));
        var hand = _throwT > 0f ? new Vector2(56f, -70f + 20f * (1f - _throwT)) : aim > 0f ? new Vector2(42f + 8f * aim, -40f - 74f * aim) : new Vector2(42f, -40f);
        var look = (_target - Model.Feet).ToGodot().Normalized() * new Vector2(f, 1f);
        MonsterArt.Draw(this, Skin, _time, 0f, stunned ? 0.3f : MathF.Max(aim, _throwT), look, new Vector2(-46f, -34f), hand, stunned);
        DrawDuckRing();
        DrawCap();
        if (aim > 0f)
        {
            Toon.Glow(this, hand + new Vector2(0f, -14f), 46f, Palette.TntRed with { A = 0.5f * aim });
            MonsterArt.Grenade(this, hand + new Vector2(0f, -12f), 1f, MathF.Sin(_time * 40f) > 0f ? 0.6f * aim : 0f);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (stunned)
        {
            Span<Vector2> star = stackalloc Vector2[10];
            for (int i = 0; i < 3; i++)
            {
                float a = _time * 5f + i * Mathf.Tau / 3f;
                Toon.Poly(this, Toon.Star(star, new Vector2(Mathf.Cos(a) * 40f, -134f + Mathf.Sin(a) * 9f), 10f, 4.5f), Palette.Spark, 2.2f);
            }
        }
        else if (aim > 0f)
        {
            Toon.Text(this, new Vector2(0f, -156f), "!", 46, Palette.TntRed, 8);
        }
    }

    private void DrawDuckRing()
    {
        Span<Vector2> ring = stackalloc Vector2[24];
        Toon.EllipsePoints(ring, new Vector2(0f, -24f), new Vector2(52f, 13f));
        Toon.Poly(this, ring, Palette.Gold, 2.8f);
        for (int i = -1; i <= 1; i++)
            this.SpanColoredPolygon([new(i * 30f - 6f, -33f + 2f * i * i), new(i * 30f + 6f, -33f + 2f * i * i), new(i * 30f + 7f, -15f - 2f * i * i), new(i * 30f - 5f, -15f - 2f * i * i)], Palette.White);
        Toon.Glint(this, new Vector2(-36f, -29f), new Vector2(-18f, -33f), 3f, 0.8f);
        // Duck head at the front.
        Toon.Stroke(this, new Vector2(50f, -26f), new Vector2(55f, -44f), 11f, Palette.Gold, 2.4f);
        Toon.Circle(this, new Vector2(57f, -48f), 11f, Palette.Gold, 2.4f);
        Toon.Poly(this, [new(65f, -51f), new(79f, -46f), new(65f, -42f)], Palette.SparkHot, 2f);
        DrawCircle(new Vector2(60f, -51f), 2.4f, Palette.Ink);
    }

    private void DrawCap()
    {
        var khaki = new Color("76743f");
        Toon.Poly(this, [new(-26f, -95f), new(-23f, -112f), new(-2f, -119f), new(22f, -113f), new(27f, -97f)], khaki, 2.8f);
        Toon.Poly(this, [new(20f, -99f), new(48f, -95f), new(46f, -89f), new(20f, -92f)], khaki.Darkened(0.25f), 2.4f);
        DrawLine(new Vector2(-25f, -98f), new Vector2(26f, -99f), khaki.Darkened(0.35f), 4f, true);
        Toon.Poly(this, Toon.Star(stackalloc Vector2[10], new Vector2(2f, -107f), 6.5f, 2.8f), Palette.TntRed, 1.4f);
    }
}
