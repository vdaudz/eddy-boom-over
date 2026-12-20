using EddyBoomOver.Core.Fx;

namespace EddyBoomOver.Core.Tests.Fx;

/// <summary>Spec 011 — PF-15 : un émetteur continu émet au débit, pas au tick.</summary>
public class RateEmitterTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    [InlineData(240)]
    public void PF15_Same_particles_per_second_at_any_tick_rate(int hz)
    {
        var e = new RateEmitter();
        int total = 0;
        for (int i = 0; i < hz * 2; i++) total += e.Step(1f / hz, 60f);
        Assert.InRange(total, 119, 121);
    }

    [Fact]
    public void PF15_Fractional_remainder_carries_over()
    {
        var e = new RateEmitter();
        // 24 per second at 60 Hz = 0.4 per tick: 2 particles every 5 ticks.
        int[] counts = Enumerable.Range(0, 10).Select(_ => e.Step(1f / 60f, 24f)).ToArray();
        Assert.Equal(4, counts.Sum());
        Assert.All(counts, c => Assert.InRange(c, 0, 1));
    }

    [Fact]
    public void PF15_A_long_frame_emits_its_share_and_reset_clears_the_remainder()
    {
        var e = new RateEmitter();
        Assert.Equal(6, e.Step(0.1f, 60f));
        e.Step(0.01f, 60f); // 0.6 pending
        e.Reset();
        Assert.Equal(0, e.Step(0.005f, 60f)); // 0.3 < 1 after reset
    }

    [Fact]
    public void PF15_Zero_or_negative_rate_emits_nothing()
    {
        var e = new RateEmitter();
        Assert.Equal(0, e.Step(1f, 0f));
        Assert.Equal(0, e.Step(1f, -5f));
        Assert.Equal(0, e.Step(-1f, 60f));
    }
}
