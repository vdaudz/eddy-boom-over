using EddyBoomOver.Core.Input;

namespace EddyBoomOver.Core.Tests.Input;

public class HoldComboTests
{
    [Fact]
    public void IP04_Fires_once_after_holding_both()
    {
        var c = new HoldCombo(1f);
        Assert.False(c.Update(true, true, 0.6f));
        Assert.True(c.Update(true, true, 0.5f));
        Assert.False(c.Update(true, true, 0.5f), "fires once per press");
        c.Update(false, true, 0.1f);
        Assert.False(c.Update(true, true, 0.5f));
        Assert.True(c.Update(true, true, 0.6f));
    }

    [Fact]
    public void IP04_Releasing_either_resets()
    {
        var c = new HoldCombo(1f);
        c.Update(true, true, 0.9f);
        c.Update(true, false, 0.1f);
        Assert.False(c.Update(true, true, 0.2f));
        Assert.Equal(0.2f, c.Progress, 0.001f);
    }
}
