using Godot;

namespace EddyBoomOver.Game.Render;

/// <summary>Drawing helpers: every shape gets a thick black outline (cartoon ink).</summary>
public static class Toon
{
    public const float Outline = 4.5f;

    private static Font? _font;

    /// <summary>Bold comic font derived from Godot's fallback font.</summary>
    public static Font Font => _font ??= new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.9f };

    public static void Circle(CanvasItem c, Vector2 center, float radius, Color fill, float outline = Outline)
    {
        if (outline > 0f) c.DrawCircle(center, radius + outline * 0.5f, Palette.Ink);
        c.DrawCircle(center, MathF.Max(0.5f, radius - outline * 0.5f), fill);
    }

    public static void Ellipse(CanvasItem c, Vector2 center, Vector2 radii, Color fill, float outline = Outline, float rotation = 0f)
    {
        Poly(c, EllipsePoints(center, radii, 28, rotation), fill, outline);
    }

    public static Vector2[] EllipsePoints(Vector2 center, Vector2 radii, int segments = 28, float rotation = 0f)
    {
        var pts = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            float a = Mathf.Tau * i / segments;
            pts[i] = center + new Vector2(Mathf.Cos(a) * radii.X, Mathf.Sin(a) * radii.Y).Rotated(rotation);
        }

        return pts;
    }

    public static void Poly(CanvasItem c, Vector2[] points, Color fill, float outline = Outline)
    {
        if (points.Length < 3) return;
        c.DrawColoredPolygon(points, fill);
        if (outline > 0f) Closed(c, points, Palette.Ink, outline);
    }

    public static void Closed(CanvasItem c, Vector2[] points, Color color, float width)
    {
        var loop = new Vector2[points.Length + 1];
        points.CopyTo(loop, 0);
        loop[^1] = points[0];
        c.DrawPolyline(loop, color, width, true);
        // Round joints so thick ink never shows gaps at corners.
        foreach (var p in points) c.DrawCircle(p, width * 0.5f, color);
    }

    public static void Rect(CanvasItem c, Rect2 r, Color fill, float outline = Outline)
    {
        c.DrawRect(r, fill);
        if (outline > 0f) Closed(c, [r.Position, r.Position + new Vector2(r.Size.X, 0), r.End, r.Position + new Vector2(0, r.Size.Y)], Palette.Ink, outline);
    }

    /// <summary>Thick stroke with an ink border (e.g. limbs, ropes).</summary>
    public static void Stroke(CanvasItem c, Vector2 a, Vector2 b, float width, Color fill, float outline = Outline)
    {
        if (outline > 0f)
        {
            c.DrawLine(a, b, Palette.Ink, width + outline * 2f, true);
            c.DrawCircle(a, width * 0.5f + outline, Palette.Ink);
            c.DrawCircle(b, width * 0.5f + outline, Palette.Ink);
        }

        c.DrawLine(a, b, fill, width, true);
        c.DrawCircle(a, width * 0.5f, fill);
        c.DrawCircle(b, width * 0.5f, fill);
    }

    public static void Polyline(CanvasItem c, Vector2[] pts, float width, Color fill, float outline = Outline)
    {
        if (pts.Length < 2) return;
        if (outline > 0f)
        {
            c.DrawPolyline(pts, Palette.Ink, width + outline * 2f, true);
            c.DrawCircle(pts[0], width * 0.5f + outline, Palette.Ink);
            c.DrawCircle(pts[^1], width * 0.5f + outline, Palette.Ink);
        }

        c.DrawPolyline(pts, fill, width, true);
        c.DrawCircle(pts[0], width * 0.5f, fill);
        c.DrawCircle(pts[^1], width * 0.5f, fill);
    }

    /// <summary>Big googly eye looking toward <paramref name="look"/> (-1..1).</summary>
    public static void Eye(CanvasItem c, Vector2 center, float radius, Vector2 look, Color? sclera = null, float pupilScale = 0.45f)
    {
        Circle(c, center, radius, sclera ?? Palette.White, 3.5f);
        var p = center + look.LimitLength(1f) * radius * 0.38f;
        c.DrawCircle(p, radius * pupilScale, Palette.Ink);
        c.DrawCircle(p + new Vector2(-radius * 0.15f, -radius * 0.18f), radius * 0.13f, Palette.White);
    }

    public static void DeadEye(CanvasItem c, Vector2 center, float size)
    {
        c.DrawLine(center + new Vector2(-size, -size), center + new Vector2(size, size), Palette.Ink, 4f, true);
        c.DrawLine(center + new Vector2(-size, size), center + new Vector2(size, -size), Palette.Ink, 4f, true);
    }

    public static Vector2[] Star(Vector2 center, float outer, float inner, int points, float rotation = 0f)
    {
        var pts = new Vector2[points * 2];
        for (int i = 0; i < pts.Length; i++)
        {
            float r = i % 2 == 0 ? outer : inner;
            float a = rotation + Mathf.Pi * i / points - Mathf.Pi / 2f;
            pts[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        return pts;
    }

    public static void Text(CanvasItem c, Vector2 pos, string text, int size, Color fill, int outline = 10,
        HorizontalAlignment align = HorizontalAlignment.Center, float width = 800f)
    {
        var origin = align == HorizontalAlignment.Center ? pos - new Vector2(width / 2f, 0f) : pos;
        if (outline > 0) c.DrawStringOutline(Font, origin, text, align, width, size, outline, Palette.Ink with { A = fill.A });
        c.DrawString(Font, origin, text, align, width, size, fill);
    }

    private static Texture2D? _softDisc;

    /// <summary>Procedural radial falloff (white center → transparent edge) used for glows and soft shadows.</summary>
    public static Texture2D SoftDisc => _softDisc ??= new GradientTexture2D
    {
        Width = 64,
        Height = 64,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1f, 0.5f),
        Gradient = new Gradient
        {
            Offsets = [0f, 0.35f, 1f],
            Colors = [Colors.White, new Color(1f, 1f, 1f, 0.55f), new Color(1f, 1f, 1f, 0f)],
        },
    };

    /// <summary>Soft radial glow. Meant for additive layers, but reads fine in normal blending too.</summary>
    public static void Glow(CanvasItem c, Vector2 center, float radius, Color color) =>
        c.DrawTextureRect(SoftDisc, new Rect2(center - new Vector2(radius, radius), new Vector2(radius * 2f, radius * 2f)), false, color);

    /// <summary>Soft contact shadow on the ground, centered on <paramref name="center"/>.</summary>
    public static void GroundShadow(CanvasItem c, Vector2 center, float halfWidth, float alpha = 0.38f)
    {
        var half = new Vector2(halfWidth, halfWidth * 0.24f);
        c.DrawTextureRect(SoftDisc, new Rect2(center - half, half * 2f), false, new Color(0f, 0f, 0f, alpha));
    }

    /// <summary>
    /// Ellipse with volume: flat fill + shadow crescent on the side away from the light + soft highlight,
    /// then the ink outline. <paramref name="lightX"/> is the horizontal light direction (-1 left, +1 right); light comes from above.
    /// </summary>
    public static void ShadedEllipse(CanvasItem c, Vector2 center, Vector2 radii, Color fill, float outline = Outline,
        float rotation = 0f, float lightX = -1f, float shade = 0.2f)
    {
        var pts = EllipsePoints(center, radii, 28, rotation);
        c.DrawColoredPolygon(pts, fill);

        // Crescent: arc centered opposite to the light, thickness tapering to 0 at both ends.
        const int n = 14;
        float mid = MathF.Atan2(1f, -lightX);
        var crescent = new Vector2[n * 2];
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)(n - 1);
            float a = mid - 1.75f + 3.5f * k;
            var dir = new Vector2(Mathf.Cos(a) * radii.X, Mathf.Sin(a) * radii.Y);
            float thick = 0.02f + MathF.Sin(k * MathF.PI) * 0.4f;
            crescent[i] = center + dir.Rotated(rotation);
            crescent[n * 2 - 1 - i] = center + (dir * (1f - thick)).Rotated(rotation);
        }

        for (int i = 0; i < n - 1; i++)
        {
            int j = n * 2 - 1 - i;
            c.DrawColoredPolygon([crescent[i], crescent[i + 1], crescent[j - 1], crescent[j]], fill.Darkened(shade));
        }

        var hl = center + new Vector2(lightX * radii.X * 0.4f, -radii.Y * 0.45f).Rotated(rotation);
        c.DrawColoredPolygon(EllipsePoints(hl, new Vector2(radii.X * 0.3f, radii.Y * 0.17f), 12, rotation + lightX * 0.55f), new Color(1f, 1f, 1f, 0.3f));
        if (outline > 0f) Closed(c, pts, Palette.Ink, outline);
    }

    /// <summary>Small glossy glint (highlight streak) for metal, helmets, eyes.</summary>
    public static void Glint(CanvasItem c, Vector2 a, Vector2 b, float width, float alpha = 0.55f)
    {
        var col = new Color(1f, 1f, 1f, alpha);
        c.DrawLine(a, b, col, width, true);
        c.DrawCircle(a, width * 0.5f, col);
        c.DrawCircle(b, width * 0.5f, col);
    }

    /// <summary>Elastic pop-in scale: 0 → overshoot → 1 (comic words, bursts).</summary>
    public static float Pop(float t, float speed = 18f) =>
        (1f - MathF.Exp(-t * speed)) * (1f + 0.28f * MathF.Exp(-t * 7f) * MathF.Sin(t * 26f));

    /// <summary>Distance from <paramref name="from"/> down to the ground (world + one-way), or null if none within range.</summary>
    public static float? GroundDistance(CollisionObject2D self, Vector2 from, float maxDistance = 420f)
    {
        var space = self.GetWorld2D().DirectSpaceState;
        var query = PhysicsRayQueryParameters2D.Create(from, from + new Vector2(0f, maxDistance), 0b101);
        query.Exclude = [self.GetRid()];
        var hit = space.IntersectRay(query);
        return hit.Count == 0 ? null : hit["position"].AsVector2().Y - from.Y;
    }

    /// <summary>Deterministic hash noise in [0,1).</summary>
    public static float Hash(int a, int b = 0)
    {
        unchecked
        {
            uint h = (uint)(a * 374761393 + b * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
