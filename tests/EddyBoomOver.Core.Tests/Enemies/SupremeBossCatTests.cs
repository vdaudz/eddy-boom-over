using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Geometry;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Enemies;

/// <summary>Spec 014 — HL-06..HL-12.</summary>
public class SupremeBossCatTests
{
    private const float Dt = 1f / 60f;

    private static BossArenaDef MakeArena() => new(
        BossFeet: new Vector2(8240f, 1500f),
        DefuseButtonFeet: new Vector2(7520f, 1500f),
        ArenaTriggerX: 6850f,
        ExitBarrierX: 8460f,
        MinionSpawnX: 7940f,
        MinionPatrolMinX: 6800f,
        MinionPatrolMaxX: 8000f);

    [Fact]
    public void HL06_Wakes_when_player_enters_arena()
    {
        var boss = new SupremeBossCat(MakeArena());
        Assert.Equal(BossState.Dormant, boss.State);
        Assert.False(boss.ShowHudBar);
        Assert.True(boss.IsExitLocked);

        var r0 = boss.Update(Dt, new Vector2(6700f, 1500f), true, 0);
        Assert.False(r0.WokeUp);
        Assert.Equal(BossState.Dormant, boss.State);

        var r1 = boss.Update(Dt, new Vector2(6900f, 1500f), true, 0);
        Assert.True(r1.WokeUp);
        Assert.Equal(BossState.Active, boss.State);
        Assert.True(boss.ShowHudBar);
        Assert.Equal(SupremeBossCat.CountdownDuration, boss.CountdownRemaining, 0.01f);
    }

    [Fact]
    public void HL07_Spawns_minions_up_to_cap()
    {
        var boss = new SupremeBossCat(MakeArena());
        boss.Update(Dt, new Vector2(7000f, 1500f), true, 0);

        int spawns = 0;
        for (int i = 0; i < 300; i++)
        {
            if (boss.Update(Dt, new Vector2(7000f, 1500f), true, activeMinions: 0).SpawnBombCat) spawns++;
        }

        Assert.True(spawns >= 1, "should spawn at least one minion when below cap");

        int blockedSpawns = 0;
        for (int i = 0; i < 300; i++)
        {
            if (boss.Update(Dt, new Vector2(7000f, 1500f), true, activeMinions: SupremeBossCat.MaxMinions).SpawnBombCat)
                blockedSpawns++;
        }

        Assert.Equal(0, blockedSpawns);
    }

    [Fact]
    public void HL08_Laser_cycle_and_intersection()
    {
        var boss = new SupremeBossCat(MakeArena());
        boss.Update(Dt, new Vector2(7000f, 1500f), true, 0);

        bool sawTelegraph = false, sawFiring = false, sawBackToIdle = false;
        for (int i = 0; i < 420; i++)
        {
            boss.Update(Dt, new Vector2(7000f, 1500f), true, 0);
            if (boss.LaserPhase == BossLaserPhase.Telegraph)
            {
                sawTelegraph = true;
                Assert.Equal(2, boss.ActiveLasers.Length);
            }
            else if (boss.LaserPhase == BossLaserPhase.Firing)
            {
                sawFiring = true;
                Assert.Equal(2, boss.ActiveLasers.Length);
            }
            else if (sawFiring && boss.LaserPhase == BossLaserPhase.Idle)
            {
                sawBackToIdle = true;
                Assert.Equal(0, boss.ActiveLasers.Length);
                break;
            }
        }

        Assert.True(sawTelegraph);
        Assert.True(sawFiring);
        Assert.True(sawBackToIdle);

        var beam = new LaserBeam(new Vector2(0f, 100f), new Vector2(400f, 100f), HalfWidth: 10f);
        Assert.True(beam.Hits(new Aabb(180f, 95f, 40f, 40f)));
        Assert.True(beam.Hits(new Aabb(180f, 108f, 40f, 40f))); // within HalfWidth
        Assert.False(beam.Hits(new Aabb(180f, 130f, 40f, 40f)));
        Assert.False(beam.Hits(new Aabb(450f, 90f, 40f, 40f))); // past end
    }

