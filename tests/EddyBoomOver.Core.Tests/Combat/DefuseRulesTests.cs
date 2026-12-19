using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Combat;

public class DefuseRulesTests
{
    private static BombCat Cat(float x) => new(new Vector2(x, 0f), x - 100f, x + 100f);

    [Fact]
    public void CB08_Defuse_needs_a_kit()
    {
        var tally = new Tally(0, 0, 1);
        var cat = Cat(50f);
        Assert.Equal(DefuseResult.NoKit, DefuseRules.TryDefuse(tally, [cat], Vector2.Zero, out _));
        Assert.Equal(BombCatState.Patrolling, cat.State);
    }

    [Fact]
    public void CB08_Defuse_consumes_kit_and_counts()
    {
        var tally = new Tally(0, 0, 2);
        tally.CollectDefuseKit();
        var cat = Cat(50f);
        Assert.Equal(DefuseResult.Success, DefuseRules.TryDefuse(tally, [cat], Vector2.Zero, out var target));
        Assert.Same(cat, target);
        Assert.Equal(BombCatState.Defused, cat.State);
        Assert.Equal(0, tally.DefuseKits);
        Assert.Equal(1, tally.Defused);
    }

    [Fact]
    public void CB08_Defuse_out_of_range_has_no_target_and_keeps_kit()
    {
        var tally = new Tally(0, 0, 1);
        tally.CollectDefuseKit();
        Assert.Equal(DefuseResult.NoTarget, DefuseRules.TryDefuse(tally, [Cat(500f)], Vector2.Zero, out _));
        Assert.Equal(1, tally.DefuseKits);
    }

    [Fact]
    public void CB08_Defuse_picks_the_nearest_cat()
    {
        var tally = new Tally(0, 0, 2);
        tally.CollectDefuseKit();
        var far = Cat(120f);
        var near = Cat(-40f);
        DefuseRules.TryDefuse(tally, [far, near], Vector2.Zero, out var target);
        Assert.Same(near, target);
    }
}
