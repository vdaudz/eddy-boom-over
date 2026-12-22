using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Enemies;

public enum BuffCatState { Patrolling, Flexing, Charging, Recovering, Dazed, Defeated }

public enum BuffCatEvent { None, FlexStarted, ChargeStarted, BatClanged, Stomped, Defeated }

public sealed record BuffCatTuning
{
    // Slowed down after the level 2 playtest (spec 015, PT-03).
    public float PatrolSpeed { get; init; } = 70f;
    public float ChargeSpeed { get; init; } = 270f;
    public float DetectRadius { get; init; } = 380f;
    public float DetectHeight { get; init; } = 140f;
    public float FlexDuration { get; init; } = 0.85f;
    public float MaxChargeDuration { get; init; } = 1.4f;
    public float RecoverDuration { get; init; } = 1.0f;
    public float DazedDuration { get; init; } = 1.4f;
    public float BatRecoilDuration { get; init; } = 0.55f;
    public float StompBounceVelocity { get; init; } = 920f;
    public float ShoveSpeedX { get; init; } = 460f;
    public float ShoveSpeedY { get; init; } = -300f;
    public float ShoveCooldown { get; init; } = 0.35f;
    public static BuffCatTuning Default { get; } = new();
}

/// <summary>
/// Chat-Baraqué (spec 013): muscular feline obstacle with gleaming six-pack abs.
/// Deflects the bat, shoves laterally, gets dazed when stomped, and is defeated by explosions.
/// </summary>
public sealed class BuffCat
{
    public static readonly Vector2 BodySize = new(94f, 130f);

    private float _shoveCooldown;
    private float _recoverLimit;

    public BuffCat(Vector2 spawn, float patrolMinX, float patrolMaxX, BuffCatTuning? tuning = null)
    {
        if (patrolMaxX < patrolMinX) throw new ArgumentException("patrolMaxX must be >= patrolMinX");
        Spawn = spawn;
        Position = spawn;
        PatrolMinX = patrolMinX;
        PatrolMaxX = patrolMaxX;
        Tuning = tuning ?? BuffCatTuning.Default;
        _recoverLimit = Tuning.RecoverDuration;
    }

    public BuffCatTuning Tuning { get; }
    public Vector2 Spawn { get; }
    public float PatrolMinX { get; }
    public float PatrolMaxX { get; }
    public Vector2 Position { get; private set; }
    public BuffCatState State { get; private set; } = BuffCatState.Patrolling;
    public int Direction { get; private set; } = 1;
    public float StateTime { get; private set; }

    public bool IsAlive => State != BuffCatState.Defeated;
    public bool IsLethal => State == BuffCatState.Charging;
    public bool IsBlocking => State is BuffCatState.Patrolling or BuffCatState.Flexing or BuffCatState.Recovering;
    public bool ShoveReady => _shoveCooldown <= 0f;

    public Aabb Bounds => Aabb.FromFeet(Position, BodySize);

    public Aabb HeadBounceZone => new(
        Position.X - BodySize.X * 0.52f,
        Position.Y - BodySize.Y - 12f,
        BodySize.X * 1.04f,
        44f);

    public float DesiredVelocityX => State switch
    {
        BuffCatState.Patrolling => Direction * Tuning.PatrolSpeed,
        BuffCatState.Charging => Direction * Tuning.ChargeSpeed,
        _ => 0f,
    };

    public void SyncPosition(Vector2 position) => Position = position;

    public BuffCatEvent Update(float dt, Vector2 playerFeet, bool playerAlive)
    {
        if (_shoveCooldown > 0f) _shoveCooldown = MathF.Max(0f, _shoveCooldown - dt);
        if (State == BuffCatState.Defeated) return BuffCatEvent.None;

        StateTime += dt;
        switch (State)
        {
            case BuffCatState.Patrolling:
                if (Position.X <= PatrolMinX) Direction = 1;
                else if (Position.X >= PatrolMaxX) Direction = -1;
                if (playerAlive &&
                    MathF.Abs(playerFeet.X - Position.X) <= Tuning.DetectRadius &&
                    MathF.Abs(playerFeet.Y - Position.Y) <= Tuning.DetectHeight)
                {
                    Face(playerFeet.X);
                    State = BuffCatState.Flexing;
                    StateTime = 0f;
                    return BuffCatEvent.FlexStarted;
                }
                return BuffCatEvent.None;

            case BuffCatState.Flexing:
                Face(playerFeet.X);
                if (StateTime >= Tuning.FlexDuration)
                {
                    State = BuffCatState.Charging;
                    StateTime = 0f;
                    return BuffCatEvent.ChargeStarted;
                }
                return BuffCatEvent.None;

            case BuffCatState.Charging:
                bool hitBound = (Direction < 0 && Position.X <= PatrolMinX) ||
                                (Direction > 0 && Position.X >= PatrolMaxX);
                if (hitBound || StateTime >= Tuning.MaxChargeDuration)
                {
                    State = BuffCatState.Recovering;
                    StateTime = 0f;
                    _recoverLimit = Tuning.RecoverDuration;
                }
                return BuffCatEvent.None;

            case BuffCatState.Recovering:
                if (StateTime >= _recoverLimit)
                {
                    State = BuffCatState.Patrolling;
                    StateTime = 0f;
                }
                return BuffCatEvent.None;

            case BuffCatState.Dazed:
                if (StateTime >= Tuning.DazedDuration)
                {
                    State = BuffCatState.Patrolling;
                    StateTime = 0f;
                }
                return BuffCatEvent.None;

            default:
                return BuffCatEvent.None;
        }
    }

    public BuffCatEvent OnBatHit(int swingDir)
    {
        if (State == BuffCatState.Defeated) return BuffCatEvent.None;
        Direction = swingDir >= 0 ? -1 : 1;
        State = BuffCatState.Recovering;
        StateTime = 0f;
        _recoverLimit = Tuning.BatRecoilDuration;
        return BuffCatEvent.BatClanged;
    }

    public BuffCatEvent OnStomped()
    {
        if (State == BuffCatState.Defeated) return BuffCatEvent.None;
        State = BuffCatState.Dazed;
        StateTime = 0f;
        return BuffCatEvent.Stomped;
    }

    public bool ConsumeShove()
    {
        if (!IsBlocking || !ShoveReady) return false;
        _shoveCooldown = Tuning.ShoveCooldown;
        return true;
    }

    public bool DefeatByBlast()
    {
        if (State == BuffCatState.Defeated) return false;
        State = BuffCatState.Defeated;
        StateTime = 0f;
        return true;
    }

    public bool ResetToSpawn()
    {
        if (State == BuffCatState.Defeated) return false;
        State = BuffCatState.Patrolling;
        Position = Spawn;
        Direction = 1;
        StateTime = 0f;
        _shoveCooldown = 0f;
        _recoverLimit = Tuning.RecoverDuration;
        return true;
    }

    private void Face(float targetX)
    {
        if (MathF.Abs(targetX - Position.X) > 6f) Direction = targetX >= Position.X ? 1 : -1;
    }
}
