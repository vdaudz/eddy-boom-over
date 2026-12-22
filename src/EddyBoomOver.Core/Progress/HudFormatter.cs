using EddyBoomOver.Core.Enemies;

namespace EddyBoomOver.Core.Progress;

/// <summary>HUD strings (CH-06).</summary>
public static class HudFormatter
{
    public static string Defuse(int done, int total) => $"DEFUSE: {done:00}/{total:00}";
    public static string Counter(int value, int total) => $"{value}/{total}";
    public static string Kits(int kits) => $"x{kits}";
    public static string Score(int score) => $"{score:000000}";

    /// <summary>Heart (cat head) states, left to right: true = full. Bonus lives add hearts beyond the max (PT-05).</summary>
    public static bool[] Hearts(int lives, int maxLives)
    {
        var hearts = new bool[Math.Max(lives, maxLives)];
        for (int i = 0; i < hearts.Length; i++) hearts[i] = i < lives;
        return hearts;
    }

    /// <summary>Boss fight instructions shown under the boss bar (PT-06).</summary>
    public static string BossHint(BossState state) => state switch
    {
        BossState.Active or BossState.Hurt => "FRAPPE UN MINI CHAT-BOMBE À LA BATTE VERS LE BOSS !",
        BossState.Vulnerable => "IL EST SONNÉ ! FONCE SUR LE BOUTON VERT DEFUSE !",
        _ => "",
    };
}
