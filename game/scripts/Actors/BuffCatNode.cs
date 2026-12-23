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
    private float _flex, _charge, _daze, _walk, _bobPhase, _stepPhase, _wag, _bob, _lean;
    private readonly Vector2[] _elbow = new Vector2[2], _fist = new Vector2[2];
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
        if (s == BuffCatState.Defeated) _defeatSpin += 14f * dt;
        _flex = Damp.To(_flex, s == BuffCatState.Flexing ? 1f : 0f, 20f, dt);
        _charge = Damp.To(_charge, s == BuffCatState.Charging ? 1f : 0f, 18f, dt);
        _daze = Damp.To(_daze, s == BuffCatState.Dazed ? 1f : 0f, 16f, dt);
        _walk = Damp.To(_walk, Damp.Step(5f, 60f, MathF.Abs(Velocity.X)), 14f, dt);
        _stepPhase += dt * Mathf.Lerp(9f, 22f, _charge);
        _bobPhase += dt * Mathf.Lerp(6f, 18f, _charge);
        _wag += dt * Mathf.Lerp(6f, 20f, _charge);
        float bob = MathF.Abs(MathF.Sin(_bobPhase)) * Mathf.Lerp(3f, 7f, _charge) * (1f - _flex) + _flex * 2.5f * MathF.Sin(_anim * 28f);
        _bob = Damp.To(_bob, bob, 45f, dt);
        _lean = Damp.To(_lean, 0.14f * _charge + 0.07f * _daze * MathF.Sin(_anim * 5f), 30f, dt);
        _turn.Update(dt, Model.Direction, instant: !_posed);
        _tail.Update(dt, new NVec(Velocity.X * Model.Direction, Velocity.Y * 0.4f));

        for (int i = 0; i < 2; i++)
        {
            ArmPose(i == 0 ? -1 : 1, s, out var elbow, out var fist);
            float k = _posed ? 1f - MathF.Exp(-24f * dt) : 1f;
            _elbow[i] = _elbow[i].Lerp(elbow, k);
            _fist[i] = _fist[i].Lerp(fist, k);
        }

        _posed = true;
    }

    private void ArmPose(int side, BuffCatState s, out Vector2 elbow, out Vector2 fist)
    {
        var sh = Shoulder(side);
        if (s == BuffCatState.Flexing)
        {
            float pump = 2.2f * MathF.Sin(_anim * 12f);
            elbow = sh + new Vector2(side * 24f, -4f);
            fist = elbow + new Vector2(-side * (4f + pump), -32f);
        }
        else if (s == BuffCatState.Charging && side > 0)
        {
            elbow = sh + new Vector2(28f, 6f);
            fist = elbow + new Vector2(22f, -4f);
        }
        else if (s == BuffCatState.Dazed)
        {
            elbow = sh + new Vector2(side * 12f, 22f);
            fist = elbow + new Vector2(side * 6f + 3f * MathF.Sin(_anim * 5f), 20f);
        }
        else
        {
            // Arms swing against the legs.
            float swing = MathF.Sin(_stepPhase) * 7f * (0.3f + 0.7f * _walk);
            elbow = sh + new Vector2(side * 18f + swing * 0.4f, 18f);
            fist = elbow + new Vector2(side * 8f + swing, 22f - MathF.Abs(swing) * 0.3f);
        }
    }

    private static Vector2 Shoulder(int side) => new(side * 38f, -94f);

    public override void _Draw()
    {
        var s = Model.State;
        bool flexing = s == BuffCatState.Flexing;
        bool dazed = s == BuffCatState.Dazed;
        int dir = Model.Direction;
        float flexScale = 1f + _flex * (0.10f + 0.04f * MathF.Sin(_anim * 24f));
        float breath = MathF.Sin(_anim * 3.2f) * (1f - _charge);
        var fur = Palette.BuffFur;
        var dark = Palette.BuffFurDark;
        var light = Palette.BuffFurLight;
        const float ink = 2.6f;

        if (s != BuffCatState.Defeated)
            Toon.GroundShadow(this, new Vector2(0f, 2f), 54f, 0.42f);

        DrawSetTransform(new Vector2(0f, -_bob), s == BuffCatState.Defeated ? _defeatSpin : dir * _lean, new Vector2(_turn.ScaleX * flexScale, flexScale));

        // --- Whipping feline tail ---
        float wag = MathF.Sin(_wag) * 8f, late = MathF.Sin(_wag - 1f) * 9f;
        var drag = new Vector2(_tail.Offset.X, _tail.Offset.Y);
        var tail = Toon.Cubic(stackalloc Vector2[11], new(-24f, -34f), new(-52f + drag.X * 0.4f, -38f), new(-56f + wag + drag.X * 0.8f, -74f + drag.Y * 0.5f), new(-42f + late + drag.X, -92f + drag.Y));
        Paint.Limb(this, tail, 11f, 7f, fur, CharacterMaterial.Fur, 2.3f, 0.32f);
        for (int i = 4; i < 10; i += 2)
        {
            var n = (tail[i + 1] - tail[i]).Normalized().Orthogonal() * 3f;
            Paint.Limb(this, [tail[i] - n, tail[i] + n], 3f, 2f, dark, CharacterMaterial.Fur, 0f);
        }

        // --- Short sturdy legs (classic bodybuilder contrast!) ---
        float amp = _walk * Mathf.Lerp(10f, 18f, _charge);
        DrawLeg(new Vector2(-17f, -33f), -20f, _stepPhase + MathF.PI, amp, dark, ink);
        DrawLeg(new Vector2(17f, -33f), 20f, _stepPhase, amp, fur, ink);

        // --- Far arm, behind the chest ---
        DrawArm(0, dark, fur, ink);

        // --- Massive V-shaped muscular torso, breathing ---
        float br = breath * 1.2f;
        ReadOnlySpan<Vector2> torso =
        [
            new(-43f - br, -97f), new(-26f, -109f - br * 0.5f), new(0f, -106f - br * 0.5f), new(26f, -109f - br * 0.5f), new(43f + br, -97f),
            new(37f + br, -76f), new(29f, -52f), new(26f, -33f), new(0f, -31f), new(-26f, -33f), new(-29f, -52f), new(-37f - br, -76f),
        ];
        Paint.Smooth(this, torso, fur, CharacterMaterial.Fur, ink, 0.2f, 0.34f);
        // Lats and flank stripes.
        for (int i = 0; i < 3; i++)
        {
            float y = -68f + i * 11f, w = 33f - i * 3.4f;
            Paint.Limb(this, [new(w, y), new(w - 7f, y + 2f), new(w - 12f, y + 0.6f)], 4f, 1.2f, dark, CharacterMaterial.Fur, 0f);
            Paint.Limb(this, [new(-w, y), new(-w + 7f, y + 2f), new(-w + 12f, y + 0.6f)], 4f, 1.2f, dark, CharacterMaterial.Fur, 0f);
        }

        // --- HUGE sculpted pectoral plates ---
        for (int side = -1; side <= 1; side += 2)
        {
            Paint.Smooth(this, [new(side * 1.5f, -97f), new(side * 14f, -101f - br), new(side * 30f, -96f), new(side * 34f, -84f), new(side * 24f, -74f), new(side * 9f, -74f), new(side * 1.5f, -79f)],
                light, CharacterMaterial.Fur, 2.2f, side * 0.7f, 0.4f, 46f);
            Paint.Hatch(this, [new(side * 27f, -79f), new(side * 31f, -84f), new(side * 23f, -77.4f), new(side * 28f, -81.6f), new(side * 18f, -76.6f), new(side * 22f, -79f)], dark, 1.6f);
        }

        // --- Iconic gleaming SIX-PACK ABS ---
        var abs = Palette.BuffAbsHighlight.Lerp(Palette.GoldGlow, _flex).Lerp(light, 0.35f);
        for (int row = 0; row < 3; row++)
        {
            float ay = -72f + row * 11.6f, w = 13f - row * 1.1f;
            for (int col = -1; col <= 1; col += 2)
            {
                var c = new Vector2(col * (w * 0.5f + 1f), ay + 5f);
                float hw = w * 0.5f + 0.4f * _flex, hh = 5.1f + 0.5f * _flex;
                Paint.Smooth(this, [c + new Vector2(-hw, -hh * 0.7f), c + new Vector2(0f, -hh), c + new Vector2(hw, -hh * 0.7f), c + new Vector2(hw, hh * 0.7f), c + new Vector2(0f, hh), c + new Vector2(-hw, hh * 0.7f)],
                    abs, CharacterMaterial.Skin, 1.9f, 0f, 0.4f);
                DrawLine(c + new Vector2(-hw * 0.6f, -hh * 0.5f), c + new Vector2(hw * 0.45f, -hh * 0.5f), Palette.White with { A = Mathf.Lerp(0.5f, 0.92f, _flex) }, 1.7f, true);
            }
        }

        // --- Champion belt with golden buckle ---
        Paint.Smooth(this, [new(-30f, -38f), new(0f, -36.4f), new(30f, -38f), new(30f, -27f), new(0f, -25f), new(-30f, -27f)], Palette.Leather, CharacterMaterial.Leather, 2.2f, 0f, 0.34f);
        Paint.Hatch(this, [new(-27f, -35.4f), new(-15f, -34.4f), new(15f, -34.4f), new(27f, -35.4f), new(-27f, -28.6f), new(-15f, -27.6f), new(15f, -27.6f), new(27f, -28.6f)], Palette.Gold with { A = 0.7f }, 1.2f);
        Paint.Blob(this, new Vector2(0f, -31.4f), new Vector2(13.5f, 9f), Palette.BuffBelt, CharacterMaterial.Metal, 2.2f, 0f, 0.4f);
        Toon.Poly(this, Toon.Star(stackalloc Vector2[10], new Vector2(0f, -31f), 6f, 2.7f), Palette.Gold.Lightened(0.35f), 1.1f);

        DrawArm(1, fur, light, ink);
        DrawHead(fur, dark, light, dazed, breath, ink);

        // Glint stars on flexing abs!
        if (_flex > 0.05f)
        {
            float pulse = _flex * (0.65f + 0.35f * MathF.Sin(_anim * 22f));
            Toon.Poly(this, Toon.Star(stackalloc Vector2[10], new Vector2(-12f, -66f), 11f * pulse, 3.5f * _flex, _anim * 5f), Palette.White, 0f);
            Toon.Poly(this, Toon.Star(stackalloc Vector2[10], new Vector2(14f, -54f), 9f * pulse, 3.0f * _flex, -_anim * 6f), Palette.GoldGlow, 0f);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        if (dazed)
        {
            Span<Vector2> star = stackalloc Vector2[10];
            for (int i = 0; i < 3; i++)
            {
                float a = _anim * 6.5f + i * MathF.Tau / 3f;
                Toon.Poly(this, Toon.Star(star, new Vector2(MathF.Cos(a) * 32f, -150f + MathF.Sin(a) * 9f), 9f, 4f, _anim * 4f), Palette.Spark, 1.8f);
            }
        }
        else if (s == BuffCatState.Recovering)
        {
            float drop = (_anim * 3f) % 1f;
            Toon.Circle(this, new Vector2(dir * 26f, -124f + drop * 18f), 4f, Palette.Water with { A = 1f - drop }, 1.4f);
        }
    }

    /// <summary>Smug small muscular cat head perched on huge traps.</summary>
    private void DrawHead(Color fur, Color dark, Color light, bool dazed, float breath, float ink)
    {
        var hc = new Vector2(2f + 2f * _charge, -118f - breath * 0.8f + 3f * _daze);
        float ear = 4f * _charge + 5f * _daze;
        for (int side = -1; side <= 1; side += 2)
        {
            var tip = hc + new Vector2(side * 21f - ear * 0.8f, -28f + ear);
            Paint.Poly(this, [hc + new Vector2(side * 19f, -5f), hc + new Vector2(side * 21.5f - ear * 0.3f, -17f), tip, hc + new Vector2(side * 12f, -20f), hc + new Vector2(side * 5f, -13f)], fur, CharacterMaterial.Fur, 2.3f, 1.5f, 0.3f, 46f);
            Paint.Poly(this, [hc + new Vector2(side * 15.6f, -9f), tip.Lerp(hc + new Vector2(side * 14f, -12f), 0.26f), hc + new Vector2(side * 8.6f, -13.6f)], Palette.Pink, CharacterMaterial.Skin, 0f, 0f, 0.36f);
        }

        Paint.Fluff(this, hc, new Vector2(21.5f, 16.4f), fur, 0.9f, 11, 3 + Id, ink, 0.32f, 46f, 0.3f);
        for (int i = -1; i <= 1; i++)
            Paint.Limb(this, [hc + new Vector2(2.4f + i * 5f, -15f + 0.6f * i * i), hc + new Vector2(2.4f + i * 4f, -10f)], 2.9f, 1f, dark, CharacterMaterial.Fur, 0f);
        // Strong heroic chin.
        Paint.Blob(this, hc + new Vector2(2.4f, 10f), new Vector2(11.5f, 6.6f), light, CharacterMaterial.Fur, 1.8f, 0f, 0.34f);

        var eL = hc + new Vector2(-5f, -2f);
        var eR = hc + new Vector2(10f, -2f);
        if (dazed)
        {
            Toon.DeadEye(this, eL, 4.5f);
            Toon.DeadEye(this, eR, 4.5f);
            Paint.Oval(this, hc + new Vector2(2.4f, 8f), new Vector2(5f, 4f), Palette.Mouth, 1.6f);
        }
        else
        {
            float cycle = (_anim * 0.3f + Id * 0.4f) % 1f;
            float open = cycle < 0.95f ? 1f : MathF.Abs(cycle - 0.975f) / 0.025f;
            Span<Vector2> pupilPts = stackalloc Vector2[10];
            for (int i = 0; i < 2; i++)
            {
                var e = i == 0 ? eL : eR;
                Paint.Oval(this, e, new Vector2(5.8f, MathF.Max(1f, 5.8f * open)), Palette.CatEye, 1.8f);
                this.SpanColoredPolygon(Toon.EllipsePoints(pupilPts, e + new Vector2(1.5f, 0.2f), new Vector2(2.3f, MathF.Max(0.6f, 2.5f * open))), Palette.Ink);
                if (open > 0.5f) DrawCircle(e + new Vector2(0.7f, -0.8f), 0.8f, Palette.White);
            }

            // One brow pops up while flexing: cocky.
            Paint.Limb(this, [hc + new Vector2(-13f, -9f - 2f * _flex), hc + new Vector2(-5f, -7.4f - 3f * _flex), hc + new Vector2(2f, -4.6f)], 1.8f, 3f, Palette.InkSoft, CharacterMaterial.Fur, 0.7f);
            Paint.Limb(this, [hc + new Vector2(18f, -8.6f), hc + new Vector2(10f, -7f), hc + new Vector2(3.6f, -4.6f)], 1.8f, 3f, Palette.InkSoft, CharacterMaterial.Fur, 0.7f);
            // Cocky grin with sharp fang.
            var grin = Toon.Quadratic(stackalloc Vector2[8], new(hc.X - 5f, hc.Y + 7f), new(hc.X + 4f, hc.Y + 14f + _flex * 2f), new(hc.X + 11.6f, hc.Y + 5f - _flex));
            this.SpanPolyline(grin, Palette.Ink, 2.1f, true);
            Paint.Poly(this, [hc + new Vector2(5.6f, 9.4f), hc + new Vector2(9.4f, 8f), hc + new Vector2(8f, 13f)], Palette.White, CharacterMaterial.Horn, 1f);
        }

        this.SpanColoredPolygon([hc + new Vector2(0.4f, 3f), hc + new Vector2(5f, 3f), hc + new Vector2(2.8f, 5.8f)], Palette.Pink);
        Paint.Hatch(this, [hc + new Vector2(-12f, 6f), hc + new Vector2(-25f, 4f), hc + new Vector2(-12f, 8.4f), hc + new Vector2(-24f, 10f), hc + new Vector2(16f, 6f), hc + new Vector2(28f, 4f), hc + new Vector2(16f, 8.4f), hc + new Vector2(27f, 10f)], Palette.Ink, 1.3f);
    }

    private void DrawLeg(Vector2 hip, float restX, float phase, float amp, Color fill, float ink)
    {
        var foot = new Vector2(restX + MathF.Sin(phase) * amp, -5f - MathF.Max(0f, MathF.Cos(phase)) * amp * 0.6f + _bob);
        Paint.Limb(this, hip, hip.Lerp(foot, 0.5f) + new Vector2(3f, 0f), foot, 18f, 12f, fill, CharacterMaterial.Fur, ink, 0.32f);
        Paint.Smooth(this, [foot + new Vector2(-7f, -1f), foot + new Vector2(2f, -6f), foot + new Vector2(14f, -4f), foot + new Vector2(18.5f, 1.6f), foot + new Vector2(14f, 5.4f), foot + new Vector2(-5f, 5.4f)], fill.Lightened(0.06f), CharacterMaterial.Fur, 2.1f, 0f, 0.34f);
        Paint.Hatch(this, [foot + new Vector2(9f, 0.4f), foot + new Vector2(9.4f, 4.6f), foot + new Vector2(13.4f, 0.4f), foot + new Vector2(13.8f, 4.4f)], Palette.Ink with { A = 0.75f }, 1.3f);
    }

    private void DrawArm(int i, Color fill, Color muscle, float ink)
    {
        int side = i == 0 ? -1 : 1;
        var sh = Shoulder(side);
        Vector2 elbow = _elbow[i], fist = _fist[i];
        // Round deltoid, bulging biceps, forearm narrowing to the wrist.
        Paint.Limb(this, sh, elbow, fist, 24f, 15f, fill, CharacterMaterial.Fur, ink, 0.36f);
        var along = (elbow - sh).Normalized();
        var up = along.Orthogonal() * (along.Orthogonal().Y > 0f ? -1f : 1f);
        Paint.Blob(this, sh.Lerp(elbow, 0.58f) + up * (3f + 5f * _flex), new Vector2(14.5f + 2f * _flex, 10f + 3.4f * _flex), muscle, CharacterMaterial.Fur, 2f, along.Angle(), 0.4f);
        Paint.Blob(this, sh, new Vector2(13.5f, 12.4f), fill, CharacterMaterial.Fur, 2.2f, along.Angle(), 0.4f);
        // Fist with knuckles, and a sweatband at the wrist.
        var d = (fist - elbow).Normalized();
        var n = d.Orthogonal();
        var wrist = fist - d * 9f;
        Paint.Limb(this, [wrist - n * 7f, wrist + n * 7f], 6f, 6f, Palette.TntRed, CharacterMaterial.Cloth, 1.8f);
        Paint.Blob(this, fist, new Vector2(12f, 11f), fill, CharacterMaterial.Fur, ink, d.Angle(), 0.34f);
        Paint.Hatch(this, [fist + d * 10f + n * 4f, fist + d * 4.6f + n * 3.6f, fist + d * 11f, fist + d * 5f, fist + d * 10f - n * 4f, fist + d * 4.6f - n * 3.6f], Palette.Ink with { A = 0.8f }, 1.5f);
    }
}
