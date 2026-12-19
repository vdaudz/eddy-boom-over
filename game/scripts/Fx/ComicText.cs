using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.Fx;

/// <summary>Floating onomatopoeia: "WHACK !", "SNIP !", "BONK !"...</summary>
public partial class ComicText : Node2D
{
    private float _t;
    private string _text = "";
    private Color _color;
    private int _size;
    private float _life;

    public static ComicText Create(Vector2 at, string text, Color color, int size = 44, float life = 0.9f)
        => new() { Position = at, _text = text, _color = color, _size = size, _life = life, ZIndex = 9, Name = "ComicText" };

    public override void _Process(double delta)
    {
        _t += (float)delta;
        Position += new Vector2(0f, -60f * (float)delta);
        if (_t > _life) QueueFree();
        QueueRedraw();
    }

    public override void _Draw()
    {
        float pop = _t < 0.12f ? 0.6f + 0.6f * (_t / 0.12f) : 1.2f - 0.2f * MathF.Min(1f, (_t - 0.12f) * 5f);
        float a = 1f - Mathf.Clamp((_t - _life * 0.6f) / (_life * 0.4f), 0f, 1f);
        DrawSetTransform(Vector2.Zero, -0.08f, new Vector2(pop, pop));
        Toon.Text(this, Vector2.Zero, _text, _size, _color with { A = a }, 10, HorizontalAlignment.Center, 700f);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
