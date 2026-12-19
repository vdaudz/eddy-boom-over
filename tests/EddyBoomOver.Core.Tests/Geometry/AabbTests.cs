using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tests.Geometry;

public class AabbTests
{
    [Fact]
    public void FromFeet_stands_on_the_point()
    {
        var b = Aabb.FromFeet(new Vector2(100f, 200f), new Vector2(40f, 80f));
        Assert.Equal(80f, b.Left);
        Assert.Equal(120f, b.Top);
        Assert.Equal(200f, b.Bottom);
    }

    [Fact]
    public void Overlap_excludes_touching_edges()
    {
        var a = new Aabb(0f, 0f, 10f, 10f);
        Assert.True(a.Overlaps(new Aabb(5f, 5f, 10f, 10f)));
        Assert.False(a.Overlaps(new Aabb(10f, 0f, 10f, 10f)));
    }

    [Fact]
    public void Distance_is_zero_inside()
    {
        var a = new Aabb(0f, 0f, 10f, 10f);
        Assert.Equal(0f, a.DistanceTo(new Vector2(5f, 5f)));
        Assert.Equal(5f, a.DistanceTo(new Vector2(13f, 14f)), 0.001f);
    }
}
