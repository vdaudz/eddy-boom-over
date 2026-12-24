using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Gueule-Plante: big jaws on a stem, telegraphs before snapping (CB-11/12).</summary>
public partial class ChomperNode : Node2D, IAnimatedActor
{
    /// <summary>Local-space area covered by the drawing, for off-screen culling (PF-05). Jaws, lunge and stun stars.</summary>
    public static readonly Rect2 CullBounds = new Rect2(-220f, -280f, 440f, 320f);

    private float _anim;
    private float _open, _stun; // eased jaw and dizziness (CP-11)
    private ChomperState _shown;
    // The whole plant acts: root, stem, head (CP-20). Leaves and tongue come last.
    private readonly BodyMotion _acting = new(5.4f, 0.54f, 4.4f);
    private Elastic _leaves = new(2.6f, 0.24f), _tongue = new(3.4f, 0.22f);
    private Vector2 _head = new(30f, -82f);
    private float _tilt;
    private float _droolClock;
    private ChomperState _lastState;

    public Chomper Model { get; private set; } = null!;
    public int Id { get; private set; }

    public static ChomperNode Create(int id, ChomperDef def) => new()
    {
        Id = id,
        Model = new Chomper(def.Feet, def.Facing, def.PhaseOffset),
        Position = new Vector2(def.Feet.X, def.Feet.Y),
        Name = $"Chomper{id}",
        ZIndex = 4,
    };

    public float AnimTime => _anim;

    public override void _Ready() => Paint.Setup(this);

    public void Tick(float dt)
    {
        Model.Update(dt);
        EmitFx(dt);
    }

    private void EmitFx(float dt)
    {
        var m = Model;
        var state = m.State;
        bool entered = state != _lastState;
        _lastState = state;
        if (FxSystem.Current is not { } fx) return;
        var bite = GlobalPosition + new Vector2(m.Facing * 78f, -78f);
        if (entered && state == ChomperState.Snapping)
        {
            fx.Impact(bite, new Vector2(m.Facing, -0.2f), Palette.White, 0.75f);
            fx.Dust(GlobalPosition, 4, -m.Facing);
        }
        else if (entered && state == ChomperState.Destroyed)
        {
            fx.Smoke(GlobalPosition + new Vector2(0f, -50f), 5, 1.4f);
            for (int i = 0; i < 6; i++)
                fx.Emit(FxKind.Debris, GlobalPosition + new Vector2(0f, -60f), Vector2.FromAngle(-Mathf.Pi / 2f + (i - 2.5f) * 0.35f) * (500f + 90f * i), 0.9f, 12f, 6f,
                    i % 2 == 0 ? Palette.Plant : Palette.PlantDark, gravity: 1800f, spin: 9f - 3f * i);
        }

        if (state == ChomperState.Waiting && m.JawOpenness > 0.6f)
        {
            _droolClock -= dt;
            if (_droolClock <= 0f)
            {
                _droolClock = 0.32f;
                fx.Emit(FxKind.Drop, bite + new Vector2(-m.Facing * 14f, 6f), new Vector2(0f, 60f), 0.5f, 5.5f, 3f, Palette.Water, gravity: 1000f);
            }
        }
    }

