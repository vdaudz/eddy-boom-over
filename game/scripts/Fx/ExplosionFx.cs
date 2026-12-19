using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.Fx;

/// <summary>Cartoon "BOUM !" burst with smoke puffs.</summary>
public partial class ExplosionFx : Node2D
{
    private const float Life = 0.7f;
    private float _t;
    private float _radius;
    private string _word = "BOUM !";

    public static ExplosionFx Create(Vector2 center, float radius, string word)
        => new() { Position = center, _radius = radius, _word = word, ZIndex = 8, Name = "Explosion" };

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (_t > Life) QueueFree();
        QueueRedraw();
    }

    public override void _Draw()
    {
        float k = Mathf.Clamp(_t / 0.18f, 0f, 1f);
        float fade = 1f - Mathf.Clamp((_t - 0.25f) / (Life - 0.25f), 0f, 1f);
        float r = _radius * (0.4f + 0.6f * k);
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6f + 0.4f;
            float d = r * (0.6f + 0.6f * _t);
            Toon.Circle(this, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, r * 0.35f * (0.6f + _t), Palette.Smoke with { A = 0.7f * fade }, 0f);
        }

        Toon.Poly(this, Toon.Star(Vector2.Zero, r, r * 0.6f, 11, _t), Palette.Explosion with { A = fade }, 6f * fade);
        Toon.Poly(this, Toon.Star(Vector2.Zero, r * 0.62f, r * 0.38f, 9, -_t * 2f), Palette.ExplosionCore with { A = fade }, 0f);
        float s = 1f + 0.3f * MathF.Sin(MathF.Min(_t * 12f, MathF.PI));
        DrawSetTransform(Vector2.Zero, -0.12f, new Vector2(s, s));
        Toon.Text(this, new Vector2(0f, 18f), _word, 64, Palette.TntRed with { A = fade }, 14, HorizontalAlignment.Center, 600f);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
