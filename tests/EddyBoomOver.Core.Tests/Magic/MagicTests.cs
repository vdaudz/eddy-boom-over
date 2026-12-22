using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Magic;
using EddyBoomOver.Core.Player;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Magic;

/// <summary>Spec 012: magic draws.</summary>
public class MagicTableTests
{
    private const int N = 1000;
    private static IEnumerable<float> Rolls => Enumerable.Range(0, N).Select(i => (i + 0.5f) / N);

    [Fact]
    public void MG02_Item_is_a_potion_or_a_wand_with_equal_odds()
    {
        Assert.Equal(N / 2, Rolls.Count(r => MagicTable.PickItem(r) == MagicItemKind.Potion));
        Assert.Equal(N / 2, Rolls.Count(r => MagicTable.PickItem(r) == MagicItemKind.Wand));
    }

    [Theory]
    [InlineData(MagicItemKind.Potion)]
    [InlineData(MagicItemKind.Wand)]
    public void MG03_Draws_follow_the_weights_and_ten_percent_are_lethal(MagicItemKind kind)
    {
        var odds = MagicTable.For(kind);
        Assert.Equal(6, odds.Count);
        Assert.Equal(100, odds.Sum(o => o.Weight));
        foreach (var (effect, weight) in odds)
            Assert.InRange(Rolls.Count(r => MagicTable.Roll(kind, r) == effect), weight * 10 - 2, weight * 10 + 2);
        Assert.Equal(10, odds.Where(o => MagicTable.IsLethal(o.Effect)).Sum(o => o.Weight));
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(2f)]
    public void MG03_Any_roll_gives_an_effect_of_the_item(float roll) =>
        Assert.Contains(MagicTable.For(MagicItemKind.Wand), o => o.Effect == MagicTable.Roll(MagicItemKind.Wand, roll));
}

public class MagicStateTests
{
    [Fact]
    public void MG04_Potion_has_a_single_dose()
    {
        var m = new MagicState();
        Assert.False(m.TryUse(0f, out _));
        m.Give(MagicItemKind.Potion);
        Assert.Equal(1, m.Charges);
        Assert.True(m.TryUse(0f, out var effect));
        Assert.Equal(MagicEffect.Monster, effect);
        Assert.Null(m.Held);
        Assert.False(m.TryUse(0f, out _));
    }

    [Fact]
    public void MG04_Wand_has_three_charges_with_a_cooldown()
    {
        var m = new MagicState();
        m.Give(MagicItemKind.Wand);
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(3 - i, m.Charges);
            Assert.True(m.TryUse(0.1f, out _));
            Assert.False(m.TryUse(0.1f, out _));
            m.Update(MagicState.Cooldown + 0.01f);
        }
        Assert.Null(m.Held);
    }

    [Fact]
    public void MG05_Timed_effect_expires()
    {
        var m = new MagicState();
        m.Begin(MagicEffect.Turbo);
        m.Update(7.9f);
        Assert.Equal(MagicEffect.Turbo, m.Active);
        Assert.InRange(m.RemainingRatio, 0f, 0.05f);
        m.Update(0.2f);
        Assert.Null(m.Active);
        Assert.Equal(MotorModifiers.None, m.Modifiers);
    }

    [Fact]
    public void MG05_Death_ends_the_effect_but_keeps_the_unused_item()
    {
        var m = new MagicState();
        m.Give(MagicItemKind.Wand);
        m.Begin(MagicEffect.Dizzy);
        m.OnDeath();
        Assert.Null(m.Active);
        Assert.Equal(MagicItemKind.Wand, m.Held);
        Assert.Equal(3, m.Charges);
    }

    [Fact]
    public void MG05_Instant_effects_are_not_timed()
    {
        var m = new MagicState();
        m.Begin(MagicEffect.Fireball);
        Assert.Null(m.Active);
    }

    [Fact]
    public void MG07_Mini_halves_the_hurtbox_and_forbids_the_bat()
    {
        var m = new MagicState();
        Assert.Equal(1f, m.HurtboxScale);
        Assert.True(m.CanSwing);
        m.Begin(MagicEffect.Mini);
        Assert.Equal(0.5f, m.HurtboxScale);
        Assert.False(m.CanSwing);
    }

    [Fact]
    public void MG08_Monster_only_dies_from_the_environment()
    {
        var m = new MagicState();
        Assert.False(m.Protects(DeathCause.Explosion));
        m.Begin(MagicEffect.Monster);
        Assert.True(m.Protects(DeathCause.Explosion));
        Assert.True(m.Protects(DeathCause.Chomped));
        Assert.False(m.Protects(DeathCause.Toxic));
        Assert.False(m.Protects(DeathCause.Drowned));
        Assert.False(m.Protects(DeathCause.Fall));
    }

    [Fact]
    public void MG13_Magic_button_is_bound_on_keyboard_and_gamepad()
    {
        var b = DefaultBindings.For(GameActions.Magic);
        Assert.Equal(["L", "V"], b.Keys);
        Assert.Equal([PadButton.North], b.Buttons);
        Assert.Contains(GameActions.Magic, GameActions.Gameplay);
    }
}

