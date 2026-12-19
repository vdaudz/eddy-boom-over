using EddyBoomOver.Core.Enemies;

namespace EddyBoomOver.Core.Tests.Enemies;

public class TntCrateTests
{
    [Fact]
    public void CB10_Bat_hit_primes_then_explodes_after_delay()
    {
        var tnt = new TntCrate(Vector2.Zero);
        Assert.True(tnt.Hit());
        Assert.False(tnt.Update(TntCrate.HitFuse - 0.05f));
        Assert.True(tnt.Update(0.1f));
        Assert.Equal(TntState.Exploded, tnt.State);
        Assert.False(tnt.Update(1f), "explodes only once");
    }

    [Fact]
    public void CB10_Blast_chains_with_short_delay_even_if_already_primed()
    {
        var tnt = new TntCrate(Vector2.Zero);
        tnt.Hit();
        Assert.True(tnt.CatchBlast());
        Assert.Equal(TntCrate.ChainFuse, tnt.FuseRemaining, 0.001f);
        Assert.False(tnt.Hit(), "a longer fuse never replaces a shorter one");
    }
}
