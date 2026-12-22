namespace EddyBoomOver.Core.Level;

/// <summary>Playable levels, in order (spec 014, BL-05).</summary>
public static class LevelCatalog
{
    private const string Argument = "--level=";

    private static readonly (string Id, Func<LevelLayout> Create)[] Levels =
    [
        ("1-1", SwampSlice.Create),
        ("P-1", BeachOasis.Create),
    ];

    public static IReadOnlyList<string> Ids { get; } = Levels.Select(l => l.Id).ToArray();

    public static LevelLayout Create(string id) => Levels.First(l => l.Id == id).Create();

    public static bool IsLast(string id) => id == Ids[^1];

    /// <summary>Following level; the first one again after the last.</summary>
    public static string Next(string id) => Levels[(Array.FindIndex(Levels, l => l.Id == id) + 1) % Levels.Length].Id;

    /// <summary>Starting level: <c>--level=ID</c>, or the first one.</summary>
    public static string Select(IEnumerable<string> args)
    {
        string? id = args.LastOrDefault(a => a.StartsWith(Argument, StringComparison.Ordinal))?[Argument.Length..];
        return id is not null && Ids.Contains(id) ? id : Ids[0];
    }
}
