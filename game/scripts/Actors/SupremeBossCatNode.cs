using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>
/// Chat-Bombe Suprême (spec 014, 03-boss-arena.jpg): giant purple bomb cat with crossed shoulder lasers,
/// digital countdown box, belted TNT sticks, wired green DEFUSE! button, and exit barrier.
/// </summary>
public partial class SupremeBossCatNode : Node2D, IAnimatedActor
{
    public static readonly Rect2 CullBounds = new(-1800f, -620f, 2400f, 760f);

    private float _time;
    // Eased moods (CP-11), and the whole body transform: belt, cannons, fuse and eyes all follow it.
    private float _vulnerable, _hurt, _down, _fire, _charge;
    private Vector2 _look = Vector2.Left;
    private readonly BodyMotion _acting = new(2.6f, 0.44f, 2.2f);
    // Heavy things strapped on the body come last: belt and dynamite, cannons kicked by the shot.
    private Elastic _belt = new(2.2f, 0.24f), _recoil = new(3.4f, 0.28f), _fuseLag = new(1.8f, 0.24f);
    private SpineWarp _spine = new(Waist, SpineLength, NVec.Zero, 0f, 0f);
    private BossState _shown;
    private BossLaserPhase _shownLaser;

    private static readonly NVec Waist = new(0f, -30f);
    private const float SpineLength = 250f, InkWidth = 4.6f, Grain = 150f;

    public float AnimTime => _time;

    private float _flash;
    private NVec _lookTarget;
    private StaticBody2D _barrier = null!;
    private bool _barrierOpen;

    public SupremeBossCat Model { get; private set; } = null!;

    public static SupremeBossCatNode Create(BossArenaDef arena) => new()
    {
        Model = new SupremeBossCat(arena),
        Position = new Vector2(arena.BossFeet.X, arena.BossFeet.Y),
        Name = "SupremeBossCat",
        ZIndex = 4,
    };

