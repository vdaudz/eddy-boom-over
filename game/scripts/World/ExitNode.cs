using EddyBoomOver.Game.Render;
using Godot;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;

namespace EddyBoomOver.Game.World;

/// <summary>Stone-arched cave mouth with mossy overhang + weathered wooden "EXIT ->" sign (spec 008).</summary>
public partial class ExitNode : Node2D, IBakedArt
{
    private bool _mossy = true;

    public static ExitNode Create(Vector2 feet, bool mossy) => new() { _mossy = mossy, Position = feet, Name = "Exit", ZIndex = 0 };

    /// <summary>PF-13: stone arch, moss drapes and the EXIT sign, with a wide margin.</summary>
    public void CollectArtRects(List<Aabb> into) => into.Add(new Aabb(Position.X - 280f, Position.Y - 420f, 600f, 500f));

    public override void _Draw()
    {
        var center = new Vector2(110f, 0f);
        // Stone arch blocks ringing the cave mouth.
        const int archStones = 9;
        for (int i = 0; i < archStones; i++)
        {
            float a = Mathf.Pi + Mathf.Pi * (i + 0.5f) / archStones;
            var pos = center + new Vector2(Mathf.Cos(a) * 126f, Mathf.Sin(a) * 176f);
            var col = _mossy ? (i % 2 == 0 ? Palette.StoneWarm : Palette.StoneCool) : (i % 2 == 0 ? PlatformNode.SandLight : PlatformNode.SandMid);
            Toon.ShadedEllipse(this, pos, new Vector2(28f, 22f), col, 4f, a + Mathf.Pi * 0.5f, shade: 0.28f);
        }

        // Cave darkness depth gradient.
        var cave = new List<Vector2>();
        for (int i = 0; i <= 16; i++)
        {
            float a = Mathf.Pi + Mathf.Pi * i / 16f;
            cave.Add(new Vector2(110f + Mathf.Cos(a) * 116f, Mathf.Sin(a) * 164f));
        }

        Toon.Poly(this, cave.ToArray(), new Color("1d1a22"), 6f);
        Toon.Poly(this, cave.Select(p => center + (p - center) * 0.72f).ToArray(), new Color("0d0b10"), 0f);
        Toon.Poly(this, cave.Select(p => center + (p - center) * 0.45f).ToArray(), new Color("050408"), 0f);

        // Hanging moss drapes at the top of the cave arch.
        if (_mossy) Toon.MossClump(this, center + new Vector2(-36f, -184f), 64f, 22f, Palette.MossLush, Palette.MossDeep, Palette.MossHighlight, 2.5f);
        if (_mossy) Toon.MossClump(this, center + new Vector2(32f, -182f), 58f, 20f, Palette.MossLush, Palette.MossDeep, Palette.MossHighlight, 2.5f);

        // Weathered wooden EXIT arrow sign with grain and nails.
        Toon.Stroke(this, new Vector2(-60f, 0f), new Vector2(-60f, -150f), 11f, Palette.WoodDark, 4f);
        DrawLine(new Vector2(-62f, -6f), new Vector2(-62f, -146f), Palette.Wood, 3f, true);

        Vector2[] board = [new(-132f, -192f), new(22f, -192f), new(54f, -160f), new(22f, -128f), new(-132f, -128f)];
        this.SpanColoredPolygon(board, Palette.Wood);
        this.SpanColoredPolygon([new(-130f, -190f), new(20f, -190f), new(30f, -180f), new(-130f, -180f)], Palette.Wood.Lightened(0.24f));
        this.SpanColoredPolygon([new(-130f, -142f), new(32f, -142f), new(20f, -130f), new(-130f, -130f)], Palette.WoodDark with { A = 0.75f });
        Toon.Closed(this, board, Palette.Ink, 5f);
        DrawCircle(new Vector2(-118f, -176f), 2.8f, Palette.Metal);
        DrawCircle(new Vector2(-118f, -144f), 2.8f, Palette.Metal);
        DrawCircle(new Vector2(-58f, -176f), 2.8f, Palette.Metal);
        DrawCircle(new Vector2(-58f, -144f), 2.8f, Palette.Metal);
        Toon.Text(this, new Vector2(-56f, -148f), "EXIT", 34, Palette.White, 8, HorizontalAlignment.Center, 180f);
    }
}
