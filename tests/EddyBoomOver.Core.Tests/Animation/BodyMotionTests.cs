using EddyBoomOver.Core.Animation;

namespace EddyBoomOver.Core.Tests.Animation;

public class BodyMotionTests
{
    [Fact]
    public void CP20_Hips_then_chest_then_head_all_follow_through()
    {
        var b = new BodyMotion();
        Span<float> half = [0f, 0f, 0f];
        Span<float> max = [0f, 0f, 0f];
        for (int i = 1; i <= 120; i++)
        {
            b.Update(1f / 60f, new Cue(1f, 1f));
            for (int part = 0; part < 3; part++)
            {
                float v = b[part];
                if (half[part] == 0f && v > 0.5f) half[part] = i;
                max[part] = MathF.Max(max[part], v);
            }
        }

        Assert.True(half[0] < half[1] && half[1] < half[2], $"{half[0]} {half[1]} {half[2]}");
        for (int part = 0; part < 3; part++)
        {
            Assert.True(max[part] > 1.05f, $"part {part} max={max[part]}");
            Assert.InRange(b[part], 0.97f, 1.03f);
        }

        Assert.True(half[2] <= 15, "the head must not feel detached");
    }

    [Fact]
    public void CP20_A_long_frame_does_not_blow_up()
    {
        var b = new BodyMotion();
        b.Kick(4f, -5f);
        for (int i = 0; i < 10; i++) b.Update(0.25f, new Cue(i % 2 == 0 ? 1f : -1f, 1.2f));
        Assert.InRange(b.Head, -2.5f, 2.5f);
        Assert.InRange(b.Height, 0.55f, 1.6f);
    }
}
