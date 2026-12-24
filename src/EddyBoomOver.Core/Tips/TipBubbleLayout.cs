using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tips;

/// <param name="TailX">Where the tail leaves the bottom edge of the box.</param>
public readonly record struct TipBubblePlacement(Aabb Box, float TailX);

/// <summary>Places a speech bubble above an enemy, whole on screen (AS-08). World pixels.</summary>
public static class TipBubbleLayout
{
    public const float TailLength = 34f;
    public const float TailInset = 52f;
    public const float Margin = 30f;
    /// <summary>Kept free at the top of the view: score, boss bar and its hint.</summary>
    public const float HudHeight = 215f;

    public static TipBubblePlacement Place(Vector2 anchor, Vector2 size, Aabb view)
    {
        float x = Clamp(anchor.X - size.X / 2f, view.Left + Margin, view.Right - Margin - size.X);
        float y = Clamp(anchor.Y - TailLength - size.Y, view.Top + HudHeight, view.Bottom - Margin - size.Y);
        var box = new Aabb(x, y, size.X, size.Y);
        return new TipBubblePlacement(box, Clamp(anchor.X, box.Left + TailInset, box.Right - TailInset));
    }

    /// <summary>Unlike Math.Clamp, accepts a range too small to fit (the lower bound wins).</summary>
    private static float Clamp(float v, float min, float max) => MathF.Max(min, MathF.Min(v, max));
}
