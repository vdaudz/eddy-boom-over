using EddyBoomOver.Core.Fx;

namespace EddyBoomOver.Core.Timing;

/// <summary>
/// Physics tick rate (spec 011, PF-11 then PF-17). 60 Hz everywhere: the 120 Hz PC rate doubled the physics
/// cost and every per-tick effect for a latency gain that only matters once rendering keeps up.
/// <c>--physics-hz=N</c> still forces another rate.
/// </summary>
public static class TickRate
{
    public const int Pc = 60;
    public const int Pi = 60;
    public const int Min = 30;
    public const int Max = 240;

    /// <summary>Longest stretch of simulated time caught up in one rendered frame (s).</summary>
    public const float CatchUpSeconds = 1f / 15f;

    /// <summary><c>--physics-hz=N</c> (30..240) wins; otherwise 60 Hz (PF-17).</summary>
    public static int Select(IEnumerable<string> userArgs, FxQuality quality)
    {
        foreach (var a in userArgs)
        {
            const string prefix = "--physics-hz=";
            if (a.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(a.AsSpan(prefix.Length), out int hz) && hz is >= Min and <= Max)
                return hz;
        }

        return quality == FxQuality.Low ? Pi : Pc;
    }

    /// <summary>Max physics steps per rendered frame so that the catch-up budget stays ~66 ms.</summary>
    public static int MaxStepsPerFrame(int hz) => Math.Max(1, (int)MathF.Round(hz * CatchUpSeconds));
}
