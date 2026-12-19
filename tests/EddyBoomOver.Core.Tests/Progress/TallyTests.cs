using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Progress;

public class TallyTests
{
    [Fact]
    public void CH01_Golden_kittens_count_up_to_total()
    {
        var t = new Tally(2, 0, 0);
        t.CollectGoldenKitten();
        t.CollectGoldenKitten();
        t.CollectGoldenKitten();
        Assert.Equal(2, t.GoldenKittens);
    }

    [Fact]
    public void CH02_Tacocats_count()
    {
        var t = new Tally(0, 3, 0);
        t.CollectTacocat();
        Assert.Equal(1, t.Tacocats);
    }

    [Fact]
    public void CH03_Kits_are_added_and_consumed_never_negative()
    {
        var t = new Tally(0, 0, 0);
        Assert.False(t.TryConsumeKit());
        t.CollectDefuseKit();
        Assert.Equal(1, t.DefuseKits);
        Assert.True(t.TryConsumeKit());
        Assert.Equal(0, t.DefuseKits);
    }

    [Fact]
    public void CH04_Score_formula()
    {
        var t = new Tally(10, 3, 2);
        for (int i = 0; i < 4; i++) t.CollectGoldenKitten();
        t.CollectTacocat();
        t.RegisterDefuse();
        Assert.Equal(4 * 10 + 100 + 50, t.Score);
    }

    [Fact]
    public void CH07_Tally_is_independent_of_lives()
    {
        // Collectibles live in Tally, deaths in LifeSystem: dying never touches the tally.
        var t = new Tally(5, 0, 0);
        t.CollectGoldenKitten();
        var lives = new LifeSystem(Vector2.Zero);
        lives.Kill(DeathCause.Explosion);
        lives.Update(5f);
        Assert.Equal(1, t.GoldenKittens);
    }
}
