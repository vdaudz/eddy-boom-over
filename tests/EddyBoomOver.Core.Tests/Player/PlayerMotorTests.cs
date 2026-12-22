using EddyBoomOver.Core.Player;

namespace EddyBoomOver.Core.Tests.Player;

/// <summary>Spec 001 — PM-xx.</summary>
public class PlayerMotorTests
{
    private const float Dt = 1f / 60f;
    private static readonly MotorContext Ground = new(OnFloor: true);
    private static readonly MotorContext Air = new(OnFloor: false);
    private static readonly PlayerInput Right = new(MoveX: 1f);
    private static readonly PlayerInput JumpTap = new(JumpPressed: true, JumpHeld: true);
    private static readonly PlayerInput JumpHold = new(JumpHeld: true);

    private static PlayerMotor Run(PlayerMotor m, PlayerInput input, MotorContext ctx, int frames)
    {
        for (int i = 0; i < frames; i++) m.Step(input, ctx, Dt);
        return m;
    }

    [Fact]
    public void PM01_Running_reaches_but_never_exceeds_max_speed()
    {
        var m = Run(new PlayerMotor(), Right, Ground, 120);
        Assert.Equal(m.Tuning.MaxRunSpeed, m.Velocity.X, 0.01f);
    }

    [Fact]
    public void PM02_Releasing_direction_on_floor_stops_quickly()
    {
        var m = Run(new PlayerMotor(), Right, Ground, 120);
        Run(m, PlayerInput.None, Ground, 9); // 0.15 s
        Assert.Equal(0f, m.Velocity.X);
    }

    [Fact]
    public void PM03_Jump_from_floor_sets_upward_velocity()
    {
        var m = new PlayerMotor();
        m.Step(JumpTap, Ground, Dt);
        Assert.Equal(JumpKind.Ground, m.LastJump);
        // One gravity step already applied after the impulse.
        Assert.Equal(-m.Tuning.JumpVelocity + m.Tuning.Gravity * Dt, m.Velocity.Y, 0.01f);
    }

    [Fact]
    public void PM04_Only_one_double_jump_before_landing()
    {
        var m = new PlayerMotor();
        m.Step(JumpTap, Ground, Dt);
        Run(m, JumpHold, Air, 20);
        m.Step(JumpTap, Air, Dt);
        Assert.Equal(JumpKind.Air, m.LastJump);
        Run(m, JumpHold, Air, 10);
        m.Step(JumpTap, Air, Dt);
        Assert.Equal(JumpKind.None, m.LastJump);
        Assert.Equal(1, m.AirJumpsUsed);

        m.Step(PlayerInput.None, Ground, Dt); // land: air jumps refill
        Assert.Equal(0, m.AirJumpsUsed);
    }

    [Fact]
    public void PM05_Coyote_time_allows_ground_jump_shortly_after_leaving_ledge()
    {
        var m = new PlayerMotor();
        m.Step(Right, Ground, Dt);
        Run(m, Right, Air, 4); // ~0.067 s after the ledge
        m.Step(JumpTap, Air, Dt);
        Assert.Equal(JumpKind.Ground, m.LastJump);
        Assert.Equal(0, m.AirJumpsUsed);
    }

    [Fact]
    public void PM05_After_coyote_time_the_jump_is_the_double_jump()
    {
        var m = new PlayerMotor();
        m.Step(Right, Ground, Dt);
        Run(m, Right, Air, 12); // 0.2 s
        m.Step(JumpTap, Air, Dt);
        Assert.Equal(JumpKind.Air, m.LastJump);
    }

    [Fact]
    public void PM06_Jump_pressed_just_before_landing_is_buffered()
    {
        var m = new PlayerMotor();
        m.Step(JumpTap, Ground, Dt);            // first jump
        Run(m, JumpHold, Air, 10);
        m.Step(JumpTap, Air, Dt);               // uses double jump
        Run(m, PlayerInput.None, Air, 30);
        m.Step(JumpTap, Air, Dt);               // no jumps left: buffered
        Assert.Equal(JumpKind.None, m.LastJump);
        Run(m, JumpHold, Air, 4);               // 0.067 s later...
        m.Step(JumpHold, Ground, Dt);           // ...lands
        Assert.Equal(JumpKind.Ground, m.LastJump);
    }

    [Fact]
    public void PM06_Buffer_expires()
    {
        var m = new PlayerMotor();
        m.Step(JumpTap, Ground, Dt);
        Run(m, JumpHold, Air, 10);
        m.Step(JumpTap, Air, Dt);
        Run(m, PlayerInput.None, Air, 30);
        m.Step(JumpTap, Air, Dt);
        Run(m, PlayerInput.None, Air, 12); // 0.2 s > buffer
        m.Step(PlayerInput.None, Ground, Dt);
        Assert.Equal(JumpKind.None, m.LastJump);
    }

    [Fact]
    public void PM07_Releasing_jump_while_rising_cuts_the_jump()
    {
        var held = new PlayerMotor();
        held.Step(JumpTap, Ground, Dt);
        held.Step(JumpHold, Air, Dt);

        var released = new PlayerMotor();
        released.Step(JumpTap, Ground, Dt);
        released.Step(PlayerInput.None, Air, Dt);

        Assert.True(released.Velocity.Y > held.Velocity.Y, "released jump should rise slower");
        Assert.True(released.Velocity.Y < 0f, "still rising, just slower");
    }

