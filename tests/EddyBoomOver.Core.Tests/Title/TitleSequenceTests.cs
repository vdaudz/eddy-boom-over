using EddyBoomOver.Core.Title;

namespace EddyBoomOver.Core.Tests.Title;

public class TitleSequenceTests
{
    private const float Dt = 1f / 60f;

    /// <summary>Runs the sequence and returns how many BOOMs were signalled.</summary>
    private static int Run(TitleSequence s, float seconds)
    {
        int booms = 0;
        for (int i = 0; i < (int)MathF.Round(seconds / Dt); i++)
            if (s.Update(Dt)) booms++;
        return booms;
    }

    [Fact]
    public void TI01_Plays_fuse_boom_title_then_waits()
    {
        var s = new TitleSequence();
        Assert.Equal(TitlePhase.Fuse, s.Phase);
        Run(s, 0.4f);
        Assert.Equal(TitlePhase.Fuse, s.Phase);
        Run(s, 0.2f);
        Assert.Equal(TitlePhase.Boom, s.Phase);
        Run(s, 1.5f);
        Assert.Equal(TitlePhase.Title, s.Phase);
        Run(s, 120f);
        Assert.Equal(TitlePhase.Title, s.Phase);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void TI02_Press_during_the_intro_skips_to_the_title(float at)
    {
        var s = new TitleSequence();
        Run(s, at);
        s.Press();
        Assert.Equal(TitlePhase.Title, s.Phase);
        Run(s, 5f);
        Assert.Equal(TitlePhase.Title, s.Phase);
        Assert.Equal(0f, s.Flash);
    }

    [Fact]
    public void TI03_Press_on_the_title_fades_out_then_is_done()
    {
        var s = new TitleSequence();
        Run(s, 3f);
        s.Press();
        Assert.Equal(TitlePhase.Leaving, s.Phase);
        Run(s, 0.2f);
        Assert.InRange(s.FadeOut, 0.3f, 0.9f);
        s.Press();
        Assert.Equal(TitlePhase.Leaving, s.Phase);
        Run(s, 0.3f);
        Assert.Equal(TitlePhase.Done, s.Phase);
        Assert.Equal(1f, s.FadeOut);
    }

    [Fact]
    public void TI04_Boom_is_signalled_once_and_never_after_a_skip()
    {
        Assert.Equal(1, Run(new TitleSequence(), 10f));
        var skipped = new TitleSequence();
        skipped.Press();
        Assert.Equal(0, Run(skipped, 10f));
    }

    [Fact]
    public void TI05_A_long_frame_skips_neither_the_intro_nor_the_fade()
    {
        var s = new TitleSequence();
        s.Update(5f);
        Assert.Equal(TitlePhase.Fuse, s.Phase);
        s.Press();
        s.Press();
        s.Update(5f);
        Assert.Equal(TitlePhase.Leaving, s.Phase);
    }

    [Fact]
    public void TI06_Zoom_never_goes_below_one()
    {
        var s = new TitleSequence();
        for (int i = 0; i < 60 * 60; i++)
        {
            s.Update(Dt);
            Assert.InRange(s.Zoom, 1f, 1.3f);
        }
    }
}
