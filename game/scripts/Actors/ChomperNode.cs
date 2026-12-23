using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Gueule-Plante: big jaws on a stem, telegraphs before snapping (CB-11/12).</summary>
public partial class ChomperNode : Node2D, IAnimatedActor
{
    /// <summary>Local-space area covered by the drawing, for off-screen culling (PF-05). Jaws, lunge and stun stars.</summary>
    public static readonly Rect2 CullBounds = new Rect2(-220f, -280f, 440f, 320f);

    private float _anim;
    private float _open, _lunge, _stun; // eased jaw, lunge and dizziness (CP-11)
    private readonly FollowThrough _leaves = new(2.2f, 0.25f, 0.03f, 8f);
    private float _droolClock;
    private ChomperState _lastState;

    public Chomper Model { get; private set; } = null!;
    public int Id { get; private set; }

    public static ChomperNode Create(int id, ChomperDef def) => new()
    {
        Id = id,
        Model = new Chomper(def.Feet, def.Facing, def.PhaseOffset),
        Position = new Vector2(def.Feet.X, def.Feet.Y),
        Name = $"Chomper{id}",
        ZIndex = 4,
    };

    public float AnimTime => _anim;

    public override void _Ready() => Paint.Setup(this);

    public void Tick(float dt)
    {
        Model.Update(dt);
        EmitFx(dt);
    }

    private void EmitFx(float dt)
    {
        var m = Model;
        var state = m.State;
        bool entered = state != _lastState;
        _lastState = state;
        if (FxSystem.Current is not { } fx) return;
        var bite = GlobalPosition + new Vector2(m.Facing * 78f, -78f);
        if (entered && state == ChomperState.Snapping)
        {
            _leaves.Kick(new NVec(-90f, 40f));
            fx.Impact(bite, new Vector2(m.Facing, -0.2f), Palette.White, 0.75f);
            fx.Dust(GlobalPosition, 4, -m.Facing);
        }
        else if (entered && state == ChomperState.Destroyed)
        {
            fx.Smoke(GlobalPosition + new Vector2(0f, -50f), 5, 1.4f);
            for (int i = 0; i < 6; i++)
                fx.Emit(FxKind.Debris, GlobalPosition + new Vector2(0f, -60f), Vector2.FromAngle(-Mathf.Pi / 2f + (i - 2.5f) * 0.35f) * (500f + 90f * i), 0.9f, 12f, 6f,
                    i % 2 == 0 ? Palette.Plant : Palette.PlantDark, gravity: 1800f, spin: 9f - 3f * i);
        }

        if (state == ChomperState.Waiting && m.JawOpenness > 0.6f)
        {
            _droolClock -= dt;
            if (_droolClock <= 0f)
            {
                _droolClock = 0.32f;
                fx.Emit(FxKind.Drop, bite + new Vector2(-m.Facing * 14f, 6f), new Vector2(0f, 60f), 0.5f, 5.5f, 3f, Palette.Water, gravity: 1000f);
            }
        }
    }

