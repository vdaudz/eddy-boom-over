using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Combat;

/// <summary>Spiked-bat swing timing and hitbox (spec 002, CB-01..03).</summary>
public sealed class SwingAction
{
    public const float Duration = 0.28f;
    public const float ActiveStart = 0.04f;
    public const float ActiveEnd = 0.20f;
    public const float Cooldown = 0.10f;
    public static readonly Vector2 HitboxSize = new(130f, 110f);
    /// <summary>Hitbox center offset from the player's feet, for Facing = +1.</summary>
    public static readonly Vector2 HitboxOffset = new(70f, -55f);

    private readonly HashSet<int> _hitThisSwing = new();
    private float _elapsed = -1f;
    private float _cooldown;

    public bool IsSwinging => _elapsed >= 0f;
    public bool IsHitboxActive => IsSwinging && _elapsed >= ActiveStart && _elapsed <= ActiveEnd;
    public float Progress => IsSwinging ? Math.Clamp(_elapsed / Duration, 0f, 1f) : 0f;

    public bool TryStart()
    {
        if (IsSwinging || _cooldown > 0f) return false;
        _elapsed = 0f;
        _hitThisSwing.Clear();
        return true;
    }

    public void Update(float dt)
    {
        if (IsSwinging)
        {
            _elapsed += dt;
            if (_elapsed >= Duration)
            {
                _elapsed = -1f;
                _cooldown = Cooldown;
            }
        }
        else if (_cooldown > 0f)
        {
            _cooldown = MathF.Max(0f, _cooldown - dt);
        }
    }

    public void Cancel()
    {
        _elapsed = -1f;
        _cooldown = 0f;
    }

    /// <summary>Returns true the first time <paramref name="targetId"/> is hit during this swing.</summary>
    public bool RegisterHit(int targetId) => IsHitboxActive && _hitThisSwing.Add(targetId);

    public static Aabb Hitbox(Vector2 feet, int facing) =>
        Aabb.FromCenter(feet + new Vector2(HitboxOffset.X * (facing >= 0 ? 1 : -1), HitboxOffset.Y), HitboxSize);
}
