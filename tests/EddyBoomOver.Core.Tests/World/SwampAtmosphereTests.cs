using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.World;

namespace EddyBoomOver.Core.Tests.World;

public class SwampAtmosphereTests
{
    [Fact]
    public void DA01_StoneWallLayout_is_deterministic_and_stays_inside_bounds()
    {
        const float w = 1300f;
        const float h = 800f;
        var a = StoneWallLayout.Build(w, h, 42);
        var b = StoneWallLayout.Build(w, h, 42);

        Assert.Equal(a.Blocks, b.Blocks);
        Assert.Equal(a.Moss, b.Moss);
        Assert.Equal(a.Roots, b.Roots);
        Assert.Equal(a.LeftNotches, b.LeftNotches);
        Assert.Equal(a.RightNotches, b.RightNotches);

        Assert.NotEmpty(a.Blocks);
        Assert.NotEmpty(a.Moss);
        Assert.NotEmpty(a.Roots);

        foreach (var blk in a.Blocks)
        {
            Assert.True(blk.X >= 6f - 0.01f, $"blk.X={blk.X}");
            Assert.True(blk.X + blk.Width <= w - 6f + 0.01f, $"blk.Right={blk.X + blk.Width}");
            Assert.True(blk.Y >= StoneWallLayout.TopCap - 0.01f, $"blk.Y={blk.Y}");
            Assert.True(blk.Y + blk.Height <= h - 4f + 0.01f, $"blk.Bottom={blk.Y + blk.Height}");
            Assert.InRange(blk.Tone, 0f, 1f);
            Assert.InRange(blk.MossTint, 0f, 1f);
        }

        var c = StoneWallLayout.Build(w, h, 99);
        Assert.NotEqual(a.Blocks, c.Blocks);
    }

    [Theory]
    [InlineData(220f, 80f)]
    [InlineData(450f, 110f)]
    [InlineData(260f, 24f)]
    [InlineData(2500f, 750f)]
    [InlineData(200f, 2300f)]
    public void DA02_StoneWallLayout_handles_small_thin_and_huge_platforms_without_degenerate_blocks(float w, float h)
    {
        var plan = StoneWallLayout.Build(w, h, (int)(w * 3 + h));

        foreach (var blk in plan.Blocks)
        {
            Assert.True(blk.Width >= 10f, $"width={blk.Width} on {w}x{h}");
            Assert.True(blk.Height >= 10f, $"height={blk.Height} on {w}x{h}");
            Assert.True(blk.X >= 6f - 0.01f);
            Assert.True(blk.X + blk.Width <= w - 6f + 0.01f);
            Assert.True(blk.Y >= StoneWallLayout.TopCap - 0.01f);
            Assert.True(blk.Y + blk.Height <= h - 4f + 0.01f);
        }

        Assert.NotEmpty(plan.LeftNotches);
        Assert.NotEmpty(plan.RightNotches);
        Assert.Equal(0f, plan.LeftNotches[0]);
        Assert.Equal(0f, plan.RightNotches[0]);

        foreach (var n in plan.LeftNotches) Assert.InRange(n, -6f, 8f);
        foreach (var n in plan.RightNotches) Assert.InRange(n, -6f, 8f);

        if (w < 300f || h < 180f) Assert.Empty(plan.Roots);
        else Assert.NotEmpty(plan.Roots);
    }

    [Fact]
    public void DA03_SwampBackdrop_wrap_offset_is_seamless_and_ridge_is_periodic()
    {
        const float tile = 2400f;
        foreach (float camX in (float[])[-5000f, -2400f, -1f, 0f, 1f, 1234.5f, 2400f, 98765.4f])
        {
            float off = SwampBackdrop.WrapOffset(camX, 0.24f, tile);
            Assert.True(off > -tile && off <= 0f, $"camX={camX} off={off}");
        }

        float offBefore = SwampBackdrop.WrapOffset(9999.9f, 0.24f, tile);
        float offAfter = SwampBackdrop.WrapOffset(10000.1f, 0.24f, tile);
        float diff = MathF.Abs(offAfter - offBefore);
        float wrappedDiff = MathF.Min(diff, tile - diff);
        Assert.True(wrappedDiff < 1f, $"seam jump={wrappedDiff}");

        var ridge = SwampBackdrop.BuildRidge(tile, 420f, 95f, 64, 7);
        Assert.Equal(65, ridge.Length);
        Assert.Equal(ridge[0], ridge[^1], 4);
        Assert.All(ridge, y => Assert.True(float.IsFinite(y)));
        Assert.True(ridge.Max() - ridge.Min() > 20f);
    }

    [Fact]
    public void DA04_SwampBackdrop_trees_respect_minimum_spacing_including_wrap()
    {
        const float tile = 2400f;
        const float minSpacing = 180f;
        var trees = SwampBackdrop.BuildTrees(tile, 11, 9, minSpacing);

        Assert.InRange(trees.Length, 4, 9);
        for (int i = 0; i < trees.Length; i++)
        {
            Assert.InRange(trees[i].X, 0f, tile);
            Assert.True(trees[i].Height > 0f);
            Assert.True(trees[i].TrunkWidth > 0f);
            Assert.True(trees[i].CanopyRadius > 0f);
            Assert.True(trees[i].MossCount >= 0);

            for (int j = i + 1; j < trees.Length; j++)
            {
                float dx = MathF.Abs(trees[i].X - trees[j].X);
                float circular = MathF.Min(dx, tile - dx);
                Assert.True(circular >= minSpacing - 0.01f, $"circular spacing {circular} < {minSpacing} between {i} and {j}");
            }
        }
    }

    [Fact]
    public void DA05_AtmosphereQuality_low_stays_within_high_budgets()
    {
        var high = AtmosphereQuality.From(FxQuality.High);
        var low = AtmosphereQuality.From(FxQuality.Low);

        Assert.True(low.MistLayers <= high.MistLayers);
        Assert.True(low.SteamDensity <= high.SteamDensity);
        Assert.True(low.FireflyCount <= high.FireflyCount);
        Assert.Equal(1, low.MistLayers);
        Assert.Equal(0, low.FireflyCount);
        Assert.False(low.ForegroundSilhouettes);
        Assert.False(low.PaperGrain);
        Assert.False(low.Vignette);
        Assert.False(low.WaterReflections);

        Assert.True(high.MistLayers > 1);
        Assert.True(high.SteamDensity > low.SteamDensity);
        Assert.True(high.FireflyCount > 0);
        Assert.True(high.ForegroundSilhouettes);
        Assert.True(high.PaperGrain);
        Assert.True(high.Vignette);
        Assert.True(high.WaterReflections);

        var customLow = FxQuality.High with { Glow = false };
        Assert.Equal(AtmosphereQuality.Low, AtmosphereQuality.From(customLow));
    }
}
