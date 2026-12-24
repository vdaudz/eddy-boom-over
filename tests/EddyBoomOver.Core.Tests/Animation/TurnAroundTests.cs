using EddyBoomOver.Core.Animation;

namespace EddyBoomOver.Core.Tests.Animation;

public class TurnAroundTests
{
    [Fact]
    public void CP09_The_turn_takes_a_tenth_of_a_second_and_is_never_flat()
    {
        var t = new TurnAround(1);
        Assert.Equal(1f, t.ScaleX);
        float elapsed = 0f;
        int intermediate = 0;
        while (t.ScaleX > -1f)
        {
            t.Update(1f / 120f, -1);
            elapsed += 1f / 120f;
            Assert.InRange(MathF.Abs(t.ScaleX), TurnAround.MinWidth, 1f);
            if (MathF.Abs(t.ScaleX) < 1f) intermediate++;
            Assert.True(elapsed <= 0.101f, "turn too slow");
        }

        Assert.True(intermediate >= 4);
    }

    [Fact]
    public void CP09_An_attack_faces_the_right_side_at_once()
    {
        var t = new TurnAround(1);
        t.Update(1f / 60f, -1, instant: true);
        Assert.Equal(-1f, t.ScaleX);
    }
}
