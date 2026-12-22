using System.Text.Json;
using EddyBoomOver.Core.Level;

namespace EddyBoomOver.Core.Progress;

/// <summary>Best saved performance for a single playable level (spec 012).</summary>
public sealed record LevelRecord(
    bool Completed = false,
    int BestKittens = 0,
    int TotalKittens = 0,
    int BestTacocats = 0,
    int TotalTacocats = 0,
    int BestDefused = 0,
    int TotalBombCats = 0,
    int BestScore = 0,
    float BestTime = 0f);

/// <summary>Pure-C# progression state and JSON persistence for the world map (spec 012).</summary>
public sealed class WorldProgress
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly Dictionary<string, LevelRecord> _records = new();

    public WorldProgress(bool unlockAll = false)
    {
        UnlockAll = unlockAll;
        SeedTotals();
    }

    public bool UnlockAll { get; }

    public int TotalKittensCollected => _records.Values.Sum(r => r.BestKittens);
    public int TotalKittensAll => _records.Values.Sum(r => r.TotalKittens);
    public int TotalTacocatsCollected => _records.Values.Sum(r => r.BestTacocats);
    public int TotalTacocatsAll => _records.Values.Sum(r => r.TotalTacocats);
    public int TotalDefused => _records.Values.Sum(r => r.BestDefused);
    public int TotalBombCatsAll => _records.Values.Sum(r => r.TotalBombCats);

    private void SeedTotals()
    {
        foreach (var node in LevelCatalog.PlayableNodes)
        {
            var layout = LevelCatalog.CreateLayout(node.Id);
            _records[node.Id] = new LevelRecord(
                Completed: false,
                TotalKittens: layout.PickupsOf(PickupKind.GoldenKitten).Count(),
                TotalTacocats: layout.PickupsOf(PickupKind.Tacocat).Count(),
                TotalBombCats: layout.BombCats.Count);
        }
    }

    public LevelRecord GetRecord(string levelId) =>
        _records.TryGetValue(levelId, out var r) ? r : new LevelRecord();

    public bool IsUnlocked(string levelId)
    {
        var node = LevelCatalog.FindNode(levelId);
        if (node is null || !node.Value.IsPlayable) return false;
        if (UnlockAll || node.Value.RequiredLevelId is null) return true;
        return GetRecord(node.Value.RequiredLevelId).Completed;
    }

    /// <summary>
    /// Records a level completion, merging best stats without regression.
    /// Returns true if completing this level newly unlocked another playable level.
    /// </summary>
    public bool RecordCompletion(string levelId, Tally tally, float completionTime)
    {
        var previouslyUnlocked = LevelCatalog.PlayableNodes
            .Where(n => IsUnlocked(n.Id))
            .Select(n => n.Id)
            .ToHashSet();

        var cur = GetRecord(levelId);
        float bestTime = cur.BestTime <= 0f ? completionTime : MathF.Min(cur.BestTime, completionTime);
        _records[levelId] = cur with
        {
            Completed = true,
            BestKittens = Math.Max(cur.BestKittens, tally.GoldenKittens),
            BestTacocats = Math.Max(cur.BestTacocats, tally.Tacocats),
            BestDefused = Math.Max(cur.BestDefused, tally.Defused),
            BestScore = Math.Max(cur.BestScore, tally.Score),
            BestTime = bestTime,
        };

        return LevelCatalog.PlayableNodes.Any(n => IsUnlocked(n.Id) && !previouslyUnlocked.Contains(n.Id));
    }

    public string ToJson() => JsonSerializer.Serialize(_records, JsonOptions);

    public static WorldProgress FromJson(string? json, bool unlockAll = false)
    {
        var progress = new WorldProgress(unlockAll);
        if (string.IsNullOrWhiteSpace(json)) return progress;

        try
        {
            var loaded = JsonSerializer.Deserialize<Dictionary<string, LevelRecord>>(json);
            if (loaded is null) return progress;
            foreach (var (id, rec) in loaded)
            {
                if (!progress._records.TryGetValue(id, out var seeded)) continue;
                progress._records[id] = seeded with
                {
                    Completed = rec.Completed,
                    BestKittens = Math.Clamp(rec.BestKittens, 0, seeded.TotalKittens),
                    BestTacocats = Math.Clamp(rec.BestTacocats, 0, seeded.TotalTacocats),
                    BestDefused = Math.Clamp(rec.BestDefused, 0, seeded.TotalBombCats),
                    BestScore = Math.Max(0, rec.BestScore),
                    BestTime = MathF.Max(0f, rec.BestTime),
                };
            }
        }
        catch (JsonException)
        {
            // Ignore corrupt save data and fall back to fresh progression.
        }

        return progress;
    }
}
