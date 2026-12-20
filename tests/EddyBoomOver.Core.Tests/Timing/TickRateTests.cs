using System.Numerics;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Player;
using EddyBoomOver.Core.Timing;

namespace EddyBoomOver.Core.Tests.Timing;

/// <summary>Spec 011 — PF-11 / PF-17 : physique 60 Hz partout (forçable), sans changer le ressenti du saut.</summary>
public class TickRateTests
{
    [Fact]
    public void PF17_Physics_runs_at_60_hz_on_pc_and_pi()
    {
        Assert.Equal(60, TickRate.Select([], FxQuality.High));
        Assert.Equal(60, TickRate.Select([], FxQuality.Low));
    }

    [Theory]
    [InlineData("--physics-hz=144", 144)]
    [InlineData("--physics-hz=120", 120)]
    [InlineData("--physics-hz=5", 60)]      // hors bornes : ignoré
    [InlineData("--physics-hz=abc", 60)]    // invalide : ignoré
    public void PF17_Command_line_overrides_the_tick_rate(string arg, int expected)
        => Assert.Equal(expected, TickRate.Select([arg], FxQuality.High));

    [Theory]
    [InlineData(60, 4)]
    [InlineData(120, 8)]
    public void PF11_Catch_up_budget_stays_about_66_ms(int hz, int steps)
        => Assert.Equal(steps, TickRate.MaxStepsPerFrame(hz));

    [Fact]
    public void PF11_Jump_and_double_jump_heights_do_not_depend_on_the_tick_rate()
    {
        var (jump60, dbl60, air60) = Simulate(60);
        var (jump120, dbl120, air120) = Simulate(120);
        Assert.InRange(jump120 / jump60, 0.97f, 1.03f);
        Assert.InRange(dbl120 / dbl60, 0.97f, 1.03f);
        Assert.InRange(air120 / air60, 0.97f, 1.03f);
    }

    /// <summary>Saut tenu depuis le sol plat (y = 0), double saut à l'apex. Renvoie hauteurs (px) et temps en l'air (s).</summary>
    private static (float Jump, float Total, float AirTime) Simulate(int hz)
    {
        float dt = 1f / hz;
        var m = new PlayerMotor();
        float y = 0f, minY = 0f, jumpApex = 0f, t = 0f;
        bool onFloor = true, doubled = false, started = false;
        for (int i = 0; i < hz * 4; i++)
        {
            bool press = i == 0 || (!doubled && started && m.Velocity.Y >= 0f);
            if (press && i > 0) { doubled = true; jumpApex = -minY; }
            var v = m.Step(new PlayerInput(JumpPressed: press, JumpHeld: true), new MotorContext(onFloor), dt);
            y += v.Y * dt;
            started = true;
            if (y >= 0f) { y = 0f; onFloor = true; m.SyncAfterMove(new Vector2(v.X, 0f)); if (i > 0) break; }
            else onFloor = false;
            minY = MathF.Min(minY, y);
            t += dt;
        }

        return (jumpApex, -minY, t);
    }
}

/// <summary>Spec 011 — PF-10 : un état de tick est mélangé entre deux ticks physiques pour le rendu.</summary>
public class TickBlendTests
{
    [Fact]
    public void PF10_Blend_interpolates_between_the_last_two_ticks()
    {
        var b = new TickBlend();
        b.Reset(new Vector2(0f, 0f));
        b.Push(new Vector2(10f, -20f));
        Assert.Equal(new Vector2(5f, -10f), b.At(0.5f));
        Assert.Equal(new Vector2(0f, 0f), b.At(0f));
        Assert.Equal(new Vector2(10f, -20f), b.At(1f));
    }

    [Fact]
    public void PF10_Fraction_is_clamped_and_reset_snaps()
    {
        var b = new TickBlend();
        b.Push(new Vector2(4f, 4f));
        b.Push(new Vector2(8f, 8f));
        Assert.Equal(new Vector2(8f, 8f), b.At(3f));
        Assert.Equal(new Vector2(4f, 4f), b.At(-1f));
        b.Reset(new Vector2(1f, 2f));
        Assert.Equal(new Vector2(1f, 2f), b.At(0.3f));
    }
}
