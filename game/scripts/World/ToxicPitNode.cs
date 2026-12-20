using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>
/// Bubbling toxic acid swamp with GLSL caustic shimmer shader, concentric surface ripples,
/// curved submerged roots, foam, and steam plumes (spec 010). Drawn in front of actors.
/// </summary>
public partial class ToxicPitNode : Node2D
{
    private ToxicPitDef _def;
    private float _time;
    private AtmosphereQuality _quality = AtmosphereQuality.High;

    public static ToxicPitNode Create(ToxicPitDef def) =>
        new() { _def = def, Name = "ToxicPit", ZIndex = 6, Position = new Vector2(def.Rect.X, def.Rect.Y) };

    public override void _Ready()
    {
        var fx = FxQuality.Select(OS.GetCmdlineUserArgs(), Engine.GetArchitectureName());
        _quality = AtmosphereQuality.From(fx);
        Material = ProceduralMaterials.SwampWater();
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        // Steam plumes rise ~300 px above the surface (PF-05: off-screen pits are not redrawn).
        OnScreen.RedrawIfVisible(this, new Rect2(-60f, -320f, _def.Rect.Width + 120f, _def.Rect.Height + 380f));
    }

    public override void _Draw()
    {
        float w = _def.Rect.Width, h = _def.Rect.Height;
        // Wavy surface: one sample every 24 px plus the closing point; then the body polygon (+2 bottom corners).
        int samples = (int)MathF.Floor(w / 24f) + 1;
        int bodyCount = samples + 3;
        Span<Vector2> body = bodyCount <= Toon.MaxStackPoints ? stackalloc Vector2[bodyCount] : new Vector2[bodyCount];
        for (int i = 0; i < samples; i++)
        {
            float x = i * 24f;
            float wy = 4.5f * MathF.Sin(x * 0.018f + _time * 2.1f) + 2.8f * MathF.Sin(x * 0.047f - _time * 1.4f);
            body[i] = new Vector2(x, wy);
        }
        body[samples] = new Vector2(w, 0f);
        Span<Vector2> surface = body[..(samples + 1)];

        // Continuous multi-band vertical acid gradient.
        body[^2] = new Vector2(w, h * 0.34f);
        body[^1] = new Vector2(0f, h * 0.34f);
        Span<Color> topCols = bodyCount <= Toon.MaxStackPoints ? stackalloc Color[bodyCount] : new Color[bodyCount];
        topCols[..surface.Length].Fill(Palette.SwampSurface with { A = 0.92f });
        topCols[^2] = Palette.SwampMid with { A = 0.94f };
        topCols[^1] = Palette.SwampMid with { A = 0.94f };
        this.SpanPolygon(body, topCols);

        Toon.GradientRect(this, new Rect2(0f, h * 0.34f, w, h * 0.66f),
            Palette.SwampMid with { A = 0.95f }, Palette.SwampDeep with { A = 0.98f });

        // Soft curved submerged root silhouettes rising from the murky bottom.
        if (_quality.WaterReflections)
        {
            int rootCount = Math.Max(2, (int)(w / 360f));
            var mainCol = Palette.SwampSunken with { A = 0.22f };
            var subCol = Palette.SwampSunken with { A = 0.16f };
            for (int i = 0; i < rootCount; i++)
            {
                float bx = (i + 0.35f + 0.3f * Toon.Hash(i, 12)) * (w / rootCount);
                float dir = i % 2 == 0 ? 1f : -1f;
                float sway = MathF.Sin(_time * 0.9f + i * 1.7f) * 6f;

                var p0 = new Vector2(bx, h * 0.65f);
                var p1 = new Vector2(bx + sway * 0.5f, h * 0.38f);
                var p2 = new Vector2(bx + dir * 24f + sway, h * 0.18f);
                var p3 = new Vector2(bx + dir * 44f + sway * 1.2f, h * 0.08f);

                DrawLine(p0, p1, mainCol, 34f, true);
                DrawLine(p1, p2, mainCol, 22f, true);
                DrawLine(p2, p3, subCol, 12f, true);
                DrawCircle(p1, 12f, mainCol);
                DrawCircle(p2, 8f, mainCol);

                var branch = p1 + new Vector2(-dir * 52f, -h * 0.15f);
                DrawLine(p1, branch, subCol, 12f, true);
                DrawCircle(branch, 5f, subCol);
            }
        }

        // Animated horizontal shimmer ripples + concentric oval water rings.
        int ripples = Math.Max(3, (int)(w / 140f));
        for (int i = 0; i < ripples; i++)
        {
            float drift = (_time * (16f + 12f * Toon.Hash(i, 21)) + Toon.Hash(i, 22) * w) % (w + 120f) - 60f;
            float ry = 18f + Toon.Hash(i, 23) * 86f;
            float rw = 44f + Toon.Hash(i, 24) * 76f;
            float alpha = 0.24f + 0.15f * MathF.Sin(_time * 2.5f + i);
            DrawLine(new Vector2(MathF.Max(4f, drift), ry), new Vector2(MathF.Min(w - 4f, drift + rw), ry),
                Palette.SwampShimmer with { A = alpha }, 3f, true);
        }

        Span<Vector2> ring = stackalloc Vector2[21];
        for (int i = 0; i < Math.Max(2, (int)(w / 240f)); i++)
        {
            float phase = (_time * 0.45f + Toon.Hash(i, 41)) % 1f;
            float cx = 90f + Toon.Hash(i, 42) * (w - 180f);
            float cy = 22f + Toon.Hash(i, 43) * 52f;
            float rx = 24f + phase * 42f;
            float ry = 5f + phase * 9f;
            float a = MathF.Sin(phase * MathF.PI) * 0.42f;
            Toon.EllipsePoints(ring[..20], new Vector2(cx, cy), new Vector2(rx, ry));
            ring[20] = new Vector2(cx + rx, cy);
            this.SpanPolyline(ring, Palette.SwampShimmer with { A = a }, 2f, true);
        }

        // Foam buildup against cliff walls.
        DrawCircle(new Vector2(12f, 4f), 11f, Palette.SwampShimmer with { A = 0.65f });
        DrawCircle(new Vector2(28f, 6f), 7f, Palette.SwampShimmer with { A = 0.52f });
        DrawCircle(new Vector2(w - 12f, 4f), 11f, Palette.SwampShimmer with { A = 0.65f });
        DrawCircle(new Vector2(w - 28f, 6f), 7f, Palette.SwampShimmer with { A = 0.52f });

        // Luminous wavy surface rim + delicate ink line.
        Span<Vector2> rim = surface.Length <= Toon.MaxStackPoints ? stackalloc Vector2[surface.Length] : new Vector2[surface.Length];
        for (int i = 0; i < rim.Length; i++) rim[i] = surface[i] + new Vector2(0f, 3.5f);
        this.SpanPolyline(rim, Palette.SwampSurface.Lightened(0.2f), 6.5f, true);
        this.SpanPolyline(surface, Palette.SwampShimmer, 3.8f, true);
        for (int i = 0; i < rim.Length; i++) rim[i] = surface[i] + new Vector2(0f, -2.5f);
        this.SpanPolyline(rim, Palette.Ink with { A = 0.48f }, 1.9f, true);

        // Rising glossy bubbles (soft submerged outlines, zero harsh black specks).
        for (int i = 0; i < w / 86f; i++)
        {
            float speed = 28f + 26f * Toon.Hash(i, 1);
            float x = 18f + Toon.Hash(i, 2) * (w - 36f);
            float y = h * 0.58f - (_time * speed + Toon.Hash(i, 3) * 300f) % (h * 0.58f);
            float r = 4f + 6.5f * Toon.Hash(i, 4);
            var bc = new Vector2(x + 6f * MathF.Sin(_time * 2.8f + i), y + 10f);
            DrawCircle(bc, r, Palette.SwampShimmer with { A = 0.62f });
            DrawArc(bc, r, 0f, Mathf.Tau, 12, Palette.SwampDeep with { A = 0.34f }, 1.3f, true);
            DrawCircle(bc + new Vector2(-r * 0.3f, -r * 0.32f), r * 0.28f, Palette.White with { A = 0.72f });
        }

        // Popping bubbles with soft surface rings.
        for (int i = 0; i < w / 160f; i++)
        {
            float phase = (_time * 0.75f + Toon.Hash(i, 7)) % 1f;
            float x = 30f + Toon.Hash(i, 8) * (w - 60f);
            float r = 6f + 14f * phase;
            DrawArc(new Vector2(x, -1f), r, Mathf.Pi, Mathf.Tau, 14, Palette.Ink with { A = 0.5f * (1f - phase) }, 2f, true);
            DrawArc(new Vector2(x, -1f), MathF.Max(2f, r - 2f), Mathf.Pi, Mathf.Tau, 12, Palette.SwampShimmer with { A = 0.8f * (1f - phase) }, 1.8f, true);
        }

        // Rising toxic steam plumes.
        var mist = ProceduralTextures.MistPuff;
        int steamCount = Math.Max(1, _quality.SteamDensity);
        for (int i = 0; i < steamCount; i++)
        {
            float phase = (_time * (0.22f + 0.14f * Toon.Hash(i, 31)) + Toon.Hash(i, 32)) % 1f;
            float sx = 80f + Toon.Hash(i, 33) * (w - 160f) + MathF.Sin(_time * 1.1f + i * 2f) * 24f;
            float sy = -10f - phase * 185f;
            float sw = (72f + 60f * Toon.Hash(i, 34)) * (0.75f + phase * 0.65f);
            float sh = (90f + 70f * Toon.Hash(i, 35)) * (0.8f + phase * 0.9f);
            float a = MathF.Sin(phase * MathF.PI) * 0.36f;
            DrawTextureRect(mist, new Rect2(sx - sw * 0.5f, sy - sh * 0.5f, sw, sh), false, Palette.Steam with { A = a });
        }
    }
}
