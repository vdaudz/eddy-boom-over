using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.Fx;

/// <summary>
/// Cartoon mushroom cloud (spec 007, VP-09). Timeline: flash + comic burst + shockwave at the real blast radius →
/// stem and lobed cap pop up (a screaming cat head for a Chat-Bombe) with the comic word →
/// the cloud chars to black with glowing cracks → it dissolves into smoke puffs.
/// Embers, flames, debris and smoke come from <see cref="FxSystem.Explosion"/>.
/// </summary>
public partial class ExplosionFx : Node2D
{
    private const float Life = 1.9f;
    private const float CharAt = 0.85f;
    private const float DissolveAt = 1.3f;

    private static readonly Color CharOuter = new("26211e");
    private static readonly Color CharInner = new("453b35");
    private static readonly Color CharLight = new("62564d");

    // Cap bumps: (x, y, radius) in units of the cap size, around the main ellipse.
    private static readonly Vector3[] Bumps =
    [
        new(-0.74f, 0.06f, 0.2f), new(-0.56f, 0.3f, 0.19f), new(-0.3f, 0.42f, 0.18f), new(0f, 0.46f, 0.18f),
        new(0.3f, 0.42f, 0.18f), new(0.56f, 0.3f, 0.19f), new(0.74f, 0.06f, 0.2f),
        new(-0.34f, -0.4f, 0.22f), new(0f, -0.48f, 0.21f), new(0.34f, -0.4f, 0.22f),
    ];

    private float _t;
    private float _radius;
    private float _seed;
    private bool _catFace;
    private bool _dissolved;
    private string _word = "BOUM !";

    public static ExplosionFx Create(Vector2 center, float radius, string word, bool catFace = false)
        => new() { Position = center, _radius = radius, _word = word, _catFace = catFace, _seed = center.X * 0.37f + center.Y, ZIndex = 1, Name = "Explosion" };

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (!_dissolved && _t >= DissolveAt)
        {
            // The charred cloud breaks up into drifting smoke puffs.
            _dissolved = true;
            if (FxSystem.Current is { } fx)
            {
                var cap = GlobalPosition + CapCenter(1f);
                for (int i = 0; i < Bumps.Length; i++)
                {
                    var b = Bumps[i];
                    float s = _radius * 0.16f;
                    fx.Emit(FxKind.Smoke, cap + new Vector2(b.X, b.Y) * _radius, new Vector2(b.X * 90f, -30f + b.Y * 60f), 0.9f + 0.05f * i, s, s * 1.8f,
                        (i % 2 == 0 ? Palette.SmokeDark : Palette.Smoke) with { A = 0.8f }, gravity: -30f, drag: 1.2f);
                }
            }
        }

