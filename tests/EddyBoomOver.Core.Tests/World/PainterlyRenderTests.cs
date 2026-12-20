using System.Numerics;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.World;

namespace EddyBoomOver.Core.Tests.World;

public class PainterlyRenderTests
{
    [Fact]
    public void PR01_FoliageCanopy_is_deterministic_and_branches_taper_cleanly()
    {
        var root = new Vector2(200f, 1500f);
        var a = FoliageCanopy.Build(root, 420f, 240f, 1, 17);
        var b = FoliageCanopy.Build(root, 420f, 240f, 1, 17);
        var c = FoliageCanopy.Build(root, 420f, 240f, 1, 43);

        Assert.Equal(a.Branches, b.Branches);
        Assert.Equal(a.Leaves, b.Leaves);
        Assert.Equal(a.MossAnchors, b.MossAnchors);
        Assert.NotEqual(a.Branches, c.Branches);

        Assert.NotEmpty(a.Branches);
        foreach (var seg in a.Branches)
        {
            Assert.True(float.IsFinite(seg.A.X) && float.IsFinite(seg.A.Y));
            Assert.True(float.IsFinite(seg.B.X) && float.IsFinite(seg.B.Y));
            Assert.True(seg.WidthA >= seg.WidthB, $"Branch widens: {seg.WidthA} < {seg.WidthB}");
            Assert.True(seg.WidthB > 0f, $"Branch width <= 0: {seg.WidthB}");
            Assert.InRange(seg.Depth, 0, 3);
        }

        Assert.Contains(a.Branches, s => s.Depth == 0);
        Assert.Contains(a.Branches, s => s.Depth >= 2);
    }

    [Fact]
    public void PR02_FoliageCanopy_produces_shaded_leaf_clusters_and_moss_anchors_above_root()
    {
        var root = new Vector2(100f, 1500f);
        var plan = FoliageCanopy.Build(root, 380f, 210f, -1, 23);

        Assert.True(plan.Leaves.Length >= 20, $"Too few leaf tufts: {plan.Leaves.Length}");
        Assert.NotEmpty(plan.MossAnchors);

        foreach (var leaf in plan.Leaves)
        {
            Assert.InRange(leaf.Shade, 0f, 1f);
            Assert.True(leaf.Rx > 0f && leaf.Ry > 0f);
            Assert.True(leaf.Pos.Y < root.Y - 60f, $"Leaf too low: {leaf.Pos.Y} vs root {root.Y}");
        }

        Assert.Contains(plan.Leaves, l => l.Shade < 0.35f);
        Assert.Contains(plan.Leaves, l => l.Shade > 0.65f);

        foreach (var anchor in plan.MossAnchors)
        {
            Assert.True(anchor.Y < root.Y - 100f, $"Moss anchor too low: {anchor.Y} vs root {root.Y}");
        }
    }

    [Fact]
    public void PR03_PainterlyStyle_low_disables_shaders_and_hatching_while_preserving_thin_outlines()
    {
        var high = PainterlyStyle.From(FxQuality.High);
        var low = PainterlyStyle.From(FxQuality.Low);

        Assert.True(high.ShaderGrainStrength > 0f);
        Assert.True(high.WaterShaderEnabled);
        Assert.True(high.HatchingEnabled);
        Assert.InRange(high.CharacterOutline, 1.8f, 3.0f);
        Assert.InRange(high.MasonryOutline, 1.0f, 2.2f);
        Assert.InRange(high.PickupOutline, 1.2f, 2.5f);
        Assert.True(high.WalkwayBackDepth > 0f && high.WalkwayFrontDepth > 0f);

        Assert.Equal(0f, low.ShaderGrainStrength);
        Assert.False(low.WaterShaderEnabled);
        Assert.False(low.HatchingEnabled);
        Assert.InRange(low.CharacterOutline, 1.8f, 3.0f);
        Assert.InRange(low.MasonryOutline, 1.0f, 2.2f);
        Assert.Equal(PainterlyStyle.Low, PainterlyStyle.From(FxQuality.High with { Glow = false }));
    }
}
