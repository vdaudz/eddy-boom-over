using System.Numerics;

namespace EddyBoomOver.Core.Animation;

/// <summary>
/// Build of Eddy's arms (spec 019, CP-18). Three-quarter view, facing right: the free arm hangs from the near side of the torso,
/// in front of the body; the bat arm comes out of the other side.
/// </summary>
public static class EddyArm
{
    /// <summary>Shoulder of the bat arm, from the feet at rest.</summary>
    public static readonly Vector2 FrontShoulder = new(11f, -60.5f);

    /// <summary>Shoulder of the free arm.</summary>
    public static readonly Vector2 BackShoulder = new(-10f, -60.5f);

    public const float Bone = 14.2f;
    public const float Reach = 2f * Bone;

    /// <summary>Distance between the two fists on the handle of the bat.</summary>
    public const float Grip = 8f;

    /// <summary>
    /// Elbow for a hand, both from the shoulder. It points backwards when the arm hangs and downwards when the arm is level,
    /// with a continuous change of side in between: the arm straightens instead of flipping.
    /// </summary>
    public static Vector2 Elbow(Vector2 hand)
    {
        float len = hand.Length();
        if (len < 0.01f) return new Vector2(-Bone, 0f);
        var dir = hand / len;
        float behind = Damp.Step(0.1f, 0.5f, -dir.X) * (1f - Damp.Step(-0.2f, 0.8f, dir.Y));
        float bend = 2f * behind - 1f;
        float height = MathF.Sqrt(MathF.Max(0f, Bone * Bone - len * len * 0.25f));
        return hand * 0.5f + new Vector2(dir.Y, -dir.X) * (height * bend);
    }
}
