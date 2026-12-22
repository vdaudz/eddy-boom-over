using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Three-eyed toxic octopus: bubbles, then tentacles shoot up through the bridge (CB-14).</summary>
public partial class OctopusNode : Node2D
{
    /// <summary>Local-space area covered by the drawing, for off-screen culling (PF-05). Mantle, tentacles and ripples.</summary>
    public static readonly Rect2 CullBounds = new Rect2(-240f, -380f, 480f, 460f);

    private float _time;
    private float _dripClock;
    private OctopusPhase _lastPhase;
    private LevelTheme _theme = LevelTheme.Swamp;
    private static readonly float[] TentacleX = [-85f, -30f, 30f, 85f];

    public Octopus Model { get; private set; } = null!;

    public static OctopusNode Create(OctopusDef def, LevelTheme theme = LevelTheme.Swamp) => new()
    {
        Model = new Octopus(def.SurfaceCenter, def.PhaseOffset),
        Position = new Vector2(def.SurfaceCenter.X, def.SurfaceCenter.Y),
        _theme = theme,
        Name = "Octopus",
        ZIndex = 5,
    };

    private Color BodyColor => _theme == LevelTheme.Hell ? new Color("9e253e") : Palette.Octopus;
    private Color BodyDark => _theme == LevelTheme.Hell ? new Color("5c1022") : Palette.OctopusDark;
    private Color SplashColor => _theme == LevelTheme.Hell ? Palette.LavaSurface : Palette.Acid;
    private Color FoamColor => _theme == LevelTheme.Hell ? Palette.LavaCore : Palette.AcidFoam;
    private Color SuckerColor => _theme == LevelTheme.Hell ? Palette.EmberGlow : Palette.Sucker;
    private Color SlimeColor => _theme == LevelTheme.Hell ? Palette.LavaSurface : Palette.Slime;

    public void Tick(float dt)
    {
        _time += dt;
        Model.Update(dt);
        var phase = Model.Phase;
        bool entered = phase != _lastPhase;
        _lastPhase = phase;
        if (FxSystem.Current is { } fx)
        {
            if (entered && phase is OctopusPhase.Rising or OctopusPhase.Sinking)
            {
                // Splash where each tentacle breaks the surface.
                float power = phase == OctopusPhase.Rising ? 1f : 0.6f;
                foreach (float x in TentacleX) fx.Drops(GlobalPosition + new Vector2(x, 0f), SplashColor, 5, power, 0.5f);
                fx.Drops(GlobalPosition, FoamColor, 6, power * 0.8f, 0.9f);
                fx.Ring(GlobalPosition, 30f, 150f, FoamColor with { A = 0.8f }, 8f, 0.4f);
            }

            if (Model.Height > 0.5f)
            {
                _dripClock -= dt;
                if (_dripClock <= 0f)
                {
                    _dripClock = 0.14f;
                    float x = TentacleX[(int)(_time * 7f) % 4];
                    fx.Emit(FxKind.Drop, GlobalPosition + new Vector2(x, -Octopus.Reach * Model.Height * 0.6f), new Vector2(0f, 80f), 0.5f, 5f, 3f, SplashColor, gravity: 1100f);
                }
            }
        }

    }

    /// <summary>Redraw at most once per rendered frame (spec 011, PF-18): a redraw queued from a physics tick runs at the end of
    /// that tick, so a slow frame catching up 4 ticks used to rebuild the drawing 4 times.</summary>
    public override void _Process(double delta) => OnScreen.RedrawIfVisible(this, CullBounds);