    /// <summary>Redraw at most once per rendered frame (spec 011, PF-18): a redraw queued from a physics tick runs at the end of
    /// that tick, so a slow frame catching up 4 ticks used to rebuild the drawing 4 times.</summary>
    public override void _Process(double delta)
    {
        Animate(ActorClock.Step(delta));
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    private void Animate(float dt)
    {
        if (dt <= 0f) return;
        var m = Model;
        bool snapping = m.State == ChomperState.Snapping;
        _anim += dt;
        // The bite stays instantaneous to the eye; only the slow moves are eased.
        _open = Damp.To(_open, m.JawOpenness, snapping ? 70f : 22f, dt);
        _lunge = Damp.To(_lunge, snapping ? 26f * MathF.Max(0f, 1f - m.StateTime / Chomper.SnapDuration) : 0f, 60f, dt);
        _stun = Damp.To(_stun, m.State == ChomperState.Stunned ? 1f : 0f, 12f, dt);
        _leaves.Update(dt, NVec.Zero);
    }

    public override void _Draw()
    {
        var m = Model;
        int f = m.Facing;
        if (m.State == ChomperState.Destroyed)
        {
            Toon.Poly(this, [new(-14f, 0f), new(-8f, -34f), new(0f, -22f), new(6f, -40f), new(14f, 0f)], new Color("3a2f25"), 2.6f);
            for (int i = 0; i < 3; i++)
            {
                float k = (_anim * 0.7f + i * 0.33f) % 1f;
                DrawCircle(new Vector2(4f * MathF.Sin(_anim + i), -40f - k * 90f), 6f + 10f * k, Palette.Smoke with { A = 0.6f * (1f - k) });
            }
            return;
        }

        bool snapping = m.State == ChomperState.Snapping;
        bool stunned = m.State == ChomperState.Stunned;
        float open = _open;
        float lunge = _lunge;
        float sway = Mathf.Lerp(0.05f * MathF.Sin(_anim * 2f), 0.15f * MathF.Sin(_anim * 3f), _stun);

        Toon.GroundShadow(this, new Vector2(f * 8f, 2f), 62f, 0.38f);
        DrawSetTransform(Vector2.Zero, 0f, new Vector2(f, 1f));
        // Lush curved basal leaves with central vein highlights.
        float lw = 3.2f * MathF.Sin(_anim * 2.2f);
        float kick = _leaves.Offset.X;
        DrawLeaf(new(-50f + kick, -17f + lw), new(-24f, -40f), Palette.PlantDark);
        DrawLeaf(new(50f + kick, -15f - lw), new(26f, -38f), Palette.PlantDark);
        DrawLeaf(new(-36f + kick * 0.6f, 5f + lw * 0.5f), new(-22f, -16f), Palette.Plant);
        DrawLeaf(new(38f + kick * 0.6f, 5f - lw * 0.5f), new(22f, -16f), Palette.Plant);

        // Tapered curved stem with hooked thorns.
        var head = new Vector2(30f + lunge, -82f + 1.6f * MathF.Sin(_anim * 2f - 0.9f)).Rotated(sway);
        var stem = Toon.Cubic(stackalloc Vector2[11], new(0f, -2f), new(-10f, -34f), new(head.X * 0.3f, head.Y + 26f), new(head.X - 18f, head.Y + 6f));
        Paint.Poly(this, [stem[3] + new Vector2(-5f, -6f), stem[3] + new Vector2(-14f, -7f), stem[3] + new Vector2(-21f, -3f), stem[3] + new Vector2(-5f, 5f)], Palette.PlantDark, CharacterMaterial.Horn, 2f);
        Paint.Poly(this, [stem[1] + new Vector2(4f, -6f), stem[1] + new Vector2(12f, -11f), stem[1] + new Vector2(19f, -12f), stem[1] + new Vector2(5f, 4f)], Palette.PlantDark, CharacterMaterial.Horn, 2f);
        Paint.Limb(this, stem, 17f, 11.5f, Palette.Plant, CharacterMaterial.Leaf, 2.6f, 0.34f);
        Span<Vector2> rings = stackalloc Vector2[10];
        for (int i = 0; i < 5; i++)
        {
            var d = (stem[i * 2 + 1] - stem[i * 2]).Normalized();
            float w = 6.6f - i * 0.5f;
            rings[i * 2] = stem[i * 2 + 1] + d.Orthogonal() * w * 0.2f;
            rings[i * 2 + 1] = stem[i * 2 + 1] + d.Orthogonal() * w + d * 2.4f;
        }

        Paint.Hatch(this, rings, Palette.Ink with { A = 0.5f }, 1.5f);

        // Jaws hinge at the back of the head.
        var hinge = head + new Vector2(-20f, 0f);
        float upA = -0.15f - open * 0.85f;
        float loA = 0.1f + open * 0.45f;

        // Translucent drool strands stretching between the jaws when wide open.
        if (open > 0.3f && !stunned)
        {
            float alpha = Mathf.Clamp((open - 0.3f) / 0.5f, 0f, 0.7f);
            var droolCol = Palette.Slime with { A = alpha };
            for (int i = 0; i < 2; i++)
            {
                float dx = 34f + i * 20f;
                var a = hinge + new Vector2(dx, -2f).Rotated(upA);
                var b = hinge + new Vector2(dx - 3f, 2f).Rotated(loA);
                DrawLine(a, b, droolCol, 2.8f - i * 0.6f, true);
                DrawCircle(a.Lerp(b, 0.45f + 0.15f * MathF.Sin(_anim * 4f + i)), 3.2f, droolCol);
            }
        }

        DrawJaw(hinge, upA, upper: true);
        DrawJaw(hinge, loA, upper: false);

        // Bulging yellow eyes on curved stalks with fierce brows.
        var eyeBase = hinge + new Vector2(10f, -18f).Rotated(upA * 0.5f);
        Span<Vector2> pupilPts = stackalloc Vector2[12];
        for (int i = 0; i < 2; i++)
        {
            var e = eyeBase + new Vector2(i * 17f - 6f, -15f - i * 4f);
            Paint.Limb(this, [eyeBase + new Vector2(i * 8f, 0f), eyeBase.Lerp(e, 0.5f) + new Vector2(i * 4f + 1.5f * MathF.Sin(_anim * 3f + i), 0f), e], 7f, 5f, Palette.Plant, CharacterMaterial.Leaf, 2f);
            if (stunned) Toon.DeadEye(this, e, 6f);
            else
            {
                // Slitted, wary eyes that widen before the bite.
                Paint.Oval(this, e, new Vector2(10.2f, 10.2f), Palette.CatEye, 2.2f);
                var pupil = e + new Vector2(3.6f, 0.8f + 2f * open);
                this.SpanColoredPolygon(Toon.EllipsePoints(pupilPts, pupil, new Vector2(2.4f + 1.4f * open, 5.4f)), Palette.Ink);
                DrawCircle(pupil + new Vector2(-1.4f, -2.6f), 1.7f, Palette.White);
                DrawLine(e + new Vector2(-10.5f, -10.5f), e + new Vector2(9.5f, -3f - 3f * open), Palette.Ink, 2.8f, true);
            }
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (stunned)
        {
            Span<Vector2> star = stackalloc Vector2[10];
            for (int i = 0; i < 3; i++)
            {
                float a = _anim * 5f + i * Mathf.Tau / 3f;
                Toon.Poly(this, Toon.Star(star, new Vector2(f * 30f + Mathf.Cos(a) * 30f, -140f + Mathf.Sin(a) * 8f), 10f, 4.5f), Palette.Spark, 2.0f);
            }
        }
        else if (snapping && m.StateTime < 0.16f)
        {
            float k = m.StateTime / 0.16f;
            var at = new Vector2(f * (86f + lunge), -80f);
            for (int i = 0; i < 5; i++)
            {
                var d = Vector2.FromAngle((i - 2) * 0.45f + (f < 0 ? Mathf.Pi : 0f));
                DrawLine(at + d * (20f + 30f * k), at + d * (38f + 44f * k), Palette.White with { A = 1f - k }, 4f, true);
            }
        }
    }

    private void DrawLeaf(Vector2 tip, Vector2 ctrl, Color fill)
    {
        // Leaf outline: top curve (7 points) then the bottom curve without its two shared end points (5).
        Span<Vector2> poly = stackalloc Vector2[12];
        Span<Vector2> bot = stackalloc Vector2[7];
        var mid = tip * 0.45f + new Vector2(0f, 10f);
        Toon.Quadratic(poly[..7], NVec.Zero, new(ctrl.X, ctrl.Y), new(tip.X, tip.Y));
        Toon.Quadratic(bot, new(tip.X, tip.Y), new(mid.X, mid.Y), NVec.Zero);
        bot[1..6].CopyTo(poly[7..]);
        Paint.Poly(this, poly, fill, CharacterMaterial.Leaf, 2.4f, tip.Angle(), 0.3f);
        var vein = tip * 0.48f + new Vector2(0f, -3f);
        var side = tip.Normalized().Orthogonal() * 6f;
        Paint.Hatch(this,
        [
            tip * 0.06f, vein, vein, tip * 0.86f,
            tip * 0.3f + new Vector2(0f, -2f), tip * 0.44f + side * 0.7f, tip * 0.3f + new Vector2(0f, -2f), tip * 0.44f - side * 0.7f,
            tip * 0.55f + new Vector2(0f, -3f), tip * 0.68f + side * 0.45f, tip * 0.55f + new Vector2(0f, -3f), tip * 0.68f - side * 0.45f,
        ], Palette.Plant.Lightened(0.3f) with { A = 0.85f }, 1.6f);
    }

    private void DrawJaw(Vector2 hinge, float angle, bool upper)
    {
        float s = upper ? -1f : 1f;
        Vector2 At(float x, float y) => hinge + new Vector2(x, y * s).Rotated(angle);

        // Varied sharp teeth along the inner edge (long fangs + smaller teeth), slightly curved backwards.
        ReadOnlySpan<float> heights = [9f, 15f, 10f, 16f, 11f];
        for (int i = 0; i < 5; i++)
        {
            float x = 13f + i * 12f, th = heights[i];
            Paint.Poly(this, [At(x, 2f), At(x + 1.4f, -th * 0.55f), At(x + 2.2f, -th), At(x + 6f, -th * 0.45f), At(x + 7.6f, 2f)], Palette.White, CharacterMaterial.Horn, 1.7f, angle + Mathf.Pi / 2f, 0.12f);
        }

        // Closed rind: outer curve and back along the gum.
        var fill = upper ? Palette.Plant : Palette.Plant.Darkened(0.16f);
        Paint.Smooth(this, [At(-3f, 1f), At(4f, 10f), At(18f, 20f), At(36f, 23.5f), At(55f, 17f), At(70f, 7f), At(77f, 2f), At(56f, 1f), At(28f, 0.5f)], fill, CharacterMaterial.Leaf, 2.8f, angle, 0.36f);
        if (upper) Toon.Glint(this, At(18f, 16.5f), At(46f, 18.5f), 4.5f, 0.3f);

        // Warts: rim, then lit top.
        Span<Vector2> warts = [At(15f, 13f), At(27f, 17.5f), At(40f, 14f), At(52f, 13f), At(33f, 9f)];
        ReadOnlySpan<float> sizes = [2.6f, 3.8f, 4.4f, 2.8f, 2.2f];
        Paint.Discs(this, warts, sizes, 1f, Palette.Ink with { A = 0.55f });
        Paint.Discs(this, warts, sizes, 0f, upper ? Palette.PlantDark : Palette.Plant.Darkened(0.42f));
        for (int i = 0; i < warts.Length; i++) warts[i] += new Vector2(-0.8f, -1f);
        Paint.Discs(this, warts, sizes, -1.5f, Palette.Plant.Lightened(0.28f));

        // Dark throat and fleshy gum rim.
        this.SpanColoredPolygon([At(4f, 2f), At(70f, 3f), At(48f, 10f), At(12f, 10f)], Palette.Mouth);
        this.SpanColoredPolygon([At(4f, 2f), At(48f, 10f), At(12f, 10f)], Palette.Mouth.Darkened(0.45f));
        Paint.Limb(this, [At(3f, 1f), At(24f, 2.4f), At(48f, 2.4f), At(70f, 2.6f)], 4.4f, 3.2f, Palette.Pink, CharacterMaterial.Skin, 0.8f, 0.3f);

        if (!upper)
        {
            float wiggle = MathF.Sin(_anim * 6f) * 2f;
            var tongue = Toon.Quadratic(stackalloc Vector2[7], new(16f, 8f), new(38f, 1f + wiggle), new(54f, 8f + wiggle));
            for (int i = 0; i < tongue.Length; i++) tongue[i] = hinge + tongue[i].Rotated(angle);
            Paint.Limb(this, tongue, 9.5f, 5.5f, Palette.Pink, CharacterMaterial.Slick, 1.8f, 0.34f);
        }
    }
}
