using EddyBoomOver.Core.Fx;
using EddyBoomOver.Game.Render;
using Godot;
using NVec4 = System.Numerics.Vector4;

namespace EddyBoomOver.Game.Fx;

public enum FxKind { Dust, Smoke, Spark, Ember, Debris, Star, Drop, Ring, Heart, Confetti, Glow, Flame }

/// <summary>
/// All particles of the game, simulated by Core <see cref="ParticleSim"/> and drawn by a single node
/// (+ one additive child for glows). Also hosts comic words and explosions as children. Spec 007.
/// </summary>
public partial class FxSystem : Node2D
{
    private static readonly Color[] ConfettiColors = [Palette.Gold, Palette.TntRed, Palette.Lettuce, Palette.Water, Palette.Pink, Palette.White];

    private readonly List<(Vector2 At, float Radius, Color Color)> _glows = new();
    private readonly RandomNumberGenerator _rng = new();
    private ParticleSim _sim = null!;
    private FxGlowLayer _glowLayer = null!;
    private ColorRect _flash = null!;
    private float _flashAlpha;

    /// <summary>The system of the running level (null in menus / during reload).</summary>
    public static FxSystem? Current { get; private set; }

    public FxQuality Quality { get; private set; } = FxQuality.High;
    public int ParticleCount => _sim.Count;

    public override void _EnterTree() => Current = this;

    public override void _ExitTree()
    {
        if (Current == this) Current = null;
    }

