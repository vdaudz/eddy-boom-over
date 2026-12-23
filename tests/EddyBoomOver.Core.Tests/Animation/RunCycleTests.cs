using System.Numerics;
using EddyBoomOver.Core.Animation;

namespace EddyBoomOver.Core.Tests.Animation;

public class RunCycleTests
{
    [Fact]
    public void CP05_The_planted_foot_moves_back_as_fast_as_the_body_moves_forward()
    {
        const float travel = 1f; // px between samples
        float phase = 0.02f;
        int planted = 0;
        while (RunCycle.IsPlanted(phase + RunCycle.PhasePerPixel * travel))
        {
            float next = phase + RunCycle.PhasePerPixel * travel;
            var a = RunCycle.Foot(phase).Offset;
            var b = RunCycle.Foot(next).Offset;
            Assert.InRange(a.X - b.X, travel * 0.9f, travel * 1.1f);
            Assert.Equal(0f, b.Y);
            phase = next;
            planted++;
        }

        Assert.True(planted > 25, $"planted for {planted} px");
    }

    [Fact]
    public void CP05_The_foot_path_is_continuous_over_the_whole_cycle_and_lifts_off()
    {
        const int n = 720;
        var last = RunCycle.Foot(MathF.Tau * (n - 1) / n);
        float top = 0f;
        for (int i = 0; i < n; i++)
        {
            var f = RunCycle.Foot(MathF.Tau * i / n);
            Assert.True(Vector2.Distance(f.Offset, last.Offset) < 1f, $"jump at {i}: {last.Offset} -> {f.Offset}");
            Assert.True(MathF.Abs(f.Tilt - last.Tilt) < 0.06f, $"tilt jump at {i}");
            top = MathF.Min(top, f.Offset.Y);
            last = f;
        }

        Assert.InRange(top, -24f, -10f);
    }

    [Fact]
    public void CP05_Negative_and_large_phases_wrap()
    {
        var a = RunCycle.Foot(1.3f).Offset;
        Assert.True(Vector2.Distance(a, RunCycle.Foot(1.3f - MathF.Tau).Offset) < 0.01f);
        Assert.True(Vector2.Distance(a, RunCycle.Foot(1.3f + 40f * MathF.Tau).Offset) < 0.05f);
    }
}
