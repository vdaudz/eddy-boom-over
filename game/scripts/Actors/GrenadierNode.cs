using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Beach monster in a duck ring and an army cap, throwing grenades (spec 017).</summary>
public partial class GrenadierNode : Node2D, IAnimatedActor
{
    public static readonly Rect2 CullBounds = new(-130f, -190f, 260f, 210f);
    private static readonly Color[] Skins = [new("8fae45"), new("d9774f"), new("9a7bb8"), new("d8b64a")];

    private float _time;
    private float _throwT;
    private NVec _target;
    private float _lean, _roar, _stun;
    private Vector2 _hand = new(42f, -40f), _look = Vector2.Right;
    private readonly TurnAround _turn = new();
    private bool _posed;

    public float AnimTime => _time;

    public override void _Ready() => Paint.Setup(this);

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
        Animate(ActorClock.Step(delta));
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    private void Animate(float dt)
    {
        if (dt <= 0f) return;
        bool stunned = Model.State == GrenadierState.Stunned;
        float aim = Model.AimProgress;
        _time += dt;
        _throwT = MathF.Max(0f, _throwT - dt * 4f);
        _turn.Update(dt, Model.Facing, instant: !_posed);
        _posed = true;

        // Anticipation: leans back while aiming, whips forward on the throw, then settles.
        bool whip = _throwT > 0f;
        float rate = whip ? 42f : 14f;
        _stun = Damp.To(_stun, stunned ? 1f : 0f, 14f, dt);
        _lean = Damp.To(_lean, stunned ? 0f : -0.16f * aim + 0.24f * _throwT, rate, dt);
        _roar = Damp.To(_roar, stunned ? 0.3f : MathF.Max(aim, _throwT), rate, dt);
        var hand = whip ? new Vector2(56f, -70f + 20f * (1f - _throwT))
            : aim > 0f ? new Vector2(42f + 8f * aim, -40f - 74f * aim)
            : new Vector2(42f, -40f + 1.6f * MathF.Sin(_time * 3.5f - 0.8f));
        _hand = _hand.Lerp(hand, 1f - MathF.Exp(-(whip ? 42f : 20f) * dt));
        var look = (_target - Model.Feet).ToGodot().Normalized() * new Vector2(Model.Facing, 1f);
        _look = _look.Lerp(look, 1f - MathF.Exp(-14f * dt));
    }

    public override void _Draw()
    {
        bool stunned = Model.State == GrenadierState.Stunned;
        float aim = Model.AimProgress;
        Toon.GroundShadow(this, new Vector2(0f, 2f), 48f, 0.38f);

        float lean = _lean + 0.12f * _stun * MathF.Sin(_time * 9f);
        DrawSetTransform(Vector2.Zero, lean * Model.Facing, new Vector2(_turn.ScaleX, 1f));
        MonsterArt.Draw(this, Skin, _time, 0f, _roar, _look, new Vector2(-46f, -34f + 1.6f * MathF.Sin(_time * 3.5f)), _hand, stunned);
        DrawDuckRing();
        DrawCap();
        if (aim > 0f)
        {
            Toon.Glow(this, _hand + new Vector2(0f, -14f), 46f, Palette.TntRed with { A = 0.5f * aim });
            MonsterArt.Grenade(this, _hand + new Vector2(0f, -12f), 1f, MathF.Sin(_time * 40f) > 0f ? 0.6f * aim : 0f);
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
        // The buoy bobs a little after the body.
        float bob = 1.2f * MathF.Sin(_time * 3.5f - 1.2f);
        var o = new Vector2(0f, bob);
        Paint.Blob(this, new Vector2(0f, -24f) + o, new Vector2(52f, 13.5f), Palette.Gold, CharacterMaterial.Slick, 2.8f, 0f, 0.42f);
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 30f, y = 2f * i * i;
            Paint.Poly(this, [o + new Vector2(x - 6f, -34.6f + y), o + new Vector2(x + 6f, -34.6f + y), o + new Vector2(x + 8f, -24f), o + new Vector2(x + 7f, -12.6f - y), o + new Vector2(x - 5f, -12.6f - y), o + new Vector2(x - 4f, -24f)], Palette.White, CharacterMaterial.Slick, 0f, 0f, 0.3f);
        }

        Toon.Glint(this, new Vector2(-38f, -29f) + o, new Vector2(-19f, -32f) + o, 3f, 0.85f);
        // Duck head at the front.
        Paint.Limb(this, [o + new Vector2(49f, -25f), o + new Vector2(50f, -35f), o + new Vector2(56f, -46f)], 13f, 11f, Palette.Gold, CharacterMaterial.Slick, 2.4f, 0.32f);
        Paint.Blob(this, new Vector2(57f, -49f) + o, new Vector2(11.5f, 10.8f), Palette.Gold, CharacterMaterial.Slick, 2.4f, 0f, 0.36f);
        Paint.Smooth(this, [o + new Vector2(64f, -52f), o + new Vector2(72f, -51f), o + new Vector2(80f, -46.5f), o + new Vector2(72f, -43f), o + new Vector2(64f, -43f)], Palette.SparkHot, CharacterMaterial.Slick, 2f);
        DrawLine(new Vector2(66f, -47f) + o, new Vector2(77f, -46.6f) + o, Palette.Ink, 1.4f, true);
        DrawCircle(new Vector2(60f, -52f) + o, 2.6f, Palette.Ink);
        DrawCircle(new Vector2(59.3f, -52.8f) + o, 0.9f, Palette.White);
    }

    private void DrawCap()
    {
        var khaki = new Color("76743f");
        Paint.Smooth(this, [new(-27f, -96f), new(-25f, -111f), new(-12f, -118f), new(6f, -119f), new(22f, -114f), new(28f, -98f), new(0f, -95f)], khaki, CharacterMaterial.Cloth, 2.8f, 0.1f, 0.36f, 40f);
        Paint.Limb(this, [new(-26f, -98f), new(0f, -97f), new(27f, -100f)], 5f, 5f, khaki.Darkened(0.3f), CharacterMaterial.Leather, 1.4f);
        Paint.Smooth(this, [new(19f, -101f), new(34f, -101f), new(49f, -95f), new(45f, -90f), new(20f, -93f)], khaki.Darkened(0.22f), CharacterMaterial.Leather, 2.4f, 0f, 0.36f);
        Paint.Hatch(this, [new(-13f, -116f), new(-15f, -102f), new(15f, -115f), new(18f, -103f)], Palette.Ink with { A = 0.45f }, 1.3f);
        Toon.Poly(this, Toon.Star(stackalloc Vector2[10], new Vector2(2f, -108f), 6.8f, 3f), Palette.TntRed, 1.5f);
    }
}
