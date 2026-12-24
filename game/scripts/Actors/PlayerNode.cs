using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Geometry;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;
using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Magic;
using EddyBoomOver.Core.Player;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Game.Audio;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using EddyBoomOver.Game.Input;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Le Petit Barbare. Thin Godot shell around <see cref="PlayerMotor"/> (spec 001).</summary>
public partial class PlayerNode : CharacterBody2D
{
    public const float DefuseDuration = 0.45f;
    public static readonly NVec HurtboxSize = new(40f, 88f);

    private float _dropTimer;
    private float _defuseTimer;

    public PlayerMotor Motor { get; } = new();
    public MagicState Magic { get; } = new();
    public SwingAction Swing { get; } = new();
    public PlayerVisual Visual { get; private set; } = null!;

    /// <summary>When set, inputs come from this timeline instead of the gamepad (demo / self test).</summary>
    public InputTimeline? ScriptedInput { get; set; }

    /// <summary>Ray from 30 px above the feet down to the ground (contact shadow).</summary>
    public GroundProbe Ground { get; private set; } = null!;

    public bool IsDead { get; private set; }
    public bool IsLocked { get; set; }
    public bool OnOneWay { get; private set; }
    public bool DefuseRequested { get; private set; }
    public bool MagicRequested { get; private set; }
    public bool IsDefusing => _defuseTimer > 0f;
    public int Facing => Motor.Facing;
    public NVec Feet => GlobalPosition.ToNumerics();
    public NVec Center => Feet + new NVec(0f, -46f);
    public Aabb Hurtbox => Aabb.FromFeet(Feet, HurtboxSize * Magic.HurtboxScale);

    public override void _Ready()
    {
        Name = "Player";
        ZIndex = 5;
        CollisionLayer = PhysicsLayers.Bit(PhysicsLayers.Player);
        CollisionMask = PhysicsLayers.Bit(PhysicsLayers.World) | PhysicsLayers.Bit(PhysicsLayers.OneWay);
        FloorSnapLength = 14f;
        FloorMaxAngle = Mathf.DegToRad(50f);
        AddChild(new CollisionShape2D
        {
            Shape = new CapsuleShape2D { Radius = 22f, Height = 92f },
            Position = new Vector2(0f, -46f),
        });
        Ground = new GroundProbe(new Vector2(0f, -30f));
        AddChild(Ground);
        Visual = new PlayerVisual(this);
        AddChild(Visual);
    }

    public PlayerInput ReadInput()
    {
        if (ScriptedInput is not null) return ScriptedInput.Sample((float)GetPhysicsProcessDeltaTime());
        return new PlayerInput(
            Godot.Input.GetAxis(ActionNames.MoveLeft, ActionNames.MoveRight),
            Godot.Input.GetAxis(ActionNames.MoveUp, ActionNames.MoveDown),
            Godot.Input.IsActionJustPressed(ActionNames.Jump),
            Godot.Input.IsActionPressed(ActionNames.Jump),
            Godot.Input.IsActionJustPressed(ActionNames.Attack),
            Godot.Input.IsActionJustPressed(ActionNames.Defuse),
            Godot.Input.IsActionJustPressed(ActionNames.Magic));
    }

    /// <summary>Called by GameWorld once per physics frame.</summary>
    public void Tick(float dt, bool canClimb)
    {
        DefuseRequested = false;
        MagicRequested = false;
        if (IsDead)
        {
            Visual.Tick(dt);
            return;
        }

        var input = IsLocked ? PlayerInput.None : ReadInput();

        if (_defuseTimer > 0f) _defuseTimer -= dt;
        Motor.IsFrozen = IsDefusing || IsLocked;

        if (input.AttackPressed && Magic.CanSwing && !Motor.IsFrozen && !Motor.IsClimbing && Swing.TryStart())
        {
            Visual.OnSwing();
            AudioManager.Sfx(SfxId.BatSwing);
        }
        Swing.Update(dt);
        DefuseRequested = input.DefusePressed && !Motor.IsFrozen && !Motor.IsClimbing;

        MagicRequested = input.MagicPressed && !Motor.IsFrozen;

        var v = Motor.Step(input, new MotorContext(IsOnFloor(), OnOneWay, canClimb), dt);
        if (Motor.LastJump != JumpKind.None)
        {
            Visual.OnJump(Motor.LastJump);
            AudioManager.Sfx(Motor.LastJump == JumpKind.Air ? SfxId.DoubleJump : SfxId.Jump);
        }
        if (Motor.DropThroughRequested)
        {
            _dropTimer = 0.25f;
            Position += new Vector2(0f, 2f);
            AudioManager.Sfx(SfxId.DropThrough);
        }

        if (_dropTimer > 0f) _dropTimer -= dt;
        SetCollisionMaskValue(PhysicsLayers.OneWay, _dropTimer <= 0f && !Motor.IsClimbing);

        bool wasOnFloor = IsOnFloor();
        float fallSpeed = Velocity.Y;
        Velocity = v.ToGodot();
        MoveAndSlide();
        Motor.SyncAfterMove(Velocity.ToNumerics());
        if (!wasOnFloor && IsOnFloor() && fallSpeed > 220f)
        {
            Visual.OnLand(fallSpeed);
            AudioManager.Sfx(SfxId.Land, Math.Clamp(fallSpeed / 900f, 0.35f, 1.0f));
        }

        OnOneWay = false;
        for (int i = 0; i < GetSlideCollisionCount(); i++)
        {
            var col = GetSlideCollision(i);
            if (col.GetNormal().Y < -0.5f && col.GetCollider() is CollisionObject2D body && body.GetCollisionLayerValue(PhysicsLayers.OneWay))
                OnOneWay = true;
        }

        Visual.Tick(dt);
    }

    public void StartDefuse()
    {
        _defuseTimer = DefuseDuration;
        Swing.Cancel();
        Visual.OnDefuse();
    }

    public void Die(DeathCause cause)
    {
        IsDead = true;
        Velocity = Vector2.Zero;
        Swing.Cancel();
        Motor.IsFrozen = true;
        Magic.OnDeath();
        Visual.OnDeath(cause);
    }

    public void Bounce(float upSpeed)
    {
        Motor.ApplyImpulse(new NVec(Velocity.X, -MathF.Abs(upSpeed)), resetAirJumps: true);
        Velocity = Motor.Velocity.ToGodot();
        Visual.OnJump(JumpKind.Air);
    }

    public void ApplyKnockback(float vx, float vy)
    {
        Motor.ApplyImpulse(new NVec(vx, vy), resetAirJumps: false);
        Velocity = Motor.Velocity.ToGodot();
        Visual.OnSwing();
    }

    public void Respawn(Vector2 feet)
    {
        GlobalPosition = feet;
        ResetPhysicsInterpolation(); // PF-02: appear at the destination, no interpolated streak
        Velocity = Vector2.Zero;
        Motor.Reset();
        Swing.Cancel();
        IsDead = false;
        _defuseTimer = 0f;
        _dropTimer = 0f;
        Visual.OnRespawn();
    }
}
