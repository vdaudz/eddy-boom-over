using EddyBoomOver.Core.Enemies;

namespace EddyBoomOver.Core.Tests.Enemies;

public class OctopusTests
{
    [Fact]
    public void CB14_Cycle_goes_submerged_bubbling_up_and_down()
    {
        var o = new Octopus(new Vector2(0f, 1000f));
        Assert.Equal(OctopusPhase.Submerged, o.Phase);
        Assert.False(o.IsLethal);

        o.Update(Octopus.SubmergedDuration + 0.1f);
        Assert.Equal(OctopusPhase.Bubbling, o.Phase);
        Assert.False(o.IsLethal);

        o.Update(Octopus.BubblingDuration + Octopus.RiseDuration);
        Assert.Equal(OctopusPhase.Up, o.Phase);
        Assert.True(o.IsLethal);
        Assert.Equal(1000f - Octopus.Reach, o.GrabZone.Top, 0.1f);

        o.Update(Octopus.UpDuration + Octopus.SinkDuration);
        Assert.Equal(OctopusPhase.Submerged, o.Phase);
        Assert.Equal(0f, o.Height);
    }

    [Fact]
    public void CB14_Phase_offset_wraps()
    {
        var o = new Octopus(Vector2.Zero, Octopus.CycleDuration * 2 + 0.01f);
        Assert.Equal(OctopusPhase.Submerged, o.Phase);
    }
}
