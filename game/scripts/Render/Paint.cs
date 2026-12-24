using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Geometry;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Render;

/// <summary>
/// Painted character parts (spec 019): a material tile multiplied by the flat color, a soft light-to-shadow wash and the ink outline.
/// The wash is a linear function of the position, so it looks the same however Godot triangulates the polygon.
/// Texture coordinates come from the local position, before the canvas transform: the grain sticks to the body when it
/// stretches, spins or turns around. A textured polygon costs the same single draw call as a flat one.
/// </summary>
public static partial class Paint
{
    /// <summary>World pixels covered by one material tile on regular-sized characters.</summary>
    public const float Tile = 58f;

    /// <summary>Tile size for giants (octopus, boss).</summary>
    public const float BigTile = 130f;

    /// <summary>Contrast of the material tiles: the matter supports the volume, it never breaks it up (CP-14).</summary>
    private static float GrainStrength(CharacterMaterial m) => m switch
    {
        CharacterMaterial.Fur => 0.26f,
        CharacterMaterial.Leaf => 0.24f, CharacterMaterial.Slick => 0.4f,
        _ => 0.55f,
    };

    // Light from above and slightly behind the character, as in the rest of the drawing.
    private static readonly Vector2 Light = new Vector2(-0.45f, -0.89f);
    private static readonly int MaterialCount = Enum.GetValues<CharacterMaterial>().Length;
    private static readonly Texture2D?[] Tiles = new Texture2D?[MaterialCount];
    private static readonly float[] Gains = new float[MaterialCount];

    /// <summary>Builds every tile up front (a few ms each): no hitch the first time a character shows up.</summary>
    public static void Preload()
    {
        for (int i = 0; i < MaterialCount; i++) Texture((CharacterMaterial)i);
    }

    /// <summary>To call once on every node that paints: tiles must repeat, and stay clean when the camera is far.</summary>
    public static void Setup(CanvasItem c)
    {
        c.TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled;
        c.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
    }

    private static Texture2D Texture(CharacterMaterial material)
    {
        int id = (int)material;
        if (Tiles[id] is { } ready) return ready;
        var lum = MaterialTexture.Build(material);
        var bytes = new byte[lum.Length];
        float sum = 0f, strength = GrainStrength(material);
        for (int i = 0; i < lum.Length; i++)
        {
            float l = 1f - (1f - lum[i]) * strength;
            sum += l;
            bytes[i] = (byte)(l * 255f + 0.5f);
        }

        // Multiplying by the tile darkens: the gain gives the authored palette color back on average.
        Gains[id] = lum.Length / sum;
        var img = Image.CreateFromData(MaterialTexture.Size, MaterialTexture.Size, false, Image.Format.L8, bytes);
        img.GenerateMipmaps();
        return Tiles[id] = ImageTexture.CreateFromImage(img);
    }

    /// <summary>Warm on the lit side, cooler and darker in the shadow. <paramref name="t"/> in [-1, 1].</summary>
    private static Color Shade(Color fill, float gain, float t, float amount)
    {
        float k = gain * (1f + t * amount);
        float hue = t * amount * 0.10f;
        return new Color(MathF.Max(0f, fill.R * k + hue), MathF.Max(0f, fill.G * k + hue * 0.45f), MathF.Max(0f, fill.B * k - hue * 0.6f), fill.A);
    }

    /// <summary>Painted polygon, then its ink outline.</summary>
    /// <param name="grain">Direction of the material grain, in radians.</param>
    /// <param name="shade">Strength of the light-to-shadow wash.</param>
    public static void Poly(CanvasItem c, ReadOnlySpan<Vector2> pts, Color fill, CharacterMaterial material,
        float outline = 2.2f, float grain = 0f, float shade = 0.2f, float tile = Tile, Vector2 anchor = default, bool seam = true)
    {
        int n = pts.Length;
        if (n < 3) return;
        Span<Vector2> bent = stackalloc Vector2[n];
        var shape = Bent(pts, bent);
        if (_pass == Pass.Ink)
        {
            CollectLoop(shape, outline);
            return;
        }

        var tex = Texture(material);
        float gain = Gains[(int)material];

        Vector2 min = pts[0], max = pts[0];
        foreach (var p in pts)
        {
            min = min.Min(p);
            max = max.Max(p);
        }

        var center = (min + max) * 0.5f;
        var half = (max - min) * 0.5f;
        float reach = MathF.Max(1f, MathF.Abs(half.X * Light.X) + MathF.Abs(half.Y * Light.Y));
        float cos = MathF.Cos(grain) / tile, sin = MathF.Sin(grain) / tile;

        Span<Vector2> uv = n <= Toon.MaxStackPoints ? stackalloc Vector2[n] : new Vector2[n];
        Span<Color> col = n <= Toon.MaxStackPoints ? stackalloc Color[n] : new Color[n];
        for (int i = 0; i < n; i++)
        {
            var p = pts[i] - anchor;
            uv[i] = new Vector2(p.X * cos + p.Y * sin, p.Y * cos - p.X * sin);
            col[i] = Shade(fill, gain, Lit(shape[i], (pts[i] - center).Dot(Light) / reach), shade);
        }

        c.DrawPolygon(shape, col, uv, tex);
        if (outline <= 0f) return;
        if (_pass == Pass.Separate) Ink(c, shape, outline, Palette.Ink with { A = fill.A });
        else if (seam) Ink(c, shape, outline * SeamWidth, Seam(fill));
    }

