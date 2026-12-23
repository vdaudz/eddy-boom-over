namespace EddyBoomOver.Core.Progress;

/// <summary>Short French gag lines shown under "GAME OVER" (DR-07).</summary>
public static class DeathGags
{
    private static readonly Dictionary<DeathCause, string[]> Lines = new()
    {
        [DeathCause.Explosion] = ["Calciné !", "Grillé comme un toast !", "Ça sent le roussi…", "Coiffure : explosive."],
        [DeathCause.Toxic] = ["Dissous !", "Le bain était un peu trop vert.", "Glou… glou…", "Soupe de barbare."],
        [DeathCause.Chomped] = ["Croqué !", "Miam, dit la plante.", "Pas végétarienne, celle-là.", "Mâché, recraché."],
        [DeathCause.Octopus] = ["Englouti !", "Câlin de pieuvre fatal.", "Trois yeux, zéro pitié.", "Aspiré !"],
        [DeathCause.Fall] = ["Disparu !", "Plouf… très loin.", "La gravité gagne toujours."],
        [DeathCause.Lava] = ["Fondue de barbare !", "Trop chaud le jacuzzi.", "Brochette d'Eddy !", "À point… voire trop."],
        [DeathCause.BuffCat] = ["Plié en deux par des abdos.", "Protéiné et expédié !", "Tablette de chocolat fatale.", "KO technique : pecs en acier."],
        [DeathCause.Laser] = ["Épilé au laser !", "Grillé à la pointeur-cat.", "Découpé en tranches fines.", "Miaou-zap !"],
        [DeathCause.Drowned] = ["Noyé !", "Il avait oublié sa bouée.", "Baignade non surveillée.", "Glou."],
        [DeathCause.Magic] = ["Abracada… boum.", "Lire la notice avant usage.", "Dosage approximatif.", "Magie : 1, barbare : 0."],
        [DeathCause.Crushed] = ["Fausse note !", "Aplati en do mineur.", "La musique, ça pèse."],
    };

    public static string Title => "GAME OVER";

    public static IReadOnlyList<string> For(DeathCause cause) => Lines[cause];

    public static string Pick(DeathCause cause, int seed)
    {
        var lines = Lines[cause];
        return lines[(int)((uint)seed % (uint)lines.Length)];
    }
}
