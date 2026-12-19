namespace EddyBoomOver.Core.Fx;

/// <summary>Effect budgets (spec 007, VP-07): rich on PC, light on Raspberry Pi.</summary>
public sealed record FxQuality(string Name, int MaxParticles, float EmitScale, bool Glow, bool ScreenFlash)
{
    public static readonly FxQuality High = new("high", 700, 1f, true, true);
    public static readonly FxQuality Low = new("low", 180, 0.4f, false, false);

    /// <summary>Scales an emission count; a non-empty burst always keeps at least one particle.</summary>
    public int Scale(int count) => count <= 0 ? 0 : Math.Max(1, (int)MathF.Round(count * EmitScale));

    /// <summary><c>--fx=low|high</c> wins; otherwise ARM boards (Raspberry Pi) default to low.</summary>
    public static FxQuality Select(IEnumerable<string> userArgs, string architecture)
    {
        foreach (var a in userArgs)
        {
            if (a == "--fx=low") return Low;
            if (a == "--fx=high") return High;
        }

        return architecture.StartsWith("arm", StringComparison.OrdinalIgnoreCase) ? Low : High;
    }
}
