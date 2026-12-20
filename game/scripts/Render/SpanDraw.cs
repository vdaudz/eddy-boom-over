using Godot;

namespace EddyBoomOver.Game.Render;

/// <summary>
/// Allocation-free polygon calls (spec 011, PF-06). Godot's span overloads have no default values, and for a
/// collection expression <c>[a, b, c]</c> C# prefers the instance overload taking an array (one heap array per call).
/// These distinctly named extensions take spans, so literals and <c>stackalloc</c> buffers stay on the stack.
/// </summary>
public static class SpanDraw
{
    public static void SpanColoredPolygon(this CanvasItem c, ReadOnlySpan<Vector2> points, Color color) =>
        c.DrawColoredPolygon(points, color, ReadOnlySpan<Vector2>.Empty, null);

    public static void SpanPolygon(this CanvasItem c, ReadOnlySpan<Vector2> points, ReadOnlySpan<Color> colors) =>
        c.DrawPolygon(points, colors, ReadOnlySpan<Vector2>.Empty, null);

    public static void SpanPolyline(this CanvasItem c, ReadOnlySpan<Vector2> points, Color color, float width = -1f, bool antialiased = false) =>
        c.DrawPolyline(points, color, width, antialiased);
}
