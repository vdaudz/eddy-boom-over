using System.Numerics;

namespace EddyBoomOver.Core.Progress;

public enum LifeEvent { None, Respawned, GameOver }

/// <summary>Lives, checkpoints and instant respawn (spec 003).</summary>
public sealed class LifeSystem
{
    public const int DefaultMaxLives = 3;
    /// <summary>Tacocats can push lives above <see cref="MaxLives"/> up to this cap (PT-04).</summary>
    public const int MaxBonusLives = 9;
    public const float DeathDuration = 0.9f;
    public const float RespawnInvulnerability = 1.0f;

    private float _deathTimer;
    private float _invulnerable;

    public LifeSystem(Vector2 levelStart, int maxLives = DefaultMaxLives)
    {
        LevelStart = levelStart;
        RespawnPoint = levelStart;
        MaxLives = maxLives;
        Lives = maxLives;
    }

    public int MaxLives { get; }
    public int Lives { get; private set; }
    public Vector2 LevelStart { get; }
    public Vector2 RespawnPoint { get; private set; }
    public int CheckpointIndex { get; private set; } = -1;
    public bool IsDead { get; private set; }
    public DeathCause? LastCause { get; private set; }
    public int DeathCount { get; private set; }
    public bool IsInvulnerable => _invulnerable > 0f;
    public float DeathProgress => IsDead ? 1f - Math.Clamp(_deathTimer / DeathDuration, 0f, 1f) : 0f;

    public bool Kill(DeathCause cause)
    {
        if (IsDead) return false;
        if (IsInvulnerable && !cause.IgnoresInvulnerability()) return false;
        IsDead = true;
        Lives--;
        LastCause = cause;
        DeathCount++;
        _deathTimer = DeathDuration;
        _invulnerable = 0f;
        return true;
    }

    public LifeEvent Update(float dt)
    {
        if (!IsDead)
        {
            if (_invulnerable > 0f) _invulnerable = MathF.Max(0f, _invulnerable - dt);
            return LifeEvent.None;
        }

        _deathTimer -= dt;
        if (_deathTimer > 0f) return LifeEvent.None;

        IsDead = false;
        _invulnerable = RespawnInvulnerability;
        if (Lives > 0) return LifeEvent.Respawned;

        Lives = MaxLives;
        RespawnPoint = LevelStart;
        CheckpointIndex = -1;
        return LifeEvent.GameOver;
    }

    /// <summary>MG-12: one life back, never above the maximum.</summary>
    public bool TryHeal()
    {
        if (IsDead || Lives >= MaxLives) return false;
        Lives++;
        return true;
    }

    /// <summary>Extra life from a tacocat (PT-04): may exceed <see cref="MaxLives"/>, capped at <see cref="MaxBonusLives"/>.</summary>
    public bool GainLife()
    {
        if (IsDead || Lives >= MaxBonusLives) return false;
        Lives++;
        return true;
    }

    public bool ActivateCheckpoint(int index, Vector2 position)
    {
        if (index <= CheckpointIndex) return false;
        CheckpointIndex = index;
        RespawnPoint = position;
        return true;
    }
}
