using System.Runtime.InteropServices;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Render;

/// <summary>
/// Drawing helpers: every shape gets a thick black outline (cartoon ink).
/// Called every frame by animated nodes: helpers take spans and use <c>stackalloc</c> scratch buffers so that
/// drawing never allocates managed memory (spec 011, PF-06).
/// </summary>
public static class Toon
{
    public const float Outline = 2.8f;

    /// <summary>Largest scratch polygon kept on the stack; bigger ones fall back to the heap.</summary>
    public const int MaxStackPoints = 256;

    /// <summary>Zero-copy view of Core vectors as Godot vectors (identical memory layout).</summary>
    public static ReadOnlySpan<Vector2> AsGodot(ReadOnlySpan<NVec> src) => MemoryMarshal.Cast<NVec, Vector2>(src);

    /// <summary>Zero-copy view of Godot vectors as Core vectors (identical memory layout).</summary>
    public static ReadOnlySpan<NVec> AsNum(ReadOnlySpan<Vector2> src) => MemoryMarshal.Cast<Vector2, NVec>(src);

    public static Span<Vector2> AsGodot(Span<NVec> src) => MemoryMarshal.Cast<NVec, Vector2>(src);

    /// <summary>Quadratic Bézier sampled into <paramref name="dst"/> (<c>dst.Length - 1</c> segments), no allocation.</summary>
    public static Span<Vector2> Quadratic(Span<Vector2> dst, NVec a, NVec ctrl, NVec b)
    {
        EddyBoomOver.Core.Geometry.OrganicShape.SampleQuadratic(a, ctrl, b, MemoryMarshal.Cast<Vector2, NVec>(dst));
        return dst;
    }

    /// <summary>Cubic Bézier sampled into <paramref name="dst"/> (<c>dst.Length - 1</c> segments), no allocation.</summary>
    public static Span<Vector2> Cubic(Span<Vector2> dst, NVec p0, NVec p1, NVec p2, NVec p3)
    {
        EddyBoomOver.Core.Geometry.OrganicShape.SampleCubic(p0, p1, p2, p3, MemoryMarshal.Cast<Vector2, NVec>(dst));
        return dst;
    }

