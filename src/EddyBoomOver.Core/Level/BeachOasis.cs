using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Level;

/// <summary>
/// "L'Oasis Explosive" P-1 (spec 018). Left to right: beach with a dune, piers over the sea (octopus), palm islet
/// (rope up the palm tree = detour to the magic item above the sea), oasis bridge, pyramid, desert, EXIT.
/// </summary>
public static class BeachOasis
{
    public const float GroundY = 1500f;

    public static LevelLayout Create()
    {
        var bridge = new RopeBridgeDef(3700f, 4500f, GroundY, 45f);
        var l = new LevelLayout
        {
            Id = "P-1",
            Name = "L'Oasis Explosive",
            Theme = LevelTheme.Beach,
            Bounds = new Aabb(0f, 0f, 7600f, 2300f),
            PlayerSpawn = new Vector2(180f, GroundY),
            Exit = new Vector2(7200f, GroundY),
            MagicSpot = new Vector2(2380f, 780f),
        };

        // --- Sand & rock ---
        Stone(l, -200f, 0f, 200f, 2300f);          // left wall
        Stone(l, 0f, GroundY, 1500f, 800f);         // A: beach
        Stone(l, 1050f, 1360f, 380f, 140f);         // A: dune
        Stone(l, 2700f, GroundY, 1000f, 800f);      // C: palm islet
        Stone(l, 2260f, 840f, 300f, 70f);           // C: detour, rock floating above the sea
        Stone(l, 4500f, GroundY, 3100f, 800f);      // E: desert
        Stone(l, 4950f, 1360f, 940f, 140f);         // E: pyramid, lower step
        Stone(l, 5210f, 1220f, 420f, 140f);         // E: pyramid, top
        Stone(l, 7600f, 0f, 200f, 2300f);           // right wall

        // --- Piers & palm-top planks (one-way) ---
        Wood(l, 1640f, 1400f, 200f);
        Wood(l, 1980f, 1470f, 200f);
        Wood(l, 2320f, 1400f, 200f);
        Wood(l, 3030f, 1020f, 100f);
        Wood(l, 2740f, 920f, 100f);

        l.RopeBridges.Add(bridge);
        l.ToxicPits.Add(new ToxicPitDef(new Aabb(1500f, 1740f, 1200f, 560f)));   // sea
        l.ToxicPits.Add(new ToxicPitDef(new Aabb(3700f, 1760f, 800f, 540f)));    // oasis
        l.Octopuses.Add(new OctopusDef(new Vector2(2080f, 1740f), 0f));
        l.Climbables.Add(new ClimbableDef(new Aabb(3060f, 960f, 40f, 540f), ClimbableKind.Rope));

        // --- Enemies ---
        l.Grenadiers.Add(new GrenadierDef(new Vector2(1300f, 1360f)));
        l.Grenadiers.Add(new GrenadierDef(new Vector2(3600f, GroundY)));
        l.Grenadiers.Add(new GrenadierDef(new Vector2(5420f, 1220f)));
        l.Grenadiers.Add(new GrenadierDef(new Vector2(6900f, GroundY)));
        l.TntCrates.Add(new Vector2(3500f, GroundY));
        l.BombCats.Add(new BombCatDef(new Vector2(6350f, GroundY), 6180f, 6560f));

        l.Checkpoints.Add(new CheckpointDef(0, new Vector2(2800f, GroundY)));
        l.Checkpoints.Add(new CheckpointDef(1, new Vector2(4600f, GroundY)));
        l.Checkpoints.Add(new CheckpointDef(2, new Vector2(5990f, GroundY)));

        // --- Pickups ---
        Pickup(l, PickupKind.DefuseKit, 5700f, 1310f);
        Pickup(l, PickupKind.Tacocat, 2080f, 1250f);
        Pickup(l, PickupKind.Tacocat, 3330f, 1250f);
        Pickup(l, PickupKind.Tacocat, 5420f, 980f);
        Kittens(l, TrailBuilder.Line(new(340f, 1440f), new(820f, 1440f), 5));
        Kittens(l, TrailBuilder.Arc(new(1440f, 1330f), new(1700f, 1340f), 90f, 4));
        Kittens(l, TrailBuilder.Arc(new(1800f, 1340f), new(2020f, 1400f), 90f, 3));
        Kittens(l, TrailBuilder.Arc(new(2140f, 1400f), new(2360f, 1340f), 90f, 3));
        Kittens(l, TrailBuilder.Line(new(3080f, 1420f), new(3080f, 1100f), 4));
        Kittens(l, TrailBuilder.Arc(new(3040f, 960f), new(2800f, 860f), 70f, 4));
        var bridgeXs = TrailBuilder.Line(new(3800f, 0f), new(4400f, 0f), 7).Select(p => p.X);
        Kittens(l, bridgeXs.Select(x => new Vector2(x, bridge.SurfaceY(x) - 70f)));
        Kittens(l, TrailBuilder.Arc(new(4860f, 1430f), new(5060f, 1290f), 80f, 3));
        Kittens(l, TrailBuilder.Line(new(6640f, 1440f), new(7080f, 1440f), 5));

        // --- Decor ---
        Decor(l, DecorKind.Parasol, 470f, GroundY);
        Decor(l, DecorKind.Bucket, 620f, GroundY);
        Decor(l, DecorKind.Palm, 60f, GroundY);
        Decor(l, DecorKind.SandCastle, 860f, GroundY);
        Decor(l, DecorKind.ClimbPalm, 3110f, GroundY);
        Decor(l, DecorKind.Palm, 3400f, GroundY);
        Decor(l, DecorKind.Bucket, 2940f, GroundY);
        Decor(l, DecorKind.Palm, 4560f, GroundY);
        Decor(l, DecorKind.Palm, 4800f, GroundY);
        Decor(l, DecorKind.Cactus, 6080f, GroundY);
        Decor(l, DecorKind.Skull, 6480f, GroundY);
        Decor(l, DecorKind.Cactus, 6740f, GroundY);
        Decor(l, DecorKind.Cactus, 7060f, GroundY);
        return l;
    }

    private static void Stone(LevelLayout l, float x, float y, float w, float h) =>
        l.Platforms.Add(new PlatformDef(new Aabb(x, y, w, h), SurfaceKind.Stone));

    private static void Wood(LevelLayout l, float x, float y, float w) =>
        l.Platforms.Add(new PlatformDef(new Aabb(x, y, w, 24f), SurfaceKind.Wood));

    private static void Pickup(LevelLayout l, PickupKind kind, float x, float y) => l.Pickups.Add(new PickupDef(kind, new(x, y)));
    private static void Decor(LevelLayout l, DecorKind kind, float x, float y) => l.Decor.Add(new DecorDef(kind, new(x, y)));

    private static void Kittens(LevelLayout l, IEnumerable<Vector2> points)
    {
        foreach (var p in points) l.Pickups.Add(new PickupDef(PickupKind.GoldenKitten, p));
    }
}
