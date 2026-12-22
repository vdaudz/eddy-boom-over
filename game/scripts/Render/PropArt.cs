using Godot;

namespace EddyBoomOver.Game.Render;

/// <summary>Beach props drawn from their ground anchor (spec 018).</summary>
public static class PropArt
{
    public static readonly Color Leaf = new("3fa04b");
    public static readonly Color LeafDark = new("24703a");
    public static readonly Color Trunk = new("a9764a");
    public static readonly Color TrunkDark = new("7b4f30");

    /// <param name="flat">Silhouette colour for distant planes (no ink).</param>
    public static void Palm(CanvasItem c, Vector2 root, float height, float lean, int seed, Color? flat = null)
    {
        const int n = 13;
        Span<Vector2> spine = stackalloc Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            spine[i] = root + new Vector2(lean * t * t, -height * t);
        }

        float w = height * 0.085f;
        if (flat is { } f) Toon.TaperedFill(c, spine, w, w * 0.55f, f);
        else
        {
            Toon.TaperedStroke(c, spine, w, w * 0.55f, Trunk, Trunk.Lightened(0.2f), TrunkDark, 2.8f);
            for (int i = 1; i < n - 1; i++)
            {
                float hw = Mathf.Lerp(w, w * 0.55f, i / (float)(n - 1)) * 0.48f;
                c.DrawLine(spine[i] + new Vector2(-hw, -3f), spine[i] + new Vector2(hw, 4f), TrunkDark, 2.6f, true);
            }
        }

