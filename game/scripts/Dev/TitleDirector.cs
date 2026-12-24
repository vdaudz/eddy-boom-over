using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Title;
using EddyBoomOver.Game.Audio;
using EddyBoomOver.Game.UI;
using EddyBoomOver.Game.World;
using Godot;

namespace EddyBoomOver.Game.Dev;

/// <summary>
/// Dev tooling of the title screen (spec 020), before any level exists:
///   --selftest         plays the opening with real key events, then starts the usual scenarios
///   --introshots=DIR   PNG of each step, then opens the map and quits (can be combined with --write-movie)
/// </summary>
public partial class TitleDirector : Node
{
    private readonly GameApp _app;
    private readonly string? _shotDir;

    public TitleDirector(GameApp app, string? shotDir)
    {
        _app = app;
        _shotDir = shotDir;
        Name = "TitleDirector";
    }

    public override async void _Ready()
    {
        try
        {
            if (_shotDir is null) await SelfTest();
            else await Shots(_shotDir);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[dev] title crashed: {e}");
            GetTree().Quit(2);
        }
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<bool> Until(Func<bool> cond, float timeout)
    {
        ulong end = Time.GetTicksMsec() + (ulong)(timeout * 1000f);
        while (!cond() && Time.GetTicksMsec() < end) await Frames(1);
        return cond();
    }

    /// <summary>The Jump key: the one the map would also read to start a level.</summary>
    private async Task PressJump()
    {
        var key = Enum.Parse<Key>(DefaultBindings.For(GameActions.Jump).Keys[0]);
        Godot.Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = true });
        await Frames(3);
        Godot.Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = false });
        await Frames(2);
    }

    private async Task SelfTest()
    {
        await Frames(2);
        var title = _app.Current as TitleNode;
        DevDirector.Check("TI-01 the game opens on the intro", title is { Sequence.Phase: TitlePhase.Fuse }, $"scene={_app.Current?.Name}");
        await PressJump();
        DevDirector.Check("TI-02 a press skips to the title", title is { Sequence.Phase: TitlePhase.Title }, $"phase={title?.Sequence.Phase}");
        await PressJump();
        await Until(() => _app.Current is not TitleNode, 5f);
        await Frames(10);
        DevDirector.Check("TI-07 the map opens, no level started", _app.Current is WorldMapNode, $"scene={_app.Current?.Name}");
        DevDirector.Check("AU-08 intro sfx played",
            AudioManager.Instance is { } am && am.HasPlayedSfx(SfxId.TitleFuse) && am.HasPlayedSfx(SfxId.TitleStinger) && am.HasPlayedSfx(SfxId.TitleStart),
            $"fuse={AudioManager.Instance?.HasPlayedSfx(SfxId.TitleFuse)} stinger={AudioManager.Instance?.HasPlayedSfx(SfxId.TitleStinger)} start={AudioManager.Instance?.HasPlayedSfx(SfxId.TitleStart)}");
        DevDirector.Check("AU-08 world map music playing", AudioManager.Instance?.CurrentTrack == MusicTrackId.WorldMap && AudioManager.Instance.IsMusicPlaying,
            $"track={AudioManager.Instance?.CurrentTrack} playing={AudioManager.Instance?.IsMusicPlaying}");
        QueueFree();
        _app.LaunchLevel(Core.Level.LevelCatalog.SwampId);
    }

    private async Task Shots(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        var s = ((TitleNode)_app.Current!).Sequence;
        await Until(() => s.FuseProgress > 0.5f, 20f);
        await Shot(dir, "01-fuse.png");
        await Until(() => s.SinceImage > 0.2f, 20f);
        await Shot(dir, "02-boom.png");
        await Until(() => s.Phase == TitlePhase.Title && s.SinceImage > 4f, 60f);
        await Shot(dir, "03-title.png");
        await PressJump();
        await Until(() => _app.Current is WorldMapNode, 20f);
        await Frames(40);
        await Shot(dir, "04-map.png");
        GetTree().Quit();
    }

    private async Task Shot(string dir, string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var path = System.IO.Path.Combine(dir, name);
        GD.Print($"[introshots] {path} {GetViewport().GetTexture().GetImage().SavePng(path)}");
    }
}
