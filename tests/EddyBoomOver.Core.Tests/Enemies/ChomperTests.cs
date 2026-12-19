using EddyBoomOver.Core.Enemies;

namespace EddyBoomOver.Core.Tests.Enemies;

public class ChomperTests
{
    [Fact]
    public void CB11_Cycle_waits_then_snaps_and_is_lethal_only_while_snapping()
    {
        var c = new Chomper(Vector2.Zero, 1);
        Assert.False(c.IsLethal);
        c.Update(Chomper.WaitDuration + 0.01f);
        Assert.Equal(ChomperState.Snapping, c.State);
        Assert.True(c.IsLethal);
        c.Update(Chomper.SnapDuration + 0.01f);
        Assert.Equal(ChomperState.Waiting, c.State);
        Assert.False(c.IsLethal);
    }

    [Fact]
    public void CB11_Jaw_opens_as_a_telegraph_before_the_snap()
    {
        var c = new Chomper(Vector2.Zero, 1);
        float rest = c.JawOpenness;
        c.Update(Chomper.WaitDuration - 0.05f);
        Assert.True(c.JawOpenness > rest + 0.4f);
    }

    [Fact]
    public void CB11_Bite_zone_faces_the_right_way()
    {
        Assert.True(new Chomper(Vector2.Zero, -1).BiteZone.Center.X < 0f);
        Assert.True(new Chomper(Vector2.Zero, 1).BiteZone.Center.X > 0f);
    }

    [Fact]
    public void CB12_Bat_stuns_and_blast_destroys()
    {
        var c = new Chomper(Vector2.Zero, 1);
        c.Update(Chomper.WaitDuration + 0.01f);
        Assert.True(c.Stun());
        Assert.False(c.IsLethal);
        c.Update(Chomper.StunDuration + 0.01f);
        Assert.Equal(ChomperState.Waiting, c.State);

        Assert.True(c.Destroy());
        Assert.False(c.Stun());
        c.Update(10f);
        Assert.Equal(ChomperState.Destroyed, c.State);
        Assert.False(c.IsLethal);
    }
}
