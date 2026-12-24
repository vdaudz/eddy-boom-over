using EddyBoomOver.Core.Geometry;
using EddyBoomOver.Core.Tips;

namespace EddyBoomOver.Core.Tests.Tips;

public class TipGuideTests
{
    private const float Dt = 0.1f;
    private static readonly Vector2 Eddy = new(1000f, 1500f);
    private static readonly Aabb View = new(0f, 700f, 2400f, 1350f);

    private readonly HashSet<TipSubject> _seen = new();
    private readonly TipGuide _guide;

    public TipGuideTests() => _guide = new TipGuide(_seen);

    private static TipTarget At(TipSubject subject, float x, int id = 0, bool revealed = true) =>
        new(subject, id, Aabb.FromFeet(new Vector2(x, 1500f), new Vector2(64f, 56f)), revealed);

    private void Run(float seconds, params TipTarget[] targets) => Run(seconds, true, targets);

    private void Run(float seconds, bool alive, params TipTarget[] targets)
    {
        for (int i = 0; i < (int)MathF.Round(seconds / Dt); i++) _guide.Update(Dt, Eddy, alive, View, targets);
    }

    [Fact]
    public void AS01_New_enemy_nearby_shows_its_tip()
    {
        Run(Dt, At(TipSubject.BombCat, 1500f));
        Assert.Equal(TipSubject.BombCat, _guide.Current);
    }

    [Fact]
    public void AS01_Far_or_offscreen_enemy_shows_nothing()
    {
        Run(1f, At(TipSubject.BombCat, 1000f + TipGuide.EncounterRange + 60f));
        Assert.Null(_guide.Current);
        Run(1f, At(TipSubject.BombCat, -40f)); // near enough only sideways: off-screen
        Assert.Null(_guide.Current);
    }

    [Fact]
    public void AS01_Boss_ignores_the_distance()
    {
        Run(Dt, At(TipSubject.Boss, 2300f));
        Assert.Equal(TipSubject.Boss, _guide.Current);
    }

    [Fact]
    public void AS01_Dead_player_sees_no_new_tip()
    {
        Run(1f, false, At(TipSubject.BombCat, 1500f));
        Assert.Null(_guide.Current);
    }

    [Fact]
    public void AS02_Tip_expires_and_never_returns_for_the_same_kind()
    {
        var a = At(TipSubject.BombCat, 1500f, 1);
        Run(TipGuide.Duration - 0.5f, a);
        Assert.Equal(TipSubject.BombCat, _guide.Current);
        Run(1f, a);
        Assert.Null(_guide.Current);
        Run(3f, a, At(TipSubject.BombCat, 1200f, 2));
        Assert.Null(_guide.Current);
    }

    [Fact]
    public void AS02_Tip_follows_its_own_enemy()
    {
        Run(Dt, At(TipSubject.BombCat, 1500f, 1));
        Run(Dt, At(TipSubject.BombCat, 1100f, 2), At(TipSubject.BombCat, 1520f, 1));
        Assert.Equal(1, _guide.Target.Id);
        Assert.Equal(1520f, _guide.Target.Bounds.Center.X, 1);
    }

    [Fact]
    public void AS03_Tip_cut_short_comes_back()
    {
        var cat = At(TipSubject.BombCat, 1500f);
        Run(1f, cat);
        Run(Dt, false, cat);
        Assert.Null(_guide.Current);
        Assert.Empty(_seen);
        Run(1f, cat);
        Assert.Equal(TipSubject.BombCat, _guide.Current);
    }

    [Fact]
    public void AS03_Tip_read_long_enough_counts_as_seen()
    {
        var cat = At(TipSubject.BombCat, 1500f);
        Run(TipGuide.ReadTime + 0.2f, cat);
        Run(Dt); // defeated
        Assert.Null(_guide.Current);
        Run(2f, cat);
        Assert.Null(_guide.Current);
    }

    [Fact]
    public void AS03_Leaving_the_screen_hides_the_tip()
    {
        Run(1f, At(TipSubject.BombCat, 300f));
        Assert.NotNull(_guide.Current);
        Run(Dt, At(TipSubject.BombCat, -100f));
        Assert.Null(_guide.Current);
    }

    [Fact]
    public void AS04_One_tip_at_a_time_nearest_first()
    {
        TipTarget far = At(TipSubject.Chomper, 1700f), near = At(TipSubject.BuffCat, 1300f);
        Run(Dt, far, near);
        Assert.Equal(TipSubject.BuffCat, _guide.Current);
        Run(TipGuide.Duration - 0.5f, far, near);
        Assert.Equal(TipSubject.BuffCat, _guide.Current);
        Run(0.5f + TipGuide.Gap + 0.3f, far, near);
        Assert.Equal(TipSubject.Chomper, _guide.Current);
    }

    [Fact]
    public void AS05_Next_level_shares_the_memory_and_a_new_launch_forgets()
    {
        var cat = At(TipSubject.BombCat, 1500f);
        Run(TipGuide.Duration + 0.5f, cat);

        var nextLevel = new TipGuide(_seen);
        nextLevel.Update(Dt, Eddy, true, View, [cat]);
        Assert.Null(nextLevel.Current);

        var newLaunch = new TipGuide(new HashSet<TipSubject>());
        newLaunch.Update(Dt, Eddy, true, View, [cat]);
        Assert.Equal(TipSubject.BombCat, newLaunch.Current);
    }

    [Fact]
    public void AS06_Hidden_enemy_waits_but_an_open_tip_stays()
    {
        Run(1f, At(TipSubject.Octopus, 1400f, revealed: false));
        Assert.Null(_guide.Current);
        Run(Dt, At(TipSubject.Octopus, 1400f));
        Assert.Equal(TipSubject.Octopus, _guide.Current);
        Run(1f, At(TipSubject.Octopus, 1400f, revealed: false));
        Assert.Equal(TipSubject.Octopus, _guide.Current);
    }
}
