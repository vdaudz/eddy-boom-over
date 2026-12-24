using EddyBoomOver.Core.Fx;
using Godot;

namespace EddyBoomOver.Game.Render;

/// <summary>What an eye expresses. The mood comes from the lid, made of the skin of the character: no eyebrow (CP-24).</summary>
/// <param name="Look">Direction of the pupil, length 0..1.</param>
/// <param name="Lid">Share of the eye covered by the upper lid: 0 = wide open, 1 = shut.</param>
/// <param name="Tilt">Slope of the lid in radians: &gt; 0 lowers its right side.</param>
/// <param name="Pupil">Radius of the pupil relative to the eye.</param>
/// <param name="Happy">Shut eyes smile instead of sleeping.</param>
public readonly record struct Gaze(Vector2 Look, float Lid, float Tilt, float Pupil, bool Happy = false);

/// <summary>Cartoon eye, drawn inside a head: white, pupil, then a lid cut in the skin.</summary>
public static class CartoonEye
{
    public static void Draw(CanvasItem c, Vector2 at, Vector2 r, in Gaze gaze, Color white, Color skin, CharacterMaterial material, float ink = 2f, float tile = Paint.Tile)
    {
        if (Paint.Inking) return;
        float lid = Mathf.Clamp(gaze.Lid, 0f, 1f);
        if (lid > 0.9f)
        {
            // Shut: a relaxed curve.
            Paint.Oval(c, at, r, skin, 0f);
            Span<Vector2> shut = stackalloc Vector2[9];
            for (int i = 0; i < shut.Length; i++)
            {
                float t = i / 8f * 2f - 1f;
                shut[i] = at + new Vector2(t * r.X, r.Y * (gaze.Happy ? 0.22f - 0.5f * (1f - t * t) : 0.32f * (1f - t * t))).Rotated(gaze.Tilt * 0.5f);
            }

            c.SpanPolyline(shut, Palette.Ink, ink * 1.15f, true);
            return;
        }

        Paint.Oval(c, at, r, white, ink);
        float p = gaze.Pupil * MathF.Min(r.X, r.Y);
        var room = new Vector2(MathF.Max(0f, r.X - p - 1f), MathF.Max(0f, r.Y - p - 1f));
        var pupil = at + gaze.Look.LimitLength(1f) * room * 0.82f + new Vector2(0f, lid * r.Y * 0.28f);
        Paint.Oval(c, pupil, new Vector2(p, p), Palette.Ink, 0f);
        Paint.Oval(c, pupil + new Vector2(-p * 0.34f, -p * 0.36f), Vector2.One * p * 0.34f, Palette.White, 0f);
        if (lid < 0.03f) return;

        // Part of the ellipse above a sloping chord.
        Span<Vector2> cap = stackalloc Vector2[16];
        float a0 = MathF.Asin(Mathf.Clamp(1f - 2f * lid, -0.98f, 0.98f));
        var grown = r + new Vector2(0.5f, 0.5f);
        for (int i = 0; i < cap.Length; i++)
        {
            float a = Mathf.Lerp(Mathf.Pi + a0, Mathf.Tau - a0, i / 15f) + gaze.Tilt;
            cap[i] = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * grown;
        }

        c.SpanColoredPolygon(cap, skin);
        ReadOnlySpan<Vector2> edge = [cap[0], cap[15]];
        c.SpanPolyline(edge, Palette.Ink, ink * 1.1f, true);
        Paint.Ink(c, cap, ink * 0.36f, Palette.Ink);
    }
}
