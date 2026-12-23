using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Three-eyed toxic octopus: bubbles, then tentacles shoot up through the bridge (CB-14).</summary>
public partial class OctopusNode : Node2D, IAnimatedActor
{
    /// <summary>Local-space area covered by the drawing, for off-screen culling (PF-05). Mantle, tentacles and ripples.</summary>
    public static readonly Rect2 CullBounds = new Rect2(-240f, -380f, 480f, 460f);

    private float _time;
    private float _anim;
    private float _height; // eased, so the rise stays smooth when the screen refreshes faster than the simulation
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
    private Color SplashColor => Liquid.Of(_theme).Surface;
    private Color FoamColor => Liquid.Of(_theme).Foam;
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
    public override void _Process(double delta)
    {
        float dt = ActorClock.Step(delta);
        _anim += dt;
        _height = Damp.To(_height, Model.Height, 55f, dt);
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    public float AnimTime => _anim;

    public override void _Ready() => Paint.Setup(this);

    public override void _Draw()
    {
        float h = _height;
        var phase = Model.Phase;
        var bodyCol = BodyColor;
        var darkCol = BodyDark;
        var foamCol = FoamColor;
        var suckerCol = SuckerColor;
        if (phase == OctopusPhase.Bubbling)
        {
            for (int i = 0; i < 7; i++)
            {
                float k = (_anim * 2.5f + i * 0.14f) % 1f;
                Toon.Circle(this, new Vector2(-90f + i * 30f, -6f - k * 40f), 6f + 8f * k, foamCol with { A = 1f - k }, 2.5f);
            }

            float beat = 1f + 0.18f * MathF.Abs(MathF.Sin(_anim * 9f));
            DrawSetTransform(new Vector2(0f, -80f), 0f, new Vector2(beat, beat));
            Toon.Text(this, new Vector2(3f, 4f), "! ! !", 40, Palette.Ink, 8, HorizontalAlignment.Center, 300f);
            Toon.Text(this, Vector2.Zero, "! ! !", 40, Palette.TntRed, 8, HorizontalAlignment.Center, 300f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        if (h <= 0.01f) return;

        // Concentric surface ripple ellipses around the emerging mantle and tentacles.
        float ripPulse = 0.5f + 0.5f * MathF.Sin(_anim * 3.2f);
        Span<Vector2> ripPts = stackalloc Vector2[28];
        Span<Vector2> tRip = stackalloc Vector2[16];
        for (int r = 0; r < 3; r++)
        {
            float k = ((_anim * 0.45f + r / 3f) % 1f);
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
        Span<Vector2> spine = stackalloc Vector2[20];
        Span<Vector2> cups = stackalloc Vector2[9];
        Span<float> cupR = stackalloc float[9];
        for (int t = 0; t < xs.Length; t++)
        {
            float len = Octopus.Reach * h * (t is 1 or 2 ? 1f : 0.82f);
            float side = t < 2 ? -1f : 1f;
            for (int i = 0; i < 11; i++)
            {
                float k = i / 10f;
                float wave = MathF.Sin(_anim * 7f + t * 1.3f + k * 4f) * 18f * k;
                spine[i] = new Vector2(xs[t] + wave + side * 22f * k * k, 30f - len * k);
            }

            // The tip keeps going and curls tighter and tighter; it opens and closes with the wave.
            float heading = (spine[10] - spine[9]).Angle();
            float curl = 0.36f + 0.05f * MathF.Sin(_anim * 5f + t);
            for (int i = 11; i < spine.Length; i++)
            {
                heading += side * (curl + 0.045f * (i - 11));
                spine[i] = spine[i - 1] + Vector2.FromAngle(heading) * (9.5f - 0.42f * (i - 11)) * h;
            }

            Paint.Limb(this, spine, 31f, 6f, t is 0 or 3 ? bodyCol.Darkened(0.1f) : bodyCol, CharacterMaterial.Slick, 2.8f, 0.36f, 90f);

            // Cup-like suckers along the inner edge: rim, cup, hollow.
            for (int i = 1; i < 10; i++)
            {
                float w = Mathf.Lerp(31f, 6f, i / 13f);
                cups[i - 1] = spine[i].Lerp(spine[i + 1], 0.5f) + new Vector2(-side * w * 0.29f, 0f);
                cupR[i - 1] = MathF.Max(2.2f, w * 0.17f);
            }

            Paint.Discs(this, cups, cupR, 1.3f, darkCol.Darkened(0.35f));
            Paint.Discs(this, cups, cupR, 0f, suckerCol);
            for (int i = 0; i < cups.Length; i++) cupR[i] *= 0.45f;
            Paint.Discs(this, cups, cupR, 0f, darkCol with { A = 0.75f });
        }

        // Bulbous pear-shaped mantle emerging from the acid / lava.
        float headY = 70f - 120f * h + 2.5f * MathF.Sin(_anim * 2.4f);
        float puff = 1f + 0.02f * MathF.Sin(_anim * 2.4f - 0.8f);
        Span<Vector2> mantle = stackalloc Vector2[20];
        Toon.Cubic(mantle[..9], new(-86f, headY + 34f), new(-94f * puff, headY - 36f), new(-52f * puff, headY - 82f), new(0f, headY - 82f));
        Span<Vector2> cubic = stackalloc Vector2[9];
        Toon.Cubic(cubic, new(0f, headY - 82f), new(52f * puff, headY - 82f), new(94f * puff, headY - 36f), new(86f, headY + 34f));
        cubic[1..].CopyTo(mantle[9..17]);
        mantle[17] = new(54f, headY + 58f);
        mantle[18] = new(0f, headY + 62f);
        mantle[19] = new(-54f, headY + 58f);
        // The skin pattern is anchored to the head: it rises with it.
        Paint.Poly(this, mantle, bodyCol, CharacterMaterial.Slick, 3.2f, 0f, 0.36f, Paint.BigTile, new Vector2(0f, headY));
        Toon.Glint(this, new Vector2(-46f, headY - 48f), new Vector2(-18f, headY - 64f), 8f, 0.32f);

        // Toad-like spots: dark pits with a lit lower lip.
        Span<Vector2> spots = [new(-46f, headY - 30f), new(42f, headY - 44f), new(25f, headY - 61f), new(-62f, headY - 8f), new(64f, headY - 14f), new(-58f, headY + 32f), new(60f, headY + 30f), new(-26f, headY - 50f)];
        ReadOnlySpan<float> spotR = [8f, 6.5f, 4.5f, 4.6f, 5f, 5.6f, 6.4f, 3.6f];
        for (int i = 0; i < spots.Length; i++) spots[i] += new Vector2(0.8f, 1.4f);
        Paint.Discs(this, spots, spotR, 0.6f, bodyCol.Lightened(0.3f) with { A = 0.7f });
        for (int i = 0; i < spots.Length; i++) spots[i] -= new Vector2(0.8f, 1.4f);
        Paint.Discs(this, spots, spotR, 0f, darkCol);

        // Dripping slime / magma along the crown.
        float dLen = 14f + 5f * MathF.Sin(_anim * 3f);
        Paint.Limb(this, [new(-14f, headY - 77f), new(-14.6f, headY - 77f + dLen * 0.5f), new(-14f, headY - 77f + dLen)], 4f, 6.6f, SlimeColor, CharacterMaterial.Slick, 1.2f, 0.3f);
        Paint.Limb(this, [new(8f, headY - 78f), new(8f, headY - 78f + dLen * 0.55f)], 3.6f, 5f, SlimeColor, CharacterMaterial.Slick, 1.2f, 0.3f);

        // Three yellow eyes under thick angry brow ridges; they blink one after the other.
        var look = new Vector2(MathF.Sin(_anim * 1.5f), 0.3f);
        DrawEye(new Vector2(-34f, headY - 6f), 14.5f, look, 0f, bodyCol);
        DrawEye(new Vector2(0f, headY - 22f), 17f, look, 0.06f, bodyCol);
        DrawEye(new Vector2(34f, headY - 6f), 14.5f, look, 0.12f, bodyCol);
        Paint.Limb(this, [new(-54f, headY - 25f), new(-38f, headY - 21f), new(-20f, headY - 12f)], 5f, 7f, darkCol, CharacterMaterial.Slick, 2f);
        Paint.Limb(this, [new(54f, headY - 25f), new(38f, headY - 21f), new(20f, headY - 12f)], 5f, 7f, darkCol, CharacterMaterial.Slick, 2f);

        // Fleshy O-shaped roaring mouth with dark throat.
        float my = 11f + 5f * MathF.Sin(_anim * 5f);
        var lips = new Vector2(0f, headY + 30f);
        Paint.Blob(this, lips, new Vector2(21f, my + 5f), darkCol, CharacterMaterial.Slick, 2.4f, 0f, 0.34f);
        Paint.Oval(this, lips, new Vector2(14.5f, my), Palette.Mouth, 2f);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[12], lips + new Vector2(0f, -my * 0.2f), new Vector2(10f, my * 0.6f)), Palette.Mouth.Darkened(0.5f));
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[12], lips + new Vector2(0f, my * 0.58f), new Vector2(8f, my * 0.3f)), Palette.Pink.Darkened(0.12f));
    }

    private void DrawEye(Vector2 at, float r, Vector2 look, float delay, Color lid)
    {
        float cycle = (_anim * 0.28f + delay) % 1f;
        float open = cycle < 0.94f ? 1f : MathF.Abs(cycle - 0.97f) / 0.03f;
        Paint.Oval(this, at, new Vector2(r, r), open < 0.12f ? lid.Darkened(0.12f) : Palette.CatEye, 2.6f);
        if (open < 0.12f)
        {
            DrawLine(at + new Vector2(-r * 0.8f, 0f), at + new Vector2(r * 0.8f, 0f), Palette.Ink, 2.6f, true);
            return;
        }

        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[14], at + new Vector2(0f, r * 0.5f), new Vector2(r * 0.72f, r * 0.42f)), Palette.White with { A = 0.35f });
        var pupil = at + look.LimitLength(1f) * r * 0.36f;
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[14], pupil, new Vector2(r * 0.42f, r * 0.42f * open)), Palette.Ink);
        DrawCircle(pupil + new Vector2(-r * 0.14f, -r * 0.16f * open), r * 0.14f, Palette.White);
    }
}
