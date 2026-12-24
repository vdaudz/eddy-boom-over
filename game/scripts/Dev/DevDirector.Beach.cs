using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Magic;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Core.Tips;
using EddyBoomOver.Game.Actors;
using EddyBoomOver.Game.Audio;
using EddyBoomOver.Game.Input;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Dev;

/// <summary>Scenarios and captures for the magic items and the beach level (specs 016 to 018).</summary>
public partial class DevDirector
{
    private GrenadierNode Grenadier(int i) => _w.Nodes.Grenadiers[i];
    private GrenadeNode Grenade(int i) => _w.Nodes.Grenades[i];

    /// <summary>Runs on 1-1, after the combat scenarios and before the exit.</summary>
    private async Task CheckMagic()
    {
        await Alive();
        await Seconds(1.1f);

        // Real path: jump up from the ledge to the plank, then to the detour, and pick the item up.
        Teleport(740f, 1100f, -1);
        await Ticks60(3);
        Hold(JumpWhile(-1f));
        await Until(() => P.Feet.X <= 600f, 1.5f);
        Release();
        await Until(P.IsOnFloor, 1.5f);
        Check("MG-01 detour step reached by jumping", P.IsOnFloor() && MathF.Abs(P.Feet.Y - 970f) < 3f, $"feet={P.Feet}");
        await DoubleJumpTo(1f, 780f, 810f);
        await HoldUntil(Move(1f), () => _w.Magic.Held is not null, 1.5f);
        Check("MG-01 magic item picked up", _w.Nodes.Magic.IsCollected && _w.Magic.Held == _w.Nodes.Magic.Kind, $"held={_w.Magic.Held}");
        Check("MG-02 item is a potion or a wand", _w.Magic.Charges == (_w.Magic.Held == MagicItemKind.Potion ? 1 : 3), $"charges={_w.Magic.Charges}");

        // The button spends a charge (the random effect itself is covered by unit tests and the forced effects below).
        int before = _w.Magic.Charges;
        Hold(new(MagicPressed: true), 0.02f);
        await Until(() => _w.Magic.Charges < before, 0.5f);
        Check("MG-04 magic button spends a charge", _w.Magic.Charges == before - 1);
        Release();
        await Seconds(1.5f);
        await Alive();
        await Seconds(1.1f);

        // Monster: a blast at point-blank range does nothing.
        Teleport(300f, 1500f);
        _w.ApplyMagic(MagicEffect.Monster);
        Check("MG-08 monster survives explosions", !_w.Kill(DeathCause.Explosion) && !_w.Lives.IsDead);
        _w.ApplyMagic(MagicEffect.Mini);
        Check("MG-07 mini hurtbox", P.Hurtbox.Height < 50f, $"h={P.Hurtbox.Height}");

        // Giant note: stay under it.
        _w.ApplyMagic(MagicEffect.GiantNote);
        await Seconds(0.7f);
        Check("MG-11 the note warns first", !_w.Lives.IsDead);
        await Until(() => _w.Lives.IsDead, 1f);
        Check("MG-11 the note crushes", _w.Lives.LastCause == DeathCause.Crushed && _w.Magic.Active is null, $"cause={_w.Lives.LastCause}");
        await Alive();

        _w.ApplyMagic(MagicEffect.Recall);
        await Ticks60(1);
        Check("MG-03 recall goes back to the checkpoint", NVec.Distance(P.Feet, _w.Lives.RespawnPoint) < 10f, $"feet={P.Feet}");
    }

    private async Task DoubleJumpTo(float dir, float x, float surface)
    {
        Hold(JumpWhile(0f), 0.36f);
        await Seconds(0.36f);
        Hold(JumpWhile(dir), 0.06f);
        await Seconds(0.06f);
        Hold(new(MoveX: dir, JumpHeld: true));
        await Until(() => (P.Feet.X - x) * dir >= 0f, 1.5f);
        Release();
        await Until(() => P.IsOnFloor() && P.Feet.Y <= surface + 3f, 1.5f);
    }

    /// <summary>
    /// BL-05: real path through the world map. This director dies with its level; the one of the beach goes on.
    /// Only the tree is used after the first press: this node is already freed.
    /// </summary>
    private async Task GoToBeachFromMap()
    {
        await Seconds(1.2f);
        _resumeOnBeach = true;
        var tree = GetTree();
        await Press(tree, ActionNames.Jump);      // back to the map
        await Press(tree, ActionNames.MoveRight); // 1-1 -> P-1
        await Press(tree, ActionNames.Jump);
        for (int i = 0; i < 180 && _resumeOnBeach; i++) await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        if (!_resumeOnBeach) return;
        GD.PrintErr("[selftest] FAILED: BL-05 the beach did not start from the map");
        tree.Quit(1);
    }

    private static async Task Press(SceneTree tree, string action)
    {
        Godot.Input.ActionPress(action);
        for (int i = 0; i < 6; i++) await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        Godot.Input.ActionRelease(action);
        for (int i = 0; i < 30; i++) await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
    }

