using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Progress;

public class HudFormatterTests
{
    [Fact]
    public void CH06_Hud_strings()
    {
        Assert.Equal("DEFUSE: 01/02", HudFormatter.Defuse(1, 2));
        Assert.Equal("12/59", HudFormatter.Counter(12, 59));
        Assert.Equal("x3", HudFormatter.Kits(3));
        Assert.Equal("000150", HudFormatter.Score(150));
        Assert.Equal([true, true, false], HudFormatter.Hearts(2, 3));
    }
}
