using System.Numerics;

namespace EddyBoomOver.Core.Combat;

public static class Ballistics
{
    /// <summary>Launch velocity going from <paramref name="from"/> to <paramref name="to"/> in <paramref name="time"/> seconds under gravity.</summary>
    public static Vector2 Solve(Vector2 from, Vector2 to, float time, float gravity) =>
        new((to.X - from.X) / time, (to.Y - from.Y) / time - 0.5f * gravity * time);
}
