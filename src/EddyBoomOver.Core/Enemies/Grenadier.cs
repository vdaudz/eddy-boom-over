using System.Numerics;
using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Enemies;

public enum GrenadierState { Idle, Aiming, Stunned, Destroyed, Hexed }

public enum GrenadierEvent { None, Aim, Throw }

/// <summary>Beach monster throwing grenades at the player (spec 013).</summary>
public sealed class Grenadier
{
    public const float RangeX = 900f;
    public const float RangeY = 520f;
    public const float AimDuration = 0.7f;
    public const float RestDuration = 1.1f;
    public const float StunDuration = 2.5f;
    public static readonly Vector2 BodySize = new(84f, 104f);

    private float _timer = 0.4f;

    public Grenadier(Vector2 feet) => Feet = feet;

    public Vector2 Feet { get; }
    public int Facing { get; private set; } = -1;
    public GrenadierState State { get; private set; } = GrenadierState.Idle;
    public bool IsActive => State is not (GrenadierState.Destroyed or GrenadierState.Hexed);
    public float AimProgress => State == GrenadierState.Aiming ? 1f - Math.Clamp(_timer / AimDuration, 0f, 1f) : 0f;
    public Aabb Bounds => Aabb.FromFeet(Feet, BodySize);
    /// <summary>Where the grenade leaves the paw.</summary>
    public Vector2 Hand => Feet + new Vector2(Facing * 26f, -112f);

    /// <param name="grenadeReady">False while its previous grenade is still live (GR-08).</param>
    public GrenadierEvent Update(float dt, Vector2 playerFeet, bool playerAlive, bool grenadeReady)
    {
        if (!IsActive) return GrenadierEvent.None;
        _timer = MathF.Max(0f, _timer - dt);
        switch (State)
        {
            case GrenadierState.Stunned:
                if (_timer <= 0f) State = GrenadierState.Idle;
                return GrenadierEvent.None;

            case GrenadierState.Aiming:
                Face(playerFeet);
                if (_timer > 0f) return GrenadierEvent.None;
                State = GrenadierState.Idle;
                _timer = RestDuration;
                return playerAlive ? GrenadierEvent.Throw : GrenadierEvent.None;

            default:
                var d = playerFeet - Feet;
                bool inRange = playerAlive && MathF.Abs(d.X) <= RangeX && MathF.Abs(d.Y) <= RangeY;
                if (!inRange) return GrenadierEvent.None;
                Face(playerFeet);
                if (_timer > 0f || !grenadeReady) return GrenadierEvent.None;
                State = GrenadierState.Aiming;
                _timer = AimDuration;
                return GrenadierEvent.Aim;
        }
    }

    /// <summary>GR-02: lob landing at the player's feet.</summary>
    public Vector2 LaunchVelocity(Vector2 playerFeet)
    {
        var to = playerFeet + new Vector2(0f, -Grenade.Size.Y / 2f);
        return Ballistics.Solve(Hand, to, Math.Clamp(Vector2.Distance(Hand, to) / 700f, 0.6f, 1.2f), Grenade.Gravity);
    }

    public bool Stun()
    {
        if (!IsActive) return false;
        State = GrenadierState.Stunned;
        _timer = StunDuration;
        return true;
    }

    public bool Destroy() => End(GrenadierState.Destroyed);

    /// <summary>MG-10: turned into a harmless prop.</summary>
    public bool Hex() => End(GrenadierState.Hexed);

    public void ResetAfterRespawn()
    {
        if (!IsActive) return;
        State = GrenadierState.Idle;
        _timer = RestDuration;
    }

    private bool End(GrenadierState state)
    {
        if (!IsActive) return false;
        State = state;
        return true;
    }

    private void Face(Vector2 p)
    {
        if (MathF.Abs(p.X - Feet.X) > 4f) Facing = p.X < Feet.X ? -1 : 1;
    }
}