public class MotorModifiersTests
{
    private const float Dt = 1f / 60f;

    private static MotorModifiers For(MagicEffect e)
    {
        var m = new MagicState();
        m.Begin(e);
        return m.Modifiers;
    }

    [Fact]
    public void MG06_Turbo_runs_faster()
    {
        var motor = new PlayerMotor { Modifiers = For(MagicEffect.Turbo) };
        for (int i = 0; i < 60; i++) motor.Step(new PlayerInput(MoveX: 1f), new MotorContext(true), Dt);
        Assert.Equal(PlayerTuning.Default.MaxRunSpeed * 1.6f, motor.Velocity.X, 1);
    }

    [Fact]
    public void MG06_Dizzy_swaps_left_and_right()
    {
        var motor = new PlayerMotor { Modifiers = For(MagicEffect.Dizzy) };
        motor.Step(new PlayerInput(MoveX: 1f), new MotorContext(true), Dt);
        Assert.True(motor.Velocity.X < 0f);
        Assert.Equal(-1, motor.Facing);
    }

    [Fact]
    public void MG06_Feather_halves_gravity()
    {
        var normal = new PlayerMotor();
        var feather = new PlayerMotor { Modifiers = For(MagicEffect.Feather) };
        normal.Step(PlayerInput.None, new MotorContext(false), Dt);
        feather.Step(PlayerInput.None, new MotorContext(false), Dt);
        Assert.Equal(normal.Velocity.Y * 0.5f, feather.Velocity.Y, 2);
    }
}

public class SpellTests
{
    [Fact]
    public void MG09_Targets_the_nearest_enemy_in_front_within_range()
    {
        Vector2[] enemies = [new(-100f, 0f), new(600f, 0f), new(300f, 50f), new(200f, 600f)];
        Assert.Equal(2, SpellTargeting.Nearest(Vector2.Zero, 1, enemies));
        Assert.Equal(0, SpellTargeting.Nearest(Vector2.Zero, -1, enemies));
        Assert.Equal(-1, SpellTargeting.Nearest(Vector2.Zero, 1, [new(701f, 0f)]));
    }

    [Fact]
    public void MG10_Hexed_cat_is_harmless_and_stays_hexed()
    {
        var cat = new BombCat(Vector2.Zero, -10f, 10f);
        Assert.True(cat.Hex());
        Assert.False(cat.IsDangerousOnContact);
        Assert.False(cat.IsArmed);
        Assert.False(cat.Explode());
        Assert.False(cat.ResetIfArmed());
        Assert.False(cat.Hex());
    }

    [Fact]
    public void MG10_Hexed_grenadier_never_throws_again()
    {
        var g = new Grenadier(Vector2.Zero);
        Assert.True(g.Hex());
        for (int i = 0; i < 600; i++) Assert.Equal(GrenadierEvent.None, g.Update(1f / 60f, new Vector2(200f, 0f), true, true));
        Assert.False(g.IsActive);
    }

    [Fact]
    public void MG11_Giant_note_warns_then_crushes_once()
    {
        var note = new GiantNote(new Vector2(100f, 500f));
        float t = 0f;
        int impacts = 0;
        while (t < 3f)
        {
            t += 1f / 60f;
            if (!note.Update(1f / 60f)) continue;
            impacts++;
            Assert.True(t > GiantNote.WarnDuration, "impact after the warning");
        }
        Assert.Equal(1, impacts);
        Assert.True(note.CrushZone.Contains(new Vector2(100f, 450f)));
        Assert.False(note.CrushZone.Contains(new Vector2(260f, 450f)));
    }

    [Fact]
    public void MG12_Heart_restores_one_life_up_to_the_maximum()
    {
        var lives = new LifeSystem(Vector2.Zero);
        Assert.False(lives.TryHeal());
        lives.Kill(DeathCause.Explosion);
        lives.Update(LifeSystem.DeathDuration + 0.1f);
        Assert.Equal(2, lives.Lives);
        Assert.True(lives.TryHeal());
        Assert.Equal(3, lives.Lives);
        Assert.False(lives.TryHeal());
    }
}
