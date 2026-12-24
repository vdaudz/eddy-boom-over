using EddyBoomOver.Core.Animation;

namespace EddyBoomOver.Core.Tests.Animation;

public class SquashStretchTests
{
    [Fact]
    public void CP19_The_volume_is_constant_and_the_shape_stays_bounded()
    {
        var s = new SquashStretch();
        s.Kick(-60f);
        for (int i = 0; i < 120; i++)
        {
            s.Update(1f / 60f, i < 60 ? 1.3f : 0.8f);
            Assert.Equal(1f, s.Height * s.Width, 1e-4f);
            Assert.InRange(s.Height, 0.55f, 1.6f);
        }
    }

    [Fact]
    public void CP19_A_landing_squashes_overshoots_then_rests()
    {
        var s = new SquashStretch();
        s.Kick(-6f);
        float min = 1f, max = 1f;
        for (int i = 0; i < 60; i++)
        {
            s.Update(1f / 60f, 1f);
            min = MathF.Min(min, s.Height);
            max = MathF.Max(max, s.Height);
        }

        Assert.True(min < 0.9f, $"min={min}");
        Assert.True(max > 1.02f, $"max={max}");
        Assert.InRange(s.Height, 0.99f, 1.01f);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(144)]
    public void CP19_Same_motion_at_any_frame_rate(int fps)
    {
        float At(int rate)
        {
            var s = new SquashStretch();
            s.Kick(-5f);
            for (int i = 0; i < rate / 6; i++) s.Update(1f / rate, 1.1f);
            return s.Height;
        }

        Assert.Equal(At(60), At(fps), 0.01f);
    }
}
