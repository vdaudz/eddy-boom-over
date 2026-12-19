using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.Actors;

/// <summary>Gueule-Plante: big jaws on a stem, telegraphs before snapping (CB-11/12).</summary>
public partial class ChomperNode : Node2D
{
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
        QueueRedraw();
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

    public override void _Draw()
    {
        var m = Model;
        int f = m.Facing;
        if (m.State == ChomperState.Destroyed)
        {
            Toon.Poly(this, [new(-14f, 0f), new(-8f, -34f), new(0f, -22f), new(6f, -40f), new(14f, 0f)], new Color("3a2f25"), 4f);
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
        // Leaves at the base, swaying, with a midrib.
        float lw = 3f * MathF.Sin(_time * 2.2f);
        Vector2[][] leaves =
        [
            [new(-6f, 0f), new(-46f, -14f + lw), new(-22f, -32f)], [new(6f, 0f), new(46f, -12f - lw), new(24f, -32f)],
            [new(-4f, 0f), new(-26f, -6f), new(-34f, 6f + lw * 0.5f)], [new(4f, 0f), new(28f, -5f), new(36f, 6f - lw * 0.5f)],
        ];
        foreach (var leaf in leaves)
        {
            Toon.Poly(this, leaf, Palette.PlantDark, 4f);
            DrawLine(leaf[0], leaf[1].Lerp(leaf[2], 0.45f), Palette.Plant, 2.5f, true);
        }

        // Stem with thorns and a lit side.
        var head = new Vector2(30f + lunge, -82f).Rotated(sway);
        Vector2[] stem = [new(0f, -2f), new(-6f, -40f), new(head.X * 0.4f, head.Y + 14f), head + new Vector2(-18f, 6f)];
        Toon.Poly(this, [stem[1] + new Vector2(-5f, -6f), stem[1] + new Vector2(-19f, -4f), stem[1] + new Vector2(-5f, 5f)], Palette.PlantDark, 3f);
        Toon.Poly(this, [new(0f, -16f), new(14f, -22f), new(2f, -27f)], Palette.PlantDark, 3f);
        Toon.Polyline(this, stem, 13f, Palette.Plant, 4f);
        DrawPolyline([stem[0] + new Vector2(3f, 0f), stem[1] + new Vector2(3f, 0f), stem[2] + new Vector2(2f, 3f)], Palette.Plant.Lightened(0.25f), 3f, true);

        // Jaws hinge at the back of the head.
        var hinge = head + new Vector2(-20f, 0f);
        float upA = -0.15f - open * 0.85f;
        float loA = 0.1f + open * 0.45f;
        DrawJaw(hinge, upA, upper: true);
        DrawJaw(hinge, loA, upper: false);

        // Eyes on stalks.
        var eyeBase = hinge + new Vector2(10f, -18f).Rotated(upA * 0.5f);
        for (int i = 0; i < 2; i++)
        {
            var e = eyeBase + new Vector2(i * 16f - 6f, -14f - i * 4f);
            Toon.Stroke(this, eyeBase + new Vector2(i * 8f, 0f), e, 5f, Palette.Plant, 3f);
            if (stunned) Toon.DeadEye(this, e, 6f);
            else
            {
                Toon.Eye(this, e, 9.5f, new Vector2(1f, 0.2f + 0.5f * open), Palette.CatEye, snapping ? 0.25f : 0.45f);
                DrawLine(e + new Vector2(-10f, -10f), e + new Vector2(9f, -3f - 3f * open), Palette.Ink, 4.5f, true);
            }
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (stunned)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = _time * 5f + i * Mathf.Tau / 3f;
                Toon.Poly(this, Toon.Star(new Vector2(f * 30f + Mathf.Cos(a) * 30f, -140f + Mathf.Sin(a) * 8f), 10f, 4.5f, 5), Palette.Spark, 2.5f);
            }
        }
        else if (snapping && m.StateTime < 0.16f)
        {
            // Bite lines radiating from the jaws.
            float k = m.StateTime / 0.16f;
            var at = new Vector2(f * (86f + lunge), -80f);
            for (int i = 0; i < 5; i++)
            {
                var d = Vector2.FromAngle((i - 2) * 0.45f + (f < 0 ? Mathf.Pi : 0f));
                DrawLine(at + d * (20f + 30f * k), at + d * (38f + 44f * k), Palette.White with { A = 1f - k }, 5f, true);
            }
        }
    }

    private void DrawJaw(Vector2 hinge, float angle, bool upper)
    {
        float s = upper ? -1f : 1f;
        var pts = new List<Vector2>
        {
            new(0f, 0f), new(10f, 26f * s), new(40f, 30f * s), new(66f, 14f * s), new(74f, 2f * s),
        };
        var rot = pts.Select(p => hinge + p.Rotated(angle)).ToArray();
        // Teeth along the inner edge.
        for (int i = 0; i < 5; i++)
        {
            var a = hinge + new Vector2(14f + i * 12f, 1f * s).Rotated(angle);
            var b = hinge + new Vector2(20f + i * 12f, 1f * s).Rotated(angle);
            var tip = hinge + new Vector2(17f + i * 12f, -11f * s).Rotated(angle);
            Toon.Poly(this, [a, tip, b], Palette.White, 2.5f);
        }

        DrawColoredPolygon(rot, Palette.Plant);
        if (upper)
        {
            Toon.Glint(this, hinge + new Vector2(16f, -20f).Rotated(angle), hinge + new Vector2(42f, -24f).Rotated(angle), 5f, 0.3f);
        }
        else
        {
            var shade = new[] { new Vector2(10f, 26f), new Vector2(40f, 30f), new Vector2(66f, 14f), new Vector2(54f, 13f), new Vector2(38f, 21f), new Vector2(15f, 18f) }
                .Select(p => hinge + p.Rotated(angle)).ToArray();
            DrawColoredPolygon(shade, Palette.PlantDark);
        }

        Toon.Closed(this, rot, Palette.Ink, 4.5f);
        var inner = new[] { new Vector2(6f, 3f * s), new Vector2(64f, 4f * s), new Vector2(40f, 14f * s), new Vector2(12f, 12f * s) }
            .Select(p => hinge + p.Rotated(angle)).ToArray();
        DrawColoredPolygon(inner, Palette.Mouth);
        DrawLine(inner[0], inner[1], Palette.Pink, 3f, true); // gums
        if (!upper) Toon.Ellipse(this, hinge + new Vector2(34f, 7f).Rotated(angle), new Vector2(15f, 4.5f), Palette.Pink, 2.5f, angle);
        for (int i = 0; i < 3; i++)
            DrawCircle(hinge + new Vector2(22f + i * 16f, 22f * s).Rotated(angle), 3.5f, upper ? Palette.PlantDark : Palette.Plant.Darkened(0.45f));
    }
}
