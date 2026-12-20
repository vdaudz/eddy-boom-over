using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.Fx;

/// <summary>Floating onomatopoeia: "WHACK !", "SNIP !", "BONK !"... Pops in elastically with a drop shadow.</summary>
public partial class ComicText : Node2D
{
    private float _t;
    private string _text = "";
    private Color _color;
    private int _size;
    private float _life;
    private float _tilt;

    public static ComicText Create(Vector2 at, string text, Color color, int size = 44, float life = 0.9f)
        => new()
        {
            Position = at, _text = text, _color = color, _size = size, _life = life, ZIndex = 2, Name = "ComicText",
            PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off,
            _tilt = -0.14f + 0.2f * Toon.Hash((int)at.X, text.Length),
        };

    public override void _Process(double delta)
    {
        _t += (float)delta;
        Position += new Vector2(0f, -60f * MathF.Exp(-_t * 2f) * (float)delta);
        if (_t > _life) QueueFree();
        QueueRedraw();
    }

    public override void _Draw()
    {
        float pop = Toon.Pop(_t);
        float a = 1f - Mathf.Clamp((_t - _life * 0.65f) / (_life * 0.35f), 0f, 1f);
        float wobble = 0.05f * MathF.Sin(_t * 28f) * MathF.Exp(-_t * 6f);
        DrawSetTransform(Vector2.Zero, _tilt + wobble, new Vector2(pop, pop));
        float d = _size * 0.09f;
        Toon.Text(this, new Vector2(d, d * 1.3f), _text, _size, Palette.Ink with { A = a * 0.85f }, 10, HorizontalAlignment.Center, 700f);
        Toon.Text(this, Vector2.Zero, _text, _size, _color with { A = a }, 10, HorizontalAlignment.Center, 700f);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
