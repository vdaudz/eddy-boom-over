namespace EddyBoomOver.Core.Fx;

/// <summary>Atmospheric rendering budgets derived from <see cref="FxQuality"/> (spec 008, DA-05).</summary>
public sealed record AtmosphereQuality(
    int MistLayers,
    int SteamDensity,
    int FireflyCount,
    bool ForegroundSilhouettes,
    bool PaperGrain,
    bool Vignette,
    bool WaterReflections)
{
    public static readonly AtmosphereQuality High = new(
        MistLayers: 3,
        SteamDensity: 8,
        FireflyCount: 16,
        ForegroundSilhouettes: true,
        PaperGrain: true,
        Vignette: true,
        WaterReflections: true);

    public static readonly AtmosphereQuality Low = new(
        MistLayers: 1,
        SteamDensity: 2,
        FireflyCount: 0,
        ForegroundSilhouettes: false,
        PaperGrain: false,
        Vignette: false,
        WaterReflections: false);

    public static AtmosphereQuality From(FxQuality fx) =>
        !fx.Glow || string.Equals(fx.Name, "low", StringComparison.OrdinalIgnoreCase) ? Low : High;
}