    public override void _Ready()
    {
        Paint.Setup(this);
        // Physical gate blocking EXIT until the boss is defeated.
        _barrier = new StaticBody2D
        {
            Name = "ExitBarrier",
            Position = new Vector2(Model.Arena.ExitBarrierX - Position.X, -220f),
            CollisionLayer = PhysicsLayers.Bit(PhysicsLayers.World),
            CollisionMask = 0,
        };
        _barrier.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(44f, 440f) } });
        AddChild(_barrier);
    }

    public BossTickResult Tick(float dt, NVec playerFeet, bool playerAlive, int activeMinions)
    {
        _lookTarget = playerFeet;
        _flash = MathF.Max(0f, _flash - dt * 2.5f);

        var res = Model.Update(dt, playerFeet, playerAlive, activeMinions);

        bool open = !Model.IsExitLocked;
        if (open != _barrierOpen)
        {
            _barrierOpen = open;
            _barrier.CollisionLayer = open ? 0u : PhysicsLayers.Bit(PhysicsLayers.World);
        }

        if (Model.State == BossState.Active && FxSystem.Current is { } fx)
        {
            fx.Glow(GlobalPosition + FuseTip, 82f + 16f * MathF.Sin(_time * 28f), Palette.SparkHot with { A = 0.72f });
        }

        return res;
    }

    public void TriggerHitFlash() => _flash = 1f;

    public void ResetBoss()
    {
        Model.Reset();
        _barrierOpen = false;
        _barrier.CollisionLayer = PhysicsLayers.Bit(PhysicsLayers.World);
        _flash = 0f;
        _down = _hurt = _vulnerable = 0f;
        _acting.Reset();
    }

    public override void _Process(double delta)
    {
        Animate(ActorClock.Step(delta));
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    private Vector2 At(float x, float y)
    {
        var m = _spine.Map(new NVec(x, y));
        return new Vector2(m.X, m.Y);
    }

    /// <summary>The fuse whips behind the skull.</summary>
    private Vector2 FuseTip => Paint.On(_spine, new Vector2(0f, -290f)) * new Vector2(50f + 34f * _fuseLag.Value, -64f + 8f * MathF.Abs(_fuseLag.Value));

    private void Animate(float dt)
    {
        if (dt <= 0f) return;
        var st = Model.State;
        var laser = st == BossState.Active ? Model.LaserPhase : BossLaserPhase.Idle;
        _time += dt;
        if (_shown != st)
        {
            if (st == BossState.Active) _acting.Kick(6f, 3.4f);
            else if (st == BossState.Vulnerable) _acting.Kick(-5f, -3.4f);
            else if (st == BossState.Hurt) _acting.Kick(-11f, -7f);
            else if (st == BossState.Defeated) _acting.Kick(5f, 5f);
            _shown = st;
        }

        if (_shownLaser != laser)
        {
            if (laser == BossLaserPhase.Firing)
            {
                _acting.Kick(7f, 3f);
                _recoil.Kick(320f);
            }

            _shownLaser = laser;
        }

        _vulnerable = Damp.To(_vulnerable, st == BossState.Vulnerable ? 1f : 0f, 12f, dt);
        _hurt = Damp.To(_hurt, st == BossState.Hurt ? 1f : 0f, 18f, dt);
        _down = Damp.To(_down, st == BossState.Defeated ? 1f : 0f, 7f, dt);
        _charge = Damp.To(_charge, laser == BossLaserPhase.Telegraph ? 1f : 0f, 9f, dt);
        _fire = Damp.To(_fire, laser == BossLaserPhase.Firing ? 1f : 0f, 16f, dt);
        var toPlayer = (new Vector2(_lookTarget.X, _lookTarget.Y - 40f) - (GlobalPosition + new Vector2(0f, -200f))).Normalized();
        _look = _look.Lerp(toPlayer, 1f - MathF.Exp(-9f * dt));

        // It faces left: forward is towards the arena.
        _acting.Update(dt, Acting.Boss(st, laser, Model.LaserPhaseTime, _time));
        _belt.Update(dt, _acting.Chest);
        _fuseLag.Update(dt, _acting.Head);
        _recoil.Update(dt, 0f);
        float shake = MathF.Sin(_time * 70f) * (12f * _hurt + 2.4f * _fire + 1.4f * _charge);
        _spine = new SpineWarp(Waist, SpineLength, new NVec(shake - 14f * _acting.Hips, 0f), -0.035f * _acting.Hips, -0.1f * _acting.Chest - 0.045f * _acting.Head, _acting.Height);
    }

    public override void _Draw()
    {
        var st = Model.State;
        bool defeated = st == BossState.Defeated;
        bool vulnerable = st == BossState.Vulnerable;

        DrawCableAndButton();
        if (Model.IsExitLocked) DrawExitBarrier();
        DrawYarnBalls();

        var body = Palette.CatPurple
            .Lerp(Palette.CatLavender.Lerp(Palette.Spark, 0.25f + 0.2f * MathF.Sin(_time * 18f)), _vulnerable)
            .Lerp(Palette.TntRed, 0.22f * _charge)
            .Lerp(Palette.White, MathF.Max(_hurt * 0.5f, _flash * 0.6f))
            .Lerp(new Color("4d435e"), _down);

        Toon.GroundShadow(this, new Vector2(-14f * _acting.Hips, 4f), 178f * _acting.Width, 0.45f);
        // One silhouette, then the flesh over it (CP-24).
        Paint.BeginInk();
        DrawCat(body, defeated);
        Paint.BeginFill(this, new Vector2(0f, -150f), 170f);
        DrawCat(body, defeated);
        Paint.End();
        if (!defeated)
        {
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            var tip = FuseTip;
            float sr = 24f + 8f * MathF.Sin(_time * 32f);
            Toon.Glow(this, tip, sr * 3.0f, Palette.Spark with { A = 0.55f });
            Toon.Poly(this, Toon.Star(stackalloc Vector2[16], tip, sr + 14f, sr * 0.35f, _time * 6f), Palette.SparkHot, 2.2f);
            Toon.Poly(this, Toon.Star(stackalloc Vector2[12], tip, sr, sr * 0.4f, -_time * 9f), Palette.ExplosionCore, 0f);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // Digital countdown display above the boss (03-boss-arena.jpg).
        if (!defeated)
            DrawCountdownDisplay(new Vector2(0f, -444f));

        // Crossed laser beams in world-relative local coordinates!
        var beams = Model.ActiveLasers;
        if (beams.Length > 0)
        {
            bool firing = Model.LaserPhase == BossLaserPhase.Firing;
            for (int i = 0; i < beams.Length; i++)
            {
                var a = new Vector2(beams[i].Start.X - Position.X, beams[i].Start.Y - Position.Y);
                var b = new Vector2(beams[i].End.X - Position.X, beams[i].End.Y - Position.Y);
                if (firing)
                {
                    DrawLine(a, b, Palette.LaserRed with { A = 0.35f }, 36f, true);
                    DrawLine(a, b, Palette.LaserRed, 18f, true);
                    DrawLine(a, b, Palette.LaserCore, 7f, true);
                    Toon.Glow(this, a, 38f, Palette.LaserRed with { A = 0.8f });
                }
                else
                {
                    float blink = 0.35f + 0.45f * MathF.Abs(MathF.Sin(_time * 22f));
                    DrawLine(a, b, Palette.LaserRed with { A = blink }, 5f, true);
                }
            }
        }

        if (vulnerable)
        {
            Span<Vector2> star = stackalloc Vector2[10];
            for (int i = 0; i < 4; i++)
            {
                float a = _time * 5.2f + i * MathF.Tau / 4f;
                Toon.Poly(this, Toon.Star(star, new Vector2(MathF.Cos(a) * 140f, -330f + MathF.Sin(a) * 26f), 18f, 8f, _time * 3f), Palette.Spark, 2.2f);
            }
        }
    }

    private void DrawCat(Color body, bool defeated)
    {
        var dark = body.Darkened(0.28f);
        Paint.Place(this, Transform2D.Identity);
        DrawTail(body, dark);
        // Giant round body: skull, cheeks and belly in one bag of flesh, sagging at the bottom.
        Paint.Bend(_spine);
        Paint.Smooth(this,
        [
            new(0f, -302f), new(62f, -296f), new(112f, -268f), new(140f, -224f), new(158f, -186f), new(153f, -160f), new(172f, -118f), new(168f, -66f), new(132f, -22f), new(66f, -5f),
            new(0f, -3f), new(-66f, -5f), new(-132f, -22f), new(-168f, -66f), new(-172f, -118f), new(-153f, -160f), new(-158f, -186f), new(-140f, -224f), new(-112f, -268f), new(-62f, -296f),
        ], body, CharacterMaterial.Fur, InkWidth, 0.5f, 0.36f, Grain);
        DrawEar(-1f, body);
        DrawEar(1f, body);
        Paint.Patch(this, Toon.EllipsePoints(stackalloc Vector2[30], new Vector2(-8f, -72f), new Vector2(112f, 58f)), Palette.CatBelly.Lerp(body, 0.25f + 0.4f * _down) with { A = 0.75f });
        for (int i = -1; i <= 1; i++)
            Paint.Limb(this, [new(-5f + i * 32f, -292f + 7f * i * i), new(-5f + i * 27f, -274f), new(-5f + i * 24f, -258f)], 15f, 4f, dark, CharacterMaterial.Fur, 0f, 0.26f, Grain);
        for (int side = -1; side <= 1; side += 2)
        for (int i = 0; i < 2; i++)
        {
            float y = -140f + i * 78f, w = 160f + 4f * i;
            Paint.Limb(this, [new(side * w, y), new(side * (w - 22f), y + 7f), new(side * (w - 44f), y + 3f)], 16f, 4f, dark, CharacterMaterial.Fur, 0f, 0.26f, Grain);
        }

        // It rocks from one foot to the other, and stamps.
        Paint.Unbend();
        for (int side = -1; side <= 1; side += 2) DrawFoot(side, body);
        Paint.Bend(_spine);
        DrawBelt();
        DrawFace(body, defeated);
        Paint.Unbend();

        DrawFuse();
        DrawCannon(new Vector2(-130f, -185f), 0.1f, 1f);
        DrawCannon(new Vector2(115f, -210f), -0.14f, 1.12f);
        Paint.Place(this, Transform2D.Identity);
    }

    private void DrawTail(Color body, Color dark)
    {
        Span<Vector2> joints = stackalloc Vector2[6];
        joints[0] = At(112f, -44f);
        ReadOnlySpan<float> rest = [0.1f, -0.75f, -1.5f, -2f, -1.7f], limp = [0.2f, 0.1f, 0f, -0.1f, 0.1f];
        for (int i = 0; i < 5; i++)
        {
            float wave = MathF.Sin(_time * Mathf.Lerp(2.6f, 6f, _fire) - i * 0.8f) * (0.08f + 0.07f * i) * (1f - _down);
            joints[i + 1] = joints[i] + Vector2.FromAngle(Mathf.Lerp(rest[i], limp[i], _down) + wave + 0.1f * _acting.Chest * i) * (i == 0 ? 56f : 46f);
        }

        Paint.Tube(this, joints, [26f, 20f, 18f, 17f, 16f, 12f], body, CharacterMaterial.Fur, InkWidth, 0.34f, Grain);
        for (int i = 2; i < 5; i++)
        {
            var n = (joints[i + 1] - joints[i]).Normalized().Orthogonal() * 13f;
            Paint.Limb(this, [joints[i] - n, joints[i] + n], 11f, 7f, dark, CharacterMaterial.Fur, 0f, 0.26f, Grain);
        }
    }

    private void DrawFoot(int side, Color body)
    {
        float lift = MathF.Max(0f, side * _acting.Hips) * 34f * (1f - _down);
        var foot = new Vector2(side * 76f - 6f * _acting.Hips, -lift);
        var hip = At(side * 78f, -46f);
        Paint.Tube(this, [hip, foot + new Vector2(side * 4f + 6f, -24f), foot + new Vector2(-12f, -19f), foot + new Vector2(-26f, -16f)], [34f, 25f, 20f, 17f], body, CharacterMaterial.Fur, InkWidth, 0.32f, Grain, melt: 0.6f);
        var toe = foot + new Vector2(-28f, -14f);
        Paint.Hatch(this, [toe, toe + new Vector2(1f, 12f), toe + new Vector2(12f, 1f), toe + new Vector2(12.6f, 15f)], Paint.Seam(body), 3f);
    }

    private void DrawEar(float side, Color fill)
    {
        // The ears flap after the skull.
        float lag = 26f * (_acting.Chest - _acting.Head) + 5f * MathF.Sin(_time * 3.1f) * MathF.Max(0f, MathF.Sin(_time * 0.9f)), flat = 26f * _fire + 40f * _down + 16f * _hurt;
        Vector2 outer = new(side * 131f, -240f), inner = new(side * 38f, -292f), tip = new(side * (118f + flat * 0.7f) + lag, -352f + flat);
        var root = (outer + inner) * 0.5f;
        Paint.Smooth(this, [outer, outer.Lerp(tip, 0.55f) + new Vector2(side * 7f, 0f), tip, inner.Lerp(tip, 0.5f) + new Vector2(-side * 6f, 0f), inner, root + new Vector2(-side * 12f, 26f)], fill, CharacterMaterial.Fur, InkWidth, 1.4f, 0.2f, Grain, seam: false);
        Paint.Patch(this, [outer.Lerp(root, 0.3f) + new Vector2(0f, -10f), root.Lerp(tip, 0.74f), inner.Lerp(root, 0.42f) + new Vector2(0f, -10f)], Palette.Pink.Darkened(0.08f));
    }

    private void DrawFace(Color body, bool defeated)
    {
        if (Paint.Inking) return;
        // Mouth: hangs open at rest, clenches while the lasers charge, roars when they fire.
        float roar = MathF.Max(_fire, 0.7f * _hurt), clench = _charge * (1f - _fire);
        float h = Mathf.Lerp(Mathf.Lerp(26f, 12f, clench), 58f, roar) + 3f * MathF.Sin(_time * 3f) + 3f * _fire * MathF.Sin(_time * 40f) + 10f * _vulnerable;
        float w = 40f + 14f * clench + 6f * roar;
        var m = new Vector2(-3f, -166f);
        Paint.Smooth(this, [m + new Vector2(-w, 2f), m + new Vector2(-w * 0.5f, -7f), m, m + new Vector2(w * 0.5f, -7f), m + new Vector2(w, 2f), m + new Vector2(w * 0.8f, h * 0.66f), m + new Vector2(0f, h), m + new Vector2(-w * 0.8f, h * 0.66f)],
            Palette.Mouth.Darkened(0.12f), CharacterMaterial.Slick, 8f, 0f, 0.3f, Grain);
        if (h > 20f) Paint.Patch(this, Toon.EllipsePoints(stackalloc Vector2[16], m + new Vector2(0f, h * 0.76f), new Vector2(w * 0.5f, h * 0.17f)), Palette.Pink);
        if (_down > 0.4f) Paint.Tube(this, [m + new Vector2(10f, h * 0.5f), m + new Vector2(16f, h * 0.9f), m + new Vector2(17f, h + 26f)], [9f, 13f, 11f], Palette.Pink, CharacterMaterial.Slick, 4f, 0.3f);
        for (int side = -1; side <= 1; side += 2)
        {
            var f = m + new Vector2(side * w * 0.5f, -4f);
            float l = MathF.Min(18f, h * 0.7f);
            Paint.Poly(this, [f + new Vector2(-7.6f, 0f), f + new Vector2(7.6f, 0f), f + new Vector2(3.4f, l * 0.6f), f + new Vector2(0f, l), f + new Vector2(-3.4f, l * 0.6f)], Palette.White, CharacterMaterial.Horn, 3.6f, Mathf.Pi / 2f, 0.12f);
        }

        Paint.Smooth(this, [new(-16f, -189f), new(-3f, -192f), new(10f, -189f), new(2f, -177f), new(-8f, -177f)], Palette.Pink, CharacterMaterial.Skin, 5f, 0f, 0.3f);
        float wh = 5f * MathF.Sin(_time * 5f) * (1f - _down) + 26f * (_acting.Head - _acting.Chest);
        Paint.Hatch(this,
        [
            new(-66f, -152f), new(-150f, -162f + wh), new(-64f, -140f), new(-150f, -136f - wh),
            new(50f, -152f), new(134f, -162f + wh), new(48f, -140f), new(134f, -136f - wh),
        ], Palette.Ink with { A = 0.8f }, 3f);

        // Bulging derpy eyes. Squint before the shot, pinpricks during it, rolling when dizzy.
        float cycle = (_time * 0.23f) % 1f, blink = cycle < 0.95f ? 0f : 1f - MathF.Abs(cycle - 0.975f) / 0.025f;
        float lid = MathF.Max(blink, Mathf.Lerp(0.2f + 0.24f * _charge, 0f, MathF.Max(_fire, _vulnerable)));
        for (int i = 0; i < 2; i++)
        {
            float r = (i == 0 ? 41f : 38f) * (1f + 0.07f * _fire);
            Paint.Unbend();
            Paint.Place(this, Paint.On(_spine, new Vector2(i == 0 ? -44f : 40f, -233f)));
            if (defeated || Model.State == BossState.Hurt)
            {
                Paint.Oval(this, Vector2.Zero, new Vector2(r, r), Palette.White, 4f);
                Toon.DeadEye(this, Vector2.Zero, r * 0.46f);
            }
            else
            {
                float a = _time * (i == 0 ? 9f : -8f);
                var look = _look.Lerp(new Vector2(MathF.Cos(a), MathF.Sin(a)), _vulnerable);
                CartoonEye.Draw(this, Vector2.Zero, new Vector2(r, r * 1.04f), new Gaze(look, lid, (i == 0 ? 0.22f : -0.22f) * (0.4f + _charge), 0.25f - 0.1f * _fire), Palette.White.Lerp(Palette.CatEye, 0.18f), body.Darkened(0.08f), CharacterMaterial.Fur, 4f, Grain);
            }
        }

        Paint.Place(this, Transform2D.Identity);
    }

    private void DrawBelt()
    {
        // TNT belt across the belly: it sags and swings after the body.
        float swing = 26f * (_belt.Value - _acting.Chest), sag = 8f * (1f - _acting.Height) * 4f;
        var strap = Toon.Quadratic(stackalloc Vector2[11], new(-168f, -104f), new(-swing, -62f + sag), new(168f, -104f));
        Paint.Limb(this, strap, 22f, 22f, Palette.Leather, CharacterMaterial.Leather, 3.6f, 0.34f);
        for (int side = -1; side <= 1; side += 2)
        {
            Paint.Unbend();
            Paint.Place(this, Paint.On(_spine, new Vector2(side * 122f - swing * 0.4f, -90f)) * new Transform2D(side * 0.25f - 0.5f * (_belt.Value - _acting.Chest), Vector2.Zero));
            DrawTntStick();
            Paint.Place(this, Transform2D.Identity);
            Paint.Bend(_spine);
        }
    }

    private void DrawTntStick()
    {
        Paint.Smooth(this, [new(-18f, -28f), new(-14f, -33f), new(14f, -33f), new(18f, -28f), new(18f, 28f), new(14f, 33f), new(-14f, 33f), new(-18f, 28f)], Palette.TntRed, CharacterMaterial.Cloth, 4f, 0f, 0.34f);
        Paint.Patch(this, [new(-18f, -25f), new(18f, -25f), new(18f, -19f), new(-18f, -19f)], Palette.TntRed.Darkened(0.3f));
        Paint.Patch(this, [new(-18f, 19f), new(18f, 19f), new(18f, 25f), new(-18f, 25f)], Palette.TntRed.Darkened(0.3f));
        if (!Paint.Inking) Toon.Text(this, new Vector2(0f, 8f), "TNT", 16, Palette.White, 4, HorizontalAlignment.Center, 60f);
    }

    private void DrawFuse()
    {
        // Planted in the skull; the tip lags behind.
        var skull = Paint.On(_spine, new Vector2(0f, -290f));
        Paint.Place(this, skull);
        var tip = skull.AffineInverse() * FuseTip;
        var bow = new Vector2(tip.X * 0.25f, tip.Y * 0.86f);
        Paint.Tube(this, [new(0f, -14f), bow, tip], [8f, 7.4f, 6.4f], Palette.Fuse, CharacterMaterial.Wood, 3.6f, 0.32f);
        Span<Vector2> braid = stackalloc Vector2[12];
        for (int i = 0; i < 6; i++)
        {
            float t = 0.22f + i * 0.13f;
            Vector2 a = new Vector2(0f, -14f).Lerp(bow, t), b = bow.Lerp(tip, t);
            var d = (b - a).Normalized();
            braid[i * 2] = a.Lerp(b, t) + d.Orthogonal() * 6f;
            braid[i * 2 + 1] = a.Lerp(b, t) - d.Orthogonal() * 6f + d * 5f;
        }

        Paint.Hatch(this, braid, Palette.BatDark with { A = 0.7f }, 2.4f);
        Paint.Smooth(this, [new(-36f, 8f), new(-33f, -16f), new(-24f, -28f), new(24f, -28f), new(33f, -16f), new(36f, 8f), new(0f, 13f)], Palette.FuseCap.Lightened(0.14f), CharacterMaterial.Metal, 4f, 0f, 0.44f, Grain);
        Paint.Discs(this, [new(-21f, -4f), new(0f, -2f), new(21f, -4f)], [3.6f, 3.6f, 3.6f], 0f, Palette.Metal);
    }

    /// <summary>Shoulder cannon held by a leather mount; <paramref name="muzzle"/> is where the beam starts. The shot kicks it back.</summary>
    private void DrawCannon(Vector2 muzzle, float rot, float scale)
    {
        var on = Paint.On(_spine, muzzle + new Vector2(46f, 4f));
        // While it aims and shoots, the muzzle stays where the beam starts, whatever the body does.
        on.Origin += (muzzle - on * new Transform2D(rot, Vector2.One * scale, 0f, Vector2.Zero) * new Vector2(-47f, 0f)) * MathF.Max(_charge, _fire);
        float kick = MathF.Max(-6f, _recoil.Value);
        Paint.Place(this, on * new Transform2D(rot, Vector2.One * scale, 0f, new Vector2(kick, 0f)));
        Paint.Blob(this, new Vector2(14f - kick * 0.6f, 9f), new Vector2(20f, 17f), Palette.Leather, CharacterMaterial.Leather, 4f, 0f, 0.34f);
        Paint.Smooth(this, [new(-40f, -11f), new(-8f, -13f), new(20f, -15f), new(33f, -8f), new(33f, 9f), new(20f, 15f), new(-8f, 13f), new(-40f, 11f)], Palette.Metal, CharacterMaterial.Metal, 4f, 0f, 0.46f, 90f);
        Paint.Patch(this, [new(-12f, -13f), new(-3f, -13.4f), new(-3f, 13.4f), new(-12f, 13f)], Palette.Metal.Darkened(0.32f));
        float heat = MathF.Max(_charge, _fire);
        Paint.Smooth(this, [new(-49f, -12f), new(-37f, -13f), new(-37f, 13f), new(-49f, 12f)], Palette.TntRed.Lerp(Palette.SparkHot, 0.6f * heat), CharacterMaterial.Metal, 4f, 0f, 0.3f);
        Paint.Glint(this, new Vector2(4f, -8f), new Vector2(20f, -9f), 4f, 0.5f);
    }

    private void DrawCountdownDisplay(Vector2 at)
    {
        int secs = (int)MathF.Ceiling(Model.CountdownRemaining);
        string text = $"00:{secs:00}";
        bool urgent = secs <= 15;
        Toon.Rect(this, new Rect2(at + new Vector2(-92f, -42f), new Vector2(184f, 76f)), Palette.FuseCap, 4.0f);
        Toon.Rect(this, new Rect2(at + new Vector2(-78f, -28f), new Vector2(156f, 48f)), new Color("1c1418"), 2.0f);
        var txtCol = urgent && (int)(_time * 6f) % 2 == 0 ? Palette.ExplosionCore : Palette.LaserRed;
        Toon.Text(this, at + new Vector2(0f, 12f), text, 38, txtCol, 4, HorizontalAlignment.Center, 160f);
    }

    private void DrawCableAndButton()
    {
        var btn = new Vector2(Model.Arena.DefuseButtonFeet.X - Position.X, Model.Arena.DefuseButtonFeet.Y - Position.Y);
        // Wavy wire linking the button to the boss!
        var b0 = btn + new Vector2(60f, -8f);
        var b1 = btn + new Vector2(190f, 28f);
        var wire = Toon.Cubic(stackalloc Vector2[12], new NVec(b0.X, b0.Y), new NVec(b1.X, b1.Y), new NVec(-230f, 12f), new NVec(-120f, -52f));
        Toon.Polyline(this, wire, 8f, Palette.Ink, 2.0f);
        Toon.Polyline(this, wire, 4.5f, Model.IsButtonArmed ? Palette.DefuseGreenBright : Palette.TntRed, 0f);

        // Wooden pedestal + big green DEFUSE! button.
        Toon.Rect(this, new Rect2(btn + new Vector2(-84f, -18f), new Vector2(168f, 22f)), Palette.Wood, 3.2f);
        bool armed = Model.IsButtonArmed;
        float h = armed ? 28f + 5f * MathF.Sin(_time * 14f) : 14f;
        var btnCol = armed ? Palette.DefuseGreenBright : new Color("3c6e44");
        if (armed) Toon.Glow(this, btn + new Vector2(0f, -34f), 96f + 16f * MathF.Sin(_time * 12f), Palette.DefuseGreen with { A = 0.52f });
        Toon.Rect(this, new Rect2(btn + new Vector2(-58f, -18f - h), new Vector2(116f, h)), btnCol, 3.2f);
        Toon.Text(this, btn + new Vector2(0f, armed ? -72f : -50f), "DEFUSE !", 32, armed ? Palette.DefuseGreenBright : Palette.Metal, 7, HorizontalAlignment.Center, 260f);
    }

    private void DrawYarnBalls()
    {
        var btnX = Model.Arena.DefuseButtonFeet.X - Position.X;
        DrawYarn(new Vector2(btnX + 180f, -38f), 42f);
        DrawYarn(new Vector2(215f, -34f), 36f);
    }

    private void DrawYarn(Vector2 c, float r)
    {
        Toon.ShadedEllipse(this, c, new Vector2(r, r * 0.94f), Palette.TntRed, 3.0f, shade: 0.28f);
        DrawArc(c + new Vector2(-r * 0.2f, 0f), r * 0.7f, -0.8f, 1.4f, 10, Palette.Ink with { A = 0.55f }, 2.2f, true);
        DrawArc(c + new Vector2(r * 0.18f, -r * 0.1f), r * 0.65f, 1.8f, 4.2f, 10, Palette.Ink with { A = 0.55f }, 2.2f, true);
    }

    private void DrawExitBarrier()
    {
        float bx = Model.Arena.ExitBarrierX - Position.X;
        Toon.Rect(this, new Rect2(bx - 22f, -440f, 44f, 440f), Palette.HellRockDark, 3.4f);
        for (int i = 0; i < 6; i++)
        {
            float y = -40f - i * 70f;
            Toon.Poly(this, [new(bx - 16f, y), new(bx + 16f, y - 16f), new(bx + 16f, y), new(bx - 16f, y + 16f)], Palette.LavaSurface, 0f);
        }
        Toon.Text(this, new Vector2(bx, -460f), "🔒 BOSS", 26, Palette.Gold, 6, HorizontalAlignment.Center, 220f);
    }
}
