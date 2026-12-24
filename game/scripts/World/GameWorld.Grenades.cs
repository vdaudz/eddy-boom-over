using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Magic;
using EddyBoomOver.Game.Actors;
using EddyBoomOver.Game.Audio;
using EddyBoomOver.Game.Render;
using Godot;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.World;

/// <summary>Grenadiers and their returnable grenades (spec 017).</summary>
public partial class GameWorld
{
    private readonly List<NVec> _throwers = new();

    private void TickGrenadiers(float dt, NVec playerFeet, bool alive)
    {
        for (int i = 0; i < _n.Grenadiers.Count; i++)
        {
            var grenadier = _n.Grenadiers[i];
            var grenade = _n.Grenades[i];
            grenade.Tick(dt);
            if (grenadier.Tick(dt, playerFeet, alive, !grenade.Model.IsLive) != GrenadierEvent.Throw) continue;
            grenade.Throw(grenadier.Model.Hand, grenadier.Model.LaunchVelocity(playerFeet));
            Comic(grenadier.Position + new Vector2(0f, -170f), "BLORK !", grenadier.Skin.Lightened(0.3f), 38);
            AudioManager.Sfx(SfxId.GrenadeThrow);
        }
    }

    private void SwingAtGrenades(SwingAction swing, Aabb box)
    {
        foreach (var g in _n.Grenades)
        {
            if (g.Model.State != GrenadeState.Live || !box.Overlaps(g.Model.Bounds) || !swing.RegisterHit(g.Id)) continue;
            g.Bat(Player.Facing, AimAssist(g.Model.Position, Player.Facing));
            Comic(g.GlobalPosition + new Vector2(0f, -60f), "POC !", Palette.Explosion, 54);
            AudioManager.Sfx(SfxId.BatWhack);
            _fx.Impact(g.GlobalPosition, new Vector2(Player.Facing, -0.5f), Palette.SparkHot, 1.1f);
            Shake(0.45f, 0.07f);
        }

        foreach (var g in _n.Grenadiers)
        {
            if (!g.Model.IsActive || !box.Overlaps(g.Model.Bounds) || !swing.RegisterHit(g.Id)) continue;
            g.Model.Stun();
            Comic(g.Position + new Vector2(0f, -150f), "BOÏNK !", Palette.White, 48);
            AudioManager.Sfx(SfxId.BatBonk);
            _fx.Impact(g.Position + new Vector2(-Player.Facing * 26f, -60f), new Vector2(Player.Facing, -0.6f), g.Skin, 1f);
            Shake(0.4f, 0.06f);
        }
    }

    /// <summary>GR-05: chest of the nearest grenadier ahead, or null.</summary>
    private NVec? AimAssist(NVec from, int direction)
    {
        _throwers.Clear();
        foreach (var g in _n.Grenadiers) if (g.Model.IsActive) _throwers.Add(g.Model.Bounds.Center);
        int best = -1;
        for (int i = 0; i < _throwers.Count; i++)
            if ((_throwers[i].X - from.X) * direction > 0f && (best < 0 || _throwers[i].DistanceTo(from) < _throwers[best].DistanceTo(from))) best = i;
        return best < 0 ? null : _throwers[best];
    }

    private void HandleGrenades()
    {
        foreach (var g in _n.Grenades)
        {
            if (!g.Model.IsLive) continue;
            var b = g.Model.Bounds;
            if (Touches(b)) g.Model.NotifyImpact();
            bool wet = false;
            foreach (var pit in Layout.ToxicPits) wet |= pit.Rect.Contains(g.Model.Position);
            if (!wet && g.Model.Position.Y <= Layout.KillY) continue;
            if (wet)
            {
                Splash(g.GlobalPosition, 10);
                AudioManager.Sfx(SfxId.Splash);
            }
            g.Clear();
        }
    }

    private bool Touches(Aabb b)
    {
        foreach (var e in _n.Grenadiers) if (e.Model.IsActive && b.Overlaps(e.Model.Bounds)) return true;
        foreach (var t in _n.Tnts) if (t.Model.State != TntState.Exploded && b.Overlaps(t.Model.Bounds)) return true;
        foreach (var c in _n.Cats) if (c.Model.IsDangerousOnContact && b.Overlaps(c.Model.Bounds)) return true;
        return false;
    }

    private bool ResolveGrenadeBlasts()
    {
        bool any = false;
        foreach (var g in _n.Grenades)
        {
            if (g.Model.State != GrenadeState.Exploded) continue;
            bool returned = g.WasReturned;
            var blast = new Blast(g.Model.Position, Grenade.BlastRadius);
            g.Clear();
            if (returned)
            {
                foreach (var e in _n.Grenadiers)
                {
                    if (!e.Model.IsActive || !blast.Hits(e.Model.Bounds)) continue;
                    Tally.RegisterReturn();
                    Comic(e.Position + new Vector2(0f, -210f), "RETOUR À L'ENVOYEUR !", Palette.Gold, 46);
                    AudioManager.Sfx(SfxId.ReturnToSender);
                }
            }

            ApplyBlast(blast, "BAOM !", new Color("6d7a35"));
            any = true;
        }

        return any;
    }

    private void DestroyGrenadier(GrenadierNode g)
    {
        if (!g.Model.Destroy()) return;
        var at = g.Position + new Vector2(0f, -50f);
        _fx.Impact(at, new Vector2(0f, -1f), g.Skin, 1.3f);
        _fx.Drops(at, g.Skin, 12, 1.1f);
        _fx.Smoke(at, 5, 1.2f);
    }

    /// <summary>Liquid drops in the colours of the level (acid, lava or sea).</summary>
    private void Splash(Vector2 at, int count)
    {
        var (liquid, foam) = Liquid.Of(Layout.Theme);
        _fx.Drops(at, liquid, count, 1f);
        _fx.Drops(at, foam, count / 2, 0.7f);
        _fx.Ring(at, 20f, 110f, foam, 8f, 0.35f);
    }

    private void ResetGrenadiers()
    {
        foreach (var g in _n.Grenades) g.Clear();
        foreach (var g in _n.Grenadiers) g.Model.ResetAfterRespawn();
    }
}
