using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>
/// Atmospheric overlay (Layer 7, below HUD): painted mossy foreground boulder / obsidian rock,
/// drifting fireflies or Hell embers, subtle paper grain and vignette (spec 010/014).
/// Disabled automatically in Low FX quality.
/// </summary>
public partial class SwampAtmosphereLayer : CanvasLayer
{
    private AtmosphereQuality _quality = AtmosphereQuality.High;
    private LevelTheme _theme = LevelTheme.Swamp;
    private OverlayView _view = null!;

    public SwampAtmosphereLayer() { }
    public SwampAtmosphereLayer(LevelTheme theme) => _theme = theme;

    public override void _Ready()
    {
        Name = "SwampAtmosphere";
        Layer = 7;
        FollowViewportEnabled = false;

        var fx = FxQuality.Select(OS.GetCmdlineUserArgs(), Engine.GetArchitectureName());
        _quality = AtmosphereQuality.From(fx);
        if (_quality == AtmosphereQuality.Low) return;

        // Fireflies, boulder and branch (or embers) do not belong on a sunny beach (spec 018, BL-07).
        if (_theme != LevelTheme.Beach)
        {
            _view = new OverlayView(_quality, _theme);
            AddChild(_view);
        }

        if (_quality.PaperGrain || _quality.Vignette) AddChild(new PaperOverlay(_quality));
    }

    private partial class PaperOverlay : Control
    {
        private readonly AtmosphereQuality _q;

        public PaperOverlay(AtmosphereQuality q)
        {
            _q = q;
            Name = "Paper";
            MouseFilter = MouseFilterEnum.Ignore;
            TextureRepeat = TextureRepeatEnum.Enabled;
        }

        public override void _Ready()
        {
            SetAnchorsPreset(LayoutPreset.FullRect);
            Resized += QueueRedraw;
        }

        public override void _Draw()
        {
            var size = GetViewportRect().Size;
            if (_q.PaperGrain)
                DrawTextureRect(ProceduralTextures.PaperGrain, new Rect2(Vector2.Zero, size), true, new Color(1f, 1f, 1f, 0.04f));
            if (_q.Vignette)
                DrawTextureRect(ProceduralTextures.Vignette, new Rect2(Vector2.Zero, size), false);
        }
    }

    private partial class OverlayView : Control
    {
        private readonly AtmosphereQuality _q;
        private readonly LevelTheme _theme;
        private float _time;

