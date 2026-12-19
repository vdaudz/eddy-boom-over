using EddyBoomOver.Core.Combat;

namespace EddyBoomOver.Core.Tests.Combat;

public class SwingActionTests
{
    private const float Dt = 1f / 60f;

    [Fact]
    public void CB01_Swing_has_active_window_then_cooldown()
    {
        var s = new SwingAction();
        Assert.True(s.TryStart());
        Assert.False(s.IsHitboxActive);          // windup
        s.Update(0.05f);
        Assert.True(s.IsHitboxActive);
        s.Update(0.2f);                           // 0.25 s
        Assert.False(s.IsHitboxActive);
        Assert.False(s.TryStart());               // still swinging
        s.Update(0.05f);                          // 0.30 s: done, cooling down
        Assert.False(s.IsSwinging);
        Assert.False(s.TryStart());
        s.Update(SwingAction.Cooldown + Dt);
        Assert.True(s.TryStart());
    }

    [Fact]
    public void CB02_Hitbox_is_in_front_of_the_player()
    {
        var feet = new Vector2(1000f, 500f);
        var right = SwingAction.Hitbox(feet, 1);
        var left = SwingAction.Hitbox(feet, -1);
        Assert.True(right.Center.X > feet.X);
        Assert.True(left.Center.X < feet.X);
        Assert.True(right.Bottom >= feet.Y - 10f && right.Top < feet.Y - 80f, "covers body height");
    }

    [Fact]
    public void CB03_A_target_is_hit_once_per_swing()
    {
        var s = new SwingAction();
        s.TryStart();
        Assert.False(s.RegisterHit(7));          // not active yet
        s.Update(0.06f);
        Assert.True(s.RegisterHit(7));
        Assert.False(s.RegisterHit(7));
        Assert.True(s.RegisterHit(8));
    }
}
