using System.Numerics;
using EddyBoomOver.Core.Animation;

namespace EddyBoomOver.Core.Tests.Animation;

public class EddyArmTests
{
    private const float Dt = 1f / 60f;
    private static readonly EddyAnimInput Idle = new() { OnFloor = true };

    private static IEnumerable<EddyAnimInput> Script()
    {
        for (int i = 0; i < 60; i++) yield return Idle;
        for (int i = 0; i < 90; i++) yield return Idle with { Velocity = new(MathF.Min(540f, i * 60f), 0f) };
        for (int i = 0; i < 26; i++) yield return Idle with { Velocity = new(540f, 0f), SwingProgress = i / 26f };
        for (int i = 0; i < 48; i++) yield return new EddyAnimInput { Velocity = new(300f, -1050f + i * 46f), Flip = i is > 8 and < 32 ? 1f - (i - 8) / 24f : 0f };
        for (int i = 0; i < 40; i++) yield return Idle;
        for (int i = 0; i < 40; i++) yield return Idle with { DefuseTime = i * Dt };
        for (int i = 0; i < 26; i++) yield return Idle with { SwingProgress = i / 26f };
        for (int i = 0; i < 60; i++) yield return new EddyAnimInput { Climbing = true, Velocity = new(0f, -340f) };
        for (int i = 0; i < 40; i++) yield return Idle with { Cheering = true };
    }

    [Fact]
    public void CP18_Hands_stay_within_reach_of_the_shoulders()
    {
        var anim = new EddyAnimator();
        int i = 0;
        foreach (var input in Script())
        {
            var p = anim.Update(Dt, input);
            Assert.True(p.FrontHand.Length() < EddyArm.Reach + 1f, $"bat arm stretched at {i}: {p.FrontHand}");
            Assert.True(p.BackHand.Length() < EddyArm.Reach + 1f, $"free arm stretched at {i}: {p.BackHand}");
            i++;
        }
    }

    [Fact]
    public void CP18_Elbows_never_flip()
    {
        var anim = new EddyAnimator();
        EddyPose? last = null;
        int i = 0;
        foreach (var input in Script())
        {
            var p = anim.Update(Dt, input);
            if (last is { } l)
            {
                Follows(l.FrontHand, p.FrontHand, "bat", i);
                Follows(l.BackHand, p.BackHand, "free", i);
            }

            last = p;
            i++;
        }

        // The elbow follows the hand: it never moves on its own.
        static void Follows(Vector2 from, Vector2 to, string arm, int frame)
        {
            float hand = Vector2.Distance(from, to), elbow = Vector2.Distance(EddyArm.Elbow(from), EddyArm.Elbow(to));
            Assert.True(elbow < 5f + 1.2f * hand, $"{arm} elbow flips at {frame}: {elbow} px for {hand} px of the hand");
        }
    }

    [Theory]
    [InlineData(0f, 24f, -1f)]   // hanging: the elbow points backwards
    [InlineData(-14f, 14f, -1f)] // swung back
    public void CP18_The_elbow_points_backwards(float x, float y, float side)
    {
        var hand = new Vector2(x, y);
        Assert.Equal(side, MathF.Sign(EddyArm.Elbow(hand).X - hand.X * 0.5f));
    }

    [Theory]
    [InlineData(20f, 0f)]   // reaching forward
    [InlineData(-20f, 0f)]  // across the chest
    public void CP18_The_elbow_drops_when_the_arm_is_level(float x, float y) =>
        Assert.True(EddyArm.Elbow(new(x, y)).Y > 5f);

    [Fact]
    public void CP18_The_bat_is_swung_with_both_hands()
    {
        for (float t = 0f; t <= 0.6f; t += 0.02f)
        {
            var p = EddyPoser.Evaluate(Idle with { SwingProgress = t }, 0f, 0f);
            var gap = EddyArm.FrontShoulder + p.FrontHand - (EddyArm.BackShoulder + p.BackHand);
            var bat = new Vector2(MathF.Cos(p.BatAngle), MathF.Sin(p.BatAngle));
            Assert.Equal(EddyArm.Grip, gap.Length(), 0.01f);
            Assert.True(Vector2.Dot(gap, bat) > EddyArm.Grip - 0.01f);
        }
    }
}
