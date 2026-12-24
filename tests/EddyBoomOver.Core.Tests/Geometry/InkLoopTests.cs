using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tests.Geometry;

public class InkLoopTests
{
    [Fact]
    public void CP12_Ink_outline_is_one_even_ring_centered_on_the_shape()
    {
        var circle = Enumerable.Range(0, 40).Select(i => 50f * new Vector2(MathF.Cos(MathF.Tau * i / 40), MathF.Sin(MathF.Tau * i / 40))).ToArray();
        var pos = new Vector2[InkLoop.VertexCount(40)];
        InkLoop.Build(circle, 4f, pos);
        for (int i = 0; i < 40; i++)
        {
            float a = pos[i * InkLoop.Columns + 1].Length(), b = pos[i * InkLoop.Columns + 2].Length();
            Assert.Equal(4f, MathF.Abs(a - b), 0.05f);
            Assert.Equal(50f, (a + b) * 0.5f, 0.05f);
        }
    }

    [Fact]
    public void CP12_Sharp_corners_stay_bounded_and_duplicates_are_safe()
    {
        Vector2[] spike = [new(0f, 0f), new(0f, 0f), new(100f, 1f), new(0f, 2f)];
        var pos = new Vector2[InkLoop.VertexCount(spike.Length)];
        InkLoop.Build(spike, 3f, pos);
        for (int i = 0; i < pos.Length; i++)
        {
            Assert.True(float.IsFinite(pos[i].X) && float.IsFinite(pos[i].Y));
            Assert.True(Vector2.Distance(pos[i], spike[i / InkLoop.Columns]) < 3f * 2.5f);
        }

        Assert.All(InkLoop.Indices(4), i => Assert.InRange(i, 0, pos.Length - 1));
        Assert.Equal(4 * (InkLoop.Columns - 1) * 6, InkLoop.Indices(4).Length); // closed
    }
}
