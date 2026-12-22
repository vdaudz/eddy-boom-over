using System.Numerics;
using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Enemies;

public enum BossState { Dormant, Active, Vulnerable, Hurt, Defeated }

public enum BossLaserPhase { Idle, Telegraph, Firing }

public readonly record struct BossTickResult(
    bool WokeUp,
    bool SpawnBombCat,
    bool LaserStarted,
    bool CountdownExpired);

public readonly record struct BossArenaDef(
    Vector2 BossFeet,
    Vector2 DefuseButtonFeet,
    float ArenaTriggerX,
    float ExitBarrierX,
    float MinionSpawnX,
    float MinionPatrolMinX,
    float MinionPatrolMaxX);

/// <summary>
/// Chat-Bombe Suprême (spec 014): final boss of level 2-1.
/// Fires crossed shoulder lasers, spawns mini BombCats, gets stunned by a blast,
/// and loses 1 HP each time the player slams the green DEFUSE! button.
/// </summary>
public sealed class SupremeBossCat
{
    public const int MaxHp = 3;
    public const float CountdownDuration = 60f;
    public const float VulnerableDuration = 5.5f;
    public const float HurtDuration = 1.2f;
    public const float DefuseTimeBonus = 10f;
    public const int MaxMinions = 2;

    public const float LaserIdleDuration = 2.8f;
    public const float LaserTelegraphDuration = 1.0f;
    public const float LaserFiringDuration = 1.6f;

    public static readonly Vector2 BodySize = new(320f, 300f);
    public static readonly Vector2 ButtonSize = new(140f, 44f);

    private float _spawnTimer;
    private readonly LaserBeam[] _lasers = new LaserBeam[2];

    public SupremeBossCat(BossArenaDef arena)
    {
        Arena = arena;
        Hp = MaxHp;
        CountdownRemaining = CountdownDuration;
    }

    public BossArenaDef Arena { get; }
    public BossState State { get; private set; } = BossState.Dormant;
    public int Hp { get; private set; }
    public int MaxHealth => MaxHp;
    public float CountdownRemaining { get; private set; }
    public float StateTime { get; private set; }
    public BossLaserPhase LaserPhase { get; private set; } = BossLaserPhase.Idle;
    public float LaserPhaseTime { get; private set; }
    public float LaserSweepAngle { get; private set; }

    public bool IsExitLocked => State != BossState.Defeated;
    public bool ShowHudBar => State is BossState.Active or BossState.Vulnerable or BossState.Hurt;
    public bool IsButtonArmed => State == BossState.Vulnerable;
    public Aabb Bounds => Aabb.FromFeet(Arena.BossFeet, BodySize);
    public Aabb DefuseButtonBounds => Aabb.FromFeet(Arena.DefuseButtonFeet, ButtonSize);

    /// <summary>The two crossed shoulder laser beams (non-empty only in Active Telegraph/Firing).</summary>
    public ReadOnlySpan<LaserBeam> ActiveLasers
    {
        get
        {
            if (State != BossState.Active || LaserPhase == BossLaserPhase.Idle)
                return ReadOnlySpan<LaserBeam>.Empty;

            Vector2 leftOrigin = Arena.BossFeet + new Vector2(-130f, -185f);
            Vector2 rightOrigin = Arena.BossFeet + new Vector2(115f, -210f);
            float reach = 1480f;
            // Crossed sweep covering the arena to the left of the boss.
            float upperAngle = MathF.PI - 0.16f + LaserSweepAngle * 0.22f;
            float lowerAngle = MathF.PI + 0.10f - LaserSweepAngle * 0.24f;
            _lasers[0] = new LaserBeam(leftOrigin, leftOrigin + new Vector2(MathF.Cos(lowerAngle), MathF.Sin(lowerAngle)) * reach, 10f);
            _lasers[1] = new LaserBeam(rightOrigin, rightOrigin + new Vector2(MathF.Cos(upperAngle), MathF.Sin(upperAngle)) * reach, 10f);
            return _lasers;
        }
    }

