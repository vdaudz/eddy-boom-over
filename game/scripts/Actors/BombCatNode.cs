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
    // Animation state, advanced once per rendered frame (CP-11). Clocks are accumulated, so a change of pace never skips a step.
    private float _anim, _phase, _wag;
    private float _panic;       // 0 calm, 1 fuse lit
    private float _stride;      // 0 standing, 1 walking
    private float _rest;        // 0, 1 sitting happy once defused
    private float _scare;       // 0, 1 arched on tiptoe when the fuse catches
    private float _fly;
    private float _sinceLit = 10f, _leap;
    private BombCatState _shown;
    private int _side;
    private CatPose _pose = CatGait.Stand(0f);
    private Transform2D _body = Transform2D.Identity;
    private Vector2 _look = Vector2.Right;
    private readonly TurnAround _turn = new();
    private readonly SquashStretch _flesh = new(3.6f, 0.26f);
    // Loose ends: tail, then ears, whiskers and fuse, each with its own delay.
    private readonly FollowThrough _tail = new(2.4f, 0.3f, 0.035f, 9f), _ears = new(4.2f, 0.28f, 0.02f, 6f), _fuse = new(3f, 0.22f, 0.028f, 9f);
    private Elastic _tummy = new(3.2f, 0.2f, -23f); // the belly bounces after the back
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

    private Vector2 BodyCenter => new(0f, -28f - _leap);

    /// <summary>Head space, inside the node.</summary>
    private Transform2D HeadSpace => _body * new Transform2D(_pose.HeadTilt, new Vector2(_pose.Head.X, _pose.Head.Y));

    /// <summary>Fuse tip in head space: it whips behind the head.</summary>
    private Vector2 FuseTipLocal => new Vector2(-1f, -20f) + new Vector2(FuseLength * 0.16f + _fuse.Offset.X, -FuseLength * 0.82f + _fuse.Offset.Y * 0.4f);

    private void EmitFx(float dt)
    {
        var fx = FxSystem.Current;
        if (fx is null || !Visible) return;
        var m = Model;
        _groundBelow = m.State == BombCatState.Batted ? null : _ground.Distance() - 20f;
        _fxClock += dt;

        if (Lit)
        {
            var world = GlobalPosition + HeadSpace * FuseTipLocal;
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
        _sinceLit += dt;
        if (Model.State != _shown)
        {
            // Every change of mood is a take: the whole body recoils before it reacts.
            if (Model.State == BombCatState.FuseLit) { _sinceLit = 0f; _flesh.Kick(-7f); _ears.Kick(new NVec(0f, 160f)); }
            else if (defused) _flesh.Kick(-6f);
            else if (batted) _flesh.Kick(6f);
            _shown = Model.State;
        }

        if (_side != Dir)
        {
            if (_side != 0) _flesh.Kick(-2.2f);
            _side = Dir;
        }

        bool startled = Lit && !batted && _sinceLit is > 0.06f and < 0.34f;
        _scare = Damp.To(_scare, startled ? 1f : 0f, startled ? 34f : 16f, dt);
        _leap = _scare * 15f * MathF.Sin(MathF.PI * Math.Clamp((_sinceLit - 0.06f) / 0.34f, 0f, 1f));
        _panic = Damp.To(_panic, Lit ? 1f : 0f, 12f, dt);
        _rest = Damp.To(_rest, defused ? 1f : 0f, 11f, dt);
        _fly = Damp.To(_fly, batted ? 1f : 0f, 26f, dt);
        _stride = Damp.To(_stride, batted ? 0f : Damp.Step(5f, 70f, MathF.Abs(Velocity.X)), 14f, dt);
        // The paws follow the ground: no sliding.
        _phase += dt * MathF.Tau * MathF.Max(MathF.Abs(Velocity.X), 60f * _panic) / CatGait.StrideLength(_panic);
        _wag += dt * Mathf.Lerp(4f, 12.5f, _panic);

        var pose = CatPose.Lerp(CatGait.Stand(_anim), CatGait.Move(_phase, _panic), _stride);
        pose = CatPose.Lerp(pose, CatGait.Scared(_anim), _scare);
        pose = CatPose.Lerp(pose, CatGait.Sit(_anim), _rest);
        _pose = CatPose.Lerp(pose, CatGait.Fly(_anim), _fly);

        _tummy.Update(dt, (_pose.Rump.Y + _pose.Chest.Y) * 0.5f);
        float urgency = Urgency;
        float breath = 0.02f * MathF.Sin(_anim * 3.2f) + 0.035f * _stride * MathF.Sin(_phase * (1f + (1f - _panic)) - 0.5f);
        _flesh.Update(dt, 1f + breath + 0.2f * _scare + 0.05f * urgency * MathF.Sin(_anim * (16f + 22f * urgency)));
        if (batted) _spin += dt * 14f * Model.Direction;
        _turn.Update(dt, Dir, instant: batted);
        var drag = new NVec(Velocity.X * Dir, Velocity.Y * 0.4f);
        _tail.Update(dt, drag);
        _ears.Update(dt, drag);
        _fuse.Update(dt, drag);
        var look = (new Vector2(LookTarget.X, LookTarget.Y - 50f) - GlobalPosition).Normalized() * new Vector2(Dir, 1f);
        _look = _look.Lerp(look, 1f - MathF.Exp(-14f * dt));

        // The bomb swells as it is about to blow. Squash and stretch happen around the paws, or around the belly in the air.
        float swell = 1f + 0.12f * urgency;
        var jitter = new Vector2(MathF.Sin(_anim * 91f), 0f) * 1.8f * urgency * urgency;
        var scale = new Vector2(_turn.ScaleX * _flesh.Width, _flesh.Height) * swell;
        _body = batted
            ? new Transform2D(_spin, scale, 0f, BodyCenter) * new Transform2D(0f, new Vector2(0f, 28f))
            : new Transform2D(0f, scale, 0f, jitter + new Vector2(0f, -_leap));
    }

    public override void _Draw()
    {
        var m = Model;
        bool lit = Lit, batted = m.State == BombCatState.Batted;
        float urgency = Urgency;
        // Warning glow: a soft pulse getting faster and stronger, instead of an on / off blink.
        float pulse = 0.5f + 0.5f * MathF.Sin(_time * (10f + 30f * urgency));
        float flash = lit ? pulse * pulse * (0.25f + 0.5f * urgency) : 0f;
        var body = Palette.CatLavender.Lerp(Palette.TntRed, flash);
        var dark = Palette.CatLavenderDark.Lerp(Palette.TntRed.Darkened(0.32f), flash);
        var light = Palette.CatLavenderLight.Lerp(Palette.Explosion, flash);

        if (_groundBelow is { } gd && gd < 300f)
        {
            float h = Mathf.Clamp((gd + _leap) / 300f, 0f, 1f);
            Toon.GroundShadow(this, new Vector2(0f, MathF.Max(0f, gd) + 2f), 42f * _flesh.Width * (1f - 0.5f * h), 0.36f * (1f - 0.7f * h));
        }

        // One silhouette, then the flesh over it (CP-24).
        Paint.BeginInk();
        DrawCat(body, dark, light, lit, urgency);
        Paint.BeginFill(this, BodyCenter + new Vector2(0f, -4f), 42f);
        DrawCat(body, dark, light, lit, urgency);
        Paint.End();

        if (lit) DrawSpark(HeadSpace * FuseTipLocal);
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

    private static Vector2 V(NVec v) => new(v.X, v.Y);

    private const float InkWidth = 2.3f;

    private void DrawCat(Color body, Color dark, Color light, bool lit, float urgency)
    {
        var p = _pose;
        Vector2 rump = V(p.Rump), chest = V(p.Chest), head = V(p.Head);
        var far = body.Lerp(dark, 0.55f);
        Paint.Place(this, _body);

        DrawTail(rump + new Vector2(-8.5f, -1.5f), body, dark);
        DrawLeg(rump + new Vector2(5f, 1f), V(p.FarHind), hind: true, far, melt: 0f);
        DrawLeg(chest + new Vector2(4f, 1f), V(p.FarFront), hind: false, far, melt: 0f);

        // Rump, back, chest and neck: a single chubby flesh, bent by the spine and running into the head. The tummy sags and bounces.
        float sag = Math.Clamp(_tummy.Value - (rump.Y + chest.Y) * 0.5f, -4f, 4f);
        var back = (rump + chest) * 0.5f + new Vector2(0f, -p.Arch - 1.3f + 0.7f * sag);
        ReadOnlySpan<Vector2> spine = [rump + new Vector2(-6.8f, -0.3f), rump + new Vector2(0f, -2.4f), back, chest + new Vector2(0f, -1.7f), chest.Lerp(head, 0.6f)];
        ReadOnlySpan<float> flesh = [11.7f, 16.3f, 17.3f + 0.4f * sag, 15.9f, 14.3f];
        Paint.Tube(this, spine, flesh, body, CharacterMaterial.Fur, InkWidth, 0.3f, 52f);
        Paint.Patch(this, Toon.EllipsePoints(stackalloc Vector2[18], back + new Vector2(1f, 10.6f + 0.5f * sag), new Vector2(13.5f, 5f)), light with { A = 0.5f });
        for (int i = 0; i < 3; i++)
        {
            // Tabby stripes hugging the back.
            var at = i == 0 ? rump + new Vector2(-1f, 0f) : i == 1 ? back : chest.Lerp(back, 0.35f);
            Paint.Limb(this, [at + new Vector2(0.6f, -17f), at + new Vector2(-1.2f, -10.5f), at + new Vector2(0.4f, -4.4f)], 4.7f, 1f, dark, CharacterMaterial.Fur, 0f);
        }

        DrawLeg(rump + new Vector2(0f, 2f), V(p.NearHind), hind: true, body, melt: 0.42f);
        DrawLeg(chest + new Vector2(0f, 2f), V(p.NearFront), hind: false, body, melt: 0.42f);

        DrawHead(body, dark, light, lit, urgency);
    }

    private void DrawTail(Vector2 root, Color body, Color dark)
    {
        // The rump leads, each section answers a little later: an S that never stops flowing.
        ReadOnlySpan<float> prowl = [0.25f, 0.8f, 1.45f, 1.05f], gallop = [0.05f, 0.2f, 0.4f, 0.55f], scared = [1.2f, 1.5f, 1.55f, 1.4f], sit = [0.05f, 0.45f, 1.25f, 2.1f];
        Span<Vector2> joints = stackalloc Vector2[5];
        joints[0] = root;
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(prowl[i], gallop[i], _panic), scared[i], _scare), sit[i], _rest);
            float wave = MathF.Sin(_wag - i * 0.85f) * (0.1f + 0.1f * i) * (1f + 0.5f * _panic) * (1f - 0.8f * _scare);
            joints[i + 1] = joints[i] + Vector2.FromAngle(Mathf.Pi + a + wave) * 10.5f;
            joints[i + 1] += V(_tail.Offset) * ((i + 1) * 0.12f);
        }

        float puff = 1f + 0.6f * _scare + 0.25f * _panic;
        ReadOnlySpan<float> r = [5.7f, 5.2f, 5.1f * puff, 5f * puff, 3.7f * puff];
        Paint.Tube(this, joints, r, body, CharacterMaterial.Fur, InkWidth, 0.28f, 52f);
        for (int i = 2; i < 4; i++)
        {
            var n = (joints[i + 1] - joints[i]).Normalized().Orthogonal() * (r[i] - 1.4f);
            Paint.Limb(this, [joints[i] - n, joints[i] + n], 3f, 2f, dark, CharacterMaterial.Fur, 0f);
        }
    }

    /// <summary>Thigh, shin and paw in one stroke, growing out of the body.</summary>
    private void DrawLeg(Vector2 hip, Vector2 foot, bool hind, Color fill, float melt)
    {
        var paw = foot + new Vector2(4f, -4.1f);
        var ankle = foot + new Vector2(hind ? -3.4f : -1f, hind ? -6.6f : -5.2f);
        var knee = hip.Lerp(ankle, 0.52f) + new Vector2(hind ? 4.4f : -2f, 0f);
        Paint.Tube(this, [hip, knee, ankle, paw], hind ? [10.7f, 7.3f, 4.7f, 4.5f] : [8.9f, 6.1f, 4.7f, 4.7f], fill, CharacterMaterial.Fur, InkWidth, 0.26f, 52f, melt: melt);
        Paint.Hatch(this, [paw + new Vector2(1.2f, 0.2f), paw + new Vector2(1f, 3f), paw + new Vector2(3.2f, 0.2f), paw + new Vector2(3f, 2.6f)], Paint.Seam(fill), 1.1f);
    }

    private void DrawHead(Color body, Color dark, Color light, bool lit, float urgency)
    {
        Paint.Place(this, HeadSpace);
        DrawFuse(lit);

        // Round skull with chubby cheeks; the ears grow out of it.
        float puff = 1.6f * _panic + 2.4f * _scare;
        Paint.Smooth(this,
        [
            new(0f, -17.5f), new(11.3f, -15.7f), new(19f, -9.2f), new(21.6f, -1f), new(25.4f + puff, 5.8f), new(22.6f + puff, 12.6f), new(13.8f, 15.8f),
            new(3f, 17.8f), new(-8.5f, 16.5f), new(-21.8f - puff, 12.8f), new(-25f - puff, 5.4f), new(-21.4f, -1.8f), new(-18.6f, -10f), new(-10.3f, -15.9f),
        ], body, CharacterMaterial.Fur, InkWidth, 0f, 0.3f, 52f);

        var lag = V(_ears.Offset);
        float flat = 7f * _panic * (1f - _scare) + 1.6f * MathF.Sin(_phase * 2f - 3f) * _stride * (1f - _panic);
        float twitch = !lit && (_anim * 0.43f + Id * 0.21f) % 1f > 0.93f ? 3f * MathF.Sin(_anim * 60f) : 0f;
        DrawEar(-1f, new Vector2(-15f - flat + twitch, -33f + flat * 0.7f) + lag, body);
        DrawEar(1f, new Vector2(16.4f - flat * 0.8f, -32f + flat * 0.7f) + lag * 0.8f, body);

        Paint.Patch(this, Toon.EllipsePoints(stackalloc Vector2[18], new Vector2(5f, 9.2f), new Vector2(12.5f, 6.4f)), light with { A = 0.7f });
        for (int i = -1; i <= 1; i++)
            Paint.Limb(this, [new(1.6f + i * 5.4f, -16.4f + 0.7f * i * i), new(1.6f + i * 4.4f, -11f)], 3.2f, 1f, dark, CharacterMaterial.Fur, 0f);

        // --- Eyes: a sly lid on the prowl, saucers in panic, a smile once saved ---
        float cycle = (_anim * 0.31f + Id * 0.37f) % 1f;
        float blink = !lit && cycle > 0.95f ? 1f - MathF.Abs(cycle - 0.975f) / 0.025f : 0f;
        float lid = MathF.Max(Mathf.Lerp(0.34f, 0f, MathF.Max(_panic, _scare)), MathF.Max(blink, _rest));
        float wide = 1f + 0.14f * _panic + 0.14f * _scare, pupil = Mathf.Lerp(0.42f, 0.2f, _panic);
        var white = Palette.White.Lerp(Palette.CatEye, 0.35f);
        CartoonEye.Draw(this, new Vector2(-4f, -2.6f), new Vector2(8.2f, 8.8f) * wide, new Gaze(_look, lid, 0.34f * (1f - _panic), pupil, Happy: _rest > 0.5f), white, body.Darkened(0.06f), CharacterMaterial.Fur, 1.9f);
        CartoonEye.Draw(this, new Vector2(12.4f, -2.2f), new Vector2(7.4f, 8.2f) * wide, new Gaze(_look, lid, -0.34f * (1f - _panic), pupil, Happy: _rest > 0.5f), white, body.Darkened(0.06f), CharacterMaterial.Fur, 1.9f);
        DrawMouth(urgency);

        if (_rest > 0.3f && !Paint.Inking)
        {
            Toon.Glow(this, new Vector2(-12f, 6f), 9f * _rest, Palette.Pink);
            Toon.Glow(this, new Vector2(19f, 6f), 9f * _rest, Palette.Pink);
        }

        float tw = MathF.Sin(_wag * 1.7f) * (0.6f + _panic) + lag.Y * 0.5f;
        Paint.Hatch(this, [new(-12f, 6f), new(-29f, 4f + tw), new(-12f, 8.6f), new(-28f, 11f - tw), new(17f, 6f), new(33f, 4f + tw), new(17f, 8.6f), new(32f, 11f - tw)], Palette.Ink with { A = 0.8f }, 1.2f);
    }

    private void DrawEar(float side, Vector2 tip, Color fill)
    {
        Vector2 outer = new(side * 18.2f + (side > 0f ? 0.6f : 0f), -6f), inner = new(side * 2.4f, -14.6f);
        var root = (outer + inner) * 0.5f;
        Paint.Smooth(this, [outer, outer.Lerp(tip, 0.55f) + new Vector2(side * 1.8f, 0f), tip, inner.Lerp(tip, 0.5f) + new Vector2(-side * 1.4f, 0f), inner, root + new Vector2(-side * 1.6f, 4f)],
            fill, CharacterMaterial.Fur, InkWidth, 1.5f, 0.2f, 52f, seam: false);
        Paint.Patch(this, [outer.Lerp(root, 0.36f) + new Vector2(0f, -3f), root.Lerp(tip, 0.72f) + new Vector2(side * 0.6f, 0f), inner.Lerp(root, 0.4f) + new Vector2(0f, -3f)], Palette.Pink.Darkened(0.06f));
    }

    private void DrawMouth(float urgency)
    {
        if (Paint.Inking) return;
        var mo = new Vector2(5f, 6.4f);
        Paint.Patch(this, Toon.EllipsePoints(stackalloc Vector2[10], mo + new Vector2(0f, -1.6f), new Vector2(2.8f, 1.9f)), Palette.Pink);
        if (_panic > 0.4f && _rest < 0.5f)
        {
            // The scream drags the whole jaw down as the fuse burns.
            float h = _panic * (5.6f + 5f * urgency + 0.8f * MathF.Sin(_anim * 30f)), w = 5.6f + 2f * _panic;
            ReadOnlySpan<Vector2> gape = [mo + new Vector2(-w, 1f), mo + new Vector2(0f, -0.6f), mo + new Vector2(w, 1f), mo + new Vector2(w * 0.82f, h * 0.7f), mo + new Vector2(0f, h), mo + new Vector2(-w * 0.82f, h * 0.7f)];
            Paint.Smooth(this, gape, Palette.Mouth.Darkened(0.15f), CharacterMaterial.Slick, 3.6f);
            Paint.Patch(this, Toon.EllipsePoints(stackalloc Vector2[12], mo + new Vector2(0f, h * 0.74f), new Vector2(w * 0.55f, h * 0.2f)), Palette.Pink);
            Paint.Patch(this, [mo + new Vector2(-w * 0.72f, 0.7f), mo + new Vector2(-w * 0.28f, 0.2f), mo + new Vector2(-w * 0.46f, h * 0.36f)], Palette.White);
            Paint.Patch(this, [mo + new Vector2(w * 0.72f, 0.7f), mo + new Vector2(w * 0.28f, 0.2f), mo + new Vector2(w * 0.46f, h * 0.36f)], Palette.White);
        }
        else
        {
            Paint.CatMouth(this, mo + new Vector2(0f, 1.2f), 6.4f + _rest, 3.2f + 0.8f * _rest, Palette.Ink, 1.9f);
        }

    }

    /// <summary>Braided fuse planted in a small metal collar on top of the skull.</summary>
    private void DrawFuse(bool lit)
    {
        var root = new Vector2(-1f, -17f);
        var tip = FuseTipLocal;
        float len = FuseLength;
        var mid = root + new Vector2(-2f + _fuse.Offset.X * 0.25f, -len * 0.45f);
        Paint.Tube(this, [root, mid, tip], [2.3f, 2.1f, 1.8f], Palette.Fuse, CharacterMaterial.Wood, 1.9f);
        Span<Vector2> braid = stackalloc Vector2[8];
        for (int i = 0; i < 4; i++)
        {
            float t = 0.2f + i * 0.2f;
            var at = root.Lerp(mid, t).Lerp(mid.Lerp(tip, t), t);
            var d = (mid.Lerp(tip, t) - root.Lerp(mid, t)).Normalized();
            braid[i * 2] = at + d.Orthogonal() * 1.7f;
            braid[i * 2 + 1] = at - d.Orthogonal() * 1.7f + d * 1.6f;
        }

        Paint.Hatch(this, braid, Palette.BatDark with { A = 0.7f }, 1f);
        Paint.Smooth(this, [root + new Vector2(-7f, 3.6f), root + new Vector2(-5.4f, -3.4f), root + new Vector2(0f, -4.6f), root + new Vector2(5.4f, -3.4f), root + new Vector2(7f, 3.6f)], Palette.FuseCap.Lightened(0.14f), CharacterMaterial.Metal, 2f, 0f, 0.4f);
    }

    private void DrawSpark(Vector2 at)
    {
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        float r = 10f + 4f * MathF.Sin(_anim * 42f);
        Toon.Glow(this, at, r * 3.0f, Palette.Spark with { A = 0.45f });
        Toon.Poly(this, Toon.Star(stackalloc Vector2[16], at, r + 9f, r * 0.30f, _anim * 10f), Palette.SparkHot, 1.6f);
        Toon.Poly(this, Toon.Star(stackalloc Vector2[12], at, r + 2.5f, r * 0.36f, -_anim * 15f), Palette.Spark, 0f);
        DrawCircle(at, r * 0.4f, Palette.ExplosionCore);
        DrawCircle(at, r * 0.22f, Palette.White);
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
}
