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

    [Fact]
    public void WM08_Island_plateaus_are_clockwise_and_contain_their_nodes()
    {
        var size = new System.Numerics.Vector2(1920f, 1080f);
        (EddyBoomOver.Core.World.MapIslandId Island, string NodeId)[] pairs =
        [
            (EddyBoomOver.Core.World.MapIslandId.Swamp, "1-1"),
            (EddyBoomOver.Core.World.MapIslandId.Beach, "P-1"),
            (EddyBoomOver.Core.World.MapIslandId.Volcano, "2-1"),
            (EddyBoomOver.Core.World.MapIslandId.Mystery, "3-1"),
        ];

        foreach (var (island, nodeId) in pairs)
        {
            var poly = EddyBoomOver.Core.World.WorldMapLayout.SampleIsland(island, size, 48);
            Assert.True(poly.Length >= 24);
            Assert.True(EddyBoomOver.Core.World.WorldMapLayout.SignedArea(poly) > 0f, $"{island} should be clockwise in Y-down space");
            foreach (var p in poly)
            {
                Assert.True(float.IsFinite(p.X) && float.IsFinite(p.Y));
                Assert.InRange(p.X, 0f, size.X);
                Assert.InRange(p.Y, 0f, size.Y);
            }

            var node = LevelCatalog.FindNode(nodeId);
            Assert.NotNull(node);
            var nodePos = new System.Numerics.Vector2(node!.Value.MapNormPos.X * size.X, node.Value.MapNormPos.Y * size.Y);
            Assert.True(EddyBoomOver.Core.World.WorldMapLayout.PointInPolygon(poly, nodePos), $"{nodeId} must lie inside {island}");
        }
    }

    [Fact]
    public void WM09_Cliff_facets_extrude_downward_and_sort_back_to_front()
    {
        var size = new System.Numerics.Vector2(1920f, 1080f);
        const float cliffHeight = 46f;
        var poly = EddyBoomOver.Core.World.WorldMapLayout.SampleIsland(EddyBoomOver.Core.World.MapIslandId.Swamp, size, 48);
        var facets = EddyBoomOver.Core.World.WorldMapLayout.BuildCliffFacets(poly, cliffHeight);

        Assert.NotEmpty(facets);
        float prevY = float.NegativeInfinity;
        foreach (var f in facets)
        {
            Assert.True(float.IsFinite(f.LightBias));
            Assert.True(float.IsFinite(f.SortY));
            Assert.Equal(cliffHeight, f.BottomA.Y - f.TopA.Y, 0.01f);
            Assert.Equal(cliffHeight, f.BottomB.Y - f.TopB.Y, 0.01f);
            Assert.Equal(f.TopA.X, f.BottomA.X, 0.01f);
            Assert.Equal(f.TopB.X, f.BottomB.X, 0.01f);
            Assert.True(f.SortY >= prevY - 1e-4f, "Facets must be sorted back-to-front by SortY");
            prevY = f.SortY;
        }
    }

    [Fact]
    public void WM10_Routes_connect_adjacent_nodes_within_safe_bounds_and_move_hero()
    {
        var size = new System.Numerics.Vector2(1920f, 1080f);
        var nodes = LevelCatalog.MapNodes;
        Assert.Equal(nodes.Count - 1, EddyBoomOver.Core.World.WorldMapLayout.RouteSegmentCount);

        Span<System.Numerics.Vector2> buf = stackalloc System.Numerics.Vector2[25];
        for (int i = 0; i < EddyBoomOver.Core.World.WorldMapLayout.RouteSegmentCount; i++)
        {
            var expectedStart = new System.Numerics.Vector2(nodes[i].MapNormPos.X * size.X, nodes[i].MapNormPos.Y * size.Y);
            var expectedEnd = new System.Numerics.Vector2(nodes[i + 1].MapNormPos.X * size.X, nodes[i + 1].MapNormPos.Y * size.Y);
            EddyBoomOver.Core.World.WorldMapLayout.SampleRoute(i, size, buf);

            Assert.True(System.Numerics.Vector2.Distance(expectedStart, buf[0]) < 0.01f);
            Assert.True(System.Numerics.Vector2.Distance(expectedEnd, buf[^1]) < 0.01f);
            foreach (var p in buf)
            {
                Assert.InRange(p.X, size.X * 0.05f, size.X * 0.95f);
                Assert.InRange(p.Y, size.Y * 0.16f, size.Y * 0.84f);
            }
        }

        // Forward and reverse interpolation match along the same curve.
        var fwd = EddyBoomOver.Core.World.WorldMapLayout.EvalHeroPosition(0, 1, 0.35f, size);
        var rev = EddyBoomOver.Core.World.WorldMapLayout.EvalHeroPosition(1, 0, 0.65f, size);
        Assert.True(System.Numerics.Vector2.Distance(fwd, rev) < 0.1f);

        // Multi-hop travel starts at 0 and ends at 2, passing through 1 at t=0.5.
        var p0 = new System.Numerics.Vector2(nodes[0].MapNormPos.X * size.X, nodes[0].MapNormPos.Y * size.Y);
        var p1 = new System.Numerics.Vector2(nodes[1].MapNormPos.X * size.X, nodes[1].MapNormPos.Y * size.Y);
        var p2 = new System.Numerics.Vector2(nodes[2].MapNormPos.X * size.X, nodes[2].MapNormPos.Y * size.Y);
        Assert.True(System.Numerics.Vector2.Distance(p0, EddyBoomOver.Core.World.WorldMapLayout.EvalHeroPosition(0, 2, 0f, size)) < 0.01f);
        Assert.True(System.Numerics.Vector2.Distance(p1, EddyBoomOver.Core.World.WorldMapLayout.EvalHeroPosition(0, 2, 0.5f, size)) < 0.01f);
        Assert.True(System.Numerics.Vector2.Distance(p2, EddyBoomOver.Core.World.WorldMapLayout.EvalHeroPosition(0, 2, 1f, size)) < 0.01f);
    }

    [Fact]
    public void WM12_PixelBuffer_rasterizes_island_masks_and_sprites_deterministically()
    {
        const int w = 480, h = 270;
        var size = new System.Numerics.Vector2(w, h);
        var buf = new EddyBoomOver.Core.World.PixelBuffer(w, h);
        var mask = new bool[w * h];
        var swampPoly = EddyBoomOver.Core.World.WorldMapLayout.SampleIsland(EddyBoomOver.Core.World.MapIslandId.Swamp, size, 48);
        buf.FillPolygonMask(swampPoly, mask);

        var node = LevelCatalog.FindNode("1-1")!.Value;
        int nx = (int)(node.MapNormPos.X * w);
        int ny = (int)(node.MapNormPos.Y * h);
        Assert.True(mask[ny * w + nx], "Rasterized swamp mask must contain node 1-1");
        Assert.False(mask[0], "Top-left ocean corner must stay outside swamp mask");

        var pal = new Dictionary<char, EddyBoomOver.Core.World.Rgba32>
        {
            ['R'] = EddyBoomOver.Core.World.Rgba32.FromHex("ff0000"),
        };
        ReadOnlySpan<string> pattern =
        [
            "...",
            ".R.",
            "...",
        ];
        var ink = EddyBoomOver.Core.World.Rgba32.FromHex("1c1614");

        var s1 = new EddyBoomOver.Core.World.PixelBuffer(5, 5);
        s1.DrawSpritePattern(1, 1, pattern, pal);
        s1.ApplyOutline(ink);

        var s2 = new EddyBoomOver.Core.World.PixelBuffer(5, 5);
        s2.DrawSpritePattern(1, 1, pattern, pal);
        s2.ApplyOutline(ink);

        Assert.Equal(s1.Bytes, s2.Bytes);
        Assert.Equal(pal['R'], s1.GetPixel(2, 2));
        Assert.Equal(ink, s1.GetPixel(1, 2));
        Assert.Equal(ink, s1.GetPixel(3, 2));
        Assert.Equal(ink, s1.GetPixel(2, 1));
        Assert.Equal(ink, s1.GetPixel(2, 3));
        Assert.Equal(0, s1.GetPixel(1, 1).A); // 4-neighborhood outline leaves diagonal transparent
    }
}
