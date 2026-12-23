using System.Numerics;
using EddyBoomOver.Core.Animation;

namespace EddyBoomOver.Core.Tests.Animation;

public class FollowThroughTests
{
    private static FollowThrough New() => new(frequency: 4f, damping: 0.35f, gain: 0.02f, max: 8f);

    [Fact]
    public void CP08_It_trails_behind_overshoots_when_the_body_stops_then_rests()
    {
        var f = New();
        f.Update(1f / 60f, new Vector2(400f, 0f));
        Assert.InRange(f.Offset.X, -4f, -0.001f); // starts late, on the opposite side of the motion
        for (int i = 0; i < 60; i++) f.Update(1f / 60f, new Vector2(400f, 0f));
        Assert.Equal(-8f, f.Offset.X, 0.5f);

        float max = -8f;
        for (int i = 0; i < 60; i++)
        {
            f.Update(1f / 60f, Vector2.Zero);
            max = MathF.Max(max, f.Offset.X);
        }

        Assert.True(max > 1f, $"overshoot={max}");
        Assert.InRange(f.Offset.X, -0.1f, 0.1f);
    }

    [Fact]
    public void CP08_It_stays_bounded_even_with_absurd_speeds_or_long_frames()
    {
        var f = New();
        for (int i = 0; i < 200; i++)
        {
            f.Update(i % 7 == 0 ? 0.5f : 0.016f, new Vector2(i % 2 == 0 ? 1e6f : -1e6f, 1e6f));
            Assert.True(f.Offset.Length() <= 8f * 1.5f + 0.001f, $"{f.Offset}");
        }
    }

    [Fact]
    public void CP08_Same_motion_at_30_60_and_144_fps()
    {
        float At(int fps)
        {
            var f = New();
            for (int i = 0; i < fps / 2; i++) f.Update(1f / fps, new Vector2(400f, -200f));
            for (int i = 0; i < fps / 6; i++) f.Update(1f / fps, Vector2.Zero);
            return f.Offset.X;
        }

        Assert.Equal(At(60), At(30), 0.05f);
        Assert.Equal(At(60), At(144), 0.05f);
    }

    [Fact]
    public void CP08_Reset_puts_it_at_rest()
    {
        var f = New();
        for (int i = 0; i < 30; i++) f.Update(1f / 60f, new Vector2(400f, 0f));
        f.Reset();
        Assert.Equal(Vector2.Zero, f.Offset);
    }
}