    /// <summary>Even ink line around a closed shape, corners included, in one draw call.</summary>
    public static void Ink(CanvasItem c, ReadOnlySpan<Vector2> pts, float width, Color color)
    {
        int count = InkLoop.VertexCount(pts.Length);
        Span<Vector2> pos = stackalloc Vector2[count];
        Span<Color> col = stackalloc Color[count];
        InkLoop.Build(Toon.AsNum(pts), width, System.Runtime.InteropServices.MemoryMarshal.Cast<Vector2, NVec>(pos));
        var clear = color with { A = 0f };
        for (int i = 0; i < count; i++) col[i] = i % InkLoop.Columns is 0 or InkLoop.Columns - 1 ? clear : color;
        RenderingServer.CanvasItemAddTriangleArray(c.GetCanvasItem(), InkLoop.Indices(pts.Length), pos, col, ReadOnlySpan<Vector2>.Empty,
            ReadOnlySpan<int>.Empty, ReadOnlySpan<float>.Empty, default, -1);
    }

    /// <summary>Flat ellipse with an even ink line (eyes, small details).</summary>
    public static void Oval(CanvasItem c, Vector2 center, Vector2 radii, Color fill, float outline = 2f, float rotation = 0f)
    {
        if (Inking) return;
        Span<Vector2> pts = stackalloc Vector2[26];
        Toon.EllipsePoints(pts, center, radii, rotation);
        c.SpanColoredPolygon(pts, fill);
        if (outline > 0f) Ink(c, pts, _pass == Pass.Fill ? outline * 0.72f : outline, Palette.Ink with { A = fill.A });
    }

    /// <summary>Same as <see cref="Poly"/> with rounded corners through the authored points.</summary>
    public static void Smooth(CanvasItem c, ReadOnlySpan<Vector2> pts, Color fill, CharacterMaterial material,
        float outline = 2.2f, float grain = 0f, float shade = 0.2f, float tile = Tile, Vector2 anchor = default, bool seam = true)
    {
        Span<Vector2> dst = stackalloc Vector2[pts.Length * 4];
        OrganicShape.SmoothClosed(Toon.AsNum(pts), System.Runtime.InteropServices.MemoryMarshal.Cast<Vector2, NVec>(dst));
        Poly(c, dst, fill, material, outline, grain, shade, tile, anchor, seam);
    }

    /// <summary>Painted ellipse; the material stays attached to its center.</summary>
    public static void Blob(CanvasItem c, Vector2 center, Vector2 radii, Color fill, CharacterMaterial material,
        float outline = 2.2f, float rotation = 0f, float shade = 0.24f, float tile = Tile, float grain = 0f, bool seam = true)
    {
        Span<Vector2> pts = stackalloc Vector2[26];
        Toon.EllipsePoints(pts, center, radii, rotation);
        Poly(c, pts, fill, material, outline, rotation + grain, shade, tile, center, seam);
    }

    /// <summary>Painted blob with a tufted outline (cat heads, bodies).</summary>
    public static void Fluff(CanvasItem c, Vector2 center, Vector2 radii, Color fill, float tuft, int tufts, int seed,
        float outline = 2.2f, float shade = 0.24f, float tile = Tile, float grain = MathF.PI * 0.5f)
    {
        Span<Vector2> pts = stackalloc Vector2[radii.X > 60f ? 84 : 44];
        Toon.FurBlob(pts, new NVec(center.X, center.Y), radii.X, radii.Y, tuft, tufts, seed);
        Poly(c, pts, fill, CharacterMaterial.Fur, outline, grain, shade, tile, center);
    }

