using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Bouncing grenade, reused by its grenadier for every throw (spec 017, GR-08).</summary>
public partial class GrenadeNode : CharacterBody2D
{
    private const float Bounce = 0.42f;

    private float _time;
    private bool _resting;
    private readonly RateEmitter _sparks = new(), _flames = new(), _smoke = new(), _trail = new();

    public Grenade Model { get; } = new();
    /// <summary>The player sent it back (GR-10).</summary>
    public bool WasReturned { get; private set; }
    public int Id { get; private set; }

    public static GrenadeNode Create(int id) => new()
    {
        Id = id, Name = $"Grenade{id}", ZIndex = 4, Visible = false,
        CollisionLayer = 0,
        CollisionMask = PhysicsLayers.Bit(PhysicsLayers.World) | PhysicsLayers.Bit(PhysicsLayers.OneWay),
    };

    public override void _Ready() => AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Grenade.Size.X / 2f } });

    public void Throw(NVec from, NVec velocity)
    {
        Model.Throw(from, velocity);
        GlobalPosition = from.ToGodot();
        ResetPhysicsInterpolation();
        Velocity = velocity.ToGodot();
        Rotation = 0f;
        _resting = false;
        WasReturned = false;
        Visible = true;
    }

    public bool Bat(int direction, NVec? target)
    {
        if (!Model.TryBat(direction, target)) return false;
        Velocity = Model.Velocity.ToGodot();
        _resting = false;
        WasReturned = true;
        return true;
    }

    public void Clear()
    {
        Model.Clear();
        Visible = false;
    }

    public void Tick(float dt)
    {
        _time += dt;
        if (!Model.IsLive) return;
        if (!Model.Update(dt)) Move(dt);
        if (FxSystem.Current is not { } fx) return;
        var tip = GlobalPosition + new Vector2(0f, -20f).Rotated(Rotation);
        fx.FuseSparks(tip, _sparks.Step(dt, fx.Rate(FxSystem.FuseSparksPerSecond)));
        fx.Glow(GlobalPosition, 40f + 45f * Model.Urgency, Palette.TntRed with { A = 0.25f + 0.4f * Model.Urgency });
        if (Model.State == GrenadeState.Batted)
            fx.FireTrail(GlobalPosition, Velocity, _flames.Step(dt, fx.Rate(FxSystem.TrailFlamesPerSecond)),
                _smoke.Step(dt, FxSystem.TrailSmokePerSecond), _trail.Step(dt, fx.Rate(FxSystem.TrailSparksPerSecond)));
    }

    private void Move(float dt)
    {
        if (_resting) return;
        // Trapezoidal step: the lob lands where the ballistic solver aimed, at any tick rate.
        var v0 = Velocity;
        Velocity += new Vector2(0f, Grenade.Gravity * dt);
        Rotation += Velocity.X * dt * 0.018f;
        var hit = MoveAndCollide((v0 + Velocity) * 0.5f * dt);
        Model.SyncPosition(GlobalPosition.ToNumerics());
        if (hit is null || Model.NotifyImpact()) return;
        var n = hit.GetNormal();
        Velocity = Velocity.Bounce(n) * Bounce;
        if (n.Y < -0.5f && MathF.Abs(Velocity.Y) < 90f)
        {
            Velocity = Vector2.Zero;
            _resting = true;
        }
    }

    public override void _Process(double delta)
    {
        if (Model.IsLive) OnScreen.RedrawIfVisible(this, new Rect2(-40f, -40f, 80f, 80f));
    }

    public override void _Draw()
    {
        float u = Model.Urgency;
        bool blink = MathF.Sin(_time * (12f + 40f * u)) > 0.2f;
        MonsterArt.Grenade(this, Vector2.Zero, 1.25f + (blink ? 0.12f * u : 0f), blink ? 0.35f + 0.6f * u : 0f);
    }
}
