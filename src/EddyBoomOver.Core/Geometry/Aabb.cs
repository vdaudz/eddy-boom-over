using System.Numerics;

namespace EddyBoomOver.Core.Geometry;

/// <summary>Axis-aligned box in world pixels. Y grows downward (Godot convention).</summary>
public readonly record struct Aabb(float X, float Y, float Width, float Height)
{
    public float Left => X;
    public float Right => X + Width;
    public float Top => Y;
    public float Bottom => Y + Height;
    public Vector2 Center => new(X + Width / 2f, Y + Height / 2f);
    public Vector2 Size => new(Width, Height);

    public static Aabb FromCenter(Vector2 center, Vector2 size) =>
        new(center.X - size.X / 2f, center.Y - size.Y / 2f, size.X, size.Y);

    /// <summary>Box standing on <paramref name="feet"/> (bottom-center anchor).</summary>
    public static Aabb FromFeet(Vector2 feet, Vector2 size) =>
        new(feet.X - size.X / 2f, feet.Y - size.Y, size.X, size.Y);

    public bool Overlaps(Aabb other) =>
        Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

    public bool Contains(Vector2 p) => p.X >= Left && p.X <= Right && p.Y >= Top && p.Y <= Bottom;

    public bool ContainsX(float x) => x >= Left && x <= Right;

    /// <summary>Euclidean distance from the box to a point (0 when inside).</summary>
    public float DistanceTo(Vector2 p)
    {
        float dx = MathF.Max(MathF.Max(Left - p.X, 0f), p.X - Right);
        float dy = MathF.Max(MathF.Max(Top - p.Y, 0f), p.Y - Bottom);
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    public Aabb Inflate(float amount) => new(X - amount, Y - amount, Width + 2 * amount, Height + 2 * amount);
}
