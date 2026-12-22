using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Player;

namespace EddyBoomOver.Core.Tests.Level;

/// <summary>Spec 014 — HL-01..HL-04.</summary>
public class HellLevelTests
{
    private readonly LevelLayout _l = HellLevel.Create();

    private bool IsOnSurface(Vector2 feet) => _l.SurfaceBelow(feet) is { } y && MathF.Abs(y - feet.Y) < 1f;

    [Fact]
    public void HL01_Contains_required_hell_elements()
    {
        Assert.Equal("2-1", _l.Id);
        Assert.Equal(LevelTheme.Hell, _l.Theme);
        Assert.NotEmpty(_l.ToxicPits);
        Assert.NotEmpty(_l.RopeBridges);
        Assert.Contains(_l.Climbables, c => c.Kind == ClimbableKind.Ladder);
        Assert.Contains(_l.Climbables, c => c.Kind == ClimbableKind.Rope);
        Assert.NotEmpty(_l.SpringPads);
        Assert.Equal(3, _l.BuffCats.Count);
        Assert.Equal(3, _l.BombCats.Count);
        Assert.Single(_l.Chompers);
        Assert.Single(_l.Octopuses);
        Assert.NotEmpty(_l.TntCrates);
        Assert.True(_l.PickupsOf(PickupKind.GoldenKitten).Count() >= 30);
        Assert.Equal(3, _l.PickupsOf(PickupKind.Tacocat).Count());
        Assert.True(_l.PickupsOf(PickupKind.DefuseKit).Count() >= 3);
        Assert.Equal(3, _l.Checkpoints.Count);
        Assert.NotNull(_l.BossArena);
    }

    [Fact]
    public void HL02_Entities_and_patrols_stand_on_surfaces()
    {
        Assert.True(IsOnSurface(_l.PlayerSpawn), "spawn");
        Assert.True(IsOnSurface(_l.Exit), "exit");
        Assert.All(_l.Chompers, c => Assert.True(IsOnSurface(c.Feet), $"chomper {c.Feet}"));
        Assert.All(_l.TntCrates, t => Assert.True(IsOnSurface(t), $"tnt {t}"));
        Assert.All(_l.Checkpoints, c => Assert.True(IsOnSurface(c.Feet), $"cp {c.Feet}"));
        Assert.All(_l.SpringPads, s => Assert.True(IsOnSurface(s.Feet), $"spring {s.Feet}"));

        foreach (var cat in _l.BombCats)
        {
            Assert.True(IsOnSurface(cat.Feet), $"bombcat {cat.Feet}");
            Assert.True(IsOnSurface(cat.Feet with { X = cat.PatrolMinX }), $"bombcat min {cat.PatrolMinX}");
            Assert.True(IsOnSurface(cat.Feet with { X = cat.PatrolMaxX }), $"bombcat max {cat.PatrolMaxX}");
            Assert.InRange(cat.Feet.X, cat.PatrolMinX, cat.PatrolMaxX);
        }

        foreach (var buff in _l.BuffCats)
        {
            Assert.True(IsOnSurface(buff.Feet), $"buffcat {buff.Feet}");
            Assert.True(IsOnSurface(buff.Feet with { X = buff.PatrolMinX }), $"buffcat min {buff.PatrolMinX}");
            Assert.True(IsOnSurface(buff.Feet with { X = buff.PatrolMaxX }), $"buffcat max {buff.PatrolMaxX}");
            Assert.InRange(buff.Feet.X, buff.PatrolMinX, buff.PatrolMaxX);
        }

        var arena = _l.BossArena!.Value;
        Assert.True(IsOnSurface(arena.BossFeet), $"boss {arena.BossFeet}");
        Assert.True(IsOnSurface(arena.DefuseButtonFeet), $"button {arena.DefuseButtonFeet}");
    }

    [Fact]
    public void HL03_Pickups_reachable_checkpoints_ordered_and_in_bounds()
    {
        float reach = PlayerTuning.Default.MaxReachHeight;
        foreach (var k in _l.PickupsOf(PickupKind.GoldenKitten).Concat(_l.PickupsOf(PickupKind.Tacocat)))
        {
            var p = k.Position;
            Assert.False(_l.IsInsideSolid(p), $"{p} inside rock");
            Assert.DoesNotContain(_l.ToxicPits, pit => pit.Rect.Contains(p));

            bool onClimbable = _l.Climbables.Any(c => c.Rect.Inflate(20f).Contains(p));
            bool nearSurface = _l.Platforms.Any(pl =>
                    pl.Rect.Inflate(260f).ContainsX(p.X) && pl.Top - p.Y <= reach - 40f && pl.Top - p.Y >= -600f)
                || _l.RopeBridges.Any(b => p.X >= b.StartX - 260f && p.X <= b.EndX + 260f &&
                                           b.SurfaceY(Math.Clamp(p.X, b.StartX, b.EndX)) - p.Y <= reach - 40f)
                || _l.SpringPads.Any(s => MathF.Abs(p.X - s.Feet.X) <= 220f && s.Feet.Y - p.Y <= 480f);
            Assert.True(onClimbable || nearSurface, $"{p} unreachable");
        }

        for (int i = 0; i < _l.Checkpoints.Count; i++)
        {
            Assert.Equal(i, _l.Checkpoints[i].Index);
            if (i > 0) Assert.True(_l.Checkpoints[i].Feet.X > _l.Checkpoints[i - 1].Feet.X);
        }

        var points = new List<Vector2> { _l.PlayerSpawn, _l.Exit };
        points.AddRange(_l.BombCats.Select(c => c.Feet));
        points.AddRange(_l.BuffCats.Select(c => c.Feet));
        points.AddRange(_l.Chompers.Select(c => c.Feet));
        points.AddRange(_l.TntCrates);
        points.AddRange(_l.Checkpoints.Select(c => c.Feet));
        points.AddRange(_l.SpringPads.Select(s => s.Feet));
        points.AddRange(_l.Pickups.Select(p => p.Position));
        var arena = _l.BossArena!.Value;
        points.Add(arena.BossFeet);
        points.Add(arena.DefuseButtonFeet);
        Assert.All(points, p => Assert.True(_l.Bounds.Contains(p), $"{p} outside"));
    }

    [Fact]
    public void HL04_Catalog_exposes_levels()
    {
        var l1 = LevelCatalog.CreateLayout("1-1");
        var l2 = LevelCatalog.CreateLayout("2-1");
        Assert.Equal("1-1", l1.Id);
        Assert.Equal(LevelTheme.Swamp, l1.Theme);
        Assert.Equal("2-1", l2.Id);
        Assert.Equal(LevelTheme.Hell, l2.Theme);
        Assert.Throws<ArgumentException>(() => LevelCatalog.CreateLayout("9-9"));
        Assert.Contains(LevelCatalog.MapNodes, n => n.Id == "1-1" && n.IsPlayable);
        Assert.Contains(LevelCatalog.MapNodes, n => n.Id == "2-1" && n.IsPlayable && n.HasBoss);
    }
}
