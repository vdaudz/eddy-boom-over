using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tests.Geometry;

/// <summary>PF-06: allocation-free (Span) variants used every frame by the renderers match the array versions.</summary>
public class OrganicShapeSpanTests
{
    [Fact]
    public void PF06_SampleQuadratic_into_span_matches_array_version()
    {
        var expected = OrganicShape.SampleQuadratic(new(0, 0), new(5, 10), new(10, 0), 8);
        Span<Vector2> dst = stackalloc Vector2[9];
        OrganicShape.SampleQuadratic(new(0, 0), new(5, 10), new(10, 0), dst);
        Assert.Equal(expected, dst.ToArray());
    }

    [Fact]
    public void PF06_SampleCubic_into_span_matches_array_version()
    {
        var expected = OrganicShape.SampleCubic(new(0, 0), new(2, 8), new(8, -8), new(10, 0), 12);
        Span<Vector2> dst = stackalloc Vector2[13];
        OrganicShape.SampleCubic(new(0, 0), new(2, 8), new(8, -8), new(10, 0), dst);
        Assert.Equal(expected, dst.ToArray());
    }

    [Fact]
    public void PF06_TaperedRibbon_into_span_matches_array_version()
    {
        Vector2[] spine = [new(0, 0), new(10, 2), new(20, 8), new(26, 20)];
        var expected = OrganicShape.TaperedRibbon(spine, 12f, 3f);
        Span<Vector2> dst = stackalloc Vector2[spine.Length * 2];
        OrganicShape.TaperedRibbon(spine, 12f, 3f, dst);
        Assert.Equal(expected, dst.ToArray());
    }

    [Fact]
    public void PF06_FurBlob_into_span_matches_array_version()
    {
        var expected = OrganicShape.FurBlob(new(4, 5), 30f, 20f, 24, 3f, 7, 42);
        Span<Vector2> dst = stackalloc Vector2[24];
        OrganicShape.FurBlob(new(4, 5), 30f, 20f, 3f, 7, 42, dst);
        Assert.Equal(expected, dst.ToArray());
    }

    [Fact]
    public void PF06_Span_variants_do_not_allocate()
    {
        Span<Vector2> a = stackalloc Vector2[13];
        Span<Vector2> b = stackalloc Vector2[8];
        Span<Vector2> c = stackalloc Vector2[24];
        ReadOnlySpan<Vector2> spine = [new(0, 0), new(10, 2), new(20, 8), new(26, 20)];
        OrganicShape.SampleCubic(new(0, 0), new(2, 8), new(8, -8), new(10, 0), a); // warm-up (JIT)
        OrganicShape.TaperedRibbon(spine, 12f, 3f, b);
        OrganicShape.FurBlob(Vector2.Zero, 30f, 20f, 3f, 7, 1, c);
        OrganicShape.SampleQuadratic(new(0, 0), new(5, 10), new(10, 0), a);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            OrganicShape.SampleCubic(new(0, 0), new(2, 8), new(8, -8), new(10, 0), a);
            OrganicShape.SampleQuadratic(new(0, 0), new(5, 10), new(10, 0), a);
            OrganicShape.TaperedRibbon(spine, 12f, 3f, b);
            OrganicShape.FurBlob(Vector2.Zero, 30f, 20f, 3f, 7, i, c);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
