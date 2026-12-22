using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>
/// Chat-Baraqué (spec 013): muscular feline bodybuilder with sculpted six-pack abs.
/// Deflects the bat off his abs, shoves Eddy sideways, gets dazed on stomp, and flies away on blast.
/// </summary>
public partial class BuffCatNode : CharacterBody2D
{
    public static readonly Rect2 CullBounds = new(-140f, -210f, 280f, 240f);

    private const float Gravity = 2200f;
    private float _time;
    private float _defeatSpin;
    private Vector2 _defeatVel;
    private readonly RateEmitter _dust = new();
    private BuffCatState _lastState;

    public BuffCat Model { get; private set; } = null!;
    public int Id { get; private set; }
    public bool DefeatedHandled { get; set; }

    public static BuffCatNode Create(int id, BuffCatDef def)
    {
        var node = new BuffCatNode
        {
            Id = id,
            Model = new BuffCat(def.Feet, def.PatrolMinX, def.PatrolMaxX),
            Name = $"BuffCat{id}",
            ZIndex = 4,
            Position = new Vector2(def.Feet.X, def.Feet.Y),
            _time = id * 1.3f,
        };
        return node;
    }

    public override void _Ready()
    {
        CollisionLayer = PhysicsLayers.Bit(PhysicsLayers.Enemies);
        CollisionMask = PhysicsLayers.Bit(PhysicsLayers.World) | PhysicsLayers.Bit(PhysicsLayers.OneWay);
        FloorSnapLength = 10f;
        AddChild(new CollisionShape2D
        {
            Shape = new RectangleShape2D { Size = new Vector2(BuffCat.BodySize.X - 10f, BuffCat.BodySize.Y - 8f) },
            Position = new Vector2(0f, -(BuffCat.BodySize.Y - 8f) / 2f),
        });
    }

    public BuffCatEvent Tick(float dt, NVec playerFeet, bool playerAlive)
    {
        _time += dt;
        var ev = Model.Update(dt, playerFeet, playerAlive);

        if (Model.State == BuffCatState.Defeated)
        {
            if (!DefeatedHandled)
            {
                DefeatedHandled = true;
                _defeatVel = new Vector2(-Model.Direction * 420f, -920f);
                CollisionLayer = 0;
                CollisionMask = 0;
            }

            _defeatVel.Y += 2000f * dt;
            Position += _defeatVel * dt;
            _defeatSpin += 14f * dt;
            if (Position.Y > 2800f) Visible = false;
            return ev;
        }

        var v = Velocity;
        v.X = Model.DesiredVelocityX;
        v.Y = IsOnFloor() ? 0f : MathF.Min(v.Y + Gravity * dt, 1400f);
        Velocity = v;
        MoveAndSlide();
        Model.SyncPosition(GlobalPosition.ToNumerics());

        if (Model.State == BuffCatState.Charging && IsOnFloor() && FxSystem.Current is { } fx)
        {
            int puffs = _dust.Step(dt, fx.Rate(14f));
            if (puffs > 0) fx.Dust(GlobalPosition, puffs, -Model.Direction, 0.9f);
        }

        if (_lastState != Model.State && Model.State == BuffCatState.Flexing && FxSystem.Current is { } fx2)
            fx2.Sparkle(GlobalPosition + new Vector2(0f, -72f), Palette.BuffAbsHighlight, 6);
        _lastState = Model.State;

        return ev;
    }

    public void ResetToSpawn()
    {
        if (!Model.ResetToSpawn()) return;
        GlobalPosition = Model.Spawn.ToGodot();
        ResetPhysicsInterpolation();
        Velocity = Vector2.Zero;
        _defeatSpin = 0f;
        Visible = true;
    }

    public override void _Process(double delta) => OnScreen.RedrawIfVisible(this, CullBounds);

