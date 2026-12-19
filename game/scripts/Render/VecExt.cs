using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Render;

public static class VecExt
{
    public static Vector2 ToGodot(this NVec v) => new(v.X, v.Y);
    public static NVec ToNumerics(this Vector2 v) => new(v.X, v.Y);
    public static Rect2 ToRect2(this Core.Geometry.Aabb b) => new(b.X, b.Y, b.Width, b.Height);
}
