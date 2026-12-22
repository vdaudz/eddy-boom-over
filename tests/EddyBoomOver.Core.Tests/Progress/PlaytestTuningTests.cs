using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Progress;

/// <summary>Spec 015 — level 2 playtest balancing.</summary>
public class PlaytestTuningTests
{
    private const float Dt = 1f / 60f;
    private static readonly Vector2 FarAway = new(99999f, 0f);

    [Fact]
    public void PT01_Contact_lights_fuse_but_never_explodes()
    {
        var cat = new BombCat(new Vector2(500f, 0f), 400f, 600f);
        Assert.Equal(BombCatEvent.FuseLit, cat.NotifyPlayerContact());
        Assert.Equal(BombCatState.FuseLit, cat.State);
        Assert.Equal(cat.Tuning.FuseDuration, cat.FuseRemaining);

        // Touching again while lit: nothing happens, the countdown keeps running.
        cat.Update(1f, FarAway, true);
        Assert.Equal(BombCatEvent.None, cat.NotifyPlayerContact());
        Assert.Equal(BombCatState.FuseLit, cat.State);
        Assert.True(cat.FuseRemaining < cat.Tuning.FuseDuration);

        // Only the end of the countdown explodes it.
        BombCatEvent ev = BombCatEvent.None;
        for (int i = 0; i < 400 && ev != BombCatEvent.Exploded; i++) ev = cat.Update(Dt, FarAway, true);
        Assert.Equal(BombCatEvent.Exploded, ev);
        Assert.Equal(BombCatEvent.None, cat.NotifyPlayerContact());
    }

    [Fact]
    public void PT02_Fuse_seconds_left_counts_down()
    {
        var cat = new BombCat(new Vector2(500f, 0f), 400f, 600f);
        Assert.Equal(0, cat.FuseSecondsLeft);
        cat.NotifyPlayerContact();
        Assert.Equal(3, cat.FuseSecondsLeft);
        cat.Update(1.2f, FarAway, true);
        Assert.Equal(2, cat.FuseSecondsLeft);
        cat.Update(1.0f, FarAway, true);
        Assert.Equal(1, cat.FuseSecondsLeft);
        cat.TryBat(1);
        Assert.Equal(1, cat.FuseSecondsLeft);
        cat.Explode();
        Assert.Equal(0, cat.FuseSecondsLeft);
    }

    [Fact]
    public void PT03_Buff_cat_is_slower()
    {
        var t = BuffCatTuning.Default;
        Assert.Equal(70f, t.PatrolSpeed);
        Assert.Equal(270f, t.ChargeSpeed);
        Assert.Equal(0.85f, t.FlexDuration);
    }

    [Fact]
    public void PT04_Tacocat_grants_extra_life_above_max()
    {
        var l = new LifeSystem(Vector2.Zero);
        Assert.True(l.GainLife());
        Assert.Equal(4, l.Lives);
        while (l.GainLife()) { }
        Assert.Equal(LifeSystem.MaxBonusLives, l.Lives);
        Assert.False(l.GainLife());

        // Game over still resets to the base 3 lives.
        for (int i = 0; i < LifeSystem.MaxBonusLives; i++)
        {
            l.Kill(DeathCause.Fall);
            l.Update(LifeSystem.DeathDuration + 0.01f);
        }
        Assert.Equal(LifeSystem.DefaultMaxLives, l.Lives);
    }

    [Fact]
    public void PT05_Hearts_grow_beyond_max()
    {
        Assert.Equal([true, true, true, true, true], HudFormatter.Hearts(5, 3));
        Assert.Equal([true, false, false], HudFormatter.Hearts(1, 3));
    }

    [Fact]
    public void PT06_Boss_hint_explains_the_fight()
    {
        Assert.Contains("BATTE", HudFormatter.BossHint(BossState.Active));
        Assert.Contains("BATTE", HudFormatter.BossHint(BossState.Hurt));
        Assert.Contains("DEFUSE", HudFormatter.BossHint(BossState.Vulnerable));
        Assert.Equal("", HudFormatter.BossHint(BossState.Dormant));
        Assert.Equal("", HudFormatter.BossHint(BossState.Defeated));
    }
}
