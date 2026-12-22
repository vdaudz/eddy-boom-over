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
public partial class BombCatNode : CharacterBody2D
{
    /// <summary>Local-space area covered by the drawing, for off-screen culling (PF-05). Body, tail, fuse sparks.</summary>
    private GroundProbe _ground = null!;

    public static readonly Rect2 CullBounds = new Rect2(-140f, -180f, 280f, 220f);

    private const float Gravity = 2200f;
    private float _time;
    private float _spin;
    private float _happy;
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
            case BombCatState.Hexed:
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

    /// <summary>Vertical hop of the body above the feet (animation only).</summary>
    private float Hop => Model.State switch
    {
        BombCatState.FuseLit => MathF.Abs(MathF.Sin(_time * 14f)) * 9f,
        BombCatState.Defused or BombCatState.Batted => 0f,
        _ => MathF.Abs(MathF.Sin(_time * 6f)) * 3f,
    };

    private float FuseLength => Lit ? 6f + 26f * Model.FuseRatio : (Model.State == BombCatState.Defused ? 7f : 32f);

    /// <summary>Fuse tip in body space (origin = body center, facing right) perched atop the cat's head.</summary>
    private Vector2 FuseTipLocal => new Vector2(15f, -31f) + new Vector2(FuseLength * 0.16f, -FuseLength * 0.85f);

    private Vector2 BodyCenter => new(0f, -28f - Hop);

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
    public override void _Process(double delta) => OnScreen.RedrawIfVisible(this, CullBounds);

