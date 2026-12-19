using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Enemies;

public enum TntState { Idle, Primed, Exploded }

/// <summary>TNT crate: primed by the bat or by a nearby blast, then explodes (CB-10).</summary>
public sealed class TntCrate
{
    public const float HitFuse = 0.9f;
    public const float ChainFuse = 0.15f;
    public const float BlastRadius = 230f;
    public static readonly Vector2 Size = new(72f, 72f);

    public TntCrate(Vector2 feet) => Position = feet;

    public Vector2 Position { get; }
    public TntState State { get; private set; } = TntState.Idle;
    public float FuseRemaining { get; private set; }
    public Aabb Bounds => Aabb.FromFeet(Position, Size);

    public bool Hit() => Prime(HitFuse);
    public bool CatchBlast() => Prime(ChainFuse);

    /// <summary>Returns true on the frame the crate explodes.</summary>
    public bool Update(float dt)
    {
        if (State != TntState.Primed) return false;
        FuseRemaining -= dt;
        if (FuseRemaining > 0f) return false;
        State = TntState.Exploded;
        return true;
    }

    private bool Prime(float fuse)
    {
        switch (State)
        {
            case TntState.Idle:
                State = TntState.Primed;
                FuseRemaining = fuse;
                return true;
            case TntState.Primed when fuse < FuseRemaining:
                FuseRemaining = fuse;
                return true;
            default:
                return false;
        }
    }
}
