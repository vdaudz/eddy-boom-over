using System.Numerics;

namespace EddyBoomOver.Core.Geometry;

/// <summary>Places a picture so that it always covers the whole view (spec 020, TI-06).</summary>
public static class CoverFit
{
    /// <summary>Centered cover fit, enlarged by <paramref name="zoom"/> and moved by <paramref name="offset"/> as far as no edge shows.</summary>
    public static (Vector2 Position, Vector2 Size) Place(Vector2 view, Vector2 image, float zoom, Vector2 offset)
    {
        float scale = MathF.Max(view.X / image.X, view.Y / image.Y) * MathF.Max(1f, zoom);
        var size = image * scale;
        var room = Vector2.Max(Vector2.Zero, (size - view) / 2f);
        return (Vector2.Clamp(offset, -room, room) - room, size);
    }
}
