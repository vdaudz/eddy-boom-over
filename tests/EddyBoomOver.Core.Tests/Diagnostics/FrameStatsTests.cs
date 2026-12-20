using EddyBoomOver.Core.Diagnostics;

namespace EddyBoomOver.Core.Tests.Diagnostics;

public class FrameStatsTests
{
    [Fact]
    public void PF03_Aggregates_average_percentiles_and_max()
    {
        var stats = new FrameStats();
        for (int i = 1; i <= 100; i++) stats.Add(frameMs: i, cpuMs: i / 2f, allocBytes: 0);

        Assert.Equal(100, stats.Count);
        Assert.Equal(50.5f, stats.AvgFrameMs, 3);
        Assert.Equal(95f, stats.FramePercentile(0.95f), 3);
        Assert.Equal(99f, stats.FramePercentile(0.99f), 3);
        Assert.Equal(100f, stats.MaxFrameMs, 3);
        Assert.Equal(25.25f, stats.AvgCpuMs, 3);
        Assert.Equal(50f, stats.MaxCpuMs, 3);
    }

    [Fact]
    public void PF03_Counts_hitches_above_one_and_a_half_frames_at_60fps()
    {
        var stats = new FrameStats();
        stats.Add(16.7f, 5f, 0);
        stats.Add(24.9f, 5f, 0);
        stats.Add(25.1f, 5f, 0); // > 1.5 x 16.67 ms
        stats.Add(80f, 5f, 0);

        Assert.Equal(2, stats.Hitches);
    }

    [Fact]
    public void PF03_Reports_allocations_per_frame_and_gc_collections()
    {
        var stats = new FrameStats();
        stats.Add(16f, 4f, 2048, renderMs: 3f);
        stats.Add(16f, 4f, 0, renderMs: 5f);
        stats.AddCollections(gen0: 3, gen1: 1, gen2: 0);

        Assert.Equal(1024f, stats.AvgAllocBytes, 3);
        Assert.Equal(4f, stats.AvgRenderMs, 3);
        Assert.Equal(2048L, stats.TotalAllocBytes);
        Assert.Equal(3, stats.Gen0Collections);
        Assert.Equal(1, stats.Gen1Collections);
        Assert.Equal(0, stats.Gen2Collections);
        Assert.Contains("alloc", stats.Summary());
    }

    [Fact]
    public void PF03_Empty_stats_are_zero_not_nan()
    {
        var stats = new FrameStats();
        Assert.Equal(0f, stats.AvgFrameMs);
        Assert.Equal(0f, stats.FramePercentile(0.99f));
        Assert.Equal(0f, stats.AvgAllocBytes);
    }

    [Fact]
    public void PF06_Allocation_budget_is_16_KB_per_frame_on_average()
    {
        var ok = new FrameStats();
        ok.Add(16f, 4f, 16 * 1024);
        ok.Add(16f, 4f, 16 * 1024);
        Assert.True(ok.WithinAllocBudget);

        var over = new FrameStats();
        over.Add(16f, 4f, 70 * 1024);
        over.Add(16f, 4f, 0);
        Assert.False(over.WithinAllocBudget);
    }
}

/// <summary>Spec 011 — PF-16 : temps d'image à l'horloge murale et ralenti rapporté.</summary>
public class FrameStatsWallClockTests
{
    [Fact]
    public void PF16_Slowdown_is_the_share_of_real_time_not_simulated()
    {
        var stats = new FrameStats();
        // Real frames of 200 ms, but Godot caps the catch-up at ~66.7 ms of game time.
        for (int i = 0; i < 10; i++) stats.Add(frameMs: 200f, cpuMs: 10f, allocBytes: 0, gameMs: 200f / 3f);

        Assert.Equal(200f, stats.AvgFrameMs, 3);
        Assert.Equal(5f, stats.RealFps, 3);
        Assert.Equal(66.67f, stats.SlowdownPercent, 1);
    }

    [Fact]
    public void PF16_Without_game_time_there_is_no_slowdown()
    {
        var stats = new FrameStats();
        stats.Add(16.7f, 4f, 0);
        stats.Add(16.7f, 4f, 0);
        Assert.Equal(0f, stats.SlowdownPercent, 3);
        Assert.Equal(1000f / 16.7f, stats.RealFps, 2);
    }

    [Fact]
    public void PF16_Summary_uses_invariant_decimal_point_and_reports_slowdown()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
            var stats = new FrameStats();
            stats.Add(20.5f, 4f, 0, gameMs: 10.25f);
            var s = stats.Summary();
            Assert.Contains("avg=20.50ms", s);
            Assert.Contains("slowdown=50.0%", s);
            Assert.Contains("fps=48.8", s);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }
}
