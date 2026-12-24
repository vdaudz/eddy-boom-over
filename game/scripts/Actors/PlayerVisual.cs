using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Geometry;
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
    private readonly FollowThrough _chest = new(2.8f, 0.36f, 0.03f, 6f); // the chest lags behind sudden changes of speed (CP-15)
    private System.Numerics.Vector2 _cruise;                              // smoothed velocity: what the body is used to
    private Transform2D _head = Transform2D.Identity;                     // canvas transform of the head just drawn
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
        _chest.Kick(new System.Numerics.Vector2(0f, 90f * strength));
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
        _chest.Reset();
        _cruise = System.Numerics.Vector2.Zero;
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
            _chest.Update(dt, local - _cruise);
            _cruise = Damp.To(_cruise, local, 7f, dt);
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
        // Half of the squash goes through the whole body, the rest through the spine (CP-15).
        sy *= 1f + q * 0.55f;
        sx *= 1f - q * 0.45f;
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
        if (_p.Magic.IsMonster) DrawMonster(xf, onFloor, running);
        else PaintBody(xf);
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
    private void DrawMonster(Transform2D place, bool onFloor, bool running)
    {
        // The whole lump stomps: shoulders against hips, belly behind.
        float phase = _anim.RunPhase, run = running ? 1f : 0f, s = MathF.Sin(phase) * run;
        float squash = (onFloor ? 1f + 0.05f * MathF.Sin(phase * 2f) * run + 0.03f * MathF.Sin(_time * 4f) : 1.1f), up = onFloor ? 0f : -40f;
        var spine = new Core.Animation.SpineWarp(MonsterArt.Waist, MonsterArt.SpineLength, new(3f * s, 0f), 0.08f * s, 0.16f * run + 0.1f * MathF.Sin(phase - 0.9f) * run, squash);
        Vector2 Foot(float offset, float x) => running ? new Vector2(x, 0f) + G(Core.Animation.Stride.Foot(phase / Mathf.Tau + offset, 0.4f, 19f, 13f)) : new Vector2(x, onFloor ? 0f : -7f);
        var pose = new MonsterPose(spine, new Vector2(-48f + 14f * s, -40f + up - 6f * s), new Vector2(50f - 16f * s, -46f + up + 6f * s), Foot(0f, -16f), Foot(0.5f, 16f),
            0.55f + 0.45f * MathF.Sin(_time * 9f), new Vector2(1f, 0f), 0.24f, -5f * MathF.Sin(phase - 1.4f) * run, false);
        var skin = Palette.Tunic.Lightened(0.12f);
        Paint.BeginInk();
        Lump();
        Paint.BeginFill(this, place * new Vector2(0f, -58f), 66f);
        Lump();
        Paint.End();
        DrawSetTransformMatrix(place);

        void Lump()
        {
            MonsterArt.Body(this, place, skin, _time, pose);
            Paint.Place(this, place * Paint.On(spine, new Vector2(0f, -96f)));
            DrawHorn(new Vector2(-24f, 0f), -1f);
            DrawHorn(new Vector2(25f, 0f), 1f);
            Paint.Smooth(this, [new(-29f, 3f), new(-25f, -14f), new(-10f, -23f), new(10f, -23f), new(25f, -14f), new(30f, 3f), new(0f, 6f)], Palette.Helmet, CharacterMaterial.Metal, 2.8f, 0f, 0.4f);
            Paint.Limb(this, [new(-28f, 1f), new(0f, 4f), new(29f, 1f)], 6f, 6f, Palette.HelmetDark, CharacterMaterial.Metal, 1.4f);
            MonsterArt.FrontArm(this, place, skin, pose);
        }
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
    private static readonly Vector2 FrontShoulder = G(EddyArm.FrontShoulder);
    private static readonly Vector2 BackShoulder = G(EddyArm.BackShoulder);
    private const float SpineLength = 26f;
    private const float LegLength = 27.5f;

    private static Vector2 G(System.Numerics.Vector2 v) => new(v.X, v.Y);

    /// <summary>Rotation by <paramref name="angle"/> around <paramref name="pivot"/>, then a shift.</summary>
    private static Transform2D Around(Vector2 pivot, float angle, Vector2 shift) =>
        new Transform2D(angle, pivot + shift).TranslatedLocal(-pivot);

    /// <summary>One silhouette, one light (CP-14): all the ink first, then all the fills over it.</summary>
    private void PaintBody(Transform2D xf, bool dead = false, bool helmet = true)
    {
        Paint.BeginInk();
        DrawBody(xf, dead, helmet);
        Paint.BeginFill(this, xf * new Vector2(2f, -60f), 62f * xf.Y.Length());
        DrawBody(xf, dead, helmet);
        Paint.End();
        DrawSetTransformMatrix(xf);
    }

    /// <summary>Whole body in the current pose. <paramref name="xf"/> is the canvas transform of the feet origin.</summary>
    private void DrawBody(Transform2D xf, bool dead, bool helmet)
    {
        ref readonly var p = ref _pose;
        // The spine bends from the hips to the neck; everything worn on the torso bends with it.
        var lag = G(_chest.Offset);
        float stretch = Mathf.Clamp(1f + p.Stretch + 0.6f * _squash.Value - lag.Y * 0.02f, 0.76f, 1.26f);
        var spine = new SpineWarp(Waist.ToNumerics(), SpineLength, p.Hips, p.HipTilt + lag.X * 0.045f, p.Torso, stretch);
        var upper = xf * Around(Neck, p.Torso, G(spine.Map(Neck.ToNumerics())) - Neck);
        _head = upper * Around(Neck, p.HeadTilt + _hair.Offset.X * 0.012f, G(p.Head));
        bool climbing = _p.Motor.IsClimbing && !dead;
        bool stowed = p.BatStow > 0.5f;
        var batHand = FrontShoulder + G(p.FrontHand);
        var batAt = batHand.Lerp(new Vector2(-15f, -58f), p.BatStow);

        // --- Behind the torso: stowed bat, backpack ---
        Paint.Place(this, upper);
        if (stowed) DrawBat(upper, batAt, p.BatAngle);
        DrawPack(upper);

        // --- Legs: the hips move, the planted foot does not ---
        DrawLeg(xf, G(spine.Map(new(-7f, -37f))), G(p.BackFoot), p.BackTilt, near: false);
        DrawLeg(xf, G(spine.Map(new(7f, -37f))), G(p.FrontFoot), p.FrontTilt, near: true);

        Paint.Place(this, xf);
        Paint.Bend(spine);
        DrawTunic(p.Torso - p.HipTilt);
        Paint.Unbend();
        Paint.Place(this, upper);

        // --- What is held, the arm that holds it, then the free arm in front of everything ---
        var grip = Vector2.FromAngle(p.BatAngle);
        bool defusing = _defuseT >= 0f && !dead && !climbing;
        if (defusing) DrawPliers(batHand + new Vector2(6f, -1.5f));
        else if (!stowed)
        {
            if (_p.Swing.IsSwinging && !Paint.Inking) DrawSwingSmear(batHand - grip * 22f, p.BatAngle);
            DrawBat(upper, batAt, p.BatAngle);
        }

        bool bothHands = _p.Swing.IsSwinging && !dead;
        DrawArm(FrontShoulder, p.FrontHand, near: false, defusing ? Vector2.Right : stowed ? null : grip);
        DrawArm(BackShoulder, p.BackHand, near: true, bothHands ? grip : defusing ? Vector2.Right : null);

        Paint.Place(this, _head);
        DrawHead(dead, helmet);
    }

    /// <summary>
    /// One arm (CP-18): a single curve from the shoulder to the hand. The sleeve continues the tunic, its line only fades in
    /// away from the shoulder; hand and forearm share one outline.
    /// </summary>
    /// <param name="hand">From the shoulder.</param>
    /// <param name="grip">Direction of the handle held in the fist, null for an empty hand.</param>
    private void DrawArm(Vector2 shoulder, System.Numerics.Vector2 hand, bool near, Vector2? grip = null)
    {
        var elbow = EddyArm.Elbow(hand);
        Span<System.Numerics.Vector2> curve = stackalloc System.Numerics.Vector2[13];
        LimbMesh.Joint(System.Numerics.Vector2.Zero, elbow, hand, curve);
        Span<Vector2> arm = stackalloc Vector2[curve.Length];
        for (int i = 0; i < arm.Length; i++) arm[i] = shoulder + G(curve[i]);
        // Thinner when it reaches far: same volume.
        float thick = Mathf.Lerp(1.04f, 0.94f, Mathf.Clamp(hand.Length() / EddyArm.Reach, 0f, 1f));
        var skin = C(near ? Palette.Skin : Palette.Skin.Darkened(0.05f));
        var cloth = C(near ? Palette.Tunic : Palette.Tunic.Darkened(0.06f));

        // Bare forearm and hand.
        var bare = arm[4..];
        float w0 = 8.8f * thick, w1 = 7f * thick;
        var at = arm[^1];
        var along = (arm[^1] - arm[^4]).Normalized();
        var turn = (grip ?? along).Angle();
        var size = grip is null ? new Vector2(6f, 5.2f) : new Vector2(5.8f, 6f);
        var palm = grip is null ? at + along * 1.6f : at;
        // The thumb lies on the handle, or in front of the empty hand.
        var thumb = grip is { } g ? palm + g * 4.4f - along * 0.8f : palm + along.Orthogonal() * -4f + along * 0.6f;
        // Outlines first, then plain fills over them: no line and no change of light between forearm, palm and thumb.
        const float light = 0.07f;
        Paint.Limb(this, bare, w0, w1, skin, CharacterMaterial.Skin, 2.1f, light);
        Paint.Blob(this, palm, size, skin, CharacterMaterial.Skin, 2.1f, turn, light);
        Paint.Blob(this, thumb, new Vector2(2.6f, 2.4f), skin, CharacterMaterial.Skin, 2.1f, turn, light);
        if (!Paint.Inking)
        {
            Paint.Limb(this, bare, w0 - 0.6f, w1 - 0.6f, skin, CharacterMaterial.Skin, 0f, light, seam: false);
            Paint.Blob(this, palm, size - new Vector2(0.8f, 0.8f), skin, CharacterMaterial.Skin, 0f, turn, light, seam: false);
            Paint.Blob(this, thumb, new Vector2(1.9f, 1.7f), skin, CharacterMaterial.Skin, 0f, turn, light, seam: false);
            // One line for the closed fingers.
            var across = Vector2.FromAngle(turn);
            var side = across.Orthogonal();
            if (grip is not null) Paint.Line(this, [palm - across * 1.6f + side * 0.2f, palm - across * 1.4f + side * 3.4f], Paint.Seam(skin), 1.1f);
        }

        // Sleeve, down to the middle of the upper arm. The outline starts inside the shoulder, where the wider fill hides it.
        var sleeve = arm[..6];
        float s0 = 13f, s1 = 11.6f * thick;
        Paint.Limb(this, sleeve, s0 - 3.4f, s1, cloth, CharacterMaterial.Cloth, 2.1f, 0.12f);
        Paint.Limb(this, sleeve, s0, Paint.Inking ? s1 : s1 - 0.6f, cloth, CharacterMaterial.Cloth, Paint.Inking ? 2.1f : 0f, 0.12f, seam: false);
    }

    /// <summary>Leather pack hanging from the shoulders: swings and bounces after the body.</summary>
    private void DrawPack(Transform2D upper)
    {
        var sway = G(_pack.Offset);
        Paint.Place(this, upper * Around(new Vector2(-11f, -68f), -sway.X * 0.035f, new Vector2(sway.X * 0.25f, sway.Y * 0.6f)));
        // The bag itself is soft: it sags when the body goes up, and gathers when it falls.
        float sag = Mathf.Clamp(sway.Y, -4f, 4f) * 0.7f;
        ReadOnlySpan<Vector2> body = [new(-27f, -69f), new(-11f, -71f), new(-8f, -56f), new(-9f, -44f + sag * 0.6f), new(-20f, -40.5f + sag), new(-28.5f, -46f + sag), new(-30f, -57f)];
        var leather = C(Palette.Leather.Darkened(0.06f));
        Paint.Smooth(this, body, leather, CharacterMaterial.Leather, 2.3f, shade: 0.28f);
        // Rolled blanket on top, pocket, flap and buckle.
        Paint.Limb(this, [new(-30f, -70f), new(-20f, -72.5f), new(-11f, -72f)], 7.5f, 7.5f, C(Blanket), CharacterMaterial.Cloth, 1.9f);
        Paint.Hatch(this, [new(-24.5f, -75f), new(-23.5f, -67.6f), new(-16.5f, -76f), new(-16f, -68.4f)], C(Palette.BatDark), 2f);
        ReadOnlySpan<Vector2> flap = [new(-28.4f, -67f), new(-11f, -69f), new(-10f, -59f), new(-18f, -54.6f + sag * 0.3f), new(-28.6f, -58f)];
        Paint.Smooth(this, flap, C(Palette.Leather.Lightened(0.06f)), CharacterMaterial.Leather, 1.9f, 0.3f);
        Paint.Smooth(this, [new(-22.5f, -58f), new(-16.5f, -58.5f), new(-16f, -52f), new(-22f, -51.5f)], C(Palette.Gold), CharacterMaterial.Metal, 1.5f);
        Paint.Place(this, upper);
    }

    private void DrawLeg(Transform2D xf, Vector2 hip, Vector2 sole, float tilt, bool near)
    {
        // Pitch around the ball of the foot when pushing off, around the heel when landing: the boot never sinks into the ground.
        var ball = new Vector2(7.4f, 10f);
        var pivot = tilt > 0f ? ball : new Vector2(-6.4f, 10f);
        var ankle = sole + new Vector2(0f, -8.5f) + pivot - pivot.Rotated(tilt);
        var pants = C(near ? Palette.Pants : Palette.Pants.Darkened(0.24f));
        var knee = Paint.Elbow(hip, ankle, 14.3f, 1f);
        // Same volume whatever the length.
        float thick = Mathf.Clamp(MathF.Sqrt(LegLength / MathF.Max(1f, hip.DistanceTo(ankle))), 0.86f, 1.14f);
        Paint.Place(this, xf);
        Paint.Limb(this, hip, knee, ankle, 14f * thick, 9.4f * thick, pants, CharacterMaterial.Cloth, 2.2f, 0.3f);
        if (near)
        {
            // Knee patch.
            var shin = (ankle - knee).Normalized();
            Paint.Place(this, xf * new Transform2D(shin.Angle() - Mathf.Pi * 0.5f, hip.Lerp(ankle, 0.5f).Lerp(knee, 0.8f)));
            Paint.Smooth(this, [new(-3.6f, -3.4f), new(3.4f, -3.8f), new(3.8f, 3.2f), new(-3.2f, 3.6f)], C(Palette.Pants.Lightened(0.14f)), CharacterMaterial.Cloth, 1.1f, 0.8f);
        }

        Paint.Place(this, xf * new Transform2D(tilt, ankle));
        var boot = C(near ? Palette.Boots : Palette.Boots.Darkened(0.2f));
        // The toes stay flat while the heel comes up: the sole rolls.
        float roll = MathF.Max(0f, tilt) * 0.8f;
        Vector2 T(float x, float y) => ball + (new Vector2(x, y) - ball).Rotated(-roll * Damp.Step(4f, 12f, x));
        ReadOnlySpan<Vector2> shape =
        [
            new(-6f, -4.5f), new(5.4f, -4.5f), new(6.2f, 0.6f), T(10.6f, 1.8f), T(15.4f, 4f), T(17f, 8f),
            T(14.6f, 10f), ball, new(-4f, 10f), new(-7.4f, 8.6f), new(-7.6f, 3f),
        ];
        Paint.Smooth(this, shape, boot, CharacterMaterial.Leather, 2.2f, 0.4f, 0.3f);
        Paint.Line(this, [new(-6.2f, 8.4f), ball + new Vector2(-1f, -1.6f), T(15.4f, 8.4f)], C(Palette.BatDark.Darkened(0.2f)), 2.2f);
        Paint.Hatch(this, [new(1.2f, -0.5f), new(6f, 1f), new(1.6f, 2.4f), new(6.6f, 3.4f)], Paint.Seam(boot), 1.2f);

        // Fluffy cuff, melting into the boot.
        ReadOnlySpan<Vector2> cuff =
        [
            new(-7.8f, -5.6f), new(-4.4f, -8.8f), new(-0.4f, -7.6f), new(3.6f, -9f), new(7.4f, -5.8f),
            new(5.8f, -1.8f), new(2.6f, -3f), new(-0.6f, -0.8f), new(-3.6f, -2.8f), new(-6.6f, -1.4f),
        ];
        Paint.Smooth(this, cuff, C(near ? Palette.FurTrim : Palette.FurTrimShade), CharacterMaterial.Fur, 1.7f, 1.4f, 0.18f, 40f);
        Paint.Place(this, xf);
    }

    /// <summary>Tunic, along the spine: the torn hem trails behind the body and flies up during a fall.</summary>
    /// <param name="bend">Angle between the chest and the hips: the cloth creases on the inner side.</param>
    private void DrawTunic(float bend)
    {
        var hem = G(_hem.Offset);
        Vector2 H(float x, float y, float k) => new(x + hem.X * k, y + Mathf.Clamp(hem.Y, -6.2f, 2.5f) * k);
        ReadOnlySpan<Vector2> tunic =
        [
            new(-15f, -67f), new(-8f, -70f), new(8f, -70f), new(15f, -67f), new(17f, -61f), new(17.2f, -55f), new(16.6f, -50f), new(16.8f, -45f), new(18f, -40f),
            H(20.5f, -34.5f, 0.8f), H(14.8f, -28.5f, 1.05f), H(9.4f, -33.4f, 0.85f), H(3.6f, -26.8f, 1.1f), H(-2.6f, -33.6f, 0.85f),
            H(-8.6f, -27.8f, 1.1f), H(-14f, -33f, 0.9f), H(-20f, -32f, 1f), new(-18.2f, -40f), new(-17f, -45f), new(-16.6f, -50f), new(-17f, -55f), new(-17f, -61f),
        ];
        var cloth = C(Palette.Tunic);
        Paint.Poly(this, tunic, cloth, CharacterMaterial.Cloth, 2.4f, 0f, 0.32f);
        var fold = C(Palette.TunicDark.Darkened(0.2f));
        Paint.Hatch(this,
        [
            new(-10f, -41f), H(-12f, -34.5f, 0.8f), new(-3f, -41f), H(-3.4f, -36.5f, 0.8f), new(5f, -41f), H(6.8f, -34f, 0.8f), new(12f, -41f), H(14.6f, -33f, 0.8f),
        ], fold with { A = 0.6f }, 1.5f);
        float crease = Mathf.Clamp(MathF.Abs(bend) * 5f - 0.3f, 0f, 1f);
        if (crease > 0.02f)
        {
            float side = MathF.Sign(bend);
            Paint.Hatch(this, [new(side * 15.4f, -53.5f), new(side * 8f, -52f), new(side * 15.2f, -57.6f), new(side * 9.6f, -57f)], fold with { A = 0.8f * crease }, 1.6f);
        }

        // Shoulder strap and belt, with a hammered buckle.
        Paint.Limb(this, [new(-5f, -68f), new(0f, -62.6f), new(5f, -57.4f), new(10f, -52.4f), new(14.6f, -48f)], 5f, 5f, C(Palette.Leather), CharacterMaterial.Leather, 1.5f);
        ReadOnlySpan<Vector2> belt =
        [
            new(-17.6f, -48.6f), new(-9f, -48f), new(0f, -47.6f), new(9f, -48f), new(17.4f, -48.8f), new(17.9f, -41.4f), new(9f, -40.6f), new(0f, -40.2f), new(-9f, -40.6f), new(-18f, -41.2f),
        ];
        Paint.Poly(this, belt, C(Palette.Leather.Darkened(0.06f)), CharacterMaterial.Leather, 1.9f);
        ReadOnlySpan<Vector2> buckle = [new(-3.8f, -50f), new(6.2f, -50.2f), new(6.6f, -39.6f), new(-3.6f, -39.2f)];
        Paint.Poly(this, buckle, C(Palette.Gold), CharacterMaterial.Metal, 1.8f, 0f, 0.34f);
        Paint.Patch(this, [new(-0.8f, -47f), new(3.6f, -47f), new(3.6f, -42.4f), new(-0.8f, -42.4f)], C(Palette.HelmetDark.Darkened(0.35f)));
        Paint.Glint(this, new Vector2(-1.8f, -48.2f), new Vector2(3.2f, -48.4f), 1.3f, 0.7f);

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
        Paint.Blob(this, hand + new Vector2(6f, 0f), new Vector2(2.6f, 2.6f), Palette.Metal, CharacterMaterial.Metal, 1.4f);
    }

    /// <summary>Head in its own frame: the neck is the pivot, hair and helmet follow.</summary>
    private void DrawHead(bool dead, bool helmet)
    {
        var sway = G(_hair.Offset);
        DrawBackHair(sway);

        ReadOnlySpan<Vector2> face =
        [
            new(-18.5f, -98f), new(3f, -101f), new(24f, -98f), new(27f, -86f),
            new(25f, -72f), new(15.5f, -63f), new(2f, -62.4f), new(-12.5f, -66.5f), new(-19.8f, -79f),
        ];
        var skin = C(Palette.Skin);
        Paint.Smooth(this, face, skin, CharacterMaterial.Skin, 2.4f, 0f, 0.2f, 70f);
        if (!Paint.Inking)
        {
            // Shadow of the helmet, and blush.
            this.SpanPolygon([new(-18.6f, -97f), new(25f, -97f), new(26.6f, -88f), new(4f, -91f), new(-19.4f, -86f)],
                [C(Palette.SkinShade.Darkened(0.15f)) with { A = 0.75f }, C(Palette.SkinShade.Darkened(0.15f)) with { A = 0.75f }, C(Palette.SkinShade) with { A = 0f }, C(Palette.SkinShade) with { A = 0f }, C(Palette.SkinShade) with { A = 0f }]);
            Toon.Glow(this, new Vector2(20f, -72.5f), 7.5f, C(Palette.SkinBlush) with { A = 0.75f });
            Toon.Glow(this, new Vector2(-5f, -72f), 8.5f, C(Palette.SkinBlush) with { A = 0.7f });
        }

        DrawSideHair(sway);
        if (!Paint.Inking)
        {
            if (dead)
            {
                Paint.Oval(this, new Vector2(5f, -83f), new Vector2(9f, 9f), Palette.White, 2.4f);
                Paint.Oval(this, new Vector2(20f, -82.5f), new Vector2(7.8f, 7.8f), Palette.White, 2.4f);
                Toon.DeadEye(this, new Vector2(5f, -83f), 4.4f);
                Toon.DeadEye(this, new Vector2(20f, -82.5f), 3.8f);
                DrawMouth(new Vector2(13f, -69.2f), 0.55f, 5f, -0.8f, 0f);
            }
            else DrawFace();
        }

        if (!helmet) return;
        // Heavy helmet: hops a little on the head at each shock.
        Paint.Place(this, _head * new Transform2D(sway.X * 0.008f, new Vector2(0f, Mathf.Clamp(-MathF.Abs(sway.Y) * 0.35f, -2f, 0f))));
        DrawHelmet();
        Paint.Place(this, _head);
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
    }

    /// <summary>Locks coming out of the helmet, over the temple and the forehead.</summary>
    private void DrawSideHair(Vector2 sway)
    {
        Vector2 S(float x, float y, float k) => new(x + sway.X * k, y + sway.Y * k);
        ReadOnlySpan<Vector2> locks =
        [
            new(-20.5f, -97f), new(9f, -98f), S(5.4f, -91.6f, 0.2f), new(3.4f, -93.6f), S(-0.6f, -89.6f, 0.3f), new(-2.8f, -93f), S(-7f, -89f, 0.3f), new(-9.4f, -91.6f),
            S(-12f, -86.5f, 0.35f), S(-13.6f, -89f, 0.25f), S(-16f, -80.5f, 0.5f), S(-17.6f, -86.6f, 0.3f), S(-21.8f, -83f, 0.45f),
        ];
        Paint.Poly(this, locks, C(Palette.Hair), CharacterMaterial.Fur, 1.7f, 1.4f, 0.24f, 44f);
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
        Paint.Patch(this, [new(16f, -113.6f), new(22f, -109f), new(26.8f, -101f), new(27.4f, -97f), new(17f, -97f), new(18.6f, -105f)], C(Palette.HelmetDark) with { A = 0.45f });
        Paint.Line(this, [new(-8f, -114f), new(-11.4f, -107f), new(-12.4f, -99f)], C(Palette.HelmetDark.Darkened(0.35f)), 1.4f);
        Paint.Line(this, [new(14f, -114f), new(17.4f, -107f), new(18.4f, -99f)], C(Palette.HelmetDark.Darkened(0.35f)), 1.4f);
        Paint.Limb(this, [new(3f, -115.6f), new(3.4f, -107f), new(3.2f, -99f)], 4.6f, 5.4f, C(Palette.HelmetDark.Lightened(0.1f)), CharacterMaterial.Metal, 1.3f);
        Paint.Hatch(this,
        [
            new(-7f, -107.4f), new(-3f, -104.4f), new(-5.6f, -103.6f), new(-4.2f, -108.4f), // battle scar
            new(21f, -106f), new(23.4f, -102.6f), new(19.6f, -103.4f), new(21.6f, -100.4f),
        ], C(Palette.HelmetDark.Darkened(0.5f)) with { A = 0.75f }, 1.2f);
        Paint.Glint(this, new Vector2(-16.4f, -104.5f), new Vector2(-11.5f, -110.6f), 3f, _death is null ? 0.6f : 0.1f);
        Paint.Glint(this, new Vector2(7.6f, -112.4f), new Vector2(10.6f, -111.2f), 1.8f, _death is null ? 0.55f : 0.1f);

        ReadOnlySpan<Vector2> band =
        [
            new(-23.4f, -97f), new(-10f, -100.4f), new(3f, -101.4f), new(16f, -100.4f), new(29f, -97f),
            new(28.8f, -89.6f), new(16f, -93f), new(3f, -94f), new(-10f, -93f), new(-23.2f, -89.6f),
        ];
        Paint.Poly(this, band, C(Palette.HelmetDark.Lightened(0.05f)), CharacterMaterial.Metal, 2.1f, 0f, 0.26f);
        if (Paint.Inking) return;
        Paint.Line(this, [new(-20.6f, -96.2f), new(-10f, -98.8f), new(3f, -99.8f), new(16f, -98.8f), new(26.4f, -96.2f)], C(Palette.Helmet.Lightened(0.3f)) with { A = 0.8f }, 1.3f);

        // Rivets: one draw call for the ink, one for the metal.
        Span<Vector2> rivets = stackalloc Vector2[5];
        for (int i = 0; i < rivets.Length; i++)
        {
            float k = (i - 2) / 2f;
            rivets[i] = new Vector2(3f + k * 20.5f, -96.9f + k * k * 2.9f);
        }

        Toon.JointDiscs(this, rivets, 2.3f, Paint.Seam(C(Palette.HelmetDark)));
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
        Paint.Place(this, parent * new Transform2D(angle, hand));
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
        Paint.Blob(this, new Vector2(44f, 1.5f), new Vector2(4.2f, 2.6f), C(Palette.BatDark), CharacterMaterial.Wood, 1.1f);
        Paint.Hatch(this, [new(38f, 4.6f), new(50f, 5f), new(39f, -2.4f), new(49f, -2.6f), new(56f, -4f), new(64f, -3.4f)], C(Palette.BatDark.Darkened(0.2f)), 1.3f);
        if (!Paint.Inking)
        {
            Toon.JointDiscs(this, [new(36f, -3.4f), new(56f, 3.6f), new(62f, -0.6f)], 1.8f, Paint.Seam(C(Palette.Bat)));
            Toon.JointDiscs(this, [new(35.8f, -3.7f), new(55.8f, 3.3f), new(61.8f, -0.9f)], 1.1f, Palette.Metal);
        }

        // Leather wrap and pommel.
        Paint.Limb(this, [new(-8f, 0f), new(0f, 0f), new(9f, 0f)], 8.6f, 9f, C(Palette.Leather), CharacterMaterial.Leather, 1.3f);
        Paint.Hatch(this, [new(-6f, 4f), new(-3.4f, -4f), new(-1.6f, 4.2f), new(1f, -4.2f), new(2.8f, 4.3f), new(5.4f, -4.3f), new(7f, 4.3f), new(9.4f, -4.4f)], C(Palette.BatDark), 1.4f);
        Paint.Blob(this, new Vector2(-10.5f, 0f), new Vector2(4.6f, 4.6f), C(Palette.BatDark), CharacterMaterial.Wood, 1.8f);
        Paint.Place(this, parent);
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
                PaintBody(new Transform2D(0f, new Vector2(f, 1f), 0f, new Vector2(0f, y)), dead: true, helmet: false);
                DrawSetTransformMatrix(_head);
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
                var flying = new Transform2D(t * 9f, hp).TranslatedLocal(new Vector2(-3f, 105f));
                Paint.BeginInk();
                Paint.Place(this, flying);
                DrawHelmet();
                Paint.BeginFill(this, hp, 24f);
                Paint.Place(this, flying);
                DrawHelmet();
                Paint.End();
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
            case DeathCause.Toxic or DeathCause.Drowned:
            {
                var water = cause == DeathCause.Toxic ? Palette.Acid : World.SeaNode.Surface;
                _tint = c => c.Lerp(water, 0.5f);
                float sink = MathF.Min(t, 0.8f) * 150f;
                PaintBody(new Transform2D(0.15f * MathF.Sin(t * 12f), new Vector2(f, 1f), 0f, new Vector2(0f, sink)), dead: true);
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
                PaintBody(new Transform2D(0f, new Vector2(1.5f * f, 0.32f), 0f, Vector2.Zero), dead: true);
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
                PaintBody(pulled, dead: true);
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
                PaintBody(new Transform2D(0.2f * MathF.Sin(t * 16f), new Vector2(f, 1f), 0f, new Vector2(0f, sink)), dead: true);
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
                PaintBody(new Transform2D(-f * t * 14f, new Vector2(f * 1.15f, 0.65f), 0f, new Vector2(-f * fly, -120f * t + 320f * t * t)), dead: true);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
            case DeathCause.Laser:
            {
                var charred = new Color("24181a");
                _tint = c => charred.Lerp(c, 0.12f);
                var zapped = new Transform2D(0f, new Vector2(f, 1f), 0f, Vector2.Zero);
                PaintBody(zapped, dead: true);
                DrawSetTransformMatrix(zapped);
                DrawLine(new Vector2(-50f, -52f), new Vector2(50f, -52f), Palette.LaserRed with { A = 1f - MathF.Min(1f, t * 1.2f) }, 8f, true);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
        }

        _tint = c => c;
    }
}
