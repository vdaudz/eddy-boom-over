using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Beach monster in a duck ring and an army cap, throwing grenades (spec 017).</summary>
public partial class GrenadierNode : Node2D, IAnimatedActor
{
    public static readonly Rect2 CullBounds = new(-130f, -190f, 260f, 210f);
    private static readonly Color[] Skins = [new("8fae45"), new("d9774f"), new("9a7bb8"), new("d8b64a")];

    private float _time;
    private float _sinceThrow = 10f;
    private NVec _target;
    private float _roar, _stun, _lid;
    private Vector2 _look = Vector2.Right;
    // The throw goes through the whole body (CP-20): hips, chest, crown, arm; belly, buoy and cap come last.
    private readonly BodyMotion _acting = new(4.6f, 0.5f, 3.6f);
    private Elastic _armAngle = new(4.4f, 0.62f, 1.15f), _armReach = new(4.4f, 0.6f, 27f), _belly = new(3f, 0.22f), _buoy = new(2.4f, 0.26f), _cap = new(3.4f, 0.24f);
    private GrenadierState _shown;
    private SpineWarp _spine;
    private MonsterPose _pose;
    private readonly TurnAround _turn = new();
    private bool _posed;

    public float AnimTime => _time;

    public override void _Ready() => Paint.Setup(this);

    public Grenadier Model { get; private set; } = null!;
    public int Id { get; private set; }
    public Color Skin => Skins[Id % Skins.Length];

    public static GrenadierNode Create(int id, GrenadierDef def) => new()
    {
        Id = id, Model = new Grenadier(def.Feet), Position = def.Feet.ToGodot(), Name = $"Grenadier{id}", ZIndex = 3, _time = id * 1.3f,
    };

    public GrenadierEvent Tick(float dt, NVec playerFeet, bool alive, bool grenadeReady)
    {
        _target = playerFeet;
        var ev = Model.Update(dt, playerFeet, alive, grenadeReady);
        if (ev == GrenadierEvent.Throw) _sinceThrow = 0f;
        if (!Model.IsActive) Visible = false;
        return ev;
    }

    public override void _Process(double delta)
    {
        Animate(ActorClock.Step(delta));
        OnScreen.RedrawIfVisible(this, CullBounds);
    }

    private void Animate(float dt)
    {
        if (dt <= 0f) return;
        bool stunned = Model.State == GrenadierState.Stunned;
        float aim = Model.AimProgress;
        _time += dt;
        if (_shown != Model.State)
        {
            if (stunned) _acting.Kick(-9f, -7f);
            _shown = Model.State;
        }

        if (_sinceThrow == 0f)
        {
            _acting.Kick(16f, 5f);
            _armAngle.Kick(34f);
            _cap.Kick(90f);
        }

        _sinceThrow += dt;
        bool whip = _sinceThrow < 0.26f;
        _turn.Update(dt, Model.Facing, instant: !_posed);
        _posed = true;
        _acting.Update(dt, Acting.Grenadier(Model.State, aim, _sinceThrow, _time));

        float k = Damp.Step(0f, 0.75f, aim);
        _stun = Damp.To(_stun, stunned ? 1f : 0f, 14f, dt);
        _roar = Damp.To(_roar, stunned ? 0.3f : whip ? 1f : 0.55f * k, whip ? 42f : 14f, dt);
        _lid = Damp.To(_lid, whip ? 0f : 0.3f + 0.16f * k, 18f, dt);
        // The arm winds up behind the head, then comes over the top.
        _armAngle.Update(dt, whip ? 0.75f : stunned ? 1.5f : Mathf.Lerp(1.15f, -1.6f, k));
        _armReach.Update(dt, whip ? 54f : 27f + 31f * k);
        _belly.Update(dt, -7f * _acting.Hips);
        _buoy.Update(dt, 0.11f * _acting.Hips);
        _cap.Update(dt, 0f);

        float hips = _acting.Hips, chest = _acting.Chest, head = _acting.Head, wobble = _stun * MathF.Sin(_time * 8f);
        _spine = new SpineWarp(MonsterArt.Waist, MonsterArt.SpineLength, new NVec(7f * hips, 2f * MathF.Abs(hips)), 0.05f * hips, 0.12f * chest + 0.2f * head, _acting.Height);
        var shoulder = _spine.Map(MonsterArt.Shoulder.ToNumerics());
        var hand = new Vector2(shoulder.X, shoulder.Y) + Vector2.FromAngle(_armAngle.Value) * _armReach.Value;
        var back = _spine.Map(new NVec(-30f, -60f));
        // The other arm balances; the front foot lifts during the wind-up and stomps on the throw.
        float balance = 2f + 1.3f * k - 0.5f * chest * (whip ? 1f : 0f) + 0.12f * MathF.Sin(_time * 3.5f - 0.8f) + 0.4f * wobble;
        var handL = new Vector2(back.X, back.Y) + Vector2.FromAngle(balance) * (30f + 10f * k);
        float lift = MathF.Max(0f, -hips);
        var footR = new Vector2(17f + 12f * lift + 5f * MathF.Max(0f, hips), -15f * MathF.Min(1f, lift));
        var footL = new Vector2(-17f - 3f * MathF.Max(0f, hips), -6f * MathF.Min(1f, MathF.Max(0f, hips)));
        var look = (_target - Model.Feet).ToGodot().Normalized() * new Vector2(Model.Facing, 1f);
        _look = _look.Lerp(look, 1f - MathF.Exp(-14f * dt));
        _pose = new MonsterPose(_spine, handL, hand, footL, footR, _roar, _look, _lid, _belly.Value + 1.2f * MathF.Sin(_time * 3.5f - 1f), stunned);
    }

