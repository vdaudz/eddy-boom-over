using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Progress;

/// <summary>Spec 012 — WM-xx.</summary>
public class WorldMapTests
{
    [Fact]
    public void WM01_Initial_progress_unlocks_1_1_and_locks_2_1()
    {
        var p = new WorldProgress();
        Assert.True(p.IsUnlocked("1-1"));
        Assert.False(p.IsUnlocked("2-1"));
        Assert.False(p.GetRecord("1-1").Completed);
        Assert.False(p.GetRecord("2-1").Completed);
    }

    [Fact]
    public void WM02_Completing_1_1_unlocks_2_1()
    {
        var p = new WorldProgress();
        var tally = new Tally(50, 3, 2);
        tally.CollectGoldenKitten();
        tally.CollectTacocat();
        tally.RegisterDefuse();

        bool unlockedNew = p.RecordCompletion("1-1", tally, 42.5f);

        Assert.True(unlockedNew);
        Assert.True(p.GetRecord("1-1").Completed);
        Assert.True(p.IsUnlocked("2-1"));
    }

    [Fact]
    public void WM03_Best_records_merge_without_regression_and_sum_globally()
    {
        var p = new WorldProgress();
        var good = new Tally(10, 3, 2);
        for (int i = 0; i < 8; i++) good.CollectGoldenKitten();
        good.CollectTacocat();
        good.CollectTacocat();
        good.RegisterDefuse();
        p.RecordCompletion("1-1", good, 30f);

        var worse = new Tally(10, 3, 2);
        worse.CollectGoldenKitten();
        bool unlockedAgain = p.RecordCompletion("1-1", worse, 95f);

        Assert.False(unlockedAgain);
        var r = p.GetRecord("1-1");
        Assert.Equal(8, r.BestKittens);
        Assert.Equal(2, r.BestTacocats);
        Assert.Equal(1, r.BestDefused);
        Assert.Equal(good.Score, r.BestScore);
        Assert.Equal(30f, r.BestTime);

        var hell = new Tally(30, 3, 3);
        hell.CollectTacocat();
        hell.RegisterDefuse();
        hell.RegisterDefuse();
        p.RecordCompletion("2-1", hell, 80f);

        Assert.Equal(3, p.TotalTacocatsCollected);
        Assert.Equal(3, p.TotalDefused);
        Assert.Equal(8, p.TotalKittensCollected);
        Assert.Equal(p.TotalTacocatsAll, SwampSlice.Create().PickupsOf(PickupKind.Tacocat).Count() + HellLevel.Create().PickupsOf(PickupKind.Tacocat).Count() + BeachOasis.Create().PickupsOf(PickupKind.Tacocat).Count());
        Assert.Equal(p.TotalBombCatsAll, SwampSlice.Create().BombCats.Count + HellLevel.Create().BombCats.Count + BeachOasis.Create().BombCats.Count);
    }

    [Fact]
    public void WM04_Json_roundtrip_and_corrupt_input_safety()
    {
        var p = new WorldProgress();
        var t = new Tally(50, 3, 2);
        t.CollectGoldenKitten();
        t.CollectTacocat();
        t.RegisterDefuse();
        p.RecordCompletion("1-1", t, 55.25f);

        string json = p.ToJson();
        var loaded = WorldProgress.FromJson(json);

        Assert.True(loaded.GetRecord("1-1").Completed);
        Assert.True(loaded.IsUnlocked("2-1"));
        Assert.Equal(1, loaded.GetRecord("1-1").BestKittens);
        Assert.Equal(1, loaded.GetRecord("1-1").BestTacocats);
        Assert.Equal(1, loaded.GetRecord("1-1").BestDefused);
        Assert.Equal(55.25f, loaded.GetRecord("1-1").BestTime, 0.01f);

        var empty = WorldProgress.FromJson("");
        Assert.True(empty.IsUnlocked("1-1"));
        Assert.False(empty.IsUnlocked("2-1"));

        var corrupt = WorldProgress.FromJson("{not-valid-json!!");
        Assert.True(corrupt.IsUnlocked("1-1"));
        Assert.False(corrupt.IsUnlocked("2-1"));
    }

    [Fact]
    public void WM05_Navigator_moves_and_guards_locked_or_coming_soon_nodes()
    {
        Assert.Equal(["1-1", "P-1", "2-1", "3-1"], LevelCatalog.MapNodes.Select(n => n.Id).ToArray());

        var progress = new WorldProgress();
        var nav = new WorldMapNavigator();

        Assert.Equal("1-1", nav.SelectedNode.Id);
        Assert.Equal(MapSelectResult.EnterLevel, nav.TryActivate(progress, out var id));
        Assert.Equal("1-1", id);

        // Moving left from index 0 stays clamped.
        nav.Move(-1);
        Assert.Equal(0, nav.SelectedIndex);

        // Moving right goes to the locked beach, then to locked 2-1.
        nav.Move(1);
        Assert.Equal("P-1", nav.SelectedNode.Id);
        Assert.Equal(MapSelectResult.Locked, nav.TryActivate(progress, out id));
        nav.Move(1);
        Assert.Equal("2-1", nav.SelectedNode.Id);
        Assert.Equal(MapSelectResult.Locked, nav.TryActivate(progress, out id));
        Assert.Null(id);

        // After completing 1-1, 2-1 launches.
        progress.RecordCompletion("1-1", new Tally(1, 1, 1), 10f);
        Assert.Equal(MapSelectResult.EnterLevel, nav.TryActivate(progress, out id));
        Assert.Equal("2-1", id);

        // Moving right goes to optional coming-soon 3-1.
        nav.Move(1);
        Assert.Equal("3-1", nav.SelectedNode.Id);
        Assert.Equal(MapSelectResult.ComingSoon, nav.TryActivate(progress, out id));
        Assert.Null(id);

        // Moving right past the last node stays clamped.
        nav.Move(99);
        Assert.Equal(LevelCatalog.MapNodes.Count - 1, nav.SelectedIndex);
    }

    [Fact]
    public void WM06_UnlockAll_unlocks_every_playable_level()
    {
        var p = new WorldProgress(unlockAll: true);
        Assert.True(p.UnlockAll);
        Assert.True(p.IsUnlocked("1-1"));
        Assert.True(p.IsUnlocked("2-1"));
    }
}
