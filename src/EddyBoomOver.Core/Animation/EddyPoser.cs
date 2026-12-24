using System.Numerics;

namespace EddyBoomOver.Core.Animation;

/// <summary>Authored poses of Eddy: a pure function of the state and of two clocks (spec 019). Continuous inside each state.</summary>
public static class EddyPoser
{
    private static readonly Vector2 FrontHip = new(7f, 0f), BackHip = new(-7f, 0f);

    /// <summary>Bat angle over a swing: short wind-up, then a fast whip. Matches the hitbox timing (CB-01).</summary>
    public static float SwingAngle(float p)
    {
        if (p < 0.15f) return float.Lerp(-2.2f, -2.9f, p / 0.15f);
        float k = Math.Clamp((p - 0.15f) / 0.55f, 0f, 1f);
        k = 1f - MathF.Pow(1f - k, 3f);
        return float.Lerp(-2.9f, 1.0f, k);
    }

    public static EddyPose Evaluate(in EddyAnimInput a, float runPhase, float time)
    {
        var pose = a.Climbing ? Climb(runPhase) : a.OnFloor ? Ground(a, runPhase, time) : Air(a, time);
        if (a.IsSwinging) Swing(ref pose, a);
        else if (a.IsDefusing) Defuse(ref pose, a.DefuseTime);
        else if (a.Cheering) Cheer(ref pose, time);
        return pose;
    }

    private static EddyPose Ground(in EddyAnimInput a, float phase, float time)
    {
        float run = Damp.Step(20f, 260f, MathF.Abs(a.Velocity.X));
        float breath = MathF.Sin(time * 2.6f);
        var idle = new EddyPose
        {
            FrontFoot = FrontHip + new Vector2(4.5f, 0f),
            BackFoot = BackHip + new Vector2(-4f, 0f),
            Hips = new(0.6f * MathF.Sin(time * 1.3f), 0.5f + 0.7f * breath),
            FrontHand = new(18f, 8f - 0.8f * breath),
            BackHand = new(-1.5f + 0.8f * MathF.Sin(time * 1.3f), 24.5f - 0.9f * breath),
            BatAngle = -1.02f + 0.05f * MathF.Sin(time * 2.6f - 0.7f),
            Torso = 0.03f + 0.02f * MathF.Sin(time * 1.3f),
            HipTilt = -0.04f - 0.025f * MathF.Sin(time * 1.3f),
            Stretch = 0.018f * breath,
            Head = new(0f, 0.9f * MathF.Sin(time * 2.6f - 0.6f)),
            HeadTilt = 0.025f * MathF.Sin(time * 1.3f - 0.5f),
            Look = new(Glance(time), 0f),
            Pupil = 0.36f, EyeWide = 1f, MouthWidth = 6f, Smile = 0.7f,
        };
        if (run <= 0f) return idle;

        var front = RunCycle.Foot(phase);
        var back = RunCycle.Foot(phase + MathF.PI);
        // s = 1 when the front leg reaches forward; the body is lowest in the middle of each contact.
        float mid = MathF.PI * RunCycle.Duty;
        float s = MathF.Cos(phase - mid + 0.35f);
        float bounce = MathF.Cos(2f * (phase - mid));
        float lean = Math.Clamp(a.Velocity.X / 420f, -1f, 1f);
        var sprint = new EddyPose
        {
            FrontFoot = FrontHip * 0.5f + front.Offset,
            BackFoot = BackHip * 0.5f + back.Offset,
            FrontTilt = front.Tilt,
            BackTilt = back.Tilt,
            Hips = new(1.5f, -0.8f + 2.8f * bounce),
            FrontHand = new(18f - 4f * s, 6f - 4f * s),
            BackHand = new(2f + 17f * s, 18f - 6f * s * s - 2f * s),
            BatAngle = -1.12f - 0.18f * MathF.Cos(phase - mid - 0.3f),
            Torso = 0.15f * lean + 0.03f * bounce,
            // The pelvis rolls with each stride, half a beat before the chest.
            HipTilt = 0.03f * lean - 0.10f * MathF.Cos(phase - mid + 0.9f),
            Stretch = -0.05f * bounce,
            Head = new(1.5f, 1.5f * MathF.Cos(2f * (phase - mid) - 0.7f)),
            HeadTilt = -0.05f * lean + 0.03f * s,
            Look = new(1f, 0f),
            Pupil = 0.36f, EyeWide = 1.02f, MouthOpen = 0.42f, MouthWidth = 7.5f, Smile = 1f,
        };
        return Lerp(idle, sprint, run);
    }

