using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Tips;
using EddyBoomOver.Game.UI;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.World;

/// <summary>First-encounter tips (spec 021): lists the enemies still in play and lets Core pick one.</summary>
public partial class GameWorld
{
	private readonly List<TipTarget> _tipTargets = new();

	public TipGuide Tips { get; private set; } = null!;
	public TipBubbleNode TipBubble { get; private set; } = null!;
	/// <summary>Off for the close-ups of the dev tools.</summary>
	public bool TipsEnabled { get; set; } = true;

	/// <summary>Dev captures: only this kind may open a tip.</summary>
	public TipSubject? OnlyTip { get; set; }

	private void SetupTips()
	{
		Tips = new TipGuide(_app?.SeenTips ?? new HashSet<TipSubject>());
		TipBubble = new TipBubbleNode(Tips);
		AddChild(TipBubble);
	}

	private void UpdateTips(float dt, bool alive)
	{
		if (!TipsEnabled) return;
		_tipTargets.Clear();
		// A kind already explained no longer needs its enemies listed, unless its bubble is still open.
		if (Wants(TipSubject.BombCat))
			foreach (var c in _n.Cats)
				if (c.Model.IsDangerousOnContact) _tipTargets.Add(new(TipSubject.BombCat, c.Id, c.Model.Bounds));
		if (Wants(TipSubject.BuffCat))
			foreach (var c in _n.BuffCats)
				if (c.Model.IsAlive) _tipTargets.Add(new(TipSubject.BuffCat, c.Id, c.Model.Bounds));
		if (Wants(TipSubject.Chomper))
			foreach (var c in _n.Chompers)
				if (c.Model.State != ChomperState.Destroyed) _tipTargets.Add(new(TipSubject.Chomper, c.Id, c.Model.Bounds));
		if (Wants(TipSubject.Grenadier))
			foreach (var g in _n.Grenadiers)
				if (g.Model.IsActive) _tipTargets.Add(new(TipSubject.Grenadier, g.Id, g.Model.Bounds));
		if (Wants(TipSubject.Octopus))
			for (int i = 0; i < _n.Octopuses.Count; i++)
			{
				var o = _n.Octopuses[i].Model;
				// Its full reach, not the current height: the bubble must not go up and down with it.
				var reach = Aabb.FromFeet(o.SurfaceCenter, new NVec(Octopus.Width, Octopus.Reach));
				_tipTargets.Add(new(TipSubject.Octopus, i, reach, o.Phase != OctopusPhase.Submerged));
			}
		if (_n.Boss is { Model.ShowHudBar: true } boss && Wants(TipSubject.Boss))
			_tipTargets.Add(new(TipSubject.Boss, 0, boss.Model.Bounds));

		var view = Aabb.FromCenter(CameraLogic.Position, CameraLogic.ViewSize);
		Tips.Update(dt, Player.Feet, alive, view, _tipTargets);
	}

	private bool Wants(TipSubject subject) =>
		(OnlyTip ?? subject) == subject && (Tips.Current == subject || !Tips.HasSeen(subject));
}
