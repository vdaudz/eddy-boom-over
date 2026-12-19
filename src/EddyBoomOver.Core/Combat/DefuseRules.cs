using System.Numerics;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Combat;

public enum DefuseResult { Success, NoKit, NoTarget }

/// <summary>Defusing a Chat-Bombe with pliers (CB-08).</summary>
public static class DefuseRules
{
    public static DefuseResult TryDefuse(Tally tally, IEnumerable<BombCat> cats, Vector2 playerFeet, out BombCat? target)
    {
        target = cats
            .Where(c => c.CanBeDefusedFrom(playerFeet))
            .OrderBy(c => Vector2.Distance(c.Position, playerFeet))
            .FirstOrDefault();

        if (target is null) return DefuseResult.NoTarget;
        if (!tally.TryConsumeKit())
        {
            return DefuseResult.NoKit;
        }

        target.Defuse();
        tally.RegisterDefuse();
        return DefuseResult.Success;
    }
}