    public override void _Ready()
    {
        Name = "Fx";
        ZIndex = 8;
        Quality = FxQuality.Select(OS.GetCmdlineUserArgs(), Engine.GetArchitectureName());
        _sim = new ParticleSim(Quality.MaxParticles);
        _glowLayer = new FxGlowLayer(this);
        AddChild(_glowLayer);

        var layer = new CanvasLayer { Layer = 5, Name = "Flash" };
        _flash = new ColorRect { Color = new Color(1f, 0.96f, 0.85f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _flash.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_flash);
        AddChild(layer);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _sim.Update(dt);
        _flashAlpha = MathF.Max(0f, _flashAlpha - dt * 3.2f);
        _flash.Color = _flash.Color with { A = _flashAlpha };
        QueueRedraw();
        _glowLayer.QueueRedraw();
    }

    /// <summary>Called by GameWorld at the start of each simulated frame: immediate-mode glows are re-submitted by actors.</summary>
    public void BeginFrame() => _glows.Clear();

    // ================================================================= drawing

    private static bool IsAdditive(FxKind k) => k is FxKind.Spark or FxKind.Ember or FxKind.Glow;

    public override void _Draw()
    {
        foreach (ref readonly var p in _sim.Live)
        {
            var kind = (FxKind)p.Kind;
            if (kind == FxKind.Glow || (Quality.Glow && IsAdditive(kind))) continue;
            DrawParticle(this, p);
        }
    }

    internal void DrawAdditive(CanvasItem c)
    {
        if (!Quality.Glow) return;
        foreach (var g in _glows) Toon.Glow(c, g.At, g.Radius, g.Color);
        foreach (ref readonly var p in _sim.Live)
            if (IsAdditive((FxKind)p.Kind)) DrawParticle(c, p);
    }

    private static void DrawParticle(CanvasItem c, in Particle p)
    {
        float t = p.T;
        var pos = new Vector2(p.Position.X, p.Position.Y);
        var col = new Color(p.Color.X, p.Color.Y, p.Color.Z, p.Color.W);
        float size = Mathf.Lerp(p.Size, p.SizeEnd, t);
        switch ((FxKind)p.Kind)
        {
            case FxKind.Dust:
                c.DrawCircle(pos, size, col with { A = col.A * (1f - t) });
                break;
            case FxKind.Smoke:
            {
                float a = col.A * (t < 0.12f ? t / 0.12f : 1f - (t - 0.12f) / 0.88f);
                c.DrawCircle(pos, size + 3f, Palette.Ink with { A = a * 0.75f });
                c.DrawCircle(pos, size, col with { A = a });
                c.DrawCircle(pos + new Vector2(-size * 0.22f, -size * 0.25f), size * 0.55f, col.Lightened(0.2f) with { A = a * 0.8f });
                break;
            }
            case FxKind.Spark:
            {
                var vel = new Vector2(p.Velocity.X, p.Velocity.Y);
                float w = MathF.Max(1f, p.Size * (1f - t));
                c.DrawLine(pos - vel * 0.045f, pos, col with { A = 1f - t * t }, w, true);
                c.DrawCircle(pos, w * 0.7f, new Color(1f, 1f, 0.85f, 1f - t));
                break;
            }
            case FxKind.Ember:
            {
                float flicker = 0.7f + 0.3f * MathF.Sin(p.Age * 40f + p.Seed * 10f);
                c.DrawCircle(pos, size, col with { A = (1f - t) * flicker });
                break;
            }
            case FxKind.Flame:
            {
                // Opaque cartoon flame: white-hot → yellow → orange → deep red, with a thin ink rim.
                var fc = t < 0.3f ? Palette.ExplosionCore.Lerp(Palette.Explosion, t / 0.3f)
                    : t < 0.65f ? Palette.Explosion.Lerp(Palette.Fire, (t - 0.3f) / 0.35f)
                    : Palette.Fire.Lerp(Palette.FireDeep, (t - 0.65f) / 0.35f);
                if (size < 1f) break;
                c.DrawCircle(pos, size + 2.5f, Palette.Ink with { A = 0.8f });
                c.DrawCircle(pos, size, fc);
                break;
            }
            case FxKind.Glow:
                Toon.Glow(c, pos, size, col with { A = col.A * (1f - t) * (1f - t) });
                break;
            case FxKind.Debris:
            {
                float a = t > 0.8f ? (1f - t) / 0.2f : 1f;
                var u = Vector2.FromAngle(p.Rotation) * size;
                var v = u.Orthogonal() * (0.35f + 0.3f * p.Seed);
                ReadOnlySpan<Vector2> quad = [pos - u - v, pos + u - v, pos + u + v, pos - u + v];
                c.SpanColoredPolygon(quad, col with { A = a });
                Toon.Closed(c, quad, Palette.Ink with { A = a }, 2.5f);
                break;
            }
            case FxKind.Star:
            {
                float s = size * MathF.Sqrt(1f - t);
                if (s > 1.5f) Toon.Poly(c, Toon.Star(stackalloc Vector2[10],pos, s, s * 0.42f, p.Rotation), col, 2.5f);
                break;
            }
            case FxKind.Drop:
            {
                float s = size * (1f - t * 0.6f);
                float ang = MathF.Atan2(p.Velocity.Y, p.Velocity.X);
                Toon.Ellipse(c, pos, new Vector2(s * 1.5f, s * 0.8f), col, 2.5f, ang);
                break;
            }
            case FxKind.Ring:
                // Spin carries the stroke width for rings.
                c.DrawArc(pos, size, 0f, Mathf.Tau, 40, col with { A = col.A * (1f - t) }, MathF.Max(1f, p.Spin * (1f - t)), true);
                break;
            case FxKind.Heart:
            {
                float s = size * MathF.Min(1f, Toon.Pop(p.Age, 14f) * 1.0f) * (t > 0.75f ? (1f - t) / 0.25f : 1f);
                if (s < 1f) break;
                var o = pos + new Vector2(MathF.Sin(p.Age * 5f + p.Seed * 6f) * 6f, 0f);
                DrawHeart(c, o, s + 3f, Palette.Ink);
                DrawHeart(c, o, s, col);
                break;
            }
            case FxKind.Confetti:
            {
                float a = t > 0.8f ? (1f - t) / 0.2f : 1f;
                float flip = MathF.Cos(p.Age * 12f + p.Seed * 6f);
                if (MathF.Abs(flip) < 0.15f) flip = flip < 0f ? -0.15f : 0.15f; // never degenerate
                var u = Vector2.FromAngle(p.Rotation) * size;
                var v = u.Orthogonal() * 0.5f * flip;
                c.SpanColoredPolygon([pos - u - v, pos + u - v, pos + u + v, pos - u + v], (flip < 0f ? col.Darkened(0.25f) : col) with { A = a });
                break;
            }
        }
    }

    private static void DrawHeart(CanvasItem c, Vector2 o, float s, Color col)
    {
        c.DrawCircle(o + new Vector2(-s * 0.5f, -s * 0.3f), s * 0.55f, col);
        c.DrawCircle(o + new Vector2(s * 0.5f, -s * 0.3f), s * 0.55f, col);
        c.SpanColoredPolygon([o + new Vector2(-s * 1.02f, -s * 0.1f), o + new Vector2(s * 1.02f, -s * 0.1f), o + new Vector2(0f, s)], col);
    }

    // ================================================================= emitters

    private float R(float a, float b) => _rng.RandfRange(a, b);
    private Vector2 Dir(float angle, float spread) => Vector2.FromAngle(angle + R(-spread, spread));

    public void Emit(FxKind kind, Vector2 at, Vector2 vel, float life, float size, float sizeEnd, Color color,
        float gravity = 0f, float drag = 0f, float spin = 0f)
    {
        _sim.Emit(new Particle
        {
            Kind = (int)kind,
            Position = new(at.X, at.Y),
            Velocity = new(vel.X, vel.Y),
            Life = life,
            Size = size,
            SizeEnd = sizeEnd,
            Color = new NVec4(color.R, color.G, color.B, color.A),
            Gravity = gravity,
            Drag = drag,
            Spin = spin,
            Rotation = kind == FxKind.Ring ? 0f : R(0f, Mathf.Tau),
            Seed = _rng.Randf(),
        });
    }

    /// <summary>Immediate-mode halo, re-submitted every simulated frame by the emitter (fuses, pickups).</summary>
    public void Glow(Vector2 at, float radius, Color color)
    {
        if (Quality.Glow) _glows.Add((at, radius, color));
    }

    public void Flash(float alpha)
    {
        if (Quality.ScreenFlash) _flashAlpha = MathF.Max(_flashAlpha, alpha);
    }

    public void Ring(Vector2 at, float from, float to, Color color, float width = 8f, float life = 0.25f) =>
        Emit(FxKind.Ring, at, Vector2.Zero, life, from, to, color, spin: width);

    /// <summary>Dust kicked from the ground. <paramref name="dirX"/> is the horizontal bias (-1..1).</summary>
    public void Dust(Vector2 at, int count, float dirX = 0f, float power = 1f)
    {
        for (int i = Quality.Scale(count); i > 0; i--)
        {
            var vel = new Vector2(dirX * R(50f, 170f) + R(-45f, 45f), R(-95f, -20f)) * power;
            Emit(FxKind.Dust, at + new Vector2(R(-8f, 8f), R(-5f, 0f)), vel, R(0.3f, 0.6f), R(5f, 9f) * power, R(13f, 22f) * power,
                Palette.Dust with { A = 0.62f }, gravity: -50f, drag: 3f);
        }
    }

    public void LandPuff(Vector2 at, float strength)
    {
        for (int side = -1; side <= 1; side += 2)
            for (int i = Quality.Scale(5); i > 0; i--)
            {
                var vel = new Vector2(side * R(110f, 300f) * strength, R(-70f, -8f));
                Emit(FxKind.Dust, at + new Vector2(side * R(4f, 16f), R(-4f, 0f)), vel, R(0.3f, 0.55f), R(6f, 10f), R(14f, 24f) * (0.6f + strength * 0.6f),
                    Palette.Dust with { A = 0.65f }, gravity: -60f, drag: 4.5f);
            }
    }

    public void AirRing(Vector2 at)
    {
        Ring(at, 12f, 62f, Palette.White with { A = 0.9f }, 7f, 0.3f);
        for (int i = Quality.Scale(6); i > 0; i--)
            Emit(FxKind.Dust, at, Dir(Mathf.Pi / 2f, 1.2f) * R(60f, 180f), R(0.25f, 0.4f), R(4f, 7f), R(9f, 14f), Palette.White with { A = 0.7f }, drag: 3f);
    }

    /// <summary>Hit sparks: ring + star pop + streaks thrown along <paramref name="dir"/>.</summary>
    public void Impact(Vector2 at, Vector2 dir, Color color, float power = 1f)
    {
        Ring(at, 10f, 74f * power, Palette.White, 9f, 0.22f);
        Emit(FxKind.Star, at, Vector2.Zero, 0.2f, 40f * power, 40f * power, Palette.White);
        Emit(FxKind.Glow, at, Vector2.Zero, 0.25f, 120f * power, 160f * power, color with { A = 0.7f });
        float ang = dir.Angle();
        for (int i = Quality.Scale(12); i > 0; i--)
            Emit(FxKind.Spark, at, Dir(ang, 1.0f) * R(380f, 950f) * power, R(0.18f, 0.42f), R(4f, 7f), 0f,
                i % 2 == 0 ? Palette.Spark : color, gravity: 900f, drag: 2f);
        for (int i = Quality.Scale(4); i > 0; i--)
            Emit(FxKind.Star, at, Dir(ang, 1.3f) * R(180f, 420f) * power, R(0.3f, 0.5f), R(8f, 13f), 0f, Palette.Spark, gravity: 500f, drag: 2.5f, spin: R(-8f, 8f));
    }

    public void Explosion(Vector2 at, float radius, Color debris)
    {
        Flash(0.3f);
        Emit(FxKind.Glow, at, Vector2.Zero, 0.55f, radius * 2.4f, radius * 3f, Palette.Fire with { A = 0.9f });
        for (int i = Quality.Scale(28); i > 0; i--)
            Emit(FxKind.Spark, at, Dir(R(0f, Mathf.Tau), 0f) * R(2.2f, 5.5f) * radius, R(0.3f, 0.75f), R(4f, 8f), 0f,
                i % 3 == 0 ? Palette.ExplosionCore : Palette.Explosion, gravity: 1100f, drag: 1.8f);
        for (int i = Quality.Scale(22); i > 0; i--)
        {
            var d = Dir(R(0f, Mathf.Tau), 0f);
            Emit(FxKind.Ember, at + d * R(0f, radius * 0.5f), d * R(0.6f, 1.8f) * radius + new Vector2(0f, -R(60f, 220f)), R(0.6f, 1.4f), R(3f, 6f), 1f,
                i % 2 == 0 ? Palette.Fire : Palette.Spark, gravity: 260f, drag: 1.3f);
        }

        for (int i = Quality.Scale(14); i > 0; i--)
        {
            var d = Dir(R(0f, Mathf.Tau), 0f);
            float s = radius * R(0.13f, 0.22f);
            Emit(FxKind.Smoke, at + d * R(0f, radius * 0.45f), d * R(50f, 190f) + new Vector2(0f, -R(40f, 130f)), R(0.9f, 1.7f), s, s * 1.9f,
                Palette.SmokeDark.Lerp(Palette.Smoke, _rng.Randf()) with { A = 0.85f }, gravity: -70f, drag: 1.7f);
        }

        for (int i = Quality.Scale(14); i > 0; i--)
        {
            // Fire billowing sideways at the foot of the mushroom.
            float side = i % 2 == 0 ? 1f : -1f;
            float fs = radius * R(0.1f, 0.17f);
            Emit(FxKind.Flame, at + new Vector2(side * R(0f, radius * 0.3f), radius * R(0.1f, 0.35f)), new Vector2(side * R(1.2f, 3.2f) * radius, -R(20f, 120f)),
                R(0.45f, 0.85f), fs, fs * 0.25f, Palette.Fire, drag: 4f);
        }

        for (int i = Quality.Scale(10); i > 0; i--)
            Emit(FxKind.Debris, at, Dir(-Mathf.Pi / 2f, 1.35f) * R(500f, 1150f), R(0.7f, 1.2f), R(9f, 17f), 6f,
                i % 3 == 0 ? debris.Darkened(0.3f) : debris, gravity: 1900f, drag: 0.3f, spin: R(-14f, 14f));
    }

    // Continuous emitters run at a rate, not "N per tick" (spec 011, PF-15): same look at any physics tick rate.
    // Values match the former per-tick emission at 60 Hz.
    public const float FuseSparksPerSecond = 60f;
    public const float TrailFlamesPerSecond = 120f;
    public const float TrailSmokePerSecond = 30f;
    public const float TrailSparksPerSecond = 24f;

    /// <summary>A continuous rate scaled by the effect budget (VP-07).</summary>
    public float Rate(float perSecond) => perSecond * Quality.EmitScale;

    /// <summary>Flame streak + smoke left behind a batted Chat-Bombe. Counts come from the caller's <c>RateEmitter</c>s.</summary>
    public void FireTrail(Vector2 at, Vector2 velocity, int flames, int smoke, int sparks)
    {
        var back = -velocity.Normalized();
        for (int i = flames; i > 0; i--)
            Emit(FxKind.Flame, at + back * R(8f, 26f) + new Vector2(R(-6f, 6f), R(-6f, 6f)), back * R(40f, 160f) + new Vector2(0f, -R(10f, 50f)),
                R(0.22f, 0.4f), R(11f, 16f), 2f, Palette.Fire, drag: 2f);
        for (int i = smoke; i > 0; i--)
        {
            float s = R(9f, 14f);
            Emit(FxKind.Smoke, at + back * 30f, back * R(20f, 60f) + new Vector2(0f, -R(20f, 50f)), R(0.8f, 1.3f), s, s * 2.1f,
                Palette.Smoke with { A = 0.75f }, gravity: -30f, drag: 1.5f);
        }

        for (int i = sparks; i > 0; i--)
            Emit(FxKind.Spark, at, back.Rotated(R(-0.8f, 0.8f)) * R(150f, 400f), R(0.2f, 0.4f), 4f, 0f, Palette.Spark, gravity: 700f);
    }

    /// <summary>Fuse sparks; <paramref name="count"/> is already budgeted (from a <c>RateEmitter</c> fed with <see cref="Rate"/>).</summary>
    public void FuseSparks(Vector2 at, int count)
    {
        for (int i = count; i > 0; i--)
            Emit(FxKind.Spark, at, Dir(-Mathf.Pi / 2f, 1.5f) * R(120f, 360f), R(0.16f, 0.36f), R(3f, 4.5f), 0f,
                _rng.Randf() < 0.5f ? Palette.Spark : Palette.SparkHot, gravity: 950f);
    }

    public void Drops(Vector2 at, Color color, int count, float power = 1f, float spread = 0.7f)
    {
        for (int i = Quality.Scale(count); i > 0; i--)
            Emit(FxKind.Drop, at + new Vector2(R(-10f, 10f), 0f), Dir(-Mathf.Pi / 2f, spread) * R(280f, 760f) * power, R(0.45f, 0.9f), R(5f, 9f), 3f,
                color, gravity: 1500f);
    }

    public void Sweat(Vector2 at, int dirX) =>
        Emit(FxKind.Drop, at, new Vector2(dirX * R(110f, 230f), R(-280f, -140f)), 0.42f, 5f, 3f, Palette.Water, gravity: 1100f);

    public void Hearts(Vector2 at, int count = 1)
    {
        for (int i = 0; i < count; i++)
            Emit(FxKind.Heart, at + new Vector2(R(-18f, 18f), R(-6f, 6f)), new Vector2(R(-25f, 25f), R(-95f, -60f)), R(0.9f, 1.3f), R(9f, 13f), 0f, Palette.Heart, gravity: -15f);
    }

    public void Sparkle(Vector2 at, Color color, int count)
    {
        Ring(at, 10f, 48f, color, 5f);
        Emit(FxKind.Glow, at, Vector2.Zero, 0.3f, 70f, 110f, color with { A = 0.6f });
        for (int i = Quality.Scale(count); i > 0; i--)
            Emit(FxKind.Star, at, Dir(R(0f, Mathf.Tau), 0f) * R(120f, 340f), R(0.3f, 0.55f), R(8f, 13f), 0f, i % 2 == 0 ? color : Palette.White,
                gravity: 200f, drag: 4f, spin: R(-6f, 6f));
    }

    public void Confetti(Vector2 at, int count)
    {
        for (int i = Quality.Scale(count); i > 0; i--)
            Emit(FxKind.Confetti, at, Dir(-Mathf.Pi / 2f, 0.9f) * R(350f, 950f), R(1.2f, 2.1f), R(6f, 10f), 6f,
                ConfettiColors[_rng.RandiRange(0, ConfettiColors.Length - 1)], gravity: 900f, drag: 2.2f, spin: R(-9f, 9f));
    }

    public void Smoke(Vector2 at, int count, float scale = 1f)
    {
        for (int i = Quality.Scale(count); i > 0; i--)
        {
            float s = R(8f, 13f) * scale;
            Emit(FxKind.Smoke, at + new Vector2(R(-6f, 6f), R(-6f, 6f)), new Vector2(R(-30f, 30f), R(-70f, -25f)), R(0.5f, 0.9f), s, s * 2f,
                Palette.Smoke with { A = 0.7f }, gravity: -40f, drag: 1.5f);
        }
    }
}
