using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tests.Geometry;

public class LimbMeshTests
{
    private static LimbVertex[] Build(Vector2[] spine, float w0 = 12f, float w1 = 6f, float outline = 2f)
    {
        var v = new LimbVertex[LimbMesh.VertexCount(spine.Length)];
        LimbMesh.Build(spine, w0, w1, outline, v);
        return v;
    }

    private static bool Finite(Vector2 p) => float.IsFinite(p.X) && float.IsFinite(p.Y);

    [Fact]
    public void CP03_Indices_are_valid_and_cover_every_quad()
    {
        var idx = LimbMesh.Indices(5);
        Assert.Equal((LimbMesh.StationCount(5) - 1) * (LimbMesh.Columns - 1) * 6, idx.Length);
        Assert.All(idx, i => Assert.InRange(i, 0, LimbMesh.VertexCount(5) - 1));
        Assert.Same(idx, LimbMesh.Indices(5)); // cached: no allocation per frame
    }

    [Fact]
    public void CP03_Duplicate_points_never_produce_NaN()
    {
        var p = new Vector2(3f, 4f);
        Assert.All(Build([p, p, p]), v => Assert.True(Finite(v.Position) && Finite(v.Uv) && Finite(v.Normal)));
        Assert.All(Build([p, p, new(20f, 4f), new(20f, 4f)]), v => Assert.True(Finite(v.Position) && Finite(v.Uv) && Finite(v.Normal)));
    }

    [Fact]
    public void CP03_Ink_border_has_a_constant_thickness_and_round_caps()
    {
        var v = Build([new(0f, 0f), new(50f, 0f), new(100f, 0f)], 20f, 10f, 3f);
        // Middle of a straight horizontal limb: half width 7.5, then 3 px of ink.
        var mid = v.Where(p => MathF.Abs(p.Position.X - 50f) < 0.01f).ToArray();
        Assert.Equal(7.5f, mid.Where(p => p.Ink == 0f).Max(p => p.Position.Y), 0.6f);
        Assert.Equal(10.5f, mid.Where(p => p is { Ink: 1f, Alpha: 1f }).Max(p => p.Position.Y), 0.6f);
        // Caps: the ink reaches one radius + outline beyond both ends.
        Assert.Equal(-13f, v.Where(p => p.Alpha == 1f).Min(p => p.Position.X), 0.6f);
        Assert.Equal(108f, v.Where(p => p.Alpha == 1f).Max(p => p.Position.X), 0.6f);
    }

    [Fact]
    public void CP03_Texture_is_anchored_to_the_limb_not_to_the_world()
    {
        var a = Build([new(0f, 0f), new(30f, 0f), new(60f, 0f)]);
        var b = Build([new(200f, 90f), new(200f, 120f), new(200f, 150f)]); // same limb, moved and rotated
        for (int i = 0; i < a.Length; i++)
        {
            Assert.Equal(a[i].Uv.X, b[i].Uv.X, 0.01f);
            Assert.Equal(a[i].Uv.Y, b[i].Uv.Y, 0.01f);
        }
    }

    [Fact]
    public void CP03_Joint_curve_passes_through_the_three_joints()
    {
        Span<Vector2> dst = stackalloc Vector2[9];
        LimbMesh.Joint(new(0f, 0f), new(10f, 12f), new(0f, 30f), dst);
        Assert.Equal(new Vector2(0f, 0f), dst[0]);
        Assert.True(Vector2.Distance(new(10f, 12f), dst[4]) < 0.01f);
        Assert.Equal(new Vector2(0f, 30f), dst[8]);
    }
}

public class SmoothClosedTests
{
    [Fact]
    public void CP12_Smooth_outline_passes_through_the_authored_points()
    {
        Vector2[] src = [new(0f, 0f), new(20f, 0f), new(24f, 15f), new(10f, 26f), new(-6f, 14f)];
        var dst = new Vector2[src.Length * 4];
        OrganicShape.SmoothClosed(src, dst);
        for (int i = 0; i < src.Length; i++) Assert.True(Vector2.Distance(src[i], dst[i * 4]) < 0.001f);
        Assert.All(dst, p => Assert.InRange(p.X, -10f, 28f));
    }
}
