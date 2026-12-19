using EddyBoomOver.Core.Camera;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tests.Camera;

public class CameraFollowTests
{
    private const float Dt = 1f / 60f;
    private static readonly Aabb Level = new(0f, 0f, 8000f, 3000f);
    private static readonly Vector2 Screen = new(1920f, 1080f);

    [Fact]
    public void VS07_Camera_converges_smoothly_with_look_ahead()
    {
        var cam = new CameraFollow(Level, Screen);
        var target = new Vector2(4000f, 1500f);
        cam.Snap(new Vector2(3000f, 1500f), 1);
        var first = cam.Update(target, 1, Dt);
        Assert.True(first.X < target.X, "does not teleport");
        for (int i = 0; i < 600; i++) cam.Update(target, 1, Dt);
        Assert.Equal(target.X + CameraFollow.LookAhead, cam.Position.X, 1f);
        Assert.Equal(target.Y + CameraFollow.VerticalOffset, cam.Position.Y, 1f);

        for (int i = 0; i < 600; i++) cam.Update(target, -1, Dt);
        Assert.Equal(target.X - CameraFollow.LookAhead, cam.Position.X, 1f);
    }

    [Fact]
    public void VS07_Camera_stays_inside_level()
    {
        var cam = new CameraFollow(Level, Screen);
        cam.Snap(new Vector2(0f, 0f), -1);
        Assert.Equal(cam.ViewSize.X / 2f, cam.Position.X, 0.01f);
        Assert.Equal(cam.ViewSize.Y / 2f, cam.Position.Y, 0.01f);
        cam.Snap(new Vector2(99999f, 99999f), 1);
        Assert.Equal(Level.Right - cam.ViewSize.X / 2f, cam.Position.X, 0.01f);
        Assert.Equal(Level.Bottom - cam.ViewSize.Y / 2f, cam.Position.Y, 0.01f);
    }

    [Fact]
    public void VS07_Snap_recenters_instantly_on_respawn()
    {
        var cam = new CameraFollow(Level, Screen);
        cam.Snap(new Vector2(6000f, 1500f), 1);
        cam.Snap(new Vector2(2000f, 1500f), 1);
        Assert.Equal(2000f + CameraFollow.LookAhead, cam.Position.X, 0.01f);
    }

    [Fact]
    public void VS08_Zoom_is_wide()
    {
        Assert.True(CameraFollow.Zoom <= 0.85f);
        var cam = new CameraFollow(Level, Screen);
        Assert.True(cam.ViewSize.X >= 2200f, $"visible width {cam.ViewSize.X}");
    }
}
