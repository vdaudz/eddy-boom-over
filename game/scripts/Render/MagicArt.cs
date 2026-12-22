using EddyBoomOver.Core.Magic;
using Godot;

namespace EddyBoomOver.Game.Render;

/// <summary>Erlenmeyer flask and star wand (spec 012), shared by the pickup, the hero's hand and the HUD.</summary>
public static class MagicArt
{
    public static readonly Color PotionGreen = new("67d63f");
    public static readonly Color Magenta = new("e255c9");

    public static void Draw(CanvasItem c, MagicItemKind kind, Vector2 at, float s)
    {
        if (kind == MagicItemKind.Potion) Flask(c, at, s);
        else Wand(c, at, s);
    }

    private static void Flask(CanvasItem c, Vector2 o, float s)
    {
        ReadOnlySpan<Vector2> glass =
        [
            o + new Vector2(-6f, -26f) * s, o + new Vector2(6f, -26f) * s, o + new Vector2(6f, -8f) * s, o + new Vector2(23f, 21f) * s,
            o + new Vector2(19f, 27f) * s, o + new Vector2(-19f, 27f) * s, o + new Vector2(-23f, 21f) * s, o + new Vector2(-6f, -8f) * s,
        ];
        c.SpanColoredPolygon(glass, new Color("dff5ff") with { A = 0.85f });
        ReadOnlySpan<Vector2> liquid =
        [
            o + new Vector2(-12f, 3f) * s, o + new Vector2(12f, 3f) * s, o + new Vector2(22f, 21f) * s,
            o + new Vector2(18f, 26f) * s, o + new Vector2(-18f, 26f) * s, o + new Vector2(-22f, 21f) * s,
        ];
        c.SpanColoredPolygon(liquid, PotionGreen);
        Toon.Ellipse(c, o + new Vector2(0f, 3f) * s, new Vector2(12f, 3f) * s, PotionGreen.Lightened(0.4f), 0f);
        c.DrawCircle(o + new Vector2(-7f, 15f) * s, 3.6f * s, PotionGreen.Lightened(0.45f));
        c.DrawCircle(o + new Vector2(6f, 19f) * s, 2.6f * s, PotionGreen.Lightened(0.45f));
        c.DrawCircle(o + new Vector2(3f, 10f) * s, 2f * s, PotionGreen.Lightened(0.45f));
        Toon.Closed(c, glass, Palette.Ink, 2.8f * s);
        Toon.Rect(c, new Rect2(o + new Vector2(-8.5f, -28f) * s, new Vector2(17f, 5f) * s), new Color("dff5ff"), 2.2f * s);
        Toon.Rect(c, new Rect2(o + new Vector2(-5f, -36f) * s, new Vector2(10f, 9f) * s), Palette.Leather, 2.2f * s);
        for (int i = 0; i < 3; i++)
            c.DrawLine(o + new Vector2(9f + i * 4f, 4f + i * 6.5f) * s, o + new Vector2(4f + i * 4f, 4f + i * 6.5f) * s, Palette.Ink with { A = 0.6f }, 1.4f * s);
        Toon.Glint(c, o + new Vector2(-3f, -18f) * s, o + new Vector2(-3f, -10f) * s, 2.4f * s, 0.9f);
    }

    private static void Wand(CanvasItem c, Vector2 o, float s)
    {
        Toon.Stroke(c, o + new Vector2(-19f, 27f) * s, o + new Vector2(7f, -8f) * s, 6f * s, Palette.WoodDark, 2.4f * s);
        Toon.Stroke(c, o + new Vector2(-19f, 27f) * s, o + new Vector2(-15f, 21.5f) * s, 6.5f * s, Palette.Gold, 2.2f * s);
        Toon.Poly(c, Toon.Star(stackalloc Vector2[10], o + new Vector2(12f, -14f) * s, 20f * s, 9f * s, 0.2f), Palette.White, 2.8f * s);
        Toon.Poly(c, Toon.Star(stackalloc Vector2[10], o + new Vector2(12f, -14f) * s, 11f * s, 5f * s, 0.2f), Palette.Gold, 0f);
    }
}
