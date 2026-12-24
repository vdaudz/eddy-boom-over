using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Magic;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Game.Actors;
using EddyBoomOver.Game.Audio;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.World;

/// <summary>Magic items: pickup, draw and effects (spec 016).</summary>
public partial class GameWorld
{
    private const float FireballRadius = 170f;
    private const float FireballMinReach = 260f;
    private const float FireballMaxReach = 520f;

    private readonly List<GiantNoteNode> _notes = new();
    private MagicEffect? _lastActive;
    private int _hexCount;

    public MagicState Magic => Player.Magic;

    private void HandleMagic()
    {
        var item = _n.Magic;
        if (!item.IsCollected && Player.Center.DistanceTo(item.Home.ToNumerics()) <= MagicPickupNode.Radius)
        {
            item.Collect();
            Magic.Give(item.Kind);
            AudioManager.Sfx(SfxId.MagicPickup);
            Comic(item.Home + new Vector2(0f, -80f), item.Kind == MagicItemKind.Potion ? "POTION ?!" : "BAGUETTE ?!", MagicArt.Magenta, 48);
        }

        if (!Player.MagicRequested || Magic.Held is not { } kind) return;
        if (!Magic.TryUse(_rng.Randf(), out var effect)) return;
        Player.Visual.OnMagic(kind);
        if (kind == MagicItemKind.Potion)
        {
            Comic(Player.GlobalPosition + new Vector2(70f, -120f), "GLOP !", MagicArt.PotionGreen, 34);
            AudioManager.Sfx(SfxId.PotionDrink);
        }
        ApplyMagic(effect);
    }

    /// <summary>Applies an effect as if it had just been drawn. Timed ones only need their announcement here.</summary>
    internal void ApplyMagic(MagicEffect effect)
    {
        Magic.Begin(effect);
        AudioManager.Sfx(AudioEvents.ForMagic(effect));
        var at = Player.GlobalPosition;
        Comic(at + new Vector2(0f, -180f), MagicTable.Label(effect), MagicTable.IsLethal(effect) ? Palette.TntRed : MagicArt.Magenta, 50);
        _fx.Sparkle(at + new Vector2(0f, -60f), MagicArt.Magenta, 14);
        _fx.Smoke(at + new Vector2(0f, -50f), 5, 1.1f);

        switch (effect)
        {
            case MagicEffect.Boom or MagicEffect.Backfire:
                Kill(DeathCause.Magic);
                ApplyBlast(new Blast(Player.Center, FireballRadius), "POF… BOUM !", MagicArt.Magenta);
                break;
            case MagicEffect.Hex: CastHex(); break;
            case MagicEffect.Fireball: CastFireball(); break;
            case MagicEffect.GiantNote:
                var note = GiantNoteNode.Create(Player.Feet);
                _notes.Add(note);
                AddChild(note);
                break;
            case MagicEffect.Recall:
                TeleportPlayer(Lives.RespawnPoint);
                _fx.Sparkle(Player.GlobalPosition + new Vector2(0f, -50f), MagicArt.Magenta, 16);
                break;
            case MagicEffect.Heart:
                Lives.TryHeal();
                _fx.Hearts(at + new Vector2(0f, -110f), 6);
                break;
        }
    }

    private void CastHex()
    {
        var targets = EnemyTargets();
        int i = SpellTargeting.Nearest(Player.Feet, Player.Facing, targets.ConvertAll(t => t.Feet));
        if (i < 0)
        {
            Comic(Player.GlobalPosition + new Vector2(Player.Facing * 90f, -90f), "PSCHITT…", Palette.White, 34);
            return;
        }

        var (feet, hex) = targets[i];
        hex();
        AddChild(HexedPropNode.Create(feet.ToGodot(), _hexCount++));
        _fx.Smoke(feet.ToGodot() + new Vector2(0f, -40f), 10, 1.5f);
        _fx.Sparkle(feet.ToGodot() + new Vector2(0f, -40f), MagicArt.Magenta, 16);
        Comic(feet.ToGodot() + new Vector2(0f, -130f), "POF !", Palette.White, 52);
    }

    private void CastFireball()
    {
        var targets = EnemyTargets();
        int i = SpellTargeting.Nearest(Player.Feet, Player.Facing, targets.ConvertAll(t => t.Feet));
        var center = Player.Center;
        float reach = i < 0 ? FireballMaxReach : Math.Max(FireballMinReach, MathF.Abs(targets[i].Feet.X - center.X));
        var at = new NVec(center.X + Player.Facing * reach, i < 0 ? center.Y : targets[i].Feet.Y - 40f);
        for (int k = 1; k <= 8; k++)
            _fx.FireTrail(center.ToGodot().Lerp(at.ToGodot(), k / 9f), new Vector2(Player.Facing * 500f, -40f), 3, 1, 1);
        ApplyBlast(new Blast(at, FireballRadius), "FWOUSH !", Palette.Fire);
    }

