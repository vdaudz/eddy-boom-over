using EddyBoomOver.Core.Enemies;

namespace EddyBoomOver.Core.Tests.Enemies;

public class BombCatTests
{
    private const float Dt = 1f / 60f;
    private static readonly Vector2 FarAway = new(99999f, 0f);

    private static BombCat NewCat() => new(new Vector2(500f, 0f), 400f, 600f);

    [Fact]
    public void CB04_Patrol_turns_around_at_bounds()
    {
        var cat = NewCat();
        Assert.True(cat.DesiredVelocityX > 0f);
        cat.SyncPosition(new Vector2(601f, 0f));
        cat.Update(Dt, FarAway, true);
        Assert.True(cat.DesiredVelocityX < 0f);
        cat.SyncPosition(new Vector2(399f, 0f));
        cat.Update(Dt, FarAway, true);
        Assert.True(cat.DesiredVelocityX > 0f);
    }

    [Fact]
    public void CB05_Fuse_lights_when_player_is_near_and_cat_chases()
    {
        var cat = NewCat();
        var ev = cat.Update(Dt, new Vector2(300f, 0f), playerAlive: true); // 200 px away
        Assert.Equal(BombCatEvent.FuseLit, ev);
        Assert.Equal(BombCatState.FuseLit, cat.State);
        cat.Update(Dt, new Vector2(300f, 0f), true);
        Assert.Equal(-cat.Tuning.ChaseSpeed, cat.DesiredVelocityX);
    }

    [Fact]
    public void CB05_Dead_player_does_not_light_the_fuse()
    {
        var cat = NewCat();
        cat.Update(Dt, new Vector2(510f, 0f), playerAlive: false);
        Assert.Equal(BombCatState.Patrolling, cat.State);
    }

    [Fact]
    public void CB05_Chasing_cat_stops_at_its_patrol_bound()
    {
        var cat = NewCat();
        cat.Update(Dt, new Vector2(300f, 0f), true);
        cat.SyncPosition(new Vector2(400f, 0f));
        cat.Update(Dt, new Vector2(300f, 0f), true);
        Assert.Equal(0f, cat.DesiredVelocityX);
    }

    [Fact]
    public void CB06_Fuse_expiry_explodes()
    {
        var cat = NewCat();
        var player = new Vector2(450f, 0f);
        cat.Update(Dt, player, true);
        BombCatEvent last = BombCatEvent.None;
        for (float t = 0; t < cat.Tuning.FuseDuration + 0.1f; t += Dt)
        {
            var ev = cat.Update(Dt, player, true);
            if (ev != BombCatEvent.None) last = ev;
        }

        Assert.Equal(BombCatEvent.Exploded, last);
        Assert.Equal(BombCatState.Exploded, cat.State);
    }

    [Fact]
    public void CB07_Batted_cat_flies_in_swing_direction_and_explodes_on_impact()
    {
        var cat = NewCat();
        Assert.True(cat.TryBat(-1));
        Assert.Equal(BombCatState.Batted, cat.State);
        Assert.True(cat.LaunchVelocity.X < 0f);
        Assert.True(cat.LaunchVelocity.Y < 0f, "arcs upward");
        Assert.False(cat.NotifyImpact(), "grace period right after the hit");
        cat.Update(0.1f, FarAway, true);
        Assert.True(cat.NotifyImpact());
        Assert.Equal(BombCatState.Exploded, cat.State);
    }

    [Fact]
    public void CB07_Unlit_batted_cat_gets_a_short_fuse()
    {
        var cat = NewCat();
        cat.TryBat(1);
        Assert.Equal(cat.Tuning.BattedFuse, cat.FuseRemaining, 0.001f);
    }

    [Fact]
    public void CB09_Defused_or_exploded_cats_are_inert()
    {
        var defused = NewCat();
        Assert.True(defused.Defuse());
        Assert.False(defused.TryBat(1));
        Assert.False(defused.Explode());
        Assert.False(defused.IsDangerousOnContact);

        var exploded = NewCat();
        exploded.Explode();
        Assert.False(exploded.TryBat(1));
        Assert.False(exploded.Defuse());
        Assert.False(exploded.Explode());
    }

    [Fact]
    public void CB15_Player_death_resets_armed_cats_to_spawn()
    {
        var cat = NewCat();
        cat.Update(Dt, new Vector2(450f, 0f), true);
        cat.SyncPosition(new Vector2(420f, 0f));
        Assert.True(cat.ResetIfArmed());
        Assert.Equal(BombCatState.Patrolling, cat.State);
        Assert.Equal(cat.Spawn, cat.Position);

        var exploded = NewCat();
        exploded.Explode();
        Assert.False(exploded.ResetIfArmed());
        Assert.Equal(BombCatState.Exploded, exploded.State);
    }

    [Fact]
    public void Invalid_patrol_bounds_throw()
    {
        Assert.Throws<ArgumentException>(() => new BombCat(Vector2.Zero, 10f, 0f));
    }
}
