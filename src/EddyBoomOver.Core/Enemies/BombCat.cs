using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Enemies;

public enum BombCatState { Patrolling, FuseLit, Batted, Exploded, Defused, Hexed }

public enum BombCatEvent { None, FuseLit, Exploded }

public sealed record BombCatTuning
{
    public float PatrolSpeed { get; init; } = 90f;
    public float ChaseSpeed { get; init; } = 200f;
    public float TriggerRadius { get; init; } = 300f;
    public float FuseDuration { get; init; } = 3.0f;
    /// <summary>Fuse given to an unlit cat that gets batted.</summary>
    public float BattedFuse { get; init; } = 1.6f;
    public float BatSpeedX { get; init; } = 1100f;
    public float BatSpeedY { get; init; } = -560f;
    public float BlastRadius { get; init; } = 180f;
    public float DefuseRange { get; init; } = 130f;
    /// <summary>Minimum airtime before an impact counts (avoids exploding on the frame it is hit).</summary>
    public float ImpactGrace { get; init; } = 0.08f;
    public static BombCatTuning Default { get; } = new();
}

/// <summary>The Chat-Bombe: patrols, lights its fuse near the player, can be batted or defused (spec 002).</summary>
public sealed class BombCat
{
    public static readonly Vector2 BodySize = new(64f, 56f);

    public BombCat(Vector2 spawn, float patrolMinX, float patrolMaxX, BombCatTuning? tuning = null)
    {
        if (patrolMaxX < patrolMinX) throw new ArgumentException("patrolMaxX must be >= patrolMinX");
        Spawn = spawn;
        Position = spawn;
        PatrolMinX = patrolMinX;
        PatrolMaxX = patrolMaxX;
        Tuning = tuning ?? BombCatTuning.Default;
    }

    public BombCatTuning Tuning { get; }
    public Vector2 Spawn { get; }
    public float PatrolMinX { get; }
    public float PatrolMaxX { get; }
    public Vector2 Position { get; private set; }
    public BombCatState State { get; private set; } = BombCatState.Patrolling;
    public int Direction { get; private set; } = 1;
    public float FuseRemaining { get; private set; }
    public float BattedTime { get; private set; }
    /// <summary>Initial launch velocity when batted; the host applies gravity afterwards.</summary>
    public Vector2 LaunchVelocity { get; private set; }

    public bool IsDangerousOnContact => State is BombCatState.Patrolling or BombCatState.FuseLit;
    public bool IsArmed => State is BombCatState.Patrolling or BombCatState.FuseLit or BombCatState.Batted;
    public float FuseRatio => State is BombCatState.FuseLit or BombCatState.Batted && Tuning.FuseDuration > 0
        ? Math.Clamp(FuseRemaining / Tuning.FuseDuration, 0f, 1f) : 1f;

    public Aabb Bounds => Aabb.FromFeet(Position, BodySize);

    /// <summary>Whole seconds left on a lit or flying fuse, rounded up (3, 2, 1); 0 otherwise (PT-02).</summary>
    public int FuseSecondsLeft => State is BombCatState.FuseLit or BombCatState.Batted
        ? (int)MathF.Ceiling(MathF.Max(0f, FuseRemaining)) : 0;

    /// <summary>Horizontal speed the host should apply while walking (0 when not walking).</summary>
    public float DesiredVelocityX => State switch
    {
        BombCatState.Patrolling => Direction * Tuning.PatrolSpeed,
        BombCatState.FuseLit => Direction * Tuning.ChaseSpeed,
        _ => 0f,
    };

    public void SyncPosition(Vector2 position) => Position = position;

    public BombCatEvent Update(float dt, Vector2 playerFeet, bool playerAlive)
    {
        switch (State)
        {
            case BombCatState.Patrolling:
                if (Position.X <= PatrolMinX) Direction = 1;
                else if (Position.X >= PatrolMaxX) Direction = -1;
                if (playerAlive && Vector2.Distance(playerFeet, Position) <= Tuning.TriggerRadius)
                    return LightFuse();
                return BombCatEvent.None;

            case BombCatState.FuseLit:
                float dx = playerFeet.X - Position.X;
                if (MathF.Abs(dx) > 8f) Direction = MathF.Sign(dx);
                if (Position.X <= PatrolMinX && Direction < 0) Direction = 0;
                if (Position.X >= PatrolMaxX && Direction > 0) Direction = 0;
                return TickFuse(dt);

            case BombCatState.Batted:
                BattedTime += dt;
                return TickFuse(dt);

            default:
                return BombCatEvent.None;
        }
    }

    /// <summary>
    /// The player touched the cat (PT-01): touching never explodes it, it only lights the fuse of a patrolling cat.
    /// </summary>
    public BombCatEvent NotifyPlayerContact() =>
        State == BombCatState.Patrolling ? LightFuse() : BombCatEvent.None;

    /// <summary>Called when hit by the bat. Returns true if the cat got launched.</summary>
    public bool TryBat(int direction)
    {
        if (State is not (BombCatState.Patrolling or BombCatState.FuseLit)) return false;
        if (State == BombCatState.Patrolling) FuseRemaining = Tuning.BattedFuse;
        State = BombCatState.Batted;
        Direction = direction >= 0 ? 1 : -1;
        BattedTime = 0f;
        LaunchVelocity = new Vector2(Direction * Tuning.BatSpeedX, Tuning.BatSpeedY);
        return true;
    }

    /// <summary>Host reports a collision while flying. Returns true if it exploded.</summary>
    public bool NotifyImpact()
    {
        if (State != BombCatState.Batted || BattedTime < Tuning.ImpactGrace) return false;
        return Explode();
    }

    public bool CanBeDefusedFrom(Vector2 playerFeet) =>
        State is BombCatState.Patrolling or BombCatState.FuseLit &&
        Vector2.Distance(playerFeet, Position) <= Tuning.DefuseRange;

    public bool Defuse()
    {
        if (State is not (BombCatState.Patrolling or BombCatState.FuseLit)) return false;
        State = BombCatState.Defused;
        Direction = 0;
        return true;
    }

    public bool Explode()
    {
        if (State is BombCatState.Exploded or BombCatState.Defused or BombCatState.Hexed) return false;
        State = BombCatState.Exploded;
        FuseRemaining = 0f;
        return true;
    }

    /// <summary>MG-10: turned into a harmless prop, for good.</summary>
    public bool Hex()
    {
        if (!IsArmed) return false;
        State = BombCatState.Hexed;
        FuseRemaining = 0f;
        return true;
    }

    /// <summary>On player death, lit or flying cats go back to patrolling at their spawn (CB-15).</summary>
    public bool ResetIfArmed()
    {
        if (State is not (BombCatState.FuseLit or BombCatState.Batted)) return false;
        State = BombCatState.Patrolling;
        Position = Spawn;
        FuseRemaining = 0f;
        BattedTime = 0f;
        Direction = 1;
        return true;
    }

    private BombCatEvent LightFuse()
    {
        State = BombCatState.FuseLit;
        FuseRemaining = Tuning.FuseDuration;
        return BombCatEvent.FuseLit;
    }

    private BombCatEvent TickFuse(float dt)
    {
        FuseRemaining -= dt;
        if (FuseRemaining <= 0f && Explode()) return BombCatEvent.Exploded;
        return BombCatEvent.None;
    }
}