        var top = spine[^1];
        float len = height * 0.42f;
        ReadOnlySpan<float> angles = [-2.75f, -0.4f, -2.25f, -0.9f, -1.6f, 2.95f, 0.2f];
        for (int i = 0; i < angles.Length; i++)
            Frond(c, top, angles[i] + 0.16f * (Toon.Hash(seed, i) - 0.5f), len * (0.85f + 0.3f * Toon.Hash(seed, i + 20)), i, flat);
        if (flat is not null) return;
        Toon.Circle(c, top + new Vector2(-10f, 10f), 11f, TrunkDark, 2.4f);
        Toon.Circle(c, top + new Vector2(10f, 12f), 11f, Palette.Boots, 2.4f);
    }

    private static void Frond(CanvasItem c, Vector2 from, float angle, float len, int index, Color? flat)
    {
        const int n = 10;
        var dir = Vector2.FromAngle(angle);
        Span<Vector2> s = stackalloc Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            s[i] = from + dir * len * t + new Vector2(0f, len * 0.55f * t * t);
        }

        var fill = flat ?? (index % 2 == 0 ? Leaf : LeafDark.Lightened(0.08f));
        for (int pass = flat is null ? 0 : 1; pass < 2; pass++)
        {
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float leaf = len * 0.27f * MathF.Sin(MathF.PI * (0.15f + 0.8f * t));
                var along = (s[i + 1] - s[i]).Normalized();
                for (int side = -1; side <= 1; side += 2)
                {
                    var tip = s[i + 1] + (along * 0.75f + along.Orthogonal() * side + new Vector2(0f, 0.35f)).Normalized() * leaf;
                    if (pass == 0) Toon.Closed(c, [s[i], s[i + 1], tip], Palette.Ink, 4.6f);
                    else c.SpanColoredPolygon([s[i], s[i + 1], tip], side < 0 || flat is not null ? fill : fill.Darkened(0.16f));
                }
            }
        }

        c.SpanPolyline(s, flat ?? LeafDark, 3f, true);
    }

    public static void Bucket(CanvasItem c, Vector2 o)
    {
        c.DrawArc(o + new Vector2(0f, -40f), 24f, Mathf.Pi, Mathf.Tau, 16, Palette.Ink, 5f, true);
        c.DrawArc(o + new Vector2(0f, -40f), 24f, Mathf.Pi, Mathf.Tau, 16, new Color("5b8fd6"), 2.4f, true);
        Toon.Poly(c, [o + new Vector2(-26f, -42f), o + new Vector2(26f, -42f), o + new Vector2(20f, 0f), o + new Vector2(-20f, 0f)], Palette.TntRed, 2.8f);
        c.SpanColoredPolygon([o + new Vector2(8f, -40f), o + new Vector2(24f, -40f), o + new Vector2(18.5f, -2f), o + new Vector2(8f, -2f)], Palette.TntRed.Darkened(0.22f));
        Toon.Ellipse(c, o + new Vector2(0f, -42f), new Vector2(26f, 6f), Palette.TntRed.Darkened(0.35f), 2.6f);
        Toon.Glint(c, o + new Vector2(-17f, -32f), o + new Vector2(-14f, -12f), 3.4f, 0.6f);
    }

    public static void Shovel(CanvasItem c, Vector2 o)
    {
        Toon.Stroke(c, o + new Vector2(0f, -10f), o + new Vector2(16f, -62f), 5f, Palette.Leather, 2.2f);
        Toon.Stroke(c, o + new Vector2(8f, -65f), o + new Vector2(25f, -60f), 6f, Palette.Leather, 2.2f);
        Toon.Poly(c, [o + new Vector2(-9f, -24f), o + new Vector2(12f, -18f), o + new Vector2(4f, 2f), o + new Vector2(-10f, 2f)], Palette.Metal, 2.4f);
    }

    public static void Parasol(CanvasItem c, Vector2 o)
    {
        Toon.Stroke(c, o, o + new Vector2(20f, -210f), 7f, Palette.White, 2.6f);
        const int n = 6, seg = 6;
        var center = o + new Vector2(17f, -160f);
        var apex = center + new Vector2(5f, -70f);
        Vector2 Rim(int i) => center + new Vector2(-128f + 256f * i / n, 16f * (i / (float)n - 0.5f));
        Span<Vector2> gore = stackalloc Vector2[seg * 2 + 1];
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = Rim(i), p1 = Rim(i + 1);
            for (int k = 0; k < seg; k++)
            {
                float t = k / (float)seg;
                gore[k] = Meridian(apex, p0, t);
                gore[seg + 1 + k] = Meridian(apex, p1, 1f - t);
            }

            gore[0] = apex;
            gore[seg] = p0;
            Toon.Poly(c, gore, i % 2 == 0 ? Palette.TntRed : Palette.White, 2.6f);
        }

        Toon.Circle(c, center + new Vector2(5f, -70f), 6f, Palette.Gold, 2.4f);
        // Towel.
        Toon.Poly(c, [o + new Vector2(-120f, -3f), o + new Vector2(-28f, -3f), o + new Vector2(-20f, 5f), o + new Vector2(-132f, 5f)], new Color("5bb7d6"), 2.2f);
    }

    /// <summary>Rib of the canopy, bulging outwards from the apex to the rim.</summary>
    private static Vector2 Meridian(Vector2 apex, Vector2 rim, float t)
    {
        var ctrl = new Vector2(rim.X, apex.Y + 6f);
        return apex.Lerp(ctrl, t).Lerp(ctrl.Lerp(rim, t), t);
    }

    public static void SandCastle(CanvasItem c, Vector2 o)
    {
        var sand = new Color("e8c883");
        void Tower(float x, float w, float h)
        {
            Toon.Rect(c, new Rect2(o + new Vector2(x - w / 2f, -h), new Vector2(w, h)), sand, 2.6f);
            c.DrawRect(new Rect2(o + new Vector2(x + w * 0.2f, -h + 2f), new Vector2(w * 0.28f, h - 2f)), sand.Darkened(0.14f));
            for (int i = 0; i < 3; i++) Toon.Rect(c, new Rect2(o + new Vector2(x - w / 2f + i * w * 0.38f, -h - 9f), new Vector2(w * 0.24f, 10f)), sand, 2.2f);
        }

        Tower(-46f, 40f, 48f);
        Tower(46f, 40f, 48f);
        Tower(0f, 58f, 78f);
        Toon.Poly(c, [o + new Vector2(-10f, 0f), o + new Vector2(-10f, -20f), o + new Vector2(0f, -30f), o + new Vector2(10f, -20f), o + new Vector2(10f, 0f)], TrunkDark, 2.2f);
        Toon.Stroke(c, o + new Vector2(0f, -86f), o + new Vector2(0f, -122f), 3f, Palette.Leather, 1.8f);
        Toon.Poly(c, [o + new Vector2(1f, -122f), o + new Vector2(32f, -112f), o + new Vector2(1f, -102f)], Palette.Gold, 2.2f);
    }

    public static void Cactus(CanvasItem c, Vector2 o, int seed)
    {
        float h = 110f + 50f * Toon.Hash(seed, 1);
        var green = new Color("5a9a4a");
        foreach (var (side, y) in new[] { (-1f, 0.42f), (1f, 0.58f) })
        {
            var a = o + new Vector2(0f, -h * y);
            var b = a + new Vector2(side * 34f, 0f);
            Toon.Polyline(c, [a, b, b + new Vector2(0f, -h * 0.3f)], 17f, green, 2.8f);
        }

        Toon.Stroke(c, o + new Vector2(0f, 2f), o + new Vector2(0f, -h), 27f, green, 2.8f);
        for (int i = -1; i <= 1; i++) c.DrawLine(o + new Vector2(i * 7f, -4f), o + new Vector2(i * 7f, -h), green.Darkened(0.28f), 1.8f, true);
        for (int i = 0; i < 9; i++)
        {
            var p = o + new Vector2((i % 3 - 1) * 10f, -14f - i * (h - 20f) / 9f);
            c.DrawLine(p, p + new Vector2((i % 2 == 0 ? 1f : -1f) * 6f, -4f), Palette.White, 1.6f, true);
        }

        Toon.Circle(c, o + new Vector2(0f, -h - 15f), 7f, Palette.Pink, 2.2f);
    }

    public static void Skull(CanvasItem c, Vector2 o)
    {
        Toon.TaperedStroke(c, [o + new Vector2(-18f, -28f), o + new Vector2(-44f, -34f), o + new Vector2(-50f, -56f)], 11f, 3f, Palette.Horn, null, null, 2.4f);
        Toon.TaperedStroke(c, [o + new Vector2(18f, -28f), o + new Vector2(44f, -34f), o + new Vector2(50f, -56f)], 11f, 3f, Palette.Horn, null, null, 2.4f);
        Toon.Poly(c, [o + new Vector2(-22f, -36f), o + new Vector2(22f, -36f), o + new Vector2(18f, -14f), o + new Vector2(9f, 2f), o + new Vector2(-9f, 2f), o + new Vector2(-18f, -14f)], Palette.Horn, 2.6f);
        c.DrawCircle(o + new Vector2(-10f, -22f), 5.5f, Palette.Ink);
        c.DrawCircle(o + new Vector2(10f, -22f), 5.5f, Palette.Ink);
        c.DrawLine(o + new Vector2(-3f, -5f), o + new Vector2(-3f, -10f), Palette.Ink, 2f);
        c.DrawLine(o + new Vector2(3f, -5f), o + new Vector2(3f, -10f), Palette.Ink, 2f);
    }
}
