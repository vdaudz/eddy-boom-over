using System.Numerics;
using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Enemies;

public enum GrenadeState { Inactive, Live, Batted, Exploded }

/// <summary>Grenade thrown by a grenadier: can be batted back once (spec 017). The host moves and bounces it.</summary>
public sealed class Grenade
{
    public const float Gravity = 1800f;
    public const float FuseDuration = 2.4f;
    public const float BattedFuse = 1.6f;
    public const float BlastRadius = 150f;
    public const float ImpactGrace = 0.05f;
    public const float AssistRange = 1100f;
    public static readonly Vector2 Size = new(34f, 34f);
    private static readonly Vector2 PlainReturn = new(950f, -480f);

    private float _battedTime;

    public GrenadeState State { get; private set; } = GrenadeState.Inactive;
    public Vector2 Position { get; private set; }
    /// <summary>Velocity to apply after <see cref="Throw"/> or <see cref="TryBat"/>.</summary>
    public Vector2 Velocity { get; private set; }
    public float FuseRemaining { get; private set; }
    public bool IsLive => State is GrenadeState.Live or GrenadeState.Batted;
    /// <summary>0 = just thrown, 1 = about to explode.</summary>
    public float Urgency => IsLive ? 1f - Math.Clamp(FuseRemaining / FuseDuration, 0f, 1f) : 0f;
    public Aabb Bounds => Aabb.FromCenter(Position, Size);

    public void Throw(Vector2 from, Vector2 velocity)
    {
        State = GrenadeState.Live;
        Position = from;
        Velocity = velocity;
        FuseRemaining = FuseDuration;
    }

    public void SyncPosition(Vector2 position) => Position = position;

    /// <summary>GR-04/05: sent back in the swing direction, onto <paramref name="target"/> when it is ahead and close enough.</summary>
    public bool TryBat(int direction, Vector2? target)
    {
        if (State != GrenadeState.Live) return false;
        int dir = direction >= 0 ? 1 : -1;
        State = GrenadeState.Batted;
        FuseRemaining = BattedFuse;
        _battedTime = 0f;
        Velocity = target is { } t && (t.X - Position.X) * dir > 0f && Vector2.Distance(t, Position) <= AssistRange
            ? Ballistics.Solve(Position, t, Math.Clamp(Vector2.Distance(t, Position) / 1100f, 0.3f, 1f), Gravity)
            : PlainReturn with { X = PlainReturn.X * dir };
        return true;
    }

    /// <summary>Returns true on the frame it explodes.</summary>
    public bool Update(float dt)
    {
        if (!IsLive) return false;
        _battedTime += dt;
        FuseRemaining -= dt;
        return FuseRemaining <= 0f && Explode();
    }

    /// <summary>GR-06: only a batted grenade explodes on impact.</summary>
    public bool NotifyImpact() => State == GrenadeState.Batted && _battedTime >= ImpactGrace && Explode();

    public bool Explode()
    {
        if (!IsLive) return false;
        State = GrenadeState.Exploded;
        return true;
    }

    public void Clear() => State = GrenadeState.Inactive;
}
