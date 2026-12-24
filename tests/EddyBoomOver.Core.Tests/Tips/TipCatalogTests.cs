using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Tips;

namespace EddyBoomOver.Core.Tests.Tips;

public class TipCatalogTests
{
    public static TheoryData<TipSubject> Subjects => new(Enum.GetValues<TipSubject>());

    [Theory]
    [MemberData(nameof(Subjects))]
    public void AS07_Every_enemy_has_a_short_tip(TipSubject subject)
    {
        var tip = TipCatalog.For(subject);
        Assert.False(string.IsNullOrWhiteSpace(tip.Title));
        Assert.All(new[] { tip.Line1, tip.Line2 }, l => Assert.InRange(l.Length, 1, 36));
        Assert.True(tip.Lift > 0f);
    }

    [Fact]
    public void AS07_Controls_come_from_the_default_bindings()
    {
        Assert.Equal("X / J", DefaultBindings.Label(GameActions.Attack));
        Assert.Equal("B / K", DefaultBindings.Label(GameActions.Defuse));
        var cat = TipCatalog.For(TipSubject.BombCat);
        Assert.Contains(DefaultBindings.Label(GameActions.Attack), cat.Line1);
        Assert.Contains(DefaultBindings.Label(GameActions.Defuse), cat.Line2);
    }
}
