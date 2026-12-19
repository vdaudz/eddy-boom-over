using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Chat-Bombe: purple cat with a fuse on its head (spec 002).</summary>
public partial class BombCatNode : CharacterBody2D
{
    private const float Gravity = 2200f;
    private float _time;
    private float _spin;
    private float _happy;
    private float _fxClock;
    private float _heartClock;
    private float? _groundBelow;

    public BombCat Model { get; private set; } = null!;
    public int Id { get; private set; }
    /// <summary>Set by GameWorld once its explosion has been applied.</summary>
    public bool Blasted { get; set; }
    public NVec LookTarget { get; set; }

    public static BombCatNode Create(int id, BombCatDef def)
    {
        var node = new BombCatNode
        {
            Id = id,
            Model = new BombCat(def.Feet, def.PatrolMinX, def.PatrolMaxX),
            Name = $"BombCat{id}",
            ZIndex = 4,
            Position = new Vector2(def.Feet.X, def.Feet.Y),
        };
        node._time = id * 1.7f;
        return node;
    }

    public override void _Ready()
    {
        CollisionLayer = PhysicsLayers.Bit(PhysicsLayers.Enemies);
        CollisionMask = PhysicsLayers.Bit(PhysicsLayers.World) | PhysicsLayers.Bit(PhysicsLayers.OneWay);
        FloorSnapLength = 10f;
        AddChild(new CollisionShape2D
        {
            Shape = new RectangleShape2D { Size = new Vector2(BombCat.BodySize.X - 8f, BombCat.BodySize.Y - 6f) },
            Position = new Vector2(0f, -(BombCat.BodySize.Y - 6f) / 2f),
        });
    }

    public BombCatEvent Tick(float dt, NVec playerFeet, bool playerAlive)
    {
        _time += dt;
        LookTarget = playerFeet;
        var ev = Model.Update(dt, playerFeet, playerAlive);
        switch (Model.State)
        {
            case BombCatState.Patrolling:
            case BombCatState.FuseLit:
            case BombCatState.Defused:
            {
                var v = Velocity;
                v.X = Model.DesiredVelocityX;
                v.Y = IsOnFloor() ? 0f : MathF.Min(v.Y + Gravity * dt, 1400f);
                Velocity = v;
                MoveAndSlide();
                break;
            }
            case BombCatState.Batted:
            {
                if (Model.BattedTime <= dt + 0.0001f) Velocity = Model.LaunchVelocity.ToGodot();
                Velocity += new Vector2(0f, Gravity * 0.8f * dt);
                _spin += dt * 14f * Model.Direction;
                MoveAndSlide();
                if (GetSlideCollisionCount() > 0) Model.NotifyImpact();
                break;
            }
            case BombCatState.Exploded:
                if (Visible)
                {
                    Visible = false;
                    CollisionLayer = 0;
                    CollisionMask = 0;
                }
                break;
        }

        if (Model.State == BombCatState.Defused) _happy = MathF.Min(1f, _happy + dt * 3f);
        Model.SyncPosition(GlobalPosition.ToNumerics());
        EmitFx(dt);
        QueueRedraw();
        return ev;
    }

    public void Bat(int direction)
    {
        if (Model.TryBat(direction)) Velocity = Model.LaunchVelocity.ToGodot();
    }

    public void ResetToSpawn()
    {
        if (!Model.ResetIfArmed()) return;
        GlobalPosition = Model.Spawn.ToGodot();
        Velocity = Vector2.Zero;
        _spin = 0f;
    }

    private bool Lit => Model.State is BombCatState.FuseLit or BombCatState.Batted;
    private float Urgency => Lit ? 1f - Model.FuseRatio : 0f;
    private int Dir => Model.Direction == 0 ? (LookTarget.X < GlobalPosition.X ? -1 : 1) : Model.Direction;

    /// <summary>Vertical hop of the body above the feet (animation only).</summary>
    private float Hop => Model.State switch
    {
        BombCatState.FuseLit => MathF.Abs(MathF.Sin(_time * 14f)) * 9f,
        BombCatState.Defused or BombCatState.Batted => 0f,
        _ => MathF.Abs(MathF.Sin(_time * 6f)) * 3f,
    };

    private float FuseLength => Lit ? 6f + 26f * Model.FuseRatio : (Model.State == BombCatState.Defused ? 7f : 32f);

