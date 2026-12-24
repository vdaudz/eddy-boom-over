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
    // The body bursts out, overshoots and settles; the tentacles follow it, tips last (CP-19, CP-20).
    private Elastic _height = new(3.6f, 0.42f), _reach = new(3f, 0.38f), _tips = new(2.4f, 0.34f), _sway = new(1.6f, 0.4f);
    private readonly SquashStretch _flesh = new(3.2f, 0.24f);
    private OctopusPhase _shown;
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
        var phase = Model.Phase;
        if (_shown != phase)
        {
            if (phase == OctopusPhase.Rising) _flesh.Kick(8f);
            else if (phase == OctopusPhase.Up) _flesh.Kick(-4f);
            else if (phase == OctopusPhase.Sinking) _flesh.Kick(-3f);
            _shown = phase;
        }

        _height.Update(dt, phase == OctopusPhase.Sinking ? Model.Height : MathF.Min(1f, Model.Height * 1.5f));
        _reach.Update(dt, Model.Height);
        _tips.Update(dt, _reach.Value);
        _sway.Update(dt, MathF.Sin(_anim * 2.1f));
        _flesh.Update(dt, 1f + 0.05f * MathF.Sin(_anim * 4.2f) + (phase == OctopusPhase.Rising ? 0.18f : phase == OctopusPhase.Sinking ? -0.12f : 0f));
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    public float AnimTime => _anim;

    public override void _Ready() => Paint.Setup(this);

    public override void _Draw()
    {
        float h = Mathf.Clamp(_reach.Value, 0f, 1.12f);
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

        if (h <= 0.01f && _height.Value <= 0.01f) return;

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

        // One silhouette, then the flesh over it (CP-24).
        var head = HeadAt;
        Paint.BeginInk();
        DrawBody(h, head, bodyCol, darkCol, suckerCol);
        Paint.BeginFill(this, new Vector2(0f, head.Y - 20f), 150f);
        DrawBody(h, head, bodyCol, darkCol, suckerCol);
        Paint.End();
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// <summary>The head sways against the tentacles, like a dancer.</summary>
    private Vector2 HeadAt => new(-9f * _sway.Value, 76f - 124f * Mathf.Clamp(_height.Value, 0f, 1.15f));

    private void DrawBody(float h, Vector2 head, Color body, Color dark, Color sucker)
    {
        // Back pair, head, then the front pair growing out of the shoulders.
        DrawTentacle(1, h, head, body.Darkened(0.12f), dark, sucker, melt: 0f);
        DrawTentacle(2, h, head, body.Darkened(0.12f), dark, sucker, melt: 0f);
        DrawHead(head, body, dark);
        DrawTentacle(0, h, head, body, dark, sucker, melt: 0.2f);
        DrawTentacle(3, h, head, body, dark, sucker, melt: 0.2f);
    }

    private void DrawTentacle(int t, float h, Vector2 head, Color fill, Color dark, Color sucker, float melt)
    {
        if (h < 0.05f) return;
        float side = t < 2 ? -1f : 1f, x = TentacleX[t];
        bool outer = t is 0 or 3;
        float len = Octopus.Reach * h * (outer ? 0.84f : 1f);
        Paint.Place(this, Transform2D.Identity);

        // A wave travels from the shoulder to the tip and grows on the way; the tips hang behind when the body shoots up.
        const int count = 21;
        Span<Vector2> spine = stackalloc Vector2[count];
        Span<float> radii = stackalloc float[count];
        float behind = _reach.Value - _tips.Value;
        var root = outer ? new Vector2(side * 58f + head.X, head.Y + 34f) : new Vector2(x + head.X * 0.5f, MathF.Max(34f, head.Y + 40f));
        for (int i = 0; i < 12; i++)
        {
            float k = i / 11f;
            float wave = MathF.Sin(_anim * 5.2f - k * 4.4f + t * 1.7f) * (4f + 20f * k) * k;
            float lean = 14f * _sway.Value * k * k;
            var up = new Vector2(x + wave + lean + side * 24f * k * k, 34f - len * k);
            // The outer arms first bow out from the shoulder, then go up.
            float grow = Damp.Step(0f, outer ? 0.46f : 0.12f, k);
            spine[i] = root.Lerp(up, grow) + new Vector2(side * (outer ? 20f : 0f) * MathF.Sin(MathF.PI * MathF.Min(1f, k * 2.4f)) * (1f - grow * 0.5f), outer ? 12f * MathF.Sin(MathF.PI * MathF.Min(1f, k * 3f)) : 0f);
        }

        // The tip keeps going and curls; it unrolls when it lags, and clenches when it catches up.
        float heading = (spine[11] - spine[10]).Angle();
        float curl = 0.36f + 0.09f * MathF.Sin(_anim * 5.2f - 5.2f + t * 1.7f) - 1.1f * behind;
        for (int i = 12; i < count; i++)
        {
            heading += side * (curl + 0.045f * (i - 12));
            spine[i] = spine[i - 1] + Vector2.FromAngle(heading) * (9.6f - 0.42f * (i - 12)) * MathF.Min(1f, h + 0.2f);
        }

        for (int i = 0; i < count; i++)
        {
            float k = i / (count - 1f);
            radii[i] = Mathf.Lerp(outer ? 19f : 17f, 3.6f, MathF.Pow(k, 0.85f)) * (1f - 0.12f * (h - 1f));
        }

        Paint.Flesh(this, spine, radii, fill, CharacterMaterial.Slick, 3f, 0.36f, 100f, true, melt);
        if (Paint.Inking) return;

        // Suckers along the inner edge: rim, cup.
        Span<Vector2> cups = stackalloc Vector2[7];
        Span<float> cupR = stackalloc float[7];
        for (int i = 0; i < cups.Length; i++)
        {
            int j = 4 + i * 2;
            var along = (spine[j + 1] - spine[j - 1]).Normalized();
            cups[i] = spine[j] + along.Orthogonal() * (side * radii[j] * 0.5f);
            cupR[i] = MathF.Max(1.8f, radii[j] * 0.34f);
        }

        Paint.Discs(this, cups, cupR, 0f, sucker);
        for (int i = 0; i < cups.Length; i++) cupR[i] *= 0.45f;
        Paint.Discs(this, cups, cupR, 0f, dark with { A = 0.7f });
    }

    private void DrawHead(Vector2 head, Color body, Color dark)
    {
        // Head space: the origin is the chin. Squash and stretch lift the crown; the crown sways after the chin.
        var place = new Transform2D(0.05f * _sway.Value - 0.012f * _sway.Velocity, new Vector2(_flesh.Width, _flesh.Height), 0.1f * _sway.Value, head + new Vector2(0f, 46f));
        Paint.Place(this, place);
        // Pear-shaped mantle flowing into the shoulders.
        Paint.Smooth(this,
        [
            new(0f, -130f), new(38f, -122f), new(68f, -96f), new(80f, -60f), new(76f, -28f), new(92f, 0f), new(60f, 22f), new(0f, 26f),
            new(-60f, 22f), new(-92f, 0f), new(-76f, -28f), new(-80f, -60f), new(-68f, -96f), new(-38f, -122f),
        ], body, CharacterMaterial.Slick, 3.2f, 0f, 0.36f, Paint.BigTile);
        Paint.Glint(this, new Vector2(-52f, -92f), new Vector2(-26f, -112f), 8f, 0.3f);
        Paint.Discs(this, [new(46f, -100f), new(27f, -114f), new(62f, -74f), new(-64f, -62f), new(-48f, -80f)], [7f, 4.6f, 5f, 5.4f, 3.6f], 0f, dark with { A = 0.7f });

        // Three eyes under heavy lids: the lids alone tell its mood.
        var look = new Vector2(MathF.Sin(_anim * 1.5f), 0.35f);
        float rage = Model.Phase == OctopusPhase.Rising ? 0f : 0.34f;
        Eye(new Vector2(-33f, -56f), 16f, 0f, 0.42f);
        Eye(new Vector2(33f, -56f), 16f, 0.12f, -0.42f);
        Eye(new Vector2(0f, -77f), 18f, 0.06f, 0f);

        // Roaring mouth, dragged down by the jaw.
        float roar = 0.5f + 0.5f * MathF.Sin(_anim * 4.2f - 0.6f), my = 9f + 9f * roar, mx = 24f - 4f * roar;
        var m = new Vector2(0f, -27f);
        Paint.Smooth(this, [m + new Vector2(-mx, 0f), m + new Vector2(-mx * 0.4f, -5f), m + new Vector2(mx * 0.4f, -5f), m + new Vector2(mx, 0f), m + new Vector2(mx * 0.7f, my), m + new Vector2(0f, my * 1.35f), m + new Vector2(-mx * 0.7f, my)],
            Palette.Mouth.Darkened(0.25f), CharacterMaterial.Slick, 4.4f, 0f, 0.2f);
        Paint.Patch(this, Toon.EllipsePoints(stackalloc Vector2[14], m + new Vector2(0f, my * 0.92f), new Vector2(mx * 0.52f, my * 0.32f)), Palette.Pink.Darkened(0.08f));

        void Eye(Vector2 at, float r, float delay, float tilt)
        {
            float cycle = (_anim * 0.28f + delay) % 1f;
            float blink = cycle < 0.94f ? 0f : 1f - MathF.Abs(cycle - 0.97f) / 0.03f;
            CartoonEye.Draw(this, at, new Vector2(r, r * 1.04f), new Gaze(look, MathF.Max(rage, blink), tilt, 0.4f), Palette.CatEye, body.Darkened(0.14f), CharacterMaterial.Slick, 2.7f);
        }
    }
}
