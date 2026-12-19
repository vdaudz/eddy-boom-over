using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.Actors;

/// <summary>Gueule-Plante: big jaws on a stem, telegraphs before snapping (CB-11/12).</summary>
public partial class ChomperNode : Node2D
{
    private float _time;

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
        QueueRedraw();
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

        DrawSetTransform(Vector2.Zero, 0f, new Vector2(f, 1f));
        // Pot of leaves.
        Toon.Poly(this, [new(-6f, 0f), new(-40f, -16f), new(-20f, -30f)], Palette.PlantDark, 4f);
        Toon.Poly(this, [new(6f, 0f), new(40f, -14f), new(22f, -30f)], Palette.PlantDark, 4f);
        // Stem.
        var head = new Vector2(30f + lunge, -82f).Rotated(sway);
        Toon.Polyline(this, [new(0f, -2f), new(-6f, -40f), new(head.X * 0.4f, head.Y + 14f), head + new Vector2(-18f, 6f)], 13f, Palette.Plant, 4f);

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
            else Toon.Eye(this, e, 9f, new Vector2(1f, 0.2f), Palette.CatEye);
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
        else if (open > 0.7f && !snapping)
        {
            float k = (_time * 2f) % 1f;
            DrawCircle(new Vector2(f * (60f + lunge), -60f + k * 50f), 5f * (1f - k) + 2f, new Color("9be3ff"));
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

        Toon.Poly(this, rot, Palette.Plant, 4.5f);
        var inner = new[] { new Vector2(6f, 3f * s), new Vector2(64f, 4f * s), new Vector2(40f, 14f * s), new Vector2(12f, 12f * s) }
            .Select(p => hinge + p.Rotated(angle)).ToArray();
        DrawColoredPolygon(inner, Palette.Mouth);
        for (int i = 0; i < 3; i++) DrawCircle(hinge + new Vector2(22f + i * 16f, 22f * s).Rotated(angle), 3.5f, Palette.PlantDark);
    }
}
