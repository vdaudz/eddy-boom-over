using EddyBoomOver.Core.World;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Beach backdrop (spec 014): sunny sky, sea horizon, then two planes of dunes with palm silhouettes.</summary>
public partial class BackgroundNode
{
    private void AddBeachLayers(Material? wash)
    {
        AddChild(new BeachSkyLayer());
        AddLayer(new SeaBandLayer { Name = "SeaBand" }, 0.04f, bakeTop: 480f);
        AddLayer(new DunesLayer(3, new Color("f0dba6"), new Color("dcbf84"), new Color("8fb08a"), 480f, 40f, 170f, 4) { Material = wash, Name = "FarDunes" }, 0.13f, bakeTop: 320f);
        AddLayer(new DunesLayer(8, new Color("e6c583"), new Color("c79d5d"), new Color("5f9468"), 380f, 55f, 270f, 5) { Material = wash, Name = "NearDunes" }, 0.27f, bakeTop: 260f);
    }

    private partial class BeachSkyLayer : Node2D
    {
        public override void _Draw()
        {
            var size = GetViewport().GetVisibleRect().Size;
            float mid = size.Y * 0.4f;
            Toon.GradientRect(this, new Rect2(0f, 0f, size.X, mid), new Color("4fb7dc"), new Color("a5e0e2"));
            Toon.GradientRect(this, new Rect2(0f, mid, size.X, size.Y - mid), new Color("a5e0e2"), new Color("fdeebb"));

            var sun = new Vector2(size.X * 0.72f, size.Y * 0.2f);
            Toon.Glow(this, sun, 330f, new Color("fff3b0") with { A = 0.75f });
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.Tau / 12f + ring * 0.12f;
                    DrawArc(sun, 88f + ring * 24f, a, a + 0.2f, 6, Palette.White with { A = 0.75f - 0.2f * ring }, 5f, true);
                }

            Toon.Circle(this, sun, 62f, new Color("ffd84a"), 3f);

            for (int i = 0; i < 5; i++)
            {
                var at = new Vector2((i + 0.2f + 0.5f * Toon.Hash(i, 51)) * size.X / 5f, 90f + 200f * Toon.Hash(i, 52));
                float s = 0.7f + 0.6f * Toon.Hash(i, 53);
                for (int pass = 0; pass < 2; pass++)
                {
                    var col = pass == 0 ? new Color("7fb9c9") : Palette.White;
                    var o = at + new Vector2(0f, pass == 0 ? 5f : 0f);
                    this.SpanColoredPolygon([o + new Vector2(-120f, 20f) * s, o + new Vector2(-40f, 2f) * s, o + new Vector2(80f, 0f) * s, o + new Vector2(170f, 20f) * s], col);
                    DrawCircle(o + new Vector2(-40f, 0f) * s, 24f * s, col);
                    DrawCircle(o + new Vector2(0f, -14f) * s, 34f * s, col);
                    DrawCircle(o + new Vector2(44f, 0f) * s, 25f * s, col);
                }
            }

            // Seagulls.
            for (int i = 0; i < 5; i++)
            {
                var g = new Vector2(size.X * (0.2f + 0.08f * i), 260f + 46f * Toon.Hash(i, 61));
                DrawArc(g + new Vector2(-9f, 0f), 10f, Mathf.Pi + 0.3f, Mathf.Tau - 0.2f, 8, Palette.InkSoft, 2.6f, true);
                DrawArc(g + new Vector2(9f, 0f), 10f, Mathf.Pi + 0.2f, Mathf.Tau - 0.3f, 8, Palette.InkSoft, 2.6f, true);
            }
        }
    }

    private partial class SeaBandLayer : Node2D
    {
        public override void _Draw()
        {
            for (int t = -1; t <= 2; t++)
            {
                float ox = t * TileWidth;
                Toon.GradientRect(this, new Rect2(ox, 540f, TileWidth, 150f), new Color("3aa5c4"), new Color("8fdcd8"));
                DrawRect(new Rect2(ox, 690f, TileWidth, 760f), new Color("8fdcd8"));
                for (int i = 0; i < 40; i++)
                {
                    float w = 30f + 60f * Toon.Hash(i, 2);
                    var p = new Vector2(ox + Toon.Hash(i, 1) * (TileWidth - w), 548f + 130f * Toon.Hash(i, 3));
                    DrawLine(p, p + new Vector2(w, 0f), Palette.White with { A = 0.45f }, 2.5f, true);
                }
            }
        }
    }

    private partial class DunesLayer(int seed, Color crest, Color foot, Color palm, float height, float amp, float palmHeight, int palms) : Node2D
    {
        public override void _Draw()
        {
            const int samples = 60;
            var ridge = SwampBackdrop.BuildRidge(TileWidth, 1080f - height, amp, samples, seed);
            for (int t = -1; t <= 2; t++)
            {
                float ox = t * TileWidth;
                for (int i = 0; i < palms; i++)
                {
                    float x = (i + 0.2f + 0.6f * Toon.Hash(seed + i, 1)) * TileWidth / palms;
                    float y = ridge[(int)(x / TileWidth * samples)] + 14f;
                    PropArt.Palm(this, new Vector2(ox + x, y), palmHeight * (0.75f + 0.4f * Toon.Hash(seed + i, 2)), palmHeight * 0.5f * (Toon.Hash(seed + i, 3) - 0.5f), seed + i, palm);
                }

                var pts = new Vector2[samples + 3];
                var cols = new Color[samples + 3];
                for (int i = 0; i <= samples; i++)
                {
                    pts[i] = new Vector2(ox + TileWidth * i / samples, ridge[i]);
                    cols[i] = crest;
                }

                pts[^2] = new Vector2(ox + TileWidth, 1450f);
                pts[^1] = new Vector2(ox, 1450f);
                cols[^2] = cols[^1] = foot;
                this.SpanPolygon(pts, cols);
                this.SpanPolyline(pts.AsSpan(0, samples + 1), crest.Lightened(0.35f), 5f, true);
            }
        }
    }
}
