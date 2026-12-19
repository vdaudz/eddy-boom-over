using EddyBoomOver.Core.Camera;
using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Geometry;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;
using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Game.Actors;
using EddyBoomOver.Game.Dev;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.UI;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.World;

/// <summary>
/// Root of the vertical slice: builds the level, drives every actor in a fixed order each physics
/// frame and resolves interactions with Core rules (AABB + blasts). Specs 002–005.
/// </summary>
public partial class GameWorld : Node2D
{
    private LevelNodes _n = null!;
    private Camera2D _camera = null!;
    private Node2D _fxLayer = null!;
    private readonly HoldCombo _quitCombo = new(1.0f);
    private float _shake;
    private int _gagSeed;
    private readonly RandomNumberGenerator _rng = new();

    public LevelLayout Layout { get; private set; } = null!;
    public PlayerNode Player { get; private set; } = null!;
    public LifeSystem Lives { get; private set; } = null!;
    public Tally Tally { get; private set; } = null!;
    public LevelProgress Progress { get; private set; } = null!;
    public CameraFollow CameraLogic { get; private set; } = null!;
    public LevelNodes Nodes => _n;
    public bool IsComplete { get; private set; }
    public float CompleteFor { get; private set; }
    public float CompletionTime { get; private set; }
    public float ElapsedTime { get; private set; }
    public string? CurrentGag { get; private set; }
    public float QuitProgress => _quitCombo.Progress;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Pausable;
        _rng.Randomize();
        Layout = SwampSlice.Create();

        AddChild(new BackgroundNode { Name = "Background" });
        _n = LevelBuilder.Build(this, Layout);

        Player = new PlayerNode { Position = Layout.PlayerSpawn.ToGodot() };
        AddChild(Player);

        _fxLayer = new Node2D { Name = "Fx", ZIndex = 8 };
        AddChild(_fxLayer);

        Lives = new LifeSystem(Layout.PlayerSpawn);
        Tally = new Tally(
            Layout.PickupsOf(PickupKind.GoldenKitten).Count(),
            Layout.PickupsOf(PickupKind.Tacocat).Count(),
            Layout.BombCats.Count);
        Progress = new LevelProgress(Layout.PlayerSpawn.X, Layout.Exit.X);

        _camera = new Camera2D { Zoom = new Vector2(CameraFollow.Zoom, CameraFollow.Zoom), Name = "Camera" };
        AddChild(_camera);
        _camera.MakeCurrent();
        CameraLogic = new CameraFollow(Layout.Bounds, GetViewport().GetVisibleRect().Size.ToNumerics());
        CameraLogic.Snap(Player.Center, 1);
        _camera.Position = CameraLogic.Position.ToGodot();

        AddChild(new Hud(this));
        AddChild(new GameFlow(this));
        DevDirector.AttachIfRequested(this);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        ElapsedTime += dt;

        switch (Lives.Update(dt))
        {
            case LifeEvent.Respawned:
                RespawnPlayer();
                break;
            case LifeEvent.GameOver:
                GetTree().ReloadCurrentScene();
                return;
        }

        bool alive = !Lives.IsDead && !IsComplete;
        Player.Visual.Invulnerable = Lives.IsInvulnerable;
        var feet = Player.Feet;

        foreach (var cat in _n.Cats)
        {
            if (cat.Tick(dt, feet, alive) == BombCatEvent.FuseLit)
                Comic(cat.GlobalPosition + new Vector2(0f, -110f), "MIAOU ?!", Palette.Spark, 36);
        }

        foreach (var c in _n.Chompers) c.Tick(dt);
        foreach (var o in _n.Octopuses) o.Tick(dt);
        foreach (var t in _n.Tnts) t.Tick(dt);

        Player.Tick(dt, CanClimb(Player.Center));

        if (alive)
        {
            HandleSwing();
            HandleDefuse();
            HandleHazards();
            HandlePickups();
            HandleCheckpoints();
            HandleExit();
        }

        HandleFlyingCats();
        ResolveBlasts();

