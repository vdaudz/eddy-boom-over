using System.Numerics;

namespace EddyBoomOver.Core.Level;

/// <summary>Generates golden kitten trails that "draw" jump trajectories (VS-09).</summary>
public static class TrailBuilder
{
    public static IEnumerable<Vector2> Line(Vector2 from, Vector2 to, int count)
    {
        if (count <= 0) yield break;
        if (count == 1)
        {
            yield return from;
            yield break;
        }

        for (int i = 0; i < count; i++) yield return Vector2.Lerp(from, to, i / (float)(count - 1));
    }

    /// <summary>Parabolic arc from <paramref name="from"/> to <paramref name="to"/> peaking <paramref name="height"/> above the higher end.</summary>
    public static IEnumerable<Vector2> Arc(Vector2 from, Vector2 to, float height, int count)
    {
        foreach (var (p, i) in Line(from, to, count).Select((p, i) => (p, i)))
        {
            float t = count == 1 ? 0f : i / (float)(count - 1);
            yield return p with { Y = p.Y - height * 4f * t * (1f - t) };
        }
    }
}
