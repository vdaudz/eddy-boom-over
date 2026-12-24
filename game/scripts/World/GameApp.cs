using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Core.Tips;
using EddyBoomOver.Game.Dev;
using EddyBoomOver.Game.UI;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>
/// Root scene orchestrator (spec 012): manages WorldProgress persistence, opens on the TitleNode (spec 020), switches between
/// the WorldMapNode and GameWorld instances, and keeps full CLI compatibility (--selftest, --level=2-1, etc.).
/// </summary>
public partial class GameApp : Node
{
    private const string SavePath = "user://progress.json";

    private Node? _current;
    private string _lastLevelId = LevelCatalog.SwampId;

    /// <summary>Screen on display: title, map or level.</summary>
    public Node? Current => _current;

    public WorldProgress Progress { get; private set; } = null!;

    /// <summary>Tips already read, across levels and game overs; never saved: a new launch starts over (AS-05).</summary>
    public HashSet<TipSubject> SeenTips { get; } = new();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        var args = OS.GetCmdlineUserArgs();
        bool unlockAll = args.Contains("--unlock-all");
        Progress = LoadProgress(unlockAll);

        if (args.Any(a => a.StartsWith("--mapshot=")))
        {
            ShowMap();
        }
        else if (ShouldLaunchDirect(args, out var directLevel))
        {
            LaunchLevel(directLevel);
        }
        else
        {
            SwapScene(new TitleNode(ShowMap));
            var shots = args.FirstOrDefault(a => a.StartsWith("--introshots="));
            if (shots is not null || args.Contains("--selftest")) AddChild(new TitleDirector(this, shots?.Split('=', 2)[1]));
        }
    }

    private static bool ShouldLaunchDirect(string[] args, out string levelId)
    {
        levelId = LevelCatalog.SwampId;
        if (args.Contains("--selftest-hell"))
        {
            levelId = LevelCatalog.HellId;
            return true;
        }

        if (args.FirstOrDefault(a => a.StartsWith("--level=")) is { } lvl)
        {
            levelId = lvl.Split('=', 2)[1];
            return true;
        }

        // --selftest alone goes through the title screen first (TI-07).
        return args.Contains("--demo")
               || args.Contains("--magicreel")
               || args.Contains("--perfdiag")
               || args.Any(a => a.StartsWith("--screenshots=") || a.StartsWith("--fxshots=") || a.StartsWith("--magicshots=") || a.StartsWith("--charshots=") || a.StartsWith("--tipshots=") || a.StartsWith("--perfbench"));
    }

    public void ShowMap()
    {
        GetTree().Paused = false;
        var args = OS.GetCmdlineUserArgs();
        var mapSelect = args.FirstOrDefault(a => a.StartsWith("--mapselect="))?.Split('=', 2)[1];
        SwapScene(new WorldMapNode(Progress, LaunchLevel, string.IsNullOrEmpty(mapSelect) ? _lastLevelId : mapSelect));
    }

    public void LaunchLevel(string levelId)
    {
        _lastLevelId = levelId;
        GetTree().Paused = false;
        SwapScene(new GameWorld(levelId, this));
    }

    public bool RecordLevelComplete(string levelId, Tally tally, float completionTime)
    {
        bool unlockedNew = Progress.RecordCompletion(levelId, tally, completionTime);
        SaveProgress();
        return unlockedNew;
    }

    private void SwapScene(Node next)
    {
        if (_current is not null)
        {
            _current.QueueFree();
            RemoveChild(_current);
        }

        _current = next;
        AddChild(next);
    }

    private static WorldProgress LoadProgress(bool unlockAll)
    {
        if (!Godot.FileAccess.FileExists(SavePath)) return new WorldProgress(unlockAll);
        using var f = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Read);
        return f is null ? new WorldProgress(unlockAll) : WorldProgress.FromJson(f.GetAsText(), unlockAll);
    }

    private void SaveProgress()
    {
        using var f = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Write);
        f?.StoreString(Progress.ToJson());
    }
}
