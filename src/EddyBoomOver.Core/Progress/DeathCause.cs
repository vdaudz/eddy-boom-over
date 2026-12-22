namespace EddyBoomOver.Core.Progress;

public enum DeathCause { Explosion, Toxic, Chomped, Octopus, Fall, Drowned, Magic, Crushed }

public static class DeathCauseExtensions
{
    /// <summary>Environmental deaths ignore respawn invulnerability (DR-03).</summary>
    public static bool IgnoresInvulnerability(this DeathCause cause) => cause is DeathCause.Toxic or DeathCause.Fall or DeathCause.Drowned;
}