    /// <summary>Tapered limb: ink, round ends and shaded fill in one draw call (CP-03).</summary>
    public static void Limb(CanvasItem c, ReadOnlySpan<Vector2> spine, float widthStart, float widthEnd, Color fill, CharacterMaterial material,
        float outline = 2.2f, float shade = 0.26f, float tile = Tile, bool seam = true)
    {
        Span<float> radii = stackalloc float[spine.Length];
        for (int i = 0; i < radii.Length; i++) radii[i] = Mathf.Lerp(widthStart, widthEnd, i / (radii.Length - 1f)) * 0.5f;
        Flesh(c, spine, radii, fill, material, outline, shade, tile, seam, 0f);
    }

    /// <summary>
    /// Shaped limb through its joints, one radius per joint: thigh, knee, ankle and paw, or shoulder, biceps and fist, come out as
    /// one piece of flesh (CP-23).
    /// </summary>
    /// <param name="melt">Share of the limb over which it grows out of the body behind it: neither line nor edge at the root (CP-24).</param>
    public static void Tube(CanvasItem c, ReadOnlySpan<Vector2> joints, ReadOnlySpan<float> radii, Color fill, CharacterMaterial material,
        float outline = 2.2f, float shade = 0.26f, float tile = Tile, bool seam = true, float melt = 0f)
    {
        Span<Vector2> spine = stackalloc Vector2[LimbMesh.TubePoints(joints.Length)];
        Span<float> r = stackalloc float[spine.Length];
        LimbMesh.Tube(Toon.AsNum(joints), radii, System.Runtime.InteropServices.MemoryMarshal.Cast<Vector2, NVec>(spine), r);
        Flesh(c, spine, r, fill, material, outline, shade, tile, seam, melt);
    }

    /// <summary>One radius per point of the spine.</summary>
    public static void Flesh(CanvasItem c, ReadOnlySpan<Vector2> spine, ReadOnlySpan<float> radii, Color fill, CharacterMaterial material,
        float outline, float shade, float tile, bool seam, float melt)
    {
        if (Inking && outline <= 0f) return;
        var ink = Palette.Ink with { A = fill.A };
        if (_pass == Pass.Fill)
        {
            outline = seam ? outline * SeamWidth : 0f;
            ink = Seam(fill);
        }

        int count = LimbMesh.VertexCount(spine.Length);
        Span<LimbVertex> mesh = stackalloc LimbVertex[count];
        LimbMesh.Build(Toon.AsNum(spine), radii, outline, mesh);
        if (_pass == Pass.Ink)
        {
            CollectLimb(mesh, LimbMesh.Indices(spine.Length));
            return;
        }

        var tex = Texture(material);
        float gain = Gains[(int)material];
        Span<Vector2> pos = stackalloc Vector2[count];
        Span<Vector2> uv = stackalloc Vector2[count];
        Span<Color> col = stackalloc Color[count];
        int cap = (LimbMesh.StationCount(spine.Length) - spine.Length) / 2;
        for (int i = 0; i < count; i++)
        {
            ref readonly var v = ref mesh[i];
            pos[i] = Bent(new Vector2(v.Position.X, v.Position.Y));
            uv[i] = new Vector2(v.Uv.X, v.Uv.Y) / tile;
            float t = v.Normal.X * Light.X + v.Normal.Y * Light.Y;
            // Melting root: the line fades out, the light becomes the one of the body, and only the very end is see-through.
            float along = (i / LimbMesh.Columns - cap) / (spine.Length - 1f), grown = melt <= 0f ? 1f : Mathf.SmoothStep(0f, melt, along);
            var color = v.Ink > 0f ? ink : Shade(fill, gain, Lit(pos[i], t * grown), shade);
            if (v.Ink <= 0f && melt > 0f) grown = Mathf.SmoothStep(-0.04f, melt * 0.22f, along);
            col[i] = color with { A = color.A * v.Alpha * grown };
        }

        RenderingServer.CanvasItemAddTriangleArray(c.GetCanvasItem(), LimbMesh.Indices(spine.Length), pos, col, uv,
            ReadOnlySpan<int>.Empty, ReadOnlySpan<float>.Empty, tex.GetRid(), -1);
    }

    /// <summary>Limb bending through a middle joint (hip, knee, ankle).</summary>
    public static void Limb(CanvasItem c, Vector2 a, Vector2 joint, Vector2 b, float widthStart, float widthEnd, Color fill, CharacterMaterial material,
        float outline = 2.2f, float shade = 0.26f, float tile = Tile, bool seam = true)
    {
        Span<Vector2> spine = stackalloc Vector2[7];
        LimbMesh.Joint(new NVec(a.X, a.Y), new NVec(joint.X, joint.Y), new NVec(b.X, b.Y),
            System.Runtime.InteropServices.MemoryMarshal.Cast<Vector2, NVec>(spine));
        Limb(c, spine, widthStart, widthEnd, fill, material, outline, shade, tile, seam);
    }

