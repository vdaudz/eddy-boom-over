using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Player;
using EddyBoomOver.Core.Progress;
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
    private float? _groundBelow;
    private float _respawnPop;    // 1 -> 0
    private float _defuseT = -1f;
    private DeathCause? _death;
    private float _deathT;
    private Func<Color, Color> _tint = c => c;

    public PlayerVisual(PlayerNode player)
    {
        _p = player;
        Name = "Visual";
    }

    public bool Invulnerable { get; set; }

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
        Fx?.Sparkle(_p.GlobalPosition + new Vector2(0f, -50f), Palette.White, 8);
    }

    public void Tick(float dt)
    {
        _time += dt;
        float speed = MathF.Abs(_p.Velocity.X);
        if (_p.Motor.IsClimbing) _runPhase += MathF.Abs(_p.Velocity.Y) * dt * 0.045f;
        else _runPhase += speed * dt * 0.032f;
        _flip = MathF.Max(0f, _flip - dt * 3.2f);
        _squash.Update(dt);

        bool onFloor = _p.IsOnFloor();
        bool alive = _death is null;
        float leanTarget = alive && !_p.Motor.IsClimbing ? Mathf.Clamp(_p.Velocity.X * _p.Facing / 420f, -1f, 1f) * (onFloor ? 0.1f : 0.06f) : 0f;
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

        _groundBelow = alive ? Toon.GroundDistance(_p, _p.GlobalPosition + new Vector2(0f, -30f)) - 30f : null;
        _respawnPop = MathF.Max(0f, _respawnPop - dt * 4f);
        if (_defuseT >= 0f)
        {
            _defuseT += dt;
            if (_defuseT > PlayerNode.DefuseDuration) _defuseT = -1f;
        }

        if (_death is not null) _deathT += dt;
        Modulate = Invulnerable && _death is null && (int)(_time * 14f) % 2 == 0 ? new Color(1, 1, 1, 0.35f) : Colors.White;
        QueueRedraw();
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
        var v = _p.Velocity;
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
            .Rotated(_flip > 0f ? 0f : lean).Scaled(new Vector2(sx * f * pop, sy * pop));
        DrawSetTransformMatrix(xf);
        DrawBody(onFloor);
        DrawSetTransformMatrix(Transform2D.Identity);

        if (_respawnPop > 0f)
        {
            DrawArc(new Vector2(0f, -50f), 40f + 80f * (1f - _respawnPop), 0f, Mathf.Tau, 32, Palette.White with { A = _respawnPop }, 6f, true);
        }
    }

    private Color C(Color c) => _tint(c);

    /// <summary>Victory pose once the level is complete: bat raised, little hops.</summary>
    private bool Cheering => _p.IsLocked && _death is null && _p.IsOnFloor();

    private void DrawBody(bool onFloor)
    {
        var v = _p.Velocity;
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
            Toon.Stroke(this, backShoulder, backHand, 8f, C(Palette.Skin.Darkened(0.14f)), 3.5f);
            Toon.Circle(this, backHand, 6f, C(Palette.Skin.Darkened(0.14f)), 3f);
        }

        // --- Backpack (bounces slightly out of phase) ---
        float pack = running ? 2f * MathF.Cos(_runPhase * 2f) : 0f;
        Toon.Poly(this, [new(-25f, -70f + pack), new(-10f, -72f + pack), new(-10f, -44f + pack), new(-27f, -46f + pack)], C(Palette.Leather), 4f);
        DrawLine(new Vector2(-23f, -58f + pack), new Vector2(-12f, -59f + pack), C(Palette.BatDark), 3f, true);

        // --- Legs: two bones with a knee, back leg first ---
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

            var col = C(leg < 0 ? Palette.Pants.Darkened(0.2f) : Palette.Pants);
            Toon.Polyline(this, [hip, Knee(hip, foot), foot], 10f, col, 3.5f);
            var boot = C(leg < 0 ? Palette.Boots.Darkened(0.15f) : Palette.Boots);
            Toon.Ellipse(this, foot + new Vector2(5f, -3f).Rotated(tilt), new Vector2(12.5f, 7.5f), boot, 3.5f, tilt);
            Toon.Polyline(this, [foot + new Vector2(-4f, -8f).Rotated(tilt), foot + new Vector2(6f, -9f).Rotated(tilt)], 3f, C(Palette.Horn), 2.5f);
        }

        // --- Tunic with jagged hem, shaded on the back side ---
        Vector2[] tunic =
        [
            new(-15f, -68f), new(15f, -68f), new(19f, -36f), new(13f, -29f), new(7f, -35f),
            new(1f, -28f), new(-5f, -35f), new(-11f, -29f), new(-19f, -36f),
        ];
        DrawColoredPolygon(tunic, C(Palette.Tunic));
        DrawColoredPolygon([new(-15f, -68f), new(-5f, -68f), new(-7f, -42f), new(-5f, -35f), new(-11f, -29f), new(-19f, -36f)], C(Palette.TunicDark));
        DrawColoredPolygon([new(9f, -66f), new(14f, -66f), new(16.5f, -44f), new(12f, -44f)], C(Palette.Tunic.Lightened(0.18f)));
        Toon.Closed(this, tunic, Palette.Ink, 4.5f);
        DrawLine(new Vector2(-12f, -66f), new Vector2(12f, -47f), C(Palette.Leather), 5f, true);
        Toon.Rect(this, new Rect2(-17f, -49f, 34f, 7f), C(Palette.Leather), 3f);
        Toon.Rect(this, new Rect2(-3f, -50f, 8f, 9f), C(Palette.Gold), 2.5f);

        // --- Front arm + bat (or pliers / climbing hands) ---
        var shoulder = new Vector2(4f, -62f);
        if (climbing)
        {
            DrawBat(new Vector2(-14f, -60f), -2.5f);
            Toon.Stroke(this, shoulder, new Vector2(10f, -104f + 10f * s), 8f, C(Palette.Skin), 3.5f);
            Toon.Stroke(this, new Vector2(-6f, -62f), new Vector2(-6f, -104f - 10f * s), 8f, C(Palette.Skin), 3.5f);
        }
        else if (defusing)
        {
            DrawBat(new Vector2(-14f, -60f), -2.5f);
            float snip = MathF.Abs(MathF.Sin(_defuseT * 30f));
            var hand = new Vector2(30f, -48f);
            Toon.Stroke(this, shoulder, hand, 8f, C(Palette.Skin), 3.5f);
            Toon.Poly(this, [hand + new Vector2(0, -3), hand + new Vector2(26f, -8f - 6f * snip), hand + new Vector2(26f, -2f)], Palette.Metal, 3f);
            Toon.Poly(this, [hand + new Vector2(0, 3), hand + new Vector2(26f, 8f + 6f * snip), hand + new Vector2(26f, 2f)], Palette.Metal, 3f);
            Toon.Glint(this, hand + new Vector2(8f, -4f), hand + new Vector2(20f, -6f - 4f * snip), 1.8f);
            Toon.Stroke(this, hand, hand + new Vector2(-12f, 12f), 6f, Palette.TntRed, 3f);
        }
        else
        {
            float angle = BatAngle(onFloor, running, s);
            var dir = Vector2.FromAngle(angle);
            var hand = shoulder + dir * 22f;
            if (swinging) DrawSwingSmear(shoulder, angle);
            Toon.Stroke(this, shoulder, hand, 8f, C(Palette.Skin), 3.5f);
            DrawBat(hand, angle);
            Toon.Circle(this, hand, 6.5f, C(Palette.Skin), 3f);
        }

        // --- Head (follows the motion a little: secondary action) ---
        var ho = new Vector2(running ? 1.5f * MathF.Cos(_runPhase * 2f) : 0f, !onFloor && !climbing ? Mathf.Clamp(v.Y / 500f, -2f, 3f) : 0f);
        Toon.ShadedEllipse(this, ho + new Vector2(3f, -86f), new Vector2(23f, 23f), C(Palette.Skin), 4.5f, 0f, 1f, 0.16f);
        Toon.Circle(this, ho + new Vector2(26f, -78f), 4.5f, C(Palette.Skin.Darkened(0.06f)), 3f);

        Vector2 look = new(1f, 0f);
        if (!onFloor && v.Y > 300f) look = new Vector2(0.5f, 0.9f);
        else if (climbing) look = new Vector2(0.2f, -0.9f);
        else if (swinging) look = new Vector2(1f, 0.25f);
        var e1 = ho + new Vector2(8f, -84f);
        var e2 = ho + new Vector2(21f, -83f);
        bool blink = _blinkIn < 0f && !swinging;
        if (blink)
        {
            DrawArc(e1 + new Vector2(0f, -3f), 8f, 0.35f, Mathf.Pi - 0.35f, 8, Palette.Ink, 3.5f, true);
            DrawArc(e2 + new Vector2(0f, -3f), 7f, 0.35f, Mathf.Pi - 0.35f, 8, Palette.Ink, 3.5f, true);
        }
        else
        {
            Toon.Eye(this, e1, 10f, look);
            Toon.Eye(this, e2, 9f, look);
        }

        // Eyebrows carry the mood: furious on a swing, worried when falling.
        float mood = swinging ? 1f : (!onFloor && v.Y > 300f ? -1f : defusing ? -0.5f : 0.25f);
        DrawLine(e1 + new Vector2(-9f, -12f - 3.5f * mood), e1 + new Vector2(6f, -12f + 3f * mood), C(Palette.BatDark), 4.5f, true);
        DrawLine(e2 + new Vector2(-5f, -11f + 2f * mood), e2 + new Vector2(8f, -12f - 2.5f * mood), C(Palette.BatDark), 4.5f, true);
        DrawMouth(onFloor, running, defusing, ho);

        // --- Helmet & horns ---
        DrawHorn(ho + new Vector2(-18f, -104f), -1f);
        DrawHorn(ho + new Vector2(24f, -104f), 1f);
        var dome = new Vector2[15];
        for (int i = 0; i <= 14; i++)
        {
            float a = Mathf.Pi + Mathf.Pi * i / 14f;
            dome[i] = ho + new Vector2(3f, -98f) + new Vector2(Mathf.Cos(a) * 25f, Mathf.Sin(a) * 20f);
        }

        DrawColoredPolygon(dome, C(Palette.Helmet));
        DrawColoredPolygon([dome[0], dome[1], dome[2], dome[3], dome[4], dome[5], ho + new Vector2(-7f, -98f)], C(Palette.HelmetDark));
        Toon.Closed(this, dome, Palette.Ink, 4.5f);
        DrawLine(ho + new Vector2(3f, -117f), ho + new Vector2(3f, -100f), C(Palette.HelmetDark), 3f, true);
        for (int i = 0; i < 3; i++)
        {
            DrawLine(ho + new Vector2(-12f + i * 11f, -103f), ho + new Vector2(-4f + i * 9f, -114f + MathF.Abs(i - 1) * 3f), C(Palette.HelmetDark), 2f, true);
            DrawLine(ho + new Vector2(-4f + i * 11f, -103f), ho + new Vector2(-10f + i * 9f, -113f + MathF.Abs(i - 1) * 3f), C(Palette.HelmetDark), 2f, true);
        }

        Toon.Glint(this, ho + new Vector2(11f, -113f), ho + new Vector2(19f, -106f), 4f, _death is null ? 0.6f : 0.1f);
        Toon.Rect(this, new Rect2(ho + new Vector2(-23f, -102f), new Vector2(52f, 8f)), C(Palette.HelmetDark), 3.5f);
        for (int i = 0; i < 5; i++)
        {
            DrawCircle(ho + new Vector2(-16f + i * 10f, -98f), 2.4f, Palette.Ink);
            DrawCircle(ho + new Vector2(-16.5f + i * 10f, -98.6f), 1.1f, C(Palette.Helmet));
        }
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
            DrawPolygon([shoulder + d0 * 46f, shoulder + d0 * 104f, shoulder + d1 * 104f, shoulder + d1 * 46f], [c0 with { A = 0f }, c0, c1, c1 with { A = 0f }]);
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
        if (!onFloor) return -2.45f + 0.1f * MathF.Sin(_time * 10f);
        if (running) return -2.05f + 0.15f * s;
        return -2.25f + 0.05f * MathF.Sin(_time * 3f);
    }

    private void DrawBat(Vector2 hand, float angle)
    {
        var dir = Vector2.FromAngle(angle);
        var n = dir.Orthogonal();
        var a = hand - dir * 8f;
        var b = hand + dir * 66f;
        var batPoly = new[] { a + n * 4f, b + n * 9f, b + dir * 6f, b - n * 9f, a - n * 4f };
        // Spikes first so the bat outline covers their roots.
        for (int i = 0; i < 4; i++)
        {
            var at = hand + dir * (34f + i * 9f);
            float w = 6.5f + i * 0.9f;
            Toon.Poly(this, [at + n * (w - 1f) - dir * 3f, at + n * (w + 9f), at + n * (w - 1f) + dir * 3f], Palette.Metal, 2.5f);
            Toon.Poly(this, [at - n * (w - 1f) - dir * 3f, at - n * (w + 9f), at - n * (w - 1f) + dir * 3f], Palette.Metal, 2.5f);
        }

        Toon.Poly(this, [b + dir * 4f + n * 3f, b + dir * 15f, b + dir * 4f - n * 3f], Palette.Metal, 2.5f);
        Toon.Poly(this, batPoly, C(Palette.Bat), 4f);
        DrawLine(hand + dir * 20f + n * 2f, b + n * 4f, C(Palette.BatDark), 3f, true);
        DrawLine(hand + dir * 14f - n * 2f, b - n * 5f, C(Palette.Bat.Lightened(0.22f)), 2f, true);
        for (int i = 0; i < 3; i++) DrawLine(hand + dir * (2f + i * 4f) + n * 4f, hand + dir * (2f + i * 4f) - n * 4f, C(Palette.Leather.Darkened(0.2f)), 2f);
    }

    private void DrawHorn(Vector2 baseCenter, float side)
    {
        var pts = new[]
        {
            baseCenter + new Vector2(-7f * side, 6f),
            baseCenter + new Vector2(-4f * side, -10f),
            baseCenter + new Vector2(6f * side, -24f),
            baseCenter + new Vector2(14f * side, -28f),
            baseCenter + new Vector2(10f * side, -14f),
            baseCenter + new Vector2(8f * side, 4f),
        };
        Toon.Poly(this, pts, C(Palette.Horn), 4f);
        DrawLine(baseCenter + new Vector2(-3f * side, 2f), baseCenter + new Vector2(-1f * side, -9f), C(Palette.Horn.Darkened(0.22f)), 3f, true);
        DrawLine(baseCenter + new Vector2(2f * side, 4f), baseCenter + new Vector2(4f * side, -6f), C(Palette.Horn.Darkened(0.22f)), 2f, true);
    }

    private void DrawMouth(bool onFloor, bool running, bool defusing, Vector2 ho)
    {
        var m = ho + new Vector2(15f, -70f);
        if (_p.Swing.IsSwinging)
        {
            Toon.Rect(this, new Rect2(m + new Vector2(-7f, -4f), new Vector2(15f, 8f)), Palette.White, 3f);
            DrawLine(m + new Vector2(-7f, 0f), m + new Vector2(8f, 0f), Palette.Ink, 2f);
            for (int i = 0; i < 3; i++) DrawLine(m + new Vector2(-3f + i * 4f, -4f), m + new Vector2(-3f + i * 4f, 4f), Palette.Ink, 1.5f);
        }
        else if (defusing)
        {
            DrawPolyline([m + new Vector2(-6f, 0f), m + new Vector2(-2f, -3f), m + new Vector2(2f, 1f), m + new Vector2(6f, -2f)], Palette.Ink, 3f, true);
        }
        else if (!onFloor)
        {
            float r = _p.Velocity.Y > 400f ? 6.5f : 4.5f;
            Toon.Ellipse(this, m, new Vector2(r * 0.8f, r), Palette.Mouth, 3f);
        }
        else if (running || Cheering)
        {
            Toon.Poly(this, [m + new Vector2(-7f, -3f), m + new Vector2(8f, -3f), m + new Vector2(2f, 6f)], Palette.Mouth, 3f);
            DrawLine(m + new Vector2(-6f, -2f), m + new Vector2(7f, -2f), Palette.White, 2.5f);
        }
        else
        {
            DrawArc(m + new Vector2(0f, -5f), 6f, 0.4f, Mathf.Pi - 0.4f, 8, Palette.Ink, 3f, true);
        }
    }

    private void DrawDeath(DeathCause cause)
    {
        float t = _deathT;
        int f = _p.Facing;
        switch (cause)
        {
            case DeathCause.Explosion:
            {
                var charred = new Color("2a2622");
                _tint = c => charred.Lerp(c, 0.08f);
                float y = MathF.Min(0f, -260f * t + 520f * t * t);
                DrawSetTransform(new Vector2(0f, y), 0f, new Vector2(f, 1f));
                DrawBody(true);
                // Soot face: white eyes then crossed.
                Toon.Circle(this, new Vector2(8f, -84f), 8f, Palette.White, 3f);
                Toon.Circle(this, new Vector2(21f, -83f), 7f, Palette.White, 3f);
                Toon.DeadEye(this, new Vector2(8f, -84f), 4f);
                Toon.DeadEye(this, new Vector2(21f, -83f), 3.5f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                for (int i = 0; i < 5; i++)
                {
                    float k = (t * 1.3f + i * 0.2f) % 1f;
                    Toon.Circle(this, new Vector2(-30f + i * 15f + 10f * MathF.Sin(i + t * 4f), -60f - k * 160f), 10f + 14f * k, Palette.Smoke with { A = 1f - k }, 0f);
                }

                // Helmet pops off.
                var hp = new Vector2(-60f * t * f, -120f - 420f * t + 700f * t * t);
                DrawSetTransform(hp, t * 9f, Vector2.One);
                Toon.Poly(this, Toon.EllipsePoints(Vector2.Zero, new Vector2(24f, 16f)).Take(15).ToArray(), Palette.Helmet, 4f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            }
            case DeathCause.Toxic:
            {
                _tint = c => c.Lerp(Palette.Acid, 0.55f);
                float sink = MathF.Min(t, 0.8f) * 150f;
                DrawSetTransform(new Vector2(0f, sink), 0.15f * MathF.Sin(t * 12f), new Vector2(f, 1f));
                DrawBody(false);
                Toon.DeadEye(this, new Vector2(8f, -84f), 5f);
                Toon.DeadEye(this, new Vector2(21f, -83f), 4.5f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                for (int i = 0; i < 6; i++)
                {
                    float k = (t * 2f + i * 0.17f) % 1f;
                    Toon.Circle(this, new Vector2(-36f + i * 14f, -k * 120f), 5f + 5f * k, Palette.AcidFoam with { A = 1f - k }, 2.5f);
                }
                break;
            }
            case DeathCause.Chomped:
            {
                DrawSetTransform(Vector2.Zero, 0f, new Vector2(1.5f * f, 0.32f));
                DrawBody(true);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                for (int i = 0; i < 3; i++)
                {
                    float a = t * 6f + i * Mathf.Tau / 3f;
                    Toon.Poly(this, Toon.Star(new Vector2(Mathf.Cos(a) * 34f, -52f + Mathf.Sin(a) * 10f), 10f, 4.5f, 5), Palette.Spark, 2.5f);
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
        }

        _tint = c => c;
    }
}
