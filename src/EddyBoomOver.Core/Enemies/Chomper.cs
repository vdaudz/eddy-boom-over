using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Enemies;

public enum ChomperState { Waiting, Snapping, Stunned, Destroyed }

/// <summary>Gueule-Plante: static ledge plant snapping on a cycle (CB-11, CB-12).</summary>
public sealed class Chomper
{
    public const float WaitDuration = 1.3f;
    public const float SnapDuration = 0.45f;
    public const float StunDuration = 2.5f;
    public const float TelegraphDuration = 0.45f;
    public static readonly Vector2 BiteSize = new(130f, 120f);
    public static readonly Vector2 BodySize = new(70f, 110f);

    private float _timer;

    public Chomper(Vector2 feet, int facing, float phaseOffset = 0f)
    {
        Position = feet;
        Facing = facing >= 0 ? 1 : -1;
        _timer = Math.Clamp(phaseOffset, 0f, WaitDuration);
    }

    public Vector2 Position { get; }
    public int Facing { get; }
    public ChomperState State { get; private set; } = ChomperState.Waiting;
    public bool IsLethal => State == ChomperState.Snapping;

    /// <summary>0 = closed, 1 = wide open. Opens during the telegraph before a snap.</summary>
    public float JawOpenness => State switch
    {
        ChomperState.Waiting when _timer >= WaitDuration - TelegraphDuration =>
            0.35f + 0.65f * Math.Clamp((_timer - (WaitDuration - TelegraphDuration)) / TelegraphDuration, 0f, 1f),
        ChomperState.Waiting => 0.35f,
        ChomperState.Snapping => _timer < 0.08f ? 1f - _timer / 0.08f : 0f,
        _ => 0.1f,
    };

    public float StateTime => _timer;

    public Aabb BiteZone => Aabb.FromCenter(Position + new Vector2(Facing * 50f, -60f), BiteSize);
    public Aabb Bounds => Aabb.FromFeet(Position, BodySize);

    public void Update(float dt)
    {
        _timer += dt;
        switch (State)
        {
            case ChomperState.Waiting when _timer >= WaitDuration:
                State = ChomperState.Snapping;
                _timer = 0f;
                break;
            case ChomperState.Snapping when _timer >= SnapDuration:
            case ChomperState.Stunned when _timer >= StunDuration:
                State = ChomperState.Waiting;
                _timer = 0f;
                break;
        }
    }

    public bool Stun()
    {
        if (State is ChomperState.Destroyed) return false;
        State = ChomperState.Stunned;
        _timer = 0f;
        return true;
    }

    public bool Destroy()
    {
        if (State is ChomperState.Destroyed) return false;
        State = ChomperState.Destroyed;
        return true;
    }
}
