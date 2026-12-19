using EddyBoomOver.Core.Fx;

namespace EddyBoomOver.Core.Tests.Fx;

public class ScreenShakeTests
{
    [Fact]
    public void VP01_Trauma_is_clamped_and_amplitude_follows_trauma_squared()
    {
        var shake = new ScreenShake(maxOffset: 30f, maxRoll: 0.03f);
        shake.Add(0.5f);
        for (int i = 0; i < 20; i++)
        {
            float bound = 30f * shake.Trauma * shake.Trauma + 0.001f;
            Assert.InRange(shake.Offset.X, -bound, bound);
            Assert.InRange(shake.Offset.Y, -bound, bound);
            shake.Update(1f / 240f);
        }

        shake.Add(5f);
        Assert.Equal(1f, shake.Trauma);
    }

    [Fact]
    public void VP01_Shake_actually_moves_the_camera()
    {
        var shake = new ScreenShake(30f, 0.03f);
        shake.Add(1f);
        float max = 0f;
        for (int i = 0; i < 12; i++)
        {
            shake.Update(1f / 60f);
            max = MathF.Max(max, shake.Offset.Length());
        }

        Assert.True(max > 5f, $"max={max}");
    }

    [Fact]
    public void VP02_Trauma_decays_to_exact_rest()
    {
        var shake = new ScreenShake(30f, 0.03f);
        shake.Add(1f);
        for (int i = 0; i < 120; i++) shake.Update(1f / 60f);
        Assert.Equal(0f, shake.Trauma);
        Assert.Equal(Vector2.Zero, shake.Offset);
        Assert.Equal(0f, shake.Roll);
    }
}

public class HitStopTests
{
    [Fact]
    public void VP03_Freezes_simulation_for_requested_duration()
    {
        var stop = new HitStop();
        Assert.False(stop.Consume(1f / 60f));
        stop.Request(0.05f);
        Assert.True(stop.Consume(1f / 60f));
        Assert.True(stop.Consume(1f / 60f));
        Assert.True(stop.Consume(1f / 60f));
        Assert.False(stop.Consume(1f / 60f));
    }

    [Fact]
    public void VP03_Longest_request_wins_and_is_capped()
    {
        var stop = new HitStop();
        stop.Request(0.08f);
        stop.Request(0.02f);
        Assert.Equal(0.08f, stop.Remaining, 3);
        stop.Request(10f);
        Assert.Equal(HitStop.MaxDuration, stop.Remaining, 3);
    }
}

public class SpringTests
{
    [Fact]
    public void VP04_Kick_oscillates_then_settles()
    {
        var spring = new Spring(stiffness: 420f, damping: 22f);
        spring.Kick(6f);
        float min = 0f, max = 0f;
        for (int i = 0; i < 60; i++)
        {
            spring.Update(1f / 60f);
            min = MathF.Min(min, spring.Value);
            max = MathF.Max(max, spring.Value);
        }

        Assert.True(max > 0.1f && min < -0.01f, $"min={min} max={max}");
        Assert.InRange(spring.Value, -0.01f, 0.01f);
    }

    [Fact]
    public void VP04_Stable_with_large_dt()
    {
        var spring = new Spring(420f, 22f);
        spring.Kick(50f);
        for (int i = 0; i < 20; i++) spring.Update(0.5f);
        Assert.True(float.IsFinite(spring.Value));
        Assert.InRange(spring.Value, -0.05f, 0.05f);
    }
}

public class ParticleSimTests
{
    private static Particle P(float life = 1f) => new() { Life = life, Size = 4f, SizeEnd = 4f };

    [Fact]
    public void VP05_Capacity_is_never_exceeded_and_oldest_is_recycled()
    {
        var sim = new ParticleSim(4);
        for (int i = 0; i < 4; i++) sim.Emit(P() with { Kind = i });
        sim.Emit(P() with { Kind = 99 });
        Assert.Equal(4, sim.Count);
        var kinds = sim.Live.ToArray().Select(p => p.Kind).ToArray();
        Assert.Contains(99, kinds);
        Assert.DoesNotContain(0, kinds);
    }

    [Fact]
    public void VP06_Particle_dies_after_its_life()
    {
        var sim = new ParticleSim(8);
        sim.Emit(P(0.2f));
        sim.Emit(P(1f));
        sim.Update(0.25f);
        Assert.Equal(1, sim.Count);
        sim.Update(1f);
        Assert.Equal(0, sim.Count);
    }

    [Fact]
    public void VP06_Gravity_and_drag_are_integrated()
    {
        var sim = new ParticleSim(8);
        sim.Emit(P() with { Velocity = new Vector2(100f, 0f), Gravity = 1000f });
        sim.Emit(P() with { Velocity = new Vector2(100f, 0f), Drag = 8f });
        for (int i = 0; i < 30; i++) sim.Update(1f / 60f);
        var live = sim.Live;
        Assert.True(live[0].Position.Y > 100f, $"y={live[0].Position.Y}");
        Assert.InRange(live[0].Position.X, 49f, 51f);
        Assert.True(live[1].Position.X < 15f && live[1].Position.X > 0f, $"x={live[1].Position.X}");
        Assert.Equal(0.5f, live[0].T, 2);
    }
}

public class FxQualityTests
{
    [Fact]
    public void VP07_Low_budget_is_lighter_and_disables_glow()
    {
        var low = FxQuality.Low;
        var high = FxQuality.High;
        Assert.True(low.MaxParticles < high.MaxParticles);
        Assert.False(low.Glow);
        Assert.False(low.ScreenFlash);
        Assert.True(high.Glow);
        Assert.Equal(1, low.Scale(1));
        Assert.True(low.Scale(20) < high.Scale(20));
        Assert.Equal(0, low.Scale(0));
    }

    [Theory]
    [InlineData("--fx=low", "arm64", false)]
    [InlineData("--fx=high", "arm64", true)]
    [InlineData("", "arm64", false)]
    [InlineData("", "x86_64", true)]
    public void VP07_Quality_is_selected_from_args_then_architecture(string arg, string arch, bool expectHigh)
    {
        var q = FxQuality.Select(arg.Length > 0 ? [arg] : [], arch);
        Assert.Equal(expectHigh, q.Glow);
    }
}
