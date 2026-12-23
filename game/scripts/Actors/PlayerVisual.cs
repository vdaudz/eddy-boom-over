using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Magic;
using EddyBoomOver.Core.Player;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Core.Timing;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.Actors;

/// <summary>
/// Procedural cartoon drawing of the Petit Barbare: horned golden helmet, purple tunic,
/// spiked bat. States: idle, run, jump, double jump (flip), swing, defuse, climb, deaths.
/// Drawn facing right with the feet at (0,0); mirrored for Facing = -1.
/// </summary>
public partial class PlayerVisual : Node2D
{
    private readonly PlayerNode _p;
    private float _time;
    private float _runPhase;
    private float _flip;          // double-jump spin, 1 -> 0
    private readonly Spring _squash = new(420f, 20f); // > 0 stretch, < 0 squash
    private float _lean;          // smoothed forward lean (rad, local space)
    private float _blinkIn = 2f;  // seconds before the next blink
    private int _blinkCount;
    private int _step;
    private float? _groundBelow;  // shadow distance below the feet, for the frame being drawn
    private float? _groundY;      // world Y of the ground under the feet at the last tick
    private float _respawnPop;    // 1 -> 0
    private float _defuseT = -1f;
    private DeathCause? _death;
    private float _deathT;
    private float _formScale = 1f;  // Mini potion (spec 016)
    private float _magicT;          // item shown in hand after a use, 1 -> 0
    private MagicItemKind _magicKind;
    private Func<Color, Color> _tint = c => c;
    private TickBlend _velocity;  // body velocity at the last two physics ticks (PF-10)
    private Vector2 _v;           // velocity blended for the frame being drawn
    private TickBlend _feet;      // feet position at the last two ticks: the drawn body sits at the blend

    public PlayerVisual(PlayerNode player)
    {
        _p = player;
        Name = "Visual";
    }

    public bool Invulnerable { get; set; }

    /// <summary>Set by the world during hit-stop: the animation freezes with the simulation (VP-03).</summary>
    public bool Frozen { get; set; }

    /// <summary>Double-jump spin progress, 1 -> 0. Exposed for the PF-10 self test.</summary>
    internal float FlipProgress => _flip;

    public override void _Ready()
    {
        _velocity.Reset(_p.Velocity.ToNumerics());
        _feet.Reset(_p.GlobalPosition.ToNumerics());
    }

    private static FxSystem? Fx => FxSystem.Current;

    public void OnSwing() => _squash.Kick(1.6f);

    public void OnJump(JumpKind kind)
    {
        _squash.Kick(4.5f);
        if (kind == JumpKind.Air)
        {
            _flip = 1f;
            Fx?.AirRing(_p.GlobalPosition + new Vector2(0f, -6f));
        }
        else
        {
            Fx?.Dust(_p.GlobalPosition, 6, 0f, 0.9f);
        }
    }

    /// <summary>Landing squash + dust, scaled by the fall speed (px/s).</summary>
    public void OnLand(float fallSpeed)
    {
        float strength = Mathf.Clamp(fallSpeed / 1100f, 0.25f, 1f);
        _squash.Kick(-7.5f * strength);
        Fx?.LandPuff(_p.GlobalPosition, strength);
    }

    /// <summary>The flask or wand appears in the hero's hand for a moment.</summary>
    public void OnMagic(MagicItemKind kind)
    {
        _magicKind = kind;
        _magicT = 1f;
        _squash.Kick(3f);
    }

    public void OnDefuse()
    {
        _defuseT = 0f;
        _squash.Kick(-2f);
    }

    public void OnDeath(DeathCause cause)
    {
        _death = cause;
        _deathT = 0f;
    }

    public void OnRespawn()
    {
        _death = null;
        _respawnPop = 1f;
        _flip = 0f;
        _defuseT = -1f;
        _squash.Reset();
        _lean = 0f;
        _velocity.Reset(System.Numerics.Vector2.Zero);
        _feet.Reset(_p.GlobalPosition.ToNumerics());
        Fx?.Sparkle(_p.GlobalPosition + new Vector2(0f, -50f), Palette.White, 8);
    }

    /// <summary>
    /// Physics tick: samples the body state only. The animation itself advances per rendered frame
    /// (<see cref="_Process"/>), so squash, spin and run cycle stay as smooth as the interpolated transform (PF-10).
    /// </summary>
    public void Tick(float dt)
    {
        var feet = _p.GlobalPosition.ToNumerics();
        if (System.Numerics.Vector2.DistanceSquared(feet, _feet.Current) > 200f * 200f) _feet.Reset(feet); // teleport
        else _feet.Push(feet);
        _velocity.Push(_p.Velocity.ToNumerics());
        _groundY = _death is null ? feet.Y + _p.Ground.Distance() - 30f : null;
    }

    public override void _Process(double delta)
    {
        float f = (float)Engine.GetPhysicsInterpolationFraction();
        _v = _velocity.At(f).ToGodot();
        // The ground stays put in the world: measure it from the drawn (interpolated) feet, not the last tick.
        _groundBelow = _groundY - _feet.At(f).Y;
        if (!Frozen) Animate((float)delta);
        QueueRedraw();
    }

