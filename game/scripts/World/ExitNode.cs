using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;

namespace EddyBoomOver.Game.World;

/// <summary>Stone-arched cave mouth with mossy overhang (or obsidian + embers in Hell) + wooden "EXIT ->" sign.</summary>
public partial class ExitNode : Node2D, IBakedArt
{
    private LevelTheme _theme = LevelTheme.Swamp;

    public static ExitNode Create(Vector2 feet, LevelTheme theme = LevelTheme.Swamp) =>
        new() { Position = feet, _theme = theme, Name = "Exit", ZIndex = 0 };

    /// <summary>PF-13: stone arch, moss drapes and the EXIT sign, with a wide margin.</summary>
    public void CollectArtRects(List<Aabb> into) => into.Add(new Aabb(Position.X - 280f, Position.Y - 420f, 600f, 500f));

    public override void _Draw()
    {
        bool hell = _theme == LevelTheme.Hell, beach = _theme == LevelTheme.Beach;
        var center = new Vector2(110f, 0f);
        const int archStones = 9;
        for (int i = 0; i < archStones; i++)
        {
            float a = Mathf.Pi + Mathf.Pi * (i + 0.5f) / archStones;
            var pos = center + new Vector2(Mathf.Cos(a) * 126f, Mathf.Sin(a) * 176f);
            var col = hell
                ? (i % 2 == 0 ? Palette.HellRock : Palette.HellRockDark)
                : beach ? (i % 2 == 0 ? PlatformNode.SandLight : PlatformNode.SandMid)
                : (i % 2 == 0 ? Palette.StoneWarm : Palette.StoneCool);
            Toon.ShadedEllipse(this, pos, new Vector2(28f, 22f), col, 4f, a + Mathf.Pi * 0.5f, shade: 0.28f);
        }

        var cave = new List<Vector2>();
        for (int i = 0; i <= 16; i++)
        {
            float a = Mathf.Pi + Mathf.Pi * i / 16f;
            cave.Add(new Vector2(110f + Mathf.Cos(a) * 116f, Mathf.Sin(a) * 164f));
        }

        Toon.Poly(this, cave.ToArray(), hell ? new Color("2e1010") : new Color("1d1a22"), 6f);
        Toon.Poly(this, cave.Select(p => center + (p - center) * 0.72f).ToArray(), hell ? new Color("5c140e") : new Color("0d0b10"), 0f);
        Toon.Poly(this, cave.Select(p => center + (p - center) * 0.45f).ToArray(), hell ? Palette.LavaSurface with { A = 0.55f } : new Color("050408"), 0f);

        if (hell)
        {
            Toon.Poly(this, [center + new Vector2(-80f, -150f), center + new Vector2(-118f, -230f), center + new Vector2(-42f, -172f)], Palette.LavaMid, 3f);
            Toon.Poly(this, [center + new Vector2(80f, -150f), center + new Vector2(118f, -230f), center + new Vector2(42f, -172f)], Palette.LavaMid, 3f);
        }
        else if (!beach)
        {
            Toon.MossClump(this, center + new Vector2(-36f, -184f), 64f, 22f, Palette.MossLush, Palette.MossDeep, Palette.MossHighlight, 2.5f);
            Toon.MossClump(this, center + new Vector2(32f, -182f), 58f, 20f, Palette.MossLush, Palette.MossDeep, Palette.MossHighlight, 2.5f);
        }

        var woodFill = hell ? Palette.HellRock : Palette.Wood;
        var woodDark = hell ? Palette.HellRockDark : Palette.WoodDark;
        Toon.Stroke(this, new Vector2(-60f, 0f), new Vector2(-60f, -150f), 11f, woodDark, 4f);
        DrawLine(new Vector2(-62f, -6f), new Vector2(-62f, -146f), woodFill, 3f, true);

        Vector2[] board = [new(-132f, -192f), new(22f, -192f), new(54f, -160f), new(22f, -128f), new(-132f, -128f)];
        this.SpanColoredPolygon(board, woodFill);
        this.SpanColoredPolygon([new(-130f, -190f), new(20f, -190f), new(30f, -180f), new(-130f, -180f)], woodFill.Lightened(0.24f));
        this.SpanColoredPolygon([new(-130f, -142f), new(32f, -142f), new(20f, -130f), new(-130f, -130f)], woodDark with { A = 0.75f });
        Toon.Closed(this, board, Palette.Ink, 5f);
        DrawCircle(new Vector2(-118f, -176f), 2.8f, Palette.Metal);
        DrawCircle(new Vector2(-118f, -144f), 2.8f, Palette.Metal);
        DrawCircle(new Vector2(-58f, -176f), 2.8f, Palette.Metal);
        DrawCircle(new Vector2(-58f, -144f), 2.8f, Palette.Metal);
        Toon.Text(this, new Vector2(-56f, -148f), "EXIT", 34, hell ? Palette.LavaCore : Palette.White, 8, HorizontalAlignment.Center, 180f);
    }
}