    /// <summary>Fuse tip in body space (origin = body center, facing right).</summary>
    private Vector2 FuseTipLocal => new Vector2(4f, -28f) + new Vector2(FuseLength * 0.45f, -FuseLength);

    private Vector2 BodyCenter => new(0f, -30f - Hop);

    private void EmitFx(float dt)
    {
        var fx = FxSystem.Current;
        if (fx is null || !Visible) return;
        var m = Model;
        _groundBelow = m.State == BombCatState.Batted ? null : Toon.GroundDistance(this, GlobalPosition + new Vector2(0f, -20f)) - 20f;
        _fxClock += dt;

        if (Lit)
        {
            float swell = 1f + 0.12f * Urgency;
            var tip = FuseTipLocal * new Vector2(Dir * swell, swell);
            if (m.State == BombCatState.Batted) tip = tip.Rotated(_spin);
            var world = GlobalPosition + BodyCenter + tip;
            fx.FuseSparks(world, 1);
            fx.Glow(world, 52f + 10f * MathF.Sin(_time * 40f), Palette.SparkHot with { A = 0.75f });
            fx.Glow(GlobalPosition + BodyCenter, 70f + 60f * Urgency, Palette.TntRed with { A = 0.2f + 0.45f * Urgency });

            if (_fxClock > 0.22f - 0.12f * Urgency)
            {
                _fxClock = 0f;
                if (m.State != BombCatState.Batted) fx.Sweat(GlobalPosition + BodyCenter + new Vector2(-Dir * 14f, -24f), -Dir);
            }

            if (m.State == BombCatState.Batted) fx.FireTrail(GlobalPosition + BodyCenter, Velocity);

            if (m.State == BombCatState.FuseLit && IsOnFloor() && MathF.Sin(_time * 14f) is > -0.25f and < 0.25f)
                fx.Dust(GlobalPosition, 1, -Dir, 0.6f);
        }
        else if (m.State == BombCatState.Defused)
        {
            _heartClock -= dt;
            if (_heartClock <= 0f)
            {
                _heartClock = 0.55f;
                fx.Hearts(GlobalPosition + new Vector2(0f, -70f));
            }
        }
    }