    private static EddyPose Air(in EddyAnimInput a, float time)
    {
        float fall = Damp.Step(-380f, 420f, a.Velocity.Y);
        float panic = Damp.Step(300f, 900f, a.Velocity.Y);
        float flail = MathF.Sin(time * 17f);
        float lean = Math.Clamp(a.Velocity.X / 420f, -1f, 1f) * 0.06f;
        var rise = new EddyPose
        {
            FrontFoot = FrontHip + new Vector2(13f, -17f),
            BackFoot = BackHip + new Vector2(-11f, -3f),
            FrontTilt = -0.25f,
            BackTilt = 0.75f,
            FrontHand = new(19f, 1f),
            BackHand = new(-15f, 15f),
            BatAngle = -1.35f + 0.05f * MathF.Sin(time * 9f),
            Torso = 0.02f + lean,
            HipTilt = 0.16f + lean,
            Stretch = 0.08f,
            Head = new(0f, -1f),
            HeadTilt = -0.08f,
            Look = new(1f, -0.3f),
            Pupil = 0.34f, EyeWide = 1.04f, MouthOpen = 0.5f, MouthWidth = 5f, Smile = 0.4f,
        };
        var drop = new EddyPose
        {
            FrontFoot = FrontHip + new Vector2(13f + 2.5f * flail * panic, -6f),
            BackFoot = BackHip + new Vector2(-13f + 2.5f * flail * panic, -4f),
            FrontTilt = -0.15f,
            BackTilt = 0.4f,
            FrontHand = new(20f, -3f),
            BackHand = new(-20f, -8f + 4f * flail * (0.35f + 0.65f * panic)),
            BatAngle = -1.15f + 0.14f * MathF.Sin(time * 10f),
            Torso = 0.05f + lean,
            HipTilt = -0.14f + 0.04f * flail * panic,
            Stretch = -0.02f + 0.05f * panic,
            Head = new(0f, 2.5f),
            HeadTilt = 0.08f,
            Look = new(0.5f, 0.35f + 0.55f * panic),
            Pupil = 0.34f - 0.07f * panic, EyeWide = 1.04f + 0.1f * panic,
            MouthOpen = 0.5f + 0.4f * panic, MouthWidth = 5f, Smile = -0.2f * panic,
        };
        var pose = Lerp(rise, drop, fall);
        if (a.Flip > 0f)
        {
            // Tucked somersault: knees and arms in, out again before the end of the spin.
            float tuck = MathF.Sin(MathF.PI * Math.Clamp(a.Flip, 0f, 1f));
            pose.FrontFoot = Vector2.Lerp(pose.FrontFoot, new(12f, -20f), tuck);
            pose.BackFoot = Vector2.Lerp(pose.BackFoot, new(1f, -17f), tuck);
            // The free hand goes round below the shoulder, never through it.
            pose.BackHand = Vector2.Lerp(pose.BackHand, new(13f, 16f), tuck) + new Vector2(0f, 48f * tuck * (1f - tuck));
            pose.Torso += 0.26f * tuck;
            pose.HipTilt -= 0.30f * tuck;
            pose.Stretch -= 0.10f * tuck;
        }

        return pose;
    }

    private static EddyPose Climb(float phase)
    {
        float s = MathF.Sin(phase);
        return new EddyPose
        {
            FrontFoot = FrontHip + new Vector2(6f, -4f - 7f * s),
            BackFoot = BackHip + new Vector2(2f, -4f + 7f * s),
            Hips = new(1.2f * s, 0f),
            // One hand on each upright of the ladder, never hidden behind the head.
            FrontHand = new(17.5f, 1f + 7f * s),
            BackHand = new(-15.5f, 1f - 7f * s),
            BatAngle = -2.4f,
            BatStow = 1f,
            Torso = 0.06f * s,
            HipTilt = -0.09f * s,
            Stretch = 0.04f + 0.02f * MathF.Cos(2f * phase),
            Head = new(0f, 0.8f * MathF.Cos(2f * phase)),
            HeadTilt = -0.06f - 0.03f * s,
            Look = new(0.2f, -0.9f),
            Pupil = 0.36f, EyeWide = 1f, MouthWidth = 6f, Smile = 0.3f, Teeth = 0f,
        };
    }

