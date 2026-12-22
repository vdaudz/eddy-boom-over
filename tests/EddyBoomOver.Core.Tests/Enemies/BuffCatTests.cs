using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Enemies;

/// <summary>Spec 013 — BC-xx.</summary>
public class BuffCatTests
{
    private const float Dt = 1f / 60f;

    [Fact]
    public void BC01_Patrols_and_turns_at_bounds()
    {
        var cat = new BuffCat(new Vector2(500f, 1500f), 400f, 600f);
        Assert.Equal(BuffCatState.Patrolling, cat.State);
        Assert.Equal(1, cat.Direction);
        Assert.True(cat.DesiredVelocityX > 0f);

        cat.SyncPosition(new Vector2(600f, 1500f));
        cat.Update(Dt, new Vector2(2000f, 1500f), true);
        Assert.Equal(-1, cat.Direction);
        Assert.True(cat.DesiredVelocityX < 0f);

        cat.SyncPosition(new Vector2(400f, 1500f));
        cat.Update(Dt, new Vector2(2000f, 1500f), true);
        Assert.Equal(1, cat.Direction);
    }

    [Fact]
    public void BC02_Detects_player_and_enters_flexing()
    {
        var cat = new BuffCat(new Vector2(500f, 1500f), 300f, 700f);

        // Too high vertically: ignored.
        var evHigh = cat.Update(Dt, new Vector2(450f, 1200f), true);
        Assert.Equal(BuffCatEvent.None, evHigh);
        Assert.Equal(BuffCatState.Patrolling, cat.State);

        // Within range on left side: faces left and starts flexing.
        var ev = cat.Update(Dt, new Vector2(250f, 1500f), true);
        Assert.Equal(BuffCatEvent.FlexStarted, ev);
        Assert.Equal(BuffCatState.Flexing, cat.State);
        Assert.Equal(-1, cat.Direction);
        Assert.Equal(0f, cat.DesiredVelocityX);
        Assert.False(cat.IsLethal);
    }

    [Fact]
    public void BC03_Charges_lethally_then_recovers()
    {
        var cat = new BuffCat(new Vector2(500f, 1500f), 200f, 800f);
        cat.Update(Dt, new Vector2(700f, 1500f), true);
        Assert.Equal(BuffCatState.Flexing, cat.State);

        BuffCatEvent ev = BuffCatEvent.None;
        for (int i = 0; i < 60 && ev != BuffCatEvent.ChargeStarted; i++)
            ev = cat.Update(Dt, new Vector2(700f, 1500f), true);

        Assert.Equal(BuffCatEvent.ChargeStarted, ev);
        Assert.Equal(BuffCatState.Charging, cat.State);
        Assert.True(cat.IsLethal);
        Assert.Equal(cat.Tuning.ChargeSpeed, cat.DesiredVelocityX);

        // Hits right bound -> Recovering.
        cat.SyncPosition(new Vector2(800f, 1500f));
        cat.Update(Dt, new Vector2(900f, 1500f), true);
        Assert.Equal(BuffCatState.Recovering, cat.State);
        Assert.False(cat.IsLethal);

        // Recovers back to Patrolling.
        for (int i = 0; i < 90; i++) cat.Update(Dt, new Vector2(2000f, 1500f), true);
        Assert.Equal(BuffCatState.Patrolling, cat.State);
    }

    [Fact]
    public void BC04_Bat_clangs_off_abs_and_triggers_recoil()
    {
        var cat = new BuffCat(new Vector2(500f, 1500f), 200f, 800f);
        cat.Update(Dt, new Vector2(700f, 1500f), true);
        int flexTicks = (int)MathF.Ceiling(cat.Tuning.FlexDuration / Dt) + 5;
        for (int i = 0; i < flexTicks; i++) cat.Update(Dt, new Vector2(700f, 1500f), true);
        Assert.Equal(BuffCatState.Charging, cat.State);

        var ev = cat.OnBatHit(swingDir: 1);
        Assert.Equal(BuffCatEvent.BatClanged, ev);
        Assert.True(cat.IsAlive);
        Assert.Equal(BuffCatState.Recovering, cat.State);
        Assert.Equal(-1, cat.Direction);
        Assert.False(cat.IsLethal);
    }

    [Fact]
    public void BC05_Blocks_side_and_dazes_on_stomp()
    {
        var cat = new BuffCat(new Vector2(500f, 1500f), 300f, 700f);
        Assert.True(cat.IsBlocking);
        Assert.True(cat.ConsumeShove());
        Assert.False(cat.ShoveReady);
        Assert.False(cat.ConsumeShove());

        cat.Update(cat.Tuning.ShoveCooldown + 0.05f, new Vector2(2000f, 1500f), true);
        Assert.True(cat.ShoveReady);

        var ev = cat.OnStomped();
        Assert.Equal(BuffCatEvent.Stomped, ev);
        Assert.Equal(BuffCatState.Dazed, cat.State);
        Assert.False(cat.IsBlocking);
        Assert.False(cat.IsLethal);

        for (int i = 0; i < 100; i++) cat.Update(Dt, new Vector2(2000f, 1500f), true);
        Assert.Equal(BuffCatState.Patrolling, cat.State);
    }

    [Fact]
    public void BC06_Blast_defeats_buff_cat()
    {
        var cat = new BuffCat(new Vector2(500f, 1500f), 300f, 700f);
        Assert.True(cat.DefeatByBlast());
        Assert.Equal(BuffCatState.Defeated, cat.State);
        Assert.False(cat.IsAlive);
        Assert.False(cat.IsLethal);
        Assert.False(cat.IsBlocking);
        Assert.False(cat.DefeatByBlast());
        Assert.Equal(BuffCatEvent.None, cat.OnBatHit(1));
        Assert.Equal(BuffCatEvent.None, cat.OnStomped());
    }

    [Fact]
    public void BC07_ResetToSpawn_does_not_resurrect_defeated()
    {
        var alive = new BuffCat(new Vector2(500f, 1500f), 300f, 700f);
        alive.SyncPosition(new Vector2(650f, 1500f));
        alive.Update(Dt, new Vector2(700f, 1500f), true);
        Assert.Equal(BuffCatState.Flexing, alive.State);
        Assert.True(alive.ResetToSpawn());
        Assert.Equal(BuffCatState.Patrolling, alive.State);
        Assert.Equal(alive.Spawn, alive.Position);

        var dead = new BuffCat(new Vector2(500f, 1500f), 300f, 700f);
        dead.DefeatByBlast();
        Assert.False(dead.ResetToSpawn());
        Assert.Equal(BuffCatState.Defeated, dead.State);
    }

    [Fact]
    public void BC08_DeathCause_BuffCat_has_gags()
    {
        var lines = DeathGags.For(DeathCause.BuffCat);
        Assert.NotEmpty(lines);
        Assert.All(lines, l => Assert.False(string.IsNullOrWhiteSpace(l)));
    }
}
