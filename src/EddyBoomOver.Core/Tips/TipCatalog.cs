using EddyBoomOver.Core.Input;

namespace EddyBoomOver.Core.Tips;

/// <summary>Things explained the first time the player meets them (spec 020).</summary>
public enum TipSubject { BombCat, BuffCat, Chomper, Octopus, Grenadier, Boss }

/// <param name="Lift">Height of the bubble's tail above the enemy's feet: clears its art, countdown and "!" signs.</param>
public sealed record Tip(string Title, string Line1, string Line2, float Lift);

/// <summary>What the tips say (AS-07). Buttons come from <see cref="DefaultBindings"/>.</summary>
public static class TipCatalog
{
    private static readonly string Bat = DefaultBindings.Label(GameActions.Attack);
    private static readonly string Pliers = DefaultBindings.Label(GameActions.Defuse);

    private static readonly Tip BombCat = new("CHAT-BOMBE",
        $"À la batte ({Bat}), il s'envole !", $"Avec une pince, désamorce : {Pliers}.", 130f);
    private static readonly Tip BuffCat = new("CHAT-BARAQUÉ",
        "Ses abdos arrêtent ta batte !", "Saute sur sa tête, ou explose-le !", 185f);
    private static readonly Tip Chomper = new("GUEULE-PLANTE",
        "Gueule ouverte ? Elle va mordre !", $"Assomme-la à la batte ({Bat}).", 175f);
    private static readonly Tip Octopus = new("PIEUVRE GÉANTE",
        "Des bulles ? Elle va surgir !", "Passe quand elle replonge.", 440f);
    private static readonly Tip Grenadier = new("GRENADIER",
        "Renvoie-lui ses grenades", $"d'un coup de batte ({Bat}) !", 215f);
    private static readonly Tip Boss = new("CHAT-BOMBE SUPRÊME",
        "Évite ses lasers et désamorce-le", $"{Enemies.SupremeBossCat.MaxHp} fois avant la fin du chrono !", 470f);

    public static Tip For(TipSubject subject) => subject switch
    {
        TipSubject.BombCat => BombCat,
        TipSubject.BuffCat => BuffCat,
        TipSubject.Chomper => Chomper,
        TipSubject.Octopus => Octopus,
        TipSubject.Grenadier => Grenadier,
        TipSubject.Boss => Boss,
        _ => throw new ArgumentOutOfRangeException(nameof(subject)),
    };
}