    [Fact]
    public void HL09_Bomb_hit_makes_boss_vulnerable()
    {
        var boss = new SupremeBossCat(MakeArena());
        boss.Update(Dt, new Vector2(7000f, 1500f), true, 0);

        Assert.True(boss.OnBombHit());
        Assert.Equal(BossState.Vulnerable, boss.State);
        Assert.True(boss.IsButtonArmed);
        Assert.Equal(BossLaserPhase.Idle, boss.LaserPhase);
        Assert.Equal(0, boss.ActiveLasers.Length);
    }

    [Fact]
    public void HL10_Defuse_button_damages_only_when_vulnerable()
    {
        var boss = new SupremeBossCat(MakeArena());
        boss.Update(Dt, new Vector2(7000f, 1500f), true, 0);

        // Ignored while Active.
        Assert.False(boss.PressDefuseButton());
        Assert.Equal(SupremeBossCat.MaxHp, boss.Hp);

        // Drain some time so we can observe the +10s bonus.
        for (int i = 0; i < 60 * 15; i++) boss.Update(Dt, new Vector2(7000f, 1500f), true, 0);
        float before = boss.CountdownRemaining;

        boss.OnBombHit();
        Assert.True(boss.PressDefuseButton());
        Assert.Equal(SupremeBossCat.MaxHp - 1, boss.Hp);
        Assert.Equal(BossState.Hurt, boss.State);
        Assert.Equal(before + SupremeBossCat.DefuseTimeBonus, boss.CountdownRemaining, 0.2f);
        Assert.False(boss.IsButtonArmed);
        Assert.False(boss.PressDefuseButton());
    }

    [Fact]
    public void HL11_Defeat_unlocks_exit()
    {
        var boss = new SupremeBossCat(MakeArena());
        boss.Update(Dt, new Vector2(7000f, 1500f), true, 0);

        for (int hit = 0; hit < SupremeBossCat.MaxHp; hit++)
        {
            boss.OnBombHit();
            Assert.True(boss.PressDefuseButton());
            if (hit < SupremeBossCat.MaxHp - 1)
            {
                for (int i = 0; i < 90; i++) boss.Update(Dt, new Vector2(7000f, 1500f), true, 0);
                Assert.Equal(BossState.Active, boss.State);
            }
        }

        Assert.Equal(0, boss.Hp);
        Assert.Equal(BossState.Defeated, boss.State);
        Assert.False(boss.IsExitLocked);
        Assert.False(boss.ShowHudBar);
        Assert.False(boss.OnBombHit());
    }

    [Fact]
    public void HL12_Timeout_reset_and_death_causes()
    {
        var boss = new SupremeBossCat(MakeArena());
        boss.Update(Dt, new Vector2(7000f, 1500f), true, 0);

        var expired = false;
        for (int i = 0; i < 60 * 65 && !expired; i++)
            expired = boss.Update(Dt, new Vector2(7000f, 1500f), true, 0).CountdownExpired;

        Assert.True(expired);
        Assert.Equal(0f, boss.CountdownRemaining);

        boss.Reset();
        Assert.Equal(BossState.Dormant, boss.State);
        Assert.Equal(SupremeBossCat.MaxHp, boss.Hp);
        Assert.Equal(SupremeBossCat.CountdownDuration, boss.CountdownRemaining, 0.01f);
        Assert.Equal(BossLaserPhase.Idle, boss.LaserPhase);

        Assert.True(DeathCause.Lava.IgnoresInvulnerability());
        Assert.False(DeathCause.Laser.IgnoresInvulnerability());
        Assert.NotEmpty(DeathGags.For(DeathCause.Lava));
        Assert.NotEmpty(DeathGags.For(DeathCause.Laser));
    }
}