    private void Animate(float dt)
    {
        _time += dt;
        float speed = MathF.Abs(_v.X);
        if (_p.Motor.IsClimbing) _runPhase += MathF.Abs(_v.Y) * dt * 0.045f;
        else _runPhase += speed * dt * 0.032f;
        _flip = MathF.Max(0f, _flip - dt * 3.2f);
        _squash.Update(dt);
        _magicT = MathF.Max(0f, _magicT - dt * 1.8f);
        _formScale = Mathf.Lerp(_formScale, _p.Magic.Active == MagicEffect.Mini ? 0.52f : 1f, 1f - MathF.Exp(-dt * 14f));

        bool onFloor = _p.IsOnFloor();
        bool alive = _death is null;
        float leanTarget = alive && !_p.Motor.IsClimbing ? Mathf.Clamp(_v.X * _p.Facing / 420f, -1f, 1f) * (onFloor ? 0.1f : 0.06f) : 0f;
        _lean = Mathf.Lerp(_lean, leanTarget, 1f - MathF.Exp(-dt * 12f));

        _blinkIn -= dt;
        if (_blinkIn < -0.11f) _blinkIn = 1.6f + 3.2f * Toon.Hash(++_blinkCount, 7);

        // Footstep dust: one small puff each time a foot plants.
        int step = (int)MathF.Floor(_runPhase / MathF.PI);
        if (step != _step)
        {
            _step = step;
            if (alive && onFloor && speed > 200f) Fx?.Dust(_p.GlobalPosition + new Vector2(-_p.Facing * 10f, 0f), 2, -_p.Facing, 0.75f);
        }

        _respawnPop = MathF.Max(0f, _respawnPop - dt * 4f);
        if (_defuseT >= 0f)
        {
            _defuseT += dt;
            if (_defuseT > PlayerNode.DefuseDuration) _defuseT = -1f;
        }

        if (_death is not null) _deathT += dt;
        Modulate = Invulnerable && _death is null && (int)(_time * 14f) % 2 == 0 ? new Color(1, 1, 1, 0.35f) : Colors.White;
    }

    public override void _Draw()
    {
        if (_death is { } cause)
        {
            DrawDeath(cause);
            return;
        }

        _tint = c => c;
        int f = _p.Facing;
        var v = _v;
        bool onFloor = _p.IsOnFloor();
        float sx = 1f, sy = 1f;
        if (!onFloor && !_p.Motor.IsClimbing)
        {
            float k = Mathf.Clamp(-v.Y / 1000f, -1f, 1f);
            sy = 1f + 0.08f * k;
            sx = 1f - 0.06f * k;
        }

        float q = Mathf.Clamp(_squash.Value, -0.32f, 0.3f);
        sy *= 1f + q;
        sx *= 1f - q * 0.8f;
        bool running = onFloor && MathF.Abs(v.X) > 30f;
        if (onFloor && !running) sy *= 1f + 0.018f * MathF.Sin(_time * 4f);
        float bob = running ? -MathF.Abs(MathF.Sin(_runPhase)) * 3.5f : Cheering ? -MathF.Abs(MathF.Sin(_time * 7f)) * 14f : 0f;
        float pop = 1f + 0.4f * _respawnPop * MathF.Sin(_respawnPop * MathF.PI);
        float lean = _lean + (_p.Swing.IsSwinging ? 0.13f * MathF.Sin(_p.Swing.Progress * MathF.PI) : 0f);

        // Contact shadow: shrinks and fades with the height above the ground.
        if (_groundBelow is { } gd && gd < 380f)
        {
            float h = Mathf.Clamp(gd / 380f, 0f, 1f);
            Toon.GroundShadow(this, new Vector2(0f, MathF.Max(0f, gd) + 2f), 40f * (1f - 0.55f * h), 0.4f * (1f - 0.75f * h));
        }

        // Applied in order: double-jump flip around the belly, run bob, lean around the feet, squash, mirror.
        float spin = _flip > 0f ? Mathf.Tau * (1f - _flip) : 0f;
        var pivot = new Vector2(0f, -55f);
        var xf = Transform2D.Identity.Translated(-pivot).Rotated(spin).Translated(pivot + new Vector2(0f, bob))
            .Rotated(_flip > 0f ? 0f : lean).Scaled(new Vector2(sx * f * pop, sy * pop) * _formScale);
        DrawSetTransformMatrix(xf);
        if (_p.Magic.IsMonster) DrawMonster(onFloor, running);
        else DrawBody(onFloor);
        if (_magicT > 0f) MagicArt.Draw(this, _magicKind, new Vector2(34f, -92f - 14f * MathF.Sin(_magicT * MathF.PI)), 0.85f * MathF.Min(1f, _magicT * 5f));
        DrawSetTransformMatrix(Transform2D.Identity);
        DrawPotionAura();

        if (_respawnPop > 0f)
        {
            DrawArc(new Vector2(0f, -50f), 40f + 80f * (1f - _respawnPop), 0f, Mathf.Tau, 32, Palette.White with { A = _respawnPop }, 6f, true);
        }
    }

    /// <summary>MG-08: purple monster still wearing the golden helmet.</summary>
    private void DrawMonster(bool onFloor, bool running)
    {
        float s = running ? MathF.Sin(_runPhase) : 0f;
        float up = onFloor ? 0f : -36f;
        MonsterArt.Draw(this, Palette.Tunic.Lightened(0.12f), _time, running ? _runPhase : 0f, 0.55f + 0.45f * MathF.Sin(_time * 9f),
            new Vector2(1f, 0f), new Vector2(-48f + 8f * s, -44f + up), new Vector2(52f - 8f * s, -50f + up));
        DrawHorn(new Vector2(-24f, -98f), -1f);
        DrawHorn(new Vector2(24f, -98f), 1f);
        Toon.Poly(this, [new(-26f, -94f), new(-20f, -112f), new(0f, -120f), new(20f, -112f), new(26f, -94f)], Palette.Helmet, 2.8f);
        DrawLine(new Vector2(-25f, -96f), new Vector2(25f, -96f), Palette.HelmetDark, 6f, true);
    }

