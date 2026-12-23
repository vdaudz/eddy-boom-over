using EddyBoomOver.Core.Animation;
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
    private readonly EddyAnimator _anim = new();
    private EddyPose _pose;
    private readonly TurnAround _turn = new();
    // Soft parts trailing behind the body, in the space of the drawing (CP-08).
    private readonly FollowThrough _hair = new(3.6f, 0.30f, 0.011f, 5f);
    private readonly FollowThrough _pack = new(2.9f, 0.34f, 0.008f, 4f);
    private readonly FollowThrough _hem = new(2.6f, 0.32f, 0.014f, 7f);
    private Transform2D _base = Transform2D.Identity; // canvas transform of the body being drawn
    private float _eyeOpen = 1f;
    private float _airStretch;    // > 0 rising, < 0 falling
    private float _time;
    private float _flip;          // double-jump spin, 1 -> 0
    private readonly Spring _squash = new(420f, 20f); // > 0 stretch, < 0 squash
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
        Paint.Setup(this);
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
        _hair.Kick(new System.Numerics.Vector2(0f, 90f * strength));
        _pack.Kick(new System.Numerics.Vector2(0f, 70f * strength));
        _hem.Kick(new System.Numerics.Vector2(0f, 80f * strength));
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
        _anim.Reset();
        _hair.Reset();
        _pack.Reset();
        _hem.Reset();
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
        bool alive = _death is null;
        bool onFloor = _p.IsOnFloor();
        int facing = _p.Facing;
        float speed = MathF.Abs(_v.X);
        _flip = MathF.Max(0f, _flip - dt * 3.2f);
        _airStretch = Damp.To(_airStretch, onFloor || _p.Motor.IsClimbing || !alive ? 0f : Mathf.Clamp(-_v.Y / 1000f, -1f, 1f), 30f, dt);
        _squash.Update(dt);
        _magicT = MathF.Max(0f, _magicT - dt * 1.8f);
        _formScale = Mathf.Lerp(_formScale, _p.Magic.Active == MagicEffect.Mini ? 0.52f : 1f, 1f - MathF.Exp(-dt * 14f));

        if (alive)
        {
            var local = new System.Numerics.Vector2(_v.X * facing, _v.Y);
            _turn.Update(dt, facing, instant: _p.Swing.IsSwinging);
            _pose = _anim.Update(dt, new EddyAnimInput
            {
                Velocity = local,
                OnFloor = onFloor,
                Climbing = _p.Motor.IsClimbing,
                Cheering = Cheering,
                SwingProgress = _p.Swing.IsSwinging ? _p.Swing.Progress : -1f,
                DefuseTime = _defuseT,
                Flip = _flip,
            });
            _hair.Update(dt, local);
            _pack.Update(dt, local);
            _hem.Update(dt, local);
        }

        _blinkIn -= dt;
        if (_blinkIn < -0.14f) _blinkIn = 1.6f + 3.2f * Toon.Hash(++_blinkCount, 7);
        // Eyelids go down and up again in 0.14 s, instead of switching.
        _eyeOpen = _blinkIn < 0f && !_p.Swing.IsSwinging ? MathF.Abs(1f + _blinkIn / 0.07f) : 1f;

        // Footstep dust: one small puff each time a foot plants.
        int step = (int)MathF.Floor(_anim.RunPhase / MathF.PI);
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
        var v = _v;
        bool onFloor = _p.IsOnFloor();
        float sx = 1f - 0.06f * _airStretch, sy = 1f + 0.08f * _airStretch;

        float q = Mathf.Clamp(_squash.Value, -0.32f, 0.3f);
        sy *= 1f + q;
        sx *= 1f - q * 0.8f;
        bool running = onFloor && MathF.Abs(v.X) > 30f;
        float bob = Cheering ? -MathF.Abs(MathF.Sin(_time * 7f)) * 14f : 0f;
        float pop = 1f + 0.4f * _respawnPop * MathF.Sin(_respawnPop * MathF.PI);

        // Contact shadow: shrinks and fades with the height above the ground.
        if (_groundBelow is { } gd && gd < 380f)
        {
            float h = Mathf.Clamp(gd / 380f, 0f, 1f);
            Toon.GroundShadow(this, new Vector2(0f, MathF.Max(0f, gd) + 2f), 40f * (1f - 0.55f * h), 0.4f * (1f - 0.75f * h));
        }

        // Applied in order: double-jump flip around the belly (fast start, soft landing), hop, squash, turn-around.
        float turned = 1f - _flip;
        float spin = _flip > 0f ? Mathf.Tau * turned * (1.55f - 0.55f * turned) : 0f;
        var pivot = new Vector2(0f, -50f);
        var xf = Transform2D.Identity.Translated(-pivot).Rotated(spin).Translated(pivot + new Vector2(0f, bob))
            .Scaled(new Vector2(sx * _turn.ScaleX * pop, sy * pop) * _formScale);
        DrawSetTransformMatrix(xf);
        if (_p.Magic.IsMonster) DrawMonster(onFloor, running);
        else DrawBody(xf);
        DrawSetTransformMatrix(xf);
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
        float s = running ? MathF.Sin(_anim.RunPhase) : 0f;
        float up = onFloor ? 0f : -36f;
        MonsterArt.Draw(this, Palette.Tunic.Lightened(0.12f), _time, running ? _anim.RunPhase : 0f, 0.55f + 0.45f * MathF.Sin(_time * 9f),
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

    private static readonly Color Blanket = new("6d7f4b");
    private static readonly Vector2 Waist = new(0f, -38f);
    private static readonly Vector2 Neck = new(3f, -64f);
    private static readonly Vector2 FrontShoulder = new(5f, -62f);
    private static readonly Vector2 BackShoulder = new(-11f, -61f);

    private static Vector2 G(System.Numerics.Vector2 v) => new(v.X, v.Y);

    /// <summary>Rotation by <paramref name="angle"/> around <paramref name="pivot"/>, then a shift.</summary>
    private static Transform2D Around(Vector2 pivot, float angle, Vector2 shift) =>
        new Transform2D(angle, pivot + shift).TranslatedLocal(-pivot);

    /// <summary>Whole body in the current pose. <paramref name="xf"/> is the canvas transform of the feet origin.</summary>
    private void DrawBody(Transform2D xf, bool dead = false, bool helmet = true)
    {
        _base = xf;
        ref readonly var p = ref _pose;
        var hips = G(p.Hips);
        var upper = xf * Around(Waist, p.Torso, hips);
        var head = upper * Around(Neck, p.HeadTilt, G(p.Head));
        bool climbing = _p.Motor.IsClimbing && !dead;
        bool stowed = p.BatStow > 0.5f;
        var batHand = FrontShoulder + G(p.FrontHand);
        var batAt = batHand.Lerp(new Vector2(-15f, -58f), p.BatStow);

        // --- Behind the torso: stowed bat, backpack, far arm ---
        DrawSetTransformMatrix(upper);
        if (stowed) DrawBat(upper, batAt, p.BatAngle);
        DrawPack(upper);
        if (!climbing) DrawArm(BackShoulder, BackShoulder + G(p.BackHand), Palette.Skin.Darkened(0.1f), 1f, near: false);

        // --- Legs: the hips move, the planted foot does not ---
        DrawSetTransformMatrix(xf);
        DrawLeg(xf, new Vector2(-7f, -36f) + hips, G(p.BackFoot), p.BackTilt, near: false);
        DrawLeg(xf, new Vector2(7f, -36f) + hips, G(p.FrontFoot), p.FrontTilt, near: true);

        DrawSetTransformMatrix(upper);
        DrawTunic();

        // --- Head, then the arm holding the bat in front of it ---
        if (climbing)
        {
            DrawArm(BackShoulder, BackShoulder + G(p.BackHand), Palette.Skin.Darkened(0.06f), -1f, near: false);
            DrawArm(FrontShoulder, FrontShoulder + G(p.FrontHand), Palette.Skin, 1f, near: true);
        }
        else if (_defuseT >= 0f && !dead)
        {
            DrawArm(FrontShoulder, batHand, Palette.Skin, -1f, near: true);
            DrawPliers(batHand + new Vector2(1f, 1f));
        }
        else
        {
            if (_p.Swing.IsSwinging) DrawSwingSmear(FrontShoulder, p.BatAngle);
            DrawArm(FrontShoulder, batHand, Palette.Skin, -1f, near: true);
            if (!stowed)
            {
                DrawBat(upper, batAt, p.BatAngle);
                DrawFist(batHand, Vector2.FromAngle(p.BatAngle));
            }
        }

        DrawSetTransformMatrix(head);
        DrawHead(dead, helmet);
    }

    /// <summary>Bare arm with a leather bracer; the elbow is solved from the hand, so both ends stay attached.</summary>
    private void DrawArm(Vector2 shoulder, Vector2 hand, Color skin, float bend, bool near)
    {
        float bone = MathF.Max(11.8f, shoulder.DistanceTo(hand) * 0.5f);
        var elbow = Paint.Elbow(shoulder, hand, bone, bend);
        Paint.Limb(this, shoulder, elbow, hand, near ? 9.2f : 8.2f, near ? 7.2f : 6.6f, C(skin), CharacterMaterial.Skin, 2.1f);
        // Bracer around the forearm.
        var dir = (hand - elbow).Normalized();
        Paint.Limb(this, [elbow.Lerp(hand, 0.38f), elbow.Lerp(hand, 0.78f)], 8.6f, 8.2f, C(near ? Palette.Leather : Palette.Leather.Darkened(0.15f)), CharacterMaterial.Leather, 1.6f);
        var lace = elbow.Lerp(hand, 0.58f);
        DrawLine(lace + dir.Orthogonal() * 3.6f, lace - dir.Orthogonal() * 3.6f, C(Palette.BatDark), 1.2f, true);
        if (!near) DrawFist(hand, dir, skin);
        else if (_p.Motor.IsClimbing) DrawFist(hand, dir);
    }

    private void DrawFist(Vector2 at, Vector2 dir, Color? skin = null)
    {
        var col = C(skin ?? Palette.Skin);
        Paint.Blob(this, at, new Vector2(6.3f, 5.9f), col, CharacterMaterial.Skin, 1.9f, dir.Angle());
        var n = dir.Orthogonal();
        // Knuckles.
        Paint.Hatch(this, [at + dir * 1.5f - n * 0.5f, at + dir * 1.8f + n * 3.6f, at - dir * 1.6f - n * 0.3f, at - dir * 1.4f + n * 3.8f], Palette.Ink with { A = 0.75f }, 1.2f);
    }

    /// <summary>Leather pack hanging from the shoulders: swings and bounces after the body.</summary>
    private void DrawPack(Transform2D upper)
    {
        var sway = G(_pack.Offset);
        DrawSetTransformMatrix(upper * Around(new Vector2(-11f, -68f), -sway.X * 0.035f, new Vector2(sway.X * 0.25f, sway.Y * 0.6f)));
        ReadOnlySpan<Vector2> body = [new(-27f, -69f), new(-11f, -71f), new(-9f, -44f), new(-23f, -41f), new(-30f, -49f)];
        Paint.Smooth(this, body, C(Palette.Leather.Darkened(0.06f)), CharacterMaterial.Leather, 2.3f, shade: 0.28f);
        // Rolled blanket on top, pocket, flap and buckle.
        Paint.Limb(this, [new(-30f, -70f), new(-20f, -72.5f), new(-11f, -72f)], 7.5f, 7.5f, C(Blanket), CharacterMaterial.Cloth, 1.9f);
        DrawArc(new Vector2(-30f, -70f), 1.9f, -0.6f, 4.2f, 8, C(Blanket.Darkened(0.45f)), 1.2f, true); // rolled end
        Paint.Hatch(this, [new(-24.5f, -75f), new(-23.5f, -67.6f), new(-16.5f, -76f), new(-16f, -68.4f)], C(Palette.BatDark), 2f);
        ReadOnlySpan<Vector2> flap = [new(-28.5f, -67f), new(-11f, -69f), new(-11f, -58f), new(-19f, -54.5f), new(-28.5f, -57f)];
        Paint.Poly(this, flap, C(Palette.Leather.Lightened(0.08f)), CharacterMaterial.Leather, 1.9f, 0.3f);
        Paint.Hatch(this, [new(-27f, -59f), new(-24.5f, -58.2f), new(-23f, -57.6f), new(-20.5f, -56.6f), new(-17f, -57.2f), new(-14.5f, -58.4f)], C(Palette.FurTrim) with { A = 0.7f }, 1.1f);
        Paint.Poly(this, [new(-22.5f, -58f), new(-16.5f, -58.5f), new(-16f, -52f), new(-22f, -51.5f)], C(Palette.Gold), CharacterMaterial.Metal, 1.5f);
        DrawSetTransformMatrix(upper);
    }

    private void DrawLeg(Transform2D xf, Vector2 hip, Vector2 sole, float tilt, bool near)
    {
        // Pitch around the toes when pushing off, around the heel when landing: the boot never sinks into the ground.
        var pivot = tilt > 0f ? new Vector2(16f, 10f) : new Vector2(-6.4f, 10f);
        var ankle = sole + new Vector2(0f, -8.5f) + pivot - pivot.Rotated(tilt);
        var pants = C(near ? Palette.Pants : Palette.Pants.Darkened(0.24f));
        var knee = Paint.Elbow(hip, ankle, 14.3f, 1f);
        Paint.Limb(this, hip, knee, ankle, 12.5f, 9f, pants, CharacterMaterial.Cloth, 2.2f, 0.3f);
        if (near)
        {
            // Knee patch.
            var shin = (ankle - knee).Normalized();
            DrawSetTransformMatrix(xf * new Transform2D(shin.Angle() - Mathf.Pi * 0.5f, hip.Lerp(ankle, 0.5f).Lerp(knee, 0.8f)));
            Paint.Poly(this, [new(-3.6f, -3.4f), new(3.4f, -3.8f), new(3.8f, 3.2f), new(-3.2f, 3.6f)], C(Palette.Pants.Lightened(0.16f)), CharacterMaterial.Cloth, 1.1f, 0.8f);
        }

        DrawSetTransformMatrix(xf * new Transform2D(tilt, ankle));
        var boot = C(near ? Palette.Boots : Palette.Boots.Darkened(0.2f));
        ReadOnlySpan<Vector2> shape =
        [
            new(-6f, -4.5f), new(5.4f, -4.5f), new(6.2f, 1f), new(12.4f, 2.4f), new(16.6f, 6.4f),
            new(16f, 10f), new(-6.4f, 10f), new(-7.8f, 5f),
        ];
        Paint.Smooth(this, shape, boot, CharacterMaterial.Leather, 2.2f, 0.4f, 0.3f);
        // Sole, toe cap seam and laces.
        DrawLine(new Vector2(-6.2f, 8.6f), new Vector2(15.2f, 8.6f), C(Palette.BatDark.Darkened(0.25f)), 2.4f, true);
        Paint.Hatch(this, [new(9.4f, 2.2f), new(8.4f, 7f), new(1.2f, -0.5f), new(6f, 1f), new(1.6f, 2.4f), new(6.6f, 3.4f)], Palette.Ink with { A = 0.6f }, 1.2f);

        // Fluffy cuff.
        ReadOnlySpan<Vector2> cuff =
        [
            new(-7.8f, -5.6f), new(-4.4f, -8.8f), new(-0.4f, -7.6f), new(3.6f, -9f), new(7.4f, -5.8f),
            new(5.8f, -1.8f), new(2.6f, -3f), new(-0.6f, -0.8f), new(-3.6f, -2.8f), new(-6.6f, -1.4f),
        ];
        Paint.Smooth(this, cuff, C(near ? Palette.FurTrim : Palette.FurTrimShade), CharacterMaterial.Fur, 1.7f, 1.4f, 0.18f, 40f);
        DrawSetTransformMatrix(xf);
    }

    /// <summary>Tunic: the torn hem trails behind the body and flies up during a fall.</summary>
    private void DrawTunic()
    {
        var hem = G(_hem.Offset);
        Vector2 H(float x, float y, float k) => new(x + hem.X * k, y + Mathf.Clamp(hem.Y, -7f, 2.5f) * k);
        ReadOnlySpan<Vector2> tunic =
        [
            new(-14f, -68f), new(0f, -70f), new(14.5f, -68f), new(17.6f, -56f), new(17.4f, -45f), H(20.5f, -36f, 0.8f),
            H(14.8f, -28.5f, 1.05f), H(9.4f, -33.4f, 0.85f), H(3.6f, -26.8f, 1.1f), H(-2.6f, -33.6f, 0.85f),
            H(-8.6f, -27.8f, 1.1f), H(-14f, -33f, 0.9f), H(-20f, -32.5f, 1f), new(-17.6f, -45f), new(-17f, -56f),
        ];
        Paint.Poly(this, tunic, C(Palette.Tunic), CharacterMaterial.Cloth, 2.4f, 0f, 0.3f);
        // Painted shadow under the arm and folds fanning out of the belt.
        this.SpanColoredPolygon([new(-15.6f, -66f), new(-7f, -67f), new(-9.4f, -45f), H(-7.5f, -33f, 0.9f), H(-18f, -34f, 0.9f), new(-16.4f, -46f)], C(Palette.TunicDark) with { A = 0.42f });
        Paint.Hatch(this,
        [
            new(-10f, -41f), H(-12f, -34.5f, 0.8f), new(-3f, -41f), H(-3.4f, -36.5f, 0.8f), new(5f, -41f), H(6.8f, -34f, 0.8f),
            new(12f, -41f), H(14.6f, -33f, 0.8f), new(-13.6f, -60f), new(-11.6f, -53f),
            new(10f, -62f), new(13f, -56f),
        ], C(Palette.TunicDark.Darkened(0.3f)) with { A = 0.8f }, 1.5f);

        // Shoulder strap, belt and hammered buckle.
        Paint.Limb(this, [new(-12.5f, -67f), new(0f, -57f), new(13.5f, -47f)], 5f, 5f, C(Palette.Leather), CharacterMaterial.Leather, 1.5f);
        ReadOnlySpan<Vector2> belt = [new(-18.6f, -48.6f), new(0f, -47.6f), new(18.4f, -49f), new(18.8f, -41.6f), new(0f, -40.2f), new(-19f, -41.2f)];
        Paint.Poly(this, belt, C(Palette.Leather.Darkened(0.06f)), CharacterMaterial.Leather, 1.9f);
        Paint.Hatch(this, [new(-16f, -46.6f), new(-6f, -46f), new(9f, -46.2f), new(16f, -46.6f)], C(Palette.FurTrim) with { A = 0.45f }, 1f);
        ReadOnlySpan<Vector2> buckle = [new(-3.8f, -50f), new(6.2f, -50.2f), new(6.6f, -39.6f), new(-3.6f, -39.2f)];
        Paint.Poly(this, buckle, C(Palette.Gold), CharacterMaterial.Metal, 1.8f, 0f, 0.34f);
        DrawRect(new Rect2(-0.8f, -47f, 4.4f, 4.6f), C(Palette.HelmetDark.Darkened(0.35f)));
        Toon.Glint(this, new Vector2(-1.8f, -48.2f), new Vector2(3.2f, -48.4f), 1.3f, 0.7f);

        // Fur collar.
        ReadOnlySpan<Vector2> collar =
        [
            new(-15.6f, -68.6f), new(-10f, -72f), new(-3f, -70.4f), new(4f, -72.4f), new(11f, -70.6f), new(16f, -67.6f),
            new(12.6f, -63f), new(8f, -65f), new(3f, -61.6f), new(-2f, -64.6f), new(-7f, -61.8f), new(-12f, -64f),
        ];
        Paint.Smooth(this, collar, C(Palette.FurTrim), CharacterMaterial.Fur, 1.9f, 1.4f, 0.22f, 44f);
    }

    private void DrawPliers(Vector2 hand)
    {
        float snip = MathF.Abs(MathF.Sin(_defuseT * 26f));
        float a = 0.10f + 0.22f * snip;
        var back = new Vector2(-13f, 6f);
        Paint.Limb(this, hand + back + new Vector2(0f, -4f - 3f * snip), hand + new Vector2(-4f, -3f), hand + new Vector2(5f, 1f), 5f, 4.4f, Palette.TntRed, CharacterMaterial.Leather, 1.8f);
        Paint.Limb(this, hand + back + new Vector2(2f, 7f + 3f * snip), hand + new Vector2(-3f, 5f), hand + new Vector2(5f, 0f), 5f, 4.4f, Palette.TntRed.Darkened(0.12f), CharacterMaterial.Leather, 1.8f);
        Vector2 J(float x, float y, float s) => hand + new Vector2(5f, 0f) + new Vector2(x, y).Rotated(a * s);
        Paint.Poly(this, [J(0f, 0.5f, -1f), J(3f, -6f, -1f), J(15f, -6.5f, -1f), J(24f, -1f, -1f), J(12f, -0.5f, -1f)], Palette.Metal, CharacterMaterial.Metal, 1.8f);
        Paint.Poly(this, [J(0f, -0.5f, 1f), J(12f, 0.5f, 1f), J(24f, 1f, 1f), J(15f, 6.5f, 1f), J(3f, 6f, 1f)], Palette.Metal.Darkened(0.12f), CharacterMaterial.Metal, 1.8f);
        Toon.Circle(this, hand + new Vector2(6f, 0f), 2.6f, Palette.Metal, 1.4f);
        DrawFist(hand + new Vector2(-6f, 2.5f), Vector2.Right);
    }

    /// <summary>Head in its own frame: the neck is the pivot, hair and helmet follow.</summary>
    private void DrawHead(bool dead, bool helmet)
    {
        var sway = G(_hair.Offset);
        DrawBackHair(sway);

        // Ear behind the cheek.
        Paint.Blob(this, new Vector2(-17.5f, -82f), new Vector2(5.4f, 6.4f), C(Palette.Skin), CharacterMaterial.Skin, 1.9f, -0.2f);
        DrawArc(new Vector2(-17.6f, -82f), 2.6f, 0.4f, 2.9f, 6, C(Palette.SkinShade.Darkened(0.18f)), 1.5f, true);

        ReadOnlySpan<Vector2> face =
        [
            new(-18.5f, -98f), new(3f, -101f), new(24f, -98f), new(27f, -86f),
            new(25f, -72f), new(15.5f, -63f), new(2f, -62.4f), new(-12.5f, -66.5f), new(-19.8f, -79f),
        ];
        Paint.Smooth(this, face, C(Palette.Skin), CharacterMaterial.Skin, 2.4f, 0f, 0.13f, 70f);
        // Painted shadows: under the helmet, jaw, and the cheeks' blush.
        this.SpanColoredPolygon([new(-18.6f, -97f), new(25f, -97f), new(26.4f, -90.4f), new(12f, -92.6f), new(-4f, -92.2f), new(-19f, -88.5f)], C(Palette.SkinShade.Darkened(0.08f)) with { A = 0.62f });
        this.SpanColoredPolygon([new(-18.8f, -84f), new(-14f, -86f), new(-11.5f, -73f), new(1f, -65f), new(1f, -63.6f), new(-12f, -67.4f), new(-18.4f, -77f)], C(Palette.SkinShade) with { A = 0.6f });
        Toon.Glow(this, new Vector2(20f, -72.5f), 7.5f, C(Palette.SkinBlush) with { A = 0.75f });
        Toon.Glow(this, new Vector2(-5f, -72f), 7.5f, C(Palette.SkinBlush) with { A = 0.7f });
        Paint.Hatch(this,
        [
            new(-9f, -72.6f), new(-7.4f, -70.4f), new(-6f, -73f), new(-4.4f, -70.8f), new(-3f, -73.2f), new(-1.4f, -71f), // cheek hatching
            new(-16f, -76f), new(-13f, -73f), new(-15f, -72.6f), new(-11.6f, -69.6f),
        ], C(Palette.SkinShade.Darkened(0.3f)) with { A = 0.7f }, 1.1f);

        DrawSideHair(sway);
        if (dead)
        {
            Toon.Circle(this, new Vector2(5f, -83f), 9f, Palette.White, 2.2f);
            Toon.Circle(this, new Vector2(20f, -82.5f), 7.8f, Palette.White, 2.2f);
            Toon.DeadEye(this, new Vector2(5f, -83f), 4.4f);
            Toon.DeadEye(this, new Vector2(20f, -82.5f), 3.8f);
            DrawMouth(new Vector2(13f, -69.2f), 0.55f, 5f, -0.8f, 0f);
        }
        else DrawFace();

        Paint.Blob(this, new Vector2(27f, -75.6f), new Vector2(5f, 4.2f), C(Palette.Skin.Lerp(Palette.SkinBlush, 0.18f)), CharacterMaterial.Skin, 1.8f);
        Toon.Glint(this, new Vector2(25.6f, -77.6f), new Vector2(27.4f, -78f), 1.3f, dead ? 0.1f : 0.6f);

        if (helmet) DrawHelmet();
        if (!dead) DrawBrows();
    }

    private void DrawBackHair(Vector2 sway)
    {
        Vector2 S(float x, float y, float k) => new(x + sway.X * k, y + sway.Y * k);
        ReadOnlySpan<Vector2> hair =
        [
            new(-14f, -95f), S(-24.5f, -91f, 0.6f), S(-21.5f, -86f, 0.45f), S(-28f, -81.5f, 0.95f), S(-22f, -78f, 0.55f),
            S(-26f, -71.5f, 1.05f), S(-18.5f, -71.5f, 0.6f), S(-17.5f, -66f, 0.85f), new(-10f, -72f),
        ];
        Paint.Poly(this, hair, C(Palette.Hair), CharacterMaterial.Fur, 2.1f, 1.1f, 0.26f, 44f);
        Paint.Hatch(this, [new(-15f, -90f), S(-22f, -88f, 0.4f), new(-15f, -83f), S(-24f, -80f, 0.6f), new(-14f, -76f), S(-21.5f, -73.5f, 0.7f)], C(Palette.HairDark), 1.5f);
    }

    /// <summary>Locks coming out of the helmet, over the temple and the forehead.</summary>
    private void DrawSideHair(Vector2 sway)
    {
        Vector2 S(float x, float y, float k) => new(x + sway.X * k, y + sway.Y * k);
        ReadOnlySpan<Vector2> temple = [new(-20.5f, -96f), new(-9f, -96f), S(-10.5f, -88.5f, 0.2f), S(-12.6f, -90f, 0.2f), S(-15f, -80.5f, 0.5f), S(-17f, -87f, 0.3f), S(-21.5f, -84f, 0.45f)];
        Paint.Poly(this, temple, C(Palette.Hair), CharacterMaterial.Fur, 1.7f, 1.4f, 0.24f, 44f);
        ReadOnlySpan<Vector2> bangs = [new(-8f, -96f), new(9f, -97f), S(5.4f, -91.6f, 0.2f), new(3.4f, -93.6f), S(-0.6f, -89.6f, 0.3f), new(-2.4f, -93f), S(-6.4f, -89.8f, 0.3f)];
        Paint.Poly(this, bangs, C(Palette.Hair.Darkened(0.08f)), CharacterMaterial.Fur, 1.5f, 1.4f, 0.24f, 44f);
    }

    private void DrawFace()
    {
        ref readonly var p = ref _pose;
        var e1 = new Vector2(4.8f, -82.6f);
        var e2 = new Vector2(20.2f, -82f);
        DrawEye(e1, 9.9f * p.EyeWide);
        DrawEye(e2, 8.4f * p.EyeWide);

        DrawMouth(new Vector2(13f, -69.2f), p.MouthOpen, p.MouthWidth, p.Smile, p.Teeth);
    }

    /// <summary>Over the helmet band: anger pushes the brows down onto the eyes, worry lifts their inner ends.</summary>
    private void DrawBrows()
    {
        float mood = _pose.Brow, press = MathF.Max(0f, mood);
        Vector2 b1 = new(4.4f, -92.4f + 2.6f * press), b2 = new(20.6f, -91.4f + 2.4f * press);
        ReadOnlySpan<Vector2> brow1 = [b1 + new Vector2(-6.6f, -2.4f * mood), b1 + new Vector2(0f, -0.8f), b1 + new Vector2(6f, 3.4f * mood)];
        ReadOnlySpan<Vector2> brow2 = [b2 + new Vector2(-4.6f, 3f * mood), b2 + new Vector2(0f, -0.8f), b2 + new Vector2(5.6f, -2.2f * mood)];
        Paint.Limb(this, brow1, 2.8f, 4f, C(Palette.HairDark), CharacterMaterial.Fur, 0.9f);
        Paint.Limb(this, brow2, 4f, 2.4f, C(Palette.HairDark), CharacterMaterial.Fur, 0.9f);
    }

    private void DrawEye(Vector2 center, float radius)
    {
        float open = Mathf.Clamp(_eyeOpen, 0f, 1f);
        if (open < 0.12f)
        {
            DrawArc(center + new Vector2(0f, -3f), radius * 0.8f, 0.35f, Mathf.Pi - 0.35f, 8, Palette.Ink, 2.5f, true);
            return;
        }

        // The upper lid closes: the white gets flatter around a point slightly below the middle.
        var c = center + new Vector2(0f, radius * 0.3f * (1f - open));
        Paint.Oval(this, c, new Vector2(radius, radius * open), Palette.White, 2.1f);
        var look = G(_pose.Look).LimitLength(1f);
        var pupil = c + look * new Vector2(radius * 0.4f, radius * 0.4f * open);
        float r = MathF.Min(radius * _pose.Pupil, radius * open * 0.75f);
        DrawCircle(pupil, r, Palette.Ink);
        DrawCircle(pupil + new Vector2(-r * 0.35f, -r * 0.4f), r * 0.34f, Palette.White);
        // Soft shadow of the lid on the white.
        DrawArc(c, radius * 0.82f * MathF.Max(open, 0.5f), Mathf.Pi + 0.5f, Mathf.Tau - 0.5f, 8, new Color(0.45f, 0.42f, 0.6f, 0.28f * open), 2.2f, true);
    }

    /// <summary>One mouth for every mood: smile, opening and clenched teeth are continuous, so expressions melt into each other.</summary>
    private void DrawMouth(Vector2 m, float open, float width, float smile, float teeth)
    {
        const int n = 7;
        float h = 11f * open;
        Span<Vector2> lips = stackalloc Vector2[n * 2 - 2];
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)(n - 1) * 2f - 1f;
            float round = 1f - u * u;
            float corner = -smile * 2.6f * (u * u - 0.35f);
            lips[i] = m + new Vector2(u * width, corner - h * 0.32f * round);
            if (i is > 0 and < n - 1) lips[n * 2 - 2 - i] = m + new Vector2(u * width * 0.94f, corner + h * 0.75f * MathF.Sqrt(round));
        }

        if (open < 0.08f)
        {
            this.SpanPolyline(lips[..n], Palette.Ink, 2.3f, true);
            return;
        }

        this.SpanColoredPolygon(lips, Palette.Mouth.Darkened(0.25f).Lerp(Palette.White, teeth));
        if (teeth > 0.5f)
        {
            Paint.Hatch(this,
            [
                m + new Vector2(-width * 0.85f, -smile), m + new Vector2(width * 0.85f, -smile),
                m + new Vector2(-width * 0.45f, -h * 0.3f), m + new Vector2(-width * 0.45f, h * 0.6f),
                m + new Vector2(0f, -h * 0.35f), m + new Vector2(0f, h * 0.7f),
                m + new Vector2(width * 0.45f, -h * 0.3f), m + new Vector2(width * 0.45f, h * 0.6f),
            ], Palette.Ink, 1f);
        }
        else
        {
            float tongue = MathF.Max(0.6f, h * 0.24f);
            this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[10], m + new Vector2(0.5f, h * 0.42f + smile * 0.6f), new Vector2(width * 0.5f, tongue)), Palette.Pink);
            if (smile > 0.5f && h > 3f)
                DrawLine(m + new Vector2(-width * 0.62f, -h * 0.12f - 0.2f * smile), m + new Vector2(width * 0.62f, -h * 0.12f - 0.2f * smile), Palette.White, 2f, true);
        }

        Paint.Ink(this, lips, 1.7f, Palette.Ink);
    }

    /// <summary>Hammered gold helmet: riveted plates, central rib, scratches, and ringed horns.</summary>
    private void DrawHelmet()
    {
        DrawHorn(new Vector2(-17f, -101f), -1f);
        DrawHorn(new Vector2(23f, -101f), 1f);

        // Little spike on top, behind the dome.
        Paint.Poly(this, [new(-0.6f, -115f), new(3.2f, -122.5f), new(7f, -115f)], C(Palette.HelmetDark), CharacterMaterial.Metal, 1.8f);

        Span<Vector2> dome = stackalloc Vector2[19];
        for (int i = 0; i < dome.Length; i++)
        {
            float a = Mathf.Pi + Mathf.Pi * i / (dome.Length - 1);
            dome[i] = new Vector2(3f + MathF.Cos(a) * 25f, -96.5f + MathF.Sin(a) * 20.5f);
        }

        Paint.Poly(this, dome, C(Palette.Helmet), CharacterMaterial.Metal, 2.5f, 0.2f, 0.32f);
        // Shadow side of the plates, then the seams.
        this.SpanColoredPolygon([new(16f, -113.6f), new(22f, -109f), new(26.8f, -101f), new(27.4f, -97f), new(17f, -97f), new(18.6f, -105f)], C(Palette.HelmetDark) with { A = 0.45f });
        this.SpanPolyline([new(-8f, -114f), new(-11.4f, -107f), new(-12.4f, -99f)], C(Palette.HelmetDark.Darkened(0.35f)), 1.5f, true);
        this.SpanPolyline([new(14f, -114f), new(17.4f, -107f), new(18.4f, -99f)], C(Palette.HelmetDark.Darkened(0.35f)), 1.5f, true);
        Paint.Limb(this, [new(3f, -115.6f), new(3.4f, -107f), new(3.2f, -99f)], 4.6f, 5.4f, C(Palette.HelmetDark.Lightened(0.1f)), CharacterMaterial.Metal, 1.3f);
        Paint.Hatch(this,
        [
            new(-7f, -107.4f), new(-3f, -104.4f), new(-5.6f, -103.6f), new(-4.2f, -108.4f), // battle scar
            new(21f, -106f), new(23.4f, -102.6f), new(19.6f, -103.4f), new(21.6f, -100.4f),
        ], C(Palette.HelmetDark.Darkened(0.5f)) with { A = 0.75f }, 1.2f);
        Toon.Glint(this, new Vector2(-16.4f, -104.5f), new Vector2(-11.5f, -110.6f), 3f, _death is null ? 0.6f : 0.1f);
        Toon.Glint(this, new Vector2(7.6f, -112.4f), new Vector2(10.6f, -111.2f), 1.8f, _death is null ? 0.55f : 0.1f);

        ReadOnlySpan<Vector2> band =
        [
            new(-23.4f, -97f), new(-10f, -100.4f), new(3f, -101.4f), new(16f, -100.4f), new(29f, -97f),
            new(28.8f, -89.6f), new(16f, -93f), new(3f, -94f), new(-10f, -93f), new(-23.2f, -89.6f),
        ];
        Paint.Poly(this, band, C(Palette.HelmetDark.Lightened(0.05f)), CharacterMaterial.Metal, 2.1f, 0f, 0.26f);
        this.SpanPolyline([new(-20.6f, -96.2f), new(-10f, -98.8f), new(3f, -99.8f), new(16f, -98.8f), new(26.4f, -96.2f)], C(Palette.Helmet.Lightened(0.3f)) with { A = 0.8f }, 1.3f, true);

        // Rivets: one draw call for the ink, one for the metal.
        Span<Vector2> rivets = stackalloc Vector2[5];
        for (int i = 0; i < rivets.Length; i++)
        {
            float k = (i - 2) / 2f;
            rivets[i] = new Vector2(3f + k * 20.5f, -96.9f + k * k * 2.9f);
        }

        Toon.JointDiscs(this, rivets, 2.4f, Palette.Ink);
        Toon.JointDiscs(this, rivets, 1.5f, C(Palette.Metal.Lightened(0.15f)));
    }

    private void DrawHorn(Vector2 at, float side)
    {
        var spine = Toon.Quadratic(stackalloc Vector2[9],
            new(at.X, at.Y + 2f), new(at.X + 15f * side, at.Y - 1f), new(at.X + 13.5f * side, at.Y - 18f));
        Paint.Limb(this, spine, 9.6f, 1.8f, C(Palette.Horn), CharacterMaterial.Horn, 2f, 0.3f, 40f);
        var n = (spine[1] - spine[0]).Normalized().Orthogonal() * 4.8f;
        var root = at + new Vector2(0f, 1.5f);
        Paint.Limb(this, [root - n, root + n], 4.6f, 4.6f, C(Palette.Metal), CharacterMaterial.Metal, 1.5f);
    }

    /// <summary>Knobbly spiked bat, drawn in its own frame: the wood grain turns with it.</summary>
    private void DrawBat(Transform2D parent, Vector2 hand, float angle)
    {
        DrawSetTransformMatrix(parent * new Transform2D(angle, hand));
        ReadOnlySpan<float> at = [31f, 41f, 51f, 59f];
        ReadOnlySpan<float> len = [8f, 9.4f, 10f, 7.6f];
        for (int i = 0; i < at.Length; i++)
        {
            float w = 5.4f + i * 0.8f, x = at[i];
            float up = len[i] + (i % 2 == 0 ? 1.2f : 0f), down = len[i] + (i % 2 == 1 ? 1.2f : 0f);
            Paint.Poly(this, [new(x - 3f, w), new(x + 0.6f, w + down), new(x + 3f, w)], Palette.Metal, CharacterMaterial.Metal, 1.6f, shade: 0.34f);
            Paint.Poly(this, [new(x - 3f, -w), new(x + 0.6f, -w - up), new(x + 3f, -w)], Palette.Metal, CharacterMaterial.Metal, 1.6f, shade: 0.34f);
        }

        Paint.Poly(this, [new(68f, 3.2f), new(78.5f, 0f), new(68f, -3.2f)], Palette.Metal, CharacterMaterial.Metal, 1.6f);
        ReadOnlySpan<Vector2> club =
        [
            new(-10f, 4f), new(10f, 4.4f), new(32f, 7.4f), new(52f, 10f), new(66f, 8.4f), new(71.5f, 0f),
            new(66f, -8.4f), new(51f, -9.6f), new(32f, -6.4f), new(10f, -4.2f), new(-10f, -4f),
        ];
        Paint.Smooth(this, club, C(Palette.Bat), CharacterMaterial.Wood, 2.3f, 0f, 0.3f, 64f);
        // Knots and nail heads.
        Toon.Ellipse(this, new Vector2(44f, 1.5f), new Vector2(4.2f, 2.6f), C(Palette.BatDark), 1.1f);
        Paint.Hatch(this, [new(38f, 4.6f), new(50f, 5f), new(39f, -2.4f), new(49f, -2.6f), new(56f, -4f), new(64f, -3.4f)], C(Palette.BatDark.Darkened(0.2f)), 1.3f);
        Toon.JointDiscs(this, [new(36f, -3.4f), new(56f, 3.6f), new(62f, -0.6f)], 1.9f, Palette.Ink);
        Toon.JointDiscs(this, [new(35.8f, -3.7f), new(55.8f, 3.3f), new(61.8f, -0.9f)], 1.1f, Palette.Metal);

        // Leather wrap and pommel.
        Paint.Limb(this, [new(-8f, 0f), new(0f, 0f), new(9f, 0f)], 8.6f, 9f, C(Palette.Leather), CharacterMaterial.Leather, 1.3f);
        Paint.Hatch(this, [new(-6f, 4f), new(-3.4f, -4f), new(-1.6f, 4.2f), new(1f, -4.2f), new(2.8f, 4.3f), new(5.4f, -4.3f), new(7f, 4.3f), new(9.4f, -4.4f)], C(Palette.BatDark), 1.4f);
        Toon.Circle(this, new Vector2(-10.5f, 0f), 4.6f, C(Palette.BatDark), 1.8f);
        DrawSetTransformMatrix(parent);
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
                // Soot from head to toe: wide white eyes with crossed pupils, helmet gone, frizzled hair instead.
                DrawBody(new Transform2D(0f, new Vector2(f, 1f), 0f, new Vector2(0f, y)), dead: true, helmet: false);
                Paint.Fluff(this, new Vector2(2f, -101f), new Vector2(25f, 13f), charred, 4.5f, 8, 7, 2.6f);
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
                DrawSetTransformMatrix(new Transform2D(t * 9f, hp).TranslatedLocal(new Vector2(-3f, 105f)));
                DrawHelmet();
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
            case DeathCause.Toxic or DeathCause.Drowned:
            {
                var water = cause == DeathCause.Toxic ? Palette.Acid : World.SeaNode.Surface;
                _tint = c => c.Lerp(water, 0.5f);
                float sink = MathF.Min(t, 0.8f) * 150f;
                DrawBody(new Transform2D(0.15f * MathF.Sin(t * 12f), new Vector2(f, 1f), 0f, new Vector2(0f, sink)), dead: true);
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
                DrawBody(new Transform2D(0f, new Vector2(1.5f * f, 0.32f), 0f, Vector2.Zero), dead: true);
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
                var pulled = new Transform2D(0.4f * MathF.Sin(t * 20f), new Vector2(f, 1f), 0f, new Vector2(0f, down));
                DrawBody(pulled, dead: true);
                DrawSetTransformMatrix(pulled);
                Paint.Limb(this, [new(-30f, -20f), new(-10f, -40f), new(20f, -30f), new(28f, -55f), new(5f, -70f)], 15f, 9f, Palette.Octopus, CharacterMaterial.Slick, 3f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
            case DeathCause.Fall:
                break;
            case DeathCause.Lava:
            {
                _tint = c => c.Lerp(Palette.LavaSurface, 0.72f);
                float sink = MathF.Min(t, 0.8f) * 140f;
                DrawBody(new Transform2D(0.2f * MathF.Sin(t * 16f), new Vector2(f, 1f), 0f, new Vector2(0f, sink)), dead: true);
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
                DrawBody(new Transform2D(-f * t * 14f, new Vector2(f * 1.15f, 0.65f), 0f, new Vector2(-f * fly, -120f * t + 320f * t * t)), dead: true);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
            case DeathCause.Laser:
            {
                var charred = new Color("24181a");
                _tint = c => charred.Lerp(c, 0.12f);
                var zapped = new Transform2D(0f, new Vector2(f, 1f), 0f, Vector2.Zero);
                DrawBody(zapped, dead: true);
                DrawSetTransformMatrix(zapped);
                DrawLine(new Vector2(-50f, -52f), new Vector2(50f, -52f), Palette.LaserRed with { A = 1f - MathF.Min(1f, t * 1.2f) }, 8f, true);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
        }

        _tint = c => c;
    }
}
