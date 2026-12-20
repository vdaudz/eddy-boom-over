using System.Numerics;

namespace EddyBoomOver.Core.Geometry;

/// <summary>Camera visibility tests used to skip work for off-screen nodes (spec 011, PF-04).</summary>
public static class ViewCull
{
    /// <summary>World rectangle shown by a camera centered on <paramref name="center"/>.</summary>
    public static Aabb ViewRect(Vector2 center, Vector2 screenSize, float zoom)
    {
        if (zoom <= 0f || float.IsNaN(zoom))
            return new Aabb(float.MinValue / 4f, float.MinValue / 4f, float.MaxValue / 2f, float.MaxValue / 2f);
        return Aabb.FromCenter(center, screenSize / zoom);
    }

    /// <summary>True if <paramref name="box"/> overlaps the view grown by <paramref name="margin"/> on every side.</summary>
    public static bool IsVisible(Aabb box, Aabb view, float margin = 0f) =>
        box.Overlaps(margin > 0f ? view.Inflate(margin) : view);
}