    public BossTickResult Update(float dt, Vector2 playerFeet, bool playerAlive, int activeMinions)
    {
        bool woke = false;
        bool spawn = false;
        bool laserStarted = false;
        bool expired = false;

        if (State == BossState.Dormant)
        {
            if (playerAlive && playerFeet.X >= Arena.ArenaTriggerX)
            {
                State = BossState.Active;
                StateTime = 0f;
                CountdownRemaining = CountdownDuration;
                LaserPhase = BossLaserPhase.Idle;
                LaserPhaseTime = 0f;
                _spawnTimer = 1.6f;
                woke = true;
            }
            return new BossTickResult(woke, false, false, false);
        }

        if (State == BossState.Defeated) return default;

        StateTime += dt;
        CountdownRemaining = MathF.Max(0f, CountdownRemaining - dt);
        if (CountdownRemaining <= 0f)
        {
            expired = true;
            return new BossTickResult(false, false, false, true);
        }

        switch (State)
        {
            case BossState.Active:
                // Periodic mini BombCat spawning, faster as HP drops.
                float interval = Hp switch { >= 3 => 3.6f, 2 => 3.0f, _ => 2.4f };
                _spawnTimer += dt;
                if (_spawnTimer >= interval)
                {
                    if (activeMinions < MaxMinions)
                    {
                        spawn = true;
                        _spawnTimer = 0f;
                    }
                    else
                    {
                        _spawnTimer = interval;
                    }
                }

                // Crossed laser cycle: Idle -> Telegraph -> Firing -> Idle.
                LaserPhaseTime += dt;
                switch (LaserPhase)
                {
                    case BossLaserPhase.Idle when LaserPhaseTime >= LaserIdleDuration:
                        LaserPhase = BossLaserPhase.Telegraph;
                        LaserPhaseTime = 0f;
                        LaserSweepAngle = -0.6f;
                        break;
                    case BossLaserPhase.Telegraph when LaserPhaseTime >= LaserTelegraphDuration:
                        LaserPhase = BossLaserPhase.Firing;
                        LaserPhaseTime = 0f;
                        laserStarted = true;
                        break;
                    case BossLaserPhase.Firing:
                        LaserSweepAngle = MathF.Sin(LaserPhaseTime * 2.4f);
                        if (LaserPhaseTime >= LaserFiringDuration)
                        {
                            LaserPhase = BossLaserPhase.Idle;
                            LaserPhaseTime = 0f;
                            LaserSweepAngle = 0f;
                        }
                        break;
                }
                break;

            case BossState.Vulnerable:
                LaserPhase = BossLaserPhase.Idle;
                LaserPhaseTime = 0f;
                if (StateTime >= VulnerableDuration)
                {
                    State = BossState.Active;
                    StateTime = 0f;
                }
                break;

            case BossState.Hurt:
                LaserPhase = BossLaserPhase.Idle;
                LaserPhaseTime = 0f;
                if (StateTime >= HurtDuration)
                {
                    State = BossState.Active;
                    StateTime = 0f;
                }
                break;
        }

        return new BossTickResult(woke, spawn, laserStarted, expired);
    }

    public bool OnBombHit()
    {
        if (State is not (BossState.Active or BossState.Vulnerable)) return false;
        State = BossState.Vulnerable;
        StateTime = 0f;
        LaserPhase = BossLaserPhase.Idle;
        LaserPhaseTime = 0f;
        return true;
    }

    public bool PressDefuseButton()
    {
        if (State != BossState.Vulnerable) return false;
        Hp = Math.Max(0, Hp - 1);
        CountdownRemaining = MathF.Min(CountdownDuration, CountdownRemaining + DefuseTimeBonus);
        StateTime = 0f;
        LaserPhase = BossLaserPhase.Idle;
        LaserPhaseTime = 0f;
        State = Hp <= 0 ? BossState.Defeated : BossState.Hurt;
        return true;
    }

    public void Reset()
    {
        State = BossState.Dormant;
        Hp = MaxHp;
        CountdownRemaining = CountdownDuration;
        StateTime = 0f;
        LaserPhase = BossLaserPhase.Idle;
        LaserPhaseTime = 0f;
        LaserSweepAngle = 0f;
        _spawnTimer = 0f;
    }
}
