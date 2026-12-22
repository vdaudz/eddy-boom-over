using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Level;

/// <summary>
/// "Le Marais de la Litière" 1-1, the vertical slice of GDD §7.4 (spec 005).
/// Left to right: start meadow + ladder ledge, rope bridge over the toxic pit (octopus),
/// rock pillar with the Gueule-Plante, scaffolds with TNT, high cliff, lowland with a rope alcove, EXIT.
/// </summary>
public static class SwampSlice
{
    public const float GroundY = 1500f;

    public static LevelLayout Create()
    {
        var bridge = new RopeBridgeDef(1300f, 2500f, GroundY, 55f);

        var l = new LevelLayout
        {
            Id = "1-1",
            Name = "Le Marais de la Litière",
            Bounds = new Aabb(0f, 0f, 7200f, 2300f),
            PlayerSpawn = new Vector2(180f, GroundY),
            Exit = new Vector2(6750f, 1550f),
            MagicSpot = new Vector2(850f, 750f),
        };

        // --- Solid ground & rock ---
        Stone(l, -200f, 0f, 200f, 2300f);          // left wall
        Stone(l, 0f, GroundY, 1300f, 800f);         // A: start meadow
        Stone(l, 700f, 1100f, 450f, 110f);          // A: floating ledge (ladder)
        Stone(l, 720f, 810f, 240f, 70f);            // A: detour, magic item above the ledge (spec 012)
        Stone(l, 2500f, GroundY, 600f, 800f);       // C: rock pillar
        Stone(l, 3900f, 1100f, 800f, 1200f);        // D: high cliff
        Stone(l, 4700f, 1550f, 2500f, 750f);        // E: lowland
        Stone(l, 5150f, 900f, 220f, 80f);           // E: rope alcove
        Stone(l, 7200f, 0f, 200f, 2300f);           // right wall

        // --- Wooden scaffolds (one-way) ---
        Wood(l, 1150f, 1100f, 70f);                 // ladder cap
        Wood(l, 550f, 970f, 100f);                  // A: step to the detour
        Wood(l, 3200f, 1380f, 260f);                // C: scaffold 1
        Wood(l, 3560f, 1240f, 260f);                // C: scaffold 2
        Wood(l, 5370f, 900f, 60f);                  // E: rope cap

        l.RopeBridges.Add(bridge);
        l.ToxicPits.Add(new ToxicPitDef(new Aabb(1300f, 1780f, 1200f, 520f)));   // under the rope bridge
        l.ToxicPits.Add(new ToxicPitDef(new Aabb(3100f, 1780f, 800f, 520f)));    // under the scaffolds
        l.Octopuses.Add(new OctopusDef(new Vector2(1900f, 1780f), 0f));

        l.Climbables.Add(new ClimbableDef(new Aabb(1155f, 1040f, 60f, 460f), ClimbableKind.Ladder));
        l.Climbables.Add(new ClimbableDef(new Aabb(5380f, 840f, 40f, 710f), ClimbableKind.Rope));

        // --- Enemies & hazards (GDD §7.4: 2 Chats-Bombes, 1 Gueule-Plante, TNT) ---
        l.BombCats.Add(new BombCatDef(new Vector2(900f, GroundY), 620f, 1220f));
        l.BombCats.Add(new BombCatDef(new Vector2(4300f, 1100f), 4000f, 4620f));
        l.Chompers.Add(new ChomperDef(new Vector2(3020f, GroundY), -1, 0f));
        l.TntCrates.Add(new Vector2(3400f, 1380f));
        l.TntCrates.Add(new Vector2(5950f, 1550f));
        l.TntCrates.Add(new Vector2(6030f, 1550f));

        // --- Checkpoints ---
        l.Checkpoints.Add(new CheckpointDef(0, new Vector2(2600f, GroundY)));
        l.Checkpoints.Add(new CheckpointDef(1, new Vector2(3980f, 1100f)));
        l.Checkpoints.Add(new CheckpointDef(2, new Vector2(4950f, 1550f)));

        // --- Pickups ---
        Kit(l, 430f, GroundY - 50f);
        Kit(l, 4060f, 1100f - 50f);
        Kit(l, 5260f, 900f - 60f);
        Taco(l, 760f, 1100f - 60f);
        Taco(l, 3690f, 1240f - 240f);
        Taco(l, 5200f, 900f - 60f);

        Kittens(l, TrailBuilder.Line(new(280f, 1440f), new(580f, 1440f), 4));
        Kittens(l, TrailBuilder.Arc(new(680f, 1440f), new(1120f, 1440f), 170f, 6));
        Kittens(l, TrailBuilder.Line(new(820f, 1040f), new(1100f, 1040f), 4));
        Kittens(l, TrailBuilder.Arc(new(600f, 900f), new(740f, 760f), 50f, 3));
        var bridgeXs = TrailBuilder.Line(new(1380f, 0f), new(2420f, 0f), 10).Select(p => p.X);
        Kittens(l, bridgeXs.Select(x => new Vector2(x, bridge.SurfaceY(x) - 70f)));
        Kittens(l, TrailBuilder.Line(new(2640f, 1440f), new(2900f, 1440f), 3));
        Kittens(l, TrailBuilder.Arc(new(3120f, 1420f), new(3280f, 1310f), 120f, 4));
        Kittens(l, TrailBuilder.Arc(new(3460f, 1310f), new(3620f, 1170f), 120f, 4));
        Kittens(l, TrailBuilder.Arc(new(3800f, 1170f), new(3960f, 1030f), 120f, 4));
        Kittens(l, TrailBuilder.Line(new(4120f, 1040f), new(4600f, 1040f), 6));
        Kittens(l, TrailBuilder.Line(new(4760f, 1120f), new(4900f, 1460f), 4));
        Kittens(l, TrailBuilder.Line(new(5400f, 1480f), new(5400f, 980f), 6));
        Kittens(l, TrailBuilder.Line(new(6100f, 1490f), new(6600f, 1490f), 6));

        return l;
    }

    private static void Stone(LevelLayout l, float x, float y, float w, float h) =>
        l.Platforms.Add(new PlatformDef(new Aabb(x, y, w, h), SurfaceKind.Stone));

    private static void Wood(LevelLayout l, float x, float y, float w) =>
        l.Platforms.Add(new PlatformDef(new Aabb(x, y, w, 24f), SurfaceKind.Wood));

    private static void Kit(LevelLayout l, float x, float y) => l.Pickups.Add(new PickupDef(PickupKind.DefuseKit, new(x, y)));
    private static void Taco(LevelLayout l, float x, float y) => l.Pickups.Add(new PickupDef(PickupKind.Tacocat, new(x, y)));

    private static void Kittens(LevelLayout l, IEnumerable<Vector2> points)
    {
        foreach (var p in points) l.Pickups.Add(new PickupDef(PickupKind.GoldenKitten, p));
    }
}
