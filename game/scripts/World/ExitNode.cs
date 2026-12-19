using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Cave mouth + wooden "EXIT ->" sign.</summary>
public partial class ExitNode : Node2D
{
    public static ExitNode Create(Vector2 feet) => new() { Position = feet, Name = "Exit", ZIndex = 0 };

    public override void _Draw()
    {
        // Cave.
        var cave = new List<Vector2>();
        for (int i = 0; i <= 16; i++)
        {
            float a = Mathf.Pi + Mathf.Pi * i / 16f;
            cave.Add(new Vector2(110f + Mathf.Cos(a) * 120f, Mathf.Sin(a) * 170f));
        }

        Toon.Poly(this, cave.ToArray(), new Color("1d1a22"), 7f);
        Toon.Poly(this, cave.Select(p => new Vector2(110f, 0f) + (p - new Vector2(110f, 0f)) * 0.7f).ToArray(), new Color("0d0b10"), 0f);

        // Sign.
        Toon.Stroke(this, new Vector2(-60f, 0f), new Vector2(-60f, -150f), 10f, Palette.WoodDark, 4f);
        Toon.Poly(this, [new(-130f, -190f), new(20f, -190f), new(50f, -160f), new(20f, -130f), new(-130f, -130f)], Palette.Wood, 5f);
        Toon.Text(this, new Vector2(-60f, -148f), "EXIT", 34, Palette.White, 8, HorizontalAlignment.Center, 180f);
    }
}
