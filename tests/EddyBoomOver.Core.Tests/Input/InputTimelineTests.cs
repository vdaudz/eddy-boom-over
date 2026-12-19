using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Player;

namespace EddyBoomOver.Core.Tests.Input;

public class InputTimelineTests
{
    private const float Dt = 0.1f;

    [Fact]
    public void IP07_Plays_steps_in_order_with_single_frame_presses()
    {
        var tl = new InputTimeline()
            .Add(0.3f, new PlayerInput(MoveX: 1f))
            .Add(0.2f, new PlayerInput(JumpPressed: true, JumpHeld: true))
            .Wait(0.1f);

        Assert.Equal(1f, tl.Sample(Dt).MoveX);
        tl.Sample(Dt);
        tl.Sample(Dt);
        var jump1 = tl.Sample(Dt);
        Assert.True(jump1.JumpPressed);
        var jump2 = tl.Sample(Dt);
        Assert.False(jump2.JumpPressed);
        Assert.True(jump2.JumpHeld);
        Assert.Equal(PlayerInput.None, tl.Sample(Dt));
        Assert.False(tl.IsFinished);
        tl.Sample(Dt);
        Assert.True(tl.IsFinished);
        Assert.Equal(PlayerInput.None, tl.Sample(Dt));
    }
}
