using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Combat;

/// <summary>An explosion at a point (spec 002, CB-13).</summary>
public readonly record struct Blast(Vector2 Center, float Radius)
{
    public bool Hits(Aabb box) => box.DistanceTo(Center) <= Radius;
}