        if (_t > Life) QueueFree();
        QueueRedraw();
    }

    private static float EaseOut(float k) => 1f - MathF.Pow(1f - Mathf.Clamp(k, 0f, 1f), 3f);

    private Vector2 CapCenter(float grow) => new(0f, -_radius * 1.3f * grow - _radius * 0.06f * MathF.Max(0f, _t - 0.3f));

    public override void _Draw()
    {
        float r = _radius;
        float grow = MathF.Min(1.12f, Toon.Pop(_t, 11f));
        float heat = 1f - Mathf.SmoothStep(CharAt, CharAt + 0.35f, _t);
        float alpha = 1f - Mathf.SmoothStep(DissolveAt - 0.05f, DissolveAt + 0.3f, _t);

        // --- Comic burst behind everything ---
        if (_t < 0.3f)
        {
            float a = 1f - Mathf.SmoothStep(0.16f, 0.3f, _t);
            float br = r * (0.55f + 0.6f * EaseOut(_t / 0.16f));
            Toon.Poly(this, Toon.Star(stackalloc Vector2[26],Vector2.Zero, br, br * 0.62f, _seed + _t * 1.5f), Palette.ExplosionCore with { A = a }, 6f * a);
        }

        if (alpha > 0.01f && grow > 0.08f) DrawMushroom(r, grow, heat, alpha);

        // --- Shockwave: reaches the real blast radius ---
        if (_t < 0.36f)
        {
            float k = _t / 0.36f;
            float rr = r * (0.25f + 0.8f * EaseOut(k));
            DrawArc(Vector2.Zero, rr, 0f, Mathf.Tau, 56, Palette.Ink with { A = 0.5f * (1f - k) }, 18f * (1f - k) + 3f, true);
            DrawArc(Vector2.Zero, rr, 0f, Mathf.Tau, 56, Palette.White with { A = 1f - k }, 14f * (1f - k) + 1f, true);
        }

        DrawWord(r);
    }

    private void DrawMushroom(float r, float grow, float heat, float alpha)
    {
        Color Heat(Color hot, Color cold) => cold.Lerp(hot, heat) with { A = alpha };
        var ink = Palette.Ink with { A = alpha };
        var outer = Heat(Palette.Fire, CharOuter);
        var mid = Heat(Palette.Explosion, CharInner);
        var light = Heat(Palette.ExplosionCore, CharLight);

        var cap = CapCenter(grow);
        float cs = r * 1.2f * grow * (1f + 0.25f * (1f - alpha)); // swells while dissolving
        float wob = _t * 5f;

        // --- Stem with a flared foot and a collar ring ---
        float top = cap.Y + cs * 0.3f;
        float foot = r * 0.38f;
        float w = r * 0.17f * MathF.Min(1f, grow);
        ReadOnlySpan<Vector2> stem =
        [
            new(-w, top), new(w, top), new(w * 1.1f, Mathf.Lerp(top, foot, 0.6f)), new(w * 2.3f, foot),
            new(-w * 2.3f, foot), new(-w * 1.1f, Mathf.Lerp(top, foot, 0.6f)),
        ];
        this.SpanColoredPolygon(stem, outer);
        this.SpanColoredPolygon([new(-w * 0.45f, top), new(w * 0.5f, top), new(w * 0.6f, foot), new(-w * 0.7f, foot)], mid);
        this.SpanColoredPolygon([new(-w * 0.1f, top), new(w * 0.25f, top), new(w * 0.2f, foot), new(-w * 0.25f, foot)], light);
        Toon.Closed(this, stem, ink, 5f);
        float collarY = Mathf.Lerp(top, foot, 0.42f);
        var collar = Toon.EllipsePoints(stackalloc Vector2[24],new Vector2(0f, collarY), new Vector2(r * 0.42f * grow, r * 0.085f * grow));
        this.SpanColoredPolygon(collar, mid);
        Toon.Closed(this, collar, ink, 4.5f);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[16],new Vector2(0f, collarY - r * 0.015f), new Vector2(r * 0.3f * grow, r * 0.04f * grow)), light);

        // --- Cap: main ellipse + bumps, one pass per layer so they merge under a single outline ---
        Span<Vector2> bp = stackalloc Vector2[Bumps.Length];
        Span<float> br = stackalloc float[Bumps.Length];
        for (int i = 0; i < Bumps.Length; i++)
        {
            var b = Bumps[i];
            float wig = 1f + 0.06f * MathF.Sin(wob + i * 1.9f);
            bp[i] = new Vector2(b.X, b.Y) * cs * wig;
            br[i] = b.Z * cs * wig;
        }

        var rad = new Vector2(0.72f, 0.5f) * cs;
        Span<Vector2> earL = stackalloc Vector2[3], earR = stackalloc Vector2[3];
        if (_catFace)
        {
            float tw = 0.03f * MathF.Sin(_t * 30f);
            earL[0] = cap + new Vector2(-0.66f, -0.2f) * cs; earL[1] = cap + new Vector2(-0.62f + tw, -0.92f) * cs; earL[2] = cap + new Vector2(-0.16f, -0.46f) * cs;
            earR[0] = cap + new Vector2(0.66f, -0.2f) * cs; earR[1] = cap + new Vector2(0.62f + tw, -0.92f) * cs; earR[2] = cap + new Vector2(0.16f, -0.46f) * cs;
            Toon.Poly(this, earL, outer, 0f);
            Toon.Poly(this, earR, outer, 0f);
            Toon.Closed(this, earL, ink, 6f);
            Toon.Closed(this, earR, ink, 6f);
        }

        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[32],cap, rad + new Vector2(6f, 6f)), ink);
        for (int i = 0; i < bp.Length; i++) DrawCircle(cap + bp[i], br[i] + 6f, ink);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[32],cap, rad), outer);
        for (int i = 0; i < bp.Length; i++) DrawCircle(cap + bp[i], br[i], outer);
        if (_catFace)
        {
            // Ears merge with the head; pale inner ear.
            this.SpanColoredPolygon([earL[0].Lerp(earL[2], 0.3f), earL[1].Lerp(cap, 0.18f), earL[2]], mid);
            this.SpanColoredPolygon([earR[0].Lerp(earR[2], 0.3f), earR[1].Lerp(cap, 0.18f), earR[2]], mid);
        }

        var lift = new Vector2(0f, -0.06f * cs);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[32],cap + lift, rad * 0.86f), mid);
        for (int i = 0; i < bp.Length; i++) DrawCircle(cap + bp[i] * 0.84f + lift, br[i] * 0.8f, mid);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[24],cap + new Vector2(-0.12f, -0.2f) * cs, rad * new Vector2(0.55f, 0.42f)), light);
        for (int i = 7; i < bp.Length; i++) DrawCircle(cap + bp[i] * 0.8f + lift, br[i] * 0.55f, light);

        // Glowing cracks once charred.
        if (heat < 0.7f)
        {
            var glow = Palette.Fire with { A = alpha * (1f - heat) * (0.6f + 0.4f * MathF.Sin(_t * 22f)) };
            for (int i = 0; i < 5; i++)
            {
                float h = Toon.Hash(i, (int)_seed);
                var a = cap + new Vector2(-0.55f + i * 0.27f, 0.2f + 0.2f * h) * cs;
                this.SpanPolyline([a, a + new Vector2(0.05f, 0.1f) * cs, a + new Vector2(-0.02f, 0.2f) * cs], glow, 4f, true);
            }
        }

        if (_catFace) DrawCatFace(cap, cs, heat, alpha);
    }

    /// <summary>Screaming cat face on the cap: bulging bloodshot eyes, fanged mouth. Squints into glowing slits once charred.</summary>
    private void DrawCatFace(Vector2 cap, float cs, float heat, float alpha)
    {
        var ink = Palette.Ink with { A = alpha };
        var shakeV = new Vector2(MathF.Sin(_t * 70f), MathF.Cos(_t * 57f)) * cs * 0.012f * heat;
        Span<Vector2> slit = stackalloc Vector2[14];
        for (int side = -1; side <= 1; side += 2)
        {
            float er = cs * (side < 0 ? 0.2f : 0.235f) * (0.9f + 0.1f * MathF.Sin(_t * 18f + side));
            var e = cap + new Vector2(side * 0.3f, side < 0 ? -0.1f : -0.14f) * cs + shakeV * side;
            if (heat > 0.35f)
            {
                DrawCircle(e, er + 5f, ink);
                DrawCircle(e, er, Palette.White with { A = alpha });
                // Bloodshot veins from the rim.
                var vein = Palette.TntRed with { A = alpha * 0.85f };
                for (int i = 0; i < 5; i++)
                {
                    var d = Vector2.FromAngle(i * 1.3f + side);
                    this.SpanPolyline([e + d * er * 0.95f, e + d.Rotated(0.25f) * er * 0.7f, e + d.Rotated(-0.1f) * er * 0.5f], vein, 2.2f, true);
                }

                var pupil = e + new Vector2(side * 0.12f, 0.08f) * er + shakeV * 2f;
                DrawCircle(pupil, er * 0.2f, ink);
                DrawCircle(e + new Vector2(-0.35f, -0.4f) * er, er * 0.16f, Palette.White with { A = alpha });
            }
            else
            {
                Toon.EllipsePoints(slit, e, new Vector2(er * 0.95f, er * 0.28f), side * 0.3f);
                this.SpanColoredPolygon(slit, Palette.Explosion with { A = alpha });
                Toon.Closed(this, slit, ink, 3.5f);
                DrawCircle(e, er * 0.14f, Palette.TntRed with { A = alpha });
            }
        }

        // Mouth.
        float open = heat > 0.35f ? 1f + 0.12f * MathF.Sin(_t * 26f) : 0.45f;
        var m = cap + new Vector2(0f, 0.26f) * cs;
        var mouth = Toon.EllipsePoints(stackalloc Vector2[20],m, new Vector2(0.13f, 0.2f * open) * cs);
        this.SpanColoredPolygon(mouth, Palette.Mouth.Darkened(0.35f) with { A = alpha });
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[14],m + new Vector2(0f, 0.1f * open) * cs, new Vector2(0.085f, 0.08f * open) * cs), Palette.Pink with { A = alpha });
        Toon.Closed(this, mouth, ink, 5f);
        for (int side = -1; side <= 1; side += 2)
        {
            var f0 = m + new Vector2(side * 0.085f, -0.15f * open) * cs;
            Toon.Poly(this, [f0 + new Vector2(-0.03f, 0f) * cs, f0 + new Vector2(0.03f, 0f) * cs, f0 + new Vector2(0f, 0.1f) * cs], Palette.White with { A = alpha }, 2.5f * alpha);
        }
    }

    /// <summary>Comic lettering on a spiky burst, extruded like a comic-book sound effect.</summary>
    private void DrawWord(float r)
    {
        const float wordLife = 1.15f;
        if (_t > wordLife) return;
        float fade = 1f - Mathf.Clamp((_t - (wordLife - 0.2f)) / 0.2f, 0f, 1f);
        float pop = Toon.Pop(MathF.Max(0f, _t - 0.03f), 16f) * 1.12f;
        if (pop <= 0.08f) return;
        float tilt = -0.11f + 0.05f * MathF.Sin(_t * 30f) * MathF.Exp(-_t * 5f);
        float ws = r / 180f;
        DrawSetTransform(new Vector2(0f, -r * 0.3f), tilt, new Vector2(pop * ws, pop * ws));
        Toon.Poly(this, Toon.Star(stackalloc Vector2[28],Vector2.Zero, 128f, 84f, _seed), Palette.ExplosionCore with { A = fade }, 6f * fade);
        Toon.Poly(this, Toon.Star(stackalloc Vector2[28],Vector2.Zero, 96f, 68f, _seed + 0.2f), Palette.Spark with { A = fade }, 0f);
        const int size = 58;
        Toon.Text(this, new Vector2(5f, 26f), _word, size, Palette.FireDeep.Darkened(0.25f) with { A = fade }, 13, HorizontalAlignment.Center, 700f);
        Toon.Text(this, new Vector2(0f, 20f), _word, size, Palette.Fire with { A = fade }, 13, HorizontalAlignment.Center, 700f);
        // Lighter top half of the letters for a hand-painted gradient feel.
        Toon.Text(this, new Vector2(0f, 18f), _word, size, Palette.Explosion with { A = fade * 0.75f }, 0, HorizontalAlignment.Center, 700f);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