    public override void _Draw()
    {
        var m = Model;
        int dir = Dir;
        bool lit = Lit;
        bool defused = m.State == BombCatState.Defused;
        bool batted = m.State == BombCatState.Batted;
        float urgency = Urgency;
        float flash = lit && MathF.Sin(_time * (10f + 30f * urgency)) > 0.2f ? 0.25f + 0.5f * urgency : 0f;
        var body = Palette.CatLavender.Lerp(Palette.TntRed, flash);
        var dark = Palette.CatLavenderDark.Lerp(Palette.TntRed.Darkened(0.32f), flash);
        var light = Palette.CatLavenderLight.Lerp(Palette.Explosion, flash);
        float swell = 1f + 0.10f * urgency;
        float inkW = 2.2f;

        if (_groundBelow is { } gd && gd < 300f)
        {
            float h = Mathf.Clamp((gd + Hop) / 300f, 0f, 1f);
            Toon.GroundShadow(this, new Vector2(0f, MathF.Max(0f, gd) + 2f), 42f * (1f - 0.5f * h), 0.36f * (1f - 0.7f * h));
        }

        float bounce = defused ? 0.02f * MathF.Sin(_time * 8f) : lit ? 0.07f * MathF.Sin(_time * 28f) : 0.04f * MathF.Sin(_time * 10f);
        if (batted) bounce = 0f;
        var jitter = new Vector2(MathF.Sin(_time * 91f), MathF.Cos(_time * 77f)) * 2.2f * urgency * urgency;
        DrawSetTransform(BodyCenter + jitter + new Vector2(0f, 26f * bounce), batted ? _spin : 0f, new Vector2(dir * swell * (1f + bounce), swell * (1f - bounce)));

        float trotSpeed = lit ? 24f : 11f;
        float ph = _time * trotSpeed;

        // --- Curved S-shaped expressive cat tail ---
        float wag = MathF.Sin(_time * (lit ? 18f : 5f)) * (lit ? 7f : 9f);
        var tail = Toon.Cubic(stackalloc Vector2[11],
            new(-24f, 4f),
            new(-42f, 2f),
            new(-38f + wag, -20f),
            new(-48f + wag * 1.2f, -26f - (lit ? 6f : 0f)));
        Toon.TaperedStroke(this, tail, 8.2f, 3.6f, body, light, dark, inkW * 0.9f);
        DrawLine(tail[3] + new Vector2(-3f, 0f), tail[3] + new Vector2(3f, 0f), dark, 2.2f, true);
        DrawLine(tail[6] + new Vector2(-2.5f, 0f), tail[6] + new Vector2(2.5f, 0f), dark, 2.0f, true);

        // --- Back pair of legs (drawn behind body) ---
        DrawCatLeg(new Vector2(-18f, 10f), ph + MathF.PI, dark, defused, batted, lit, inkW);
        DrawCatLeg(new Vector2(6f, 10f), ph, dark, defused, batted, lit, inkW);

        // --- Arched quadruped feline body ---
        // Back curve (9 points) + belly curve without its shared first point (6) + rump point.
        Span<Vector2> torso = stackalloc Vector2[16];
        Span<Vector2> belly = stackalloc Vector2[7];
        Toon.Quadratic(torso[..9], new(-26f, 8f), new(-8f, -15f), new(14f, -3f));
        Toon.Quadratic(belly, new(14f, -3f), new(12f, 15f), new(-6f, 16f));
        belly[1..].CopyTo(torso[9..15]);
        torso[15] = new(-22f, 14f);
        this.SpanColoredPolygon(torso, body);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[12],new Vector2(-6f, 11f), new Vector2(12f, 5.2f)), light with { A = 0.72f });
        // Cute tabby back stripes.
        DrawLine(new Vector2(-16f, -5f), new Vector2(-14f, 1f), dark, 3f, true);
        DrawLine(new Vector2(-9f, -6f), new Vector2(-8f, 1f), dark, 3f, true);
        DrawLine(new Vector2(-2f, -5f), new Vector2(-2f, 1f), dark, 2.8f, true);
        Toon.Closed(this, torso, Palette.Ink, inkW);

        // --- Front pair of legs (animated trot / panic run / tucked when batted) ---
        DrawCatLeg(new Vector2(-12f, 11f), ph, body, defused, batted, lit, inkW);
        DrawCatLeg(new Vector2(10f, 11f), ph + MathF.PI, body, defused, batted, lit, inkW);

        // --- Expressive big head perched forward-up ---
        var hc = new Vector2(16f, -12f);
        float earTilt = lit ? -5f : 0f;
        ReadOnlySpan<Vector2> earL = [hc + new Vector2(-16f, -9f), hc + new Vector2(-15f + earTilt, -32f), hc + new Vector2(-2f, -17f)];
        ReadOnlySpan<Vector2> earR = [hc + new Vector2(16f, -8f), hc + new Vector2(17f + earTilt, -31f), hc + new Vector2(3f, -16f)];
        Toon.Poly(this, earL, body, inkW);
        Toon.Poly(this, earR, body, inkW);
        this.SpanColoredPolygon([hc + new Vector2(-12.5f, -12f), hc + new Vector2(-12.5f + earTilt * 0.8f, -25f), hc + new Vector2(-5f, -16f)], Palette.Pink.Darkened(0.08f));
        this.SpanColoredPolygon([hc + new Vector2(12.5f, -11f), hc + new Vector2(13f + earTilt * 0.8f, -24f), hc + new Vector2(6f, -15.5f)], Palette.Pink.Darkened(0.08f));

        Toon.ShadedEllipse(this, hc, new Vector2(22f, 18.5f), body, inkW, 0f, -1f, 0.16f);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[10],hc + new Vector2(2f, -11f), new Vector2(9f, 4.2f)), light with { A = 0.55f });
        DrawLine(hc + new Vector2(-3f, -16.5f), hc + new Vector2(-2f, -11f), dark, 2.2f, true);
        DrawLine(hc + new Vector2(2f, -17f), hc + new Vector2(2f, -11f), dark, 2.2f, true);
        DrawLine(hc + new Vector2(7f, -16f), hc + new Vector2(6f, -11f), dark, 2.2f, true);

        // --- Bomb fuse socket + braided curve + blazing golden star spark ---
        var fuseBase = new Vector2(15f, -29f);
        var fuseTip = FuseTipLocal;
        float fuseLen = FuseLength;
        Toon.Rect(this, new Rect2(fuseBase + new Vector2(-5.5f, -3.5f), new Vector2(11f, 6.5f)), Palette.FuseCap, 1.8f);
        var fuseCurve = Toon.Quadratic(stackalloc Vector2[9],
            new(fuseBase.X, fuseBase.Y - 2f),
            new(fuseBase.X - 2f, fuseBase.Y - fuseLen * 0.5f),
            new(fuseTip.X, fuseTip.Y));
        Toon.Polyline(this, fuseCurve, 3.8f, Palette.Fuse, 1.6f);

        if (lit)
        {
            float r = 10f + 4f * MathF.Sin(_time * 42f);
            Toon.Glow(this, fuseTip, r * 3.0f, Palette.Spark with { A = 0.45f });
            Toon.Poly(this, Toon.Star(stackalloc Vector2[16],fuseTip, r + 9f, r * 0.30f, _time * 10f), Palette.SparkHot, 1.6f);
            Toon.Poly(this, Toon.Star(stackalloc Vector2[12],fuseTip, r + 2.5f, r * 0.36f, -_time * 15f), Palette.Spark, 0f);
            DrawCircle(fuseTip, r * 0.4f, Palette.ExplosionCore);
            DrawCircle(fuseTip, r * 0.22f, Palette.White);
        }
        else if (defused)
        {
            DrawLine(fuseTip + new Vector2(-3f, -1f), fuseTip + new Vector2(3f, 1f), Palette.Ink, 1.6f);
        }

        // --- Huge wide-set terrified eyes (iconic target look!) ---
        var look = (new Vector2(LookTarget.X, LookTarget.Y - 50f) - GlobalPosition).Normalized() * new Vector2(dir, 1f);
        var eL = hc + new Vector2(-4f, -2.5f);
        var eR = hc + new Vector2(12.5f, -2f);
        if (defused)
        {
            DrawArc(eL + new Vector2(0f, 2f), 5.8f, Mathf.Pi + 0.3f, Mathf.Tau - 0.3f, 8, Palette.Ink, 2.8f, true);
            DrawArc(eR + new Vector2(0f, 2f), 5.8f, Mathf.Pi + 0.3f, Mathf.Tau - 0.3f, 8, Palette.Ink, 2.8f, true);
            DrawArc(hc + new Vector2(4f, 6f), 5.5f, 0.3f, Mathf.Pi - 0.3f, 8, Palette.Ink, 2.2f, true);
            DrawCircle(hc + new Vector2(-10f, 5f), 4f * _happy, Palette.Pink with { A = 0.7f });
            DrawCircle(hc + new Vector2(18f, 5f), 4f * _happy, Palette.Pink with { A = 0.7f });
        }
        else
        {
            bool blink = !lit && (_time * 0.31f + Id * 0.37f) % 1f > 0.955f;
            if (blink)
            {
                DrawLine(eL + new Vector2(-5.5f, 0f), eL + new Vector2(5.5f, 0f), Palette.Ink, 2.4f, true);
                DrawLine(eR + new Vector2(-5.5f, 0f), eR + new Vector2(5.5f, 0f), Palette.Ink, 2.4f, true);
            }
            else
            {
                float eyeL = lit ? 9.4f : 8.2f;
                float eyeR = lit ? 8.4f : 7.4f;
                float pScale = lit ? 0.17f : 0.32f;
                Toon.Circle(this, eL, eyeL, Palette.White, 1.8f);
                DrawCircle(eL + look.LimitLength(1f) * eyeL * 0.34f, eyeL * pScale, Palette.Ink);
                DrawCircle(eL + look.LimitLength(1f) * eyeL * 0.28f + new Vector2(-1.2f, -1.4f), eyeL * 0.14f, Palette.White);
                Toon.Circle(this, eR, eyeR, Palette.White, 1.8f);
                DrawCircle(eR + look.LimitLength(1f) * eyeR * 0.34f, eyeR * pScale, Palette.Ink);
                DrawCircle(eR + look.LimitLength(1f) * eyeR * 0.28f + new Vector2(-1.0f, -1.2f), eyeR * 0.14f, Palette.White);
                if (!lit)
                {
                    DrawLine(eL + new Vector2(-7f, -6.5f), eL + new Vector2(5.5f, -3.5f), Palette.Ink, 2.8f, true);
                    DrawLine(eR + new Vector2(7f, -6f), eR + new Vector2(-5f, -3.2f), Palette.Ink, 2.8f, true);
                }
            }

            var mo = hc + new Vector2(5f, 7.5f);
            this.SpanColoredPolygon([mo + new Vector2(-2.6f, -4f), mo + new Vector2(2.6f, -4f), mo + new Vector2(0f, -1f)], Palette.Pink);
            if (lit)
            {
                Toon.Ellipse(this, mo + new Vector2(0f, 2.5f), new Vector2(6.5f, 5f + 3f * urgency), Palette.Mouth, 1.8f);
                this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[8],mo + new Vector2(0f, 5f + urgency), new Vector2(3.5f, 1.8f)), Palette.Pink);
            }
            else
            {
                this.SpanPolyline([mo + new Vector2(-6f, 0f), mo + new Vector2(-2f, 2.5f), mo + new Vector2(0f, 0f), mo + new Vector2(2f, 2.5f), mo + new Vector2(6f, 0f)], Palette.Ink, 1.9f, true);
            }

            float tw = MathF.Sin(_time * (lit ? 30f : 4f)) * (lit ? 2f : 1f);
            DrawLine(hc + new Vector2(-10f, 4f), hc + new Vector2(-26f, 1f + tw), Palette.Ink, 1.4f, true);
            DrawLine(hc + new Vector2(-10f, 7f), hc + new Vector2(-25f, 10f - tw), Palette.Ink, 1.4f, true);
            DrawLine(hc + new Vector2(14f, 4f), hc + new Vector2(30f, 1.5f + tw), Palette.Ink, 1.4f, true);
            DrawLine(hc + new Vector2(14f, 7f), hc + new Vector2(29f, 9.5f - tw), Palette.Ink, 1.4f, true);
        }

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

    private void DrawCatLeg(Vector2 hip, float phase, Color fill, bool defused, bool batted, bool lit, float inkW)
    {
        Vector2 foot;
        if (defused) foot = hip + new Vector2(0f, 16f);
        else if (batted) foot = hip + new Vector2(-8f, 10f);
        else
        {
            float swing = MathF.Sin(phase) * (lit ? 11f : 7f);
            float lift = MathF.Max(0f, MathF.Cos(phase)) * (lit ? 7f : 4f);
            foot = hip + new Vector2(swing, 17f - lift);
        }

        Toon.TaperedStroke(this, [hip, hip.Lerp(foot, 0.5f) + new Vector2(2f, 0f), foot], 7.4f, 5.2f, fill, null, null, inkW * 0.85f);
        Toon.Ellipse(this, foot + new Vector2(2f, 0f), new Vector2(4.8f, 3.2f), fill.Darkened(0.14f), 1.6f);
    }
}
