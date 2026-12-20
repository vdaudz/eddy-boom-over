namespace EddyBoomOver.Core.Fx;

/// <summary>
/// Painterly rendering style parameters derived from <see cref="FxQuality"/> (spec 010, PR-03).
/// High enables world-anchored GLSL painterly/water shaders and ink hatching; Low disables them for Raspberry Pi.
/// </summary>
public sealed record PainterlyStyle(
    float CharacterOutline,
    float PropOutline,
    float MasonryOutline,
    float PickupOutline,
    float ShaderGrainStrength,
    bool WaterShaderEnabled,
    bool HatchingEnabled,
    float WalkwayBackDepth,
    float WalkwayFrontDepth)
{
    public static readonly PainterlyStyle High = new(
        CharacterOutline: 2.5f,
        PropOutline: 2.1f,
        MasonryOutline: 1.6f,
        PickupOutline: 1.9f,
        ShaderGrainStrength: 0.14f,
        WaterShaderEnabled: true,
        HatchingEnabled: true,
        WalkwayBackDepth: 12f,
        WalkwayFrontDepth: 18f);

    public static readonly PainterlyStyle Low = new(
        CharacterOutline: 2.6f,
        PropOutline: 2.2f,
        MasonryOutline: 1.8f,
        PickupOutline: 2.0f,
        ShaderGrainStrength: 0f,
        WaterShaderEnabled: false,
        HatchingEnabled: false,
        WalkwayBackDepth: 10f,
        WalkwayFrontDepth: 16f);

    public static PainterlyStyle From(FxQuality fx) =>
        !fx.Glow || string.Equals(fx.Name, "low", StringComparison.OrdinalIgnoreCase) ? Low : High;
}
