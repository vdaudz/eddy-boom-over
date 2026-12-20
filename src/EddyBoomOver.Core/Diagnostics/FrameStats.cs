namespace EddyBoomOver.Core.Diagnostics;

/// <summary>
/// Per-frame performance samples (spec 011, PF-03, PF-16): real (wall-clock) frame time, game time simulated,
/// CPU time spent in the game loop,
/// managed allocations and GC collections. Used by the <c>--perfbench</c> dev mode.
/// </summary>
public sealed class FrameStats
{
    /// <summary>One frame at 60 fps.</summary>
    public const float TargetFrameMs = 1000f / 60f;

    /// <summary>A frame longer than 1.5 target frames is a visible hitch (a dropped frame).</summary>
    public const float HitchMs = TargetFrameMs * 1.5f;

    /// <summary>PF-06: average managed allocations per frame above this make the GC pause during play.</summary>
    public const long AllocBudgetBytes = 16 * 1024;

    private readonly List<float> _frames = new();
    private readonly List<float> _cpu = new();
    private readonly List<float> _render = new();
    private double _wallTotal, _gameTotal;
    private long _alloc;

    public int Count => _frames.Count;
    public float AvgFrameMs => Count == 0 ? 0f : _frames.Average();
    public float MaxFrameMs => Count == 0 ? 0f : _frames.Max();
    public float AvgCpuMs => Count == 0 ? 0f : _cpu.Average();
    public float MaxCpuMs => Count == 0 ? 0f : _cpu.Max();
    public float AvgRenderMs => Count == 0 ? 0f : _render.Average();

    /// <summary>Frames actually shown per real second.</summary>
    public float RealFps => _wallTotal <= 0 ? 0f : (float)(Count * 1000.0 / _wallTotal);

    /// <summary>PF-16: share of real time that was not simulated (Godot drops what exceeds its catch-up budget): the slow motion.</summary>
    public float SlowdownPercent => _wallTotal <= 0 ? 0f : (float)Math.Max(0.0, 100.0 * (1.0 - _gameTotal / _wallTotal));
    public int Hitches => _frames.Count(f => f > HitchMs);
    public long TotalAllocBytes => _alloc;
    public float AvgAllocBytes => Count == 0 ? 0f : (float)_alloc / Count;
    public bool WithinAllocBudget => AvgAllocBytes <= AllocBudgetBytes;
    public int Gen0Collections { get; private set; }
    public int Gen1Collections { get; private set; }
    public int Gen2Collections { get; private set; }

    /// <param name="frameMs">Real (wall-clock) duration of the frame.</param>
    /// <param name="gameMs">Game time simulated during the frame (Godot's capped delta); defaults to <paramref name="frameMs"/>.</param>
    public void Add(float frameMs, float cpuMs, long allocBytes, float renderMs = 0f, float gameMs = -1f)
    {
        _frames.Add(frameMs);
        _wallTotal += frameMs;
        _gameTotal += gameMs < 0f ? frameMs : gameMs;
        _cpu.Add(cpuMs);
        _render.Add(renderMs);
        _alloc += Math.Max(0L, allocBytes);
    }

    public void AddCollections(int gen0, int gen1, int gen2)
    {
        Gen0Collections += gen0;
        Gen1Collections += gen1;
        Gen2Collections += gen2;
    }

    /// <summary>Nearest-rank percentile of frame times (p in 0..1).</summary>
    public float FramePercentile(float p) => Percentile(_frames, p);

    public float CpuPercentile(float p) => Percentile(_cpu, p);

    private static float Percentile(List<float> values, float p)
    {
        if (values.Count == 0) return 0f;
        var sorted = values.Order().ToArray();
        int rank = (int)MathF.Ceiling(Math.Clamp(p, 0f, 1f) * sorted.Length);
        return sorted[Math.Clamp(rank - 1, 0, sorted.Length - 1)];
    }

    public string Summary() => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"frames={Count} fps={RealFps:0.0} slowdown={SlowdownPercent:0.0}% | frame avg={AvgFrameMs:0.00}ms p95={FramePercentile(0.95f):0.00} p99={FramePercentile(0.99f):0.00} max={MaxFrameMs:0.00} hitches={Hitches} | " +
        $"cpu avg={AvgCpuMs:0.00}ms p99={CpuPercentile(0.99f):0.00} max={MaxCpuMs:0.00} render avg={AvgRenderMs:0.00}ms | " +
        $"alloc avg={AvgAllocBytes / 1024f:0.0}KB/frame total={TotalAllocBytes / (1024f * 1024f):0.0}MB | gc gen0={Gen0Collections} gen1={Gen1Collections} gen2={Gen2Collections}");
}