    private void DrawPotionAura()
    {
        switch (_p.Magic.Active)
        {
            case MagicEffect.Dizzy:
                Span<Vector2> star = stackalloc Vector2[10];
                for (int i = 0; i < 4; i++)
                {
                    float a = _time * 6f + i * Mathf.Tau / 4f;
                    Toon.Poly(this, Toon.Star(star, new Vector2(Mathf.Cos(a) * 38f, -134f + Mathf.Sin(a) * 9f), 9f, 4f), MagicArt.Magenta, 2f);
                }

                break;
            case MagicEffect.Feather:
                for (int side = -1; side <= 1; side += 2)
                {
                    float flap = 14f * MathF.Sin(_time * (_p.IsOnFloor() ? 4f : 16f));
                    var o = new Vector2(side * 16f, -66f);
                    for (int i = 0; i < 3; i++)
                        Toon.Stroke(this, o, o + new Vector2(side * (34f - i * 6f), -20f + i * 13f - flap), 9f, Palette.White, 2f);
                }

                break;
            case MagicEffect.Turbo when MathF.Abs(_v.X) > 100f:
                for (int i = 0; i < 4; i++)
                {
                    float len = 40f + 40f * Toon.Hash(i, (int)(_time * 20f));
                    float x = -MathF.Sign(_v.X) * 34f, y = -18f - i * 22f;
                    DrawLine(new Vector2(x, y), new Vector2(x - MathF.Sign(_v.X) * len, y), Palette.Spark, 4f, true);
                }

                break;
        }
    }

    private Color C(Color c) => _tint(c);

    /// <summary>Victory pose once the level is complete: bat raised, little hops.</summary>
    private bool Cheering => _p.IsLocked && _death is null && _p.IsOnFloor();

