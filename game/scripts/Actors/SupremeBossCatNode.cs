using EddyBoomOver.Core.Enemies;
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
public partial class SupremeBossCatNode : Node2D
{
    public static readonly Rect2 CullBounds = new(-1800f, -620f, 2400f, 760f);

    private float _time;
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
        _time += dt;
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
            var fuseTip = GlobalPosition + new Vector2(56f, -356f);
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
    }

    public override void _Process(double delta) => OnScreen.RedrawIfVisible(this, CullBounds);

    public override void _Draw()
    {
        var st = Model.State;
        bool defeated = st == BossState.Defeated;
        bool vulnerable = st == BossState.Vulnerable;
        bool hurt = st == BossState.Hurt;

        DrawCableAndButton();
        if (Model.IsExitLocked) DrawExitBarrier();
        DrawYarnBalls();

        // Boss body!
        float swell = st == BossState.Active ? 1f + 0.025f * MathF.Sin(_time * 5.2f)
            : vulnerable ? 1f + 0.04f * MathF.Sin(_time * 18f) : 1f;
        float shakeX = hurt ? MathF.Sin(_time * 70f) * 14f : 0f;
        var bodyCol = defeated ? new Color("4d435e")
            : hurt || _flash > 0.2f ? Palette.CatPurple.Lerp(Palette.White, MathF.Max(hurt ? 0.5f : 0f, _flash * 0.6f))
            : vulnerable ? Palette.CatLavender.Lerp(Palette.Spark, 0.25f + 0.2f * MathF.Sin(_time * 18f))
            : Palette.CatPurple;
        var darkCol = bodyCol.Darkened(0.28f);

        Toon.GroundShadow(this, new Vector2(0f, 4f), 178f, 0.45f);

        DrawSetTransform(new Vector2(shakeX, 0f), defeated ? -0.18f : 0f, new Vector2(swell, defeated ? 0.55f : 2f - swell));

        // Giant curved tail.
        var tail = Toon.Cubic(stackalloc Vector2[10], new(135f, -55f), new(220f, -80f), new(225f, -200f), new(182f, -230f + MathF.Sin(_time * 4f) * 12f));
        Toon.TaperedStroke(this, tail, 30f, 14f, bodyCol, bodyCol.Lightened(0.2f), darkCol, 4.0f);

        // Giant round cat body.
        Toon.ShadedEllipse(this, new Vector2(0f, -148f), new Vector2(168f, 154f), bodyCol, 4.5f, shade: 0.26f);
        Toon.Ellipse(this, new Vector2(-12f, -102f), new Vector2(110f, 78f), Palette.CatBelly with { A = defeated ? 0.28f : 0.62f }, 0f);

        // Ears.
        Toon.Poly(this, [new(-126f, -236f), new(-116f, -334f), new(-34f, -278f)], bodyCol, 4.2f);
        Toon.Poly(this, [new(124f, -236f), new(118f, -334f), new(36f, -278f)], bodyCol, 4.2f);
        this.SpanColoredPolygon([new(-106f, -252f), new(-102f, -308f), new(-52f, -272f)], Palette.Pink.Darkened(0.1f));
        this.SpanColoredPolygon([new(104f, -252f), new(102f, -308f), new(54f, -272f)], Palette.Pink.Darkened(0.1f));

        // Little stubby feet.
        Toon.ShadedEllipse(this, new Vector2(-78f, -14f), new Vector2(36f, 18f), darkCol, 3.6f, shade: 0.2f);
        Toon.ShadedEllipse(this, new Vector2(68f, -14f), new Vector2(36f, 18f), darkCol, 3.6f, shade: 0.2f);

        // TNT belt strapped across its giant belly.
        Toon.Stroke(this, new Vector2(-156f, -92f), new Vector2(156f, -92f), 20f, Palette.Leather, 3.6f);
        DrawTntStick(new Vector2(-124f, -92f), -0.25f);
        DrawTntStick(new Vector2(124f, -92f), 0.25f);

        // Giant bomb fuse cap + braided burning fuse.
        Toon.Rect(this, new Rect2(-32f, -318f, 64f, 34f), Palette.FuseCap, 3.6f);
        var fuse = Toon.Quadratic(stackalloc Vector2[10], new(0f, -316f), new(22f, -354f), new(56f, -356f));
        Toon.Polyline(this, fuse, 14f, Palette.Fuse, 3.2f);
        if (!defeated)
        {
            float sr = 24f + 8f * MathF.Sin(_time * 32f);
            Toon.Glow(this, new Vector2(56f, -356f), sr * 3.0f, Palette.Spark with { A = 0.55f });
            Toon.Poly(this, Toon.Star(stackalloc Vector2[16], new Vector2(56f, -356f), sr + 14f, sr * 0.35f, _time * 6f), Palette.SparkHot, 2.2f);
            Toon.Poly(this, Toon.Star(stackalloc Vector2[12], new Vector2(56f, -356f), sr, sr * 0.4f, -_time * 9f), Palette.ExplosionCore, 0f);
        }

        // Giant bulging derpy eyes.
        var toPlayer = (new Vector2(_lookTarget.X, _lookTarget.Y - 40f) - (GlobalPosition + new Vector2(0f, -200f))).Normalized();
        var eL = new Vector2(-58f, -206f);
        var eR = new Vector2(48f, -208f);
        if (defeated || vulnerable || hurt)
        {
            Toon.Circle(this, eL, 44f, Palette.White, 3.6f);
            Toon.Circle(this, eR, 42f, Palette.White, 3.6f);
            Toon.DeadEye(this, eL, 20f);
            Toon.DeadEye(this, eR, 18f);
        }
        else
        {
            Toon.Circle(this, eL, 44f, Palette.White, 3.6f);
            Toon.Circle(this, eR, 42f, Palette.White, 3.6f);
            DrawCircle(eL + toPlayer * 16f, 8.5f, Palette.Ink);
            DrawCircle(eR + toPlayer * 16f, 8.0f, Palette.Ink);
            DrawCircle(eL + toPlayer * 13f + new Vector2(-4f, -4f), 3.5f, Palette.White);
            DrawCircle(eR + toPlayer * 13f + new Vector2(-4f, -4f), 3.5f, Palette.White);
        }

        // Roaring/shocked mouth with sharp fangs.
        Toon.Ellipse(this, new Vector2(-6f, -138f), new Vector2(36f, vulnerable || hurt ? 30f : 22f), Palette.Mouth, 3.4f);
        this.SpanColoredPolygon([new(-28f, -148f), new(-16f, -148f), new(-22f, -132f)], Palette.White);
        this.SpanColoredPolygon([new(6f, -148f), new(18f, -148f), new(12f, -132f)], Palette.White);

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

    private void DrawTntStick(Vector2 c, float rot)
    {
        DrawSetTransform(c, rot, Vector2.One);
        Toon.Rect(this, new Rect2(-18f, -32f, 36f, 64f), Palette.TntRed, 3.0f);
        Toon.Text(this, new Vector2(0f, 8f), "TNT", 16, Palette.White, 4, HorizontalAlignment.Center, 60f);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawLaserCannon(Vector2 pos, float rot)
    {
        DrawSetTransform(pos, rot, Vector2.One);
        Toon.Rect(this, new Rect2(-44f, -14f, 62f, 28f), Palette.Metal, 3.0f);
        Toon.Rect(this, new Rect2(-52f, -10f, 12f, 20f), Palette.TntRed, 2.6f);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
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
