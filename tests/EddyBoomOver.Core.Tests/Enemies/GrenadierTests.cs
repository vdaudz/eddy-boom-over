using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Enemies;

/// <summary>Spec 013: grenadiers and returnable grenades.</summary>
public class GrenadierTests
{
    private const float Dt = 1f / 120f;

    private static float TimeUntil(Grenadier g, GrenadierEvent ev, Vector2 player, bool alive = true, bool ready = true, float limit = 6f)
    {
        for (float t = 0f; t < limit; t += Dt)
            if (g.Update(Dt, player, alive, ready) == ev) return t;
        return float.PositiveInfinity;
    }

    [Fact]
    public void GR01_Aims_then_throws_when_the_player_is_in_range()
    {
        var g = new Grenadier(Vector2.Zero);
        var player = new Vector2(-500f, 0f);
        TimeUntil(g, GrenadierEvent.Aim, player);
        Assert.Equal(-1, g.Facing);
        Assert.InRange(TimeUntil(g, GrenadierEvent.Throw, player), 0.65f, 0.75f);
    }

    [Theory]
    [InlineData(-901f, 0f, true)]
    [InlineData(0f, 521f, true)]
    [InlineData(-300f, 0f, false)]
    public void GR01_Stays_idle_out_of_range_or_when_the_player_is_dead(float x, float y, bool alive) =>
        Assert.Equal(float.PositiveInfinity, TimeUntil(new Grenadier(Vector2.Zero), GrenadierEvent.Aim, new Vector2(x, y), alive));

    [Theory]
    [InlineData(-800f, 0f)]
    [InlineData(400f, 200f)]
    [InlineData(-200f, -300f)]
    public void GR02_Throw_lands_on_the_player(float x, float y)
    {
        var g = new Grenadier(Vector2.Zero);
        var player = new Vector2(x, y);
        g.Update(Dt, player, true, true);
        var from = g.Hand;
        var v = g.LaunchVelocity(player);
        float t = (player.X - from.X) / v.X;
        float landY = from.Y + v.Y * t + 0.5f * Grenade.Gravity * t * t;
        Assert.InRange(t, 0.1f, 1.3f);
        Assert.InRange(landY - player.Y, -30f, 1f);
    }

    [Fact]
    public void GR07_Bat_stuns_and_blast_destroys()
    {
        var g = new Grenadier(Vector2.Zero);
        var player = new Vector2(-100f, 0f);
        Assert.True(g.Stun());
        Assert.InRange(TimeUntil(g, GrenadierEvent.Aim, player), 2.4f, 4f);
        Assert.True(g.Destroy());
        Assert.False(g.Destroy());
        Assert.False(g.Stun());
        Assert.Equal(float.PositiveInfinity, TimeUntil(g, GrenadierEvent.Throw, player));
    }

    [Fact]
    public void GR08_Waits_while_its_grenade_is_still_live() =>
        Assert.Equal(float.PositiveInfinity, TimeUntil(new Grenadier(Vector2.Zero), GrenadierEvent.Aim, new Vector2(-300f, 0f), ready: false));

    [Fact]
    public void GR09_Respawn_calms_survivors_only()
    {
        var a = new Grenadier(Vector2.Zero);
        TimeUntil(a, GrenadierEvent.Aim, new Vector2(-300f, 0f));
        a.ResetAfterRespawn();
        Assert.Equal(GrenadierState.Idle, a.State);
        var b = new Grenadier(Vector2.Zero);
        b.Destroy();
        b.ResetAfterRespawn();
        Assert.Equal(GrenadierState.Destroyed, b.State);
    }

    [Fact]
    public void GR10_Return_to_sender_scores_75()
    {
        var t = new Tally(0, 0, 0);
        t.RegisterReturn();
        Assert.Equal(1, t.GrenadesReturned);
        Assert.Equal(75, t.Score);
    }
}

public class GrenadeTests
{
    private static Grenade Live()
    {
        var g = new Grenade();
        g.Throw(new Vector2(0f, -40f), new Vector2(-300f, -300f));
        return g;
    }

    [Fact]
    public void GR03_Explodes_only_when_the_fuse_ends()
    {
        var g = Live();
        Assert.False(g.NotifyImpact());
        Assert.False(g.Update(2.3f));
        Assert.True(g.Update(0.2f));
        Assert.Equal(GrenadeState.Exploded, g.State);
        Assert.False(g.Update(1f));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void GR04_Bat_sends_it_in_the_swing_direction_once(int dir)
    {
        var g = Live();
        Assert.True(g.TryBat(dir, null));
        Assert.Equal(dir, MathF.Sign(g.Velocity.X));
        Assert.True(g.Velocity.Y < 0f);
        Assert.False(g.TryBat(-dir, null));
        Assert.False(new Grenade().TryBat(1, null));
    }

    [Fact]
    public void GR05_Batted_grenade_flies_back_to_the_thrower()
    {
        var g = Live();
        var target = new Vector2(700f, -120f);
        g.TryBat(1, target);
        float t = target.X / g.Velocity.X;
        float y = -40f + g.Velocity.Y * t + 0.5f * Grenade.Gravity * t * t;
        Assert.InRange(y - target.Y, -1f, 1f);
        Assert.True(t < g.FuseRemaining, "arrives before the fuse ends");
    }

    [Theory]
    [InlineData(-300f)]
    [InlineData(1200f)]
    public void GR05_No_aim_assist_behind_or_too_far(float x)
    {
        var plain = Live();
        plain.TryBat(1, null);
        var g = Live();
        g.TryBat(1, new Vector2(x, -40f));
        Assert.Equal(plain.Velocity, g.Velocity);
    }

    [Fact]
    public void GR06_Batted_grenade_explodes_on_impact()
    {
        var g = Live();
        g.TryBat(1, null);
        Assert.False(g.NotifyImpact(), "grace right after the hit");
        g.Update(0.1f);
        Assert.True(g.NotifyImpact());
        Assert.Equal(GrenadeState.Exploded, g.State);
    }

    [Fact]
    public void GR09_Clear_removes_the_grenade()
    {
        var g = Live();
        g.Clear();
        Assert.False(g.IsLive);
        Assert.False(g.Update(9f));
    }

    [Fact]
    public void GR02_Ballistics_reaches_the_target()
    {
        var v = Ballistics.Solve(new Vector2(10f, 20f), new Vector2(310f, -80f), 0.8f, 1800f);
        Assert.Equal(310f, 10f + v.X * 0.8f, 2);
        Assert.Equal(-80f, 20f + v.Y * 0.8f + 0.5f * 1800f * 0.64f, 2);
    }
}
