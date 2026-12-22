using EddyBoomOver.Core.Magic;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Wrong note falling from the sky: growing shadow, then SPLAT (spec 012, MG-11).</summary>
public partial class GiantNoteNode : Node2D
{
    private float _shown;

    public GiantNote Model { get; private set; } = null!;

    public static GiantNoteNode Create(NVec feet) => new()
    {
        Model = new GiantNote(feet), Position = feet.ToGodot(), Name = "GiantNote", ZIndex = 6,
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off,
    };

    public override void _Process(double delta)
    {
        _shown += (Model.Fall - _shown) * (1f - MathF.Exp(-(float)delta * 60f));
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Model.Warning, fade = Model.Fade;
        if (!Model.HasLanded)
        {
            Toon.Ellipse(this, new Vector2(0f, -2f), new Vector2(30f + 60f * w, 6f + 8f * w), Palette.Ink with { A = 0.2f + 0.35f * w }, 0f);
            DrawArc(new Vector2(0f, -2f), 34f + 50f * w, Mathf.Pi, Mathf.Tau, 20, Palette.TntRed with { A = 0.7f * w }, 4f, true);
        }

        if (Model.Fall <= 0f) return;
        float squash = Model.HasLanded ? 1f - 0.18f * MathF.Max(0f, (fade - 0.85f) / 0.15f) : 1.12f;
        DrawSetTransform(new Vector2(0f, -GiantNote.FallHeight * (1f - _shown)), 0f, new Vector2(2f - squash, squash));
        var ink = Palette.Ink with { A = MathF.Min(1f, fade * 3f) };
        var rim = Palette.White with { A = ink.A * 0.9f };
        for (int pass = 0; pass < 2; pass++)
        {
            float g = pass == 0 ? 5f : 0f;
            var col = pass == 0 ? rim : ink;
            Toon.Ellipse(this, new Vector2(-22f, -40f), new Vector2(54f + g, 40f + g), col, 0f, -0.25f);
            DrawRect(new Rect2(16f - g, -206f - g, 15f + g * 2f, 166f + g), col);
            this.SpanColoredPolygon([new(16f - g, -210f - g), new(31f + g, -210f - g), new(80f + g, -150f), new(72f + g, -108f + g), new(56f - g, -142f + g), new(31f + g, -158f + g)], col);
        }

        DrawArc(new Vector2(-34f, -48f), 22f, 3.6f, 4.8f, 10, Palette.White with { A = ink.A * 0.5f }, 5f, true);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