    public override void _Draw()
    {
        var s = Model.State;
        bool flexing = s == BuffCatState.Flexing;
        bool charging = s == BuffCatState.Charging;
        bool dazed = s == BuffCatState.Dazed;
        bool recovering = s == BuffCatState.Recovering;
        int dir = Model.Direction;
        float bob = charging ? MathF.Abs(MathF.Sin(_time * 18f)) * 7f
            : flexing ? MathF.Sin(_time * 28f) * 2.5f
            : MathF.Abs(MathF.Sin(_time * 6f)) * 3f;
        float flexScale = flexing ? 1.10f + 0.05f * MathF.Sin(_time * 24f) : 1f;
        var fur = Palette.BuffFur;
        var dark = Palette.BuffFurDark;
        var light = Palette.BuffFurLight;
        var absHi = flexing ? Palette.GoldGlow : Palette.BuffAbsHighlight;
        const float ink = 2.6f;

        if (s != BuffCatState.Defeated)
            Toon.GroundShadow(this, new Vector2(0f, 2f), 54f, 0.42f);

        DrawSetTransform(new Vector2(0f, -bob), s == BuffCatState.Defeated ? _defeatSpin : (charging ? dir * 0.14f : 0f), new Vector2(dir * flexScale, flexScale));

        // --- Whipping feline tail ---
        float wag = MathF.Sin(_time * (charging ? 20f : 6f)) * 8f;
        var tail = Toon.Cubic(stackalloc Vector2[10], new(-24f, -34f), new(-52f, -38f), new(-56f + wag, -74f), new(-42f + wag, -92f));
        Toon.TaperedStroke(this, tail, 9f, 4f, fur, light, dark, 2.2f);

        // --- Short sturdy legs (classic bodybuilder contrast!) ---
        float legSwing = (charging ? 18f : s == BuffCatState.Patrolling ? 10f : 0f) * MathF.Sin(_time * (charging ? 22f : 9f));
        DrawLeg(new Vector2(-18f, -32f), new Vector2(-20f - legSwing, -4f), dark, ink);
        DrawLeg(new Vector2(18f, -32f), new Vector2(20f + legSwing, -4f), fur, ink);

        // --- Massive V-shaped muscular torso ---
        ReadOnlySpan<Vector2> torso =
        [
            new(-42f, -98f),
            new(-26f, -108f),
            new(26f, -108f),
            new(42f, -98f),
            new(34f, -66f),
            new(26f, -34f),
            new(-26f, -34f),
            new(-34f, -66f),
        ];
        this.SpanColoredPolygon(torso, fur);
        // Defined shadow flanks.
        this.SpanColoredPolygon([new(20f, -108f), new(42f, -98f), new(34f, -66f), new(26f, -34f), new(16f, -34f), new(22f, -68f)], dark with { A = 0.55f });
        Toon.Closed(this, torso, Palette.Ink, ink);

        // --- HUGE sculpted pectoral plates ---
        Toon.ShadedEllipse(this, new Vector2(-14f, -86f), new Vector2(18f, 13f), light, 2.2f, shade: 0.22f);
        Toon.ShadedEllipse(this, new Vector2(14f, -86f), new Vector2(18f, 13f), light, 2.2f, shade: 0.22f);
        DrawLine(new Vector2(0f, -96f), new Vector2(0f, -74f), Palette.Ink, 2.4f, true);

        // --- Iconic gleaming SIX-PACK ABS ---
        for (int row = 0; row < 3; row++)
        {
            float ay = -72f + row * 12f;
            float w = 12.5f - row * 1.1f;
            for (int col = -1; col <= 1; col += 2)
            {
                var r = new Rect2(col < 0 ? -w - 1.5f : 1.5f, ay, w, 9.5f);
                Toon.Rect(this, r, absHi.Lerp(light, 0.35f), 2.0f);
                DrawLine(new Vector2(r.Position.X + 2f, r.Position.Y + 2f), new Vector2(r.End.X - 3f, r.Position.Y + 2f), Palette.White with { A = flexing ? 0.92f : 0.55f }, 1.8f, true);
            }
        }

        // --- Champion belt with golden buckle ---
        Toon.Rect(this, new Rect2(-30f, -38f, 60f, 12f), Palette.Ink, 2.2f);
        Toon.ShadedEllipse(this, new Vector2(0f, -32f), new Vector2(13f, 8.5f), Palette.BuffBelt, 2.2f, shade: 0.22f);
        DrawCircle(new Vector2(-3f, -35f), 2.2f, Palette.White with { A = 0.8f });

        // --- Massive flexing / charging biceps ---
        DrawArm(side: -1, flexing, charging, dazed, fur, light, dark, ink);
        DrawArm(side: 1, flexing, charging, dazed, fur, light, dark, ink);

        // --- Smug small muscular cat head perched on huge traps ---
        var hc = new Vector2(2f, -118f);
        Toon.Poly(this, [hc + new Vector2(-18f, -6f), hc + new Vector2(-21f, -27f), hc + new Vector2(-6f, -14f)], fur, 2.2f);
        Toon.Poly(this, [hc + new Vector2(18f, -6f), hc + new Vector2(21f, -27f), hc + new Vector2(6f, -14f)], fur, 2.2f);
        this.SpanColoredPolygon([hc + new Vector2(-15f, -10f), hc + new Vector2(-17f, -22f), hc + new Vector2(-8f, -14f)], Palette.Pink);
        this.SpanColoredPolygon([hc + new Vector2(15f, -10f), hc + new Vector2(17f, -22f), hc + new Vector2(8f, -14f)], Palette.Pink);
        Toon.ShadedEllipse(this, hc, new Vector2(21f, 16f), fur, ink, shade: 0.2f);
        // Strong heroic chin.
        Toon.Ellipse(this, hc + new Vector2(2f, 10f), new Vector2(11f, 6f), light, 1.8f);

        // Eyes & expression.
        if (dazed)
        {
            Toon.DeadEye(this, hc + new Vector2(-6f, -2f), 4.5f);
            Toon.DeadEye(this, hc + new Vector2(9f, -2f), 4.5f);
            Toon.Ellipse(this, hc + new Vector2(2f, 8f), new Vector2(5f, 4f), Palette.Mouth, 1.6f);
        }
        else
        {
            // Smug sunglasses-like intense brow + glowing yellow eyes!
            Toon.Circle(this, hc + new Vector2(-5f, -2f), 5.6f, Palette.CatEye, 1.8f);
            Toon.Circle(this, hc + new Vector2(10f, -2f), 5.6f, Palette.CatEye, 1.8f);
            DrawCircle(hc + new Vector2(-3.5f, -2f), 2.3f, Palette.Ink);
            DrawCircle(hc + new Vector2(11.5f, -2f), 2.3f, Palette.Ink);
            DrawLine(hc + new Vector2(-13f, -8f), hc + new Vector2(2f, -4f), Palette.Ink, 3.2f, true);
            DrawLine(hc + new Vector2(17f, -8f), hc + new Vector2(3f, -4f), Palette.Ink, 3.2f, true);
            // Cocky grin with sharp fang.
            DrawArc(hc + new Vector2(3f, 5f), 8f, 0.2f, Mathf.Pi - 0.3f, 8, Palette.Ink, 2.2f, true);
            this.SpanColoredPolygon([hc + new Vector2(6f, 8f), hc + new Vector2(10f, 8f), hc + new Vector2(8f, 13f)], Palette.White);
        }

        // Glint stars on flexing abs!
        if (flexing)
        {
            float pulse = 0.65f + 0.35f * MathF.Sin(_time * 22f);
            Toon.Poly(this, Toon.Star(stackalloc Vector2[10], new Vector2(-12f, -66f), 11f * pulse, 3.5f, _time * 5f), Palette.White, 0f);
            Toon.Poly(this, Toon.Star(stackalloc Vector2[10], new Vector2(14f, -54f), 9f * pulse, 3.0f, -_time * 6f), Palette.GoldGlow, 0f);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        if (dazed)
        {
            Span<Vector2> star = stackalloc Vector2[10];
            for (int i = 0; i < 3; i++)
            {
                float a = _time * 6.5f + i * MathF.Tau / 3f;
                Toon.Poly(this, Toon.Star(star, new Vector2(MathF.Cos(a) * 32f, -150f + MathF.Sin(a) * 9f), 9f, 4f, _time * 4f), Palette.Spark, 1.8f);
            }
        }
        else if (recovering)
        {
            float drop = (_time * 3f) % 1f;
            Toon.Circle(this, new Vector2(dir * 26f, -124f + drop * 18f), 4f, Palette.Water with { A = 1f - drop }, 1.4f);
        }
    }

    private void DrawLeg(Vector2 hip, Vector2 foot, Color fill, float ink)
    {
        Toon.TaperedStroke(this, [hip, hip.Lerp(foot, 0.5f) + new Vector2(3f, 0f), foot], 15f, 11f, fill, null, null, ink);
        Toon.Ellipse(this, foot + new Vector2(6f, 0f), new Vector2(12f, 6.5f), fill.Darkened(0.18f), 2.0f);
    }

    private void DrawArm(int side, bool flexing, bool charging, bool dazed, Color fur, Color light, Color dark, float ink)
    {
        var sh = new Vector2(side * 38f, -94f);
        Vector2 elbow, fist;
        if (flexing)
        {
            elbow = sh + new Vector2(side * 24f, -4f);
            fist = elbow + new Vector2(-side * 4f, -32f);
        }
        else if (charging && side > 0)
        {
            elbow = sh + new Vector2(28f, 6f);
            fist = elbow + new Vector2(22f, -4f);
        }
        else if (dazed)
        {
            elbow = sh + new Vector2(side * 12f, 22f);
            fist = elbow + new Vector2(side * 6f, 20f);
        }
        else
        {
            float swing = MathF.Sin(_time * 8f) * 6f * side;
            elbow = sh + new Vector2(side * 18f, 18f);
            fist = elbow + new Vector2(side * 8f + swing, 22f);
        }

        // Giant shoulder deltoid + bicep bulge.
        Toon.TaperedStroke(this, [sh, elbow, fist], 22f, 14f, side > 0 ? fur : dark, light, dark, ink);
        Toon.ShadedEllipse(this, sh.Lerp(elbow, 0.55f) + new Vector2(0f, flexing ? -6f : 0f), new Vector2(16f, 12f), side > 0 ? light : fur, 2.0f, shade: 0.2f);
        Toon.ShadedEllipse(this, fist, new Vector2(12f, 11f), side > 0 ? fur : dark, ink, shade: 0.24f);
    }
}