        public OverlayView(AtmosphereQuality q, LevelTheme theme)
        {
            _q = q;
            _theme = theme;
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Ready() => SetAnchorsPreset(LayoutPreset.FullRect);

        public override void _Process(double delta)
        {
            _time += (float)delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var size = GetViewportRect().Size;
            bool hell = _theme == LevelTheme.Hell;

            if (_q.FireflyCount > 0)
            {
                var puff = ProceduralTextures.MistPuff;
                for (int i = 0; i < _q.FireflyCount; i++)
                {
                    float baseX = Toon.Hash(i, 1) * size.X;
                    float baseY = size.Y * (0.24f + 0.66f * Toon.Hash(i, 2));
                    float speed = 0.28f + 0.35f * Toon.Hash(i, 3);
                    float x = (baseX + MathF.Sin(_time * speed + i * 2.1f) * 44f + _time * (6f + i % 4 * 2f)) % size.X;
                    float y = hell
                        ? (baseY - _time * (28f + 22f * Toon.Hash(i, 3))) % size.Y
                        : baseY + MathF.Cos(_time * speed * 1.3f + i * 1.7f) * 28f;
                    if (y < 0f) y += size.Y;
                    float pulse = 0.45f + 0.55f * MathF.Abs(MathF.Sin(_time * (1.2f + Toon.Hash(i, 4) * 1.6f) + i));
                    float r = 10f + 10f * Toon.Hash(i, 5);
                    DrawTextureRect(puff, new Rect2(x - r, y - r, r * 2f, r * 2f), false,
                        (hell ? Palette.LavaSurface : Palette.Spark) with { A = (hell ? 0.38f : 0.28f) * pulse });
                    DrawCircle(new Vector2(x, y), 2.3f, (hell ? Palette.LavaCore : Palette.ExplosionCore) with { A = 0.80f * pulse });
                }
            }

            if (_q.ForegroundSilhouettes)
            {
                float camX = GetViewport().GetCamera2D()?.GetScreenCenterPosition().X ?? 0f;
                float shift = MathF.Sin(camX * 0.002f) * 10f;
                DrawBottomLeftBoulder(size, shift, hell);
                DrawTopRightCorner(size, -shift * 0.6f, hell);
            }
        }

        private void DrawBottomLeftBoulder(Vector2 size, float shift, bool hell)
        {
            float oy = size.Y;
            float ox = shift;
            float sway = MathF.Sin(_time * 1.3f) * 3.5f;

            ReadOnlySpan<Vector2> rock =
            [
                new(ox - 18f, oy + 12f),
                new(ox - 18f, oy - 86f),
                new(ox + 34f, oy - 110f),
                new(ox + 96f, oy - 96f),
                new(ox + 158f, oy - 54f),
                new(ox + 196f, oy - 14f),
                new(ox + 210f, oy + 12f),
            ];
            this.SpanColoredPolygon(rock, (hell ? Palette.HellRockDark : Palette.StoneDeep.Darkened(0.24f)));
            this.SpanColoredPolygon([new(ox - 12f, oy - 82f), new(ox + 34f, oy - 106f), new(ox + 94f, oy - 92f), new(ox + 114f, oy - 58f), new(ox + 24f, oy - 44f)], hell ? Palette.HellRock : Palette.StoneDeep);
            Toon.HatchLines(this, new Vector2(ox + 8f, oy - 56f), new Vector2(126f, 44f), 7, 2.24f, Palette.Ink with { A = 0.30f }, 1.3f);
            Toon.Closed(this, rock, Palette.Ink with { A = 0.78f }, 2.2f);

            if (hell)
            {
                this.SpanPolyline([new(ox + 24f, oy - 98f), new(ox + 64f, oy - 64f), new(ox + 120f, oy - 36f)], Palette.LavaSurface with { A = 0.8f }, 3.2f, true);
            }
            else
            {
                ReadOnlySpan<Vector2> moss = [new(ox - 14f, oy - 86f), new(ox + 34f, oy - 112f), new(ox + 100f, oy - 96f), new(ox + 116f, oy - 74f), new(ox + 72f, oy - 68f), new(ox + 26f, oy - 80f)];
                this.SpanColoredPolygon(moss, Palette.MossDeep);
                this.SpanColoredPolygon([moss[0] + new Vector2(0f, -2f), moss[1], moss[2] + new Vector2(-6f, -1f), moss[4] + new Vector2(-6f, -8f), moss[5]], Palette.MossLush);
                Toon.Closed(this, moss, Palette.Ink with { A = 0.56f }, 1.5f);

                this.SpanPolyline([new(ox + 36f, oy - 102f), new(ox + 50f + sway * 0.5f, oy - 126f), new(ox + 68f + sway, oy - 138f)], Palette.MossDeep with { A = 0.88f }, 3.0f, true);
                this.SpanPolyline([new(ox + 52f, oy - 96f), new(ox + 74f + sway * 0.4f, oy - 114f), new(ox + 96f + sway * 0.7f, oy - 120f)], Palette.MossLush with { A = 0.9f }, 2.4f, true);
            }
        }

        private void DrawTopRightCorner(Vector2 size, float shift, bool hell)
        {
            float rx = size.X + shift;
            float sway = MathF.Sin(_time * 1.1f + 1.2f) * 3.5f;
            if (hell)
            {
                ReadOnlySpan<Vector2> stal = [new(rx + 10f, -8f), new(rx - 140f, -8f), new(rx - 106f, 44f), new(rx - 78f, 18f), new(rx - 44f, 88f), new(rx - 14f, 34f), new(rx + 10f, 52f)];
                this.SpanColoredPolygon(stal, Palette.HellRockDark with { A = 0.9f });
                Toon.Closed(this, stal, Palette.Ink with { A = 0.75f }, 2.0f);
                return;
            }

            ReadOnlySpan<Vector2> branch = [new(rx + 18f, -8f), new(rx - 138f, 16f), new(rx - 130f, 28f), new(rx + 18f, 14f)];
            this.SpanColoredPolygon(branch, Palette.TreeNearBarkDark with { A = 0.82f });
            Toon.OrganicLeafSpray(this, new Vector2(rx - 44f, 12f), 38f, 18f, -0.15f, Palette.LeafMid with { A = 0.78f }, Palette.LeafDeep with { A = 0.82f }, null, 3);
            Toon.OrganicLeafSpray(this, new Vector2(rx - 96f, 22f), 30f, 14f, 0.1f, Palette.LeafMid with { A = 0.74f }, Palette.LeafDeep with { A = 0.78f }, null, 7);
            this.SpanColoredPolygon([new(rx - 28f, 14f), new(rx - 14f, 14f), new(rx - 18f + sway, 84f), new(rx - 24f + sway * 0.6f, 58f)],
                Palette.SpanishMossDark with { A = 0.65f });
        }
    }
}
