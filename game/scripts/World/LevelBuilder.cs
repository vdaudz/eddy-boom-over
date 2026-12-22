using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Actors;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>All nodes built from a <see cref="LevelLayout"/>.</summary>
public sealed class LevelNodes
{
    public List<BombCatNode> Cats { get; } = new();
    public List<BuffCatNode> BuffCats { get; } = new();
    public List<SpringPadNode> SpringPads { get; } = new();
    public List<ChomperNode> Chompers { get; } = new();
    public List<TntNode> Tnts { get; } = new();
    public List<OctopusNode> Octopuses { get; } = new();
    public List<PickupNode> Pickups { get; } = new();
    public List<CheckpointNode> Checkpoints { get; } = new();
    public SupremeBossCatNode? Boss { get; set; }
    public ExitNode Exit { get; set; } = null!;
}

/// <summary>Instantiates Godot nodes from pure level data (spec 005/013/014).</summary>
public static class LevelBuilder
{
    public static LevelNodes Build(Node2D root, LevelLayout layout)
    {
        var nodes = new LevelNodes();
        var baker = new StaticArtBaker();
        root.AddChild(baker); // before the level: pickups ask it for their sprite in _Ready (PF-14)
        var level = new Node2D { Name = "Level" };
        root.AddChild(level);

        level.AddChild(WorldPropsNode.Create(layout));
        foreach (var pit in layout.ToxicPits) level.AddChild(ToxicPitNode.Create(pit, layout.Theme));
        foreach (var p in layout.Platforms)
        {
            float legs = p.IsOneWay && p.Rect.Width > 100f ? layout.Bounds.Bottom - p.Rect.Bottom : 0f;
            level.AddChild(PlatformNode.Create(p, legs, layout.Theme));
        }

        foreach (var b in layout.RopeBridges) level.AddChild(RopeBridgeNode.Create(b));
        foreach (var c in layout.Climbables) level.AddChild(ClimbableNode.Create(c));

        nodes.Exit = ExitNode.Create(new Vector2(layout.Exit.X, layout.Exit.Y), layout.Theme);
        level.AddChild(nodes.Exit);

        foreach (var cp in layout.Checkpoints)
        {
            var n = CheckpointNode.Create(cp.Index, new Vector2(cp.Feet.X, cp.Feet.Y));
            nodes.Checkpoints.Add(n);
            level.AddChild(n);
        }

        foreach (var sp in layout.SpringPads)
        {
            var n = SpringPadNode.Create(sp);
            nodes.SpringPads.Add(n);
            level.AddChild(n);
        }

        foreach (var pk in layout.Pickups)
        {
            var n = PickupNode.Create(pk);
            nodes.Pickups.Add(n);
            level.AddChild(n);
        }

        int id = 0;
        foreach (var t in layout.TntCrates)
        {
            var n = TntNode.Create(100 + id++, t);
            nodes.Tnts.Add(n);
            level.AddChild(n);
        }

        id = 0;
        foreach (var c in layout.Chompers)
        {
            var n = ChomperNode.Create(200 + id++, c);
            nodes.Chompers.Add(n);
            level.AddChild(n);
        }

        foreach (var o in layout.Octopuses)
        {
            var n = OctopusNode.Create(o, layout.Theme);
            nodes.Octopuses.Add(n);
            level.AddChild(n);
        }

        id = 0;
        foreach (var bc in layout.BuffCats)
        {
            var n = BuffCatNode.Create(id++, bc);
            nodes.BuffCats.Add(n);
            level.AddChild(n);
        }

        id = 0;
        foreach (var c in layout.BombCats)
        {
            var n = BombCatNode.Create(id++, c);
            nodes.Cats.Add(n);
            level.AddChild(n);
        }

        if (layout.BossArena is { } arena)
        {
            nodes.Boss = SupremeBossCatNode.Create(arena);
            level.AddChild(nodes.Boss);
        }

        // PF-13: the static decor is rendered once into texture tiles instead of every frame.
        baker.BakeDecor(level, level.GetChildren().Where(n => n is IBakedArt).Cast<CanvasItem>());
        return nodes;
    }
}