    private async Task BeachSelfTest()
    {
        Release();
        var l = _w.Layout;
        Check("BL-05 beach entered from the world map", l.Theme == LevelTheme.Beach && l.Id == "P-1", $"id={l.Id}");
        await Seconds(0.6f);
        Check("BL-02 spawn on floor", P.IsOnFloor());
        Check("AS-05 tips remembered in the next level", _w.Tips.HasSeen(TipSubject.BombCat));
        CheckBakedDecorAndSprites();
        await CheckActorClock();
        Check("AU-08 beach reggae music playing", AudioManager.Instance?.CurrentTrack == MusicTrackId.Beach && AudioManager.Instance.IsMusicPlaying,
            $"track={AudioManager.Instance?.CurrentTrack} playing={AudioManager.Instance?.IsMusicPlaying}");

        // Return to sender: wait for a grenade within reach and bat it back.
        var g0 = Grenadier(0);
        Teleport(700f, 1500f, 1);
        await Until(() => g0.Model.State == GrenadierState.Aiming, 4f);
        Check("GR-01 grenadier aims", g0.Model.State == GrenadierState.Aiming);
        await Until(() => Grenade(0).Model.State == GrenadeState.Live, 2f);
        await Until(() => NVec.Distance(Grenade(0).Model.Position, P.Center) < 110f, 2f);
        Hold(Attack, 0.05f);
        await Until(() => Grenade(0).Model.State == GrenadeState.Batted, 0.5f);
        Check("GR-04 bat returns the grenade", Grenade(0).Model.State == GrenadeState.Batted, $"state={Grenade(0).Model.State}");
        await Until(() => !g0.Model.IsActive, 2f);
        Check("GR-06 returned grenade destroys its thrower", g0.Model.State == GrenadierState.Destroyed && _w.Tally.GrenadesReturned == 1 && !_w.Lives.IsDead,
            $"state={g0.Model.State} returns={_w.Tally.GrenadesReturned}");

        // Standing still under a lob is lethal.
        Teleport(3050f, 1500f, 1);
        await Until(() => _w.Lives.IsDead, 6f);
        Check("GR-03 grenade explodes near the player", _w.Lives.LastCause == DeathCause.Explosion, $"cause={_w.Lives.LastCause}");
        await Alive();
        Check("GR-09 grenades cleared on respawn", !_w.Nodes.Grenades.Any(g => g.Model.IsLive));

        // Rope up the palm tree (detour), then the sea.
        Teleport(3080f, 1500f, 1);
        await HoldUntil(Move(0f, -1f), () => P.Feet.Y < 1000f, 3f);
        await Until(P.IsOnFloor, 1f);
        Check("MG-01 palm rope climbed", P.IsOnFloor() && P.Feet.Y < 1025f, $"feet={P.Feet}");
        await DoubleJumpTo(-1f, 2790f, 920f);
        Check("MG-01 plank above the islet reached", P.IsOnFloor() && MathF.Abs(P.Feet.Y - 920f) < 3f, $"feet={P.Feet}");
        await DoubleJumpTo(-1f, 2520f, 840f);
        await HoldUntil(Move(-1f), () => _w.Nodes.Magic.IsCollected, 1.5f);
        Check("MG-01 beach magic item picked up", _w.Magic.Held is not null, $"feet={P.Feet}");

        // Hex the grenadier of the islet.
        var g1 = Grenadier(1);
        Teleport(3200f, 1500f, 1);
        _w.ApplyMagic(MagicEffect.Hex);
        await Ticks60(2);
        Check("MG-10 hex turns the enemy into a prop", g1.Model.State == GrenadierState.Hexed && _w.GetChildren().OfType<HexedPropNode>().Any(), $"state={g1.Model.State}");

        // Monster rampage on the pyramid.
        var g2 = Grenadier(2);
        Teleport(g2.Model.Feet.X - 40f, g2.Model.Feet.Y, 1);
        _w.ApplyMagic(MagicEffect.Monster);
        await Ticks60(3);
        Check("MG-08 monster crushes a grenadier", g2.Model.State == GrenadierState.Destroyed);

        await Seconds(1.2f);
        Teleport(1560f, 1700f, 1); // still a monster: water kills anyway
        await Until(() => _w.Lives.IsDead, 2f);
        Check("BL-06 the sea drowns, even a monster", _w.Lives.LastCause == DeathCause.Drowned, $"cause={_w.Lives.LastCause}");
        await Alive();

        Teleport(l.Exit.X - 60f, l.Exit.Y);
        await Ticks60(5);
        Check("BL-03 beach exit completes level", _w.IsComplete);
        FinishSelfTest();
    }