    public override void _Draw()
    {
        var m = Model;
        int dir = Dir;
        bool lit = Lit;
        bool defused = m.State == BombCatState.Defused;
        bool batted = m.State == BombCatState.Batted;
        float urgency = Urgency;
        float flash = lit && MathF.Sin(_time * (10f + 30f * urgency)) > 0.2f ? 0.25f + 0.5f * urgency : 0f;
        var body = Palette.CatPurple.Lerp(Palette.TntRed, flash);
        var dark = Palette.CatPurpleDark.Lerp(Palette.TntRed.Darkened(0.3f), flash);
        float swell = 1f + 0.12f * urgency;

        if (_groundBelow is { } gd && gd < 300f)
        {
            float h = Mathf.Clamp((gd + Hop) / 300f, 0f, 1f);
            Toon.GroundShadow(this, new Vector2(0f, MathF.Max(0f, gd) + 2f), 40f * (1f - 0.5f * h), 0.4f * (1f - 0.7f * h));
        }

        // Squash & stretch: bouncy walk, frantic when lit, purring when defused, trembling near the end of the fuse.
        float bounce = defused ? 0.03f * MathF.Sin(_time * 9f) : lit ? 0.09f * MathF.Sin(_time * 28f) : 0.05f * MathF.Sin(_time * 12f);
        if (batted) bounce = 0f;
        var jitter = new Vector2(MathF.Sin(_time * 91f), MathF.Cos(_time * 77f)) * 2.5f * urgency * urgency;
        DrawSetTransform(BodyCenter + jitter + new Vector2(0f, 29f * bounce), batted ? _spin : 0f, new Vector2(dir * swell * (1f + bounce), swell * (1f - bounce)));
        var c = Vector2.Zero;

        // Tail: smooth curve with stripes.
        float wag = MathF.Sin(_time * (lit ? 16f : 5f)) * (lit ? 5f : 9f);
        var tail = new Vector2[9];
        Vector2 t0 = c + new Vector2(-24f, 12f), t1 = c + new Vector2(-50f, 8f), t2 = c + new Vector2(-46f + wag, -26f - (lit ? 8f : 0f));
        for (int i = 0; i < tail.Length; i++)
        {
            float k = i / (float)(tail.Length - 1);
            tail[i] = t0.Lerp(t1, k).Lerp(t1.Lerp(t2, k), k);
        }

        Toon.Polyline(this, tail, 8.5f, body, 3.5f);
        for (int i = 3; i < tail.Length - 1; i += 2) DrawLine(tail[i] + new Vector2(-4f, 0f), tail[i] + new Vector2(4f, 0f), dark, 3.5f);
        DrawCircle(tail[^1], 4.2f, dark);

        // Feet.
        for (int i = -1; i <= 1; i += 2)
        {
            float step = defused || batted ? 0f : MathF.Sin(_time * (lit ? 26f : 12f) + i) * (lit ? 7f : 4f);
            Toon.Ellipse(this, c + new Vector2(i * 13f + step, 27f), new Vector2(9.5f, 6f), dark, 3.5f);
        }

        // Ears (flattened back when panicking) + cheek tufts, under the body outline.
        float ear = lit ? -6f : 0f;
        Toon.Poly(this, [c + new Vector2(-26f, -12f), c + new Vector2(-24f + ear, -43f), c + new Vector2(-6f, -24f)], body, 4f);
        Toon.Poly(this, [c + new Vector2(26f, -12f), c + new Vector2(22f + ear, -43f), c + new Vector2(6f, -24f)], body, 4f);
        DrawColoredPolygon([c + new Vector2(-21f, -19f), c + new Vector2(-21.5f + ear * 0.8f, -35f), c + new Vector2(-12f, -25f)], Palette.Pink);
        DrawColoredPolygon([c + new Vector2(21f, -19f), c + new Vector2(20f + ear * 0.8f, -35f), c + new Vector2(12f, -25f)], Palette.Pink);
        for (int i = -1; i <= 1; i += 2)
            Toon.Poly(this, [c + new Vector2(i * 27f, -2f), c + new Vector2(i * 41f, 3f), c + new Vector2(i * 31f, 8f), c + new Vector2(i * 39f, 14f), c + new Vector2(i * 24f, 14f)], body, 3.5f);

        // Body/head blob with volume, lighter belly, back stripes.
        Toon.ShadedEllipse(this, c, new Vector2(32f, 29f), body, 5f, 0f, 1f, 0.22f);
        DrawColoredPolygon(Toon.EllipsePoints(c + new Vector2(3f, 15f), new Vector2(17f, 10.5f), 16), Palette.CatBelly.Lerp(Palette.Explosion, flash));
        for (int i = 0; i < 3; i++)
            DrawLine(c + new Vector2(-25f + i * 5f, -13f - i * 5f), c + new Vector2(-17f + i * 5f, -8f - i * 4.5f), dark, 4f, true);

        // Fuse from the top of the head.
        var fuseBase = c + new Vector2(4f, -28f);
        var fuseTip = c + FuseTipLocal;
        float fuseLen = FuseLength;
        Toon.Rect(this, new Rect2(fuseBase + new Vector2(-7f, -4f), new Vector2(14f, 8f)), Palette.Ink.Lightened(0.25f), 3f);
        Toon.Glint(this, fuseBase + new Vector2(-4f, -2f), fuseBase + new Vector2(1f, -2f), 1.6f, 0.45f);
        Toon.Polyline(this, [fuseBase, fuseBase + new Vector2(fuseLen * 0.1f, -fuseLen * 0.6f), fuseTip], 4f, Palette.Fuse, 2.5f);
        if (lit)
        {
            float r = 9f + 4f * MathF.Sin(_time * 40f);
            Toon.Poly(this, Toon.Star(fuseTip, r + 7f, r * 0.45f, 7, _time * 10f), Palette.SparkHot, 2.5f);
            Toon.Poly(this, Toon.Star(fuseTip, r, r * 0.4f, 5, -_time * 14f), Palette.Spark, 0f);
            DrawCircle(fuseTip, r * 0.35f, Palette.White);
        }
        else if (defused)
        {
            DrawLine(fuseTip + new Vector2(-4f, -1f), fuseTip + new Vector2(4f, 1f), Palette.Ink, 2f);
        }

        // Face.
        var look = (new Vector2(LookTarget.X, LookTarget.Y - 50f) - GlobalPosition).Normalized() * new Vector2(dir, 1f);
        var eL = c + new Vector2(-10f, -6f);
        var eR = c + new Vector2(12f, -6f);
        if (defused)
        {
            DrawArc(eL + new Vector2(0f, 2f), 7f, Mathf.Pi + 0.3f, Mathf.Tau - 0.3f, 8, Palette.Ink, 4f, true);
            DrawArc(eR + new Vector2(0f, 2f), 7f, Mathf.Pi + 0.3f, Mathf.Tau - 0.3f, 8, Palette.Ink, 4f, true);
            DrawArc(c + new Vector2(1f, 8f), 8f, 0.3f, Mathf.Pi - 0.3f, 10, Palette.Ink, 3.5f, true);
            DrawCircle(c + new Vector2(-20f, 7f), 5.5f * _happy, Palette.Pink with { A = 0.75f });
            DrawCircle(c + new Vector2(22f, 7f), 5.5f * _happy, Palette.Pink with { A = 0.75f });
        }
        else
        {
            bool blink = !lit && (_time * 0.31f + Id * 0.37f) % 1f > 0.955f;
            float eye = lit ? 13f + 2.5f * urgency : 11f;
            if (blink)
            {
                DrawLine(eL + new Vector2(-8f, 0f), eL + new Vector2(8f, 0f), Palette.Ink, 3.5f, true);
                DrawLine(eR + new Vector2(-8f, 0f), eR + new Vector2(8f, 0f), Palette.Ink, 3.5f, true);
            }
            else
            {
                Toon.Eye(this, eL, eye, look, Palette.White, lit ? 0.24f : 0.42f);
                Toon.Eye(this, eR, eye * 0.92f, look, Palette.White, lit ? 0.24f : 0.42f);
                if (!lit)
                {
                    // Mischievous lids while patrolling.
                    DrawLine(eL + new Vector2(-11f, -9f), eL + new Vector2(8f, -4f), Palette.Ink, 4.5f, true);
                    DrawLine(eR + new Vector2(11f, -9f), eR + new Vector2(-8f, -4f), Palette.Ink, 4.5f, true);
                }
            }

            // Nose, mouth with fangs.
            var mo = c + new Vector2(1f, 10f);
            DrawColoredPolygon([mo + new Vector2(-3.5f, -6f), mo + new Vector2(3.5f, -6f), mo + new Vector2(0f, -1.5f)], Palette.Pink);
            if (lit) Toon.Ellipse(this, mo + new Vector2(0f, 3f), new Vector2(8f, 6f + 4f * urgency), Palette.Mouth, 3f);
            else DrawPolyline([mo + new Vector2(-8f, 0f), mo + new Vector2(-3f, 3f), mo + new Vector2(0f, 0f), mo + new Vector2(3f, 3f), mo + new Vector2(8f, 0f)], Palette.Ink, 3f, true);
            Toon.Poly(this, [mo + new Vector2(-6f, 1f), mo + new Vector2(-3f, 1f), mo + new Vector2(-4.5f, 8f)], Palette.White, 2f);
            Toon.Poly(this, [mo + new Vector2(3f, 1f), mo + new Vector2(6f, 1f), mo + new Vector2(4.5f, 8f)], Palette.White, 2f);
            // Whiskers.
            float tw = MathF.Sin(_time * (lit ? 30f : 4f)) * (lit ? 2.5f : 1.2f);
            for (int i = -1; i <= 1; i += 2)
            {
                DrawLine(c + new Vector2(i * 18f, 6f), c + new Vector2(i * 39f, 1f + tw), Palette.Ink, 2f, true);
                DrawLine(c + new Vector2(i * 18f, 10f), c + new Vector2(i * 39f, 13f - tw), Palette.Ink, 2f, true);
            }
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (batted)
        {
            for (int i = 0; i < 4; i++)
            {
                float y = -52f + i * 15f;
                float len = 50f + 30f * Toon.Hash(i, (int)(_time * 30f));
                DrawLine(new Vector2(-m.Direction * (44f + i % 2 * 12f), y), new Vector2(-m.Direction * (44f + len), y), Palette.White with { A = 0.85f }, 4f, true);
            }
        }
    }
}
