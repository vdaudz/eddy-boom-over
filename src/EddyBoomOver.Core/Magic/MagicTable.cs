namespace EddyBoomOver.Core.Magic;

public enum MagicItemKind { Potion, Wand }

public enum MagicEffect
{
    // Potion
    Monster, Feather, Turbo, Mini, Dizzy, Boom,
    // Wand
    Hex, Fireball, GiantNote, Recall, Heart, Backfire,
}

public readonly record struct MagicOdds(MagicEffect Effect, int Weight);

/// <summary>Weighted random draws of the magic items (spec 016, MG-02/03). Rolls are in [0, 1).</summary>
public static class MagicTable
{
    private static readonly MagicOdds[] Potion =
    [
        new(MagicEffect.Monster, 25), new(MagicEffect.Feather, 18), new(MagicEffect.Turbo, 17),
        new(MagicEffect.Mini, 15), new(MagicEffect.Dizzy, 15), new(MagicEffect.Boom, 10),
    ];

    private static readonly MagicOdds[] Wand =
    [
        new(MagicEffect.Hex, 30), new(MagicEffect.Fireball, 20), new(MagicEffect.GiantNote, 15),
        new(MagicEffect.Recall, 13), new(MagicEffect.Heart, 12), new(MagicEffect.Backfire, 10),
    ];

    public static IReadOnlyList<MagicOdds> For(MagicItemKind kind) => kind == MagicItemKind.Potion ? Potion : Wand;

    public static bool IsLethal(MagicEffect effect) => effect is MagicEffect.Boom or MagicEffect.Backfire;

    public static MagicItemKind PickItem(float roll) => roll < 0.5f ? MagicItemKind.Potion : MagicItemKind.Wand;

    public static MagicEffect Roll(MagicItemKind kind, float roll)
    {
        var odds = For(kind);
        float left = Math.Clamp(roll, 0f, 1f) * odds.Sum(o => o.Weight);
        foreach (var (effect, weight) in odds)
        {
            if (left < weight) return effect;
            left -= weight;
        }

        return odds[^1].Effect;
    }

    /// <summary>Duration of a timed potion effect, 0 for instant effects.</summary>
    public static float Duration(MagicEffect effect) => effect switch
    {
        MagicEffect.Monster or MagicEffect.Turbo or MagicEffect.Mini => 8f,
        MagicEffect.Feather => 10f,
        MagicEffect.Dizzy => 6f,
        _ => 0f,
    };

    /// <summary>Short French name shown in the HUD and as comic text.</summary>
    public static string Label(MagicEffect effect) => effect switch
    {
        MagicEffect.Monster => "MONSTRE !",
        MagicEffect.Feather => "PLUME !",
        MagicEffect.Turbo => "TURBO !",
        MagicEffect.Mini => "MINI !",
        MagicEffect.Dizzy => "TOURNIS !",
        MagicEffect.Boom => "MAUVAIS MÉLANGE !",
        MagicEffect.Hex => "ABRACADA… QUOI ?",
        MagicEffect.Fireball => "BOULE DE FEU !",
        MagicEffect.GiantNote => "ATTENTION LÀ-HAUT !",
        MagicEffect.Recall => "RETOUR EN ARRIÈRE !",
        MagicEffect.Heart => "+1 VIE !",
        _ => "RETOUR DE FLAMME !",
    };
}