        if (IsComplete) CompleteFor += dt;
        Progress.Update(Player.Feet.X);
        UpdateCamera(dt);
    }

    // ---------------------------------------------------------------- player actions

    private void HandleSwing()
    {
        var swing = Player.Swing;
        if (!swing.IsHitboxActive) return;
        var box = SwingAction.Hitbox(Player.Feet, Player.Facing);

        foreach (var cat in _n.Cats)
        {
            if (cat.Model.IsDangerousOnContact && box.Overlaps(cat.Model.Bounds) && swing.RegisterHit(cat.Id))
            {
                cat.Bat(Player.Facing);
                Comic(cat.GlobalPosition + new Vector2(0f, -90f), "WHACK !", Palette.White, 52);
                Shake(6f);
            }
        }

        foreach (var tnt in _n.Tnts)
        {
            if (tnt.Model.State == TntState.Idle && box.Overlaps(tnt.Model.Bounds) && swing.RegisterHit(tnt.Id))
            {
                tnt.Model.Hit();
                Comic(tnt.GlobalPosition + new Vector2(0f, -110f), "TIC… TAC…", Palette.TntRed, 40);
            }
        }

        foreach (var ch in _n.Chompers)
        {
            var m = ch.Model;
            if (m.State != ChomperState.Destroyed && (box.Overlaps(m.Bounds) || box.Overlaps(m.BiteZone)) && swing.RegisterHit(ch.Id))
            {
                m.Stun();
                Comic(ch.GlobalPosition + new Vector2(0f, -150f), "BONK !", Palette.White, 48);
                Shake(4f);
            }
        }
    }

    private void HandleDefuse()
    {
        if (!Player.DefuseRequested) return;
        var result = DefuseRules.TryDefuse(Tally, _n.Cats.Select(c => c.Model), Player.Feet, out var target);
        switch (result)
        {
            case DefuseResult.Success:
                Player.StartDefuse();
                var node = _n.Cats.First(c => c.Model == target);
                Comic(node.GlobalPosition + new Vector2(0f, -110f), "SNIP ! DEFUSE !", Palette.Lettuce, 46);
                break;
            case DefuseResult.NoKit:
                Comic(Player.GlobalPosition + new Vector2(0f, -150f), "PAS DE PINCE !", Palette.TntRed, 38);
                break;
        }
    }

    private void HandleHazards()
    {
        var hurt = Player.Hurtbox;
        var feet = Player.Feet;

        foreach (var cat in _n.Cats)
        {
            if (cat.Model.IsDangerousOnContact && !Lives.IsInvulnerable && hurt.Overlaps(cat.Model.Bounds))
                cat.Model.Explode(); // the blast does the killing
        }

        foreach (var ch in _n.Chompers)
            if (ch.Model.IsLethal && hurt.Overlaps(ch.Model.BiteZone)) Kill(DeathCause.Chomped);

        foreach (var o in _n.Octopuses)
            if (o.Model.IsLethal && hurt.Overlaps(o.Model.GrabZone)) Kill(DeathCause.Octopus);

        foreach (var pit in Layout.ToxicPits)
            if (pit.Rect.ContainsX(feet.X) && feet.Y > pit.SurfaceY + 12f) Kill(DeathCause.Toxic);

        if (feet.Y > Layout.KillY) Kill(DeathCause.Fall);
    }

    private void HandlePickups()
    {
        var center = Player.Center;
        foreach (var p in _n.Pickups)
        {
            if (p.IsCollected || center.DistanceTo(p.Home.ToNumerics()) > p.Radius) continue;
            p.Collect();
            switch (p.Kind)
            {
                case PickupKind.GoldenKitten:
                    Tally.CollectGoldenKitten();
                    break;
                case PickupKind.Tacocat:
                    Tally.CollectTacocat();
                    Comic(p.Home + new Vector2(0f, -60f), "TACOCAT !", Palette.Taco, 44);
                    break;
                case PickupKind.DefuseKit:
                    Tally.CollectDefuseKit();
                    Comic(p.Home + new Vector2(0f, -60f), "+1 PINCE", Palette.Lettuce, 40);
                    break;
            }
        }
    }

    private void HandleCheckpoints()
    {
        var feet = Player.Feet;
        foreach (var cp in _n.Checkpoints)
        {
            if (MathF.Abs(feet.X - cp.Position.X) < 70f && MathF.Abs(feet.Y - cp.Position.Y) < 140f &&
                Lives.ActivateCheckpoint(cp.Index, cp.Position.ToNumerics()))
            {
                cp.Activate();
                Comic(cp.Position + new Vector2(0f, -190f), "CHECKPOINT !", Palette.Gold, 40);
            }
        }
    }

    private void HandleExit()
    {
        if (Player.Feet.DistanceTo(Layout.Exit) > 100f) return;
        IsComplete = true;
        CompletionTime = ElapsedTime;
        Player.IsLocked = true;
        Comic(_n.Exit.Position + new Vector2(0f, -240f), "YOUPI !", Palette.Gold, 60);
    }

    // ---------------------------------------------------------------- bombs & blasts

    private void HandleFlyingCats()
    {
        foreach (var cat in _n.Cats)
        {
            if (cat.Model.State != BombCatState.Batted) continue;
            var b = cat.Model.Bounds;
            bool impact =
                _n.Tnts.Any(t => t.Model.State != TntState.Exploded && b.Overlaps(t.Model.Bounds)) ||
                _n.Chompers.Any(c => c.Model.State != ChomperState.Destroyed && b.Overlaps(c.Model.Bounds.Inflate(20f))) ||
                _n.Cats.Any(o => o != cat && o.Model.IsDangerousOnContact && b.Overlaps(o.Model.Bounds)) ||
                cat.Model.Position.Y > Layout.KillY;
            if (impact) cat.Model.NotifyImpact();
            foreach (var pit in Layout.ToxicPits)
                if (pit.Rect.Contains(cat.Model.Position)) cat.Model.Explode();
        }
    }

    private void ResolveBlasts()
    {
        bool any = true;
        while (any)
        {
            any = false;
            foreach (var cat in _n.Cats.Where(c => c.Model.State == BombCatState.Exploded && !c.Blasted))
            {
                cat.Blasted = true;
                ApplyBlast(new Blast(cat.Model.Bounds.Center, cat.Model.Tuning.BlastRadius), "BOUM !");
                any = true;
            }

            foreach (var tnt in _n.Tnts.Where(t => t.Model.State == TntState.Exploded && !t.Blasted))
            {
                tnt.Blasted = true;
                ApplyBlast(new Blast(tnt.Model.Bounds.Center, TntCrate.BlastRadius), "KABOOM !");
                any = true;
            }
        }
    }

    private void ApplyBlast(Blast blast, string word)
    {
        _fxLayer.AddChild(ExplosionFx.Create(blast.Center.ToGodot(), blast.Radius, word));
        Shake(18f);
        if (!Lives.IsDead && !IsComplete && blast.Hits(Player.Hurtbox)) Kill(DeathCause.Explosion);
        foreach (var cat in _n.Cats) if (cat.Model.IsArmed && blast.Hits(cat.Model.Bounds)) cat.Model.Explode();
        foreach (var tnt in _n.Tnts) if (blast.Hits(tnt.Model.Bounds)) tnt.Model.CatchBlast();
        foreach (var ch in _n.Chompers)
            if (blast.Hits(ch.Model.Bounds) && ch.Model.Destroy())
                Comic(ch.GlobalPosition + new Vector2(0f, -120f), "GRILLÉE !", Palette.Spark, 40);
    }

    // ---------------------------------------------------------------- death & respawn

    public bool Kill(DeathCause cause)
    {
        if (IsComplete || !Lives.Kill(cause)) return false;
        Player.Die(cause);
        CurrentGag = DeathGags.Pick(cause, _rng.RandiRange(0, 1000) + _gagSeed++);
        Shake(cause == DeathCause.Explosion ? 22f : 10f);
        return true;
    }

    private void RespawnPlayer()
    {
        foreach (var cat in _n.Cats) cat.ResetToSpawn();
        Player.Respawn(Lives.RespawnPoint.ToGodot());
        CurrentGag = null;
        CameraLogic.Snap(Player.Center, Player.Facing);
        _camera.Position = CameraLogic.Position.ToGodot();
        _camera.ResetSmoothing();
    }

    // ---------------------------------------------------------------- helpers

    private bool CanClimb(NVec center) => Layout.Climbables.Any(c => c.Rect.Contains(center));

    private void UpdateCamera(float dt)
    {
        _camera.Position = CameraLogic.Update(Player.Center, Player.Facing, dt).ToGodot();
        _shake = MathF.Max(0f, _shake - dt * 60f);
        _camera.Offset = _shake > 0f ? new Vector2(_rng.RandfRange(-_shake, _shake), _rng.RandfRange(-_shake, _shake)) : Vector2.Zero;
    }

    private void Shake(float amount) => _shake = MathF.Max(_shake, amount);

    public void Comic(Vector2 at, string text, Color color, int size = 44) =>
        _fxLayer.AddChild(ComicText.Create(at, text, color, size));

    public void Comic(NVec at, string text, Color color, int size = 44) => Comic(at.ToGodot(), text, color, size);

    /// <summary>Teleport helper for dev tools and self tests.</summary>
    public void TeleportPlayer(NVec feet)
    {
        Player.Respawn(feet.ToGodot());
        CameraLogic.Snap(Player.Center, Player.Facing);
        _camera.Position = CameraLogic.Position.ToGodot();
    }

    /// <summary>Quit combo (Select + Start held, IP-04), evaluated by GameFlow even while paused.</summary>
    internal bool UpdateQuitCombo(bool a, bool b, float dt) => _quitCombo.Update(a, b, dt);
}

internal static class NVecExt
{
    public static float DistanceTo(this NVec a, NVec b) => NVec.Distance(a, b);
}