    /// <summary>Middle joint of a two-bone limb; stretches when the target is out of reach. <paramref name="bend"/>: side of the joint (+1 / -1).</summary>
    public static Vector2 Elbow(Vector2 from, Vector2 to, float bone, float bend)
    {
        var d = to - from;
        float len = d.Length();
        if (len < 0.01f) return from + new Vector2(bone * bend, 0f);
        float h = MathF.Sqrt(MathF.Max(0f, bone * bone - len * len * 0.25f));
        return from + d * 0.5f + new Vector2(d.Y, -d.X) / len * (h * bend);
    }

    /// <summary>Many small discs in one draw call (suckers, warts, rivets), each with its own radius.</summary>
    public static void Discs(CanvasItem c, ReadOnlySpan<Vector2> centers, ReadOnlySpan<float> radii, float grow, Color color)
    {
        if (Inking) return;
        const int sides = 12;
        int n = centers.Length;
        Span<Vector2> pos = stackalloc Vector2[n * sides];
        Span<int> idx = stackalloc int[n * (sides - 2) * 3];
        Span<Color> col = stackalloc Color[n * sides];
        col.Fill(color);
        for (int d = 0, o = 0; d < n; d++)
        {
            Toon.EllipsePoints(pos.Slice(d * sides, sides), centers[d], Vector2.One * MathF.Max(0.1f, radii[d] + grow));
            for (int i = 1; i < sides - 1; i++)
            {
                idx[o++] = d * sides;
                idx[o++] = d * sides + i;
                idx[o++] = d * sides + i + 1;
            }
        }

        RenderingServer.CanvasItemAddTriangleArray(c.GetCanvasItem(), idx, pos, col, ReadOnlySpan<Vector2>.Empty,
            ReadOnlySpan<int>.Empty, ReadOnlySpan<float>.Empty, default, -1);
    }

    /// <summary>Painted rectangle (belts, plates, boxes).</summary>
    public static void Plate(CanvasItem c, Rect2 r, Color fill, CharacterMaterial material, float outline = 2.2f, float shade = 0.24f, float tile = Tile, float grain = 0f) =>
        Poly(c, [r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y)], fill, material, outline, grain, shade, tile);

    /// <summary>Soft "w" of a cat's closed mouth.</summary>
    public static void CatMouth(CanvasItem c, Vector2 at, float halfWidth, float depth, Color color, float width)
    {
        if (Inking) return;
        Span<Vector2> pts = stackalloc Vector2[17];
        for (int i = 0; i < pts.Length; i++)
        {
            float t = i / 16f;
            pts[i] = at + new Vector2((t * 2f - 1f) * halfWidth, depth * MathF.Sin(MathF.PI * ((t * 2f) % 1f)));
        }

        c.SpanPolyline(pts, color, width, true);
    }

    /// <summary>Loose ink lines (hatching, folds, whiskers): pairs of points, one draw call.</summary>
    public static void Hatch(CanvasItem c, ReadOnlySpan<Vector2> segments, Color color, float width = 1.3f)
    {
        if (Inking) return;
        Span<Vector2> bent = stackalloc Vector2[segments.Length];
        c.DrawMultiline(Bent(segments, bent), color, width, true);
    }

    /// <summary>Flat patch of color inside the body (shadows, inlays).</summary>
    public static void Patch(CanvasItem c, ReadOnlySpan<Vector2> pts, Color color)
    {
        if (Inking) return;
        Span<Vector2> bent = stackalloc Vector2[pts.Length];
        c.SpanColoredPolygon(Bent(pts, bent), color);
    }

    /// <summary>Continuous line inside the body (seams, piping).</summary>
    public static void Line(CanvasItem c, ReadOnlySpan<Vector2> pts, Color color, float width)
    {
        if (Inking) return;
        Span<Vector2> bent = stackalloc Vector2[pts.Length];
        c.SpanPolyline(Bent(pts, bent), color, width, true);
    }

    /// <summary>Glossy streak inside the body.</summary>
    public static void Glint(CanvasItem c, Vector2 a, Vector2 b, float width, float alpha)
    {
        if (!Inking) Toon.Glint(c, Bent(a), Bent(b), width, alpha);
    }
}
