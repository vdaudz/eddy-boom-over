using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Gueule-Plante: big jaws on a stem, telegraphs before snapping (CB-11/12).</summary>
public partial class ChomperNode : Node2D
{
    /// <summary>Local-space area covered by the drawing, for off-screen culling (PF-05). Jaws, lunge and stun stars.</summary>
    public static readonly Rect2 CullBounds = new Rect2(-220f, -280f, 440f, 320f);

    private float _time;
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

    public void Tick(float dt)
    {
        _time += dt;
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
    public override void _Process(double delta) => OnScreen.RedrawIfVisible(this, CullBounds);

    public override void _Draw()
    {
        var m = Model;
        int f = m.Facing;
        if (m.State == ChomperState.Destroyed)
        {
            Toon.Poly(this, [new(-14f, 0f), new(-8f, -34f), new(0f, -22f), new(6f, -40f), new(14f, 0f)], new Color("3a2f25"), 2.6f);
            for (int i = 0; i < 3; i++)
            {
                float k = (_time * 0.7f + i * 0.33f) % 1f;
                DrawCircle(new Vector2(4f * MathF.Sin(_time + i), -40f - k * 90f), 6f + 10f * k, Palette.Smoke with { A = 0.6f * (1f - k) });
            }
            return;
        }

        bool snapping = m.State == ChomperState.Snapping;
        bool stunned = m.State == ChomperState.Stunned;
        float open = m.JawOpenness;
        float lunge = snapping ? 26f * MathF.Max(0f, 1f - m.StateTime / Chomper.SnapDuration) : 0f;
        float sway = stunned ? 0.15f * MathF.Sin(_time * 3f) : 0.05f * MathF.Sin(_time * 2f);

        Toon.GroundShadow(this, new Vector2(f * 8f, 2f), 62f, 0.38f);
        DrawSetTransform(Vector2.Zero, 0f, new Vector2(f, 1f));
        // Lush curved basal leaves with central vein highlights.
        float lw = 3.2f * MathF.Sin(_time * 2.2f);
        DrawLeaf(Vector2.Zero, new(-48f, -16f + lw), new(-22f, -38f), Palette.PlantDark);
        DrawLeaf(Vector2.Zero, new(48f, -14f - lw), new(24f, -36f), Palette.PlantDark);
        DrawLeaf(Vector2.Zero, new(-34f, 6f + lw * 0.5f), new(-22f, -14f), Palette.Plant);
        DrawLeaf(Vector2.Zero, new(36f, 6f - lw * 0.5f), new(22f, -14f), Palette.Plant);

        // Tapered curved stem with hooked thorns.
        var head = new Vector2(30f + lunge, -82f).Rotated(sway);
        Span<NVec> stemNum = stackalloc NVec[11];
        EddyBoomOver.Core.Geometry.OrganicShape.SampleCubic(
            new(0f, -2f),
            new(-10f, -34f),
            new(head.X * 0.3f, head.Y + 26f),
            new(head.X - 18f, head.Y + 6f),
            stemNum);
        var stem = Toon.AsGodot(stemNum);
        Toon.Poly(this, [stem[3] + new Vector2(-5f, -6f), stem[3] + new Vector2(-20f, -4f), stem[3] + new Vector2(-5f, 5f)], Palette.PlantDark, 2.0f);
        Toon.Poly(this, [stem[1] + new Vector2(4f, -6f), stem[1] + new Vector2(18f, -12f), stem[1] + new Vector2(5f, 4f)], Palette.PlantDark, 2.0f);
        Toon.TaperedStroke(this, stem, 16f, 11f, Palette.Plant, Palette.Plant.Lightened(0.28f), Palette.PlantDark, 2.6f);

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
                DrawCircle(a.Lerp(b, 0.45f + 0.15f * MathF.Sin(_time * 4f + i)), 3.2f, droolCol);
            }
        }

        DrawJaw(hinge, upA, upper: true);
        DrawJaw(hinge, loA, upper: false);

