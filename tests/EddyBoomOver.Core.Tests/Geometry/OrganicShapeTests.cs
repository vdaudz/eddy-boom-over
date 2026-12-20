using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tests.Geometry;

public class OrganicShapeTests
{
    [Fact]
    public void CA01_SampleQuadratic_and_SampleCubic_match_endpoints_and_midpoint_curve()
    {
        var q = OrganicShape.SampleQuadratic(new(0f, 0f), new(50f, -100f), new(100f, 0f), 8);
        Assert.Equal(9, q.Length);
        Assert.Equal(new Vector2(0f, 0f), q[0]);
        Assert.Equal(new Vector2(100f, 0f), q[^1]);
        Assert.Equal(50f, q[4].X, 3);
        Assert.Equal(-50f, q[4].Y, 3);

        var c = OrganicShape.SampleCubic(new(0f, 0f), new(0f, -80f), new(100f, -80f), new(100f, 0f), 10);
        Assert.Equal(11, c.Length);
        Assert.Equal(new Vector2(0f, 0f), c[0]);
        Assert.Equal(new Vector2(100f, 0f), c[^1]);
        Assert.Equal(50f, c[5].X, 3);
        Assert.Equal(-60f, c[5].Y, 3);
    }

    [Fact]
    public void CA02_TaperedRibbon_produces_valid_closed_tapered_polygon_without_nan()
    {
        Vector2[] spine = [new(0f, 0f), new(0f, -20f), new(0f, -20f), new(10f, -50f), new(30f, -80f)];
        var ribbon = OrganicShape.TaperedRibbon(spine, 20f, 4f);

        Assert.Equal(spine.Length * 2, ribbon.Length);
        foreach (var p in ribbon)
        {
            Assert.True(float.IsFinite(p.X), $"Non-finite X: {p}");
            Assert.True(float.IsFinite(p.Y), $"Non-finite Y: {p}");
        }

        float startWidth = Vector2.Distance(ribbon[0], ribbon[^1]);
        float endWidth = Vector2.Distance(ribbon[spine.Length - 1], ribbon[spine.Length]);
        Assert.Equal(20f, startWidth, 2);
        Assert.Equal(4f, endWidth, 2);
        Assert.True(startWidth > endWidth);
    }

    [Fact]
    public void CA03_FurBlob_is_deterministic_and_stays_within_expected_radius_envelope()
    {
        var center = new Vector2(12f, -8f);
        const float rx = 32f;
        const float ry = 28f;
        const float amp = 3.5f;

        var a = OrganicShape.FurBlob(center, rx, ry, 36, amp, 9, 42);
        var b = OrganicShape.FurBlob(center, rx, ry, 36, amp, 9, 42);
        var c = OrganicShape.FurBlob(center, rx, ry, 36, amp, 9, 99);

        Assert.Equal(36, a.Length);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);

        foreach (var p in a)
        {
            float dx = p.X - center.X;
            float dy = p.Y - center.Y;
            float norm = MathF.Sqrt((dx / rx) * (dx / rx) + (dy / ry) * (dy / ry));
            float minR = 1f - amp / MathF.Min(rx, ry) - 0.01f;
            float maxR = 1f + amp / MathF.Min(rx, ry) + 0.01f;
            Assert.InRange(norm, minR, maxR);
        }
    }
}
