using EddyBoomOver.Core.Level;

namespace EddyBoomOver.Core.Progress;

public enum MapSelectResult { EnterLevel, Locked, ComingSoon }

/// <summary>Cursor and activation rules for the overworld map (spec 012, WM-05).</summary>
public sealed class WorldMapNavigator
{
    public IReadOnlyList<MapNodeDef> Nodes { get; } = LevelCatalog.MapNodes;
    public int SelectedIndex { get; private set; }
    public MapNodeDef SelectedNode => Nodes[SelectedIndex];

    public void Move(int delta)
    {
        if (Nodes.Count == 0) return;
        SelectedIndex = Math.Clamp(SelectedIndex + delta, 0, Nodes.Count - 1);
    }

    public bool SelectById(string levelId)
    {
        for (int i = 0; i < Nodes.Count; i++)
        {
            if (Nodes[i].Id == levelId)
            {
                SelectedIndex = i;
                return true;
            }
        }

        return false;
    }

    public MapSelectResult TryActivate(WorldProgress progress, out string? levelId)
    {
        var node = SelectedNode;
        if (!node.IsPlayable)
        {
            levelId = null;
            return MapSelectResult.ComingSoon;
        }

        if (!progress.IsUnlocked(node.Id))
        {
            levelId = null;
            return MapSelectResult.Locked;
        }

        levelId = node.Id;
        return MapSelectResult.EnterLevel;
    }
}
