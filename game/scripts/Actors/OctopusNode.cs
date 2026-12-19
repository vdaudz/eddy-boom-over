using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.Actors;

/// <summary>Three-eyed toxic octopus: bubbles, then tentacles shoot up through the bridge (CB-14).</summary>
public partial class OctopusNode : Node2D
{
    private float _time;
    private float _dripClock;
    private OctopusPhase _lastPhase;
    private static readonly float[] TentacleX = [-85f, -30f, 30f, 85f];

    public Octopus Model { get; private set; } = null!;

    public static OctopusNode Create(OctopusDef def) => new()
    {
        Model = new Octopus(def.SurfaceCenter, def.PhaseOffset),
        Position = new Vector2(def.SurfaceCenter.X, def.SurfaceCenter.Y),
        Name = "Octopus",
        ZIndex = 5,
    };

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
                foreach (float x in TentacleX) fx.Drops(GlobalPosition + new Vector2(x, 0f), Palette.Acid, 5, power, 0.5f);
                fx.Drops(GlobalPosition, Palette.AcidFoam, 6, power * 0.8f, 0.9f);
                fx.Ring(GlobalPosition, 30f, 150f, Palette.AcidFoam with { A = 0.8f }, 8f, 0.4f);
            }

            if (Model.Height > 0.5f)
            {
                _dripClock -= dt;
                if (_dripClock <= 0f)
                {
                    _dripClock = 0.14f;
                    float x = TentacleX[(int)(_time * 7f) % 4];
                    fx.Emit(FxKind.Drop, GlobalPosition + new Vector2(x, -Octopus.Reach * Model.Height * 0.6f), new Vector2(0f, 80f), 0.5f, 5f, 3f, Palette.Acid, gravity: 1100f);
                }
            }
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float h = Model.Height;
        var phase = Model.Phase;
        if (phase == OctopusPhase.Bubbling)
        {
            for (int i = 0; i < 7; i++)
            {
                float k = (_time * 2.5f + i * 0.14f) % 1f;
                Toon.Circle(this, new Vector2(-90f + i * 30f, -6f - k * 40f), 6f + 8f * k, Palette.AcidFoam with { A = 1f - k }, 2.5f);
            }

            float beat = 1f + 0.18f * MathF.Abs(MathF.Sin(_time * 9f));
            DrawSetTransform(new Vector2(0f, -80f), 0f, new Vector2(beat, beat));
            Toon.Text(this, new Vector2(3f, 4f), "! ! !", 40, Palette.Ink, 8, HorizontalAlignment.Center, 300f);
            Toon.Text(this, Vector2.Zero, "! ! !", 40, Palette.TntRed, 8, HorizontalAlignment.Center, 300f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        if (h <= 0.01f) return;

        // Tentacles.
        float[] xs = TentacleX;
        for (int t = 0; t < xs.Length; t++)
        {
            float len = Octopus.Reach * h * (t is 1 or 2 ? 1f : 0.82f);
            var pts = new Vector2[10];
            for (int i = 0; i < pts.Length; i++)
            {
                float k = i / (float)(pts.Length - 1);
                float wave = MathF.Sin(_time * 7f + t * 1.3f + k * 4f) * 18f * k;
                pts[i] = new Vector2(xs[t] + wave + (t < 2 ? -1f : 1f) * 22f * k * k, 30f - len * k);
            }

            // Ink pass then fill pass, so the tapering segments merge into one clean silhouette.
            float side = t < 2 ? 1f : -1f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < pts.Length - 1; i++)
                {
                    float w = Mathf.Lerp(30f, 8f, i / (float)(pts.Length - 1));
                    float grow = pass == 0 ? 8f : 0f;
                    var col = pass == 0 ? Palette.Ink : Palette.Octopus;
                    DrawLine(pts[i], pts[i + 1], col, w + grow, true);
                    DrawCircle(pts[i], (w + grow) * 0.5f, col);
                    DrawCircle(pts[i + 1], (w + grow) * 0.5f, col);
                }

            for (int i = 0; i < pts.Length - 1; i++)
            {
                float w = Mathf.Lerp(30f, 8f, i / (float)(pts.Length - 1));
                // Dark outer side, glossy streak, pale suckers on the inner side.
                DrawLine(pts[i] + new Vector2(-side * w * 0.3f, 0f), pts[i + 1] + new Vector2(-side * w * 0.3f, 0f), Palette.OctopusDark, w * 0.28f, true);
                if (i % 2 == 0) Toon.Glint(this, pts[i] + new Vector2(-side * w * 0.05f, -2f), pts[i].Lerp(pts[i + 1], 0.6f) + new Vector2(-side * w * 0.05f, 0f), w * 0.12f, 0.35f);
                Toon.Circle(this, pts[i].Lerp(pts[i + 1], 0.5f) + new Vector2(side * w * 0.28f, 0f), MathF.Max(2f, w * 0.16f), Palette.Sucker, 1.8f);
            }

            // Curl at the tip.
            DrawArc(pts[^1] + new Vector2(t < 2 ? -8f : 8f, 0f), 9f, 0f, Mathf.Tau * 0.75f, 10, Palette.Ink, 4f, true);
        }

        // Head emerging from the acid.
        float headY = 70f - 120f * h;
        Toon.ShadedEllipse(this, new Vector2(0f, headY), new Vector2(82f, 72f), Palette.Octopus, 6f, 0f, -1f, 0.24f);
        DrawCircle(new Vector2(-40f, headY - 30f), 8f, Palette.OctopusDark);
        DrawCircle(new Vector2(36f, headY - 44f), 6f, Palette.OctopusDark);
        var look = new Vector2(MathF.Sin(_time * 1.5f), 0.3f);
        Toon.Eye(this, new Vector2(-34f, headY - 6f), 14f, look, Palette.CatEye);
        Toon.Eye(this, new Vector2(0f, headY - 22f), 16f, look, Palette.CatEye);
        Toon.Eye(this, new Vector2(34f, headY - 6f), 14f, look, Palette.CatEye);
        DrawLine(new Vector2(-50f, headY - 24f), new Vector2(-22f, headY - 14f), Palette.Ink, 6f, true);
        DrawLine(new Vector2(50f, headY - 24f), new Vector2(22f, headY - 14f), Palette.Ink, 6f, true);
        Toon.Ellipse(this, new Vector2(0f, headY + 30f), new Vector2(16f, 10f + 6f * MathF.Abs(MathF.Sin(_time * 5f))), Palette.Mouth, 4f);
    }
}
