using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Bubbling toxic acid. Drawn in front of actors so victims sink into it.</summary>
public partial class ToxicPitNode : Node2D
{
    private ToxicPitDef _def;
    private float _time;

    public static ToxicPitNode Create(ToxicPitDef def) =>
        new() { _def = def, Name = "ToxicPit", ZIndex = 6, Position = new Vector2(def.Rect.X, def.Rect.Y) };

    public override void _Process(double delta)
    {
        _time += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = _def.Rect.Width, h = _def.Rect.Height;
        var surface = new List<Vector2>();
        for (float x = 0; x <= w; x += 24f) surface.Add(new Vector2(x, 6f * MathF.Sin(x * 0.02f + _time * 2.2f) + 4f * MathF.Sin(x * 0.051f - _time * 1.3f)));
        surface.Add(new Vector2(w, 0f));
        var body = new List<Vector2>(surface) { new(w, h), new(0f, h) };
        DrawColoredPolygon(body.ToArray(), Palette.Acid with { A = 0.92f });
        DrawRect(new Rect2(0f, 90f, w, h - 90f), Palette.AcidDeep with { A = 0.7f });
        DrawPolyline(surface.ToArray(), Palette.AcidFoam, 7f, true);
        DrawPolyline(surface.Select(p => p + new Vector2(0f, -5f)).ToArray(), Palette.Ink, 4f, true);

        // Rising bubbles.
        for (int i = 0; i < w / 70f; i++)
        {
            float speed = 30f + 30f * Toon.Hash(i, 1);
            float x = Toon.Hash(i, 2) * w;
            float y = h * 0.6f - (_time * speed + Toon.Hash(i, 3) * 300f) % (h * 0.6f);
            float r = 4f + 7f * Toon.Hash(i, 4);
            DrawCircle(new Vector2(x + 6f * MathF.Sin(_time * 3f + i), y + 10f), r, Palette.AcidFoam with { A = 0.8f });
            DrawArc(new Vector2(x + 6f * MathF.Sin(_time * 3f + i), y + 10f), r, 0f, Mathf.Tau, 12, Palette.AcidDeep, 2f, true);
        }

        // Popping bubbles on the surface.
        for (int i = 0; i < w / 160f; i++)
        {
            float phase = (_time * 0.8f + Toon.Hash(i, 7)) % 1f;
            float x = Toon.Hash(i, 8) * w;
            float r = 6f + 14f * phase;
            DrawArc(new Vector2(x, -2f), r, Mathf.Pi, Mathf.Tau, 14, Palette.Ink with { A = 1f - phase }, 3f, true);
        }
    }
}
