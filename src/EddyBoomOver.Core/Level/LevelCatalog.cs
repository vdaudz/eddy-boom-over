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
    public const string HellId = "2-1";

    public static IReadOnlyList<MapNodeDef> MapNodes { get; } =
    [
        new(SwampId, "Le Marais de la Litière", "Monde 1 · Marais", new(0.14f, 0.78f), true, false, null),
        new("1-2", "La Passerelle Toxique", "Monde 1 · Marais", new(0.24f, 0.67f), false, false, SwampId),
        new("1-B", "Gueule-Plante", "Monde 1 · Château", new(0.11f, 0.52f), false, true, "1-2"),
        new("2-2", "Collines TNT", "Monde 2 · Cratères", new(0.56f, 0.76f), false, false, HellId),
        new("3-1", "L'Usine de Chats-Bombes", "Monde 3 · Usine", new(0.52f, 0.52f), false, false, "2-2"),
        new(HellId, "L'Enfer du Volcan", "Monde 4 · Enfer", new(0.82f, 0.40f), true, true, SwampId),
    ];

    public static IEnumerable<MapNodeDef> PlayableNodes => MapNodes.Where(n => n.IsPlayable);

    public static LevelLayout CreateLayout(string levelId) => levelId switch
    {
        SwampId => SwampSlice.Create(),
        HellId => HellLevel.Create(),
        _ => throw new ArgumentException($"Unknown level id: '{levelId}'", nameof(levelId)),
    };

    public static MapNodeDef? FindNode(string levelId) =>
        MapNodes.FirstOrDefault(n => n.Id == levelId) is { Id: not null } found ? found : null;
}