        // Bulging yellow eyes on curved stalks with fierce brows.
        var eyeBase = hinge + new Vector2(10f, -18f).Rotated(upA * 0.5f);
        for (int i = 0; i < 2; i++)
        {
            var e = eyeBase + new Vector2(i * 17f - 6f, -15f - i * 4f);
            Toon.TaperedStroke(this, [eyeBase + new Vector2(i * 8f, 0f), e], 6.5f, 4.5f, Palette.Plant, null, Palette.PlantDark, 2.0f);
            if (stunned) Toon.DeadEye(this, e, 6f);
            else
            {
                Toon.Eye(this, e, 10.2f, new Vector2(1f, 0.2f + 0.5f * open), Palette.CatEye, snapping ? 0.22f : 0.4f);
                DrawLine(e + new Vector2(-10.5f, -10.5f), e + new Vector2(9.5f, -3f - 3f * open), Palette.Ink, 2.8f, true);
            }
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (stunned)
        {
            Span<Vector2> star = stackalloc Vector2[10];
            for (int i = 0; i < 3; i++)
            {
                float a = _time * 5f + i * Mathf.Tau / 3f;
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

    private void DrawLeaf(Vector2 root, Vector2 tip, Vector2 ctrl, Color fill)
    {
        // Leaf outline: top curve (7 points) then the bottom curve without its two shared end points (5).
        Span<NVec> bot = stackalloc NVec[7];
        Span<NVec> poly = stackalloc NVec[12];
        EddyBoomOver.Core.Geometry.OrganicShape.SampleQuadratic(new(root.X, root.Y), new(ctrl.X, ctrl.Y), new(tip.X, tip.Y), poly[..7]);
        EddyBoomOver.Core.Geometry.OrganicShape.SampleQuadratic(
            new(tip.X, tip.Y), new(root.Lerp(tip, 0.45f).X, root.Lerp(tip, 0.45f).Y + 10f), new(root.X, root.Y), bot);
        bot[1..6].CopyTo(poly[7..]);
        Toon.Poly(this, Toon.AsGodot(poly), fill, 2.4f);
        this.SpanPolyline([root, root.Lerp(tip, 0.48f) + new Vector2(0f, -3f), tip], Palette.Plant.Lightened(0.24f), 2.0f, true);
    }

    private void DrawJaw(Vector2 hinge, float angle, bool upper)
    {
        float s = upper ? -1f : 1f;
        Span<NVec> outer = stackalloc NVec[11];
        EddyBoomOver.Core.Geometry.OrganicShape.SampleQuadratic(new(0f, 0f), new(34f, 44f * s), new(76f, 4f * s), outer);

        // Varied sharp teeth along the inner edge (long fangs + smaller teeth).
        ReadOnlySpan<float> heights = [9f, 15f, 10f, 16f, 11f];
        for (int i = 0; i < 5; i++)
        {
            float th = heights[i];
            var a = hinge + new Vector2(13f + i * 12f, 1f * s).Rotated(angle);
            var b = hinge + new Vector2(20f + i * 12f, 1f * s).Rotated(angle);
            var tip = hinge + new Vector2(16.5f + i * 12f, -th * s).Rotated(angle);
            Toon.Poly(this, [a, tip, b], Palette.White, 1.8f);
        }

        Span<Vector2> rot = stackalloc Vector2[outer.Length];
        for (int i = 0; i < rot.Length; i++) rot[i] = hinge + new Vector2(outer[i].X, outer[i].Y).Rotated(angle);
        this.SpanColoredPolygon(rot, Palette.Plant);
        if (upper)
        {
            Toon.Glint(this, hinge + new Vector2(18f, -20f).Rotated(angle), hinge + new Vector2(46f, -23f).Rotated(angle), 5f, 0.34f);
        }
        else
        {
            Span<Vector2> shade = stackalloc Vector2[9];
            rot[1..9].CopyTo(shade);
            shade[8] = hinge + new Vector2(36f, 18f).Rotated(angle);
            this.SpanColoredPolygon(shade, Palette.PlantDark);
        }

        // Organic warty speckles.
        for (int i = 0; i < 3; i++)
            DrawCircle(hinge + new Vector2(20f + i * 18f, 16f * s + (i % 2) * 5f * s).Rotated(angle), 3.6f, upper ? Palette.PlantDark : Palette.Plant.Darkened(0.42f));

        Toon.Closed(this, rot, Palette.Ink, 2.8f);

        // Inner dark throat & fleshy pink gum/lip rim.
        ReadOnlySpan<Vector2> inner =
        [
            hinge + new Vector2(4f, 2f * s).Rotated(angle), hinge + new Vector2(70f, 3f * s).Rotated(angle),
            hinge + new Vector2(48f, 12f * s).Rotated(angle), hinge + new Vector2(12f, 12f * s).Rotated(angle),
        ];
        this.SpanColoredPolygon(inner, Palette.Mouth);
        this.SpanColoredPolygon([inner[0], inner[3], inner[2]], Palette.Mouth.Darkened(0.45f));
        DrawLine(inner[0], inner[1], Palette.Pink, 3.4f, true); // fleshy lip

        if (!upper)
        {
            float wiggle = MathF.Sin(_time * 6f) * 2f;
            Span<NVec> tongueNum = stackalloc NVec[7];
            EddyBoomOver.Core.Geometry.OrganicShape.SampleQuadratic(new(16f, 8f), new(38f, 2f + wiggle), new(54f, 9f + wiggle), tongueNum);
            Span<Vector2> tongue = Toon.AsGodot(tongueNum);
            for (int i = 0; i < tongue.Length; i++) tongue[i] = hinge + tongue[i].Rotated(angle);
            Toon.TaperedStroke(this, tongue, 9f, 5f, Palette.Pink, Palette.White with { A = 0.45f }, Palette.Mouth, 1.8f);
        }
    }
}
