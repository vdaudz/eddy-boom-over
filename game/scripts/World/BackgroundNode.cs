using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.World;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>
/// 5-layer watercolor parallax swamp canyon using FoliageCanopy silhouettes and world-anchored
/// painterly shader wash (spec 010, zero hard outlines on distant planes).
/// The static layers (hills, mid forest, near silhouettes) are rendered once into a texture and shown as
/// textured quads, instead of re-submitting thousands of vector triangles every frame (spec 011, PF-07).
/// </summary>
public partial class BackgroundNode : CanvasLayer
{
    private const float TileWidth = 2400f;

    /// <summary>Bottom of every baked layer (layer-local): the ground fill ends at 1450.</summary>
    public const float BakeBottom = 1460f;

    private readonly List<(Node2D Node, float Factor, float Drift)> _layers = new();
    private readonly List<SubViewport> _baked = new();
    private LevelTheme _theme = LevelTheme.Swamp;

    public BackgroundNode() { }
    public BackgroundNode(LevelTheme theme) => _theme = theme;

    /// <summary>Render targets of the baked layers (PF-07), each updated once.</summary>
    public IReadOnlyList<SubViewport> BakedLayers => _baked;
    private float _time;
    private AtmosphereQuality _quality = AtmosphereQuality.High;

    public override void _Ready()
    {
        Layer = -10;
        FollowViewportEnabled = false;
        // Parallax is driven in _Process from the camera's rendered (interpolated) transform: run after the
        // camera has updated it, and do not interpolate the layers a second time (spec 011, PF-01).
        ProcessPriority = 100;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;

        var fx = FxQuality.Select(OS.GetCmdlineUserArgs(), Engine.GetArchitectureName());
        _quality = AtmosphereQuality.From(fx);
        var washMat = ProceduralMaterials.Backdrop();
        bool hell = _theme == LevelTheme.Hell;

        if (_theme == LevelTheme.Beach)
        {
            AddBeachLayers(washMat);
            return;
        }

        AddChild(new SkyLayer(_quality, _theme));
        if (hell)
        {
            AddLayer(new FarHillsLayer(0, new Color("5a1f1f"), new Color("a3351d"), 470f, 128f, true) { Material = washMat, Name = "FarHills" }, 0.08f, bakeTop: 420f);
            if (_quality.MistLayers >= 2)
                AddLayer(new MistBandLayer(1, 560f, 0.34f, 1.05f, Palette.AshMist), 0.14f, drift: 11f);
            AddLayer(new MidForestLayer(2, new Color("3f1b1d"), new Color("2a1417"), new Color("1a0b0d"), 340f, 92f, true) { Material = washMat, Name = "MidForest" }, 0.24f, bakeTop: 220f);
            if (_quality.MistLayers >= 3)
                AddLayer(new MistBandLayer(3, 690f, 0.26f, 0.88f, new Color("8c2d19")), 0.31f, drift: -7f);
            AddLayer(new NearTreeSilhouetteLayer(4, new Color("291416"), new Color("1b0c0e"), 230f, true) { Material = washMat, Name = "NearTrees" }, 0.42f, bakeTop: 290f);
        }
        else
        {
            AddLayer(new FarHillsLayer(0, Palette.HillFar.Lightened(0.08f), new Color("d9e4cf").Lerp(Palette.HillFar, 0.3f), 430f, 82f) { Material = washMat, Name = "FarHills" }, 0.08f, bakeTop: 540f);
            if (_quality.MistLayers >= 2)
                AddLayer(new MistBandLayer(1, 560f, 0.38f, 1.05f, Palette.Mist), 0.14f, drift: 9f);
            AddLayer(new MidForestLayer(2, Palette.HillMid.Lightened(0.06f), Palette.TreeMid, Palette.TreeMidDark, 330f, 70f) { Material = washMat, Name = "MidForest" }, 0.24f, bakeTop: 240f);
            if (_quality.MistLayers >= 3)
                AddLayer(new MistBandLayer(3, 690f, 0.28f, 0.88f, Palette.Mist), 0.31f, drift: -6f);
            AddLayer(new NearTreeSilhouetteLayer(4, Palette.TreeMid.Lerp(Palette.TreeMidDark, 0.55f), Palette.TreeNearCanopyDark.Lightened(0.08f), 230f) { Material = washMat, Name = "NearTrees" }, 0.42f, bakeTop: 310f);
        }
    }

