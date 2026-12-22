using EddyBoomOver.Core.Player;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Magic;

/// <summary>Magic item carried by the hero and potion effect in progress (spec 012, MG-04..08).</summary>
public sealed class MagicState
{
    public const int WandCharges = 3;
    public const float Cooldown = 0.5f;

    private float _cooldown;
    private float _remaining;

    public MagicItemKind? Held { get; private set; }
    public int Charges { get; private set; }
    public MagicEffect? Active { get; private set; }
    public float RemainingRatio => Active is { } e ? Math.Clamp(_remaining / MagicTable.Duration(e), 0f, 1f) : 0f;

    public bool IsMonster => Active == MagicEffect.Monster;
    /// <summary>The bat is too heavy when tiny, and a monster has better things to do.</summary>
    public bool CanSwing => Active is not (MagicEffect.Mini or MagicEffect.Monster);
    public float HurtboxScale => Active == MagicEffect.Mini ? 0.5f : 1f;

    public MotorModifiers Modifiers => Active switch
    {
        MagicEffect.Feather => MotorModifiers.None with { GravityScale = 0.5f },
        MagicEffect.Turbo => MotorModifiers.None with { SpeedScale = 1.6f },
        MagicEffect.Dizzy => MotorModifiers.None with { InvertX = true },
        _ => MotorModifiers.None,
    };

    public void Give(MagicItemKind kind)
    {
        Held = kind;
        Charges = kind == MagicItemKind.Wand ? WandCharges : 1;
        _cooldown = 0f;
    }

    /// <summary>Spends one charge and draws its effect. Timed effects start here; the host applies instant ones.</summary>
    public bool TryUse(float roll, out MagicEffect effect)
    {
        effect = default;
        if (Held is not { } kind || _cooldown > 0f) return false;
        effect = MagicTable.Roll(kind, roll);
        _cooldown = Cooldown;
        if (--Charges <= 0) Held = null;
        Begin(effect);
        return true;
    }

    /// <summary>Starts a timed effect; instant effects are ignored.</summary>
    public void Begin(MagicEffect effect)
    {
        float duration = MagicTable.Duration(effect);
        if (duration <= 0f) return;
        Active = effect;
        _remaining = duration;
    }

    public void Update(float dt)
    {
        _cooldown = MathF.Max(0f, _cooldown - dt);
        if (Active is null) return;
        _remaining -= dt;
        if (_remaining <= 0f) Active = null;
    }

    /// <summary>MG-05: the effect stops, an unused item is kept.</summary>
    public void OnDeath() => Active = null;

    /// <summary>MG-08: a monster shrugs off everything but acid, water and bottomless falls.</summary>
    public bool Protects(DeathCause cause) => IsMonster && !cause.IgnoresInvulnerability();
}
