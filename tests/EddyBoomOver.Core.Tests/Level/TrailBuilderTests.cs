using EddyBoomOver.Core.Level;

namespace EddyBoomOver.Core.Tests.Level;

public class TrailBuilderTests
{
    [Fact]
    public void VS09_Line_is_evenly_spaced_and_includes_ends()
    {
        var pts = TrailBuilder.Line(new(0f, 0f), new(300f, 0f), 4).ToList();
        Assert.Equal([new(0f, 0f), new(100f, 0f), new(200f, 0f), new(300f, 0f)], pts);
    }

    [Fact]
    public void VS09_Arc_peaks_in_the_middle()
    {
        var pts = TrailBuilder.Arc(new(0f, 100f), new(400f, 100f), 80f, 5).ToList();
        Assert.Equal(100f, pts[0].Y, 0.01f);
        Assert.Equal(20f, pts[2].Y, 0.01f);
        Assert.Equal(100f, pts[4].Y, 0.01f);
    }

    [Fact]
    public void VS09_Degenerate_counts()
    {
        Assert.Empty(TrailBuilder.Line(Vector2.Zero, Vector2.One, 0));
        Assert.Single(TrailBuilder.Arc(Vector2.Zero, Vector2.One, 10f, 1));
    }
}
