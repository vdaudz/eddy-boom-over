using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tests.Geometry;

public class ViewCullTests
{
    // 1920x1080 screen at zoom 0.8 shows 2400x1350 world pixels around the camera center.
    private static readonly Vector2 Screen = new(1920f, 1080f);

    [Fact]
    public void PF04_View_rect_accounts_for_zoom()
    {
        var view = ViewCull.ViewRect(new Vector2(1000f, 500f), Screen, zoom: 0.8f);
        Assert.Equal(-200f, view.Left, 3);
        Assert.Equal(2200f, view.Right, 3);
        Assert.Equal(-175f, view.Top, 3);
        Assert.Equal(1175f, view.Bottom, 3);
    }

    [Fact]
    public void PF04_Box_inside_or_overlapping_the_view_is_visible()
    {
        var view = ViewCull.ViewRect(new Vector2(1000f, 500f), Screen, 0.8f);
        Assert.True(ViewCull.IsVisible(new Aabb(900f, 400f, 50f, 50f), view));
        Assert.True(ViewCull.IsVisible(new Aabb(2150f, 400f, 100f, 50f), view)); // straddles right edge
    }

    [Fact]
    public void PF04_Box_far_outside_the_view_is_culled()
    {
        var view = ViewCull.ViewRect(new Vector2(1000f, 500f), Screen, 0.8f);
        Assert.False(ViewCull.IsVisible(new Aabb(3000f, 400f, 100f, 100f), view));
        Assert.False(ViewCull.IsVisible(new Aabb(900f, 2000f, 100f, 100f), view));
    }

    [Fact]
    public void PF04_Margin_keeps_nearby_boxes_alive()
    {
        var view = ViewCull.ViewRect(new Vector2(1000f, 500f), Screen, 0.8f);
        var justOutside = new Aabb(2250f, 400f, 50f, 50f);
        Assert.False(ViewCull.IsVisible(justOutside, view));
        Assert.True(ViewCull.IsVisible(justOutside, view, margin: 100f));
    }

    [Fact]
    public void PF04_Degenerate_zoom_never_culls()
    {
        var view = ViewCull.ViewRect(Vector2.Zero, Screen, zoom: 0f);
        Assert.True(ViewCull.IsVisible(new Aabb(1e6f, 1e6f, 1f, 1f), view));
    }
}
