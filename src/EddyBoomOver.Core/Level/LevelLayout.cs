using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Level;

public enum SurfaceKind
{
    /// <summary>Solid rock block, collides from every side.</summary>
    Stone,
    /// <summary>Wooden scaffold plank: one-way, can be dropped through.</summary>
    Wood,
}

public readonly record struct PlatformDef(Aabb Rect, SurfaceKind Kind)
{
    public bool IsOneWay => Kind == SurfaceKind.Wood;
    public float Top => Rect.Top;
}

/// <summary>Sagging rope bridge between two anchors at the same height.</summary>
public readonly record struct RopeBridgeDef(float StartX, float EndX, float Y, float Sag)
{
    public float Mid => (StartX + EndX) / 2f;
    public float HalfSpan => (EndX - StartX) / 2f;

    /// <summary>Walkable surface height at x (parabolic sag).</summary>
    public float SurfaceY(float x)
    {
        float u = Math.Clamp((x - Mid) / HalfSpan, -1f, 1f);
        return Y + Sag * (1f - u * u);
    }

    public bool ContainsX(float x) => x >= StartX && x <= EndX;
}

public readonly record struct ToxicPitDef(Aabb Rect)
{
    public float SurfaceY => Rect.Top;
}

public enum ClimbableKind { Ladder, Rope }

public readonly record struct ClimbableDef(Aabb Rect, ClimbableKind Kind);

public readonly record struct BombCatDef(Vector2 Feet, float PatrolMinX, float PatrolMaxX);

public readonly record struct BuffCatDef(Vector2 Feet, float PatrolMinX, float PatrolMaxX);

public readonly record struct SpringPadDef(Vector2 Feet, float BounceVelocity = 1380f)
{
    public Aabb TriggerBounds => Aabb.FromFeet(Feet, new Vector2(88f, 52f));
}

public readonly record struct ChomperDef(Vector2 Feet, int Facing, float PhaseOffset);

public readonly record struct OctopusDef(Vector2 SurfaceCenter, float PhaseOffset);

public readonly record struct CheckpointDef(int Index, Vector2 Feet);

public readonly record struct GrenadierDef(Vector2 Feet);

/// <summary>Visual mood of a level: backdrop, ground, liquid .</summary>
public enum LevelTheme { Swamp, Hell, Beach }

public enum DecorKind { Palm, ClimbPalm, Parasol, Bucket, SandCastle, Cactus, Skull }

/// <summary>Purely visual prop standing on the ground.</summary>
public readonly record struct DecorDef(DecorKind Kind, Vector2 Feet);

public enum PickupKind { GoldenKitten, Tacocat, DefuseKit }

public readonly record struct PickupDef(PickupKind Kind, Vector2 Position);

/// <summary>Pure data description of a level, consumed by the Godot LevelBuilder.</summary>
public sealed class LevelLayout
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public LevelTheme Theme { get; init; } = LevelTheme.Swamp;
    public required Aabb Bounds { get; init; }
    public required Vector2 PlayerSpawn { get; init; }
    public required Vector2 Exit { get; init; }
    /// <summary>The level's single magic item, hidden in a detour (spec 016, MG-01).</summary>
    public required Vector2 MagicSpot { get; init; }
    public List<PlatformDef> Platforms { get; } = new();
    public List<RopeBridgeDef> RopeBridges { get; } = new();
    public List<ToxicPitDef> ToxicPits { get; } = new();
    public List<ClimbableDef> Climbables { get; } = new();
    public List<BombCatDef> BombCats { get; } = new();
    public List<BuffCatDef> BuffCats { get; } = new();
    public List<SpringPadDef> SpringPads { get; } = new();
    public List<ChomperDef> Chompers { get; } = new();
    public List<OctopusDef> Octopuses { get; } = new();
    public List<GrenadierDef> Grenadiers { get; } = new();
    public List<DecorDef> Decor { get; } = new();
    public List<Vector2> TntCrates { get; } = new();
    public List<CheckpointDef> Checkpoints { get; } = new();
    public List<PickupDef> Pickups { get; } = new();
    public EddyBoomOver.Core.Enemies.BossArenaDef? BossArena { get; set; }

    public float KillY => Bounds.Bottom;

    public IEnumerable<PickupDef> PickupsOf(PickupKind kind) => Pickups.Where(p => p.Kind == kind);

    /// <summary>Height of the highest walkable surface at or below <paramref name="p"/>, or null.</summary>
    public float? SurfaceBelow(Vector2 p)
    {
        float? best = null;
        foreach (var pl in Platforms)
        {
            if (pl.Rect.ContainsX(p.X) && pl.Top >= p.Y - 0.5f && (best is null || pl.Top < best)) best = pl.Top;
        }

        foreach (var b in RopeBridges)
        {
            if (!b.ContainsX(p.X)) continue;
            float y = b.SurfaceY(p.X);
            if (y >= p.Y - 0.5f && (best is null || y < best)) best = y;
        }

        return best;
    }

    public bool IsInsideSolid(Vector2 p) =>
        Platforms.Any(pl => pl.Kind == SurfaceKind.Stone &&
                            p.X > pl.Rect.Left && p.X < pl.Rect.Right && p.Y > pl.Rect.Top && p.Y < pl.Rect.Bottom);
}
