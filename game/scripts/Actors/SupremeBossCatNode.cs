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
    private float _vulnerable, _hurt, _down, _swellPhase;
    private Vector2 _look = Vector2.Left;
    private Transform2D _body = Transform2D.Identity;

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
            var fuseTip = GlobalPosition + _body * new Vector2(56f, -356f);
            fx.Glow(fuseTip, 82f + 16f * MathF.Sin(_time * 28f), Palette.SparkHot with { A = 0.72f });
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
    }

    public override void _Process(double delta)
    {
        Animate(ActorClock.Step(delta));
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    private void Animate(float dt)
    {
        if (dt <= 0f) return;
        var st = Model.State;
        _time += dt;
        _vulnerable = Damp.To(_vulnerable, st == BossState.Vulnerable ? 1f : 0f, 12f, dt);
        _hurt = Damp.To(_hurt, st == BossState.Hurt ? 1f : 0f, 18f, dt);
        _down = Damp.To(_down, st == BossState.Defeated ? 1f : 0f, 7f, dt);
        _swellPhase += dt * Mathf.Lerp(5.2f, 18f, _vulnerable);
        var toPlayer = (new Vector2(_lookTarget.X, _lookTarget.Y - 40f) - (GlobalPosition + new Vector2(0f, -200f))).Normalized();
        _look = _look.Lerp(toPlayer, 1f - MathF.Exp(-9f * dt));

        float swell = 1f + Mathf.Lerp(0.025f, 0.04f, _vulnerable) * MathF.Sin(_swellPhase) * (1f - _hurt) * (1f - _down);
        float shake = MathF.Sin(_time * 70f) * 14f * _hurt;
        _body = new Transform2D(-0.18f * _down, new Vector2(swell, Mathf.Lerp(2f - swell, 0.55f, _down)), 0f, new Vector2(shake, 0f));
    }

    public override void _Draw()
    {
        var st = Model.State;
        bool defeated = st == BossState.Defeated;
        bool vulnerable = st == BossState.Vulnerable;
        bool hurt = st == BossState.Hurt;

        DrawCableAndButton();
        if (Model.IsExitLocked) DrawExitBarrier();
        DrawYarnBalls();

        var bodyCol = Palette.CatPurple
            .Lerp(Palette.CatLavender.Lerp(Palette.Spark, 0.25f + 0.2f * MathF.Sin(_time * 18f)), _vulnerable)
            .Lerp(Palette.White, MathF.Max(_hurt * 0.5f, _flash * 0.6f))
            .Lerp(new Color("4d435e"), _down);
        var darkCol = bodyCol.Darkened(0.3f);
        const float tile = Paint.BigTile;

        Toon.GroundShadow(this, new Vector2(0f, 4f), 178f, 0.45f);
        DrawSetTransformMatrix(_body);

        // Giant curved tail, the tip lagging behind.
        float wag = MathF.Sin(_time * 4f), late = MathF.Sin(_time * 4f - 1f);
        var tail = Toon.Cubic(stackalloc Vector2[13], new(128f, -48f), new(220f, -76f), new(228f + wag * 6f, -196f), new(182f + late * 14f, -234f + wag * 10f));
        Paint.Limb(this, tail, 36f, 22f, bodyCol, CharacterMaterial.Fur, 4.2f, 0.34f, tile);
        for (int i = 4; i < 12; i += 2)
        {
            var n = (tail[i + 1] - tail[i]).Normalized().Orthogonal() * 10f;
            Paint.Limb(this, [tail[i] - n, tail[i] + n], 9f, 5f, darkCol, CharacterMaterial.Fur, 0f, 0.26f, tile);
        }

        // Ears, twitching when the player comes near a mistake.
        float twitch = 5f * MathF.Sin(_time * 3.1f) * MathF.Max(0f, MathF.Sin(_time * 0.9f)) + 10f * _vulnerable;
        DrawEar(-1f, twitch, bodyCol, tile);
        DrawEar(1f, -twitch, bodyCol, tile);

        // Giant round cat body.
        Paint.Fluff(this, new Vector2(0f, -148f), new Vector2(168f, 153f), bodyCol, 3.4f, 21, 9, 4.6f, 0.36f, tile, 0.5f);
        Paint.Blob(this, new Vector2(-12f, -96f), new Vector2(112f, 80f), Palette.CatBelly.Lerp(bodyCol, 0.3f + 0.4f * _down), CharacterMaterial.Fur, 0f, 0f, 0.26f, tile, 1.5f);
        // Tabby stripes on the forehead and flanks.
        for (int i = -1; i <= 1; i++)
            Paint.Limb(this, [new(-5f + i * 30f, -290f + 5f * i * i), new(-5f + i * 26f, -272f), new(-5f + i * 23f, -256f)], 14f, 4f, darkCol, CharacterMaterial.Fur, 0f, 0.26f, tile);
        for (int i = 0; i < 3; i++)
        {
            float y = -196f + i * 32f, w = 150f + 5f * i;
            Paint.Limb(this, [new(w, y), new(w - 22f, y + 7f), new(w - 42f, y + 3f)], 14f, 4f, darkCol, CharacterMaterial.Fur, 0f, 0.26f, tile);
            Paint.Limb(this, [new(-w, y), new(-w + 22f, y + 7f), new(-w + 42f, y + 3f)], 14f, 4f, darkCol, CharacterMaterial.Fur, 0f, 0.26f, tile);
        }

        // Little stubby feet with toes.
        for (int side = -1; side <= 1; side += 2)
        {
            var foot = new Vector2(side * 73f - 5f, -15f);
            Paint.Blob(this, foot, new Vector2(38f, 19f), bodyCol.Darkened(0.12f), CharacterMaterial.Fur, 3.8f, 0f, 0.36f, tile);
            Paint.Hatch(this, [foot + new Vector2(-14f, 2f), foot + new Vector2(-15f, 15f), foot + new Vector2(0f, 3f), foot + new Vector2(0f, 17f), foot + new Vector2(14f, 2f), foot + new Vector2(15f, 15f)], Palette.Ink, 3f);
        }

        // TNT belt strapped across its giant belly, sagging with the breath.
        float sag = 6f * MathF.Sin(_swellPhase - 0.7f);
        var strap = Toon.Quadratic(stackalloc Vector2[11], new(-158f, -100f), new(0f, -76f + sag), new(158f, -100f));
        Paint.Limb(this, strap, 22f, 22f, Palette.Leather, CharacterMaterial.Leather, 3.6f, 0.34f);
        Span<Vector2> stitches = stackalloc Vector2[20];
        for (int i = 0; i < 10; i++)
        {
            stitches[i * 2] = strap[i].Lerp(strap[i + 1], 0.2f) + new Vector2(0f, -6.5f);
            stitches[i * 2 + 1] = strap[i].Lerp(strap[i + 1], 0.7f) + new Vector2(0f, -6.5f);
        }

        Paint.Hatch(this, stitches, Palette.Fuse, 2f);
        DrawTntStick(new Vector2(-124f, -94f), -0.25f - 0.03f * MathF.Sin(_swellPhase - 1.1f));
        DrawTntStick(new Vector2(124f, -94f), 0.25f + 0.03f * MathF.Sin(_swellPhase - 1.1f));

        // Giant bomb fuse cap + braided burning fuse.
        var fuse = Toon.Quadratic(stackalloc Vector2[11], new(0f, -314f), new(22f, -354f), new(56f, -356f));
        Paint.Limb(this, fuse, 15f, 13f, Palette.Fuse, CharacterMaterial.Wood, 3.2f, 0.32f);
        Span<Vector2> braid = stackalloc Vector2[16];
        for (int i = 0; i < 8; i++)
        {
            var d = (fuse[i + 2] - fuse[i + 1]).Normalized();
            braid[i * 2] = fuse[i + 1] + d.Orthogonal() * 6f;
            braid[i * 2 + 1] = fuse[i + 1] - d.Orthogonal() * 6f + d * 5f;
        }

        Paint.Hatch(this, braid, Palette.BatDark with { A = 0.8f }, 2.4f);
        Paint.Poly(this, [new(-34f, -284f), new(-29f, -318f), new(29f, -318f), new(34f, -284f)], Palette.FuseCap.Lightened(0.12f), CharacterMaterial.Metal, 3.6f, 0f, 0.44f, tile);
        Span<Vector2> rivets = [new(-22f, -293f), new(0f, -293f), new(22f, -293f)];
        ReadOnlySpan<float> rivetR = [3.6f, 3.6f, 3.6f];
        Paint.Discs(this, rivets, rivetR, 1.4f, Palette.Ink);
        Paint.Discs(this, rivets, rivetR, 0f, Palette.Metal);
        if (!defeated)
        {
            float sr = 24f + 8f * MathF.Sin(_time * 32f);
            Toon.Glow(this, new Vector2(56f, -356f), sr * 3.0f, Palette.Spark with { A = 0.55f });
            Toon.Poly(this, Toon.Star(stackalloc Vector2[16], new Vector2(56f, -356f), sr + 14f, sr * 0.35f, _time * 6f), Palette.SparkHot, 2.2f);
            Toon.Poly(this, Toon.Star(stackalloc Vector2[12], new Vector2(56f, -356f), sr, sr * 0.4f, -_time * 9f), Palette.ExplosionCore, 0f);
        }

        // Giant bulging derpy eyes.
        bool crossed = defeated || vulnerable || hurt;
        DrawEye(new Vector2(-58f, -206f), 44f, crossed, 20f, bodyCol);
        DrawEye(new Vector2(48f, -208f), 42f, crossed, 18f, bodyCol);

        // Roaring/shocked mouth with sharp fangs.
        var mouth = new Vector2(-6f, -138f);
        float gape = 22f + 8f * MathF.Max(_vulnerable, _hurt) + 2f * MathF.Sin(_time * 3f) * (1f - _down);
        Paint.Blob(this, mouth, new Vector2(37f, gape), Palette.Mouth, CharacterMaterial.Slick, 3.4f, 0f, 0.4f);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[16], mouth + new Vector2(0f, gape * 0.5f), new Vector2(22f, gape * 0.38f)), Palette.Pink);
        for (int side = -1; side <= 1; side += 2)
        {
            var f = mouth + new Vector2(side * 17f, -gape * 0.62f);
            Paint.Poly(this, [f + new Vector2(-7f, -2f), f + new Vector2(7f, -2f), f + new Vector2(3f, 9f), f + new Vector2(0f, 17f), f + new Vector2(-3.4f, 9f)], Palette.White, CharacterMaterial.Horn, 1.8f, Mathf.Pi / 2f, 0.12f);
        }

        Paint.Smooth(this, [new(-18f, -170f), new(-6f, -172f), new(6f, -170f), new(-2f, -160f), new(-10f, -160f)], Palette.Pink, CharacterMaterial.Skin, 3f, 0f, 0.36f);
        float wh = 4f * MathF.Sin(_time * 5f) * (1f - _down);
        Paint.Hatch(this,
        [
            new(-62f, -146f), new(-150f, -158f + wh), new(-62f, -136f), new(-154f, -134f - wh), new(-60f, -126f), new(-144f, -112f + wh),
            new(50f, -146f), new(138f, -158f + wh), new(50f, -136f), new(142f, -134f - wh), new(48f, -126f), new(132f, -112f + wh),
        ], Palette.Ink, 3f);

        // Twin shoulder laser cannons.
        DrawLaserCannon(new Vector2(-130f, -185f), -0.35f);
        DrawLaserCannon(new Vector2(115f, -210f), -0.15f);

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // Digital countdown display above the boss (03-boss-arena.jpg).
        if (!defeated)
            DrawCountdownDisplay(new Vector2(0f, -424f));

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

    private void DrawEar(float side, float twitch, Color fill, float tile)
    {
        var tip = new Vector2(side * 122f + twitch, -338f);
        Paint.Poly(this, [new(side * 134f, -226f), new(side * 133f + twitch * 0.4f, -285f), tip, new(side * 80f + twitch * 0.3f, -306f), new(side * 30f, -272f), new(side * 60f, -220f)], fill, CharacterMaterial.Fur, 4.4f, 1.4f, 0.32f, tile);
        Paint.Poly(this, [new(side * 116f, -240f), tip + new Vector2(side * -8f, 26f), new(side * 58f, -272f)], Palette.Pink.Darkened(0.08f), CharacterMaterial.Skin, 0f, 0f, 0.4f, tile);
    }

    private void DrawEye(Vector2 at, float r, bool crossed, float cross, Color lid)
    {
        Paint.Oval(this, at, new Vector2(r, r), Palette.White, 3.8f);
        if (crossed)
        {
            Toon.DeadEye(this, at, cross);
            return;
        }

        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[20], at + new Vector2(0f, r * 0.42f), new Vector2(r * 0.78f, r * 0.48f)), Palette.CatEye with { A = 0.35f });
        Paint.Hatch(this, [at + new Vector2(-r * 0.86f, r * 0.2f), at + new Vector2(-r * 0.56f, r * 0.12f), at + new Vector2(-r * 0.8f, r * 0.42f), at + new Vector2(-r * 0.56f, r * 0.3f), at + new Vector2(r * 0.86f, r * 0.2f), at + new Vector2(r * 0.6f, r * 0.1f)], Palette.TntRed with { A = 0.6f }, 1.8f);
        var pupil = at + _look * r * 0.4f;
        DrawCircle(pupil, r * 0.21f, Palette.Ink);
        DrawCircle(pupil + new Vector2(-r * 0.08f, -r * 0.09f), r * 0.075f, Palette.White);
        // Heavy upper lid: closes to blink.
        float cycle = (_time * 0.23f) % 1f;
        float shut = cycle < 0.95f ? 0.16f : 1f - 0.84f * MathF.Abs(cycle - 0.975f) / 0.025f;
        Span<Vector2> cap = stackalloc Vector2[18];
        float a0 = MathF.Asin(Mathf.Clamp(1f - 2f * shut, -0.98f, 0.98f)); // chord height on the eye circle
        for (int i = 0; i < cap.Length; i++)
        {
            float a = Mathf.Lerp(Mathf.Pi + a0, Mathf.Tau - a0, i / 17f);
            cap[i] = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
        }

        Paint.Poly(this, cap, lid.Darkened(0.08f), CharacterMaterial.Fur, 3.2f, 0f, 0.3f, Paint.BigTile, at);
    }

    private void DrawTntStick(Vector2 c, float rot)
    {
        DrawSetTransformMatrix(_body * new Transform2D(rot, c));
        Paint.Plate(this, new Rect2(-18f, -32f, 36f, 64f), Palette.TntRed, CharacterMaterial.Cloth, 3f, 0.34f);
        Paint.Plate(this, new Rect2(-18f, -26f, 36f, 6f), Palette.TntRed.Darkened(0.3f), CharacterMaterial.Cloth, 0f);
        Paint.Plate(this, new Rect2(-18f, 20f, 36f, 6f), Palette.TntRed.Darkened(0.3f), CharacterMaterial.Cloth, 0f);
        Toon.Text(this, new Vector2(0f, 8f), "TNT", 16, Palette.White, 4, HorizontalAlignment.Center, 60f);
        DrawSetTransformMatrix(_body);
    }

    private void DrawLaserCannon(Vector2 pos, float rot)
    {
        DrawSetTransformMatrix(_body * new Transform2D(rot, pos));
        Paint.Plate(this, new Rect2(-44f, -14f, 62f, 28f), Palette.Metal, CharacterMaterial.Metal, 3f, 0.44f, 90f);
        Paint.Plate(this, new Rect2(-24f, -16f, 10f, 32f), Palette.Metal.Darkened(0.3f), CharacterMaterial.Metal, 2.4f, 0.4f, 90f);
        Paint.Plate(this, new Rect2(-53f, -10f, 13f, 20f), Palette.TntRed, CharacterMaterial.Metal, 2.6f, 0.4f, 90f);
        Span<Vector2> rivets = [new(-6f, -8f), new(10f, -8f), new(-6f, 8f), new(10f, 8f)];
        ReadOnlySpan<float> r = [2.2f, 2.2f, 2.2f, 2.2f];
        Paint.Discs(this, rivets, r, 0f, Palette.Ink with { A = 0.7f });
        DrawSetTransformMatrix(_body);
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
