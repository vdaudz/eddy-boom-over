using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Magic;
using EddyBoomOver.Core.Player;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Dev;

/// <summary>Gameplay videos (use with --write-movie): the beach run and the magic showcase.</summary>
public partial class DevDirector
{
    private const float BatReach = 110f;

    /// <summary>The whole beach level with real inputs only: no teleport, no forced effect.</summary>
    private async Task BeachDemoRoute()
    {
        // 1. Beach: return the first grenade, hop over the dune.
        await RunTo(700f);
        await Duel(0);
        await RunTo(1000f);
        await Leap(1f, 1120f);
        await RunTo(1405f);

        // 2. Piers: wait for the octopus to go under.
        await Leap(1f, 1700f);
        await RunTo(1810f);
        await Until(() => Octo.Model.Phase == OctopusPhase.Sinking, 8f);
        await Until(() => Octo.Model.Phase == OctopusPhase.Submerged, 2f);
        await Leap(1f, 2060f);
        await RunTo(2150f);
        await Leap(1f, 2400f);
        await RunTo(2490f);
        await Leap(1f, 2780f);

        // 3. Islet, then the detour: rope, plank, floating rock, magic item.
        await RunTo(2950f);
        await Duel(1);
        await RunTo(3080f);
        await HoldUntil(Move(0f, -1f), () => P.Feet.Y < 1000f, 3f);
        await Until(P.IsOnFloor, 1f);
        await DoubleJumpTo(-1f, 2790f, 920f);
        await Seconds(0.15f);
        await DoubleJumpTo(-1f, 2520f, 840f);
        await HoldUntil(Move(-1f), () => _w.Magic.Held is not null, 1.5f);
        await Seconds(0.8f);
        await HoldUntil(Move(1f), () => P.IsOnFloor() && P.Feet.Y > 1490f, 3f);

        // 4. Oasis bridge, then the pyramid.
        await RunTo(4700f, 8f);
        await Duel(2);
        await UseMagic();
        await RunTo(4900f);
        await Leap(1f, 5020f);
        await RunTo(5160f);
        await Leap(1f, 5290f);

        // 5. Desert: defuse the cat, last duel, EXIT.
        await RunTo(6080f, 6f);
        await Until(() => !Cat(0).Model.IsArmed || CatDist(0) < 125f, 6f, React);
        await Seconds(0.8f);
        await RunTo(6320f);
        await Duel(3);
        await UseMagic();
        await UseMagic();
        await RunTo(7300f, 8f);
        await Seconds(3.5f);
        GD.Print($"[demo] complete={_w.IsComplete} hearts={_w.Lives.Lives} returns={_w.Tally.GrenadesReturned} feet={P.Feet}");
    }

    /// <summary>1-1 detour with real jumps, then one effect after the other. The effects are forced, not drawn.</summary>
    private async Task MagicReel()
    {
        await Seconds(0.5f);
        Teleport(740f, 1100f, -1);
        await Seconds(0.8f);
        Hold(JumpWhile(-1f));
        await Until(() => P.Feet.X <= 600f, 1.5f);
        Release();
        await Until(P.IsOnFloor, 1.5f);
        await Seconds(0.3f);
        await DoubleJumpTo(1f, 780f, 810f);
        await HoldUntil(Move(1f), () => _w.Magic.Held is not null, 1.5f);
        await Seconds(1.2f);

        foreach (var e in new[]
                 {
                     MagicEffect.Hex, MagicEffect.Monster, MagicEffect.Mini, MagicEffect.Feather, MagicEffect.Turbo,
                     MagicEffect.Dizzy, MagicEffect.Fireball, MagicEffect.GiantNote, MagicEffect.Boom,
                 })
        {
            Teleport(200f, 1500f, 1);
            await Seconds(0.6f);
            P.Visual.OnMagic(IsPotion(e) ? MagicItemKind.Potion : MagicItemKind.Wand);
            _w.ApplyMagic(e);
            if (IsPotion(e) && e != MagicEffect.Boom)
            {
                await Seconds(0.5f);
                await HoldUntil(Move(1f), () => P.Feet.X > 420f, 1f);
                if (e != MagicEffect.Dizzy) await Leap(1f, 620f); // dizzy: reversed controls
                await HoldUntil(Move(-1f), () => P.Feet.X < 350f, 1f);
            }
            else
            {
                await Seconds(1.6f);
            }

            await Alive();
            await Seconds(0.3f);
        }
    }

    // ----------------------------------------------------------------- a simple player

    /// <summary>What a player does whatever the plan: bat back a close grenade, defuse a close cat.</summary>
    private PlayerInput React(PlayerInput plan)
    {
        foreach (var g in _w.Nodes.Grenades)
        {
            if (g.Model.State != GrenadeState.Live) continue;
            var to = g.Model.Position - P.Center;
            if (to.Length() > 320f) continue;
            int side = to.X < 0f ? -1 : 1;
            return new(MoveX: P.Facing == side ? 0f : side, AttackPressed: to.Length() < BatReach);
        }

        foreach (var c in _w.Nodes.Cats)
            if (c.Model.IsArmed && NVec.Distance(c.Model.Position, P.Feet) < 125f) return DefuseIn;
        return plan;
    }

    private async Task<bool> Until(Func<bool> cond, float timeout, Func<PlayerInput, PlayerInput> react)
    {
        int frames = (int)(timeout * Engine.PhysicsTicksPerSecond);
        for (int i = 0; i < frames && !cond(); i++)
        {
            Hold(react(default));
            await Frames(1);
        }

        Release();
        return cond();
    }

    private async Task RunTo(float x, float timeout = 4f)
    {
        float dir = x > P.Feet.X ? 1f : -1f;
        if (!await Until(() => _w.IsComplete || (P.Feet.X - x) * dir >= 0f, timeout, _ => React(Move(dir)))) Lost($"run to {x}");
    }

    /// <summary>Full jump towards x, then waits for the landing.</summary>
    private async Task Leap(float dir, float x)
    {
        Hold(JumpWhile(dir), 0.35f);
        await Seconds(0.35f);
        if (!await HoldUntil(Move(dir), () => (P.Feet.X - x) * dir >= 0f, 1.5f)) Lost($"leap to {x}");
        if (!await Until(P.IsOnFloor, 1.5f)) Lost($"landing at {x}");
    }

    private async Task Duel(int i)
    {
        if (!await Until(() => !Grenadier(i).Model.IsActive, 12f, React)) Lost($"duel {i}");
        await Seconds(0.7f);
    }

    /// <summary>The real button and the real draw, whatever comes out.</summary>
    private async Task UseMagic()
    {
        if (_w.Magic.Held is null) return;
        Hold(new(MagicPressed: true), 0.05f);
        await Seconds(1.4f);
        GD.Print($"[demo] magic active={_w.Magic.Active} dead={_w.Lives.IsDead}");
        await Until(() => !_w.Lives.IsDead && _w.Magic.Active is null, 14f, React);
    }

    private static bool IsPotion(MagicEffect e) => MagicTable.For(MagicItemKind.Potion).Any(o => o.Effect == e);

    private void Lost(string step) => GD.PrintErr($"[demo] LOST at '{step}': feet={P.Feet} dead={_w.Lives.IsDead} cause={_w.Lives.LastCause}");
}