    [Fact]
    public void PM08_Fall_speed_is_capped()
    {
        var m = Run(new PlayerMotor(), PlayerInput.None, Air, 300);
        Assert.Equal(m.Tuning.MaxFallSpeed, m.Velocity.Y, 0.01f);
    }

    [Fact]
    public void PM09_Facing_follows_last_horizontal_input()
    {
        var m = new PlayerMotor();
        Assert.Equal(1, m.Facing);
        m.Step(new PlayerInput(MoveX: -1f), Ground, Dt);
        Assert.Equal(-1, m.Facing);
        m.Step(PlayerInput.None, Ground, Dt);
        Assert.Equal(-1, m.Facing);
    }

    [Fact]
    public void PM10_Pressing_up_on_a_ladder_climbs_without_gravity()
    {
        var m = new PlayerMotor();
        var ladder = new MotorContext(OnFloor: false, CanClimb: true);
        Run(m, new PlayerInput(MoveY: -1f), ladder, 10);
        Assert.True(m.IsClimbing);
        Assert.Equal(-m.Tuning.ClimbSpeed, m.Velocity.Y, 0.01f);

        Run(m, PlayerInput.None, ladder, 10);
        Assert.Equal(0f, m.Velocity.Y);
    }

    [Fact]
    public void PM10_Leaving_the_climbable_area_stops_climbing()
    {
        var m = new PlayerMotor();
        m.Step(new PlayerInput(MoveY: -1f), new MotorContext(false, CanClimb: true), Dt);
        m.Step(new PlayerInput(MoveY: -1f), new MotorContext(false, CanClimb: false), Dt);
        Assert.False(m.IsClimbing);
    }

    [Fact]
    public void PM11_Jumping_from_a_rope_releases_it()
    {
        var m = new PlayerMotor();
        var rope = new MotorContext(OnFloor: false, CanClimb: true);
        m.Step(new PlayerInput(MoveY: -1f), rope, Dt);
        m.Step(JumpTap, rope, Dt);
        Assert.False(m.IsClimbing);
        Assert.Equal(JumpKind.FromClimb, m.LastJump);
        Assert.True(m.Velocity.Y < 0f);
    }

    [Fact]
    public void PM12_Down_plus_jump_on_a_plank_drops_through()
    {
        var m = new PlayerMotor();
        var plank = new MotorContext(OnFloor: true, OnOneWayFloor: true);
        m.Step(new PlayerInput(MoveY: 1f, JumpPressed: true, JumpHeld: true), plank, Dt);
        Assert.True(m.DropThroughRequested);
        Assert.Equal(JumpKind.None, m.LastJump);
    }

    [Fact]
    public void PM12_Down_plus_jump_on_stone_just_jumps()
    {
        var m = new PlayerMotor();
        m.Step(new PlayerInput(MoveY: 1f, JumpPressed: true, JumpHeld: true), Ground, Dt);
        Assert.False(m.DropThroughRequested);
        Assert.Equal(JumpKind.Ground, m.LastJump);
    }

    [Fact]
    public void PM13_Stick_drift_inside_deadzone_is_ignored()
    {
        var m = Run(new PlayerMotor(), new PlayerInput(MoveX: 0.2f), Ground, 30);
        Assert.Equal(0f, m.Velocity.X);
    }

    [Fact]
    public void PM14_Frozen_motor_ignores_input_and_brakes()
    {
        var m = Run(new PlayerMotor(), Right, Ground, 60);
        m.IsFrozen = true;
        Run(m, Right, Ground, 15);
        m.Step(JumpTap, Ground, Dt);
        Assert.Equal(0f, m.Velocity.X);
        Assert.Equal(JumpKind.None, m.LastJump);
    }

    [Fact]
    public void PM15_Default_tuning_reaches_at_least_300px()
    {
        var t = PlayerTuning.Default;
        Assert.True(t.MaxReachHeight >= 300f, $"reach {t.MaxReachHeight}");
        Assert.True(t.JumpApexHeight >= 180f, $"single jump {t.JumpApexHeight}");
    }

    [Fact]
    public void HL05_ApplyImpulse_launches_player_and_optionally_resets_air_jumps()
    {
        var m = new PlayerMotor();
        var rope = new MotorContext(OnFloor: false, CanClimb: true);
        m.Step(new PlayerInput(MoveY: -1f), rope, Dt);
        Assert.True(m.IsClimbing);

        m.Step(JumpTap, Air, Dt);
        m.Step(JumpTap, Air, Dt);
        m.ApplyImpulse(new Vector2(200f, -1380f), resetAirJumps: true);

        Assert.False(m.IsClimbing);
        Assert.Equal(200f, m.Velocity.X);
        Assert.Equal(-1380f, m.Velocity.Y);
        Assert.Equal(0, m.AirJumpsUsed);

        // External impulses must not be halved by variable jump cut when Jump is not held.
        m.Step(PlayerInput.None, Air, Dt);
        Assert.True(m.Velocity.Y < -1300f, $"impulse was cut: {m.Velocity.Y}");
    }
}
