using System.Diagnostics;
using EddyBoomOver.Core.Diagnostics;
using Godot;

namespace EddyBoomOver.Game.Dev;

/// <summary>
/// Samples every frame (spec 011, PF-03, PF-16): wall-clock frame time, simulated game time, main-thread CPU time of the game loop and
/// managed allocations / GC collections. CPU is timed from the first physics step of the frame to the end
/// of the deferred-call flush that runs the <c>_Draw</c> callbacks (rendering itself excluded).
/// </summary>
public partial class PerfProbe : Node
{
    public FrameStats Stats { get; } = new();
    private readonly System.Text.StringBuilder _csv = new("draw_calls,wall_ms,game_ms,physics_ms,process_ms,render_ms,alloc_bytes,gc_total,label,ticks\n");
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private long _lastAlloc;
    private int _g0, _g1, _g2;
    private bool _started;
    private double _physStart = -1, _procStart = -1, _physMs, _frameMs, _wallMs, _lastProc = -1, _drawStart, _renderMs;

    private readonly Callable _endOfFrame;

    public PerfProbe()
    {
        _endOfFrame = Callable.From(EndOfFrame);
        Name = "PerfProbe";
        ProcessMode = ProcessModeEnum.Always;
        ProcessPriority = int.MaxValue;
    }

    /// <summary>Free-form tag written in the CSV (e.g. the player's X).</summary>
    public Func<string>? Label { get; set; }

    public string Csv => _csv.ToString();

    private int _ticks; // physics steps run in the current frame
    private double Now => _clock.Elapsed.TotalMilliseconds;

    public override void _Ready()
    {
        RenderingServer.FramePreDraw += () => _drawStart = Now;
        RenderingServer.FramePostDraw += () => _renderMs = Now - _drawStart;
        GetTree().PhysicsFrame += () => { _ticks++; if (_physStart < 0) _physStart = Now; };
        GetTree().ProcessFrame += () =>
        {
            _procStart = Now;
            // PF-16: real frame time; Godot's delta is capped by the catch-up budget and hides the slow motion.
            _wallMs = _lastProc >= 0 ? _procStart - _lastProc : 0;
            _lastProc = _procStart;
            _physMs = _physStart >= 0 ? _procStart - _physStart : 0;
            _physStart = -1;
        };
    }

    public void Begin()
    {
        _lastAlloc = GC.GetAllocatedBytesForCurrentThread();
        _g0 = GC.CollectionCount(0);
        _g1 = GC.CollectionCount(1);
        _g2 = GC.CollectionCount(2);
        _started = true;
    }

    public void End()
    {
        if (!_started) return;
        _started = false;
        Stats.AddCollections(GC.CollectionCount(0) - _g0, GC.CollectionCount(1) - _g1, GC.CollectionCount(2) - _g2);
    }

    public override void _Process(double delta)
    {
        if (!_started || _procStart < 0) return;
        _frameMs = delta * 1000.0;
        // Queued after every redraw requested during _Process: runs once the frame's _Draw calls are done.
        _endOfFrame.CallDeferred();
    }

    private void EndOfFrame()
    {
        if (!_started) return;
        if (_wallMs <= 0) return; // first frame after attaching: no previous frame to time against
        double procMs = Now - _procStart;
        long alloc = GC.GetAllocatedBytesForCurrentThread();
        Stats.Add((float)_wallMs, (float)(_physMs + procMs), alloc - _lastAlloc, (float)_renderMs, (float)_frameMs);
        _csv.Append(System.Globalization.CultureInfo.InvariantCulture, $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)},{_wallMs:0.000},{_frameMs:0.000},{_physMs:0.000},{procMs:0.000},{_renderMs:0.000},{alloc - _lastAlloc},{GC.CollectionCount(0)},{Label?.Invoke()},{_ticks}\n");
        _ticks = 0;
        _lastAlloc = GC.GetAllocatedBytesForCurrentThread(); // the probe's own CSV line is not the game's
    }
}
