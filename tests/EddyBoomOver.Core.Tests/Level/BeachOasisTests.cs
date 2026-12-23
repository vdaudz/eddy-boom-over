using EddyBoomOver.Core.Geometry;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Level;

/// <summary>Walk / jump / climb graph between surfaces, stricter than the real jump (341 px high).</summary>
internal sealed class Traversal
{
    private const float MaxGap = 320f, MaxRise = 290f, SpringRise = 450f;
    private readonly List<Aabb> _s;
    private readonly HashSet<int> _reached = new();

    public Traversal(LevelLayout l)
    {
        _s = l.Platforms.Select(p => p.Rect).Where(r => r.Top > l.Bounds.Top + 1f).ToList();
        _s.AddRange(l.RopeBridges.Select(b => new Aabb(b.StartX, b.Y, b.EndX - b.StartX, b.Sag + 1f)));
        int start = _s.FindIndex(r => r.ContainsX(l.PlayerSpawn.X) && MathF.Abs(r.Top - l.PlayerSpawn.Y) < 1f);
        var todo = new Queue<int>([start]);
        _reached.Add(start);
        while (todo.TryDequeue(out int i))
            for (int j = 0; j < _s.Count; j++)
                if ((CanJump(_s[i], _s[j]) || l.SpringPads.Any(p => Springs(p, _s[i], _s[j])) || l.Climbables.Any(c => Touches(c.Rect, _s[i]) && Touches(c.Rect, _s[j]))) && _reached.Add(j))
                    todo.Enqueue(j);
    }

    private static bool CanJump(Aabb a, Aabb b) =>
        MathF.Max(b.Left - a.Right, a.Left - b.Right) <= MaxGap && a.Top - b.Top <= MaxRise;

    private static bool Springs(SpringPadDef pad, Aabb from, Aabb to) =>
        from.ContainsX(pad.Feet.X) && MathF.Abs(from.Top - pad.Feet.Y) < 1f &&
        pad.Feet.Y - to.Top <= SpringRise && to.Left - pad.Feet.X <= MaxGap && pad.Feet.X - to.Right <= MaxGap;

    private static bool Touches(Aabb climb, Aabb s) =>
        climb.Right >= s.Left - 10f && climb.Left <= s.Right + 10f && s.Top >= climb.Top && s.Top <= climb.Bottom + 5f;

    /// <summary>True if the point is at body height above a reached surface.</summary>
    public bool Reaches(Vector2 p) =>
        _reached.Any(i => _s[i].ContainsX(p.X) && _s[i].Top - p.Y is >= -1f and <= 100f);

    /// <summary>The surface right under the point.</summary>
    public Aabb Under(Vector2 p) => _s.Where(r => r.ContainsX(p.X) && r.Top >= p.Y - 1f).MinBy(r => r.Top);
}

public class LevelCatalogTests
{
    public static TheoryData<string> Ids => new(LevelCatalog.PlayableNodes.Select(n => n.Id));

    [Theory]
    [MemberData(nameof(Ids))]
    public void MG01_Magic_item_is_a_reachable_detour(string id)
    {
        var l = LevelCatalog.CreateLayout(id);
        Assert.True(new Traversal(l).Reaches(l.MagicSpot), "magic reachable");
        Assert.False(l.IsInsideSolid(l.MagicSpot));

        // Detour: the ledge holding the item is not needed to reach the exit, and is well above the main path.
        var ledge = new Traversal(l).Under(l.MagicSpot);
        l.Platforms.RemoveAll(p => p.Rect == ledge);
        Assert.True(new Traversal(l).Reaches(l.Exit), "exit without the detour");
        Assert.True(l.PlayerSpawn.Y - ledge.Top >= 500f, "above the main path");
    }

    [Fact]
    public void BL05_Beach_is_a_map_stop_between_worlds_1_and_2()
    {
        Assert.Equal(["1-1", "P-1", "2-1"], LevelCatalog.PlayableNodes.Select(n => n.Id));
        Assert.Equal("P-1", LevelCatalog.CreateLayout("P-1").Id);

        var progress = new WorldProgress();
        Assert.False(progress.IsUnlocked("P-1"));
        progress.RecordCompletion("1-1", new Tally(1, 1, 1), 10f);
        Assert.True(progress.IsUnlocked("P-1"));
        Assert.True(progress.IsUnlocked("2-1"), "the beach stays optional");
    }
}

/// <summary>Spec 018: level design contract.</summary>
public class BeachOasisTests
{
    private readonly LevelLayout _l = BeachOasis.Create();

    private void OnSurface(Vector2 feet) =>
        Assert.True(_l.SurfaceBelow(feet) is { } y && MathF.Abs(y - feet.Y) < 1f, $"{feet} not on a surface");

    [Fact]
    public void BL01_Contains_the_beach_elements()
    {
        Assert.Equal(LevelTheme.Beach, _l.Theme);
        Assert.True(_l.Grenadiers.Count >= 3);
        Assert.Single(_l.Octopuses);
        Assert.Single(_l.RopeBridges);
        Assert.NotEmpty(_l.TntCrates);
        Assert.NotEmpty(_l.BombCats);
        Assert.True(_l.PickupsOf(PickupKind.GoldenKitten).Count() >= 20);
        Assert.Equal(3, _l.PickupsOf(PickupKind.Tacocat).Count());
        Assert.NotEmpty(_l.PickupsOf(PickupKind.DefuseKit));
    }

    [Fact]
    public void BL02_Everything_stands_on_a_surface()
    {
        OnSurface(_l.PlayerSpawn);
        OnSurface(_l.Exit);
        foreach (var g in _l.Grenadiers) OnSurface(g.Feet);
        foreach (var t in _l.TntCrates) OnSurface(t);
        foreach (var d in _l.Decor) OnSurface(d.Feet);
        foreach (var c in _l.BombCats)
        {
            OnSurface(c.Feet with { X = c.PatrolMinX });
            OnSurface(c.Feet with { X = c.PatrolMaxX });
        }

        for (int i = 0; i < _l.Checkpoints.Count; i++)
        {
            OnSurface(_l.Checkpoints[i].Feet);
            Assert.Equal(i, _l.Checkpoints[i].Index);
            if (i > 0) Assert.True(_l.Checkpoints[i].Feet.X > _l.Checkpoints[i - 1].Feet.X);
        }
    }

    [Fact]
    public void BL03_Exit_is_reachable() => Assert.True(new Traversal(_l).Reaches(_l.Exit));

    [Fact]
    public void BL04_Pickups_are_free_of_rock_and_water()
    {
        foreach (var p in _l.Pickups.Select(p => p.Position))
        {
            Assert.True(_l.Bounds.Contains(p), $"{p} outside");
            Assert.False(_l.IsInsideSolid(p), $"{p} in rock");
            Assert.DoesNotContain(_l.ToxicPits, pit => pit.Rect.Contains(p));
        }
    }

    [Fact]
    public void BL06_Drowning_ignores_invulnerability()
    {
        Assert.True(DeathCause.Drowned.IgnoresInvulnerability());
        Assert.NotEmpty(DeathGags.For(DeathCause.Drowned));
    }
}