    /// <summary>Redraw at most once per rendered frame (spec 011, PF-18): a redraw queued from a physics tick runs at the end of
    /// that tick, so a slow frame catching up 4 ticks used to rebuild the drawing 4 times.</summary>
    public override void _Process(double delta)
    {
        Animate(ActorClock.Step(delta));
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    private void Animate(float dt)
    {
        if (dt <= 0f) return;
        var m = Model;
        bool snapping = m.State == ChomperState.Snapping;
        _anim += dt;
        if (_shown != m.State)
        {
            if (snapping) _acting.Kick(9f, 5f);
            else if (m.State == ChomperState.Stunned) _acting.Kick(-12f, -7f);
            _shown = m.State;
        }

        // The bite stays instantaneous to the eye; only the slow moves are eased.
        _open = Damp.To(_open, m.JawOpenness, snapping ? 70f : 22f, dt);
        _stun = Damp.To(_stun, m.State == ChomperState.Stunned ? 1f : 0f, 12f, dt);
        _acting.Update(dt, Acting.Chomper(m.State, m.StateTime, _anim));
        _leaves.Update(dt, -_acting.Chest);
        _tongue.Update(dt, -_acting.Head);

        // Thrown back the head rises and looks down on its prey; thrown forward it dives and points at it.
        float lean = _acting.Head;
        _head = new Vector2(30f + 23f * lean - 10f * _stun, -94f + 6f * lean * lean + 5f * lean + 22f * _stun) * new Vector2(1f, _acting.Height);
        _tilt = 0.2f * lean + 0.12f * (_acting.Head - _acting.Chest) + 0.38f * _stun;
    }

    public override void _Draw()
    {
        var m = Model;
        int f = m.Facing;
        if (m.State == ChomperState.Destroyed)
        {
            Toon.Poly(this, [new(-14f, 0f), new(-8f, -34f), new(0f, -22f), new(6f, -40f), new(14f, 0f)], new Color("3a2f25"), 2.6f);
            for (int i = 0; i < 3; i++)
            {
                float k = (_anim * 0.7f + i * 0.33f) % 1f;
                DrawCircle(new Vector2(4f * MathF.Sin(_anim + i), -40f - k * 90f), 6f + 10f * k, Palette.Smoke with { A = 0.6f * (1f - k) });
            }
            return;
        }

        bool snapping = m.State == ChomperState.Snapping;
        bool stunned = m.State == ChomperState.Stunned;
        Toon.GroundShadow(this, new Vector2(f * (8f + 10f * _acting.Chest), 2f), 62f * _acting.Width, 0.38f);

        // One silhouette, then the flesh over it (CP-24).
        var side = new Transform2D(0f, new Vector2(f, 1f), 0f, Vector2.Zero);
        Paint.BeginInk();
        DrawPlant(side);
        Paint.BeginFill(this, new Vector2(f * 16f, -68f), 74f);
        DrawPlant(side);
        Paint.End();
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        if (stunned)
        {
            Span<Vector2> star = stackalloc Vector2[10];
            for (int i = 0; i < 3; i++)
            {
                float a = _anim * 5f + i * Mathf.Tau / 3f;
                Toon.Poly(this, Toon.Star(star, new Vector2(f * _head.X + Mathf.Cos(a) * 30f, _head.Y - 58f + Mathf.Sin(a) * 8f), 10f, 4.5f), Palette.Spark, 2.0f);
            }
        }
        else if (snapping && m.StateTime < 0.16f)
        {
            float k = m.StateTime / 0.16f;
            var at = new Vector2(f * 104f, -80f);
            for (int i = 0; i < 5; i++)
            {
                var d = Vector2.FromAngle((i - 2) * 0.45f + (f < 0 ? Mathf.Pi : 0f));
                DrawLine(at + d * (20f + 30f * k), at + d * (38f + 44f * k), Palette.White with { A = 1f - k }, 4f, true);
            }
        }
    }

    private const float InkWidth = 2.7f;

    private void DrawPlant(Transform2D side)
    {
        Paint.Place(this, side);
        float sweep = _leaves.Value, idle = MathF.Sin(_anim * 2.2f);
        float hips = _acting.Hips, chest = _acting.Chest, thin = _acting.Width, tall = _acting.Height;

        // S-shaped thorny stem, a single flesh running into the back of the head. The root digs in, the belly of the stem bends first.
        var head = _head;
        var nape = head + new Vector2(-22f, 12f).Rotated(_tilt);
        ReadOnlySpan<Vector2> stem =
        [
            new(3f, -9f), new(-3f + 7f * hips, -24f * tall), new(-20f + 19f * chest - 4f * _stun, -50f * tall + 8f * _stun),
            nape + new Vector2(-7f, 13f).Rotated(_tilt), nape,
        ];

        // Two broad leaves on stalks are its arms: raised while it coils, swept back by the bite.
        var node = stem[1];
        DrawLeaf(node, -1f, 50f, 0.42f + 0.42f * sweep + 0.06f * idle, Palette.PlantDark.Lerp(Palette.Plant, 0.45f));

        // Thorns are rooted in the stem and follow it.
        for (int i = 0; i < 5; i++)
        {
            float t = 0.62f + i * 0.56f;
            int k = (int)t;
            var at = stem[k].Lerp(stem[k + 1], t - k);
            var d = (stem[k + 1] - stem[k]).Normalized();
            var n = d.Orthogonal() * (i % 2 == 0 ? -1f : 1f);
            Paint.Poly(this, [at - d * 5f + n * 4f, at + n * 21f + d * 3f, at + d * 5f + n * 4f], Palette.PlantLip, CharacterMaterial.Horn, 2.2f, 0.4f, 0.3f);
        }

        Paint.Tube(this, stem, [12f, 10.4f * thin, 9f * thin, 9.4f * thin, 12f], Palette.Plant, CharacterMaterial.Leaf, InkWidth, 0.36f);
        Paint.Discs(this, [stem[1] + new Vector2(3f, 5f), stem[1].Lerp(stem[2], 0.55f) + new Vector2(-2f, 0f), stem[2] + new Vector2(3f, -6f)], [2.8f, 3.6f, 2.4f], 0f, Palette.PlantDark with { A = 0.75f });
        DrawLeaf(node, 1f, 52f, 0.24f + 0.42f * sweep - 0.06f * idle, Palette.Plant);

        // The mound it grows from.
        Paint.Smooth(this, [new(-30f, 1f), new(-24f, -7f), new(-15f, -9f), new(-7f, -13f), new(3f, -10f), new(12f, -13f), new(21f, -8f), new(29f, -6f), new(33f, 1f), new(18f, 4f), new(0f, 5f), new(-16f, 4f)], Palette.PlantSoil, CharacterMaterial.Leather, InkWidth, 0f, 0.3f);

        Paint.Place(this, side * new Transform2D(_tilt, head));
        DrawSkull();
    }

    /// <param name="side">-1 = behind, +1 = in front.</param>
    /// <param name="raise">Angle above the ground, in radians.</param>
    private void DrawLeaf(Vector2 root, float side, float length, float raise, Color fill)
    {
        // The leaf bends as it moves: the tip arrives after the stalk.
        Vector2 At(float t, float lift)
        {
            float a = MathF.Max(0f, raise) + 0.45f * (0.8f - 1.5f * t);
            return root + new Vector2(side * (MathF.Cos(a) * length * t + MathF.Sin(a) * lift), -MathF.Sin(a) * length * t - MathF.Cos(a) * lift);
        }

        ReadOnlySpan<Vector2> spine = [root, At(0.3f, 0f), At(0.52f, 0f), At(0.78f, 0f), At(1.12f, 0f)];
        Paint.Tube(this, spine, [3f, 3.2f, 11.4f, 10f, 0.8f], fill, CharacterMaterial.Leaf, InkWidth, 0.36f);
        Paint.Hatch(this,
        [
            At(0.3f, 0f), At(0.62f, 0f), At(0.62f, 0f), At(1f, 0f),
            At(0.46f, 0f), At(0.6f, 7f), At(0.62f, 0f), At(0.76f, 6f), At(0.5f, 0f), At(0.62f, -7f), At(0.68f, 0f), At(0.8f, -5.6f),
        ], Paint.Seam(fill), 1.7f);
    }

    /// <summary>Head space: the origin is the middle of the ball. No eyes: the whole mood is in the jaws, the tongue and the tilt.</summary>
    private void DrawSkull()
    {
        float open = _open, up = -0.06f - open * 0.62f, down = 0.12f + open * 0.5f + 0.16f * _stun;
        var cheek = new Vector2(-9f, 4f);
        Vector2 Up(float x, float y) => cheek + new Vector2(x, y).Rotated(up);
        Vector2 Low(float x, float y) => cheek + new Vector2(x, y).Rotated(down);
        var skin = Palette.Plant;
        var lip = Palette.PlantLip;

        // Inside: red flesh, a dark throat, and the far lip closing the mouth behind the teeth.
        var far = cheek + new Vector2(50f - 12f * open, 1f);
        Paint.Poly(this, [cheek + new Vector2(-6f, 0f), Up(22f, -8f), Up(55f, -5f), far, Low(54f, 6f), Low(22f, 9f)], Palette.Mouth.Darkened(0.15f), CharacterMaterial.Slick, InkWidth, 0f, 0.25f);
        if (open > 0.2f)
        {
            Paint.Patch(this, Toon.EllipsePoints(stackalloc Vector2[16], cheek + new Vector2(17f, 0f), new Vector2(15f, 5f + 11f * open)), Palette.Mouth.Darkened(0.62f));
            for (int i = 1; i < 3; i++)
            {
                DrawTooth(Up(55f, 0f).Lerp(far, 0.3f * i), Up(48f, 0f).Lerp(far, 0.3f * i), 7f);
                DrawTooth(Low(47f, 0f).Lerp(far, 0.3f * i), Low(54f, 0f).Lerp(far, 0.3f * i), 7f);
            }
        }

        // Fat tongue: heaves with the breath, lolls out when stunned.
        float lag = 9f * _tongue.Value, heave = 1.6f * MathF.Sin(_anim * 5f);
        if (open > 0.16f && _stun < 0.4f)
        {
            float fat = Mathf.SmoothStep(0.1f, 0.7f, open);
            ReadOnlySpan<Vector2> tongue = [Low(10f, 3f), Low(26f, -3f * fat + 0.4f * lag), Low(42f, -4f * fat + heave + 0.7f * lag), Low(54f, 1f + lag * 0.6f)];
            Paint.Tube(this, tongue, [5f, 5f + 6f * fat, 4f + 6f * fat, 3f + 3f * fat], Palette.PlantTongue, CharacterMaterial.Slick, 1.8f, 0.36f);
            Paint.Line(this, [tongue[1] + new Vector2(0f, -4f * fat), tongue[2] + new Vector2(0f, -4f * fat), tongue[3] + new Vector2(-1f, -2f * fat)], Palette.PlantTongue.Darkened(0.3f), 1.8f);
        }

        // The ball: two halves in one skin, the back of the head hides the joint. Lips of the same flesh, fat and light.
        ReadOnlySpan<Vector2> teeth = [new(18f, 7.5f), new(29f, 10.5f), new(41f, 13f), new(52f, 11f)];
        foreach (var t in teeth) DrawTooth(Low(t.X - 2f, 2f), Low(t.X + 7f, 2f), t.Y * 0.95f);
        Paint.Smooth(this, [Low(-30f, 2f), Low(-6f, 0f), Low(20f, 2f), Low(44f, 1f), Low(60f, 0f), Low(59f, 10f), Low(48f, 24f), Low(31f, 34f), Low(10f, 37f), Low(-11f, 32f), Low(-26f, 19f)], skin.Darkened(0.07f), CharacterMaterial.Leaf, InkWidth, down, 0.36f);
        Paint.Tube(this, [Low(6f, 1f), Low(34f, 4f), Low(59f, 2f)], [2.6f, 5f, 5.6f], lip.Darkened(0.05f), CharacterMaterial.Leaf, 2.2f, 0.3f);

        foreach (var t in teeth) DrawTooth(Up(t.X + 7f, -2f), Up(t.X - 2f, -2f), t.Y * 1.15f);
        Paint.Smooth(this, [Up(-28f, 14f), Up(-36f, -4f), Up(-31f, -22f), Up(-17f, -36f), Up(3f, -42f), Up(24f, -40f), Up(43f, -30f), Up(56f, -15f), Up(61f, -2f), Up(44f, -1f), Up(20f, -2f), Up(2f, 3f), Up(-2f, 16f), Up(-15f, 21f)], skin, CharacterMaterial.Leaf, InkWidth, up, 0.38f, seam: false);
        Paint.Tube(this, [Up(6f, 1f), Up(34f, -4f), Up(60f, -2f)], [2.6f, 5.2f, 6f], lip, CharacterMaterial.Leaf, 2.2f, 0.3f);
        // Creases at the corner of the mouth.
        Paint.Line(this, [cheek + new Vector2(1f, -8f), cheek + new Vector2(-4f, 0f), cheek + new Vector2(0f, 8f)], Paint.Seam(skin), 2.2f);

        if (_stun > 0.3f)
        {
            float swing = 5f * _tongue.Value + 2f * MathF.Sin(_anim * 4f);
            Paint.Tube(this, [Low(34f, 1f), Low(50f, 0f), Low(58f, 12f) + new Vector2(swing * 0.4f, 0f), Low(56f, 26f) + new Vector2(swing, 0f)], [5f, 7f, 8.6f, 7f], Palette.PlantTongue, CharacterMaterial.Slick, 1.9f, 0.34f);
        }

        // A few spots under the jaw, and the light on the skull.
        Paint.Discs(this, [Low(20f, 19f), Low(33f, 24f), Low(39f, 14f), Low(6f, 23f)], [4.6f, 3f, 2.6f, 2.8f], 0f, Palette.PlantDark with { A = 0.75f });
        Paint.Tube(this, [Up(-24f, -20f), Up(-12f, -31f), Up(4f, -36f)], [1.6f, 3f, 1.6f], lip.Lightened(0.35f), CharacterMaterial.Leaf, 0f, 0f);
    }

    private void DrawTooth(Vector2 a, Vector2 b, float length)
    {
        var n = (b - a).Normalized().Orthogonal();
        var tip = (a + b) * 0.5f + n * length;
        Paint.Poly(this, [a, a.Lerp(tip, 0.55f) + (a - b) * 0.07f, tip, b.Lerp(tip, 0.55f) + (b - a) * 0.07f, b], Palette.White, CharacterMaterial.Horn, 1.8f, 1.5f, 0.1f);
    }
}