    /// <param name="bakeTop">Top of the layer's drawing (layer-local, measured with ~50 px margin); baked when set.</param>
    private void AddLayer(Node2D node, float factor, float drift = 0f, float? bakeTop = null)
    {
        Node2D shown = node;
        if (bakeTop is { } top) shown = Bake(node, top);
        else AddChild(node);
        _layers.Add((shown, factor, drift));
    }

    private Node2D Bake(Node2D layer, float top)
    {
        float scale = _quality == AtmosphereQuality.Low ? 0.5f : 1f;
        var viewport = new SubViewport
        {
            Name = $"{layer.Name}Bake",
            Size = new Vector2I((int)(TileWidth * scale), (int)MathF.Ceiling((BakeBottom - top) * scale)),
            TransparentBg = true,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
        };
        AddChild(viewport);
        viewport.CanvasTransform = new Transform2D(new Vector2(scale, 0f), new Vector2(0f, scale), new Vector2(0f, -top * scale));
        viewport.AddChild(layer);
        _baked.Add(viewport);

        var premultiplied = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha };
        var holder = new Node2D { Name = $"{layer.Name}Tiles" };
        var texture = viewport.GetTexture();
        for (int t = -1; t <= 2; t++)
        {
            holder.AddChild(new Sprite2D
            {
                Texture = texture,
                Centered = false,
                Position = new Vector2(t * TileWidth, top),
                Scale = new Vector2(1f / scale, 1f / scale),
                TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
                Material = premultiplied,
            });
        }

