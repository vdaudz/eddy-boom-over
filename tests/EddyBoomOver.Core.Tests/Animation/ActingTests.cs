using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Enemies;

namespace EddyBoomOver.Core.Tests.Animation;

public class ActingTests
{
    private static void Announces(Cue wait, Cue act)
    {
        Assert.True(wait.Lean < -0.4f, $"wait lean={wait.Lean}");
        Assert.True(wait.Height < 0.97f, $"wait height={wait.Height}");
        Assert.True(act.Lean > 0.4f, $"act lean={act.Lean}");
        Assert.True(act.Height > 1.03f, $"act height={act.Height}");
    }

    [Fact]
    public void CP21_The_plant_coils_before_it_bites() => Announces(
        Acting.Chomper(ChomperState.Waiting, Chomper.WaitDuration - 0.05f, 0f),
        Acting.Chomper(ChomperState.Snapping, 0.02f, 0f));

    [Fact]
    public void CP21_The_grenadier_winds_up_before_it_throws() => Announces(
        Acting.Grenadier(GrenadierState.Aiming, 0.9f, 10f, 0f),
        Acting.Grenadier(GrenadierState.Idle, 0f, 0.05f, 0f));

    [Fact]
    public void CP21_The_buff_cat_crouches_before_it_charges() => Announces(
        Acting.BuffCat(BuffCatState.Flexing, BuffCatTuning.Default.FlexDuration - 0.05f, BuffCatTuning.Default.FlexDuration, 0f),
        Acting.BuffCat(BuffCatState.Charging, 0.3f, BuffCatTuning.Default.FlexDuration, 0f));

    [Fact]
    public void CP21_The_boss_inflates_backwards_before_it_fires() => Announces(
        Acting.Boss(BossState.Active, BossLaserPhase.Telegraph, SupremeBossCat.LaserTelegraphDuration - 0.05f, 0f),
        Acting.Boss(BossState.Active, BossLaserPhase.Firing, 0.1f, 0f));

    [Fact]
    public void CP21_Nobody_is_ever_perfectly_still()
    {
        static bool Moves(Func<float, Cue> cue) => MathF.Abs(cue(0f).Height - cue(1.5f).Height) > 0.01f;
        Assert.True(Moves(t => Acting.Chomper(ChomperState.Waiting, 0.1f, t)));
        Assert.True(Moves(t => Acting.Grenadier(GrenadierState.Idle, 0f, 10f, t)));
        Assert.True(Moves(t => Acting.BuffCat(BuffCatState.Patrolling, 1f, 1f, t)));
        Assert.True(Moves(t => Acting.Boss(BossState.Dormant, BossLaserPhase.Idle, 0f, t)));
    }
}