    private static void Swing(ref EddyPose pose, in EddyAnimInput a)
    {
        float p = a.SwingProgress;
        float angle = SwingAngle(p);
        // The shoulders lead the arm: wound back first, thrown forward with the hit, then recovering.
        float whip = Damp.Step(0.1f, 0.4f, p);
        float settle = 1f - Damp.Step(0.65f, 1f, p);
        pose.BatAngle = angle;
        pose.BatStow = 0f;
        // Both hands on the handle, below the chin: from the near shoulder, across the chest, to the front (CP-18).
        var grip = new Vector2(4f + 20.5f * MathF.Cos(angle), -53f + 8f * MathF.Sin(angle));
        pose.FrontHand = grip - EddyArm.FrontShoulder;
        pose.BackHand = Vector2.Lerp(pose.BackHand, grip - Polar(angle) * EddyArm.Grip - EddyArm.BackShoulder, settle);
        pose.Torso = float.Lerp(-0.12f, 0.17f * settle + 0.03f, whip);
        // Coiled backwards, then uncoiling: the hips go first and the chest is thrown over them.
        pose.HipTilt = float.Lerp(0.12f, -0.12f * settle, whip);
        pose.Stretch = float.Lerp(-0.05f, 0.09f * settle, whip);
        pose.HeadTilt = float.Lerp(-0.05f, 0.08f * settle, whip);
        pose.Head = new(float.Lerp(-1.5f, 3f * settle, whip), float.Lerp(0f, 1.5f * settle, whip));
        pose.Look = new(1f, 0.2f);
        pose.Pupil = 0.28f;
        pose.EyeWide = 1.05f;
        pose.MouthOpen = 0.72f;
        pose.MouthWidth = 8f;
        pose.Smile = 0f;
        pose.Teeth = 1f;
        if (!a.OnFloor) return;
        pose.FrontFoot += new Vector2(4f * whip, 0f); // steps into the hit
        pose.Hips += new Vector2(3f * whip * settle, 1.5f * settle);
    }

    private static void Defuse(ref EddyPose pose, float t)
    {
        float tremble = MathF.Sin(t * 60f) * 0.6f;
        pose.BatAngle = -2.4f;
        pose.BatStow = 1f;
        pose.FrontHand = new(12f, 12f + tremble);
        pose.BackHand = new(21f, 17f + tremble);
        pose.Torso = 0.2f;
        pose.HipTilt = -0.12f;
        pose.Stretch = -0.05f;
        pose.Hips = new(0f, 3f);
        pose.Head = new(3f, 2f + tremble * 0.6f);
        pose.HeadTilt = 0.1f;
        pose.Look = new(0.9f, 0.6f);
        pose.Pupil = 0.27f;
        pose.EyeWide = 1.06f;
        pose.MouthOpen = 0.55f;
        pose.MouthWidth = 7f;
        pose.Smile = -0.5f;
        pose.Teeth = 1f;
    }

    private static void Cheer(ref EddyPose pose, float time)
    {
        float hop = MathF.Abs(MathF.Sin(time * 7f));
        float wave = MathF.Sin(time * 11f);
        pose.Hips = new(0f, 1.5f - 3f * hop);
        pose.FrontHand = new(18f + wave, -14f);
        pose.BackHand = new(-17f, -15f + 3f * wave);
        pose.BatAngle = -1.35f + 0.22f * wave;
        pose.Head = new(0f, 1.5f - 2.5f * hop);
        pose.HeadTilt = 0.07f * MathF.Sin(time * 7f);
        pose.Torso = 0.07f * MathF.Sin(time * 7f);
        pose.HipTilt = -0.10f * MathF.Sin(time * 7f);
        pose.Stretch = -0.05f + 0.11f * hop;
        pose.MouthOpen = 0.6f;
        pose.MouthWidth = 8f;
        pose.Smile = 1f;
    }

    /// <summary>Looks ahead most of the time, with a slow glance behind now and then.</summary>
    private static float Glance(float time)
    {
        float t = time % 7f;
        return 1f - 1.7f * Damp.Step(4.6f, 4.8f, t) * (1f - Damp.Step(5.6f, 5.8f, t));
    }

    private static Vector2 Polar(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    public static EddyPose Lerp(EddyPose a, EddyPose b, float t)
    {
        var fa = EddyPose.AsFloats(ref a);
        var fb = EddyPose.AsFloats(ref b);
        for (int i = 0; i < fa.Length; i++) fa[i] = float.Lerp(fa[i], fb[i], t);
        return a;
    }
}
