using Godot;

namespace EddyBoomOver.Game.Render;

/// <summary>Lumpy one-tooth monster, facing right with the feet at (0,0): grenadiers and the "Monstre" potion.</summary>
public static class MonsterArt
{
    /// <param name="step">Walk phase in radians.</param>
    /// <param name="mouth">0 = grumpy, 1 = roaring.</param>
    /// <param name="handL">Back hand, local.</param>
    /// <param name="handR">Front hand, local.</param>
    public static void Draw(CanvasItem c, Color body, float time, float step, float mouth, Vector2 look, Vector2 handL, Vector2 handR, bool dazed = false)
    {
        var dark = body.Darkened(0.28f);
        float breathe = 1.5f * MathF.Sin(time * 3.5f);

        for (int leg = -1; leg <= 1; leg += 2)
        {
            float swing = MathF.Sin(step + (leg > 0 ? 0f : MathF.PI)) * 12f;
            float lift = MathF.Max(0f, MathF.Cos(step + (leg > 0 ? 0f : MathF.PI))) * (step == 0f ? 0f : 8f);
            var foot = new Vector2(leg * 15f + swing, -5f - lift);
            Toon.Stroke(c, new Vector2(leg * 14f, -24f), foot, 13f, dark, 2.4f);
            Toon.Ellipse(c, foot + new Vector2(6f, 0f), new Vector2(15f, 6.5f), Palette.InkSoft, 2.2f);
        }

        Toon.Stroke(c, new Vector2(-30f, -56f), handL, 11f, dark, 2.4f);
        Toon.Circle(c, handL, 9f, dark, 2.4f);

        // Pear-shaped lumpy body.
        Span<Vector2> blob = stackalloc Vector2[30];
        Span<Vector2> shade = stackalloc Vector2[30];
        for (int i = 0; i < blob.Length; i++)
        {
            float a = Mathf.Tau * i / blob.Length;
            float s = MathF.Sin(a);
            float rx = 37f + 7f * s + 2.2f * MathF.Sin(a * 5f + 1f);
            float ry = 45f + 1.8f * MathF.Sin(a * 4f) + (s < 0f ? breathe : 0f);
            blob[i] = new Vector2(MathF.Cos(a) * rx, -57f + s * ry);
            shade[i] = new Vector2(-6f + MathF.Cos(a) * rx * 0.84f, -52f + s * ry * 0.84f);
        }

        // Bristles.
        for (int i = 0; i < 6; i++)
        {
            float x = -20f + i * 7f;
            c.DrawLine(new Vector2(x, -98f), new Vector2(x - 5f + i * 2f, -112f - 4f * (i % 2)), Palette.Ink, 2.2f, true);
        }

        c.SpanColoredPolygon(blob, dark);
        for (int i = 0; i < shade.Length; i++) shade[i] += new Vector2(10f, -7f);
        c.SpanColoredPolygon(shade, body);
        Toon.Closed(c, blob, Palette.Ink, 3f);
        ReadOnlySpan<Vector2> warts = [new(-22f, -44f), new(-14f, -28f), new(-28f, -64f), new(18f, -24f)];
        foreach (var w in warts)
        {
            c.DrawCircle(w, 4.2f, dark);
            c.DrawArc(w, 4.2f, 0f, Mathf.Tau, 10, Palette.Ink with { A = 0.6f }, 1.4f, true);
        }

        // Mouth with an underbite.
        var m = new Vector2(12f, -46f);
        float open = 5f + 15f * mouth;
        Span<Vector2> lips = stackalloc Vector2[16];
        Toon.EllipsePoints(lips, m, new Vector2(24f, open));
        Toon.Poly(c, lips, Palette.Mouth, 2.6f);
        if (mouth > 0.4f) c.DrawCircle(m + new Vector2(2f, open * 0.45f), open * 0.42f, Palette.Pink);
        Toon.Poly(c, [m + new Vector2(-15f, open * 0.6f), m + new Vector2(-10f, -open * 0.5f - 4f), m + new Vector2(-4f, open * 0.8f)], Palette.White, 2f);
        Toon.Poly(c, [m + new Vector2(10f, open * 0.75f), m + new Vector2(14f, -open * 0.3f - 2f), m + new Vector2(19f, open * 0.4f)], Palette.White, 2f);

        // One big eye, one small.
        var big = new Vector2(18f, -80f);
        var small = new Vector2(-6f, -79f);
        if (dazed)
        {
            Toon.Circle(c, big, 14f, Palette.CatEye, 2.6f);
            Toon.Circle(c, small, 9.5f, Palette.CatEye, 2.4f);
            Toon.DeadEye(c, big, 6f);
            Toon.DeadEye(c, small, 4.5f);
        }
        else
        {
            Toon.Eye(c, small, 9.5f, look, Palette.CatEye, 0.36f);
            Toon.Eye(c, big, 14f, look, Palette.CatEye, 0.36f);
            c.DrawLine(big + new Vector2(-15f, -9f), big + new Vector2(12f, -16f + 6f * (1f - mouth)), Palette.Ink, 4f, true);
        }

        Toon.Stroke(c, new Vector2(28f, -52f), handR, 11f, body, 2.4f);
        Toon.Circle(c, handR, 9.5f, body, 2.4f);
    }

    /// <summary>Pineapple grenade centred on (0,0) in the current transform.</summary>
    public static void Grenade(CanvasItem c, Vector2 at, float scale, float blink)
    {
        var fill = new Color("6d7a35").Lerp(Palette.TntRed, blink);
        Toon.Rect(c, new Rect2(at + new Vector2(-5f, -21f) * scale, new Vector2(10f, 8f) * scale), Palette.Metal, 2f);
        c.DrawArc(at + new Vector2(10f, -17f) * scale, 5f * scale, 0f, Mathf.Tau, 12, Palette.Ink, 3f, true);
        Toon.Ellipse(c, at, new Vector2(13f, 15.5f) * scale, fill, 2.6f);
        for (int i = -1; i <= 1; i++)
        {
            c.DrawLine(at + new Vector2(i * 6f, -11f) * scale, at + new Vector2(i * 6f, 11f) * scale, Palette.Ink with { A = 0.55f }, 1.6f, true);
            c.DrawLine(at + new Vector2(-10f, i * 6.5f) * scale, at + new Vector2(10f, i * 6.5f) * scale, Palette.Ink with { A = 0.55f }, 1.6f, true);
        }

        Toon.Glint(c, at + new Vector2(-6f, -8f) * scale, at + new Vector2(-3f, -11f) * scale, 2.4f, 0.7f);
    }
}
