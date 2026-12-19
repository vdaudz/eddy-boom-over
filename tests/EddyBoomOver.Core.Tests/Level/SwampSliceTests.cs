using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Player;

namespace EddyBoomOver.Core.Tests.Level;

/// <summary>Spec 005: level design contract for the GDD §7.4 vertical slice.</summary>
public class SwampSliceTests
{
    private readonly LevelLayout _l = SwampSlice.Create();

    private bool IsOnSurface(Vector2 feet) => _l.SurfaceBelow(feet) is { } y && MathF.Abs(y - feet.Y) < 1f;

    [Fact]
    public void VS01_Contains_every_element_required_by_the_GDD()
    {
        Assert.NotEmpty(_l.RopeBridges);
        Assert.NotEmpty(_l.ToxicPits);
        Assert.Equal(2, _l.BombCats.Count);
        Assert.Single(_l.Chompers);
        Assert.NotEmpty(_l.TntCrates);
        Assert.True(_l.PickupsOf(PickupKind.GoldenKitten).Count() >= 20);
        Assert.NotEmpty(_l.PickupsOf(PickupKind.DefuseKit));
        Assert.NotEmpty(_l.PickupsOf(PickupKind.Tacocat));
        Assert.NotEmpty(_l.Climbables);
        Assert.NotEmpty(_l.Octopuses);
    }

    [Fact]
    public void VS01_Rope_bridge_crosses_the_toxic_pit()
    {
        var bridge = _l.RopeBridges[0];
        Assert.Contains(_l.ToxicPits, p => p.Rect.ContainsX(bridge.Mid) && p.SurfaceY > bridge.SurfaceY(bridge.Mid));
    }

    [Fact]
    public void VS02_Spawn_and_exit_stand_on_surfaces_exit_to_the_right()
    {
        Assert.True(IsOnSurface(_l.PlayerSpawn), "spawn");
        Assert.True(IsOnSurface(_l.Exit), "exit");
        Assert.True(_l.Exit.X > _l.PlayerSpawn.X + 3000f);
    }

    [Fact]
    public void VS03_Bomb_cat_patrols_stay_on_their_platform()
    {
        foreach (var cat in _l.BombCats)
        {
            Assert.True(IsOnSurface(cat.Feet), $"cat at {cat.Feet}");
            Assert.True(IsOnSurface(cat.Feet with { X = cat.PatrolMinX }), $"min {cat.PatrolMinX}");
            Assert.True(IsOnSurface(cat.Feet with { X = cat.PatrolMaxX }), $"max {cat.PatrolMaxX}");
            Assert.InRange(cat.Feet.X, cat.PatrolMinX, cat.PatrolMaxX);
        }
    }

    [Fact]
    public void VS03_Chomper_and_tnt_and_checkpoints_stand_on_surfaces()
    {
        Assert.All(_l.Chompers, c => Assert.True(IsOnSurface(c.Feet)));
        Assert.All(_l.TntCrates, t => Assert.True(IsOnSurface(t), $"tnt {t}"));
        Assert.All(_l.Checkpoints, c => Assert.True(IsOnSurface(c.Feet), $"cp {c.Feet}"));
    }

    [Fact]
    public void VS04_Golden_kittens_are_reachable()
    {
        float reach = PlayerTuning.Default.MaxReachHeight;
        foreach (var k in _l.PickupsOf(PickupKind.GoldenKitten).Concat(_l.PickupsOf(PickupKind.Tacocat)))
        {
            var p = k.Position;
            Assert.False(_l.IsInsideSolid(p), $"{p} inside rock");
            Assert.DoesNotContain(_l.ToxicPits, pit => pit.Rect.Contains(p));

            bool onClimbable = _l.Climbables.Any(c => c.Rect.Inflate(20f).Contains(p));
            // A surface within 260 px horizontally from which the kitten can be reached by
            // jumping up (≤ reach) or by falling / jumping across (surface above the kitten).
            bool nearSurface = _l.Platforms.Any(pl =>
                    pl.Rect.Inflate(260f).ContainsX(p.X) && pl.Top - p.Y <= reach - 40f && pl.Top - p.Y >= -600f)
                || _l.RopeBridges.Any(b => p.X >= b.StartX - 260f && p.X <= b.EndX + 260f &&
                                           b.SurfaceY(Math.Clamp(p.X, b.StartX, b.EndX)) - p.Y <= reach - 40f);
            Assert.True(onClimbable || nearSurface, $"{p} unreachable");
        }
    }

    [Fact]
    public void VS05_Checkpoints_are_ordered_left_to_right()
    {
        for (int i = 0; i < _l.Checkpoints.Count; i++)
        {
            Assert.Equal(i, _l.Checkpoints[i].Index);
            if (i > 0) Assert.True(_l.Checkpoints[i].Feet.X > _l.Checkpoints[i - 1].Feet.X);
        }
    }

    [Fact]
    public void VS06_Everything_is_inside_the_level_bounds()
    {
        var points = new List<Vector2> { _l.PlayerSpawn, _l.Exit };
        points.AddRange(_l.BombCats.Select(c => c.Feet));
        points.AddRange(_l.Chompers.Select(c => c.Feet));
        points.AddRange(_l.TntCrates);
        points.AddRange(_l.Checkpoints.Select(c => c.Feet));
        points.AddRange(_l.Pickups.Select(p => p.Position));
        Assert.All(points, p => Assert.True(_l.Bounds.Contains(p), $"{p} outside"));
    }
}
