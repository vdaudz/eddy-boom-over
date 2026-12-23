using System.Numerics;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Level;

/// <summary>
/// "L'Enfer du Volcan" 2-1 (spec 014): volcanic hellscape featuring lava pits, mushroom spring pads,
/// 3 BuffCats with sculpted abs, and the final arena of the Chat-Bombe Suprême boss (03-boss-arena.jpg).
/// </summary>
public static class HellLevel
{
    public const float GroundY = 1500f;
    public const float LavaY = 1780f;

    public static LevelLayout Create()
    {
        var bridge1 = new RopeBridgeDef(1100f, 2100f, GroundY, 62f);
        var arenaBridge = new RopeBridgeDef(7150f, 7700f, 1140f, 36f);

        var l = new LevelLayout
        {
            Id = "2-1",
            Name = "L'Enfer du Volcan",
            Theme = LevelTheme.Hell,
            Bounds = new Aabb(0f, 0f, 9200f, 2300f),
            PlayerSpawn = new Vector2(180f, GroundY),
            Exit = new Vector2(8960f, 1240f),
            MagicSpot = new Vector2(1330f, 760f),
            BossArena = new BossArenaDef(
                BossFeet: new Vector2(8240f, GroundY),
                DefuseButtonFeet: new Vector2(7520f, GroundY),
                ArenaTriggerX: 6850f,
                ExitBarrierX: 8460f,
                MinionSpawnX: 7940f,
                MinionPatrolMinX: 6800f,
                MinionPatrolMaxX: 8000f),
        };

        // --- Solid volcanic rock ---
        Stone(l, -200f, 0f, 200f, 2300f);          // left wall
        Stone(l, 0f, GroundY, 1100f, 800f);         // A: crater entry
        Stone(l, 580f, 1080f, 380f, 100f);          // A: upper alcove (Tacocat via spring)
        Stone(l, 1200f, 820f, 240f, 70f);           // A: detour, magic item above the bridge (spec 016)
        Stone(l, 2100f, GroundY, 920f, 800f);       // B: first bastion (CP0 + BuffCat 0)
        Stone(l, 3800f, 1340f, 900f, 960f);         // C: obsidian terrace (CP1 + BuffCat 1 + BombCat 0)
        Stone(l, 4220f, 880f, 260f, 90f);           // C: rope alcove (Tacocat + Kit)
        Stone(l, 4960f, 1460f, 1380f, 840f);        // D: corridor of abs (BuffCat 2 + BombCat 1 + TNT)
        Stone(l, 6340f, GroundY, 2140f, 800f);      // E: Boss Arena floor (CP2 -> DEFUSE! -> Boss)
        Stone(l, 6820f, 1140f, 330f, 110f);         // E: left upper arena ledge (ladder)
        Stone(l, 7700f, 1140f, 240f, 110f);         // E: right arena bridge anchor
        Stone(l, 8480f, 1240f, 720f, 1060f);        // E: exit ridge (behind boss barrier)
        Stone(l, 9200f, 0f, 200f, 2300f);           // right wall

        // --- Charred wooden scaffolds (one-way) ---
        Wood(l, 1010f, 960f, 100f);                 // A: step to the detour
        Wood(l, 3120f, 1410f, 240f);                // C: scaffold 1
        Wood(l, 3460f, 1290f, 240f);                // C: scaffold 2
        Wood(l, 4480f, 880f, 70f);                  // C: rope cap
        Wood(l, 5500f, 1140f, 260f);                // D: upper plank (Tacocat via spring)
        Wood(l, 7320f, 900f, 200f);                 // E: suspended boss platform

        // --- Bridges & lava pits ---
        l.RopeBridges.Add(bridge1);
        l.RopeBridges.Add(arenaBridge);
        l.ToxicPits.Add(new ToxicPitDef(new Aabb(1100f, LavaY, 1000f, 520f)));
        l.ToxicPits.Add(new ToxicPitDef(new Aabb(3020f, LavaY, 780f, 520f)));
        l.ToxicPits.Add(new ToxicPitDef(new Aabb(4700f, LavaY, 260f, 520f)));
        l.Octopuses.Add(new OctopusDef(new Vector2(1600f, LavaY), 0.3f));

        // --- Climbables ---
        l.Climbables.Add(new ClimbableDef(new Aabb(4490f, 820f, 44f, 520f), ClimbableKind.Rope));
        l.Climbables.Add(new ClimbableDef(new Aabb(6755f, 1080f, 60f, 420f), ClimbableKind.Ladder));

        // --- Mushroom spring pads ---
        l.SpringPads.Add(new SpringPadDef(new Vector2(520f, GroundY), 1320f));
        l.SpringPads.Add(new SpringPadDef(new Vector2(5360f, 1460f), 1260f));
        l.SpringPads.Add(new SpringPadDef(new Vector2(6980f, GroundY), 1320f));
        l.SpringPads.Add(new SpringPadDef(new Vector2(7200f, GroundY), 1380f));
        l.SpringPads.Add(new SpringPadDef(new Vector2(8420f, GroundY), 1280f));

        // --- Enemies & hazards ---
        l.BuffCats.Add(new BuffCatDef(new Vector2(2620f, GroundY), 2320f, 2900f));
        l.BuffCats.Add(new BuffCatDef(new Vector2(4380f, 1340f), 4060f, 4640f));
        l.BuffCats.Add(new BuffCatDef(new Vector2(5600f, 1460f), 5160f, 5940f));

        l.BombCats.Add(new BombCatDef(new Vector2(840f, GroundY), 600f, 1040f));
        l.BombCats.Add(new BombCatDef(new Vector2(4150f, 1340f), 3920f, 4560f));
        l.BombCats.Add(new BombCatDef(new Vector2(6040f, 1460f), 5760f, 6260f));

        l.Chompers.Add(new ChomperDef(new Vector2(2940f, GroundY), -1, 0.2f));
        l.TntCrates.Add(new Vector2(2460f, GroundY));
        l.TntCrates.Add(new Vector2(3240f, 1410f));
        l.TntCrates.Add(new Vector2(5880f, 1460f));
        l.TntCrates.Add(new Vector2(5960f, 1460f));

        // --- Checkpoints ---
        l.Checkpoints.Add(new CheckpointDef(0, new Vector2(2200f, GroundY)));
        l.Checkpoints.Add(new CheckpointDef(1, new Vector2(3900f, 1340f)));
        l.Checkpoints.Add(new CheckpointDef(2, new Vector2(6560f, GroundY)));

        // --- Pickups ---
        Kit(l, 340f, GroundY - 52f);
        Kit(l, 4360f, 880f - 58f);
        Kit(l, 6660f, GroundY - 52f);
        Kit(l, 7040f, 1140f - 52f);

        Taco(l, 740f, 1080f - 58f);
        Taco(l, 4300f, 880f - 58f);
        Taco(l, 5630f, 1140f - 58f);

        Kittens(l, TrailBuilder.Line(new(280f, 1430f), new(460f, 1430f), 3));
        Kittens(l, TrailBuilder.Arc(new(520f, 1340f), new(820f, 1010f), 260f, 4));
        Kittens(l, TrailBuilder.Arc(new(1060f, 890f), new(1220f, 770f), 50f, 3));
        var b1Xs = TrailBuilder.Line(new(1180f, 0f), new(2020f, 0f), 8).Select(p => p.X);
        Kittens(l, b1Xs.Select(x => new Vector2(x, bridge1.SurfaceY(x) - 68f)));
        Kittens(l, TrailBuilder.Line(new(2360f, 1430f), new(2820f, 1430f), 5));
        Kittens(l, TrailBuilder.Arc(new(3050f, 1400f), new(3240f, 1310f), 110f, 4));
        Kittens(l, TrailBuilder.Arc(new(3440f, 1280f), new(3740f, 1260f), 120f, 4));
        Kittens(l, TrailBuilder.Line(new(4512f, 1260f), new(4512f, 920f), 5));
        Kittens(l, TrailBuilder.Line(new(5120f, 1390f), new(5420f, 1390f), 4));
        Kittens(l, TrailBuilder.Line(new(6120f, 1390f), new(6440f, 1390f), 4));
        Kittens(l, TrailBuilder.Line(new(7200f, 1060f), new(7640f, 1060f), 5));
        Kittens(l, TrailBuilder.Line(new(8560f, 1180f), new(8860f, 1180f), 4));

        return l;
    }

    private static void Stone(LevelLayout l, float x, float y, float w, float h) =>
        l.Platforms.Add(new PlatformDef(new Aabb(x, y, w, h), SurfaceKind.Stone));

    private static void Wood(LevelLayout l, float x, float y, float w) =>
        l.Platforms.Add(new PlatformDef(new Aabb(x, y, w, 24f), SurfaceKind.Wood));

    private static void Kit(LevelLayout l, float x, float y) =>
        l.Pickups.Add(new PickupDef(PickupKind.DefuseKit, new(x, y)));

    private static void Taco(LevelLayout l, float x, float y) =>
        l.Pickups.Add(new PickupDef(PickupKind.Tacocat, new(x, y)));

    private static void Kittens(LevelLayout l, IEnumerable<Vector2> points)
    {
        foreach (var p in points) l.Pickups.Add(new PickupDef(PickupKind.GoldenKitten, p));
    }
}
