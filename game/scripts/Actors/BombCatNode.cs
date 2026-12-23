using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Chat-Bombe: purple cat with a fuse on its head (spec 002).</summary>
public partial class BombCatNode : CharacterBody2D, IAnimatedActor
{
    /// <summary>Local-space area covered by the drawing, for off-screen culling (PF-05). Body, tail, fuse sparks.</summary>
    private GroundProbe _ground = null!;

    public static readonly Rect2 CullBounds = new Rect2(-140f, -180f, 280f, 220f);

    private const float Gravity = 2200f;
    private float _time;
    private float _spin;
    private float _happy;
    // Animation state, advanced once per rendered frame (CP-11). Clocks are accumulated, so a change of pace never skips a step.
    private float _anim, _trot, _hopPhase, _wag;
    private float _panic;       // 0 calm, 1 fuse lit
    private float _stride;      // 0 standing, 1 walking
    private float _rest;        // 0, 1 sitting happy once defused
    private float _hop;
    private Vector2 _look = Vector2.Right;
    private readonly TurnAround _turn = new();
    private readonly FollowThrough _tail = new(2.4f, 0.3f, 0.035f, 9f);
    private float _fxClock;
    private float _heartClock;
    private readonly RateEmitter _sparks = new(), _flames = new(), _smoke = new(), _trailSparks = new(), _dust = new();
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
        _ground = new GroundProbe(new Vector2(0f, -20f));
        AddChild(_ground);
        Paint.Setup(this);
        _turn.Update(0f, Dir, instant: true);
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
                MoveAndSlide();
                if (GetSlideCollisionCount() > 0) Model.NotifyImpact();
                break;
            }
            case BombCatState.Exploded:
            case BombCatState.Hexed:
                if (Visible)
                {
                    Visible = false;
                    CollisionLayer = 0;
                    CollisionMask = 0;
                }
                break;
        }

        Model.SyncPosition(GlobalPosition.ToNumerics());
        EmitFx(dt);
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
        ResetPhysicsInterpolation();
        Velocity = Vector2.Zero;
        _spin = 0f;
    }

    private bool Lit => Model.State is BombCatState.FuseLit or BombCatState.Batted;
    private float Urgency => Lit ? 1f - Model.FuseRatio : 0f;
    private int Dir => Model.Direction == 0 ? (LookTarget.X < GlobalPosition.X ? -1 : 1) : Model.Direction;

    private float FuseLength => Lit ? 6f + 26f * Model.FuseRatio : (Model.State == BombCatState.Defused ? 7f : 32f);

    /// <summary>Fuse tip in body space (origin = body center, facing right) perched atop the cat's head.</summary>
    private Vector2 FuseTipLocal => new Vector2(15f, -31f) + new Vector2(FuseLength * 0.16f, -FuseLength * 0.85f);

    private Vector2 BodyCenter => new(0f, -28f - _hop);

    private void EmitFx(float dt)
    {
        var fx = FxSystem.Current;
        if (fx is null || !Visible) return;
        var m = Model;
        _groundBelow = m.State == BombCatState.Batted ? null : _ground.Distance() - 20f;
        _fxClock += dt;

        if (Lit)
        {
            float swell = 1f + 0.12f * Urgency;
            var tip = FuseTipLocal * new Vector2(Dir * swell, swell);
            if (m.State == BombCatState.Batted) tip = tip.Rotated(_spin);
            var world = GlobalPosition + BodyCenter + tip;
            fx.FuseSparks(world, _sparks.Step(dt, fx.Rate(FxSystem.FuseSparksPerSecond)));
            fx.Glow(world, 52f + 10f * MathF.Sin(_time * 40f), Palette.SparkHot with { A = 0.78f });
            fx.Glow(GlobalPosition + BodyCenter, 70f + 60f * Urgency, Palette.TntRed with { A = 0.18f + 0.4f * Urgency });

            if (_fxClock > 0.22f - 0.12f * Urgency)
            {
                _fxClock = 0f;
                if (m.State != BombCatState.Batted) fx.Sweat(GlobalPosition + BodyCenter + new Vector2(-Dir * 8f, -28f), -Dir);
            }

            if (m.State == BombCatState.Batted)
                fx.FireTrail(GlobalPosition + BodyCenter, Velocity,
                    _flames.Step(dt, fx.Rate(FxSystem.TrailFlamesPerSecond)),
                    _smoke.Step(dt, FxSystem.TrailSmokePerSecond),
                    _trailSparks.Step(dt, fx.Rate(FxSystem.TrailSparksPerSecond)));

            // Paw dust while running with a lit fuse: ~9 puffs per second (formerly a per-tick sine window).
            if (m.State == BombCatState.FuseLit && IsOnFloor())
            {
                int puffs = _dust.Step(dt, 9f);
                if (puffs > 0) fx.Dust(GlobalPosition, puffs, -Dir, 0.6f);
            }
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

    /// <summary>Redraw at most once per rendered frame (spec 011, PF-18): a redraw queued from a physics tick runs at the end of
    /// that tick, so a slow frame catching up 4 ticks used to rebuild the drawing 4 times.</summary>
    public override void _Process(double delta)
    {
        Animate(ActorClock.Step(delta));
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    public float AnimTime => _anim;

    private void Animate(float dt)
    {
        if (dt <= 0f) return;
        bool defused = Model.State == BombCatState.Defused, batted = Model.State == BombCatState.Batted;
        _anim += dt;
        _panic = Damp.To(_panic, Lit ? 1f : 0f, 16f, dt);
        _rest = Damp.To(_rest, defused ? 1f : 0f, 10f, dt);
        _stride = Damp.To(_stride, batted ? 0f : Damp.Step(5f, 70f, MathF.Abs(Velocity.X)), 14f, dt);
        _happy = Damp.To(_happy, defused ? 1f : 0f, 6f, dt);
        _trot += dt * Mathf.Lerp(11f, 24f, _panic);
        _hopPhase += dt * Mathf.Lerp(6f, 14f, _panic);
        _wag += dt * Mathf.Lerp(5f, 18f, _panic);
        _hop = Damp.To(_hop, defused || batted ? 0f : MathF.Abs(MathF.Sin(_hopPhase)) * Mathf.Lerp(2.5f, 9f, _panic), 40f, dt);
        if (batted) _spin += dt * 14f * Model.Direction;
        _turn.Update(dt, Dir, instant: batted);
        _tail.Update(dt, new NVec(Velocity.X * Dir, Velocity.Y * 0.4f));
        var look = (new Vector2(LookTarget.X, LookTarget.Y - 50f) - GlobalPosition).Normalized() * new Vector2(Dir, 1f);
        _look = _look.Lerp(look, 1f - MathF.Exp(-14f * dt));
    }

    public override void _Draw()
    {
        var m = Model;
        bool lit = Lit;
        bool defused = m.State == BombCatState.Defused;
        bool batted = m.State == BombCatState.Batted;
        float urgency = Urgency;
        // Warning glow: a soft pulse getting faster and stronger, instead of an on / off blink.
        float pulse = 0.5f + 0.5f * MathF.Sin(_time * (10f + 30f * urgency));
        float flash = lit ? pulse * pulse * (0.25f + 0.5f * urgency) : 0f;
        var body = Palette.CatLavender.Lerp(Palette.TntRed, flash);
        var dark = Palette.CatLavenderDark.Lerp(Palette.TntRed.Darkened(0.32f), flash);
        var light = Palette.CatLavenderLight.Lerp(Palette.Explosion, flash);
        float swell = 1f + 0.10f * urgency;
        const float ink = 2.2f;

        if (_groundBelow is { } gd && gd < 300f)
        {
            float h = Mathf.Clamp((gd + _hop) / 300f, 0f, 1f);
            Toon.GroundShadow(this, new Vector2(0f, MathF.Max(0f, gd) + 2f), 42f * (1f - 0.5f * h), 0.36f * (1f - 0.7f * h));
        }

        float bounce = batted ? 0f : Mathf.Lerp(0.035f * MathF.Sin(_hopPhase * 2f - 0.6f), 0.02f * MathF.Sin(_anim * 5f), _rest) * (1f + _panic);
        var jitter = new Vector2(MathF.Sin(_anim * 91f), MathF.Cos(_anim * 77f)) * 2.2f * urgency * urgency;
        DrawSetTransform(BodyCenter + jitter + new Vector2(0f, 26f * bounce), batted ? _spin : 0f, new Vector2(_turn.ScaleX * swell * (1f + bounce), swell * (1f - bounce)));

        // --- S-shaped tail: wags, puffs up in panic, and trails behind the body ---
        float wag = MathF.Sin(_wag) * Mathf.Lerp(8f, 6f, _panic);
        float late = MathF.Sin(_wag - 1.1f) * Mathf.Lerp(9f, 7f, _panic);
        var drag = new Vector2(_tail.Offset.X, _tail.Offset.Y);
        var tail = Toon.Cubic(stackalloc Vector2[11],
            new(-22f, 4f),
            new(-41f + drag.X * 0.4f, 5f),
            new(-37f + wag + drag.X * 0.8f, -20f + drag.Y * 0.6f),
            new(-47f + late * 1.3f + drag.X, -27f - 7f * _panic + drag.Y));
        Paint.Limb(this, tail, 8.4f + 2f * _panic, 5f + 2.5f * _panic, body, CharacterMaterial.Fur, ink * 0.95f, 0.3f, 44f);
        for (int i = 3; i < 9; i += 2)
        {
            var n = (tail[i + 1] - tail[i]).Normalized().Orthogonal() * 2.3f;
            Paint.Limb(this, [tail[i] - n, tail[i] + n], 2.4f, 1.6f, dark, CharacterMaterial.Fur, 0f);
        }

        // --- Far legs, body, near legs ---
        DrawCatLeg(new Vector2(-17f, 9f), _trot + MathF.PI, dark, ink);
        DrawCatLeg(new Vector2(7f, 9f), _trot, dark, ink);

        ReadOnlySpan<Vector2> torso =
        [
            new(-27f, 6f), new(-24.5f, -4f), new(-15f, -9.5f), new(-3f, -8f), new(8f, -8f), new(16f, -3f),
            new(15f, 9f), new(8f, 14.5f), new(-5f, 15.6f), new(-20f, 15.4f),
        ];
        Paint.Smooth(this, torso, body, CharacterMaterial.Fur, ink, 0.12f, 0.3f, 48f);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[14], new Vector2(-4f, 11.6f), new Vector2(12.5f, 3.4f)), light with { A = 0.6f });
        // Tabby stripes, painted as tapered brush strokes.
        for (int i = 0; i < 4; i++)
        {
            float x = -21f + i * 6.4f;
            Paint.Limb(this, [new(x + 1f, -6.6f + (i == 0 ? 2.4f : 0f)), new(x - 0.4f, -2f), new(x + 0.6f, 3f)], 3.6f, 1f, dark, CharacterMaterial.Fur, 0f);
        }

        DrawCatLeg(new Vector2(-12f, 10f), _trot, body, ink);
        DrawCatLeg(new Vector2(11f, 10f), _trot + MathF.PI, body, ink);

        DrawHead(body, dark, light, lit, defused, urgency, ink);

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (m.FuseSecondsLeft > 0) DrawCountdown(m.FuseSecondsLeft, urgency);
        if (batted)
        {
            for (int i = 0; i < 4; i++)
            {
                float y = -52f + i * 15f;
                float len = 50f + 30f * Toon.Hash(i, (int)(_time * 30f));
                DrawLine(new Vector2(-m.Direction * (44f + i % 2 * 12f), y), new Vector2(-m.Direction * (44f + len), y), Palette.White with { A = 0.85f }, 3.5f, true);
            }
        }
    }

    private void DrawHead(Color body, Color dark, Color light, bool lit, bool defused, float urgency, float ink)
    {
        // The head trails the hop of the body a little.
        var hc = new Vector2(16f, -12f + 1.2f * MathF.Sin(_hopPhase * 2f - 1.4f) * (1f - _rest));
        float ear = -6f * _panic + 1.2f * MathF.Sin(_hopPhase * 2f - 2f);
        float twitch = !lit && (_anim * 0.43f + Id * 0.21f) % 1f is > 0.93f ? 3f * MathF.Sin(_anim * 60f) : 0f;
        ReadOnlySpan<Vector2> earL = [hc + new Vector2(-18.5f, -7f), hc + new Vector2(-17f + ear * 0.4f, -20f), hc + new Vector2(-15f + ear + twitch, -32.5f), hc + new Vector2(-7.5f + ear * 0.3f, -24f), hc + new Vector2(-1f, -16f)];
        ReadOnlySpan<Vector2> earR = [hc + new Vector2(18.5f, -6f), hc + new Vector2(18.5f + ear * 0.4f, -19f), hc + new Vector2(17.5f + ear, -31.5f), hc + new Vector2(10f + ear * 0.3f, -23.5f), hc + new Vector2(3f, -15.5f)];
        Paint.Poly(this, earL, body, CharacterMaterial.Fur, ink, 1.4f, 0.26f, 44f);
        Paint.Poly(this, earR, body, CharacterMaterial.Fur, ink, 1.6f, 0.26f, 44f);
        var pink = Palette.Pink.Darkened(0.08f);
        Paint.Poly(this, [hc + new Vector2(-14f, -11f), hc + new Vector2(-13.6f + ear * 0.8f + twitch, -25.5f), hc + new Vector2(-5.5f, -15f)], pink, CharacterMaterial.Skin, 0f, 0f, 0.34f);
        Paint.Poly(this, [hc + new Vector2(14.2f, -10f), hc + new Vector2(14.8f + ear * 0.8f, -24.5f), hc + new Vector2(7f, -14.5f)], pink, CharacterMaterial.Skin, 0f, 0f, 0.34f);

        Paint.Fluff(this, hc, new Vector2(22f, 18.3f), body, 0.7f + 0.9f * _panic, 11, 5 + Id, ink, 0.3f, 48f, 0.35f);
        // Lighter muzzle and forehead stripes.
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[16], hc + new Vector2(5f, 9f), new Vector2(12.5f, 6.6f)), light with { A = 0.62f });
        for (int i = -1; i <= 1; i++)
            Paint.Limb(this, [hc + new Vector2(2f + i * 5.4f, -16.8f + 0.7f * i * i), hc + new Vector2(2f + i * 4.4f, -11.2f)], 3f, 1f, dark, CharacterMaterial.Fur, 0f);
        // Cheek tabby marks.
        Paint.Hatch(this, [hc + new Vector2(-20f, 2f), hc + new Vector2(-15f, 3.4f), hc + new Vector2(-19f, 7f), hc + new Vector2(-14.6f, 7.2f)], dark, 2.2f);

        DrawFuse(lit, defused);

        // --- Huge wide-set eyes ---
        var eL = hc + new Vector2(-4f, -2.5f);
        var eR = hc + new Vector2(12.5f, -2f);
        if (defused)
        {
            DrawArc(eL + new Vector2(0f, 2f), 5.8f, Mathf.Pi + 0.3f, Mathf.Tau - 0.3f, 8, Palette.Ink, 2.8f, true);
            DrawArc(eR + new Vector2(0f, 2f), 5.8f, Mathf.Pi + 0.3f, Mathf.Tau - 0.3f, 8, Palette.Ink, 2.8f, true);
            Paint.CatMouth(this, hc + new Vector2(4.5f, 7f), 6.5f, 3.6f, Palette.Ink, 2f);
            Toon.Glow(this, hc + new Vector2(-11f, 5f), 8f * _happy, Palette.Pink);
            Toon.Glow(this, hc + new Vector2(19f, 5f), 8f * _happy, Palette.Pink);
        }
        else
        {
            float blink = (_anim * 0.31f + Id * 0.37f) % 1f;
            float open = lit || blink < 0.95f ? 1f : MathF.Abs(blink - 0.975f) / 0.025f;
            DrawCatEye(eL, Mathf.Lerp(8.2f, 9.6f, _panic), open);
            DrawCatEye(eR, Mathf.Lerp(7.4f, 8.6f, _panic), open);
            float brow = 1f - _panic;
            if (brow > 0.05f)
            {
                var ic = Palette.Ink with { A = brow };
                DrawLine(eL + new Vector2(-7f, -6.5f), eL + new Vector2(5.5f, -3.5f), ic, 2.8f, true);
                DrawLine(eR + new Vector2(7f, -6f), eR + new Vector2(-5f, -3.2f), ic, 2.8f, true);
            }

            // The mouth opens into a scream as the fuse burns.
            var mo = hc + new Vector2(5f, 7.5f);
            if (_panic > 0.15f)
            {
                var gape = new Vector2(5f + 1.8f * _panic, (3.4f + 3.4f * urgency) * _panic + 1.2f);
                Paint.Oval(this, mo + new Vector2(0f, 2.5f), gape, Palette.Mouth.Darkened(0.2f), 1.8f);
                this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[10], mo + new Vector2(0f, 2.5f + gape.Y * 0.5f), new Vector2(gape.X * 0.55f, gape.Y * 0.36f)), Palette.Pink);
                this.SpanColoredPolygon([mo + new Vector2(-4f, 2.7f - gape.Y * 0.8f), mo + new Vector2(-1.4f, 2.5f - gape.Y * 0.95f), mo + new Vector2(-2.4f, 3.4f - gape.Y * 0.2f)], Palette.White);
                this.SpanColoredPolygon([mo + new Vector2(4f, 2.7f - gape.Y * 0.8f), mo + new Vector2(1.4f, 2.5f - gape.Y * 0.95f), mo + new Vector2(2.4f, 3.4f - gape.Y * 0.2f)], Palette.White);
            }
            else
            {
                Paint.CatMouth(this, mo + new Vector2(0f, -0.4f), 6.2f, 3.2f, Palette.Ink, 1.9f);
            }

            this.SpanColoredPolygon([mo + new Vector2(-3f, -4.2f), mo + new Vector2(3f, -4.2f), mo + new Vector2(0f, -0.8f)], Palette.Pink);
        }

        float tw = MathF.Sin(_wag * 1.7f) * (1f + _panic);
        Paint.Hatch(this,
        [
            hc + new Vector2(-10f, 4f), hc + new Vector2(-27f, 1f + tw), hc + new Vector2(-10f, 7f), hc + new Vector2(-26f, 9f - tw),
            hc + new Vector2(16f, 4f), hc + new Vector2(31f, 1.5f + tw), hc + new Vector2(16f, 7f), hc + new Vector2(30f, 9.5f - tw),
        ], Palette.Ink, 1.4f);
    }

    private void DrawCatEye(Vector2 center, float radius, float open)
    {
        if (open < 0.15f)
        {
            DrawLine(center + new Vector2(-5.5f, 0f), center + new Vector2(5.5f, 0f), Palette.Ink, 2.4f, true);
            return;
        }

        Paint.Oval(this, center, new Vector2(radius, radius * open), Palette.White.Lerp(Palette.CatEye, 0.35f), 1.8f);
        var look = _look.LimitLength(1f);
        float r = radius * Mathf.Lerp(0.36f, 0.17f, _panic);
        var pupil = center + look * new Vector2(radius * 0.36f, radius * 0.36f * open);
        DrawCircle(pupil, MathF.Min(r, radius * open * 0.8f), Palette.Ink);
        DrawCircle(pupil + new Vector2(-1.2f, -1.4f), radius * 0.13f, Palette.White);
    }

    /// <summary>Bomb cap, braided fuse and its blazing tip.</summary>
    private void DrawFuse(bool lit, bool defused)
    {
        var fuseBase = new Vector2(15f, -29f);
        var fuseTip = FuseTipLocal;
        float fuseLen = FuseLength;
        ReadOnlySpan<Vector2> cap = [fuseBase + new Vector2(-6.4f, 3.4f), fuseBase + new Vector2(-5.2f, -3.6f), fuseBase + new Vector2(5.2f, -3.6f), fuseBase + new Vector2(6.4f, 3.4f)];
        var curve = Toon.Quadratic(stackalloc Vector2[9],
            new(fuseBase.X, fuseBase.Y - 2f), new(fuseBase.X - 2f, fuseBase.Y - fuseLen * 0.5f), new(fuseTip.X, fuseTip.Y));
        Paint.Limb(this, curve, 4.2f, 3.6f, Palette.Fuse, CharacterMaterial.Wood, 1.6f);
        Span<Vector2> braid = stackalloc Vector2[12];
        for (int i = 0; i < 6; i++)
        {
            var d = (curve[i + 2] - curve[i + 1]).Normalized();
            braid[i * 2] = curve[i + 1] + d.Orthogonal() * 1.9f;
            braid[i * 2 + 1] = curve[i + 1] - d.Orthogonal() * 1.9f + d * 1.6f;
        }

        Paint.Hatch(this, braid, Palette.BatDark with { A = 0.8f }, 1f);
        Paint.Poly(this, cap, Palette.FuseCap.Lightened(0.12f), CharacterMaterial.Metal, 1.8f, 0f, 0.4f);

        if (lit)
        {
            float r = 10f + 4f * MathF.Sin(_anim * 42f);
            Toon.Glow(this, fuseTip, r * 3.0f, Palette.Spark with { A = 0.45f });
            Toon.Poly(this, Toon.Star(stackalloc Vector2[16], fuseTip, r + 9f, r * 0.30f, _anim * 10f), Palette.SparkHot, 1.6f);
            Toon.Poly(this, Toon.Star(stackalloc Vector2[12], fuseTip, r + 2.5f, r * 0.36f, -_anim * 15f), Palette.Spark, 0f);
            DrawCircle(fuseTip, r * 0.4f, Palette.ExplosionCore);
            DrawCircle(fuseTip, r * 0.22f, Palette.White);
        }
        else if (defused)
        {
            DrawLine(fuseTip + new Vector2(-3f, -1f), fuseTip + new Vector2(3f, 1f), Palette.Ink, 1.6f);
        }
    }

    // Seven-segment masks for 0-9, bit 0 = a (top) … bit 6 = g (middle).
    private static readonly byte[] SegmentMasks = [0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F];
    private static readonly Color LedOn = new("ff2a1a");
    private static readonly Color LedOff = new(0.32f, 0.05f, 0.04f);
    private static readonly Color TimerCase = new("161616");
    private static readonly Color TimerScreen = new("2a0a08");

    private const float SegW = 11f, SegH = 20f, SegT = 2.8f;

    /// <summary>
    /// Bomb-timer countdown above the cat (PT-02): black case with a red seven-segment readout "0:03",
    /// unlit segments ghosted, colon blinking; the digits flash during the last second.
    /// </summary>
    private void DrawCountdown(int seconds, float urgency)
    {
        var center = new Vector2(0f, -114f);
        const float gap = 3f, colonW = 5f;
        float digitsW = SegW * 3f + colonW + gap * 3f;
        var screen = new Rect2(center - new Vector2(digitsW / 2f + 4f, SegH / 2f + 4f), new Vector2(digitsW + 8f, SegH + 8f));

        // Case, screen, two little screws.
        Toon.Rect(this, screen.Grow(4f), TimerCase, 2.6f);
        DrawRect(screen, TimerScreen);
        DrawCircle(new Vector2(screen.Position.X - 1.5f, center.Y), 1.4f, Palette.Metal);
        DrawCircle(new Vector2(screen.End.X + 1.5f, center.Y), 1.4f, Palette.Metal);

        bool flashOff = seconds <= 1 && MathF.Sin(_time * (18f + 20f * urgency)) < -0.3f;
        var on = flashOff ? LedOff : LedOn;
        float x = screen.Position.X + 4f;
        float top = center.Y - SegH / 2f;

        DrawDigit(new Vector2(x, top), 0, on);
        x += SegW + gap;
        bool colonOn = MathF.Sin(_time * MathF.Tau * 2f) > 0f;
        var colon = colonOn ? on : LedOff;
        DrawRect(new Rect2(x + 1f, top + SegH * 0.28f - 1.5f, 3f, 3f), colon);
        DrawRect(new Rect2(x + 1f, top + SegH * 0.72f - 1.5f, 3f, 3f), colon);
        x += colonW + gap;
        DrawDigit(new Vector2(x, top), Math.Min(seconds / 10, 9), on);
        x += SegW + gap;
        DrawDigit(new Vector2(x, top), seconds % 10, on);

        // Glow on the readout so it pops against dark backgrounds.
        if (!flashOff) DrawRect(screen, LedOn with { A = 0.08f + 0.10f * urgency });
    }

    private void DrawDigit(Vector2 o, int digit, Color on)
    {
        int mask = SegmentMasks[digit];
        float hh = SegH / 2f, len = hh - SegT * 1.3f;
        Seg(0, new Rect2(o.X + SegT, o.Y, SegW - 2f * SegT, SegT));
        Seg(1, new Rect2(o.X + SegW - SegT, o.Y + SegT * 0.8f, SegT, len));
        Seg(2, new Rect2(o.X + SegW - SegT, o.Y + hh + SegT * 0.5f, SegT, len));
        Seg(3, new Rect2(o.X + SegT, o.Y + SegH - SegT, SegW - 2f * SegT, SegT));
        Seg(4, new Rect2(o.X, o.Y + hh + SegT * 0.5f, SegT, len));
        Seg(5, new Rect2(o.X, o.Y + SegT * 0.8f, SegT, len));
        Seg(6, new Rect2(o.X + SegT, o.Y + hh - SegT / 2f, SegW - 2f * SegT, SegT));

        void Seg(int bit, Rect2 r) => DrawRect(r, (mask & (1 << bit)) != 0 ? on : LedOff);
    }

    private void DrawCatLeg(Vector2 hip, float phase, Color fill, float ink)
    {
        // Stride: forward in the air, back on the ground. Fades into a standing pose, or tucked while flying.
        float amp = _stride * Mathf.Lerp(7f, 11f, _panic);
        var foot = hip + new Vector2(MathF.Sin(phase) * amp, 16.5f + _hop * 0.55f - MathF.Max(0f, MathF.Cos(phase)) * _stride * Mathf.Lerp(4f, 7f, _panic));
        if (Model.State == BombCatState.Batted) foot = hip + new Vector2(-8f + 2f * MathF.Sin(_anim * 30f + phase), 10f);
        var knee = hip.Lerp(foot, 0.5f) + new Vector2(hip.X < 0f ? -2.4f : 1.8f, 0f);
        Paint.Limb(this, hip, knee, foot, 8.4f, 5.8f, fill, CharacterMaterial.Fur, ink * 0.9f, 0.26f, 44f);
        ReadOnlySpan<Vector2> paw = [foot + new Vector2(-3.4f, -1.6f), foot + new Vector2(2f, -3.2f), foot + new Vector2(7f, -0.6f), foot + new Vector2(6.6f, 2.8f), foot + new Vector2(-2.8f, 3f)];
        Paint.Smooth(this, paw, fill.Lightened(0.1f), CharacterMaterial.Fur, 1.7f, 0f, 0.3f, 44f);
        Paint.Hatch(this, [foot + new Vector2(2.6f, 0.4f), foot + new Vector2(2.4f, 2.6f), foot + new Vector2(4.8f, 0.6f), foot + new Vector2(4.8f, 2.6f)], Palette.Ink with { A = 0.7f }, 1f);
    }
}
