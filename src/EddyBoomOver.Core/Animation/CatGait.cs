using System.Numerics;

namespace EddyBoomOver.Core.Animation;

/// <summary>
/// Pose of a four-legged cat, facing right, ground at Y = 0 (spec 019, CP-22). Everything the drawing needs to build one
/// single body: the spine from rump to head, and the paws.
/// </summary>
public readonly record struct CatPose
{
    public Vector2 Rump { get; init; }
    public Vector2 Chest { get; init; }
    public Vector2 Head { get; init; }

    /// <summary>How far the middle of the back rises above the line from rump to chest.</summary>
    public float Arch { get; init; }

    public float HeadTilt { get; init; }
    public Vector2 NearHind { get; init; }
    public Vector2 NearFront { get; init; }
    public Vector2 FarHind { get; init; }
    public Vector2 FarFront { get; init; }

    public Vector2 Foot(int leg) => leg switch { 0 => NearHind, 1 => NearFront, 2 => FarHind, _ => FarFront };

    public static CatPose Lerp(in CatPose a, in CatPose b, float t) => t <= 0f ? a : t >= 1f ? b : new CatPose
    {
        Rump = Vector2.Lerp(a.Rump, b.Rump, t),
        Chest = Vector2.Lerp(a.Chest, b.Chest, t),
        Head = Vector2.Lerp(a.Head, b.Head, t),
        Arch = float.Lerp(a.Arch, b.Arch, t),
        HeadTilt = float.Lerp(a.HeadTilt, b.HeadTilt, t),
        NearHind = Vector2.Lerp(a.NearHind, b.NearHind, t),
        NearFront = Vector2.Lerp(a.NearFront, b.NearFront, t),
        FarHind = Vector2.Lerp(a.FarHind, b.FarHind, t),
        FarFront = Vector2.Lerp(a.FarFront, b.FarFront, t),
    };
}

/// <summary>
/// Gaits and attitudes of the bomb cat (CP-22): prowling walk, panicked gallop, sitting, scared, flying. The spine is one
/// wave travelling from the rump to the head; in the gallop it gathers and extends like a spring.
/// </summary>
public static class CatGait
{
    private const float HindX = -16f, FrontX = 11f;

    // Share of the cycle by which each paw is ahead: 0 near hind, 1 near front, 2 far hind, 3 far front.
    private static readonly float[] WalkOffset = [0f, 0.27f, 0.5f, 0.77f];
    private static readonly float[] GallopOffset = [0f, 0.52f, 0.1f, 0.62f];

    /// <summary>Ground covered by a full cycle, in pixels.</summary>
    public static float StrideLength(float panic) => float.Lerp(46f, 104f, panic);

    private static float Duty(float panic) => float.Lerp(0.6f, 0.34f, panic);

    private static float Unit(int leg, float phase, float panic)
    {
        float u = phase / MathF.Tau + float.Lerp(WalkOffset[leg], GallopOffset[leg], panic);
        return u - MathF.Floor(u);
    }

    public static bool IsPlanted(int leg, float phase, float panic) => Unit(leg, phase, panic) < Duty(panic);

    private static Vector2 Paw(int leg, float phase, float panic)
    {
        float u = Unit(leg, phase, panic), duty = Duty(panic), half = StrideLength(panic) * duty * 0.5f;
        float home = leg is 0 or 2 ? HindX : FrontX;
        return new Vector2(home, 0f) + Stride.Foot(u, duty, half, float.Lerp(7f, 12f, panic));
    }

    /// <summary>0 .. 1 .. 0 once per cycle, highest at <paramref name="top"/>.</summary>
    private static float Heave(float phase, float top)
    {
        float k = 0.5f + 0.5f * MathF.Cos(phase - top);
        return k * k;
    }