    public override void _Draw()
    {
        float h = Model.Height;
        var phase = Model.Phase;
        var bodyCol = BodyColor;
        var darkCol = BodyDark;
        var foamCol = FoamColor;
        var suckerCol = SuckerColor;
        if (phase == OctopusPhase.Bubbling)
        {
            for (int i = 0; i < 7; i++)
            {
                float k = (_time * 2.5f + i * 0.14f) % 1f;
                Toon.Circle(this, new Vector2(-90f + i * 30f, -6f - k * 40f), 6f + 8f * k, foamCol with { A = 1f - k }, 2.5f);
            }

            float beat = 1f + 0.18f * MathF.Abs(MathF.Sin(_time * 9f));
            DrawSetTransform(new Vector2(0f, -80f), 0f, new Vector2(beat, beat));
            Toon.Text(this, new Vector2(3f, 4f), "! ! !", 40, Palette.Ink, 8, HorizontalAlignment.Center, 300f);
            Toon.Text(this, Vector2.Zero, "! ! !", 40, Palette.TntRed, 8, HorizontalAlignment.Center, 300f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        if (h <= 0.01f) return;

        // Concentric surface ripple ellipses around the emerging mantle and tentacles.
        float ripPulse = 0.5f + 0.5f * MathF.Sin(_time * 3.2f);
        Span<Vector2> ripPts = stackalloc Vector2[28];
        Span<Vector2> tRip = stackalloc Vector2[16];
        for (int r = 0; r < 3; r++)
        {
            float k = ((_time * 0.45f + r / 3f) % 1f);
            float rx = 104f + k * 54f;
            float ry = 10f + k * 6f;
            Toon.EllipsePoints(ripPts, new Vector2(0f, 18f), new Vector2(rx, ry));
            Toon.Closed(this, ripPts, foamCol with { A = (1f - k) * 0.55f * h }, 2.2f - k * 1.1f);
        }
        foreach (float tx in TentacleX)
        {
            Toon.EllipsePoints(tRip, new Vector2(tx, 20f), new Vector2(20f + ripPulse * 6f, 4.5f));
            Toon.Closed(this, tRip, foamCol with { A = 0.42f * h }, 1.6f);
        }

        // Smooth tapered tentacles curling naturally into integrated spiral tips.
        float[] xs = TentacleX;
        Span<Vector2> spine = stackalloc Vector2[15];
        for (int t = 0; t < xs.Length; t++)
        {
            float len = Octopus.Reach * h * (t is 1 or 2 ? 1f : 0.82f);
            float side = t < 2 ? -1f : 1f;
            for (int i = 0; i < 11; i++)
            {
                float k = i / 10f;
                float wave = MathF.Sin(_time * 7f + t * 1.3f + k * 4f) * 18f * k;
                spine[i] = new Vector2(xs[t] + wave + side * 22f * k * k, 30f - len * k);
            }

            // Integrated spiral tip continuation.
            var tipBase = spine[10];
            for (int i = 1; i <= 4; i++)
            {
                float a = -MathF.PI * 0.5f + side * i * 0.9f;
                float r = 14f - i * 2.2f;
                spine[10 + i] = tipBase + new Vector2(side * 10f + MathF.Cos(a) * r, -6f + MathF.Sin(a) * r);
            }

            Toon.TaperedStroke(this, spine, 30f, 5.5f, bodyCol, bodyCol.Lightened(0.26f), darkCol, 2.6f);

            // Shaded cup-like suckers along the inner edge.
            float innerSide = -side;
            for (int i = 1; i < 10; i++)
            {
                float tNorm = i / 14f;
                float w = Mathf.Lerp(30f, 5.5f, tNorm);
                var sp = spine[i].Lerp(spine[i + 1], 0.5f) + new Vector2(innerSide * w * 0.3f, 0f);
                float sr = MathF.Max(2.2f, w * 0.17f);
                Toon.ShadedEllipse(this, sp, new Vector2(sr, sr * 0.85f), suckerCol, 1.4f, shade: 0.22f);
                DrawCircle(sp, sr * 0.35f, darkCol with { A = 0.7f });
            }
        }

        // Bulbous pear-shaped mantle emerging from the acid / lava.
        float headY = 70f - 120f * h;
        Span<NVec> mantleNum = stackalloc NVec[20];
        Span<NVec> cubic = stackalloc NVec[9];
        EddyBoomOver.Core.Geometry.OrganicShape.SampleCubic(
            new(-86f, headY + 34f), new(-94f, headY - 36f), new(-52f, headY - 82f), new(0f, headY - 82f), mantleNum[..9]);
        EddyBoomOver.Core.Geometry.OrganicShape.SampleCubic(
            new(0f, headY - 82f), new(52f, headY - 82f), new(94f, headY - 36f), new(86f, headY + 34f), cubic);
        cubic[1..].CopyTo(mantleNum[9..17]);
        mantleNum[17] = new(54f, headY + 58f);
        mantleNum[18] = new(0f, headY + 62f);
        mantleNum[19] = new(-54f, headY + 58f);
        Span<Vector2> mantle = Toon.AsGodot(mantleNum);
        this.SpanColoredPolygon(mantle, bodyCol);
        Span<NVec> shadeNum = stackalloc NVec[19];
        EddyBoomOver.Core.Geometry.OrganicShape.SampleCubic(
            new(6f, headY - 82f), new(54f, headY - 80f), new(94f, headY - 36f), new(86f, headY + 34f), shadeNum[..9]);
        shadeNum[9] = new(54f, headY + 58f);
        EddyBoomOver.Core.Geometry.OrganicShape.SampleCubic(
            new(6f, headY - 82f), new(30f, headY - 60f), new(42f, headY - 12f), new(22f, headY + 60f), cubic);
        cubic.Reverse();
        cubic.CopyTo(shadeNum[10..]);
        this.SpanColoredPolygon(Toon.AsGodot(shadeNum), darkCol with { A = 0.56f });
        Toon.Glint(this, new Vector2(-46f, headY - 48f), new Vector2(-18f, headY - 64f), 8f, 0.32f);
        DrawCircle(new Vector2(-44f, headY - 26f), 8.5f, darkCol);
        DrawCircle(new Vector2(40f, headY - 42f), 6.5f, darkCol);
        DrawCircle(new Vector2(26f, headY - 58f), 4.5f, darkCol);

        // Dripping slime / magma along the crown.
        float dLen = 10f + 5f * MathF.Sin(_time * 3f);
        DrawLine(new Vector2(-14f, headY - 78f), new Vector2(-14f, headY - 78f + dLen), SlimeColor with { A = 0.8f }, 4.5f, true);
        DrawCircle(new Vector2(-14f, headY - 78f + dLen), 3.4f, SlimeColor with { A = 0.85f });
        Toon.Closed(this, mantle, Palette.Ink, 3.0f);

        // Three yellow eyes under thick angry brow ridges.
        var look = new Vector2(MathF.Sin(_time * 1.5f), 0.3f);
        Toon.Eye(this, new Vector2(-34f, headY - 6f), 14.5f, look, Palette.CatEye);
        Toon.Eye(this, new Vector2(0f, headY - 22f), 17f, look, Palette.CatEye);
        Toon.Eye(this, new Vector2(34f, headY - 6f), 14.5f, look, Palette.CatEye);
        DrawLine(new Vector2(-52f, headY - 25f), new Vector2(-20f, headY - 13f), Palette.Ink, 3.8f, true);
        DrawLine(new Vector2(52f, headY - 25f), new Vector2(20f, headY - 13f), Palette.Ink, 3.8f, true);

        // Fleshy O-shaped roaring mouth with dark throat.
        float my = 10f + 6f * MathF.Abs(MathF.Sin(_time * 5f));
        Toon.ShadedEllipse(this, new Vector2(0f, headY + 30f), new Vector2(20f, my + 4f), darkCol, 2.4f, shade: 0.25f);
        Toon.Ellipse(this, new Vector2(0f, headY + 30f), new Vector2(14.5f, my), Palette.Mouth, 2.2f);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[10], new Vector2(0f, headY + 30f + my * 0.35f), new Vector2(8f, my * 0.36f)), Palette.Mouth.Darkened(0.5f));
    }
}
