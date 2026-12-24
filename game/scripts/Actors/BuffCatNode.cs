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

/// <summary>
/// Chat-Baraqué (spec 013): muscular feline bodybuilder with sculpted six-pack abs.
/// Deflects the bat off his abs, shoves Eddy sideways, gets dazed on stomp, and flies away on blast.
/// </summary>
public partial class BuffCatNode : CharacterBody2D, IAnimatedActor
{
    public static readonly Rect2 CullBounds = new(-140f, -210f, 280f, 240f);

    private const float Gravity = 2200f;
    private float _anim;
    // Eased weights and accumulated phases (CP-11): a new pose is reached quickly, without any jump.
    private float _flex, _crouch, _charge, _daze, _pant, _walk, _phase, _wag, _hop;
    // The whole body acts (CP-20): hips, chest, head; then fists, chest hair and tail arrive.
    private readonly BodyMotion _acting = new(4.6f, 0.5f, 3.8f);
    private readonly Vector2[] _elbow = new Vector2[2], _fist = new Vector2[2], _foot = new Vector2[2];
    private SpineWarp _spine;
    private bool _posed;
    private readonly TurnAround _turn = new();
    private readonly FollowThrough _tail = new(2f, 0.28f, 0.03f, 12f);
    private float _defeatSpin;
    private Vector2 _defeatVel;
    private readonly RateEmitter _dust = new();
    private BuffCatState _lastState;

    public BuffCat Model { get; private set; } = null!;
    public int Id { get; private set; }
    public bool DefeatedHandled { get; set; }

    public static BuffCatNode Create(int id, BuffCatDef def)
    {
        var node = new BuffCatNode
        {
            Id = id,
            Model = new BuffCat(def.Feet, def.PatrolMinX, def.PatrolMaxX),
            Name = $"BuffCat{id}",
            ZIndex = 4,
            Position = new Vector2(def.Feet.X, def.Feet.Y),
            _anim = id * 1.3f,
        };
        return node;
    }

    public override void _Ready()
    {
        Paint.Setup(this);
        CollisionLayer = PhysicsLayers.Bit(PhysicsLayers.Enemies);
        CollisionMask = PhysicsLayers.Bit(PhysicsLayers.World) | PhysicsLayers.Bit(PhysicsLayers.OneWay);
        FloorSnapLength = 10f;
        AddChild(new CollisionShape2D
        {
            Shape = new RectangleShape2D { Size = new Vector2(BuffCat.BodySize.X - 10f, BuffCat.BodySize.Y - 8f) },
            Position = new Vector2(0f, -(BuffCat.BodySize.Y - 8f) / 2f),
        });
    }

    public BuffCatEvent Tick(float dt, NVec playerFeet, bool playerAlive)
    {
        var ev = Model.Update(dt, playerFeet, playerAlive);

        if (Model.State == BuffCatState.Defeated)
        {
            if (!DefeatedHandled)
            {
                DefeatedHandled = true;
                _defeatVel = new Vector2(-Model.Direction * 420f, -920f);
                CollisionLayer = 0;
                CollisionMask = 0;
            }

            _defeatVel.Y += 2000f * dt;
            Position += _defeatVel * dt;
            if (Position.Y > 2800f) Visible = false;
            return ev;
        }

        var v = Velocity;
        v.X = Model.DesiredVelocityX;
        v.Y = IsOnFloor() ? 0f : MathF.Min(v.Y + Gravity * dt, 1400f);
        Velocity = v;
        MoveAndSlide();
        Model.SyncPosition(GlobalPosition.ToNumerics());

        if (Model.State == BuffCatState.Charging && IsOnFloor() && FxSystem.Current is { } fx)
        {
            int puffs = _dust.Step(dt, fx.Rate(14f));
            if (puffs > 0) fx.Dust(GlobalPosition, puffs, -Model.Direction, 0.9f);
        }

        if (_lastState != Model.State && Model.State == BuffCatState.Flexing && FxSystem.Current is { } fx2)
            fx2.Sparkle(GlobalPosition + new Vector2(0f, -72f), Palette.BuffAbsHighlight, 6);
        _lastState = Model.State;

        return ev;
    }

