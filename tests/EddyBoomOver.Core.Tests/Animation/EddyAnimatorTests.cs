using System.Numerics;
using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Combat;

namespace EddyBoomOver.Core.Tests.Animation;

public class EddyAnimatorTests
{
    private const float Dt = 1f / 60f;
    private static readonly EddyAnimInput Idle = new() { OnFloor = true };
    private static EddyAnimInput Run(float vx) => new() { OnFloor = true, Velocity = new(vx, 0f) };
    private static EddyAnimInput Air(float vy, float vx = 0f) => new() { Velocity = new(vx, vy) };

    private static IEnumerable<EddyAnimInput> Script()
    {
        for (int i = 0; i < 30; i++) yield return Idle;
        for (int i = 0; i < 40; i++) yield return Run(MathF.Min(540f, i * 87f));
        for (int i = 0; i < 48; i++) yield return Air(-1050f + i * 46f, 540f); // jump, apex, fall
        for (int i = 0; i < 20; i++) yield return Run(540f);
        for (int i = 0; i < 10; i++) yield return Run(MathF.Max(0f, 540f - i * 107f));
        for (int i = 0; i < 27; i++) yield return Idle with { DefuseTime = i * Dt };
        for (int i = 0; i < 20; i++) yield return Idle;
        for (int i = 0; i < 30; i++) yield return new EddyAnimInput { Climbing = true, Velocity = new(0f, -340f) };
        for (int i = 0; i < 20; i++) yield return Air(200f + i * 46f);
        for (int i = 0; i < 30; i++) yield return Idle with { Cheering = true };
    }

    [Fact]
    public void CP06_No_body_part_jumps_between_two_frames()
    {
        var anim = new EddyAnimator();
        EddyPose? last = null;
        int i = 0;
        foreach (var input in Script())
        {
            var p = anim.Update(Dt, input);
            if (last is { } l)
            {
                Near(l.FrontFoot, p.FrontFoot, "front foot", i);
                Near(l.BackFoot, p.BackFoot, "back foot", i);
                Near(l.FrontHand, p.FrontHand, "front hand", i);
                Near(l.BackHand, p.BackHand, "back hand", i);
                Near(l.Head, p.Head, "head", i);
                Near(l.Hips, p.Hips, "hips", i);
                Assert.True(MathF.Abs(l.HipTilt - p.HipTilt) < 0.2f, $"hips snap at {i}: {l.HipTilt} -> {p.HipTilt}");
                Assert.True(MathF.Abs(l.BatAngle - p.BatAngle) < 0.45f, $"bat jumps at {i}: {l.BatAngle} -> {p.BatAngle}");
            }

            last = p;
            i++;
        }

        static void Near(Vector2 a, Vector2 b, string what, int frame) =>
            Assert.True(Vector2.Distance(a, b) < 16f, $"{what} jumps at frame {frame}: {a} -> {b}");
    }

    [Fact]
    public void CP07_The_bat_is_exactly_on_its_reference_angle_once_the_hitbox_is_active()
    {
        var anim = new EddyAnimator();
        for (int i = 0; i < 20; i++) anim.Update(Dt, Run(540f));
        var swing = new SwingAction();
        Assert.True(swing.TryStart());
        int active = 0;
        while (swing.IsSwinging)
        {
            swing.Update(Dt);
            var p = anim.Update(Dt, Run(540f) with { SwingProgress = swing.IsSwinging ? swing.Progress : -1f });
            if (!swing.IsHitboxActive) continue;
            active++;
            Assert.Equal(EddyPoser.SwingAngle(swing.Progress), p.BatAngle, 0.0001f);
        }

        Assert.True(active >= 8);
    }

    [Fact]
    public void CP16_The_body_undulates_hips_and_chest_do_not_lean_together()
    {
        // Running: the bend changes side of its mean over a stride; the swing uncoils from the hips.
        var anim = new EddyAnimator();
        float min = 9f, max = -9f;
        for (int i = 0; i < 90; i++)
        {
            var p = anim.Update(Dt, Run(540f));
            if (i < 30) continue;
            min = MathF.Min(min, p.Torso - p.HipTilt);
            max = MathF.Max(max, p.Torso - p.HipTilt);
        }

        Assert.True(max - min > 0.12f, $"stiff run: {min}..{max}");
        var wound = EddyPoser.Evaluate(Idle with { SwingProgress = 0.05f }, 0f, 0f);
        var hit = EddyPoser.Evaluate(Idle with { SwingProgress = 0.45f }, 0f, 0f);
        Assert.True(wound.Torso - wound.HipTilt < -0.15f && hit.Torso - hit.HipTilt > 0.15f);
    }

    [Fact]
    public void CP06_Reset_shows_the_new_pose_at_once()
    {
        var anim = new EddyAnimator();
        for (int i = 0; i < 20; i++) anim.Update(Dt, Air(900f));
        anim.Reset();
        var fresh = new EddyAnimator().Update(Dt, Idle);
        Assert.True(Vector2.Distance(fresh.FrontFoot, anim.Update(Dt, Idle).FrontFoot) < 0.01f);
    }
}
