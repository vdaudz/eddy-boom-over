using System.Numerics;
using EddyBoomOver.Core.Animation;

namespace EddyBoomOver.Core.Tests.Animation;

public class CatGaitTests
{
    private const int Steps = 240;
    private static float Phase(int i) => MathF.Tau * i / Steps;

    private static (float Range, int Top) Bob(float panic, Func<CatPose, float> y)
    {
        float min = float.MaxValue, max = float.MinValue;
        int top = 0;
        for (int i = 0; i < Steps; i++)
        {
            float v = y(CatGait.Move(Phase(i), panic));
            if (v < min) { min = v; top = i; }
            max = MathF.Max(max, v);
        }

        return (max - min, top);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void CP22_The_whole_spine_moves_and_never_all_at_once(float panic)
    {
        var rump = Bob(panic, p => p.Rump.Y);
        var chest = Bob(panic, p => p.Chest.Y);
        var head = Bob(panic, p => p.Head.Y);
        Assert.True(rump.Range > 2f && chest.Range > 2f && head.Range > 2f, $"{rump} {chest} {head}");
        Assert.NotEqual(rump.Top, chest.Top);
        Assert.NotEqual(chest.Top, head.Top);
    }

    [Fact]
    public void CP22_The_gallop_gathers_then_extends()
    {
        float min = float.MaxValue, max = 0f;
        for (int i = 0; i < Steps; i++)
        {
            var p = CatGait.Move(Phase(i), 1f);
            float l = Vector2.Distance(p.Rump, p.Chest);
            min = MathF.Min(min, l);
            max = MathF.Max(max, l);
        }

        Assert.True(max > min * 1.3f, $"{min} .. {max}");
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void CP22_Planted_paws_go_back_with_the_ground_and_none_sinks(float panic)
    {
        float perStep = CatGait.StrideLength(panic) / Steps;
        int planted = 0;
        for (int i = 0; i < Steps; i++)
        {
            var a = CatGait.Move(Phase(i), panic);
            var b = CatGait.Move(Phase(i + 1), panic);
            for (int leg = 0; leg < 4; leg++)
            {
                Assert.True(a.Foot(leg).Y <= 0.01f);
                Assert.True(Vector2.Distance(a.Foot(leg), b.Foot(leg)) < 4f, $"leg {leg} jumps at {i}");
                if (!CatGait.IsPlanted(leg, Phase(i), panic) || !CatGait.IsPlanted(leg, Phase(i + 1), panic)) continue;
                planted++;
                Assert.Equal(-perStep, b.Foot(leg).X - a.Foot(leg).X, perStep * 0.1f);
            }
        }

        Assert.True(planted > 60);
    }

    [Fact]
    public void CP22_Sitting_lowers_the_rump_and_lifts_the_chest()
    {
        var sit = CatGait.Sit(0f);
        Assert.True(sit.Rump.Y > sit.Chest.Y + 8f);
        Assert.True(sit.Head.Y < sit.Chest.Y - 8f);
    }
}