    /// <summary>Tufted fur outline into <paramref name="dst"/> (<c>dst.Length</c> segments), no allocation.</summary>
    public static Span<Vector2> FurBlob(Span<Vector2> dst, NVec center, float rx, float ry, float tuftAmp, int tuftCount, int seed)
    {
        EddyBoomOver.Core.Geometry.OrganicShape.FurBlob(center, rx, ry, tuftAmp, tuftCount, seed, MemoryMarshal.Cast<Vector2, NVec>(dst));
        return dst;
    }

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
        Span<Vector2> pts = stackalloc Vector2[28];
        EllipsePoints(pts, center, radii, rotation);
        Poly(c, pts, fill, outline);
    }

    public static Vector2[] EllipsePoints(Vector2 center, Vector2 radii, int segments = 28, float rotation = 0f)
    {
        var pts = new Vector2[segments];
        EllipsePoints(pts, center, radii, rotation);
        return pts;
    }

    /// <summary>Allocation-free ellipse: <c>dst.Length</c> is the number of segments.</summary>
    public static Span<Vector2> EllipsePoints(Span<Vector2> dst, Vector2 center, Vector2 radii, float rotation = 0f)
    {
        int segments = dst.Length;
        for (int i = 0; i < segments; i++)
        {
            float a = Mathf.Tau * i / segments;
            dst[i] = center + new Vector2(Mathf.Cos(a) * radii.X, Mathf.Sin(a) * radii.Y).Rotated(rotation);
        }

        return dst;
    }

    public static void Poly(CanvasItem c, ReadOnlySpan<Vector2> points, Color fill, float outline = Outline)
    {
        if (points.Length < 3) return;
        c.SpanColoredPolygon(points, fill);
        if (outline > 0f) Closed(c, points, Palette.Ink, outline);
    }

    public static void Closed(CanvasItem c, ReadOnlySpan<Vector2> points, Color color, float width)
    {
        if (points.Length == 0) return;
        int n = points.Length + 1;
        Span<Vector2> loop = n <= MaxStackPoints ? stackalloc Vector2[n] : new Vector2[n];
        points.CopyTo(loop);
        loop[^1] = points[0];
        c.SpanPolyline(loop, color, width, true);
        // Round joints so thick ink never shows gaps at corners.
        JointDiscs(c, points, width * 0.5f, color);
    }

    private const int JointSegments = 10;
    private static readonly Vector2[] JointUnit = Enumerable.Range(0, JointSegments)
        .Select(i => Vector2.FromAngle(Mathf.Tau * i / JointSegments)).ToArray();
    private static readonly Dictionary<int, (int[] Indices, Vector2[] Points)> JointBuffers = new();
    private static readonly Color[] JointColor = new Color[1];

    /// <summary>
    /// One small disc per point, all in a single triangle list: one draw call instead of one per joint (spec 011, PF-18).
    /// Joints are 1–3 px wide, where a 10-gon cannot be told from a circle. Buffers are cached per point count.
    /// </summary>
    public static void JointDiscs(CanvasItem c, ReadOnlySpan<Vector2> points, float radius, Color color)
    {
        int m = points.Length;
        if (m == 0 || radius <= 0f) return;
        const int stride = JointSegments + 1;
        if (!JointBuffers.TryGetValue(m, out var buf))
        {
            var idx = new int[m * JointSegments * 3];
            for (int d = 0, o = 0; d < m; d++)
            {
                int b = d * stride;
                for (int s = 0; s < JointSegments; s++)
                {
                    idx[o++] = b;
                    idx[o++] = b + 1 + s;
                    idx[o++] = b + 1 + (s + 1) % JointSegments;
                }
            }

            buf = (idx, new Vector2[m * stride]);
            JointBuffers[m] = buf;
        }

        var pts = buf.Points;
        for (int d = 0; d < m; d++)
        {
            int b = d * stride;
            var p = points[d];
            pts[b] = p;
            for (int s = 0; s < JointSegments; s++) pts[b + 1 + s] = p + JointUnit[s] * radius;
        }

        JointColor[0] = color;
        RenderingServer.CanvasItemAddTriangleArray(c.GetCanvasItem(), buf.Indices, pts, JointColor);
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

    public static void Polyline(CanvasItem c, ReadOnlySpan<Vector2> pts, float width, Color fill, float outline = Outline)
    {
        if (pts.Length < 2) return;
        if (outline > 0f)
        {
            c.SpanPolyline(pts, Palette.Ink, width + outline * 2f, true);
            c.DrawCircle(pts[0], width * 0.5f + outline, Palette.Ink);
            c.DrawCircle(pts[^1], width * 0.5f + outline, Palette.Ink);
        }

        c.SpanPolyline(pts, fill, width, true);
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

    public static Vector2[] Star(Vector2 center, float outer, float inner, int points, float rotation = 0f) =>
        Star(new Vector2[points * 2], center, outer, inner, rotation).ToArray();

    /// <summary>Allocation-free star: <c>dst.Length / 2</c> branches.</summary>
    public static Span<Vector2> Star(Span<Vector2> dst, Vector2 center, float outer, float inner, float rotation = 0f)
    {
        int points = dst.Length / 2;
        for (int i = 0; i < dst.Length; i++)
        {
            float r = i % 2 == 0 ? outer : inner;
            float a = rotation + Mathf.Pi * i / points - Mathf.Pi / 2f;
            dst[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        return dst;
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
    // ShadedEllipse crescent buffers (main thread only; the server copies them on submit).
    private static readonly Vector2[] CrescentPoints = new Vector2[28];
    private static readonly Color[] CrescentColor = new Color[1];
    private static readonly int[] CrescentIndices = QuadStripIndices(14);

    /// <summary>Triangles of a strip laid out as side A forward [0..n) then side B backward [n..2n): quad i = (i, i+1, j-1, j), j = 2n-1-i.</summary>
    private static int[] QuadStripIndices(int n)
    {
        var idx = new int[(n - 1) * 6];
        for (int i = 0, o = 0; i < n - 1; i++)
        {
            int j = n * 2 - 1 - i;
            idx[o++] = i; idx[o++] = i + 1; idx[o++] = j - 1;
            idx[o++] = i; idx[o++] = j - 1; idx[o++] = j;
        }

        return idx;
    }

    public static void ShadedEllipse(CanvasItem c, Vector2 center, Vector2 radii, Color fill, float outline = Outline,
        float rotation = 0f, float lightX = -1f, float shade = 0.2f)
    {
        Span<Vector2> pts = stackalloc Vector2[28];
        EllipsePoints(pts, center, radii, rotation);
        c.SpanColoredPolygon(pts, fill);

        // Crescent: arc centered opposite to the light, thickness tapering to 0 at both ends.
        const int n = 14;
        float mid = MathF.Atan2(1f, -lightX);
        var crescent = CrescentPoints;
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)(n - 1);
            float a = mid - 1.75f + 3.5f * k;
            var dir = new Vector2(Mathf.Cos(a) * radii.X, Mathf.Sin(a) * radii.Y);
            float thick = 0.02f + MathF.Sin(k * MathF.PI) * 0.4f;
            crescent[i] = center + dir.Rotated(rotation);
            crescent[n * 2 - 1 - i] = center + (dir * (1f - thick)).Rotated(rotation);
        }

        // The same 13 quads as before, submitted as one triangle list: 1 draw call instead of 13 (spec 011, PF-18).
        CrescentColor[0] = fill.Darkened(shade);
        RenderingServer.CanvasItemAddTriangleArray(c.GetCanvasItem(), CrescentIndices, crescent, CrescentColor);

        var hl = center + new Vector2(lightX * radii.X * 0.4f, -radii.Y * 0.45f).Rotated(rotation);
        Span<Vector2> hlPts = stackalloc Vector2[12];
        c.SpanColoredPolygon(EllipsePoints(hlPts, hl, new Vector2(radii.X * 0.3f, radii.Y * 0.17f), rotation + lightX * 0.55f), new Color(1f, 1f, 1f, 0.3f));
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

    /// <summary>Vertical gradient filled rectangle via vertex colors (GL Compatibility safe).</summary>
    public static void GradientRect(CanvasItem c, Rect2 r, Color top, Color bottom)
    {
        c.SpanPolygon(
            [r.Position, r.Position + new Vector2(r.Size.X, 0f), r.End, r.Position + new Vector2(0f, r.Size.Y)],
            [top, top, bottom, bottom]);
    }

    /// <summary>
    /// Hand-hewn beveled stone block: slightly chamfered octagon, top lit lip, bottom/right shadow,
    /// micro surface grain, and crisp ink outline.
    /// </summary>
    public static void BeveledStone(CanvasItem c, Rect2 r, Color fill, float outlineWidth, int seed)
    {
        float ch = MathF.Min(6f, MathF.Min(r.Size.X, r.Size.Y) * 0.22f);
        float j0 = (Hash(seed, 1) - 0.5f) * 2f;
        float j1 = (Hash(seed, 2) - 0.5f) * 2f;
        float j2 = (Hash(seed, 3) - 0.5f) * 2f;
        float j3 = (Hash(seed, 4) - 0.5f) * 2f;

        Vector2[] pts =
        [
            new(r.Position.X + ch + j0, r.Position.Y),
            new(r.End.X - ch + j1, r.Position.Y),
            new(r.End.X, r.Position.Y + ch + j2),
            new(r.End.X, r.End.Y - ch + j3),
            new(r.End.X - ch - j0, r.End.Y),
            new(r.Position.X + ch - j1, r.End.Y),
            new(r.Position.X, r.End.Y - ch - j2),
            new(r.Position.X, r.Position.Y + ch - j3),
        ];

        c.SpanColoredPolygon(pts, fill);

        // Soft top highlight lip.
        float lip = MathF.Min(7f, r.Size.Y * 0.24f);
        c.SpanColoredPolygon(
            [
                new(r.Position.X + ch, r.Position.Y + 1.5f),
                new(r.End.X - ch, r.Position.Y + 1.5f),
                new(r.End.X - 3f, r.Position.Y + lip),
                new(r.Position.X + 3f, r.Position.Y + lip),
            ],
            fill.Lightened(0.18f) with { A = 0.72f });

        // Bottom & right beveled shade.
        float sh = MathF.Min(8f, r.Size.Y * 0.26f);
        c.SpanColoredPolygon(
            [
                new(r.Position.X + 3f, r.End.Y - sh),
                new(r.End.X - 3f, r.End.Y - sh),
                new(r.End.X - ch, r.End.Y - 1.5f),
                new(r.Position.X + ch, r.End.Y - 1.5f),
            ],
            fill.Darkened(0.24f) with { A = 0.75f });

        // Subtle right side shadow.
        float rs = MathF.Min(6f, r.Size.X * 0.14f);
        c.SpanColoredPolygon(
            [
                new(r.End.X - rs, r.Position.Y + lip),
                new(r.End.X - 1.5f, r.Position.Y + ch),
                new(r.End.X - 1.5f, r.End.Y - ch),
                new(r.End.X - rs, r.End.Y - sh),
            ],
            fill.Darkened(0.16f) with { A = 0.5f });

        // Micro speckles / weathering.
        int specks = r.Size.X > 65f ? 3 : 1;
        for (int i = 0; i < specks; i++)
        {
            float sx = r.Position.X + 8f + Hash(seed + i * 7, 9) * MathF.Max(4f, r.Size.X - 16f);
            float sy = r.Position.Y + 8f + Hash(seed + i * 11, 10) * MathF.Max(4f, r.Size.Y - 16f);
            float sr = 1.5f + Hash(seed + i * 13, 11) * 2.2f;
            var sc = i % 2 == 0 ? fill.Darkened(0.22f) : fill.Lightened(0.14f);
            c.DrawCircle(new Vector2(sx, sy), sr, sc with { A = 0.45f });
        }

        if (outlineWidth > 0f) Closed(c, pts, Palette.Ink with { A = 0.85f }, outlineWidth);
    }

    /// <summary>3-tone rounded moss cushion with soft highlight lobe and optional ink border.</summary>
    public static void MossClump(CanvasItem c, Vector2 center, float width, float height, Color main, Color dark, Color light, float outline)
    {
        float hw = width * 0.5f;
        float hh = height * 0.5f;
        ReadOnlySpan<Vector2> basePts =
        [
            center + new Vector2(-hw, 0f),
            center + new Vector2(-hw * 0.72f, -hh * 0.9f),
            center + new Vector2(-hw * 0.25f, -hh * 1.1f),
            center + new Vector2(hw * 0.25f, -hh * 1.0f),
            center + new Vector2(hw * 0.76f, -hh * 0.82f),
            center + new Vector2(hw, 0f),
            center + new Vector2(hw * 0.65f, hh * 0.72f),
            center + new Vector2(0f, hh * 0.95f),
            center + new Vector2(-hw * 0.68f, hh * 0.68f),
        ];
        c.SpanColoredPolygon(basePts, dark);
        Span<Vector2> e14 = stackalloc Vector2[14];
        Span<Vector2> e10 = stackalloc Vector2[10];
        c.SpanColoredPolygon(EllipsePoints(e14, center + new Vector2(0f, -hh * 0.14f), new Vector2(hw * 0.9f, hh * 0.82f)), main);
        c.SpanColoredPolygon(EllipsePoints(e10, center + new Vector2(-hw * 0.2f, -hh * 0.45f), new Vector2(hw * 0.48f, hh * 0.34f)), light with { A = 0.72f });
        if (outline > 0f) Closed(c, basePts, Palette.Ink with { A = 0.85f }, outline);
    }

    /// <summary>Converts pure Core System.Numerics vectors to Godot Vector2 array.</summary>
    public static Vector2[] ToGodot(ReadOnlySpan<System.Numerics.Vector2> src)
    {
        var dst = new Vector2[src.Length];
        for (int i = 0; i < src.Length; i++) dst[i] = new Vector2(src[i].X, src[i].Y);
        return dst;
    }

    /// <summary>
    /// Draws a smooth tapered stroke (horn, tail, limb, stem, tentacle) using guaranteed-valid
    /// quad strips for the fill so tight curves never fail Godot polygon triangulation.
    /// </summary>
    public static void TaperedStroke(CanvasItem c, ReadOnlySpan<Vector2> spine, float wStart, float wEnd, Color fill,
        Color? highlight = null, Color? shade = null, float outline = Outline)
    {
        if (spine.Length < 2) return;
        if (outline > 0f) TaperedOutline(c, spine, wStart, wEnd, outline, Palette.Ink);
        TaperedFill(c, spine, wStart, wEnd, fill, highlight, shade);
    }

    /// <summary>Outline-only pass for seamless multi-branch trees (draw all outlines before fills).</summary>
    public static void TaperedOutline(CanvasItem c, ReadOnlySpan<Vector2> spine, float wStart, float wEnd, float outline, Color ink)
    {
        int n = spine.Length;
        if (n < 2 || outline <= 0f) return;
        for (int i = 0; i < n - 1; i++)
        {
            float t = (i + 0.5f) / MathF.Max(1, n - 1);
            float w = Mathf.Lerp(wStart, wEnd, t) + outline * 2f;
            c.DrawLine(spine[i], spine[i + 1], ink, w, true);
            c.DrawCircle(spine[i], w * 0.5f, ink);
        }

        c.DrawCircle(spine[^1], wEnd * 0.5f + outline, ink);
    }

    /// <summary>Fill/shade/highlight pass for seamless multi-branch trees (zero internal seam caps).</summary>
    public static void TaperedFill(CanvasItem c, ReadOnlySpan<Vector2> spine, float wStart, float wEnd, Color fill,
        Color? highlight = null, Color? shade = null)
    {
        int n = spine.Length;
        if (n < 2) return;

        // Ribbon layout: left side forward [0..n), right side backward [n..2n).
        Span<NVec> ribbonNum = n * 2 <= MaxStackPoints ? stackalloc NVec[n * 2] : new NVec[n * 2];
        EddyBoomOver.Core.Geometry.OrganicShape.TaperedRibbon(AsNum(spine), wStart, wEnd, ribbonNum);
        ReadOnlySpan<Vector2> ribbon = AsGodot(ribbonNum);

        for (int i = 0; i < n - 1; i++)
        {
            float t = (i + 0.5f) / MathF.Max(1, n - 1);
            float w = Mathf.Lerp(wStart, wEnd, t);
            c.DrawLine(spine[i], spine[i + 1], fill, MathF.Max(1f, w), true);
            c.DrawCircle(spine[i], MathF.Max(0.5f, w * 0.5f), fill);
        }

        c.DrawCircle(spine[^1], MathF.Max(0.5f, wEnd * 0.5f), fill);

        if (shade is { } sh)
        {
            for (int i = 0; i < n - 1; i++)
            {
                float t = (i + 0.5f) / MathF.Max(1, n - 1);
                float w = MathF.Max(1f, Mathf.Lerp(wStart, wEnd, t) * 0.34f);
                var a = spine[i].Lerp(ribbon[n * 2 - 1 - i], 0.58f);
                var b = spine[i + 1].Lerp(ribbon[n * 2 - 2 - i], 0.58f);
                c.DrawLine(a, b, sh, w, true);
            }
        }

        if (highlight is { } hl)
        {
            int end = Math.Max(2, n - 1);
            for (int i = 0; i < end - 1; i++)
            {
                float t = (i + 0.5f) / MathF.Max(1, n - 1);
                float w = MathF.Max(0.8f, Mathf.Lerp(wStart, wEnd, t) * 0.22f);
                var a = spine[i].Lerp(ribbon[i], 0.52f);
                var b = spine[i + 1].Lerp(ribbon[i + 1], 0.52f);
                c.DrawLine(a, b, hl, w, true);
            }
        }
    }

    /// <summary>Delicate diagonal comic-book ink hatching across a rectangular area.</summary>
    public static void HatchLines(CanvasItem c, Vector2 origin, Vector2 size, int count, float angle, Color color, float width = 1.3f)
    {
        if (count <= 0 || size.X < 4f || size.Y < 4f) return;
        var dir = Vector2.FromAngle(angle);
        var step = size.X / (count + 1);
        for (int i = 1; i <= count; i++)
        {
            float sx = origin.X + step * i;
            float sy = origin.Y + 3f;
            float len = MathF.Min(size.Y - 6f, 14f + (i % 3) * 4f);
            var a = new Vector2(sx, sy);
            var b = a + dir * len;
            b = new Vector2(Mathf.Clamp(b.X, origin.X + 2f, origin.X + size.X - 2f),
                Mathf.Clamp(b.Y, origin.Y + 2f, origin.Y + size.Y - 2f));
            c.DrawLine(a, b, color, width, true);
        }
    }

    /// <summary>Soft layered scalloped foliage cluster (organic painterly canopy, zero boxy edges).</summary>
    public static void OrganicLeafSpray(CanvasItem c, Vector2 center, float rx, float ry, float rot, Color fill, Color shade, Color? outline = null, int seed = 0)
    {
        const int n = 18;
        Span<Vector2> pts = stackalloc Vector2[n];
        float p0 = Hash(seed, 1) * Mathf.Tau;
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Tau * i / n;
            float lobe = 1f + 0.13f * MathF.Sin(a * 5f + p0) + 0.06f * MathF.Sin(a * 9f + p0 * 1.7f) + 0.05f * (Hash(seed + i, 3) - 0.5f);
            pts[i] = center + new Vector2(Mathf.Cos(a) * rx * lobe, Mathf.Sin(a) * ry * lobe).Rotated(rot);
        }

        if (outline is { } ink)
        {
            Span<Vector2> outPts = stackalloc Vector2[n];
            for (int i = 0; i < n; i++)
                outPts[i] = center + (pts[i] - center) * 1.07f;
            c.SpanColoredPolygon(outPts, ink);
        }

        c.SpanColoredPolygon(pts, shade);
        Span<Vector2> lit = stackalloc Vector2[n];
        for (int i = 0; i < n; i++)
            lit[i] = center + new Vector2(-rx * 0.08f, -ry * 0.18f) + (pts[i] - center) * 0.85f;
        c.SpanColoredPolygon(lit, fill);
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
