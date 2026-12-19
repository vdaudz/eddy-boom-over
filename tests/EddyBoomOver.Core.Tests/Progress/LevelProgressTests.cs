using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Progress;

public class LevelProgressTests
{
    [Theory]
    [InlineData(-50f, 0f)]
    [InlineData(100f, 0f)]
    [InlineData(600f, 0.5f)]
    [InlineData(1100f, 1f)]
    [InlineData(5000f, 1f)]
    public void CH05_Ratio_is_clamped(float x, float expected)
    {
        Assert.Equal(expected, LevelProgress.Ratio(x, 100f, 1100f), 0.001f);
    }

    [Fact]
    public void CH05_Best_progress_is_kept()
    {
        var p = new LevelProgress(0f, 1000f);
        p.Update(800f);
        p.Update(200f);
        Assert.Equal(0.2f, p.Current, 0.001f);
        Assert.Equal(0.8f, p.Best, 0.001f);
    }
}
