using System.Numerics;

namespace EddyBoomOver.Core.Level;

/// <summary>Node shown on the overworld progression map (spec 012, 01-world-map.jpg).</summary>
public readonly record struct MapNodeDef(
    string Id,
    string Name,
    string RegionName,
    Vector2 MapNormPos,
    bool IsPlayable,
    bool HasBoss,
    string? RequiredLevelId);

/// <summary>Registry of playable levels and coming-soon map milestones.</summary>
public static class LevelCatalog
{
    public const string SwampId = "1-1";
    public const string BeachId = "P-1";
    public const string HellId = "2-1";

    public static IReadOnlyList<MapNodeDef> MapNodes { get; } =
    [
        new(SwampId, "Le Marais de la Litière", "Monde 1 · Marais", new(0.175f, 0.59f), true, false, null),
        new(BeachId, "L'Oasis Explosive", "Escale · Plage", new(0.405f, 0.34f), true, false, SwampId),
        new(HellId, "L'Enfer du Volcan", "Monde 2 · Enfer", new(0.595f, 0.65f), true, true, SwampId),
        new("3-1", "Prochain Monde", "Monde 3 · À venir", new(0.845f, 0.48f), false, false, HellId),
    ];

    public static IEnumerable<MapNodeDef> PlayableNodes => MapNodes.Where(n => n.IsPlayable);

    public static LevelLayout CreateLayout(string levelId) => levelId switch
    {
        SwampId => SwampSlice.Create(),
        BeachId => BeachOasis.Create(),
        HellId => HellLevel.Create(),
        _ => throw new ArgumentException($"Unknown level id: '{levelId}'", nameof(levelId)),
    };

    public static MapNodeDef? FindNode(string levelId) =>
        MapNodes.FirstOrDefault(n => n.Id == levelId) is { Id: not null } found ? found : null;
}
