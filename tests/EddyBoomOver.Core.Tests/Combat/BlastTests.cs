using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tests.Combat;

public class BlastTests
{
    [Fact]
    public void CB13_Blast_hits_boxes_within_radius()
    {
        var blast = new Blast(new Vector2(0f, 0f), 100f);
        Assert.True(blast.Hits(new Aabb(90f, -10f, 50f, 20f)));   // edge at 90
        Assert.False(blast.Hits(new Aabb(110f, -10f, 50f, 20f))); // edge at 110
        Assert.True(blast.Hits(new Aabb(-20f, -20f, 40f, 40f)));  // contains center
    }
}
