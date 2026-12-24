using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tips;

/// <summary>An enemy of the level that is still a threat this tick.</summary>
/// <param name="Id">Tells apart enemies of the same kind.</param>
/// <param name="Revealed">False while it hides: it cannot open a tip, but keeps one already open (AS-06).</param>
public readonly record struct TipTarget(TipSubject Subject, int Id, Aabb Bounds, bool Revealed = true);

/// <summary>Decides which first-encounter tip is shown, one at a time (spec 020). No allocation per tick.</summary>
public sealed class TipGuide
{
    public const float EncounterRange = 900f;
    public const float Duration = 6f;
    /// <summary>A tip cut short before this comes back at the next encounter (AS-03).</summary>
    public const float ReadTime = 2f;
    /// <summary>Pause between two tips.</summary>
    public const float Gap = 0.4f;

    private readonly HashSet<TipSubject> _seen;
    private float _gap;

    /// <param name="seen">Shared by every level until the game is closed (AS-05).</param>
    public TipGuide(HashSet<TipSubject> seen) => _seen = seen;

    public TipSubject? Current { get; private set; }
    /// <summary>Enemy the current (or last) tip is attached to.</summary>
    public TipTarget Target { get; private set; }
    public float ShownFor { get; private set; }

    public bool HasSeen(TipSubject subject) => _seen.Contains(subject);

    public void Update(float dt, Vector2 playerFeet, bool playerAlive, Aabb view, IReadOnlyList<TipTarget> targets)
    {
        if (Current is null)
        {
            _gap = MathF.Max(0f, _gap - dt);
            if (playerAlive && _gap <= 0f) TryOpen(playerFeet, view, targets);
            return;
        }

        ShownFor += dt;
        if (ShownFor >= ReadTime) _seen.Add(Target.Subject);
        if (!playerAlive || ShownFor >= Duration || !Follow(view, targets)) Close();
    }

    private void TryOpen(Vector2 playerFeet, Aabb view, IReadOnlyList<TipTarget> targets)
    {
        float best = float.MaxValue;
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (!t.Revealed || _seen.Contains(t.Subject) || !view.Contains(t.Bounds.Center)) continue;
            float d = t.Bounds.DistanceTo(playerFeet);
            if (d >= best || (d > EncounterRange && t.Subject != TipSubject.Boss)) continue;
            best = d;
            Target = t;
            Current = t.Subject;
            ShownFor = 0f;
        }
    }

    private bool Follow(Aabb view, IReadOnlyList<TipTarget> targets)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (t.Subject != Target.Subject || t.Id != Target.Id) continue;
            Target = t;
            return t.Bounds.Overlaps(view);
        }

        return false;
    }

    private void Close()
    {
        Current = null;
        _gap = Gap;
    }
}
