using EddyBoomOver.Core.Animation;

namespace EddyBoomOver.Core.Tests.Animation;

public class PoseBlendTests
{
    private static float Step(PoseBlend b, float target, float dt)
    {
        Span<float> o = stackalloc float[1];
        b.Apply([target], o, dt);
        return o[0];
    }

    [Fact]
    public void CP04_Without_a_transition_the_target_is_shown_as_is()
    {
        var b = new PoseBlend(1);
        Assert.Equal(5f, Step(b, 5f, 0.016f));
        Assert.Equal(9f, Step(b, 9f, 0.016f)); // never filtered: no lag
    }

    [Fact]
    public void CP04_A_transition_is_continuous_then_lands_exactly_on_the_target()
    {
        var b = new PoseBlend(1);
        Step(b, 0f, 0.016f);
        b.Start(0.1f);
        float last = 0f;
        for (float t = 0f; t < 0.1f; t += 0.002f)
        {
            float v = Step(b, 100f, 0.002f);
            Assert.InRange(v - last, 0f, 3.2f);
            last = v;
        }

        Assert.Equal(100f, Step(b, 100f, 0.002f));
        Assert.Equal(140f, Step(b, 140f, 0.002f));
    }

    [Fact]
    public void CP04_A_new_transition_starts_from_what_is_displayed()
    {
        var b = new PoseBlend(1);
        Step(b, 0f, 0.016f);
        b.Start(0.1f);
        float shown = Step(b, 100f, 0.04f);
        b.Start(0.1f);
        Assert.Equal(shown, Step(b, -50f, 0.0001f), 0.1f);
    }

    [Fact]
    public void CP04_Result_does_not_depend_on_the_frame_rate()
    {
        float At(int frames)
        {
            var b = new PoseBlend(1);
            Step(b, 0f, 0.01f);
            b.Start(0.2f);
            float v = 0f;
            for (int i = 0; i < frames; i++) v = Step(b, 100f, 0.1f / frames);
            return v;
        }

        Assert.Equal(At(3), At(40), 0.05f);
    }

    [Fact]
    public void CP04_Snap_drops_the_running_transition()
    {
        var b = new PoseBlend(1);
        Step(b, 0f, 0.01f);
        b.Start(0.5f);
        b.Snap();
        Assert.Equal(80f, Step(b, 80f, 0.01f));
    }
}