    /// <summary>Enemies a spell can target, with what turns each into a harmless prop (MG-10).</summary>
    private List<(NVec Feet, Action Hex)> EnemyTargets()
    {
        var list = new List<(NVec, Action)>();
        foreach (var cat in _n.Cats)
            if (cat.Model.IsArmed) list.Add((cat.Model.Position, () => cat.Model.Hex()));
        foreach (var g in _n.Grenadiers)
            if (g.Model.IsActive) list.Add((g.Model.Feet, () => g.Model.Hex()));
        foreach (var ch in _n.Chompers)
            if (ch.Model.State != ChomperState.Destroyed) list.Add((ch.Position.ToNumerics(), () => { ch.Model.Destroy(); ch.Visible = false; }));
        foreach (var bc in _n.BuffCats)
            if (bc.Model.IsAlive) list.Add((bc.Model.Position, () => { bc.Model.DefeatByBlast(); bc.Visible = false; }));
        return list;
    }

    /// <summary>Potion timer, falling notes and monster rampage; runs even while the hero is dead.</summary>
    private void UpdateMagic(float dt, bool alive)
    {
        if (alive) Magic.Update(dt);
        Player.Motor.Modifiers = Magic.Modifiers;
        if (_lastActive is not null && Magic.Active is null && alive)
        {
            _fx.Smoke(Player.GlobalPosition + new Vector2(0f, -50f), 8, 1.2f);
            Comic(Player.GlobalPosition + new Vector2(0f, -140f), "POF !", Palette.White, 38);
            AudioManager.Sfx(SfxId.MagicWearOff);
        }

        _lastActive = Magic.Active;

        for (int i = _notes.Count - 1; i >= 0; i--)
        {
            var note = _notes[i];
            if (note.Model.Update(dt)) CrushUnder(note);
            if (!note.Model.IsOver) continue;
            note.QueueFree();
            _notes.RemoveAt(i);
        }

        if (alive && Magic.IsMonster) Rampage();
    }

    private void CrushUnder(GiantNoteNode note)
    {
        var zone = note.Model.CrushZone;
        Comic(note.Position + new Vector2(0f, -250f), "SPROTCH !", Palette.TntRed, 60);
        AudioManager.Sfx(SfxId.GiantNoteCrush);
        _fx.LandPuff(note.Position, 1f);
        _fx.Dust(note.Position, 14);
        Shake(0.8f, 0.05f);
        foreach (var cat in _n.Cats) if (cat.Model.IsArmed && zone.Overlaps(cat.Model.Bounds)) cat.Model.Explode();
        foreach (var g in _n.Grenadiers) if (zone.Overlaps(g.Model.Bounds)) DestroyGrenadier(g);
        foreach (var ch in _n.Chompers) if (zone.Overlaps(ch.Model.Bounds)) ch.Model.Destroy();
        foreach (var bc in _n.BuffCats) if (zone.Overlaps(bc.Model.Bounds)) bc.Model.DefeatByBlast();
        foreach (var t in _n.Tnts) if (zone.Overlaps(t.Model.Bounds)) t.Model.CatchBlast();
        if (!IsComplete && zone.Overlaps(Player.Hurtbox)) Kill(DeathCause.Crushed);
    }

    /// <summary>MG-08: the monster squashes what it touches.</summary>
    private void Rampage()
    {
        var body = Player.Hurtbox.Inflate(24f);
        foreach (var g in _n.Grenadiers)
        {
            if (!g.Model.IsActive || !body.Overlaps(g.Model.Bounds)) continue;
            DestroyGrenadier(g);
            Comic(g.Position + new Vector2(0f, -140f), "CRUNCH !", Palette.TntRed, 54);
            AudioManager.Sfx(SfxId.MonsterCrunch);
            Shake(0.5f, 0.06f);
        }

        foreach (var ch in _n.Chompers)
        {
            if (ch.Model.State == ChomperState.Destroyed || !body.Overlaps(ch.Model.Bounds)) continue;
            ch.Model.Destroy();
            Comic(ch.Position + new Vector2(0f, -140f), "CRUNCH !", Palette.TntRed, 54);
            AudioManager.Sfx(SfxId.MonsterCrunch);
            Shake(0.5f, 0.06f);
        }

        foreach (var bc in _n.BuffCats)
        {
            if (!body.Overlaps(bc.Model.Bounds) || !bc.Model.DefeatByBlast()) continue;
            Comic(bc.GlobalPosition + new Vector2(0f, -155f), "CRUNCH !", Palette.TntRed, 54);
            AudioManager.Sfx(SfxId.MonsterCrunch);
            Shake(0.5f, 0.06f);
        }

        foreach (var cat in _n.Cats)
            if (cat.Model.IsDangerousOnContact && body.Overlaps(cat.Model.Bounds)) cat.Model.Explode();
    }
}
