using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Progress;

public class LifeSystemTests
{
    private static readonly Vector2 Start = new(100f, 500f);

    private static LifeEvent WaitOut(LifeSystem l) => l.Update(LifeSystem.DeathDuration + 0.01f);

    [Fact]
    public void DR01_Kill_removes_a_life_and_records_cause()
    {
        var l = new LifeSystem(Start);
        Assert.True(l.Kill(DeathCause.Explosion));
        Assert.True(l.IsDead);
        Assert.Equal(2, l.Lives);
        Assert.Equal(DeathCause.Explosion, l.LastCause);
    }

    [Fact]
    public void DR02_Respawn_happens_at_checkpoint_in_under_a_second()
    {
        var l = new LifeSystem(Start);
        l.ActivateCheckpoint(0, new Vector2(900f, 400f));
        l.Kill(DeathCause.Toxic);
        Assert.True(LifeSystem.DeathDuration <= 1f);
        Assert.Equal(LifeEvent.None, l.Update(LifeSystem.DeathDuration / 2f));
        Assert.Equal(LifeEvent.Respawned, l.Update(LifeSystem.DeathDuration));
        Assert.False(l.IsDead);
        Assert.Equal(new Vector2(900f, 400f), l.RespawnPoint);
    }

    [Fact]
    public void DR03_Invulnerable_after_respawn_except_environment()
    {
        var l = new LifeSystem(Start);
        l.Kill(DeathCause.Chomped);
        WaitOut(l);
        Assert.True(l.IsInvulnerable);
        Assert.False(l.Kill(DeathCause.Explosion));
        Assert.False(l.Kill(DeathCause.Chomped));
        Assert.True(l.Kill(DeathCause.Toxic));
    }

    [Fact]
    public void DR03_Invulnerability_expires()
    {
        var l = new LifeSystem(Start);
        l.Kill(DeathCause.Chomped);
        WaitOut(l);
        l.Update(LifeSystem.RespawnInvulnerability + 0.01f);
        Assert.False(l.IsInvulnerable);
        Assert.True(l.Kill(DeathCause.Explosion));
    }

    [Fact]
    public void DR04_Checkpoints_never_go_backwards()
    {
        var l = new LifeSystem(Start);
        Assert.True(l.ActivateCheckpoint(1, new Vector2(2000f, 0f)));
        Assert.False(l.ActivateCheckpoint(0, new Vector2(1000f, 0f)));
        Assert.False(l.ActivateCheckpoint(1, new Vector2(2000f, 0f)));
        Assert.Equal(new Vector2(2000f, 0f), l.RespawnPoint);
    }

    [Fact]
    public void DR05_Last_life_lost_means_game_over_and_full_reset()
    {
        var l = new LifeSystem(Start);
        l.ActivateCheckpoint(2, new Vector2(5000f, 0f));
        for (int i = 0; i < 2; i++)
        {
            l.Kill(DeathCause.Fall);
            Assert.Equal(LifeEvent.Respawned, WaitOut(l));
            l.Update(LifeSystem.RespawnInvulnerability + 0.01f);
        }

        l.Kill(DeathCause.Fall);
        Assert.Equal(0, l.Lives);
        Assert.Equal(LifeEvent.GameOver, WaitOut(l));
        Assert.Equal(l.MaxLives, l.Lives);
        Assert.Equal(Start, l.RespawnPoint);
        Assert.Equal(-1, l.CheckpointIndex);
    }

    [Fact]
    public void DR06_Cannot_die_twice_while_dead()
    {
        var l = new LifeSystem(Start);
        l.Kill(DeathCause.Explosion);
        Assert.False(l.Kill(DeathCause.Toxic));
        Assert.Equal(2, l.Lives);
        Assert.Equal(1, l.DeathCount);
    }
}
