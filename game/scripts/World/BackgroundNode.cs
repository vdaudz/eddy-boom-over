using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>
/// Screen-space parallax swamp canyon (concept art 04). Layers are drawn once and
/// only their offsets change each frame (cheap on a Raspberry Pi).
/// </summary>
public partial class BackgroundNode : CanvasLayer
{
    private const float TileWidth = 2400f;
    private readonly List<(Node2D Node, float Factor, float Tile)> _layers = new();

    public override void _Ready()
    {
        Layer = -10;
        FollowViewportEnabled = false;
        AddChild(new SkyLayer());
        AddLayer(new CliffLayer(0, new Color("6d9d86"), new Color("5d8a74"), 520f, 0.85f), 0.12f);
        AddLayer(new CliffLayer(1, new Color("4f7a5f"), new Color("41684f"), 380f, 1.0f), 0.28f);
        AddLayer(new CliffLayer(2, new Color("3a5d46"), new Color("2e4c39"), 260f, 1.15f), 0.45f);
    }

    private void AddLayer(Node2D node, float factor)
    {
        AddChild(node);
        _layers.Add((node, factor, TileWidth));
    }

    public override void _Process(double delta)
    {
        var cam = GetViewport().GetCamera2D();
        if (cam is null) return;
        var center = cam.GetScreenCenterPosition();
        var size = GetViewport().GetVisibleRect().Size;
        foreach (var (node, factor, tile) in _layers)
        {
            float x = -((center.X * factor) % tile);
            float y = size.Y - 1080f + (1350f - center.Y) * factor * 0.35f;
            node.Position = new Vector2(x, y);
        }
    }

    private partial class SkyLayer : Node2D
    {
        public override void _Draw()
        {
            var size = GetViewport().GetVisibleRect().Size;
            DrawPolygon(
                [new(0, 0), new(size.X, 0), new(size.X, size.Y), new(0, size.Y)],
                [new Color("b9e3c6"), new Color("b9e3c6"), new Color("5f8f6c"), new Color("5f8f6c")]);
            // Light shafts through the canyon.
            for (int i = 0; i < 5; i++)
            {
                float x = 200f + i * 420f;
                DrawColoredPolygon([new(x, 0), new(x + 120f, 0), new(x - 120f, size.Y), new(x - 300f, size.Y)], new Color(1f, 1f, 0.85f, 0.07f));
            }
        }
    }

    private partial class CliffLayer : Node2D
    {
        private readonly int _seed;
        private readonly Color _fill;
        private readonly Color _shade;
        private readonly float _height;
        private readonly float _scale;

        public CliffLayer(int seed, Color fill, Color shade, float height, float scale)
        {
            _seed = seed;
            _fill = fill;
            _shade = shade;
            _height = height;
            _scale = scale;
        }

        public override void _Draw()
        {
            // Two tiles side by side so the wrap is seamless, plus one extra for wide screens.
            for (int t = -1; t <= 2; t++) DrawTile(t * TileWidth);
        }

        private void DrawTile(float ox)
        {
            var pts = new List<Vector2> { new(ox, 1400f) };
            int n = 9;
            for (int i = 0; i <= n; i++)
            {
                float x = ox + TileWidth * i / n;
                float top = 1080f - _height - 260f * Toon.Hash(_seed * 13 + i % n, 1) * _scale;
                pts.Add(new Vector2(x - 40f, top + 30f));
                pts.Add(new Vector2(x + 40f, top));
            }

            pts.Add(new Vector2(ox + TileWidth, 1400f));
            var arr = pts.ToArray();
            DrawColoredPolygon(arr, _fill);
            DrawPolyline(arr, _shade, 6f, true);

            // Hanging vines and stripes.
            for (int i = 0; i < 14; i++)
            {
                float x = ox + TileWidth * Toon.Hash(_seed * 31 + i, 2);
                float top = 1080f - _height - 120f * Toon.Hash(_seed + i, 5);
                float len = 60f + 160f * Toon.Hash(_seed + i, 6);
                DrawLine(new Vector2(x, top), new Vector2(x + 8f, top + len), _shade, 5f, true);
                DrawCircle(new Vector2(x + 8f, top + len), 6f, _shade);
            }
        }
    }
}
