using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Turquoise water of the beach theme (spec 018): same rules as a toxic pit, drawn in front of the actors.</summary>
public partial class SeaNode : Node2D
{
    public static readonly Color Surface = new("4cc9d8");
    public static readonly Color Deep = new("125a86");
    public static readonly Color Foam = new("f2fffb");

    private ToxicPitDef _def;
    private float _time;

    public static SeaNode Create(ToxicPitDef def) => new() { _def = def, Name = "Sea", ZIndex = 6, Position = new Vector2(def.Rect.X, def.Rect.Y) };

    public override void _Process(double delta)
    {
        _time += (float)delta;
        OnScreen.RedrawIfVisible(this, new Rect2(0f, -20f, _def.Rect.Width, _def.Rect.Height + 20f));
    }

    public override void _Draw()
    {
        float w = _def.Rect.Width, h = _def.Rect.Height;
        const int n = 48;
        Span<Vector2> body = stackalloc Vector2[n + 3];
        Span<Color> cols = stackalloc Color[n + 3];
        for (int i = 0; i <= n; i++)
        {
            float x = w * i / n;
            body[i] = new Vector2(x, 6f * MathF.Sin(x * 0.014f + _time * 1.7f) + 3f * MathF.Sin(x * 0.041f - _time * 1.2f));
            cols[i] = Surface with { A = 0.86f };
        }

        body[n + 1] = new Vector2(w, h);
        body[n + 2] = new Vector2(0f, h);
        cols[n + 1] = cols[n + 2] = Deep with { A = 0.97f };
        this.SpanPolygon(body, cols);

        // Light ripples and small fish.
        for (int i = 0; i < w / 110f; i++)
        {
            float x = (Toon.Hash(i, 1) * w + _time * (10f + 14f * Toon.Hash(i, 2))) % (w - 90f);
            float y = 26f + Toon.Hash(i, 3) * 130f;
            DrawLine(new Vector2(x, y), new Vector2(x + 34f + 50f * Toon.Hash(i, 4), y), Foam with { A = 0.16f + 0.14f * MathF.Sin(_time * 2f + i) }, 3f, true);
        }

        for (int i = 0; i < w / 400f; i++)
        {
            float speed = 45f + 30f * Toon.Hash(i, 11);
            float x = 40f + (Toon.Hash(i, 12) * w + _time * speed) % (w - 80f);
            var p = new Vector2(x, 90f + 70f * Toon.Hash(i, 13) + 6f * MathF.Sin(_time * 3f + i));
            var col = i % 2 == 0 ? Palette.SparkHot : Palette.Gold;
            Toon.Poly(this, [p + new Vector2(-12f, 0f), p + new Vector2(-24f, -8f), p + new Vector2(-24f, 8f)], col, 2f);
            Toon.Ellipse(this, p, new Vector2(15f, 9f), col, 2f);
            DrawCircle(p + new Vector2(7f, -2f), 2f, Palette.Ink);
        }

        var line = body[..(n + 1)];
        this.SpanPolyline(line, Foam, 8f, true);
        for (int i = 0; i < line.Length; i++) line[i] += new Vector2(0f, -4f);
        this.SpanPolyline(line, Palette.Ink with { A = 0.6f }, 2.4f, true);
    }
}
