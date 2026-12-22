using EddyBoomOver.Core.Camera;
using EddyBoomOver.Core.Combat;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Geometry;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;
using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Core.Timing;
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
    private readonly GameApp? _app;
    private readonly string _levelId = LevelCatalog.SwampId;
    private LevelNodes _n = null!;
    private Camera2D _camera = null!;
    private FxSystem _fx = null!;
    private readonly ScreenShake _shake = new(maxOffset: 30f, maxRoll: 0.022f);
    private readonly HitStop _hitStop = new();
    private readonly HoldCombo _quitCombo = new(1.0f);
    private int _gagSeed;
    private int _nextMinionId = 500;
    private readonly List<BombCatNode> _minions = new();
    private readonly RandomNumberGenerator _rng = new();

    public GameWorld() { }

    public GameWorld(string levelId, GameApp? app = null)
    {
        _levelId = levelId;
        _app = app;
    }

    public LevelLayout Layout { get; private set; } = null!;
    public PlayerNode Player { get; private set; } = null!;
    public LifeSystem Lives { get; private set; } = null!;
    public Tally Tally { get; private set; } = null!;
    public LevelProgress Progress { get; private set; } = null!;
    public CameraFollow CameraLogic { get; private set; } = null!;
    public LevelNodes Nodes => _n;
    public SupremeBossCatNode? Boss => _n.Boss;
    public bool IsComplete { get; private set; }
    public bool UnlockedNextLevel { get; private set; }
    public float CompleteFor { get; private set; }
    public float CompletionTime { get; private set; }
    public float ElapsedTime { get; private set; }
    public string? CurrentGag { get; private set; }
    public float QuitProgress => _quitCombo.Progress;

    public void RestartLevel()
    {
        if (_app is not null) _app.LaunchLevel(_levelId);
        else
        {
            GetTree().Paused = false;
            GetTree().ReloadCurrentScene();
        }
    }

    public void ReturnToMap()
    {
        if (_app is not null) _app.ShowMap();
        else RestartLevel();
    }

    /// <summary>PF-11: 120 Hz physics on PC, 60 Hz on the Pi, with the same ~66 ms catch-up budget.</summary>
    public override void _EnterTree()
    {
        int hz = TickRate.Select(OS.GetCmdlineUserArgs(), FxQuality.Select(OS.GetCmdlineUserArgs(), Engine.GetArchitectureName()));
        Engine.PhysicsTicksPerSecond = hz;
        Engine.MaxPhysicsStepsPerFrame = TickRate.MaxStepsPerFrame(hz);
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Pausable;
        _rng.Randomize();
        Layout = LevelCatalog.CreateLayout(_levelId);

        AddChild(new BackgroundNode(Layout.Theme) { Name = "Background" });
        _n = LevelBuilder.Build(this, Layout);

        Player = new PlayerNode { Position = Layout.PlayerSpawn.ToGodot() };
        AddChild(Player);

        _fx = new FxSystem();
        AddChild(_fx);

        Lives = new LifeSystem(Layout.PlayerSpawn);
        Tally = new Tally(
            Layout.PickupsOf(PickupKind.GoldenKitten).Count(),
            Layout.PickupsOf(PickupKind.Tacocat).Count(),
            Layout.BombCats.Count);
        Progress = new LevelProgress(Layout.PlayerSpawn.X, Layout.Exit.X);

        _camera = new Camera2D { Zoom = new Vector2(CameraFollow.Zoom, CameraFollow.Zoom), Name = "Camera", IgnoreRotation = false };
        AddChild(_camera);
        _camera.MakeCurrent();
        CameraLogic = new CameraFollow(Layout.Bounds, GetViewport().GetVisibleRect().Size.ToNumerics());
        CameraLogic.Snap(Player.Center, 1);
        _camera.Position = CameraLogic.Position.ToGodot();

        AddChild(new SwampAtmosphereLayer(Layout.Theme));
        AddChild(new Hud(this));
        AddChild(new GameFlow(this));
        DevDirector.AttachIfRequested(this);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        // Hit-stop (VP-03): freeze the simulation for a few frames on impact; particles and shake keep running.
        if (_hitStop.Consume(dt))
        {
            Player.Visual.Frozen = true;
            ApplyShake(dt);
            return;
        }

        Player.Visual.Frozen = false;

        _fx.BeginFrame();
        ElapsedTime += dt;

        switch (Lives.Update(dt))
        {
            case LifeEvent.Respawned:
                RespawnPlayer();
                break;
            case LifeEvent.GameOver:
                RestartLevel();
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

        foreach (var bc in _n.BuffCats)
        {
            if (bc.Tick(dt, feet, alive) == BuffCatEvent.FlexStarted)
                Comic(bc.GlobalPosition + new Vector2(0f, -165f), "FLEX !", Palette.Gold, 38);
        }

        foreach (var sp in _n.SpringPads) sp.Tick(dt);
        foreach (var c in _n.Chompers) c.Tick(dt);
        foreach (var o in _n.Octopuses) o.Tick(dt);
        foreach (var t in _n.Tnts) t.Tick(dt);

        if (_n.Boss is { } boss)
        {
            int activeMinions = _minions.Count(m => m.Model.IsArmed);
            var bRes = boss.Tick(dt, feet, alive, activeMinions);
            if (bRes.WokeUp)
                Comic(boss.GlobalPosition + new Vector2(0f, -380f), "ROAAAR !", Palette.LaserRed, 56);
            if (bRes.SpawnBombCat) SpawnBossMinion(boss);
            if (bRes.CountdownExpired && alive) Kill(DeathCause.Explosion);
        }

        Player.Tick(dt, CanClimb(Player.Center));

        if (alive)
        {
            HandleSpringPads();
            HandleSwing();
            HandleDefuse();
            HandleBossButton();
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

    private void SpawnBossMinion(SupremeBossCatNode boss)
    {
        var a = boss.Model.Arena;
        var def = new BombCatDef(new NVec(a.MinionSpawnX, a.BossFeet.Y), a.MinionPatrolMinX, a.MinionPatrolMaxX);
        var minion = BombCatNode.Create(_nextMinionId++, def);
        _n.Cats.Add(minion);
        _minions.Add(minion);
        GetNode<Node2D>("Level").AddChild(minion);
        Comic(minion.Position + new Vector2(0f, -100f), "POP !", Palette.CatLavenderLight, 34);
    }

    private void ClearBossMinions()
    {
        foreach (var m in _minions)
        {
            _n.Cats.Remove(m);
            m.QueueFree();
        }
        _minions.Clear();
    }

    private void HandleSpringPads()
    {
        var feet = Player.Feet;
        foreach (var sp in _n.SpringPads)
        {
            if (sp.ReadyToBounce && Player.Velocity.Y >= -40f && sp.Def.TriggerBounds.Overlaps(Player.Hurtbox))
            {
                sp.TriggerBounce();
                Player.Bounce(sp.Def.BounceVelocity);
                Comic(sp.Position + new Vector2(0f, -110f), "BOING !", Palette.Spark, 44);
                _fx.Dust(sp.Position, 6);
                Shake(0.25f, 0.02f);
            }
        }
    }

    private void HandleBossButton()
    {
        if (_n.Boss is not { } boss || !boss.Model.IsButtonArmed) return;
        if (!boss.Model.DefuseButtonBounds.Overlaps(Player.Hurtbox)) return;
        if (!boss.Model.PressDefuseButton()) return;

        boss.TriggerHitFlash();
        _fx.Sparkle(boss.Model.Arena.DefuseButtonFeet.ToGodot() + new Vector2(0f, -40f), Palette.DefuseGreenBright, 12);
        Shake(0.75f, 0.09f);
        if (boss.Model.State == BossState.Defeated)
        {
            Comic(boss.GlobalPosition + new Vector2(0f, -360f), "DÉSAMORCÉ !!", Palette.Gold, 66);
            _fx.Explosion(boss.GlobalPosition + new Vector2(0f, -160f), 320f, Palette.CatPurple);
            _fx.Confetti(boss.GlobalPosition + new Vector2(-120f, -240f), 45);
            ClearBossMinions();
        }
        else
        {
            Comic(boss.GlobalPosition + new Vector2(0f, -340f), "ZAP ! -1 PV !", Palette.DefuseGreenBright, 52);
        }
    }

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
                Comic(cat.GlobalPosition + new Vector2(0f, -90f), "WHACK !", Palette.Explosion, 52);
                _fx.Impact(cat.GlobalPosition + new Vector2(-Player.Facing * 18f, -34f), new Vector2(Player.Facing, -0.5f), Palette.SparkHot, 1.1f);
                Shake(0.45f, 0.07f);
            }
        }

        foreach (var tnt in _n.Tnts)
        {
            if (tnt.Model.State == TntState.Idle && box.Overlaps(tnt.Model.Bounds) && swing.RegisterHit(tnt.Id))
            {
                tnt.Model.Hit();
                Comic(tnt.GlobalPosition + new Vector2(0f, -110f), "TIC… TAC…", Palette.TntRed, 40);
                _fx.Impact(tnt.GlobalPosition + new Vector2(-Player.Facing * 26f, -40f), new Vector2(-Player.Facing, -0.6f), Palette.Crate, 0.8f);
                _fx.Dust(tnt.GlobalPosition, 5);
                Shake(0.3f, 0.05f);
            }
        }

        foreach (var bc in _n.BuffCats)
        {
            var m = bc.Model;
            if (m.IsAlive && box.Overlaps(m.Bounds) && swing.RegisterHit(300 + bc.Id))
            {
                if (m.OnBatHit(Player.Facing) == BuffCatEvent.BatClanged)
                {
                    Player.ApplyKnockback(-Player.Facing * 340f, -200f);
                    Comic(bc.GlobalPosition + new Vector2(0f, -155f), "CLANG ! ABDOS !", Palette.Gold, 44);
                    _fx.Impact(bc.GlobalPosition + new Vector2(-Player.Facing * 28f, -66f), new Vector2(-Player.Facing, -0.4f), Palette.Metal, 1.0f);
                    Shake(0.38f, 0.05f);
                }
            }
        }

        foreach (var ch in _n.Chompers)
        {
            var m = ch.Model;
            if (m.State != ChomperState.Destroyed && (box.Overlaps(m.Bounds) || box.Overlaps(m.BiteZone)) && swing.RegisterHit(ch.Id))
            {
                m.Stun();
                Comic(ch.GlobalPosition + new Vector2(0f, -150f), "BONK !", Palette.White, 48);
                _fx.Impact(ch.GlobalPosition + new Vector2(m.Facing * 30f, -84f), new Vector2(Player.Facing, -0.7f), Palette.Plant, 1f);
                Shake(0.4f, 0.06f);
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
                _fx.Sparkle(node.GlobalPosition + new Vector2(0f, -70f), Palette.Lettuce, 8);
                _fx.Hearts(node.GlobalPosition + new Vector2(0f, -80f), 3);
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

        foreach (var bc in _n.BuffCats)
        {
            var m = bc.Model;
            if (!m.IsAlive) continue;
            if (Player.Velocity.Y > 0f && hurt.Overlaps(m.HeadBounceZone) && feet.Y <= m.Bounds.Top + 42f)
            {
                if (m.OnStomped() == BuffCatEvent.Stomped)
                {
                    Player.Bounce(m.Tuning.StompBounceVelocity);
                    Comic(bc.GlobalPosition + new Vector2(0f, -160f), "BOING !", Palette.Spark, 44);
                    _fx.Impact(bc.GlobalPosition + new Vector2(0f, -124f), new Vector2(0f, -1f), Palette.BuffAbsHighlight, 0.8f);
                    Shake(0.3f, 0.04f);
                }
            }
            else if (m.IsLethal && hurt.Overlaps(m.Bounds))
            {
                Kill(DeathCause.BuffCat);
            }
            else if (m.IsBlocking && hurt.Overlaps(m.Bounds) && m.ConsumeShove())
            {
                float dir = feet.X >= m.Position.X ? 1f : -1f;
                Player.ApplyKnockback(dir * m.Tuning.ShoveSpeedX, m.Tuning.ShoveSpeedY);
                Comic(bc.GlobalPosition + new Vector2(0f, -145f), "OOF !", Palette.BuffFurLight, 38);
                Shake(0.25f, 0.03f);
            }
        }

        if (_n.Boss is { } boss && boss.Model.State == BossState.Active && boss.Model.LaserPhase == BossLaserPhase.Firing)
        {
            foreach (var beam in boss.Model.ActiveLasers)
            {
                if (beam.Hits(hurt)) Kill(DeathCause.Laser);
            }
        }

        foreach (var ch in _n.Chompers)
            if (ch.Model.IsLethal && hurt.Overlaps(ch.Model.BiteZone)) Kill(DeathCause.Chomped);

        foreach (var o in _n.Octopuses)
            if (o.Model.IsLethal && hurt.Overlaps(o.Model.GrabZone)) Kill(DeathCause.Octopus);

        var pitDeath = Layout.Theme == LevelTheme.Hell ? DeathCause.Lava : DeathCause.Toxic;
        foreach (var pit in Layout.ToxicPits)
            if (pit.Rect.ContainsX(feet.X) && feet.Y > pit.SurfaceY + 12f) Kill(pitDeath);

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
                _fx.Confetti(cp.Position + new Vector2(0f, -120f), 26);
                _fx.Sparkle(cp.Position + new Vector2(0f, -150f), Palette.Gold, 8);
                Comic(cp.Position + new Vector2(0f, -190f), "CHECKPOINT !", Palette.Gold, 40);
            }
        }
    }

    private void HandleExit()
    {
        if (_n.Boss is { } boss && boss.Model.IsExitLocked) return;
        if (Player.Feet.DistanceTo(Layout.Exit) > 100f) return;
        IsComplete = true;
        CompletionTime = ElapsedTime;
        Player.IsLocked = true;
        UnlockedNextLevel = _app?.RecordLevelComplete(_levelId, Tally, CompletionTime) ?? false;
        Comic(_n.Exit.Position + new Vector2(0f, -240f), "YOUPI !", Palette.Gold, 60);
        _fx.Confetti(_n.Exit.Position + new Vector2(-70f, -60f), 40);
        _fx.Confetti(_n.Exit.Position + new Vector2(70f, -60f), 40);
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
                _n.BuffCats.Any(bc => bc.Model.IsAlive && b.Overlaps(bc.Model.Bounds.Inflate(14f))) ||
                (_n.Boss is { } boss && boss.Model.State is BossState.Active or BossState.Vulnerable && b.Overlaps(boss.Model.Bounds.Inflate(20f))) ||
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
            foreach (var cat in _n.Cats)
            {
                if (cat.Model.State != BombCatState.Exploded || cat.Blasted) continue;
                cat.Blasted = true;
                ApplyBlast(new Blast(cat.Model.Bounds.Center, cat.Model.Tuning.BlastRadius), "BOUM !", Palette.CatPurple);
                any = true;
            }

            foreach (var tnt in _n.Tnts)
            {
                if (tnt.Model.State != TntState.Exploded || tnt.Blasted) continue;
                tnt.Blasted = true;
                ApplyBlast(new Blast(tnt.Model.Bounds.Center, TntCrate.BlastRadius), "KABOOM !", Palette.Crate);
                any = true;
            }
        }
    }

    private void ApplyBlast(Blast blast, string word, Color debris)
    {
        var at = blast.Center.ToGodot();
        _fx.AddChild(ExplosionFx.Create(at, blast.Radius, word, catFace: debris == Palette.CatPurple));
        _fx.Explosion(at, blast.Radius, debris);
        bool hell = Layout.Theme == LevelTheme.Hell;
        var splash = hell ? Palette.LavaSurface : Palette.Acid;
        var foam = hell ? Palette.LavaCore : Palette.AcidFoam;
        foreach (var pit in Layout.ToxicPits)
        {
            if (!pit.Rect.ContainsX(at.X) || pit.SurfaceY < at.Y - 40f || pit.SurfaceY - at.Y > blast.Radius * 2f) continue;
            for (int i = -2; i <= 2; i++) _fx.Drops(new Vector2(at.X + i * blast.Radius * 0.35f, pit.SurfaceY), i % 2 == 0 ? splash : foam, 5, 1.1f, 0.45f);
            _fx.Ring(new Vector2(at.X, pit.SurfaceY), 40f, blast.Radius * 1.6f, foam with { A = 0.85f }, 9f, 0.5f);
        }

        Shake(0.8f, 0.06f);
        if (!Lives.IsDead && !IsComplete && blast.Hits(Player.Hurtbox)) Kill(DeathCause.Explosion);
        foreach (var cat in _n.Cats) if (cat.Model.IsArmed && blast.Hits(cat.Model.Bounds)) cat.Model.Explode();
        foreach (var tnt in _n.Tnts) if (blast.Hits(tnt.Model.Bounds)) tnt.Model.CatchBlast();
        foreach (var bc in _n.BuffCats)
            if (blast.Hits(bc.Model.Bounds) && bc.Model.DefeatByBlast())
                Comic(bc.GlobalPosition + new Vector2(0f, -155f), "ADIOS ABDOS !", Palette.Spark, 44);
        foreach (var ch in _n.Chompers)
            if (blast.Hits(ch.Model.Bounds) && ch.Model.Destroy())
                Comic(ch.GlobalPosition + new Vector2(0f, -120f), "GRILLÉE !", Palette.Spark, 40);
        if (_n.Boss is { } boss && blast.Hits(boss.Model.Bounds) && boss.Model.OnBombHit())
        {
            boss.TriggerHitFlash();
            Comic(boss.GlobalPosition + new Vector2(0f, -350f), "ÉTOURDI ! DEFUSE !", Palette.DefuseGreenBright, 50);
        }
    }

    // ---------------------------------------------------------------- death & respawn

    public bool Kill(DeathCause cause)
    {
        if (IsComplete || !Lives.Kill(cause)) return false;
        Player.Die(cause);
        CurrentGag = DeathGags.Pick(cause, _rng.RandiRange(0, 1000) + _gagSeed++);
        var at = Player.GlobalPosition;
        switch (cause)
        {
            case DeathCause.Toxic:
                _fx.Drops(at, Palette.Acid, 16, 1f);
                _fx.Drops(at, Palette.AcidFoam, 6, 0.7f);
                _fx.Ring(at, 20f, 110f, Palette.AcidFoam, 8f, 0.35f);
                break;
            case DeathCause.Lava:
                _fx.Drops(at, Palette.LavaSurface, 18, 1.1f);
                _fx.Drops(at, Palette.LavaCore, 8, 0.8f);
                _fx.Ring(at, 22f, 120f, Palette.LavaCore, 9f, 0.35f);
                break;
            case DeathCause.BuffCat:
                _fx.Impact(at + new Vector2(0f, -60f), new Vector2(-Player.Facing, -0.5f), Palette.BuffAbsHighlight, 1.2f);
                _fx.Dust(at, 10);
                break;
            case DeathCause.Laser:
                _fx.Impact(at + new Vector2(0f, -52f), new Vector2(-1f, -0.3f), Palette.LaserRed, 1.1f);
                _fx.Smoke(at + new Vector2(0f, -50f), 8);
                break;
            case DeathCause.Chomped:
                _fx.Impact(at + new Vector2(0f, -50f), new Vector2(0f, -1f), Palette.Plant, 1.2f);
                _fx.Dust(at, 8);
                break;
            case DeathCause.Octopus:
                _fx.Drops(at + new Vector2(0f, 20f), Layout.Theme == LevelTheme.Hell ? Palette.LavaSurface : Palette.Acid, 12, 0.9f);
                _fx.Impact(at + new Vector2(0f, -50f), new Vector2(0f, -1f), Palette.Octopus, 1f);
                break;
        }

        Shake(cause == DeathCause.Explosion ? 0.9f : 0.55f, 0.09f);
        return true;
    }

    private void RespawnPlayer()
    {
        foreach (var cat in _n.Cats) cat.ResetToSpawn();
        foreach (var bc in _n.BuffCats) bc.ResetToSpawn();
        if (_n.Boss is { } boss && boss.Model.State != BossState.Defeated)
        {
            ClearBossMinions();
            boss.ResetBoss();
        }
        Player.Respawn(Lives.RespawnPoint.ToGodot());
        CurrentGag = null;
        CameraLogic.Snap(Player.Center, Player.Facing);
        _camera.Position = CameraLogic.Position.ToGodot();
        _camera.ResetSmoothing();
        _camera.ResetPhysicsInterpolation();
    }

    // ---------------------------------------------------------------- helpers

    private bool CanClimb(NVec center)
    {
        foreach (var c in Layout.Climbables)
            if (c.Rect.Contains(center)) return true;
        return false;
    }

    private void UpdateCamera(float dt)
    {
        _camera.Position = CameraLogic.Update(Player.Center, Player.Facing, dt).ToGodot();
        ApplyShake(dt);
    }

    private void ApplyShake(float dt)
    {
        _shake.Update(dt);
        _camera.Offset = _shake.Offset.ToGodot();
        _camera.Rotation = _shake.Roll;
    }

    /// <summary>Screen shake (trauma 0..1, VP-01) with optional freeze frames (VP-03).</summary>
    private void Shake(float trauma, float hitStop = 0f)
    {
        _shake.Add(trauma);
        if (hitStop > 0f) _hitStop.Request(hitStop);
    }

    public void Comic(Vector2 at, string text, Color color, int size = 44) =>
        _fx.AddChild(ComicText.Create(at, text, color, size));

    public void Comic(NVec at, string text, Color color, int size = 44) => Comic(at.ToGodot(), text, color, size);

    /// <summary>Teleport helper for dev tools and self tests.</summary>
    public void TeleportPlayer(NVec feet)
    {
        Player.Respawn(feet.ToGodot());
        CameraLogic.Snap(Player.Center, Player.Facing);
        _camera.Position = CameraLogic.Position.ToGodot();
        _camera.ResetPhysicsInterpolation();
    }

    /// <summary>Quit combo (Select + Start held, IP-04), evaluated by GameFlow even while paused.</summary>
    internal bool UpdateQuitCombo(bool a, bool b, float dt) => _quitCombo.Update(a, b, dt);
}

internal static class NVecExt
{
    public static float DistanceTo(this NVec a, NVec b) => NVec.Distance(a, b);
}
