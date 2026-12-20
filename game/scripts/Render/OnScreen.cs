using EddyBoomOver.Core.Geometry;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;
using Godot;

namespace EddyBoomOver.Game.Render;

/// <summary>
/// Off-screen culling for animated nodes (spec 011, PF-05): a node outside the camera view skips its
/// per-frame <c>QueueRedraw</c>. Godot already skips rendering it, but rebuilding its draw commands
/// (the <c>_Draw</c> callback) still cost CPU. The view rectangle is computed once per frame.
/// </summary>
public static class OnScreen
{
    /// <summary>Extra world pixels around the view so nodes redraw just before they scroll in.</summary>
    public const float Margin = 160f;

    private static ulong _frame = ulong.MaxValue;
    private static Viewport? _viewport;
    private static Aabb _view;

    /// <summary>World rectangle currently shown by the viewport of <paramref name="item"/> (rendered, interpolated transform).</summary>
    public static Aabb View(CanvasItem item)
    {
        var vp = item.GetViewport();
        ulong frame = Engine.GetProcessFrames();
        if (frame == _frame && vp == _viewport) return _view;
        _frame = frame;
        _viewport = vp;
        var size = vp.GetVisibleRect().Size;
        var canvas = vp.CanvasTransform;
        var center = canvas.AffineInverse() * (size * 0.5f);
        float zoom = canvas.X.Length();
        _view = ViewCull.ViewRect(new System.Numerics.Vector2(center.X, center.Y), new System.Numerics.Vector2(size.X, size.Y), zoom);
        return _view;
    }

    /// <summary>True if <paramref name="localBounds"/> (in the node's local space, unrotated) is in or near the view.</summary>
    public static bool IsVisible(Node2D node, Rect2 localBounds, float margin = Margin)
    {
        var p = node.GlobalPosition + localBounds.Position * node.GlobalScale;
        var s = localBounds.Size * node.GlobalScale.Abs();
        return ViewCull.IsVisible(new Aabb(p.X, p.Y, s.X, s.Y), View(node), margin);
    }

    /// <summary>Requests a redraw only when the node can be seen (PF-05). Returns whether it is visible.</summary>
    public static bool RedrawIfVisible(Node2D node, Rect2 localBounds)
    {
        bool visible = IsVisible(node, localBounds);
        if (visible) node.QueueRedraw();
        return visible;
    }
}