        AddChild(holder);
        return holder;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        var viewport = GetViewport();
        if (viewport.GetCamera2D() is null) return;
        var size = viewport.GetVisibleRect().Size;
        var center = viewport.CanvasTransform.AffineInverse() * (size * 0.5f);
        foreach (var (node, factor, drift) in _layers)
        {
            float x = SwampBackdrop.WrapOffset(center.X + _time * drift, factor, TileWidth);
            float y = size.Y - 1080f + (1350f - center.Y) * factor * 0.28f;
            node.Position = new Vector2(x, y);
        }
    }

    private partial class SkyLayer : Node2D
    {
        private readonly AtmosphereQuality _quality;
        private readonly LevelTheme _theme;

        public SkyLayer(AtmosphereQuality quality, LevelTheme theme)
        {
            _quality = quality;
            _theme = theme;
        }

        public override void _Draw()
        {
            var size = GetViewport().GetVisibleRect().Size;
            float midY = size.Y * 0.44f;
            bool hell = _theme == LevelTheme.Hell;
            if (hell)
            {
                Toon.GradientRect(this, new Rect2(0f, 0f, size.X, midY), Palette.HellSkyTop, Palette.HellSkyMid);
                Toon.GradientRect(this, new Rect2(0f, midY, size.X, size.Y - midY), Palette.HellSkyMid, Palette.HellSkyHorizon);
            }
            else
            {
                Toon.GradientRect(this, new Rect2(0f, 0f, size.X, midY), new Color("9ebdb2"), new Color("bdd4c6"));
                Toon.GradientRect(this, new Rect2(0f, midY, size.X, size.Y - midY), new Color("bdd4c6"), new Color("d9e4cf"));
            }

            var tex = ProceduralTextures.MistPuff;
            var cloudCol = hell ? Palette.AshMist : Palette.Mist;
            for (int i = 0; i < 6; i++)
            {
                float cx = Toon.Hash(i, 1) * size.X;
                float cy = 80f + Toon.Hash(i, 2) * size.Y * 0.34f;
                float w = 480f + Toon.Hash(i, 3) * 520f;
                float h = 110f + Toon.Hash(i, 4) * 90f;
                DrawTextureRect(tex, new Rect2(cx - w * 0.5f, cy - h * 0.5f, w, h), false,
                    cloudCol with { A = (hell ? 0.36f : 0.28f) + 0.14f * Toon.Hash(i, 5) });
            }

            if (hell)
            {
                // Glowing volcanic sun/ember halo behind distant peaks.
                var sun = new Vector2(size.X * 0.72f, size.Y * 0.58f);
                Toon.Glow(this, sun, 280f, Palette.LavaSurface with { A = 0.28f });
                Toon.Glow(this, sun, 160f, Palette.LavaCore with { A = 0.22f });
            }
            else
            {
                int rays = _quality.MistLayers > 1 ? 5 : 2;
                for (int i = 0; i < rays; i++)
                {
                    float x = 160f + i * (size.X / rays);
                    float topW = 90f + 70f * Toon.Hash(i, 9);
                    float botW = topW * 2.4f;
                    this.SpanColoredPolygon(
                        [new(x, 0f), new(x + topW, 0f), new(x - 190f + botW, size.Y), new(x - 190f, size.Y)],
                        new Color(0.98f, 1f, 0.9f, 0.08f));
                }
            }
        }
    }

    private partial class FarHillsLayer : Node2D
    {
        private readonly int _seed;
        private readonly Color _crest;
        private readonly Color _base;
        private readonly float _height;
        private readonly float _amp;
        private readonly bool _hell;

        public FarHillsLayer(int seed, Color crest, Color baseColor, float height, float amp, bool hell = false)
        {
            _seed = seed;
            _crest = crest;
            _base = baseColor;
            _height = height;
            _amp = amp;
            _hell = hell;
        }

        public override void _Draw()
        {
            const int samples = 48;
            var ridge = SwampBackdrop.BuildRidge(TileWidth, 1080f - _height, _amp, samples, _seed);
            for (int t = -1; t <= 2; t++) DrawTile(t * TileWidth, ridge);
        }

        private void DrawTile(float ox, float[] ridge)
        {
            int n = ridge.Length - 1;
            var pts = new List<Vector2>(n + 3);
            var cols = new List<Color>(n + 3);
            for (int i = 0; i <= n; i++)
            {
                pts.Add(new Vector2(ox + TileWidth * i / n, ridge[i]));
                cols.Add(_crest);
            }

            pts.Add(new Vector2(ox + TileWidth, 1450f));
            cols.Add(_base);
            pts.Add(new Vector2(ox, 1450f));
            cols.Add(_base);
            this.SpanPolygon(pts.ToArray(), cols.ToArray());

            if (!_hell) return;
            // Distant smoking volcanoes with glowing lava veins.
            for (int i = 0; i < 2; i++)
            {
                float vx = ox + (i == 0 ? 640f : 1780f);
                float baseY = 1080f - _height + 160f;
                float peakY = 1080f - _height - (i == 0 ? 150f : 110f);
                this.SpanColoredPolygon([new(vx - 340f, baseY), new(vx - 52f, peakY), new(vx + 52f, peakY), new(vx + 340f, baseY)], _crest.Darkened(0.22f));
                this.SpanColoredPolygon([new(vx - 46f, peakY), new(vx + 46f, peakY), new(vx + 24f, peakY + 26f), new(vx - 24f, peakY + 26f)], Palette.LavaSurface with { A = 0.85f });
                this.SpanPolyline([new(vx - 12f, peakY + 14f), new(vx - 36f, peakY + 140f), new(vx - 18f, baseY - 20f)], Palette.LavaSurface with { A = 0.55f }, 9f, true);
                this.SpanPolyline([new(vx + 16f, peakY + 18f), new(vx + 48f, peakY + 170f), new(vx + 26f, baseY - 10f)], Palette.LavaCore with { A = 0.35f }, 5f, true);
                Toon.Glow(this, new Vector2(vx, peakY + 6f), 110f, Palette.LavaSurface with { A = 0.32f });
            }
        }
    }

    private partial class MistBandLayer : Node2D
    {
        private readonly int _seed;
        private readonly float _centerY;
        private readonly float _alpha;
        private readonly float _scale;
        private readonly Color _color;

        public MistBandLayer(int seed, float centerY, float alpha, float scale, Color color)
        {
            _seed = seed;
            _centerY = centerY;
            _alpha = alpha;
            _scale = scale;
            _color = color;
        }

        public override void _Draw()
        {
            var tex = ProceduralTextures.MistPuff;
            for (int t = -1; t <= 2; t++)
            {
                float ox = t * TileWidth;
                for (int i = 0; i < 8; i++)
                {
                    float cx = ox + (i + 0.5f) * (TileWidth / 8f) + (Toon.Hash(_seed + i, 1) - 0.5f) * 140f;
                    float cy = _centerY + (Toon.Hash(_seed + i, 2) - 0.5f) * 70f;
                    float w = (460f + 360f * Toon.Hash(_seed + i, 3)) * _scale;
                    float h = (140f + 90f * Toon.Hash(_seed + i, 4)) * _scale;
                    DrawTextureRect(tex, new Rect2(cx - w * 0.5f, cy - h * 0.5f, w, h), false,
                        _color with { A = _alpha * (0.7f + 0.3f * Toon.Hash(_seed + i, 5)) });
                }
            }
        }
    }

    private partial class MidForestLayer : Node2D
    {
        private readonly int _seed;
        private readonly Color _hill;
        private readonly Color _tree;
        private readonly Color _treeDark;
        private readonly float _height;
        private readonly float _amp;
        private readonly bool _hell;

        public MidForestLayer(int seed, Color hill, Color tree, Color treeDark, float height, float amp, bool hell = false)
        {
            _seed = seed;
            _hill = hill;
            _tree = tree;
            _treeDark = treeDark;
            _height = height;
            _amp = amp;
            _hell = hell;
        }

        public override void _Draw()
        {
            const int samples = 44;
            var ridge = SwampBackdrop.BuildRidge(TileWidth, 1080f - _height, _amp, samples, _seed + 5);
            var trees = SwampBackdrop.BuildTrees(TileWidth, _seed + 19, 8, 220f);
            for (int t = -1; t <= 2; t++) DrawTile(t * TileWidth, ridge, trees);
        }

        private void DrawTile(float ox, float[] ridge, SwampTreeDef[] trees)
        {
            int n = ridge.Length - 1;
            var pts = new List<Vector2>(n + 3);
            var cols = new List<Color>(n + 3);
            for (int i = 0; i <= n; i++)
            {
                pts.Add(new Vector2(ox + TileWidth * i / n, ridge[i]));
                cols.Add(_hill);
            }

            pts.Add(new Vector2(ox + TileWidth, 1450f));
            cols.Add(_hell ? Palette.LavaMid.Lerp(_hill, 0.72f) : _hill.Lerp(Palette.Mist, 0.28f));
            pts.Add(new Vector2(ox, 1450f));
            cols.Add(_hell ? Palette.LavaMid.Lerp(_hill, 0.72f) : _hill.Lerp(Palette.Mist, 0.28f));
            this.SpanPolygon(pts.ToArray(), cols.ToArray());

            foreach (var tr in trees)
            {
                int idx = Math.Clamp((int)MathF.Round(tr.X / TileWidth * n), 0, n);
                float baseY = ridge[idx] + 34f;
                if (_hell)
                    DrawObsidianSpire(this, new Vector2(ox + tr.X, baseY + 120f), tr.Height * 0.72f, tr.TrunkWidth * 1.6f, _tree, tr.Seed);
                else
                    DrawBranchingSilhouette(this, new Vector2(ox + tr.X, baseY), tr, _tree with { A = 0.72f }, _treeDark with { A = 0.65f }, 0.62f, 240f);
            }
        }
    }

    private partial class NearTreeSilhouetteLayer : Node2D
    {
        private readonly int _seed;
        private readonly Color _trunk;
        private readonly Color _canopy;
        private readonly float _height;
        private readonly bool _hell;

        public NearTreeSilhouetteLayer(int seed, Color trunk, Color canopy, float height, bool hell = false)
        {
            _seed = seed;
            _trunk = trunk;
            _canopy = canopy;
            _height = height;
            _hell = hell;
        }

        public override void _Draw()
        {
            var trees = SwampBackdrop.BuildTrees(TileWidth, _seed + 41, 6, 310f);
            for (int t = -1; t <= 2; t++)
            {
                float ox = t * TileWidth;
                foreach (var tr in trees)
                {
                    float baseY = 1080f - _height + 70f + (Toon.Hash(tr.Seed, 21) - 0.5f) * 35f;
                    if (_hell)
                        DrawObsidianSpire(this, new Vector2(ox + tr.X, baseY + 220f), tr.Height * 0.95f, tr.TrunkWidth * 2.1f, _trunk, tr.Seed);
                    else
                        DrawBranchingSilhouette(this, new Vector2(ox + tr.X, baseY), tr, _trunk with { A = 0.80f }, _canopy with { A = 0.74f }, 0.92f, 360f);
                }

                var haze = _hell ? Palette.LavaMid.Lerp(_trunk, 0.55f) : _trunk.Lerp(Palette.Mist, 0.35f);
                Toon.GradientRect(this, new Rect2(ox, 1080f - _height + 40f, TileWidth, 140f),
                    haze with { A = 0.0f }, _trunk.Darkened(0.08f) with { A = 0.88f });
                Toon.GradientRect(this, new Rect2(ox, 1080f - _height + 180f, TileWidth, 420f),
                    _trunk.Darkened(0.08f) with { A = 0.88f }, _canopy with { A = 0.96f });
            }
        }
    }

    private static void DrawObsidianSpire(CanvasItem c, Vector2 root, float height, float width, Color fill, int seed)
    {
        float lean = (Toon.Hash(seed, 3) - 0.5f) * 90f;
        float hw = width * 0.5f;
        Vector2[] spire =
        [
            root + new Vector2(-hw, 0f),
            root + new Vector2(-hw * 0.55f + lean * 0.4f, -height * 0.55f),
            root + new Vector2(lean, -height),
            root + new Vector2(hw * 0.6f + lean * 0.45f, -height * 0.5f),
            root + new Vector2(hw, 0f),
        ];
        c.SpanColoredPolygon(spire, fill with { A = 0.88f });
        c.SpanPolyline([root + new Vector2(lean * 0.25f, -height * 0.1f), root + new Vector2(lean * 0.6f, -height * 0.52f)],
            Palette.LavaSurface with { A = 0.28f }, 3f, true);
    }

    private static void DrawBranchingSilhouette(CanvasItem c, Vector2 root, SwampTreeDef tr, Color fill, Color shade, float scale, float rootExtend)
    {
        int facing = tr.Lean >= 0f ? 1 : -1;
        var plan = FoliageCanopy.Build(new System.Numerics.Vector2(root.X, root.Y), tr.Height * scale, tr.CanopyRadius * 1.45f * scale, facing, tr.Seed);

        // Extend lower trunk straight down into ground/mist so it never floats above the horizon.
        float baseW = plan.Branches.Length > 0 ? plan.Branches[0].WidthA * 0.72f : 26f * scale;
        Toon.TaperedFill(c, [new Vector2(root.X, root.Y + rootExtend), root], baseW * 1.32f, baseW, fill);

        foreach (var br in plan.Branches)
        {
            var a = new Vector2(br.A.X, br.A.Y);
            var b = new Vector2(br.B.X, br.B.Y);
            Toon.TaperedFill(c, [a, b], br.WidthA * 0.72f, br.WidthB * 0.72f, fill);
        }

        foreach (var l in plan.Leaves)
        {
            var col = fill.Lerp(shade, 1f - l.Shade);
            Toon.OrganicLeafSpray(c, new Vector2(l.Pos.X, l.Pos.Y), l.Rx * 1.18f, l.Ry * 1.14f, l.Rotation, col, shade with { A = fill.A * 0.9f }, null, tr.Seed);
        }

        foreach (var ma in plan.MossAnchors)
        {
            float mLen = (36f + 64f * Toon.Hash(tr.Seed + (int)ma.X, 41)) * scale;
            c.SpanColoredPolygon(
                [new(ma.X - 4f, ma.Y), new(ma.X + 4f, ma.Y), new(ma.X + 2f, ma.Y + mLen * 0.65f), new(ma.X, ma.Y + mLen)],
                shade with { A = 0.55f });
        }
    }
}
