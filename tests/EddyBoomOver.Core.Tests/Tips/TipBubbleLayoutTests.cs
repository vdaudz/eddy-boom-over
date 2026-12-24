using EddyBoomOver.Core.Geometry;
using EddyBoomOver.Core.Tips;

namespace EddyBoomOver.Core.Tests.Tips;

public class TipBubbleLayoutTests
{
    private static readonly Aabb View = new(0f, 0f, 2400f, 1350f);
    private static readonly Vector2 Size = new(600f, 170f);

    [Fact]
    public void AS08_Bubble_sits_centered_above_the_anchor()
    {
        var p = TipBubbleLayout.Place(new Vector2(1200f, 900f), Size, View);
        Assert.Equal(1200f, p.Box.Center.X, 1);
        Assert.Equal(900f - TipBubbleLayout.TailLength, p.Box.Bottom, 1);
        Assert.Equal(1200f, p.TailX, 1);
    }

    [Theory]
    [InlineData(20f, 900f)]
    [InlineData(2390f, 900f)]
    [InlineData(1200f, 100f)]
    [InlineData(1200f, 1500f)]
    public void AS08_Bubble_stays_whole_on_screen(float x, float y)
    {
        var b = TipBubbleLayout.Place(new Vector2(x, y), Size, View).Box;
        Assert.Equal(Size, b.Size);
        Assert.True(b.Left >= View.Left && b.Right <= View.Right && b.Bottom <= View.Bottom);
        Assert.True(b.Top >= View.Top + TipBubbleLayout.HudHeight);
    }

    [Fact]
    public void AS08_Tail_leans_toward_the_enemy_without_leaving_the_bubble()
    {
        var p = TipBubbleLayout.Place(new Vector2(20f, 900f), Size, View);
        Assert.True(p.TailX < p.Box.Center.X);
        Assert.True(p.TailX >= p.Box.Left + TipBubbleLayout.TailInset);
    }
}
