using System.Numerics;
using System.Runtime.InteropServices;

namespace EddyBoomOver.Core.Animation;

/// <summary>
/// Everything that moves in the drawing of Eddy (spec 019), facing right, feet at (0, 0), Y down.
/// Only floats: a pose can be blended as a flat list of channels (see <see cref="EddyAnimator"/>).
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EddyPose
{
    // --- Lower body ---
    public Vector2 FrontFoot;   // from the feet origin; Y = 0 on the ground
    public Vector2 BackFoot;
    public float FrontTilt;     // > 0: toe down
    public float BackTilt;
    public Vector2 Hips;        // offset from the rest place

    // --- Upper body ---
    public Vector2 FrontHand;   // holds the bat; from EddyArm.FrontShoulder
    public Vector2 BackHand;    // free hand; from EddyArm.BackShoulder
    public float BatAngle;
    public float BatStow;       // 0 in hand, 1 on the back
    public float Torso;         // lean of the chest in radians, > 0 forward
    public float HipTilt;       // lean of the hips: the spine bends in between (CP-15)
    public float Stretch;       // 0 at rest, > 0 longer and thinner torso
    public Vector2 Head;        // offset from the rest place
    public float HeadTilt;

    // --- Face ---
    public Vector2 Look;        // -1 .. 1
    public float Pupil;         // share of the eye radius
    public float EyeWide;       // eye scale
    public float MouthOpen;     // 0 closed, 1 screaming
    public float MouthWidth;    // px
    public float Smile;         // 1 grin, -1 frown
    public float Teeth;         // 1 clenched

    public const int LowerChannels = 8;
    public static readonly int Channels = Marshal.SizeOf<EddyPose>() / sizeof(float);

    public static Span<float> AsFloats(ref EddyPose pose) => MemoryMarshal.Cast<EddyPose, float>(MemoryMarshal.CreateSpan(ref pose, 1));
}

/// <summary>What the body is doing, in the space of the drawing (X > 0 = forward).</summary>
public readonly record struct EddyAnimInput
{
    public EddyAnimInput() { }

    public Vector2 Velocity { get; init; }
    public bool OnFloor { get; init; }
    public bool Climbing { get; init; }
    public bool Cheering { get; init; }

    /// <summary>0..1 during a bat swing, negative otherwise.</summary>
    public float SwingProgress { get; init; } = -1f;

    /// <summary>Seconds since the defuse started, negative otherwise.</summary>
    public float DefuseTime { get; init; } = -1f;

    /// <summary>Double-jump somersault, 1 → 0.</summary>
    public float Flip { get; init; }

    public bool IsSwinging => SwingProgress >= 0f;
    public bool IsDefusing => DefuseTime >= 0f;
}