    private void DrawBody(bool onFloor)
    {
        var v = _v;
        bool climbing = _p.Motor.IsClimbing;
        bool running = onFloor && MathF.Abs(v.X) > 30f;
        bool defusing = _defuseT >= 0f;
        bool swinging = _p.Swing.IsSwinging;
        float s = MathF.Sin(_runPhase);
        float flail = MathF.Sin(_time * 18f);

        // --- Back arm (behind everything): counter-swings while running ---
        var backShoulder = new Vector2(-7f, -61f);
        if (!climbing)
        {
            Vector2 backHand;
            if (!onFloor) backHand = backShoulder + (v.Y < 0f ? new Vector2(-16f, -8f) : new Vector2(-18f, -16f + 3f * flail));
            else if (running) backHand = backShoulder + new Vector2(-s * 15f - 4f, 17f - MathF.Abs(s) * 4f);
            else if (Cheering) backHand = backShoulder + new Vector2(-16f, -20f + 3f * MathF.Sin(_time * 11f));
            else backHand = backShoulder + new Vector2(-7f, 19f + 0.8f * MathF.Sin(_time * 4f));
            Toon.Stroke(this, backShoulder, backHand, 7.6f, C(Palette.Skin.Darkened(0.12f)), 2.2f);
            Toon.Circle(this, backHand, 5.6f, C(Palette.Skin.Darkened(0.12f)), 2.0f);
        }

        // --- Backpack (rounded leather pack with flap & strap, fine ink) ---
        float pack = running ? 2f * MathF.Cos(_runPhase * 2f) : 0f;
        ReadOnlySpan<Vector2> packBody =
        [
            new(-26f, -69f + pack), new(-11f, -72f + pack), new(-10f, -43f + pack),
            new(-24f, -42f + pack), new(-29f, -52f + pack),
        ];
        this.SpanColoredPolygon(packBody, C(Palette.Leather));
        this.SpanColoredPolygon([new(-29f, -52f + pack), new(-24f, -42f + pack), new(-10f, -43f + pack), new(-10f, -52f + pack)], C(Palette.BatDark with { A = 0.6f }));
        ReadOnlySpan<Vector2> flap = [new(-27f, -69f + pack), new(-11f, -72f + pack), new(-11f, -57f + pack), new(-26f, -56f + pack)];
        Toon.Poly(this, flap, C(Palette.Leather.Lightened(0.08f)), 2.0f);
        Toon.Rect(this, new Rect2(-22f, -59f + pack, 6f, 6f), C(Palette.Gold), 1.6f);
        Toon.Closed(this, packBody, Palette.Ink, 2.4f);

        // --- Legs: two bones with a knee, leather boots + fluffy fur cuffs ---
        for (int leg = -1; leg <= 1; leg += 2)
        {
            var hip = new Vector2(leg * 7f, -36f);
            Vector2 foot;
            float tilt = 0f;
            if (climbing) foot = hip + new Vector2(leg * 4f + 5f, 30f - 12f * MathF.Max(0f, s * leg));
            else if (!onFloor)
            {
                if (v.Y < 0f) foot = hip + (leg > 0 ? new Vector2(14f, 16f) : new Vector2(-12f, 30f));
                else foot = hip + new Vector2(leg * 15f + 2f * flail * leg, 31f);
                tilt = leg > 0 ? -0.35f : 0.5f;
            }
            else if (running)
            {
                float ph = _runPhase + (leg > 0 ? 0f : MathF.PI);
                float lift = MathF.Max(0f, MathF.Cos(ph));
                foot = hip + new Vector2(MathF.Sin(ph) * 21f, 34f - lift * 14f);
                tilt = lift * 0.5f - MathF.Max(0f, MathF.Sin(ph)) * 0.25f;
            }
            else foot = hip + new Vector2(leg * 4f, 34f);

            var col = C(leg < 0 ? Palette.Pants.Darkened(0.22f) : Palette.Pants);
            var knee = Knee(hip, foot);
            Toon.TaperedStroke(this, [hip, knee, foot], 11f, 8.6f, col, col.Lightened(0.14f), col.Darkened(0.22f), 2.2f);

            var boot = C(leg < 0 ? Palette.Boots.Darkened(0.16f) : Palette.Boots);
            Toon.ShadedEllipse(this, foot + new Vector2(5f, -3f).Rotated(tilt), new Vector2(12.6f, 7.2f), boot, 2.2f, tilt, 1f, 0.22f);
            var furCol = C(leg < 0 ? Palette.FurTrimShade : Palette.FurTrim);
            var cuff = foot + new Vector2(0f, -8.5f).Rotated(tilt);
            for (int l = -1; l <= 1; l++)
                Toon.Circle(this, cuff + new Vector2(l * 5f, MathF.Abs(l) * 1.1f).Rotated(tilt), 4.2f, furCol, 1.8f);
            DrawLine(cuff + new Vector2(-5.5f, 0.5f).Rotated(tilt), cuff + new Vector2(5.5f, 0.5f).Rotated(tilt), furCol, 3.8f, true);
        }

        // --- Tunic with organic torn hem, shaded folds, subtle fur trim, and golden buckle belt ---
        ReadOnlySpan<Vector2> tunic =
        [
            new(-15f, -68f), new(15f, -68f), new(18.5f, -44f), new(20f, -35f),
            new(14.5f, -29.5f), new(9f, -34f), new(3.5f, -28f), new(-2.5f, -34.5f),
            new(-8.5f, -29f), new(-14f, -34f), new(-19.5f, -35f), new(-18f, -45f),
        ];
        this.SpanColoredPolygon(tunic, C(Palette.Tunic));
        this.SpanColoredPolygon([new(-15f, -68f), new(-4f, -68f), new(-6f, -44f), new(-2.5f, -34.5f), new(-8.5f, -29f), new(-14f, -34f), new(-19.5f, -35f), new(-18f, -45f)], C(Palette.TunicDark));
        this.SpanColoredPolygon([new(8f, -66f), new(14f, -66f), new(17.5f, -44f), new(12f, -44f)], C(Palette.Tunic.Lightened(0.22f)));
        DrawLine(new Vector2(-4f, -42f), new Vector2(-6f, -33f), C(Palette.TunicDark), 1.8f, true);
        DrawLine(new Vector2(6f, -42f), new Vector2(8f, -32f), C(Palette.TunicDark), 1.8f, true);
        Toon.Closed(this, tunic, Palette.Ink, 2.5f);

        for (int i = 0; i < 4; i++)
            Toon.Circle(this, new Vector2(-11f + i * 7.4f, -66f + MathF.Abs(i - 1.5f) * 0.8f), 4.4f, C(Palette.FurTrim), 1.7f);

        Toon.Stroke(this, new Vector2(-12f, -66f), new Vector2(13f, -46f), 5f, C(Palette.Leather), 1.6f);
        Toon.Rect(this, new Rect2(-18f, -49f, 36f, 7.5f), C(Palette.Leather), 2.0f);
        Toon.Rect(this, new Rect2(-3.5f, -50.5f, 9f, 10f), C(Palette.Gold), 1.8f);
        Toon.Glint(this, new Vector2(-1.5f, -48.5f), new Vector2(3.5f, -48.5f), 1.5f, 0.72f);

        // --- Front arm + bat (held forward & ready, matching target image!) ---
        var shoulder = new Vector2(5f, -62f);
        if (climbing)
        {
            DrawBat(new Vector2(-14f, -60f), -2.5f);
            Toon.TaperedStroke(this, [shoulder, new Vector2(10f, -104f + 10f * s)], 9f, 7.2f, C(Palette.Skin), null, C(Palette.SkinShade), 2.2f);
            Toon.TaperedStroke(this, [new Vector2(-6f, -62f), new Vector2(-6f, -104f - 10f * s)], 9f, 7.2f, C(Palette.Skin), null, C(Palette.SkinShade), 2.2f);
        }
        else if (defusing)
        {
            DrawBat(new Vector2(-14f, -60f), -2.5f);
            float snip = MathF.Abs(MathF.Sin(_defuseT * 30f));
            var hand = new Vector2(30f, -48f);
            Toon.TaperedStroke(this, [shoulder, shoulder.Lerp(hand, 0.5f) + new Vector2(-2f, 4f), hand], 9f, 7.2f, C(Palette.Skin), null, C(Palette.SkinShade), 2.2f);
            Toon.Poly(this, [hand + new Vector2(0, -3), hand + new Vector2(26f, -8f - 6f * snip), hand + new Vector2(26f, -2f)], Palette.Metal, 2.0f);
            Toon.Poly(this, [hand + new Vector2(0, 3), hand + new Vector2(26f, 8f + 6f * snip), hand + new Vector2(26f, 2f)], Palette.Metal, 2.0f);
            Toon.Glint(this, hand + new Vector2(8f, -4f), hand + new Vector2(20f, -6f - 4f * snip), 1.6f);
            Toon.Stroke(this, hand, hand + new Vector2(-12f, 12f), 5.6f, Palette.TntRed, 2.0f);
            Toon.Circle(this, hand, 6.2f, C(Palette.Skin), 2.0f);
        }
        else
        {
            float angle = BatAngle(onFloor, running, s);
            var dir = Vector2.FromAngle(angle);
            var armDir = swinging ? dir : Vector2.FromAngle(Mathf.Lerp(-0.35f, angle, 0.35f));
            var hand = shoulder + armDir * 22f;
            if (swinging) DrawSwingSmear(shoulder, angle);
            Toon.TaperedStroke(this, [shoulder, shoulder.Lerp(hand, 0.5f) + new Vector2(-2f, 3f), hand], 9f, 7.2f, C(Palette.Skin), null, C(Palette.SkinShade), 2.2f);
            var wrist = shoulder.Lerp(hand, 0.72f);
            var perp = armDir.Orthogonal() * 4.8f;
            Toon.Stroke(this, wrist - perp, wrist + perp, 4.5f, C(Palette.Leather), 1.6f);
            DrawBat(hand, angle);
            Toon.Circle(this, hand, 6.2f, C(Palette.Skin), 2.0f);
            Toon.Circle(this, hand + dir.Orthogonal() * -3.8f, 2.8f, C(Palette.Skin), 1.5f);
        }

        // --- Head (clean readable 3/4 BD proportions, fine ink) ---
        var ho = new Vector2(running ? 1.5f * MathF.Cos(_runPhase * 2f) : 0f, !onFloor && !climbing ? Mathf.Clamp(v.Y / 500f, -2f, 3f) : 0f);

        DrawHairTufts(ho);

        // Left ear behind cheek.
        Toon.ShadedEllipse(this, ho + new Vector2(-18f, -83f), new Vector2(5.2f, 6.2f), C(Palette.Skin), 2.0f, -0.2f, 1f, 0.2f);
        DrawArc(ho + new Vector2(-18f, -83f), 2.5f, 0.4f, 2.7f, 6, C(Palette.SkinShade), 1.5f, true);

        ReadOnlySpan<Vector2> headPts =
        [
            ho + new Vector2(-19f, -98f), ho + new Vector2(24f, -98f), ho + new Vector2(27f, -86f),
            ho + new Vector2(25.5f, -72f), ho + new Vector2(16.5f, -63f), ho + new Vector2(2f, -63f),
            ho + new Vector2(-13f, -67f), ho + new Vector2(-20f, -78f),
        ];
        this.SpanColoredPolygon(headPts, C(Palette.Skin));
        this.SpanColoredPolygon([ho + new Vector2(-19f, -98f), ho + new Vector2(-5f, -98f), ho + new Vector2(-9f, -76f), ho + new Vector2(2f, -63f), ho + new Vector2(-13f, -67f), ho + new Vector2(-20f, -78f)], C(Palette.SkinShade with { A = 0.72f }));
        this.SpanColoredPolygon([ho + new Vector2(-19f, -98f), ho + new Vector2(25f, -98f), ho + new Vector2(26f, -91.5f), ho + new Vector2(-19f, -91.5f)], C(Palette.SkinShade with { A = 0.65f }));
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[10],ho + new Vector2(17.5f, -72f), new Vector2(5.2f, 3f)), C(Palette.SkinBlush with { A = 0.48f }));
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[10],ho + new Vector2(-4f, -72f), new Vector2(4.6f, 2.8f)), C(Palette.SkinBlush with { A = 0.42f }));
        Toon.Closed(this, headPts, Palette.Ink, 2.5f);

        Toon.ShadedEllipse(this, ho + new Vector2(25.5f, -78.5f), new Vector2(4.6f, 3.8f), C(Palette.Skin), 1.9f, 0f, 1f, 0.16f);

        // Messy brown hair bangs peeking cleanly at the temples.
        Toon.Poly(this, [ho + new Vector2(-20f, -95f), ho + new Vector2(-12f, -95f), ho + new Vector2(-14f, -86f), ho + new Vector2(-21.5f, -88.5f)], C(Palette.Hair), 1.8f);
        Toon.Poly(this, [ho + new Vector2(-12f, -95f), ho + new Vector2(-6f, -95f), ho + new Vector2(-8.5f, -90f)], C(Palette.HairDark), 1.5f);

        // Crisp expressive cartoon eyes with fine ink outlines.
        Vector2 look = new(1f, 0f);
        if (!onFloor && v.Y > 300f) look = new Vector2(0.5f, 0.9f);
        else if (climbing) look = new Vector2(0.2f, -0.9f);
        else if (swinging) look = new Vector2(1f, 0.2f);
        var e1 = ho + new Vector2(6.5f, -83.5f);
        var e2 = ho + new Vector2(19.5f, -82.5f);
        bool blink = _blinkIn < 0f && !swinging;
        float pupilScale = swinging || defusing || (!onFloor && v.Y > 300f) ? 0.28f : 0.36f;
        if (blink)
        {
            DrawArc(e1 + new Vector2(0f, -3f), 8f, 0.35f, Mathf.Pi - 0.35f, 8, Palette.Ink, 2.6f, true);
            DrawArc(e2 + new Vector2(0f, -3f), 7f, 0.35f, Mathf.Pi - 0.35f, 8, Palette.Ink, 2.6f, true);
        }
        else
        {
            DrawCrispEye(e1, 10.2f, look, pupilScale);
            DrawCrispEye(e2, 8.8f, look, pupilScale);
        }

        float mood = swinging ? 1f : (!onFloor && v.Y > 300f ? -1f : defusing ? -0.6f : 0.22f);
        DrawLine(e1 + new Vector2(-9f, -12.2f - 3.2f * mood), e1 + new Vector2(5.5f, -12.2f + 2.8f * mood), C(Palette.HairDark), 3.4f, true);
        DrawLine(e2 + new Vector2(-4.5f, -11.2f + 2f * mood), e2 + new Vector2(8.2f, -12f - 2.2f * mood), C(Palette.HairDark), 3.4f, true);
        DrawMouth(onFloor, running, defusing, ho);

        // --- Compact proportional Viking Helmet & elegant curved horns ---
        DrawHorn(ho + new Vector2(-17f, -101f), -1f);
        DrawHorn(ho + new Vector2(23f, -101f), 1f);

        Span<Vector2> dome = stackalloc Vector2[17];
        for (int i = 0; i <= 16; i++)
        {
            float a = Mathf.Pi + Mathf.Pi * i / 16f;
            dome[i] = ho + new Vector2(3f, -97f) + new Vector2(Mathf.Cos(a) * 25f, MathF.Sin(a) * 20f);
        }

        this.SpanColoredPolygon(dome, C(Palette.Helmet));
        this.SpanColoredPolygon([dome[0], dome[1], dome[2], dome[3], dome[4], dome[5], dome[6], ho + new Vector2(-6f, -97f)], C(Palette.HelmetDark));
        Toon.Closed(this, dome, Palette.Ink, 2.6f);
        DrawLine(ho + new Vector2(3f, -116f), ho + new Vector2(3f, -99f), C(Palette.HelmetDark), 2.4f, true);
        Toon.Glint(this, ho + new Vector2(10f, -112f), ho + new Vector2(19f, -105.5f), 3.6f, _death is null ? 0.65f : 0.1f);

        ReadOnlySpan<Vector2> band =
        [
            ho + new Vector2(-23f, -97f), ho + new Vector2(-10f, -100.5f), ho + new Vector2(3f, -101.5f), ho + new Vector2(16f, -100.5f), ho + new Vector2(28.5f, -97f),
            ho + new Vector2(28.5f, -89.5f), ho + new Vector2(16f, -93f), ho + new Vector2(3f, -94f), ho + new Vector2(-10f, -93f), ho + new Vector2(-23f, -89.5f),
        ];
        Toon.Poly(this, band, C(Palette.HelmetDark), 2.2f);
        this.SpanPolyline([ho + new Vector2(-19f, -97.5f), ho + new Vector2(3f, -100.2f), ho + new Vector2(24.5f, -97.5f)], C(Palette.Helmet.Lightened(0.24f)), 1.6f, true);
        for (int i = 0; i < 5; i++)
        {
            float rx = -15.5f + i * 9.2f;
            float ry = -97.4f + MathF.Abs(i - 2) * 1.1f;
            DrawCircle(ho + new Vector2(rx, ry), 2.1f, Palette.Ink);
            DrawCircle(ho + new Vector2(rx - 0.5f, ry - 0.5f), 1.0f, C(Palette.Metal));
        }
    }

    private void DrawCrispEye(Vector2 center, float radius, Vector2 look, float pupilScale)
    {
        Toon.Circle(this, center, radius, Palette.White, 2.0f);
        var p = center + look.LimitLength(1f) * radius * 0.36f;
        DrawCircle(p, radius * pupilScale, Palette.Ink);
        DrawCircle(p + new Vector2(-radius * 0.14f, -radius * 0.16f), radius * 0.12f, Palette.White);
    }

    private void DrawHairTufts(Vector2 ho)
    {
        float bounce = MathF.Sin(_runPhase * 2f) * 1.2f;
        ReadOnlySpan<Vector2> backHair =
        [
            ho + new Vector2(-16f, -93f), ho + new Vector2(-25f, -90f + bounce), ho + new Vector2(-21.5f, -84.5f),
            ho + new Vector2(-26f, -80f + bounce), ho + new Vector2(-20f, -75f), ho + new Vector2(-22f, -71f + bounce),
            ho + new Vector2(-14f, -73f),
        ];
        Toon.Poly(this, backHair, C(Palette.Hair), 2.1f);
        DrawLine(ho + new Vector2(-21f, -86f), ho + new Vector2(-18f, -76f), C(Palette.HairDark), 1.8f, true);
    }

    /// <summary>Two-bone IK: knee position for a leg from <paramref name="hip"/> to <paramref name="foot"/>, bending forward.</summary>
    private static Vector2 Knee(Vector2 hip, Vector2 foot)
    {
        const float bone = 18.5f;
        var d = foot - hip;
        float len = MathF.Min(d.Length(), bone * 2f - 0.01f);
        float h = MathF.Sqrt(MathF.Max(0f, bone * bone - len * len * 0.25f));
        var n = d.Normalized();
        return hip + n * (len * 0.5f) + new Vector2(n.Y, -n.X) * h;
    }

    /// <summary>Motion smear behind the bat: a fan fading from the leading edge.</summary>
    private void DrawSwingSmear(Vector2 shoulder, float angle)
    {
        float p = _p.Swing.Progress;
        float alpha = Mathf.Clamp((p - 0.12f) / 0.1f, 0f, 1f) * (1f - Mathf.SmoothStep(0.55f, 0.95f, p));
        if (alpha <= 0.01f) return;
        const int seg = 10;
        float span = MathF.Min(1.9f, angle + 2.9f);
        var lead = Palette.White with { A = 0.85f * alpha };
        for (int i = 0; i < seg; i++)
        {
            float k0 = i / (float)seg, k1 = (i + 1) / (float)seg;
            float a0 = angle - span * (1f - k0), a1 = angle - span * (1f - k1);
            var c0 = lead with { A = lead.A * k0 * k0 };
            var c1 = lead with { A = lead.A * k1 * k1 };
            var d0 = Vector2.FromAngle(a0);
            var d1 = Vector2.FromAngle(a1);
            this.SpanPolygon([shoulder + d0 * 46f, shoulder + d0 * 104f, shoulder + d1 * 104f, shoulder + d1 * 46f], [c0 with { A = 0f }, c0, c1, c1 with { A = 0f }]);
        }

        DrawArc(shoulder, 104f, angle - span * 0.55f, angle, 12, Palette.White with { A = alpha }, 5f, true);
        DrawArc(shoulder, 78f, angle - span * 0.35f, angle, 10, Palette.Spark with { A = 0.7f * alpha }, 3f, true);
    }

    private float BatAngle(bool onFloor, bool running, float s)
    {
        if (_p.Swing.IsSwinging)
        {
            float p = _p.Swing.Progress;
            if (p < 0.15f) return Mathf.Lerp(-2.2f, -2.9f, p / 0.15f);
            float k = Mathf.Clamp((p - 0.15f) / 0.55f, 0f, 1f);
            k = 1f - MathF.Pow(1f - k, 3f);
            return Mathf.Lerp(-2.9f, 1.0f, k);
        }

        if (Cheering) return -1.35f + 0.22f * MathF.Sin(_time * 11f);
        if (!onFloor) return -1.25f + 0.12f * MathF.Sin(_time * 10f);
        if (running) return -1.10f + 0.14f * s;
        return -0.92f + 0.06f * MathF.Sin(_time * 3f);
    }

    private void DrawBat(Vector2 hand, float angle)
    {
        var dir = Vector2.FromAngle(angle);
        var n = dir.Orthogonal();
        var a = hand - dir * 10f;
        var mid = hand + dir * 32f + n * 2f;
        var b = hand + dir * 66f;

        ReadOnlySpan<float> spikePos = [31f, 41f, 51f, 59f];
        ReadOnlySpan<float> spikeLen = [7.5f, 8.8f, 9.6f, 7.2f];
        for (int i = 0; i < spikePos.Length; i++)
        {
            var at = hand + dir * spikePos[i];
            float w = 6.8f + i * 0.8f;
            float sideA = spikeLen[i] + (i % 2 == 0 ? 1.2f : 0f);
            float sideB = spikeLen[i] + (i % 2 == 1 ? 1.2f : 0f);
            Toon.Poly(this, [at + n * (w - 1.5f) - dir * 2.8f, at + n * (w + sideA), at + n * (w - 1.5f) + dir * 2.8f], Palette.Metal, 1.8f);
            Toon.Poly(this, [at - n * (w - 1.5f) - dir * 2.8f, at - n * (w + sideB), at - n * (w - 1.5f) + dir * 2.8f], Palette.Metal, 1.8f);
        }

        Toon.Poly(this, [b + dir * 3f + n * 3f, b + dir * 12.5f, b + dir * 3f - n * 3f], Palette.Metal, 1.8f);

        ReadOnlySpan<Vector2> batPoly =
        [
            a + n * 4.2f,
            mid + n * 6.5f,
            b - dir * 14f + n * 10f,
            b + n * 8f,
            b + dir * 5.2f,
            b - n * 8f,
            b - dir * 15f - n * 9.5f,
            mid - n * 6f,
            a - n * 4.2f,
        ];
        this.SpanColoredPolygon(batPoly, C(Palette.Bat));
        this.SpanColoredPolygon([mid + n * 4f, b - dir * 14f + n * 10f, b + n * 8f, b + n * 3f, mid + n * 2f], C(Palette.BatDark));
        DrawLine(hand + dir * 18f - n * 2.5f, b - dir * 4f - n * 5f, C(Palette.Bat.Lightened(0.24f)), 2.0f, true);
        Toon.Ellipse(this, hand + dir * 45f + n * 1f, new Vector2(4f, 2.5f), C(Palette.BatDark), 1.3f, angle);
        Toon.Closed(this, batPoly, Palette.Ink, 2.3f);

        for (int i = 0; i < 4; i++)
            DrawLine(hand + dir * (-5f + i * 4f) + n * 4.4f, hand + dir * (-5f + i * 4f) - n * 4.4f, C(Palette.Leather.Darkened(0.25f)), 1.8f);
        Toon.Circle(this, a, 4.2f, C(Palette.BatDark), 1.8f);
    }

    private void DrawHorn(Vector2 baseCenter, float side)
    {
        // Compact proportional Viking horn (~18-20px) curving gracefully out and slightly up.
        var spine = Toon.Quadratic(stackalloc Vector2[9],
            new(baseCenter.X, baseCenter.Y + 2f),
            new(baseCenter.X + 14f * side, baseCenter.Y - 1f),
            new(baseCenter.X + 13f * side, baseCenter.Y - 17f));

        Toon.TaperedStroke(this, spine, 8.8f, 2.1f, C(Palette.Horn), C(Palette.White with { A = 0.65f }), C(Palette.HornShade), 2.1f);

        var baseDir = (spine[1] - spine[0]).Normalized();
        var n = baseDir.Orthogonal() * 5.2f;
        Toon.Stroke(this, baseCenter - n + new Vector2(0f, 1.5f), baseCenter + n + new Vector2(0f, 1.5f), 4.2f, C(Palette.Metal), 1.7f);
    }

    private void DrawMouth(bool onFloor, bool running, bool defusing, Vector2 ho)
    {
        var m = ho + new Vector2(14.5f, -69.5f);
        if (_p.Swing.IsSwinging)
        {
            Toon.Rect(this, new Rect2(m + new Vector2(-7.5f, -4.2f), new Vector2(15f, 8.4f)), Palette.White, 2.0f);
            DrawLine(m + new Vector2(-7.5f, 0f), m + new Vector2(7.5f, 0f), Palette.Ink, 1.6f);
            for (int i = 0; i < 3; i++) DrawLine(m + new Vector2(-3.8f + i * 3.8f, -4.2f), m + new Vector2(-3.8f + i * 3.8f, 4.2f), Palette.Ink, 1.3f);
        }
        else if (defusing)
        {
            this.SpanPolyline([m + new Vector2(-6.5f, 0f), m + new Vector2(-2.2f, -3f), m + new Vector2(2f, 1.2f), m + new Vector2(6f, -2f)], Palette.Ink, 2.2f, true);
        }
        else if (!onFloor)
        {
            float r = _v.Y > 400f ? 6.8f : 5.0f;
            Toon.Ellipse(this, m, new Vector2(r * 0.85f, r), Palette.Mouth, 2.0f);
            this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[8],m + new Vector2(0f, r * 0.45f), new Vector2(r * 0.55f, r * 0.32f)), Palette.Pink);
        }
        else if (running || Cheering)
        {
            ReadOnlySpan<Vector2> grin = [m + new Vector2(-7.5f, -3.2f), m + new Vector2(8f, -3.2f), m + new Vector2(5.6f, 4.2f), m + new Vector2(0f, 6.5f), m + new Vector2(-5.2f, 4.2f)];
            Toon.Poly(this, grin, Palette.Mouth, 2.0f);
            this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[8],m + new Vector2(1f, 3.8f), new Vector2(4f, 2f)), Palette.Pink);
            DrawLine(m + new Vector2(-6f, -1.8f), m + new Vector2(6.6f, -1.8f), Palette.White, 2.4f);
        }
        else
        {
            DrawArc(m + new Vector2(0f, -5.2f), 5.8f, 0.35f, Mathf.Pi - 0.35f, 8, Palette.Ink, 2.2f, true);
        }
    }

    private void DrawDeath(DeathCause cause)
    {
        float t = _deathT;
        int f = _p.Facing;
        switch (cause)
        {
            case DeathCause.Explosion or DeathCause.Magic:
            {
                var charred = new Color("2a2622");
                _tint = c => charred.Lerp(c, 0.08f);
                float y = MathF.Min(0f, -260f * t + 520f * t * t);
                DrawSetTransform(new Vector2(0f, y), 0f, new Vector2(f, 1f));
                DrawBody(true);
                // Sooty frizzled hair puff around the head.
                var frizz = Toon.FurBlob(stackalloc Vector2[22],new(2f, -95f), 26f, 18f, 4.5f, 8, 7);
                Toon.Poly(this, frizz, charred, 3.5f);
                // Soot face: wide white eyes with crossed X pupils.
                Toon.Circle(this, new Vector2(7f, -83.5f), 8.5f, Palette.White, 3f);
                Toon.Circle(this, new Vector2(20.5f, -82.5f), 7.5f, Palette.White, 3f);
                Toon.DeadEye(this, new Vector2(7f, -83.5f), 4.2f);
                Toon.DeadEye(this, new Vector2(20.5f, -82.5f), 3.6f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

                for (int i = 0; i < 5; i++)
                {
                    float k = (t * 1.3f + i * 0.2f) % 1f;
                    Toon.Circle(this, new Vector2(-30f + i * 15f + 10f * MathF.Sin(i + t * 4f), -60f - k * 160f), 10f + 14f * k, Palette.Smoke with { A = 1f - k }, 0f);
                }

                // Little comic floating skull drifting up.
                float sk = MathF.Min(1f, t * 0.9f);
                var skPos = new Vector2(f * 36f, -125f - sk * 46f);
                Toon.Circle(this, skPos, 11f, Palette.White with { A = 1f - sk * 0.35f }, 3f);
                Toon.Rect(this, new Rect2(skPos + new Vector2(-5.5f, 6f), new Vector2(11f, 6f)), Palette.White with { A = 1f - sk * 0.35f }, 2.5f);
                DrawCircle(skPos + new Vector2(-3.8f, -1f), 2.5f, Palette.Ink);
                DrawCircle(skPos + new Vector2(3.8f, -1f), 2.5f, Palette.Ink);

                // Viking helmet with curved horns flies off spinning.
                _tint = c => c;
                var hp = new Vector2(-60f * t * f, -120f - 420f * t + 700f * t * t);
                DrawSetTransform(hp, t * 9f, Vector2.One);
                DrawHorn(new Vector2(-18f, -4f), -1f);
                DrawHorn(new Vector2(20f, -4f), 1f);
                Toon.Poly(this, Toon.EllipsePoints(stackalloc Vector2[28], Vector2.Zero, new Vector2(24f, 16f))[..15], Palette.Helmet, 4f);
                Toon.Rect(this, new Rect2(-24f, -2f, 48f, 7f), Palette.HelmetDark, 3f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
            case DeathCause.Toxic or DeathCause.Drowned:
            {
                var water = cause == DeathCause.Toxic ? Palette.Acid : World.SeaNode.Surface;
                _tint = c => c.Lerp(water, 0.5f);
                float sink = MathF.Min(t, 0.8f) * 150f;
                DrawSetTransform(new Vector2(0f, sink), 0.15f * MathF.Sin(t * 12f), new Vector2(f, 1f));
                DrawBody(false);
                Toon.DeadEye(this, new Vector2(8f, -84f), 5f);
                Toon.DeadEye(this, new Vector2(21f, -83f), 4.5f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                for (int i = 0; i < 6; i++)
                {
                    float k = (t * 2f + i * 0.17f) % 1f;
                    Toon.Circle(this, new Vector2(-36f + i * 14f, -k * 120f), 5f + 5f * k, water.Lightened(0.6f) with { A = 1f - k }, 2.5f);
                }
                break;
            }
            case DeathCause.Chomped or DeathCause.Crushed:
            {
                DrawSetTransform(Vector2.Zero, 0f, new Vector2(1.5f * f, 0.32f));
                DrawBody(true);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                Span<Vector2> star = stackalloc Vector2[10];
                for (int i = 0; i < 3; i++)
                {
                    float a = t * 6f + i * Mathf.Tau / 3f;
                    Toon.Poly(this, Toon.Star(star, new Vector2(Mathf.Cos(a) * 34f, -52f + Mathf.Sin(a) * 10f), 10f, 4.5f), Palette.Spark, 2.5f);
                }
                break;
            }
            case DeathCause.Octopus:
            {
                float down = MathF.Min(t, 0.6f) * 320f;
                DrawSetTransform(new Vector2(0f, down), 0.4f * MathF.Sin(t * 20f), new Vector2(f, 1f));
                DrawBody(false);
                Toon.DeadEye(this, new Vector2(8f, -84f), 5f);
                Toon.Polyline(this, [new(-30f, -20f), new(-10f, -40f), new(20f, -30f), new(28f, -55f), new(5f, -70f)], 14f, Palette.Octopus, 4f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
            case DeathCause.Fall:
                break;
            case DeathCause.Lava:
            {
                _tint = c => c.Lerp(Palette.LavaSurface, 0.72f);
                float sink = MathF.Min(t, 0.8f) * 140f;
                DrawSetTransform(new Vector2(0f, sink), 0.2f * MathF.Sin(t * 16f), new Vector2(f, 1f));
                DrawBody(false);
                Toon.DeadEye(this, new Vector2(8f, -84f), 5f);
                Toon.DeadEye(this, new Vector2(21f, -83f), 4.5f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                for (int i = 0; i < 6; i++)
                {
                    float k = (t * 2.4f + i * 0.17f) % 1f;
                    Toon.Circle(this, new Vector2(-36f + i * 14f, -k * 130f), 6f + 6f * k, Palette.LavaCore with { A = 1f - k }, 2.2f);
                }
                break;
            }
            case DeathCause.BuffCat:
            {
                float fly = t * 420f;
                DrawSetTransform(new Vector2(-f * fly, -120f * t + 320f * t * t), -f * t * 14f, new Vector2(f * 1.15f, 0.65f));
                DrawBody(false);
                Toon.DeadEye(this, new Vector2(8f, -84f), 5f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
            case DeathCause.Laser:
            {
                var charred = new Color("24181a");
                _tint = c => charred.Lerp(c, 0.12f);
                DrawSetTransform(new Vector2(0f, 0f), 0f, new Vector2(f, 1f));
                DrawBody(false);
                Toon.DeadEye(this, new Vector2(8f, -84f), 5f);
                DrawLine(new Vector2(-50f, -52f), new Vector2(50f, -52f), Palette.LaserRed with { A = 1f - MathF.Min(1f, t * 1.2f) }, 8f, true);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
        }

        _tint = c => c;
    }
}
