using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

public partial class TntNode : Node2D
{
    private float _time;

    public TntCrate Model { get; private set; } = null!;
    public int Id { get; private set; }
    public bool Blasted { get; set; }

    public static TntNode Create(int id, NVec feet) => new()
    {
        Id = id,
        Model = new TntCrate(feet),
        Position = new Vector2(feet.X, feet.Y),
        Name = $"Tnt{id}",
        ZIndex = 3,
    };

    public void Tick(float dt)
    {
        _time += dt;
        Model.Update(dt);
        if (Model.State == TntState.Exploded) Visible = false;
        if (Model.State == TntState.Primed) QueueRedraw();
    }

    public override void _Draw()
    {
        float s = TntCrate.Size.X;
        bool primed = Model.State == TntState.Primed;
        var shake = primed ? new Vector2(MathF.Sin(_time * 70f) * 3f, 0f) : Vector2.Zero;
        float blink = primed && MathF.Sin(_time * 40f) > 0f ? 1f : 0f;
        var o = new Vector2(-s / 2f, -s) + shake;
        var fill = Palette.Crate.Lerp(Palette.White, 0.4f * blink);
        Toon.Rect(this, new Rect2(o, new Vector2(s, s)), fill, 5f);
        DrawRect(new Rect2(o + new Vector2(6f, 6f), new Vector2(s - 12f, s - 12f)), Palette.CrateDark, false, 4f);
        DrawLine(o + new Vector2(8f, 8f), o + new Vector2(s - 8f, s - 8f), Palette.CrateDark, 5f, true);
        Toon.Rect(this, new Rect2(o + new Vector2(8f, s * 0.32f), new Vector2(s - 16f, s * 0.36f)), Palette.TntRed, 3f);
        Toon.Text(this, o + new Vector2(s / 2f, s * 0.62f), "TNT", 24, Palette.White, 6, HorizontalAlignment.Center, s);
        if (primed)
        {
            var tip = o + new Vector2(s * 0.7f, -16f);
            Toon.Polyline(this, [o + new Vector2(s * 0.6f, 0f), tip], 4f, Palette.Fuse, 2.5f);
            Toon.Poly(this, Toon.Star(tip, 14f, 6f, 6, _time * 12f), Palette.SparkHot, 2.5f);
        }
    }
}
