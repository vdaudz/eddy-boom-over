namespace EddyBoomOver.Core.Progress;

/// <summary>Collectibles and DEFUSE counter (spec 004). Survives deaths (CH-07).</summary>
public sealed class Tally
{
    public Tally(int goldenKittensTotal, int tacocatsTotal, int bombCatsTotal)
    {
        GoldenKittensTotal = goldenKittensTotal;
        TacocatsTotal = tacocatsTotal;
        BombCatsTotal = bombCatsTotal;
    }

    public int GoldenKittens { get; private set; }
    public int GoldenKittensTotal { get; }
    public int Tacocats { get; private set; }
    public int TacocatsTotal { get; }
    public int DefuseKits { get; private set; }
    public int Defused { get; private set; }
    public int BombCatsTotal { get; }

    public int Score => GoldenKittens * 10 + Tacocats * 100 + Defused * 50;

    public void CollectGoldenKitten() => GoldenKittens = Math.Min(GoldenKittens + 1, GoldenKittensTotal);
    public void CollectTacocat() => Tacocats = Math.Min(Tacocats + 1, TacocatsTotal);
    public void CollectDefuseKit() => DefuseKits++;

    public bool TryConsumeKit()
    {
        if (DefuseKits <= 0) return false;
        DefuseKits--;
        return true;
    }

    public void RegisterDefuse() => Defused = Math.Min(Defused + 1, BombCatsTotal);
}