    public void ResetToSpawn()
    {
        if (!Model.ResetToSpawn()) return;
        GlobalPosition = Model.Spawn.ToGodot();
        ResetPhysicsInterpolation();
        Velocity = Vector2.Zero;
        _defeatSpin = 0f;
        _posed = false;
        Visible = true;
    }

    public float AnimTime => _anim;

    public override void _Process(double delta)
    {
        Animate(ActorClock.Step(delta));
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    private void Animate(float dt)
    {
        if (dt <= 0f) return;
        var s = Model.State;
        _anim += dt;
        if (_shownState != s)
        {
            if (s == BuffCatState.Flexing) _acting.Kick(-5f, 7f);
            else if (s == BuffCatState.Charging) _acting.Kick(14f, 6f);
            else if (s == BuffCatState.Dazed) _acting.Kick(3f, -12f);
            else if (s == BuffCatState.Recovering) _acting.Kick(-12f, -5f);
            _shownState = s;
        }

        if (s == BuffCatState.Defeated) _defeatSpin += 14f * dt;
        float ready = Damp.Step(0.62f, 0.9f, Model.StateTime / Model.Tuning.FlexDuration);
        _flex = Damp.To(_flex, s == BuffCatState.Flexing ? 1f - ready : 0f, 20f, dt);
        _crouch = Damp.To(_crouch, s == BuffCatState.Flexing ? ready : 0f, 20f, dt);
        _charge = Damp.To(_charge, s == BuffCatState.Charging ? 1f : 0f, 18f, dt);
        _daze = Damp.To(_daze, s == BuffCatState.Dazed ? 1f : 0f, 16f, dt);
        _pant = Damp.To(_pant, s == BuffCatState.Recovering && Model.StateTime > 0.26f ? 1f : 0f, 12f, dt);
        _walk = Damp.To(_walk, Damp.Step(5f, 60f, MathF.Abs(Velocity.X)), 14f, dt);
        // The feet follow the ground: no sliding.
        float stride = Mathf.Lerp(62f, 100f, _charge);
        _phase += dt * MathF.Tau * MathF.Abs(Velocity.X) / stride;
        _wag += dt * Mathf.Lerp(3.4f, 12f, _charge);
        _turn.Update(dt, Model.Direction, instant: !_posed);
        _tail.Update(dt, new NVec(Velocity.X * Model.Direction, Velocity.Y * 0.4f));
        _acting.Update(dt, Acting.BuffCat(s, Model.StateTime, Model.Tuning.FlexDuration, _anim));

        // Swagger: at each step the hips go one way, the shoulders answer the other way, the body drops on the planted foot.
        float step = MathF.Sin(_phase) * _walk, roll = MathF.Sin(_phase - 0.7f) * _walk;
        _hop = _walk * Mathf.Lerp(3.5f, 9f, _charge) * MathF.Abs(MathF.Sin(_phase + 0.5f));
        float tremble = _flex * 0.02f * MathF.Sin(_anim * 48f);
        _spine = new SpineWarp(new NVec(0f, -34f), 62f,
            new NVec(4f * _acting.Hips - 4f * step * (1f - _charge), -_hop + 3f * _crouch),
            0.07f * _acting.Hips + 0.05f * step * (1f - _charge) + tremble,
            0.24f * _acting.Chest + 0.08f * _acting.Head - 0.09f * roll * (1f - _charge), _acting.Height);

        for (int i = 0; i < 2; i++)
        {
            int side = i == 0 ? -1 : 1;
            ArmPose(side, s, ready, out var elbow, out var fist);
            float k = _posed ? 1f - MathF.Exp(-(s == BuffCatState.Charging ? 34f : 20f) * dt) : 1f;
            _elbow[i] = _elbow[i].Lerp(elbow, k);
            _fist[i] = _fist[i].Lerp(fist, k);

            float duty = Mathf.Lerp(0.56f, 0.34f, _charge);
            var foot = Stride.Foot(_phase / MathF.Tau + (i == 0 ? 0.5f : 0f), duty, stride * duty * 0.5f, Mathf.Lerp(9f, 17f, _charge)) * _walk;
            float wide = 18f + 5f * _crouch + 4f * _pant;
            _foot[i] = s == BuffCatState.Defeated
                ? new Vector2(side * 26f + 6f * MathF.Sin(_anim * 24f + i * 2f), -2f + 7f * MathF.Cos(_anim * 24f + i * 2f))
                : new Vector2(side * wide * (1f - 0.45f * _charge) + foot.X, foot.Y);
        }

        _posed = true;
    }

    private BuffCatState _shownState;

    /// <summary>Elbow and fist, in the space of the straight body: the spine then carries them along.</summary>
    private void ArmPose(int side, BuffCatState s, float ready, out Vector2 elbow, out Vector2 fist)
    {
        var sh = Shoulder(side);
        float swing = MathF.Sin(_phase + (side > 0 ? MathF.PI : 0f));
        if (s == BuffCatState.Flexing)
        {
            // Double biceps, pumping; then both arms are pulled back, ready to spring.
            float pump = MathF.Sin(_anim * 13f);
            elbow = (sh + new Vector2(side * 25f, -5f - pump)).Lerp(sh + new Vector2(-14f + side * 10f, 20f), ready);
            fist = (sh + new Vector2(side * (19f - 2f * pump), -37f - pump)).Lerp(sh + new Vector2(-34f + side * 8f, 30f), ready);
        }
        else if (s == BuffCatState.Charging)
        {
            // Sprinter: the fists pump from the hip to the chin.
            elbow = sh + new Vector2(side * 5f - 4f + 17f * swing, 19f - 5f * swing);
            fist = elbow + new Vector2(15f + 7f * swing, 7f - 24f * swing);
        }
        else if (s == BuffCatState.Recovering && Model.StateTime > 0.26f)
        {
            // Hands on the knees.
            elbow = sh + new Vector2(side * 17f, 24f);
            fist = new Vector2(side * 23f + 3f, -36f);
        }
        else if (s == BuffCatState.Dazed)
        {
            float loose = MathF.Sin(_anim * 4.2f - 1.4f);
            elbow = sh + new Vector2(side * 7f + 5f * loose, 23f);
            fist = elbow + new Vector2(9f * loose, 23f);
        }
        else if (s == BuffCatState.Defeated)
        {
            float a = _anim * 22f + side;
            elbow = sh + new Vector2(side * 22f, -8f);
            fist = elbow + new Vector2(side * 14f + 8f * MathF.Cos(a), -14f + 10f * MathF.Sin(a));
        }
        else
        {
            // Too much muscle to let the arms hang: they bow out and swing against the legs.
            float w = 0.25f + 0.75f * _walk;
            elbow = sh + new Vector2(side * 19f + 7f * swing * w, 18f - 2f * MathF.Abs(swing) * w);
            fist = elbow + new Vector2(side * 3f + 13f * swing * w, 23f - 5f * MathF.Abs(swing) * w);
        }
    }

    private static Vector2 Shoulder(int side) => new(side * 35f, -92f);

    private const float InkWidth = 2.8f, Grain = 62f;

    public override void _Draw()
    {
        var s = Model.State;
        bool dazed = s == BuffCatState.Dazed;
        int dir = Model.Direction;
        if (s != BuffCatState.Defeated)
            Toon.GroundShadow(this, new Vector2(0f, 2f), 54f * _acting.Width, 0.42f);

        var place = new Transform2D(0f, new Vector2(_turn.ScaleX * Mathf.Lerp(1f, _acting.Width, 0.6f), 1f), 0f, Vector2.Zero);
        if (s == BuffCatState.Defeated) place = new Transform2D(_defeatSpin, new Vector2(0f, -66f)) * new Transform2D(0f, new Vector2(0f, 66f)) * place;

        // One silhouette, then the flesh over it (CP-24).
        Paint.BeginInk();
        DrawCat(place, dazed);
        Paint.BeginFill(this, new Vector2(0f, -72f), 78f);
        DrawCat(place, dazed);
        Paint.End();

        // Glint stars on flexing abs!
        if (_flex > 0.05f)
        {
            DrawSetTransformMatrix(place * Paint.On(_spine, new Vector2(0f, -60f)));
            float pulse = _flex * (0.65f + 0.35f * MathF.Sin(_anim * 22f));
            Toon.Poly(this, Toon.Star(stackalloc Vector2[10], new Vector2(-12f, -6f), 11f * pulse, 3.5f * _flex, _anim * 5f), Palette.White, 0f);
            Toon.Poly(this, Toon.Star(stackalloc Vector2[10], new Vector2(14f, 6f), 9f * pulse, 3.0f * _flex, -_anim * 6f), Palette.GoldGlow, 0f);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        var top = _spine.Map(new NVec(0f, -146f));
        if (dazed)
        {
            Span<Vector2> star = stackalloc Vector2[10];
            for (int i = 0; i < 3; i++)
            {
                float a = _anim * 6.5f + i * MathF.Tau / 3f;
                Toon.Poly(this, Toon.Star(star, new Vector2(top.X * dir + MathF.Cos(a) * 32f, top.Y - 4f + MathF.Sin(a) * 9f), 9f, 4f, _anim * 4f), Palette.Spark, 1.8f);
            }
        }
        else if (s == BuffCatState.Recovering)
        {
            float drop = (_anim * 3f) % 1f;
            Toon.Circle(this, new Vector2(top.X * dir + dir * 26f, top.Y + 22f + drop * 18f), 4f, Palette.Water with { A = 1f - drop }, 1.4f);
        }
    }

    private void DrawCat(Transform2D place, bool dazed)
    {
        Color fur = Palette.BuffFur, dark = Palette.BuffFurDark, light = Palette.BuffFurLight, far = fur.Lerp(dark, 0.5f);
        Paint.Place(this, place);
        DrawTail(fur, dark);
        DrawLeg(0, far);
        DrawLeg(1, fur);
        DrawArm(0, far, melt: 0f);
        // Under the torso too: the shoulder that melts over it always has flesh behind.
        if (!Paint.Inking) DrawArm(1, fur, melt: 0f);

        // Traps, shoulders, chest and waist: one V of muscle, breathing.
        float br = 1.4f * MathF.Sin(_anim * 3.2f - 0.4f) + 3f * _flex + 2.4f * _pant * MathF.Sin(_anim * 11f);
        Paint.Bend(_spine);
        Paint.Smooth(this,
        [
            new(0f, -116f), new(17f, -112f), new(33f, -105f), new(44f + br, -95f), new(43f + br, -80f), new(33f, -60f), new(27f, -42f), new(25f, -26f),
            new(0f, -22f), new(-25f, -26f), new(-27f, -42f), new(-33f, -60f), new(-43f - br, -80f), new(-44f - br, -95f), new(-33f, -105f), new(-17f, -112f),
        ], fur, CharacterMaterial.Fur, InkWidth, 0.2f, 0.34f, Grain);
        for (int i = 0; i < 2; i++)
        {
            // Two tiger stripes on each flank.
            float y = -62f + i * 13f, w = 32f - i * 3.4f;
            Paint.Limb(this, [new(w, y), new(w - 6f, y + 2f), new(w - 11f, y + 0.6f)], 4.6f, 1.2f, dark, CharacterMaterial.Fur, 0f);
            Paint.Limb(this, [new(-w, y), new(-w + 6f, y + 2f), new(-w + 11f, y + 0.6f)], 4.6f, 1.2f, dark, CharacterMaterial.Fur, 0f);
        }

        DrawFront(fur, light, br);
        Paint.Unbend();
        DrawArm(1, fur, melt: 0.3f);
        DrawHead(place, fur, dark, light, dazed);
        Paint.Place(this, place);
    }

    /// <summary>Pale chest and belly in one patch; the muscles are only modelled in it, never stuck on it.</summary>
    private void DrawFront(Color fur, Color light, float br)
    {
        if (Paint.Inking) return;
        var pale = light.Lerp(Palette.BuffAbsHighlight, 0.35f);
        var line = Paint.Seam(fur) with { A = 0.7f };
        Paint.Smooth(this,
        [
            new(0f, -100f), new(16f, -103f), new(31f + br * 0.6f, -96f), new(32f + br * 0.6f, -83f), new(20f, -73f), new(16f, -56f), new(14f, -34f),
            new(-14f, -34f), new(-16f, -56f), new(-20f, -73f), new(-32f - br * 0.6f, -83f), new(-31f - br * 0.6f, -96f), new(-16f, -103f),
        ], pale, CharacterMaterial.Skin, 0f, 0f, 0.3f, Grain);
        Paint.Line(this, [new(-30f - br * 0.5f, -80f), new(-22f, -74f), new(-10f, -73f), new(0f, -78f), new(10f, -73f), new(22f, -74f), new(30f + br * 0.5f, -80f)], line, 2.2f);
        Paint.Line(this, [new(0f, -99f), new(0.6f, -88f), new(0f, -77f)], line, 1.8f);

        // The gleaming six-pack: modelled by its creases, with a gleam on each muscle.
        Paint.Line(this, [new(0f, -73f), new(0.5f, -56f), new(0f, -36f)], line, 1.9f);
        var gleam = Palette.White with { A = Mathf.Lerp(0.5f, 0.95f, _flex) };
        for (int row = 0; row < 3; row++)
        {
            float y = -61f + row * 11.4f, w = 14f - row * 0.7f;
            if (row < 2) Paint.Line(this, [new(-w, y - 2f), new(-w * 0.5f, y + 0.8f), new(0f, y - 0.8f), new(w * 0.5f, y + 0.8f), new(w, y - 2f)], line, 1.9f);
            Paint.Hatch(this, [new(-w * 0.78f, y - 7.6f), new(-w * 0.3f, y - 8f), new(w * 0.26f, y - 8f), new(w * 0.7f, y - 7.6f)], gleam, 2.6f);
        }

        // Champion belt.
        Paint.Smooth(this, [new(-27.6f, -37f), new(0f, -34f), new(27.6f, -37f), new(27f, -26f), new(0f, -22.6f), new(-27f, -26f)], Palette.Leather, CharacterMaterial.Leather, 3.4f, 0f, 0.3f);
        Paint.Blob(this, new Vector2(0f, -28.6f), new Vector2(13f, 9f), Palette.BuffBelt, CharacterMaterial.Metal, 3.4f, 0f, 0.4f);
        Paint.Patch(this, Toon.Star(stackalloc Vector2[10], new Vector2(0f, -28.6f), 6f, 2.8f), Palette.Gold.Lightened(0.4f));
    }

    private void DrawTail(Color fur, Color dark)
    {
        var hip = _spine.Map(new NVec(-18f, -34f));
        Span<Vector2> joints = stackalloc Vector2[5];
        joints[0] = new Vector2(hip.X, hip.Y);
        ReadOnlySpan<float> strut = [0.1f, 0.75f, 1.45f, 1.15f], run = [0.1f, 0.3f, 0.5f, 0.35f];
        for (int i = 0; i < 4; i++)
        {
            float wave = MathF.Sin(_wag - i * 0.85f) * (0.12f + 0.12f * i), droop = -0.7f * _daze - 0.5f * _pant;
            joints[i + 1] = joints[i] + Vector2.FromAngle(Mathf.Pi + Mathf.Lerp(strut[i], run[i], _charge) + wave + droop) * 18f + new Vector2(_tail.Offset.X, _tail.Offset.Y) * ((i + 1) * 0.1f);
        }

        Paint.Tube(this, joints, [6.6f, 6f, 5.8f, 5.6f, 4.4f], fur, CharacterMaterial.Fur, InkWidth, 0.3f, Grain);
        for (int i = 2; i < 4; i++)
        {
            var n = (joints[i + 1] - joints[i]).Normalized().Orthogonal() * 4.4f;
            Paint.Limb(this, [joints[i] - n, joints[i] + n], 4f, 2.6f, dark, CharacterMaterial.Fur, 0f);
        }
    }

    /// <summary>Thigh, calf and paw in one stroke. Short legs under a huge chest: the classic of the gym.</summary>
    private void DrawLeg(int i, Color fill)
    {
        int side = i == 0 ? -1 : 1;
        var h = _spine.Map(new NVec(side * 14f, -32f));
        var hip = new Vector2(h.X, h.Y);
        var foot = _foot[i];
        var ankle = foot + new Vector2(-2f, -8f);
        var knee = hip.Lerp(ankle, 0.5f) + new Vector2(3f + 4f * _charge, 0f);
        Paint.Tube(this, [hip, knee, ankle, foot + new Vector2(9f, -5.4f)], [12.4f, 9.4f, 7f, 6.2f], fill, CharacterMaterial.Fur, InkWidth, 0.3f, Grain);
        var toe = foot + new Vector2(11f, -4.6f);
        Paint.Hatch(this, [toe, toe + new Vector2(0.4f, 4.4f), toe + new Vector2(-4.4f, 0.4f), toe + new Vector2(-4.2f, 5f)], Paint.Seam(fill), 1.4f);
    }

    /// <summary>Deltoid, biceps, forearm and fist: one limb, swelling where the muscle works.</summary>
    private void DrawArm(int i, Color fill, float melt)
    {
        int side = i == 0 ? -1 : 1;
        Vector2 On(Vector2 p)
        {
            var m = _spine.Map(new NVec(p.X, p.Y));
            return new Vector2(m.X, m.Y);
        }

        Vector2 sh = On(Shoulder(side)), elbow = On(_elbow[i]), fist = On(_fist[i]);
        var d = (fist - elbow).Normalized();
        var up = (elbow - sh).Normalized().Orthogonal();
        if (up.Y > 0f) up = -up;
        var biceps = sh.Lerp(elbow, 0.55f) + up * (1f + 5f * _flex);
        var wrist = fist - d * 9f;
        Paint.Tube(this, [sh, biceps, elbow, elbow.Lerp(wrist, 0.4f), wrist, fist], [14f, 13f + 4.4f * _flex, 9.4f, 10.4f, 7.4f, 11f], fill, CharacterMaterial.Fur, InkWidth, 0.34f, Grain, melt: melt);
        var n = d.Orthogonal();
        Paint.Limb(this, [wrist - n * 7f, wrist + n * 7f], 6f, 6f, Palette.TntRed, CharacterMaterial.Cloth, 1.6f);
        Paint.Hatch(this, [fist + d * 9f + n * 4f, fist + d * 4f + n * 3.6f, fist + d * 10f, fist + d * 4.4f, fist + d * 9f - n * 4f, fist + d * 4f - n * 3.6f], Paint.Seam(fill), 1.5f);
    }

    /// <summary>Smug little head sunk between the traps; it arrives after the chest.</summary>
    private void DrawHead(Transform2D place, Color fur, Color dark, Color light, bool dazed)
    {
        float late = _acting.Head - _acting.Chest;
        var tilt = 0.22f * late - 0.12f * _charge + 0.05f * MathF.Sin(_phase - 1.6f) * _walk;
        Paint.Place(this, place * Paint.On(_spine, new Vector2(1f + 6f * _charge, -121f + 3f * _crouch + 7f * _charge)) * new Transform2D(tilt, new Vector2(5f * late, 0f)));
        float back = 5f * _charge + 4f * _daze + 2f * late;

        // Square jaw, soft cheeks, ears grown out of the skull.
        Paint.Smooth(this,
        [
            new(0f, -16.4f), new(11f, -14.6f), new(18.6f, -8f), new(20f, 0f), new(23.4f, 5f), new(18f, 9f), new(14.6f, 16f), new(4f, 18.6f),
            new(-7f, 17f), new(-16.4f, 10f), new(-23f, 5.4f), new(-19.8f, -1f), new(-18.2f, -9f), new(-10f, -15f),
        ], fur, CharacterMaterial.Fur, InkWidth, 0f, 0.3f, Grain);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 outer = new(side * 18f, -5f), inner = new(side * 3f, -14f), tip = new(side * 18f - back, -28f + back * 0.7f);
            var root = (outer + inner) * 0.5f;
            Paint.Smooth(this, [outer, outer.Lerp(tip, 0.55f) + new Vector2(side * 1.6f, 0f), tip, inner.Lerp(tip, 0.5f) + new Vector2(-side * 1.2f, 0f), inner, root + new Vector2(-side * 1.6f, 4f)], fur, CharacterMaterial.Fur, InkWidth, 1.5f, 0.2f, Grain, seam: false);
            Paint.Patch(this, [outer.Lerp(root, 0.36f) + new Vector2(0f, -3f), root.Lerp(tip, 0.72f), inner.Lerp(root, 0.4f) + new Vector2(0f, -3f)], Palette.Pink.Darkened(0.06f));
        }

        for (int i = -1; i <= 1; i++)
            Paint.Limb(this, [new(1.4f + i * 5f, -15f + 0.6f * i * i), new(1.4f + i * 4f, -9.6f)], 3f, 1f, dark, CharacterMaterial.Fur, 0f);
        Paint.Patch(this, Toon.EllipsePoints(stackalloc Vector2[18], new Vector2(4f, 9.4f), new Vector2(11.5f, 7f)), light.Lightened(0.15f) with { A = 0.85f });

        // Heavy lids: pure contempt. They pop open on the flex, and shut on the effort.
        float cycle = (_anim * 0.3f + Id * 0.4f) % 1f, blink = cycle < 0.95f ? 0f : 1f - MathF.Abs(cycle - 0.975f) / 0.025f;
        float lid = MathF.Max(blink, 0.42f - 0.2f * _flex);
        Vector2 eL = new(-5f, -2.4f), eR = new(10f, -2.2f), r = new(6.6f, 6.8f);
        if (dazed)
        {
            Paint.Oval(this, eL, r, Palette.CatEye, 1.9f);
            Paint.Oval(this, eR, r, Palette.CatEye, 1.9f);
            if (!Paint.Inking)
            {
                Toon.DeadEye(this, eL, 3.6f);
                Toon.DeadEye(this, eR, 3.6f);
            }
        }
        else if (Model.State == BuffCatState.Defeated)
        {
            // Blown away: no more contempt.
            Paint.Oval(this, eL, r * 1.12f, Palette.CatEye, 1.9f);
            Paint.Oval(this, eR, r * 1.12f, Palette.CatEye, 1.9f);
            Paint.Discs(this, [eL, eR], [1.7f, 1.7f], 0f, Palette.Ink);
        }
        else
        {
            var skin = fur.Darkened(0.12f);
            CartoonEye.Draw(this, eL, r, new Gaze(new Vector2(0.8f, 0.1f), lid, 0.4f, 0.4f), Palette.CatEye, skin, CharacterMaterial.Fur, 1.9f);
            CartoonEye.Draw(this, eR, r, new Gaze(new Vector2(0.8f, 0.1f), lid - 0.14f * _flex, -0.4f, 0.4f), Palette.CatEye, skin, CharacterMaterial.Fur, 1.9f);
        }

        // Cocky grin with a fang; gritted on the charge, tongue out when winded.
        if (_pant > 0.4f || dazed || Model.State == BuffCatState.Defeated)
        {
            float gape = 5.4f + 1.6f * MathF.Sin(_anim * 11f);
            Paint.Smooth(this, [new(-2f, 8f), new(5f, 7f), new(11.6f, 8f), new(10f, 8f + gape), new(4.8f, 10f + gape), new(-0.4f, 8f + gape)], Palette.Mouth.Darkened(0.12f), CharacterMaterial.Slick, 3.4f);
            Paint.Patch(this, Toon.EllipsePoints(stackalloc Vector2[12], new Vector2(5f, 8f + gape), new Vector2(3.8f, 2.6f)), Palette.Pink);
        }
        else
        {
            Paint.Line(this, Toon.Quadratic(stackalloc Vector2[8], new(-5f, 8f), new(4f, 14.6f + _flex * 2.4f), new(13f, 5.6f - _flex)), Palette.Ink, 2.1f);
            if (!Paint.Inking) Paint.Poly(this, [new(6f, 10.2f), new(10f, 8.4f), new(8.8f, 14f)], Palette.White, CharacterMaterial.Horn, 2f);
        }

        Paint.Patch(this, Toon.EllipsePoints(stackalloc Vector2[10], new Vector2(3.6f, 4.4f), new Vector2(2.8f, 1.9f)), Palette.Pink);
        float tw = 1.4f * MathF.Sin(_anim * 5f) + 4f * late;
        Paint.Hatch(this, [new(-12f, 7f), new(-26f, 5f + tw), new(-12f, 9.4f), new(-25f, 11.4f - tw), new(15f, 7f), new(29f, 5f + tw), new(15f, 9.4f), new(28f, 11.4f - tw)], Palette.Ink with { A = 0.8f }, 1.2f);
    }
}
