using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Tips;
using EddyBoomOver.Game.Audio;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.Dev;

/// <summary>Scenarios and captures for the first-encounter tips (spec 021).</summary>
public partial class DevDirector
{
    /// <summary>1-1: the first Chat-Bombe is in sight of the spawn.</summary>
    private async Task CheckFirstTip()
    {
        await Until(() => _w.Tips.Current is not null, 4f);
        await Seconds(0.3f);
        CheckBubble("AS-01 first Chat-Bombe shows its tip", TipSubject.BombCat);
        Check("AU-08 tip open sfx played", AudioManager.Instance?.HasPlayedSfx(SfxId.TipOpen) == true);
        await Until(() => _w.Tips.Current is null, TipGuide.Duration + 0.5f);
        await Seconds(0.5f);
        Check("AS-02 tip gone and remembered", !_w.TipBubble.Visible && _w.Tips.HasSeen(TipSubject.BombCat));
        Check("AU-08 tip close sfx played", AudioManager.Instance?.HasPlayedSfx(SfxId.TipClose) == true);
    }

    private async Task CheckBossTip()
    {
        await Seconds(0.8f);
        CheckBubble("AS-01 boss shows its tip", TipSubject.Boss);
    }

    private void CheckBubble(string id, TipSubject subject)
    {
        var r = _w.TipBubble.Rect;
        var view = OnScreen.View(_w.TipBubble);
        bool whole = r.Position.X >= view.Left && r.End.X <= view.Right && r.Position.Y >= view.Top && r.End.Y <= view.Bottom;
        Check(id, _w.Tips.Current == subject && _w.TipBubble.Visible && whole && !GetTree().Paused,
            $"tip={_w.Tips.Current} rect={r} view={view}");
    }

    private async Task TipShots(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        await Seconds(0.4f);
        foreach (var (subject, x, y) in Encounters())
        {
            await Alive();
            _w.OnlyTip = subject;
            if (subject != TipSubject.BombCat) foreach (var c in _w.Nodes.Cats) c.Model.Defuse(); // they would kill the waiting hero
            Teleport(x, y);
            bool shown = await Until(() => _w.Tips.Current == subject, 6f);
            await Seconds(0.6f);
            GD.Print($"[tipshots] {subject} shown={shown}");
            await Shot(dir, $"{_w.Layout.Id}-{subject}.png");
        }

        GetTree().Quit();
    }

    /// <summary>Safe spots from where each kind of enemy of the level is in sight.</summary>
    private IEnumerable<(TipSubject, float X, float Y)> Encounters()
    {
        var n = _w.Nodes;
        var l = _w.Layout;
        if (n.Cats.Count > 0) yield return (TipSubject.BombCat, n.Cats[0].Model.PatrolMinX - 340f, n.Cats[0].Model.Position.Y);
        if (n.Octopuses.Count > 0) yield return (TipSubject.Octopus, l.ToxicPits[0].Rect.Left - 60f, l.PlayerSpawn.Y);
        if (n.Grenadiers.Count > 0) yield return (TipSubject.Grenadier, n.Grenadiers[0].Model.Feet.X - 700f, l.PlayerSpawn.Y);
        if (n.Chompers.Count > 0) yield return (TipSubject.Chomper, n.Chompers[0].Model.Position.X - 330f, n.Chompers[0].Model.Position.Y);
        if (n.BuffCats.Count > 0) yield return (TipSubject.BuffCat, n.BuffCats[0].Model.PatrolMinX - 420f, n.BuffCats[0].Model.Position.Y);
        if (n.Boss is { } boss) yield return (TipSubject.Boss, boss.Model.Arena.ArenaTriggerX + 40f, boss.Model.Arena.BossFeet.Y);
    }
}
