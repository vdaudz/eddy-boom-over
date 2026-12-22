using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Player;

public enum JumpKind { None, Ground, Air, FromClimb }

/// <summary>Collision facts the host engine reports from the previous physics step.</summary>
public readonly record struct MotorContext(bool OnFloor, bool OnOneWayFloor = false, bool CanClimb = false);

/// <summary>
/// Engine-agnostic platformer kinematics (spec 001). The host feeds input + context,
/// moves the body with the returned velocity, then calls <see cref="SyncAfterMove"/>.
/// </summary>
public sealed class PlayerMotor
{
    private float _coyote;
    private float _buffer;
    private bool _jumpCut;

    public PlayerMotor(PlayerTuning? tuning = null) => Tuning = tuning ?? PlayerTuning.Default;

    public PlayerTuning Tuning { get; }
    public Vector2 Velocity { get; private set; }
    public int Facing { get; private set; } = 1;
    public bool IsClimbing { get; private set; }
    public int AirJumpsUsed { get; private set; }
    public JumpKind LastJump { get; private set; }
    public bool DropThroughRequested { get; private set; }

    /// <summary>When frozen (defusing, dead) the motor ignores input and only brakes/falls.</summary>
    public bool IsFrozen { get; set; }

    /// <summary>Temporary changes from a potion (spec 016, MG-06).</summary>
    public MotorModifiers Modifiers { get; set; } = MotorModifiers.None;

    public Vector2 Step(in PlayerInput input, in MotorContext ctx, float dt)
    {
        LastJump = JumpKind.None;
        DropThroughRequested = false;
        var v = Velocity;
        var t = Tuning;

        float moveX = IsFrozen ? 0f : MathUtil.ApplyDeadzone(input.MoveX, t.StickDeadzone);
        if (Modifiers.InvertX) moveX = -moveX;
        float moveY = IsFrozen ? 0f : MathUtil.ApplyDeadzone(input.MoveY, t.StickDeadzone);
        bool jumpPressed = !IsFrozen && input.JumpPressed;
        bool jumpHeld = !IsFrozen && input.JumpHeld;

        if (ctx.OnFloor)
        {
            _coyote = t.CoyoteTime;
            AirJumpsUsed = 0;
        }
        else
        {
            _coyote = MathF.Max(0f, _coyote - dt);
        }

        _buffer = jumpPressed ? t.JumpBufferTime : MathF.Max(0f, _buffer - dt);
        if (moveX != 0f) Facing = MathF.Sign(moveX);

        // --- Climbing (ladders, ropes) ---
        if (!ctx.CanClimb) IsClimbing = false;
        else if (!IsClimbing && !IsFrozen)
        {
            bool up = moveY < -0.5f;
            bool downFromAir = moveY > 0.5f && !ctx.OnFloor;
            bool downFromPlank = moveY > 0.5f && ctx.OnOneWayFloor;
            if (up || downFromAir || downFromPlank)
            {
                IsClimbing = true;
                AirJumpsUsed = 0;
                if (downFromPlank) DropThroughRequested = true;
            }
        }

        if (IsClimbing)
        {
            if (_buffer > 0f)
            {
                IsClimbing = false;
                _buffer = 0f;
                _jumpCut = false;
                v = new Vector2(moveX * t.MaxRunSpeed, -t.JumpVelocity * 0.85f);
                LastJump = JumpKind.FromClimb;
                Velocity = v;
                return v;
            }

            if (ctx.OnFloor && moveY > 0.5f && !ctx.OnOneWayFloor)
            {
                IsClimbing = false; // reached the bottom
            }
            else
            {
                v = new Vector2(moveX * t.ClimbSpeed * 0.6f, moveY * t.ClimbSpeed);
                Velocity = v;
                return v;
            }
        }

        // --- Horizontal ---
        float target = moveX * t.MaxRunSpeed * Modifiers.SpeedScale;
        float accel = ctx.OnFloor
            ? (moveX == 0f ? t.GroundDeceleration : t.GroundAcceleration)
            : t.AirAcceleration;
        v.X = MathUtil.MoveToward(v.X, target, accel * dt);

        // --- Drop through one-way planks: Down + Jump ---
        if (ctx.OnFloor && ctx.OnOneWayFloor && moveY > 0.5f && _buffer > 0f)
        {
            DropThroughRequested = true;
            _buffer = 0f;
            _coyote = 0f;
        }
        // --- Jumps ---
        else if (_buffer > 0f)
        {
            if (_coyote > 0f)
            {
                v.Y = -t.JumpVelocity;
                LastJump = JumpKind.Ground;
                _coyote = 0f;
                _buffer = 0f;
                _jumpCut = false;
            }
            else if (AirJumpsUsed < t.MaxAirJumps)
            {
                v.Y = -t.DoubleJumpVelocity;
                AirJumpsUsed++;
                LastJump = JumpKind.Air;
                _buffer = 0f;
                _jumpCut = false;
            }
        }

        // --- Gravity & variable jump height ---
        bool justJumped = LastJump != JumpKind.None;
        if (!ctx.OnFloor || justJumped)
        {
            if (v.Y < 0f && !jumpHeld && !_jumpCut && !justJumped)
            {
                v.Y *= t.JumpCutMultiplier;
                _jumpCut = true;
            }

            float g = t.Gravity * Modifiers.GravityScale * (v.Y > 0f ? t.FallGravityMultiplier : 1f);
            v.Y = MathF.Min(v.Y + g * dt, t.MaxFallSpeed);
        }
        else if (v.Y > 0f)
        {
            v.Y = 0f;
        }

        Velocity = v;
        return v;
    }

    /// <summary>Velocity after the engine resolved collisions.</summary>
    public void SyncAfterMove(Vector2 velocity) => Velocity = velocity;

    public void Reset()
    {
        Velocity = Vector2.Zero;
        IsClimbing = false;
        AirJumpsUsed = 0;
        _coyote = 0f;
        _buffer = 0f;
        _jumpCut = false;
        IsFrozen = false;
        LastJump = JumpKind.None;
    }

    /// <summary>Applies an external launch impulse (spring pad, stomp bounce, knockback).</summary>
    public void ApplyImpulse(Vector2 velocity, bool resetAirJumps = false)
    {
        IsClimbing = false;
        _coyote = 0f;
        _buffer = 0f;
        _jumpCut = true;
        if (resetAirJumps) AirJumpsUsed = 0;
        Velocity = velocity;
    }

    public void ForceFacing(int facing) => Facing = facing >= 0 ? 1 : -1;
}