    /// <summary>Hell level: its detour with real jumps, then the magic against a BuffCat.</summary>
    private async Task CheckHellMagic()
    {
        await Alive();
        Teleport(940f, 1080f, 1);
        await Ticks60(3);
        await DoubleJumpTo(1f, 1060f, 960f);
        Check("MG-01 hell step reached", P.IsOnFloor() && MathF.Abs(P.Feet.Y - 960f) < 3f, $"feet={P.Feet}");
        await DoubleJumpTo(1f, 1260f, 820f);
        await HoldUntil(Move(1f), () => _w.Magic.Held is not null, 1.5f);
        Check("MG-01 hell magic item picked up", _w.Nodes.Magic.IsCollected, $"feet={P.Feet}");

        var hexed = _w.Nodes.BuffCats[1];
        Teleport(hexed.Model.Position.X - 200f, hexed.Model.Position.Y, 1);
        foreach (var c in _w.Nodes.Cats) c.Model.Defuse(); // otherwise the nearest target may be a cat
        _w.ApplyMagic(MagicEffect.Hex);
        await Ticks60(2);
        Check("MG-10 hex works on a BuffCat", !hexed.Model.IsAlive && !hexed.Visible);

        var crushed = _w.Nodes.BuffCats[2];
        _w.ApplyMagic(MagicEffect.Monster);
        Teleport(crushed.Model.Position.X, crushed.Model.Position.Y, 1);
        await Ticks60(3);
        Check("MG-08 monster crushes a BuffCat", !crushed.Model.IsAlive && !_w.Lives.IsDead);
        await Until(() => _w.Magic.Active is null, 10f);
    }

    private void FinishSelfTest()
    {
        GD.Print($"[selftest] {_checks - _failures.Count}/{_checks} passed");
        if (_failures.Count > 0) GD.PrintErr($"[selftest] FAILED: {string.Join(", ", _failures)}");
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    /// <summary>Captures of the current level's magic (any level), then of the beach.</summary>
    private async Task MagicScreenshots(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        await Seconds(1f);
        bool beach = _w.Layout.Theme == LevelTheme.Beach;
        string prefix = beach ? "p1" : "s1";
        if (beach)
        {
            await Shot(dir, "p1-01-beach.png");
            var g0 = Grenadier(0);
            Teleport(700f, 1500f, 1);
            await Until(() => g0.Model.AimProgress > 0.8f, 4f);
            await Shot(dir, "p1-02-aim.png");
            await Until(() => Grenade(0).Model.IsLive && NVec.Distance(Grenade(0).Model.Position, P.Center) < 110f, 3f);
            Hold(Attack, 0.05f);
            await Until(() => Grenade(0).Model.State == GrenadeState.Batted, 0.5f);
            await Seconds(0.22f);
            await Shot(dir, "p1-03-return.png");
            await Until(() => !g0.Model.IsActive, 2f);
            await Seconds(0.2f);
            await Shot(dir, "p1-04-baom.png");
            await Alive();
            Teleport(1740f, 1400f, 1);
            await Until(() => Octo.Model.Phase == OctopusPhase.Up, 6f);
            await Seconds(0.2f);
            await Shot(dir, "p1-05-pier.png");
            Teleport(2790f, 920f, -1);
            await Seconds(0.4f);
            await Shot(dir, "p1-06-detour.png");
            Teleport(4100f, 1540f, 1);
            await Seconds(0.4f);
            await Shot(dir, "p1-07-oasis.png");
            Teleport(4900f, 1500f, 1);
            await Seconds(0.9f);
            await Shot(dir, "p1-08-pyramid.png");
            Teleport(6300f, 1500f, 1);
            await Seconds(0.3f);
            await Shot(dir, "p1-09-desert.png");
            await Alive();
            await Seconds(1.2f);
            Teleport(3150f, 1500f, 1);
        }
        else
        {
            bool hell = _w.Layout.Theme == LevelTheme.Hell;
            prefix = hell ? "h1" : prefix;
            Teleport(hell ? 1060f : 600f, hell ? 960f : 970f, hell ? 1 : -1);
            await Seconds(0.4f);
            await Shot(dir, $"{prefix}-01-detour.png");
            _w.ApplyMagic(MagicEffect.Monster);
            Teleport(500f, 1500f, 1);
        }

        await Seconds(0.3f);
        _w.Magic.Give(MagicItemKind.Wand);
        P.Visual.OnMagic(MagicItemKind.Wand);
        _w.ApplyMagic(MagicEffect.Hex);
        await Seconds(0.3f);
        await Shot(dir, $"{prefix}-10-hex.png");
        foreach (var e in new[] { MagicEffect.Monster, MagicEffect.Feather, MagicEffect.Dizzy, MagicEffect.Mini })
        {
            Teleport(beach ? 2850f : 300f, 1500f, 1);
            _w.ApplyMagic(e);
            await Seconds(1.1f);
            await Shot(dir, $"{prefix}-11-{e}.png");
        }

        _w.ApplyMagic(MagicEffect.GiantNote);
        await Seconds(1.12f);
        await Shot(dir, $"{prefix}-12-note.png");
        await Alive();
        Teleport(_w.Layout.Exit.X - 60f, _w.Layout.Exit.Y);
        await Seconds(1.6f);
        await Shot(dir, $"{prefix}-13-complete.png");
        GetTree().Quit();
    }
}