    /// <param name="phase">Radians, one full cycle per 2π.</param>
    /// <param name="panic">0 = prowling walk, 1 = gallop.</param>
    public static CatPose Move(float phase, float panic)
    {
        float two = phase * 2f;
        var walk = new CatPose
        {
            Rump = new(HindX - 1f + 1.2f * MathF.Sin(two), -23.5f - 2.2f * MathF.Cos(two - 0.6f)),
            Chest = new(FrontX - 1f + 1.2f * MathF.Sin(two - 1.2f), -23f - 2.4f * MathF.Cos(two - 2.5f)),
            Head = new(19f + 1.8f * MathF.Sin(two - 2.4f), -40f - 2.6f * MathF.Cos(two - 3.7f)),
            HeadTilt = 0.05f * MathF.Sin(two - 3f),
            Arch = 1.5f + 1.8f * MathF.Sin(two - 0.4f),
        };
        float reach = -MathF.Cos(phase + 0.25f); // -1 gathered, +1 extended
        var gallop = new CatPose
        {
            Rump = new(-15.5f - 5f * reach, -23f - 9f * Heave(phase, 4.6f)),
            Chest = new(10.5f + 4f * reach, -23f - 9f * Heave(phase, 1.7f)),
            Head = new(19f + 5f * reach, -41f - 9f * Heave(phase, 2.4f)),
            HeadTilt = -0.02f - 0.16f * MathF.Sin(phase - 0.6f),
            Arch = 3f - 7.5f * reach,
        };
        return CatPose.Lerp(walk, gallop, panic) with
        {
            NearHind = Paw(0, phase, panic),
            NearFront = Paw(1, phase, panic),
            FarHind = Paw(2, phase, panic),
            FarFront = Paw(3, phase, panic),
        };
    }

    /// <summary>Standing still, breathing.</summary>
    public static CatPose Stand(float clock)
    {
        float breath = MathF.Sin(clock * 3f), late = MathF.Sin(clock * 3f - 0.8f);
        return new CatPose
        {
            Rump = new(HindX - 1f, -23.5f - 0.6f * breath), Chest = new(FrontX - 1f, -23.5f - 1f * breath), Head = new(18f, -41f - 1.6f * late),
            Arch = 1.5f + breath, HeadTilt = 0.03f * late,
            NearHind = new(HindX, 0f), NearFront = new(FrontX, 0f), FarHind = new(HindX + 7f, 0f), FarFront = new(FrontX + 6f, 0f),
        };
    }

    /// <summary>Relieved: sits down, chest out, purring.</summary>
    public static CatPose Sit(float clock)
    {
        float breath = MathF.Sin(clock * 3.4f), late = MathF.Sin(clock * 3.4f - 0.9f);
        return new CatPose
        {
            Rump = new(-11f, -13.5f - 0.5f * breath), Chest = new(4f, -27f - 1.2f * breath), Head = new(9f, -46f - 1.8f * late),
            Arch = 4f, HeadTilt = 0.05f + 0.05f * late,
            NearHind = new(-1f, 0f), NearFront = new(11f, 0f), FarHind = new(-5f, 0f), FarFront = new(6f, 0f),
        };
    }

    /// <summary>The jump scare when the fuse catches: back arched, on tiptoe.</summary>
    public static CatPose Scared(float clock)
    {
        float shiver = MathF.Sin(clock * 70f);
        return new CatPose
        {
            Rump = new(-11f + 0.6f * shiver, -33f), Chest = new(8f + 0.6f * shiver, -33f), Head = new(17f - 0.6f * shiver, -50f),
            Arch = 11f, HeadTilt = -0.12f,
            NearHind = new(-14f, 0f), NearFront = new(12f, 0f), FarHind = new(-7f, 0f), FarFront = new(18f, 0f),
        };
    }

    /// <summary>Sent flying: spread like a star, paws paddling.</summary>
    public static CatPose Fly(float clock)
    {
        Vector2 Paddle(Vector2 at, float phase) => at + new Vector2(MathF.Cos(clock * 26f + phase), MathF.Sin(clock * 26f + phase)) * 4f;
        return new CatPose
        {
            Rump = new(-15f, -24f), Chest = new(9f, -27f), Head = new(20f, -42f), Arch = -4f, HeadTilt = -0.2f,
            NearHind = Paddle(new(-30f, -4f), 0f), NearFront = Paddle(new(25f, -7f), 1.6f),
            FarHind = Paddle(new(-20f, 1f), 3.1f), FarFront = Paddle(new(34f, -17f), 4.7f),
        };
    }
}
