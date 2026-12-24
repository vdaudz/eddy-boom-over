using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Geometry;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Render;

/// <summary>
/// One-piece characters (spec 019, CP-14). The same drawing code runs twice between <see cref="BeginInk"/> and <see cref="End"/>:
/// first every part only adds its ink to a single mesh, then the fills cover it. What still shows is the outline of the whole
/// silhouette; neighbouring parts are only separated by a thin line in a shade of their own color.
/// Main thread only, one character at a time.
/// </summary>
public static partial class Paint
{
    private enum Pass { Separate, Ink, Fill }

    /// <summary>Width of the inner lines, relative to the outline of the part.</summary>
    private const float SeamWidth = 0.42f;

    /// <summary>Share of the light coming from the place in the whole body, rather than in the part.</summary>
    private const float BodyLight = 0.6f;

    private static Pass _pass;
    private static Transform2D _place = Transform2D.Identity;
    private static SpineWarp _spine;
    private static bool _bending;
    private static Vector2 _bodyCenter;
    private static float _bodyReach = 1f;

    // Grown on demand, then reused: no allocation per frame (PF-06).
    private static Vector2[] _inkPos = new Vector2[4096];
    private static Color[] _inkCol = new Color[4096];
    private static int[] _inkIdx = new int[16384];
    private static int _inkVertices, _inkIndices;

    /// <summary>True while only the silhouette is collected: inner details have nothing to add.</summary>
    public static bool Inking => _pass == Pass.Ink;

    public static void BeginInk()
    {
        _pass = Pass.Ink;
        _inkVertices = _inkIndices = 0;
    }

    /// <summary>Draws the collected silhouette, then switches to the fills.</summary>
    /// <param name="center">Middle of the body, in the space of the node: one light for all the parts.</param>
    /// <param name="reach">Half height of the body.</param>
    public static void BeginFill(CanvasItem c, Vector2 center, float reach)
    {
        c.DrawSetTransformMatrix(Transform2D.Identity);
        if (_inkIndices > 0)
        {
            RenderingServer.CanvasItemAddTriangleArray(c.GetCanvasItem(), _inkIdx.AsSpan(0, _inkIndices), _inkPos.AsSpan(0, _inkVertices),
                _inkCol.AsSpan(0, _inkVertices), ReadOnlySpan<Vector2>.Empty, ReadOnlySpan<int>.Empty, ReadOnlySpan<float>.Empty, default, -1);
        }

        _pass = Pass.Fill;
        _bodyCenter = center;
        _bodyReach = MathF.Max(1f, reach);
    }

    public static void End()
    {
        _pass = Pass.Separate;
        _place = Transform2D.Identity;
        _bending = false;
    }

    /// <summary>Canvas transform of the next parts.</summary>
    public static void Place(CanvasItem c, Transform2D place)
    {
        _place = place;
        if (!Inking) c.DrawSetTransformMatrix(place);
    }

    /// <summary>The next parts follow the curve of the spine, until <see cref="Unbend"/>.</summary>
    public static void Bend(in SpineWarp spine)
    {
        _spine = spine;
        _bending = true;
    }

    public static void Unbend() => _bending = false;

    /// <summary>Frame riding on a bent body: what stands there (eye, belt buckle, cap) moves and turns with the flesh.</summary>
    public static Transform2D On(in SpineWarp spine, Vector2 at)
    {
        var m = spine.Map(new NVec(at.X, at.Y));
        return new Transform2D(spine.AngleAt(at.Y), new Vector2(m.X, m.Y));
    }

    /// <summary>Line between two parts: a deep shade of the part itself, never black.</summary>
    public static Color Seam(Color fill) => fill.Darkened(0.6f).Lerp(Palette.Ink, 0.25f) with { A = 0.85f * fill.A };

    private static Vector2 Bent(Vector2 p)
    {
        if (!_bending) return p;
        var m = _spine.Map(new NVec(p.X, p.Y));
        return new Vector2(m.X, m.Y);
    }

    private static ReadOnlySpan<Vector2> Bent(ReadOnlySpan<Vector2> pts, Span<Vector2> buffer)
    {
        if (!_bending) return pts;
        for (int i = 0; i < pts.Length; i++) buffer[i] = Bent(pts[i]);
        return buffer;
    }

    /// <summary>Light on a point: mostly from where it is in the whole body, so that the parts read as one volume.</summary>
    private static float Lit(Vector2 local, float part)
    {
        if (_pass != Pass.Fill) return part;
        float body = Mathf.Clamp((_place * local - _bodyCenter).Dot(Light) / _bodyReach, -1f, 1f);
        return Mathf.Lerp(part, body, BodyLight);
    }

    private static void CollectLoop(ReadOnlySpan<Vector2> loop, float outline)
    {
        if (outline <= 0f) return;
        int count = InkLoop.VertexCount(loop.Length);
        Span<Vector2> pos = stackalloc Vector2[count];
        // Twice as wide as the visible line: the inner half is covered by the fill.
        InkLoop.Build(Toon.AsNum(loop), outline * 2f, System.Runtime.InteropServices.MemoryMarshal.Cast<Vector2, NVec>(pos));
        var indices = InkLoop.Indices(loop.Length);
        Reserve(count, indices.Length);
        for (int i = 0; i < indices.Length; i++) _inkIdx[_inkIndices++] = _inkVertices + indices[i];
        for (int i = 0; i < count; i++)
        {
            _inkPos[_inkVertices] = _place * pos[i];
            _inkCol[_inkVertices++] = Palette.Ink with { A = i % InkLoop.Columns is 0 or InkLoop.Columns - 1 ? 0f : 1f };
        }
    }

    private static void CollectLimb(ReadOnlySpan<LimbVertex> mesh, int[] indices)
    {
        Reserve(mesh.Length, indices.Length);
        for (int i = 0; i < indices.Length; i++) _inkIdx[_inkIndices++] = _inkVertices + indices[i];
        foreach (ref readonly var v in mesh)
        {
            _inkPos[_inkVertices] = _place * Bent(new Vector2(v.Position.X, v.Position.Y));
            _inkCol[_inkVertices++] = Palette.Ink with { A = v.Alpha };
        }
    }

    private static void Reserve(int vertices, int indices)
    {
        if (_inkVertices + vertices > _inkPos.Length)
        {
            Array.Resize(ref _inkPos, (_inkVertices + vertices) * 2);
            Array.Resize(ref _inkCol, _inkPos.Length);
        }

        if (_inkIndices + indices > _inkIdx.Length) Array.Resize(ref _inkIdx, (_inkIndices + indices) * 2);
    }
}
