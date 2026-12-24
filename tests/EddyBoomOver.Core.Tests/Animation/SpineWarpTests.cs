using System.Numerics;
using EddyBoomOver.Core.Animation;

namespace EddyBoomOver.Core.Tests.Animation;

public class SpineWarpTests
{
    private static readonly Vector2 Waist = new(0f, -38f);
    private const float Length = 26f;

    private static SpineWarp Warp(float hips, float chest, float stretch = 1f, Vector2 shift = default) =>
        new(Waist, Length, shift, hips, chest, stretch);

    [Fact]
    public void CP15_A_straight_spine_changes_nothing()
    {
        var w = Warp(0f, 0f);
        for (float x = -30f; x <= 30f; x += 10f)
        for (float y = -120f; y <= 0f; y += 7f)
            Assert.True(Vector2.Distance(new(x, y), w.Map(new(x, y))) < 1e-3f);
    }

    [Theory]
    [InlineData(-0.3f, 0.3f)]
    [InlineData(0.25f, -0.35f)]
    [InlineData(0.1f, 0.1f)]
    public void CP15_The_body_bends_without_tearing_or_folding(float hips, float chest)
    {
        var w = Warp(hips, chest, 1.1f, new(3f, 2f));
        const float d = 0.05f;
        for (float x = -22f; x <= 22f; x += 4f)
        for (float y = -110f; y <= -10f; y += 0.5f)
        {
            var p = w.Map(new(x, y));
            var dx = (w.Map(new(x + d, y)) - p) / d;
            var dy = (w.Map(new(x, y + d)) - p) / d;
            Assert.True(dx.Length() is > 0.6f and < 1.5f && dy.Length() is > 0.4f and < 1.8f, $"jump at {x},{y}: {dx} {dy}");
            Assert.True(dx.X * dy.Y - dx.Y * dy.X > 0.3f, $"fold at {x},{y}");
        }
    }

    [Fact]
    public void CP15_Shoulders_and_head_stay_rigid_above_the_neck()
    {
        var w = Warp(-0.2f, 0.3f, 1.15f);
        Vector2 a = new(-15f, -66f), b = new(20f, -110f);
        Assert.Equal(Vector2.Distance(a, b), Vector2.Distance(w.Map(a), w.Map(b)), 0.01f);
        Assert.Equal(0.3f, w.AngleAt(-70f), 1e-4f);
        Assert.Equal(-0.2f, w.AngleAt(-30f), 1e-4f);
    }

    [Fact]
    public void CP15_Stretching_makes_the_waist_thinner()
    {
        var w = Warp(0f, 0f, 1.2f);
        float mid = Waist.Y - Length / 2f;
        Assert.True(w.Map(new(15f, mid)).X < 14.2f);
        Assert.True(w.Map(new(0f, -64f)).Y < -68f);
    }
}
