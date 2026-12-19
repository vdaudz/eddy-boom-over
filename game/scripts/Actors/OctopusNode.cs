using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.Actors;

/// <summary>Three-eyed toxic octopus: bubbles, then tentacles shoot up through the bridge (CB-14).</summary>
public partial class OctopusNode : Node2D
{
    private float _time;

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

            Toon.Text(this, new Vector2(0f, -80f), "! ! !", 40, Palette.TntRed, 8, HorizontalAlignment.Center, 300f);
        }

        if (h <= 0.01f) return;

        // Tentacles.
        float[] xs = [-85f, -30f, 30f, 85f];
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

            for (int i = 0; i < pts.Length - 1; i++)
            {
                float w = Mathf.Lerp(30f, 8f, i / (float)(pts.Length - 1));
                Toon.Stroke(this, pts[i], pts[i + 1], w, Palette.Octopus, 4f);
            }

            for (int i = 1; i < pts.Length - 1; i += 2) DrawCircle(pts[i] + new Vector2(t < 2 ? 6f : -6f, 0f), 4f, Palette.OctopusDark);
            // Curl at the tip.
            DrawArc(pts[^1] + new Vector2(t < 2 ? -8f : 8f, 0f), 9f, 0f, Mathf.Tau * 0.75f, 10, Palette.Ink, 4f, true);
        }

        // Head emerging from the acid.
        float headY = 70f - 120f * h;
        Toon.Ellipse(this, new Vector2(0f, headY), new Vector2(82f, 72f), Palette.Octopus, 6f);
        DrawCircle(new Vector2(-40f, headY - 30f), 8f, Palette.OctopusDark);
        DrawCircle(new Vector2(36f, headY - 44f), 6f, Palette.OctopusDark);
        var look = new Vector2(MathF.Sin(_time * 1.5f), 0.3f);
        Toon.Eye(this, new Vector2(-34f, headY - 6f), 14f, look, Palette.CatEye);
        Toon.Eye(this, new Vector2(0f, headY - 22f), 16f, look, Palette.CatEye);
        Toon.Eye(this, new Vector2(34f, headY - 6f), 14f, look, Palette.CatEye);
        Toon.Ellipse(this, new Vector2(0f, headY + 30f), new Vector2(16f, 10f + 6f * MathF.Abs(MathF.Sin(_time * 5f))), Palette.Mouth, 4f);
    }
}