    public override void _Draw()
    {
        bool stunned = Model.State == GrenadierState.Stunned;
        float aim = Model.AimProgress;
        Toon.GroundShadow(this, new Vector2(0f, 2f), 50f * _acting.Width, 0.38f);

        var place = new Transform2D(0f, new Vector2(_turn.ScaleX * _acting.Width, 1f), 0f, Vector2.Zero);
        // One silhouette, then the flesh over it (CP-24).
        Paint.BeginInk();
        DrawMonster(place);
        Paint.BeginFill(this, new Vector2(0f, -58f), 66f);
        DrawMonster(place);
        Paint.End();

        if (aim > 0f)
        {
            DrawSetTransformMatrix(place);
            var held = _pose.HandR + Vector2.FromAngle(_armAngle.Value) * 11f;
            Toon.Glow(this, held, 46f, Palette.TntRed with { A = 0.5f * aim });
            MonsterArt.Grenade(this, held, 1f, MathF.Sin(_time * 40f) > 0f ? 0.6f * aim : 0f);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (stunned)
        {
            Span<Vector2> star = stackalloc Vector2[10];
            var top = _spine.Map(new NVec(0f, -132f));
            for (int i = 0; i < 3; i++)
            {
                float a = _time * 5f + i * Mathf.Tau / 3f;
                Toon.Poly(this, Toon.Star(star, new Vector2(top.X * Model.Facing + Mathf.Cos(a) * 40f, top.Y + Mathf.Sin(a) * 9f), 10f, 4.5f), Palette.Spark, 2.2f);
            }
        }
        else if (aim > 0f)
        {
            Toon.Text(this, new Vector2(0f, -170f), "!", 46, Palette.TntRed, 8);
        }
    }

    private void DrawMonster(Transform2D place)
    {
        MonsterArt.Body(this, place, Skin, _time, _pose);
        DrawDuckRing(place);
        DrawCap(place);
        MonsterArt.FrontArm(this, place, Skin, _pose);
    }

    private void DrawDuckRing(Transform2D place)
    {
        // The buoy hangs on the hips and keeps wobbling after them.
        float tilt = _buoy.Value + 0.02f * MathF.Sin(_time * 3.5f - 1.2f), nod = 3f * MathF.Sin(_time * 3.5f - 2f) - 60f * (_buoy.Value - 0.11f * _acting.Hips);
        Paint.Place(this, place * Paint.On(_spine, new Vector2(0f, -25f)) * new Transform2D(tilt, new Vector2(0f, 1.5f * MathF.Sin(_time * 3.5f - 1.2f))));
        Paint.Blob(this, Vector2.Zero, new Vector2(52f, 14f), Palette.Gold, CharacterMaterial.Slick, 2.8f, 0f, 0.42f, 90f);
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 30f - 4f, y = 2f * i * i;
            Paint.Smooth(this, [new(x - 6f, -12.6f + y), new(x + 6f, -12.8f + y), new(x + 8.6f, 0f), new(x + 7f, 12.6f - y), new(x - 5f, 12.8f - y), new(x - 3f, 0f)], Palette.White, CharacterMaterial.Slick, 0f, 0f, 0.3f, 90f);
        }

        Paint.Glint(this, new Vector2(-38f, -5f), new Vector2(-19f, -8f), 3f, 0.7f);
        // Neck and head of the duck, one piece with the buoy.
        Paint.Tube(this, [new(43f, 0f), new(51f, -9f), new(53f + nod * 0.3f, -18f), new(57f + nod, -26f)], [8f, 7f, 6.6f, 11f], Palette.Gold, CharacterMaterial.Slick, 2.6f, 0.36f, 90f, melt: 0.3f);
        var o = new Vector2(57f + nod, -26f);
        Paint.Smooth(this, [o + new Vector2(8f, -3.6f), o + new Vector2(16f, -2.4f), o + new Vector2(23f, 2.4f), o + new Vector2(15f, 5.4f), o + new Vector2(7f, 5.6f)], Palette.SparkHot, CharacterMaterial.Slick, 2.4f);
        Paint.Oval(this, o + new Vector2(3f, -3.4f), new Vector2(2.5f, 2.8f), Palette.Ink, 0f);
        Paint.Oval(this, o + new Vector2(2.3f, -4.4f), new Vector2(0.9f, 0.9f), Palette.White, 0f);
    }

    private void DrawCap(Transform2D place)
    {
        // Loose cap: pops off the crown on the throw and falls back in place.
        float hop = MathF.Max(0f, _cap.Value);
        Paint.Place(this, place * Paint.On(_spine, new Vector2(0f, -96f)) * new Transform2D(-0.03f * hop - 0.05f * (_acting.Head - _acting.Chest), new Vector2(0f, -hop)));
        var khaki = new Color("76743f");
        Paint.Smooth(this, [new(-29f, 2f), new(-27f, -14f), new(-13f, -22f), new(6f, -23f), new(23f, -17f), new(30f, 0f), new(0f, 4f)], khaki, CharacterMaterial.Cloth, 2.8f, 0.1f, 0.34f, 60f);
        Paint.Smooth(this, [new(18f, -4f), new(34f, -4f), new(50f, 2f), new(46f, 7f), new(20f, 5f)], khaki.Darkened(0.2f), CharacterMaterial.Cloth, 2.4f, 0f, 0.3f);
        Paint.Limb(this, [new(-28f, 0f), new(0f, 2f), new(29f, -2f)], 5f, 5f, khaki.Darkened(0.32f), CharacterMaterial.Cloth, 1.4f);
        if (!Paint.Inking) Toon.Poly(this, Toon.Star(stackalloc Vector2[10], new Vector2(3f, -12f), 6.8f, 3f), Palette.TntRed, 1.4f);
    }
}
