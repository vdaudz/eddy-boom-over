using EddyBoomOver.Core.Fx;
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
            var fill = leg > 0 ? body.Darkened(0.12f) : dark;
            Paint.Limb(c, new Vector2(leg * 14f, -26f), new Vector2(leg * 15.5f + swing * 0.6f + 3f, -15f - lift * 0.6f), foot, 15f, 12f, fill, CharacterMaterial.Leather, 2.4f);
            Paint.Smooth(c, [foot + new Vector2(-8f, 1f), foot + new Vector2(-4f, -6f), foot + new Vector2(8f, -7f), foot + new Vector2(20f, -2f), foot + new Vector2(20f, 4.4f), foot + new Vector2(4f, 6f)],
                Palette.InkSoft.Lightened(0.14f), CharacterMaterial.Leather, 2.2f, 0f, 0.4f);
        }

        Arm(c, new Vector2(-30f, -56f), handL, dark, -1f);

        // Pear-shaped lumpy body.
        Span<Vector2> blob = stackalloc Vector2[30];
        for (int i = 0; i < blob.Length; i++)
        {
            float a = Mathf.Tau * i / blob.Length;
            float s = MathF.Sin(a);
            float rx = 37f + 7f * s + 2.2f * MathF.Sin(a * 5f + 1f);
            float ry = 45f + 1.8f * MathF.Sin(a * 4f) + (s < 0f ? breathe : 0f);
            blob[i] = new Vector2(MathF.Cos(a) * rx, -57f + s * ry);
        }

        // Bristles: tapered tufts swaying with the breath.
        for (int i = 0; i < 6; i++)
        {
            float x = -20f + i * 7f, bend = MathF.Sin(time * 3.5f + i * 0.7f) * 1.4f;
            var tip = new Vector2(x - 6f + i * 2.4f + bend, -108f - 4f * (i % 2));
            Paint.Limb(c, [new(x, -96f), new((x + tip.X) * 0.5f + 0.6f, -102.5f), tip], 3.6f, 1.2f, Palette.InkSoft, CharacterMaterial.Fur, 0.6f);
        }

        Paint.Poly(c, blob, body, CharacterMaterial.Leather, 3f, 0.4f, 0.38f, 64f, new Vector2(0f, -57f));
        // Paler belly and folds.
        c.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[20], new Vector2(7f, -27f), new Vector2(23f, 10f)), body.Lightened(0.24f) with { A = 0.45f });
        Paint.Hatch(c, [new(-36f, -40f), new(-29f, -37f), new(-37f, -34f), new(-30f, -31.5f), new(33f, -30f), new(27f, -27f), new(-31f, -74f), new(-25f, -71f)], dark.Darkened(0.35f), 1.8f);

        ReadOnlySpan<Vector2> warts = [new(-22f, -46f), new(-15f, -29f), new(-28f, -62f), new(20f, -24f), new(-19f, -90f), new(34f, -66f)];
        ReadOnlySpan<float> sizes = [4.4f, 3.2f, 3f, 3.8f, 2.6f, 3f];
        Paint.Discs(c, warts, sizes, 1.1f, Palette.Ink with { A = 0.6f });
        Paint.Discs(c, warts, sizes, 0f, dark);
        Span<Vector2> lit = stackalloc Vector2[6];
        for (int i = 0; i < lit.Length; i++) lit[i] = warts[i] + new Vector2(-0.8f, -1f);
        Paint.Discs(c, lit, sizes, -1.6f, body.Lightened(0.3f));

        // Mouth with an underbite.
        var m = new Vector2(12f, -46f);
        float open = 5f + 15f * mouth;
        Paint.Blob(c, m, new Vector2(24f, open), Palette.Mouth, CharacterMaterial.Slick, 2.6f, 0f, 0.4f);
        float tongue = Mathf.Clamp((mouth - 0.25f) * 3f, 0f, 1f);
        if (tongue > 0.02f) c.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[14], m + new Vector2(2f, open * 0.5f), new Vector2(open * 0.62f, open * 0.36f) * tongue), Palette.Pink);
        Paint.Poly(c, [m + new Vector2(-15f, open * 0.6f), m + new Vector2(-13.4f, -open * 0.1f - 1f), m + new Vector2(-10f, -open * 0.5f - 4f), m + new Vector2(-6.6f, 0f), m + new Vector2(-4f, open * 0.8f)], new Color("f6ecd0"), CharacterMaterial.Horn, 2f, Mathf.Pi / 2f, 0.16f);
        Paint.Poly(c, [m + new Vector2(10f, open * 0.75f), m + new Vector2(14f, -open * 0.3f - 2f), m + new Vector2(19f, open * 0.4f)], new Color("f6ecd0"), CharacterMaterial.Horn, 2f, Mathf.Pi / 2f, 0.16f);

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
            float cycle = (time * 0.27f) % 1f;
            float eyelid = cycle < 0.95f || mouth > 0.6f ? 1f : MathF.Abs(cycle - 0.975f) / 0.025f;
            Eye(c, small, 9.5f, look, eyelid, body);
            Eye(c, big, 14f, look, eyelid, body);
            Paint.Limb(c, [big + new Vector2(-15f, -9f), big + new Vector2(-1f, -14f + 3f * (1f - mouth)), big + new Vector2(13f, -16f + 6f * (1f - mouth))], 5.4f, 3.4f, Palette.InkSoft, CharacterMaterial.Fur, 0.8f);
        }

        Arm(c, new Vector2(28f, -52f), handR, body, 1f);
    }

    private static void Arm(CanvasItem c, Vector2 shoulder, Vector2 hand, Color fill, float bend)
    {
        var elbow = Paint.Elbow(shoulder, hand, 17f, -bend);
        Paint.Limb(c, shoulder, elbow, hand, 12.5f, 10f, fill, CharacterMaterial.Leather, 2.4f);
        // Mitten with two stubby fingers and a thumb line.
        var d = (hand - elbow).Normalized();
        var n = d.Orthogonal();
        Paint.Blob(c, hand, new Vector2(10f, 9f), fill, CharacterMaterial.Leather, 2.4f, d.Angle(), 0.36f);
        Paint.Hatch(c, [hand + d * 9f + n * 2.4f, hand + d * 4f + n * 2f, hand + d * 9f - n * 2.4f, hand + d * 4f - n * 2f], Palette.Ink with { A = 0.8f }, 1.6f);
    }

    private static void Eye(CanvasItem c, Vector2 at, float r, Vector2 look, float open, Color lid)
    {
        Paint.Oval(c, at, new Vector2(r, r), open < 0.15f ? lid.Darkened(0.12f) : Palette.CatEye, 2.5f);
        if (open < 0.15f)
        {
            c.DrawLine(at + new Vector2(-r * 0.8f, 1f), at + new Vector2(r * 0.8f, 1f), Palette.Ink, 2.4f, true);
            return;
        }

        var pupil = at + look.LimitLength(1f) * r * 0.42f;
        c.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[14], pupil, new Vector2(r * 0.36f, r * 0.36f * open)), Palette.Ink);
        c.DrawCircle(pupil + new Vector2(-r * 0.12f, -r * 0.14f * open), r * 0.13f, Palette.White);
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
