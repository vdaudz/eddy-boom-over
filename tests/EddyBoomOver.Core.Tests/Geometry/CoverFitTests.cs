using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tests.Geometry;

public class CoverFitTests
{
    private static readonly Vector2 Image = new(2576f, 1449f);

    [Theory]
    [InlineData(1920f, 1080f, 1f, 0f, 0f)]
    [InlineData(1920f, 1080f, 1.1f, 400f, -400f)]
    [InlineData(1920f, 1440f, 1f, 26f, 26f)]
    [InlineData(2560f, 1080f, 1.03f, -90f, 90f)]
    public void TI06_Image_covers_the_view_and_keeps_its_ratio(float w, float h, float zoom, float ox, float oy)
    {
        var (pos, size) = CoverFit.Place(new Vector2(w, h), Image, zoom, new Vector2(ox, oy));
        Assert.True(pos.X <= 0.01f && pos.Y <= 0.01f, $"pos={pos}");
        Assert.True(pos.X + size.X >= w - 0.01f && pos.Y + size.Y >= h - 0.01f, $"end={pos + size}");
        Assert.Equal(Image.X / Image.Y, size.X / size.Y, 3);
    }

    [Fact]
    public void TI06_Offset_is_kept_when_there_is_room()
    {
        var view = new Vector2(1920f, 1080f);
        var still = CoverFit.Place(view, Image, 1.2f, Vector2.Zero);
        var moved = CoverFit.Place(view, Image, 1.2f, new Vector2(20f, -10f));
        Assert.Equal(20f, moved.Position.X - still.Position.X, 2);
        Assert.Equal(-10f, moved.Position.Y - still.Position.Y, 2);
    }
}
