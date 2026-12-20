using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Geometry;
using Godot;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;

namespace EddyBoomOver.Game.Render;

/// <summary>Static level art that can be baked once into texture tiles (spec 011, PF-13).</summary>
public interface IBakedArt
{
    /// <summary>Adds generous world-space rectangles covering everything the node draws.</summary>
    void CollectArtRects(List<Aabb> into);
}

/// <summary>Draws through a delegate: used to render art into a bake viewport.</summary>
public partial class ArtProxy : Node2D
{
    private readonly Action<CanvasItem> _draw;

    public ArtProxy(Action<CanvasItem> draw) => _draw = draw;

    public override void _Draw() => _draw(this);
}

/// <summary>
/// Bakes static vector art into textures (spec 011). Godot does not batch polygons: one polygon is one draw call,
/// so the immediate-mode level decor cost ~15 000 draw calls per frame on a real GPU.
/// <list type="bullet">
/// <item>PF-13 — decor: the canvas items of the static nodes (platforms, trees, bridges, ladders, exit) are moved
/// out of the main canvas into one offscreen <see cref="World2D"/> per <c>ZIndex</c> plane. Bake viewports sharing that
/// world render each touched grid cell once; sprites show the tiles in place. Nodes keep their physics bodies, and
/// the painterly shader is anchored on MODEL_MATRIX, which the bake's canvas transform does not change.</item>
/// <item>PF-14 — sprites: small art (pickups) drawn once into a shared texture, then shown as one quad per node.</item>
/// </list>
/// Rendering over a transparent target leaves premultiplied colours: tiles and sprites use <see cref="Premultiplied"/>.
/// </summary>
public partial class StaticArtBaker : Node
{
    /// <summary>World size of one decor tile.</summary>
    public const float CellSize = 512f;

    public static StaticArtBaker? Current { get; private set; }

    /// <summary>Shared by every baked sprite so consecutive quads with the same texture batch together.</summary>
    public static readonly CanvasItemMaterial Premultiplied = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha };

    private readonly List<World2D> _worlds = new(); // keep the offscreen canvases alive
    private readonly List<SubViewport> _tiles = new();
    private readonly List<Node2D> _layers = new();
    private readonly Dictionary<string, Texture2D> _sprites = new();

    /// <summary>Texture pixels per world pixel for decor tiles: 0.75 on PC (the camera shows the world at 0.8 on a 1080p screen), 0.5 on the Pi (Low).</summary>
    public float DecorScale { get; private set; } = 0.75f;

    /// <summary>Texture pixels per world pixel for sprites: crisp even while a pickup scales up when collected.</summary>
    public float SpriteScale { get; private set; } = 2f;

    public IReadOnlyList<SubViewport> DecorTiles => _tiles;
    public IReadOnlyList<Node2D> DecorLayers => _layers;
    public int BakedNodeCount { get; private set; }

    /// <summary>Video memory used by the decor tiles (RGBA8), for the logs.</summary>
    public long DecorBytes => _tiles.Sum(t => (long)t.Size.X * t.Size.Y * 4);

    public StaticArtBaker() => Name = "StaticArt";

    public override void _EnterTree()
    {
        Current = this;
        bool low = FxQuality.Select(OS.GetCmdlineUserArgs(), Engine.GetArchitectureName()) == FxQuality.Low;
        DecorScale = low ? 0.5f : 0.75f;
        SpriteScale = low ? 1f : 2f;
    }

    public override void _ExitTree()
    {
        if (Current == this) Current = null;
    }

    /// <summary>
    /// PF-13: bakes <paramref name="nodes"/> (children of <paramref name="level"/>) into tiles, one layer per <c>ZIndex</c>.
    /// Call once the nodes are in the tree; their <c>_Draw</c> runs before the frame is rendered.
    /// </summary>
    public void BakeDecor(Node2D level, IEnumerable<CanvasItem> nodes)
    {
        float s = DecorScale;
        int px = BakeGrid.TexturePixels(CellSize, s);
        float pad = BakeGrid.PaddingPx;
        var rects = new List<Aabb>();

        foreach (var plane in nodes.GroupBy(n => n.ZIndex).OrderByDescending(g => g.Key))
        {
            var world = new World2D();
            _worlds.Add(world);
            rects.Clear();
            foreach (var node in plane)
            {
                ((IBakedArt)node).CollectArtRects(rects);
                // Leaves the main canvas: the main viewport no longer submits it. Draw order inside the plane
                // still follows the nodes' draw index (their order in the level).
                RenderingServer.CanvasItemSetParent(node.GetCanvasItem(), world.Canvas);
                BakedNodeCount++;
            }

            var layer = new Node2D
            {
                Name = $"BakedDecor_z{plane.Key}",
                ZIndex = plane.Key,
                PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off,
            };
            level.AddChild(layer);
            level.MoveChild(layer, 0);
            _layers.Add(layer);

            foreach (var cell in BakeGrid.Cells(rects, CellSize))
            {
                var r = BakeGrid.CellRect(cell, CellSize);
                var viewport = new SubViewport
                {
                    Name = $"Tile_z{plane.Key}_{cell.Col}_{cell.Row}",
                    Size = new Vector2I(px, px),
                    TransparentBg = true,
                    Disable3D = true,
                    World2D = world,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
                };
                AddChild(viewport);
                viewport.CanvasTransform = new Transform2D(new Vector2(s, 0f), new Vector2(0f, s), new Vector2(pad - r.X * s, pad - r.Y * s));
                _tiles.Add(viewport);

                // The padding is rendered (real neighbouring art) but not shown: bilinear filtering stays seamless.
                layer.AddChild(new Sprite2D
                {
                    Texture = viewport.GetTexture(),
                    Centered = false,
                    Position = new Vector2(r.X, r.Y),
                    Scale = new Vector2(1f / s, 1f / s),
                    RegionEnabled = true,
                    RegionRect = new Rect2(pad, pad, CellSize * s, CellSize * s),
                    Material = Premultiplied,
                });
            }
        }

        GD.Print($"[bake] decor: {BakedNodeCount} nodes -> {_tiles.Count} tiles of {px}px ({DecorBytes / (1024f * 1024f):0} MB), {_layers.Count} planes");
    }

    /// <summary>
    /// PF-14: texture of <paramref name="draw"/> covering <paramref name="local"/> (art-local coordinates), rendered once
    /// and shared by every caller using the same <paramref name="key"/>.
    /// </summary>
    public Texture2D Sprite(string key, Rect2 local, Action<CanvasItem> draw)
    {
        if (_sprites.TryGetValue(key, out var cached)) return cached;
        float s = SpriteScale;
        var viewport = new SubViewport
        {
            Name = $"Sprite_{key}",
            Size = new Vector2I((int)MathF.Ceiling(local.Size.X * s), (int)MathF.Ceiling(local.Size.Y * s)),
            TransparentBg = true,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
        };
        AddChild(viewport);
        viewport.CanvasTransform = new Transform2D(new Vector2(s, 0f), new Vector2(0f, s), -local.Position * s);
        viewport.AddChild(new ArtProxy(draw) { Name = "Art" });
        var texture = viewport.GetTexture();
        _sprites[key] = texture;
        return texture;
    }
}
