namespace EddyBoomOver.Core.Progress;

/// <summary>HUD strings (CH-06).</summary>
public static class HudFormatter
{
    public static string Defuse(int done, int total) => $"DEFUSE: {done:00}/{total:00}";
    public static string Counter(int value, int total) => $"{value}/{total}";
    public static string Kits(int kits) => $"x{kits}";
    public static string Score(int score) => $"{score:000000}";

    /// <summary>Heart (cat head) states, left to right: true = full.</summary>
    public static bool[] Hearts(int lives, int maxLives)
    {
        var hearts = new bool[maxLives];
        for (int i = 0; i < maxLives; i++) hearts[i] = i < lives;
        return hearts;
    }
}
