using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Diagnostics;
using EddyBoomOver.Core.Timing;
using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Player;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Game.Actors;
using EddyBoomOver.Game.Audio;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Dev;

/// <summary>
/// Developer tooling driven by command-line user args (after "--"):
///   --selftest            in-engine integration scenarios, exit code 0/1 (CI)
///   --screenshots=DIR     scripted tour saving PNGs (docs, PR previews)
///   --fxshots=DIR         close-ups of characters and effects, frame by frame (spec 007)
///   --charshots=DIR       close-ups and frame-by-frame strips of the characters of the level (spec 019; run with --fixed-fps 60)
///   --magicshots=DIR      magic items and, with --level=P-1, the beach level (specs 016 to 018)
///   --tipshots=DIR        first-encounter tips of the level, one capture per enemy kind (spec 021)
///   --demo                scripted run through the level (use with --write-movie)
///   --magicreel           1-1 detour, then every main magic effect, forced (use with --write-movie)
///   --charreel            every move of Eddy in close-up, then the main ones in slow motion (spec 019; use with --write-movie)
///   --perfbench[=FILE]    demo run while sampling real frame time, slow motion, CPU and allocations (spec 011)
///   --perfdiag            standing still, hides one layer at a time and reports frame time, GPU and draw calls (PF-16)
/// </summary>
public partial class DevDirector : Node
{
    private readonly GameWorld _w;
    private readonly string _mode;
    private readonly string _arg;
    // Static: the self test continues in the next level, with a new scene and a new director (BL-05).
    private static readonly List<string> _failures = new();
    private static int _checks;
    private static bool _resumeOnBeach;

    private DevDirector(GameWorld world, string mode, string arg)
    {
        _w = world;
        _mode = mode;
        _arg = arg;
        Name = "DevDirector";
        ProcessMode = ProcessModeEnum.Always;
    }

    public static void AttachIfRequested(GameWorld world)
    {
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--selftest-hell")) world.AddChild(new DevDirector(world, "selftest-hell", ""));
        else if (args.Contains("--selftest")) world.AddChild(new DevDirector(world, "selftest", ""));
        else if (args.FirstOrDefault(a => a.StartsWith("--screenshots=")) is { } s) world.AddChild(new DevDirector(world, "screenshots", s.Split('=', 2)[1]));
        else if (args.FirstOrDefault(a => a.StartsWith("--fxshots=")) is { } fxs) world.AddChild(new DevDirector(world, "fxshots", fxs.Split('=', 2)[1]));
        else if (args.FirstOrDefault(a => a.StartsWith("--charshots=")) is { } cs) world.AddChild(new DevDirector(world, "charshots", cs.Split('=', 2)[1]));
        else if (args.FirstOrDefault(a => a.StartsWith("--magicshots=")) is { } ms) world.AddChild(new DevDirector(world, "magicshots", ms.Split('=', 2)[1]));
        else if (args.FirstOrDefault(a => a.StartsWith("--tipshots=")) is { } ts) world.AddChild(new DevDirector(world, "tipshots", ts.Split('=', 2)[1]));
        else if (args.Contains("--demo")) world.AddChild(new DevDirector(world, "demo", ""));
        else if (args.Contains("--magicreel")) world.AddChild(new DevDirector(world, "magicreel", ""));
        else if (args.Contains("--charreel")) world.AddChild(new DevDirector(world, "charreel", ""));
        else if (args.Contains("--perfdiag")) world.AddChild(new DevDirector(world, "perfdiag", ""));
        else if (args.FirstOrDefault(a => a.StartsWith("--perfbench")) is { } pb)
            world.AddChild(new DevDirector(world, "perfbench", pb.Contains('=') ? pb.Split('=', 2)[1] : ""));
    }

    public override async void _Ready()
    {
        // A game over reloads the scene: only the first director runs.
        bool resume = _resumeOnBeach;
        _resumeOnBeach = false;
        if (!resume && GetTree().Root.HasMeta("dev_director_ran"))
        {
            if (_mode != "selftest") return;
            GD.PrintErr("[selftest] FAILED: unexpected game over, the scenario was interrupted");
            GetTree().Quit(1);
            return;
        }

        GetTree().Root.SetMeta("dev_director_ran", true);
        // Close-ups and layer measurements: no bubble in front of the subject.
        if (_mode is "charshots" or "charreel" or "fxshots" or "magicshots" or "magicreel" or "perfdiag") _w.TipsEnabled = false;
        try
        {
            switch (_mode)
            {
                case "selftest": await (_w.Layout.Theme == Core.Level.LevelTheme.Beach ? BeachSelfTest() : SelfTest()); break;
                case "charshots": await CharacterShots(_arg); break;
                case "tipshots": await TipShots(_arg); break;
                case "magicshots": await MagicScreenshots(_arg); break;
                case "selftest-hell": await SelfTestHell(); break;
                case "screenshots": await Screenshots(_arg); break;
                case "fxshots": await FxShots(_arg); break;
                case "demo": await Demo(); break;
                case "magicreel": await MagicReel(); GetTree().Quit(); break;
                case "charreel": await EddyReel(); GetTree().Quit(); break;
                case "perfbench": await PerfBench(_arg); break;
                case "perfdiag": await PerfDiag(); break;
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"[dev] {_mode} crashed: {e}");
            GetTree().Quit(2);
        }
    }

    // ================================================================= helpers

    private PlayerNode P => _w.Player;
    private BombCatNode Cat(int i) => _w.Nodes.Cats[i];
    private ChomperNode Chomper => _w.Nodes.Chompers[0];
    private OctopusNode Octo => _w.Nodes.Octopuses[0];

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    /// <summary>Scenario waits were authored in 60 Hz ticks: keep the same duration at any tick rate (PF-11).</summary>
    private Task Ticks60(int n) => Seconds(n / 60f);

    private Task Seconds(float s) => Frames(Math.Max(1, (int)MathF.Ceiling(s * Engine.PhysicsTicksPerSecond)));

    private async Task<bool> Until(Func<bool> cond, float timeout)
    {
        int frames = (int)(timeout * Engine.PhysicsTicksPerSecond);
        for (int i = 0; i < frames; i++)
        {
            if (cond()) return true;
            await Frames(1);
        }

        return cond();
    }

    private void Hold(PlayerInput input, float seconds = 999f) => P.ScriptedInput = new InputTimeline().Add(seconds, input);
    private void Release() => P.ScriptedInput = new InputTimeline();

    private async Task<bool> HoldUntil(PlayerInput input, Func<bool> cond, float timeout)
    {
        Hold(input);
        bool ok = await Until(cond, timeout);
        Release();
        return ok;
    }

    private async Task Tap(PlayerInput input, float hold = 0.12f)
    {
        Hold(input, hold);
        await Seconds(hold);
        Release();
    }

    private static PlayerInput Move(float x, float y = 0f) => new(MoveX: x, MoveY: y);
    private static PlayerInput JumpWhile(float x) => new(MoveX: x, JumpPressed: true, JumpHeld: true);
    private static readonly PlayerInput Attack = new(AttackPressed: true);
    private static readonly PlayerInput DefuseIn = new(DefusePressed: true);

    private void Teleport(float x, float y, int facing = 1)
    {
        if (_w.Lives.IsDead) GD.PrintErr("[dev] teleport while dead: wait for respawn first");
        _w.TeleportPlayer(new NVec(x, y));
        P.Motor.ForceFacing(facing);
    }

    internal static void Check(string id, bool ok, string detail = "")
    {
        _checks++;
        GD.Print($"[selftest] {(ok ? "PASS" : "FAIL")} {id} {detail}");
        if (!ok) _failures.Add(id);
    }

    private async Task Shot(string dir, string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        var path = System.IO.Path.Combine(dir, name);
        var err = img.SavePng(path);
        GD.Print($"[screenshots] {path} {err}");
    }

    private async Task Alive()
    {
        await Until(() => !_w.Lives.IsDead, 3f);
        await Frames(1);
        while (_w.Lives.TryHeal()) { } // scenarios die more than 3 times: no game over halfway
    }

    private float CatDist(int i) => NVec.Distance(Cat(i).Model.Position, P.Feet);

    // ================================================================= self test

    private async Task SelfTest()
    {
        var l = _w.Layout;
        int chomperDraws = 0, hudStaticDraws = 0;
        Chomper.Draw += () => chomperDraws++;
        var hudStatic = _w.GetNode<EddyBoomOver.Game.UI.Hud>("Hud").StaticPanel;
        await Seconds(0.8f);
        Check("VS-02 spawn on floor", P.IsOnFloor() && MathF.Abs(P.Feet.X - l.PlayerSpawn.X) < 5f, $"feet={P.Feet}");

        await CheckFirstTip();

        // PF-05: the Gueule-Plante is far off-screen at spawn: animated, but never redrawn.
        // PF-09: nothing changes in the HUD while standing still: its static panel is not redrawn.
        chomperDraws = 0;
        hudStatic.Draw += () => hudStaticDraws++;
        await Ticks60(30);
        Check("PF-05 off-screen node not redrawn", chomperDraws == 0, $"draws={chomperDraws}");
        Check("PF-09 static HUD not redrawn when unchanged", hudStaticDraws == 0, $"draws={hudStaticDraws}");
        var baked = _w.GetNode<BackgroundNode>("Background").BakedLayers;
        Check("PF-07 static backdrop layers baked once", baked.Count == 3 &&
            baked.All(v => v.RenderTargetUpdateMode is SubViewport.UpdateMode.Once or SubViewport.UpdateMode.Disabled), $"baked={baked.Count}");

        CheckBakedDecorAndSprites();
        await CheckSmoothJumpAnimation();
        await CheckActorClock();
        Check("AU-08 swamp music playing", AudioManager.Instance?.CurrentTrack == MusicTrackId.Swamp && AudioManager.Instance.IsMusicPlaying,
            $"track={AudioManager.Instance?.CurrentTrack} playing={AudioManager.Instance?.IsMusicPlaying}");

        await HoldUntil(Move(1f), () => false, 0.5f);
        Check("PM-01 runs right", P.Feet.X > l.PlayerSpawn.X + 150f, $"x={P.Feet.X:0}");

        await CheckTeleportNotInterpolated();

        Teleport(280f, 1500f);
        await Ticks60(3);
        Check("CH-01 golden kitten", _w.Tally.GoldenKittens >= 1, $"n={_w.Tally.GoldenKittens}");

        Teleport(430f, 1500f);
        await Ticks60(3);
        Check("CH-03 defuse kit", _w.Tally.DefuseKits == 1, $"kits={_w.Tally.DefuseKits}");

        var cat0 = Cat(0);
        Teleport(cat0.Model.Position.X - 100f, 1500f, 1);
        Hold(DefuseIn, 0.05f);
        await Ticks60(4);
        Check("CB-08 defuse with kit", cat0.Model.State == BombCatState.Defused && _w.Tally.Defused == 1, $"state={cat0.Model.State}");

        var cat1 = Cat(1);
        int deaths = _w.Lives.DeathCount;
        Teleport(cat1.Model.Position.X - 90f, cat1.Model.Position.Y, 1);
        Hold(Attack, 0.05f);
        await Ticks60(10);
        Check("CB-07 bat launches cat", cat1.Model.State is BombCatState.Batted or BombCatState.Exploded, $"state={cat1.Model.State}");
        await Until(() => cat1.Model.State == BombCatState.Exploded, 4f);
        Check("CB-07 batted cat explodes", cat1.Model.State == BombCatState.Exploded);
        Check("CB-07 batter survives", _w.Lives.DeathCount == deaths, $"deaths={_w.Lives.DeathCount}");

        var tnt = _w.Nodes.Tnts[0];
        Teleport(tnt.Model.Position.X - 70f, tnt.Model.Position.Y, 1);
        await Ticks60(2);
        Hold(Attack, 0.05f);
        await Ticks60(10);
        Check("CB-10 bat primes TNT", tnt.Model.State == TntState.Primed, $"state={tnt.Model.State}");
        Teleport(2650f, 1500f, -1);
        await Until(() => tnt.Model.State == TntState.Exploded, 2f);
        Check("CB-10 TNT explodes", tnt.Model.State == TntState.Exploded);
        Check("DR-04 checkpoint 0 reached", _w.Lives.CheckpointIndex == 0, $"cp={_w.Lives.CheckpointIndex}");

        await Seconds(1.2f);
        deaths = _w.Lives.DeathCount;
        Teleport(1450f, 1700f);
        await Until(() => _w.Lives.IsDead, 2f);
        Check("DR-08 toxic pit kills", _w.Lives.LastCause == DeathCause.Toxic && _w.Lives.DeathCount == deaths + 1, $"cause={_w.Lives.LastCause}");
        await Until(() => !_w.Lives.IsDead, 2f);
        await Ticks60(2);
        Check("DR-02 instant respawn at checkpoint", NVec.Distance(P.Feet, _w.Lives.RespawnPoint) < 10f && !P.IsDead, $"feet={P.Feet} rp={_w.Lives.RespawnPoint}");
        Check("CH-07 collectibles kept", _w.Tally.GoldenKittens >= 1 && _w.Tally.Defused == 1);

        await Seconds(1.2f);
        Teleport(2960f, 1500f, 1);
        await Until(() => _w.Lives.IsDead, 4f);
        Check("CB-11 Gueule-Plante bites", _w.Lives.LastCause == DeathCause.Chomped, $"cause={_w.Lives.LastCause}");
        Check("PF-05 node redrawn once on screen", chomperDraws > 0, $"draws={chomperDraws}");
        await Until(() => !_w.Lives.IsDead, 2f);

        await CheckRedrawOncePerFrame();

        await CheckMagic();

        Check("AU-08 sfx triggered during gameplay", (AudioManager.Instance?.SfxPlayCount ?? 0) >= 5,
            $"count={AudioManager.Instance?.SfxPlayCount} last={AudioManager.Instance?.LastSfxPlayed}");

        Teleport(l.Exit.X - 60f, l.Exit.Y);
        await Ticks60(5);
        Check("VS-10 exit completes level", _w.IsComplete);

        await GoToBeachFromMap();
    }

    private async Task SelfTestHell()
    {
        var l = _w.Layout;
        await Seconds(0.8f);
        Check("HL-01 hell layout loaded", l.Id == "2-1" && l.Theme == EddyBoomOver.Core.Level.LevelTheme.Hell);
        Check("HL-02 spawn on floor", P.IsOnFloor() && MathF.Abs(P.Feet.X - l.PlayerSpawn.X) < 5f, $"feet={P.Feet}");
        Check("AU-08 hell music playing", AudioManager.Instance?.CurrentTrack == MusicTrackId.Hell && AudioManager.Instance.IsMusicPlaying,
            $"track={AudioManager.Instance?.CurrentTrack} playing={AudioManager.Instance?.IsMusicPlaying}");
        await CheckActorClock();

        // Mushroom spring pad bounce.
        var pad = _w.Nodes.SpringPads[0];
        Teleport(pad.Position.X, pad.Position.Y - 12f, 1);
        await Ticks60(8);
        Check("HL-05 spring pad launches player", P.Feet.Y < pad.Position.Y - 80f, $"y={P.Feet.Y:0}");

        // PT-01: landing right on a Chat-Bombe lights its fuse but does not blow up on contact.
        var touched = Cat(0);
        int deathsBefore = _w.Lives.DeathCount;
        Teleport(touched.Model.Position.X, touched.Model.Position.Y, 1);
        await Ticks60(6);
        Check("PT-01 contact lights fuse without exploding",
            touched.Model.State == BombCatState.FuseLit && _w.Lives.DeathCount == deathsBefore,
            $"state={touched.Model.State} deaths={_w.Lives.DeathCount}");
        Check("PT-02 countdown shown", touched.Model.FuseSecondsLeft == 3, $"secs={touched.Model.FuseSecondsLeft}");
        await Until(() => touched.Model.State == BombCatState.Exploded || _w.Lives.IsDead, 5f);
        await Alive();

        // BuffCat bat clang + stomp + blast defeat.
        var bc = _w.Nodes.BuffCats[0];
        Teleport(bc.Model.Position.X - 80f, bc.Model.Position.Y, 1);
        Hold(Attack, 0.05f);
        await Ticks60(10);
        Check("BC-04 bat clangs off BuffCat abs", bc.Model.IsAlive, $"state={bc.Model.State}");
        bc.Model.DefeatByBlast();
        await Ticks60(2);
        Check("BC-06 blast defeats BuffCat", bc.Model.State == BuffCatState.Defeated);

        await CheckHellMagic();

        // Boss wake -> bomb hit -> defuse x3 -> exit unlocked -> complete!
        var boss = _w.Boss!;
        Teleport(boss.Model.Arena.ArenaTriggerX + 40f, boss.Model.Arena.BossFeet.Y, 1);
        await Ticks60(4);
        await CheckBossTip();
        Check("HL-06 boss wakes up", boss.Model.State == BossState.Active, $"state={boss.Model.State}");

        Check("AU-08 boss music takes over", AudioManager.Instance?.CurrentTrack == MusicTrackId.Boss,
            $"track={AudioManager.Instance?.CurrentTrack}");
        for (int i = 0; i < SupremeBossCat.MaxHp; i++)
        {
            boss.Model.OnBombHit();
            Check($"HL-09 boss vulnerable #{i + 1}", boss.Model.State == BossState.Vulnerable);
            Teleport(boss.Model.Arena.DefuseButtonFeet.X, boss.Model.Arena.DefuseButtonFeet.Y - 4f, 1);
            await Ticks60(4);
            if (i < SupremeBossCat.MaxHp - 1) await Seconds(SupremeBossCat.HurtDuration + 0.1f);
        }

        Check("HL-11 boss defeated unlocks exit", boss.Model.State == BossState.Defeated && !boss.Model.IsExitLocked);
        Check("AU-08 post-boss music restores", AudioManager.Instance?.CurrentTrack == MusicTrackId.Hell,
            $"track={AudioManager.Instance?.CurrentTrack}");
        Teleport(l.Exit.X - 40f, l.Exit.Y, 1);
        await Ticks60(5);
        Check("HL-11 exit completes hell level", _w.IsComplete);

        GD.Print($"[selftest-hell] {_checks - _failures.Count}/{_checks} passed");
        if (_failures.Count > 0) GD.PrintErr($"[selftest-hell] FAILED: {string.Join(", ", _failures)}");
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    /// <summary>
    /// PF-13: every static decor node is baked into tiles rendered once (collisions are covered by VS-02 / PM-*).
    /// PF-14: pickups show one shared baked texture per kind.
    /// </summary>
    private void CheckBakedDecorAndSprites()
    {
        var baker = Render.StaticArtBaker.Current;
        var level = _w.GetNode<Node2D>("Level");
        int decor = level.GetChildren().Count(n => n is Render.IBakedArt);
        Check("PF-13 static decor baked once into tiles", baker is not null && decor >= 15 && baker.BakedNodeCount == decor &&
            baker.DecorTiles.Count > 0 && baker.DecorLayers.Count == 3 &&
            baker.DecorTiles.All(v => v.RenderTargetUpdateMode is SubViewport.UpdateMode.Once or SubViewport.UpdateMode.Disabled),
            $"nodes={baker?.BakedNodeCount}/{decor} tiles={baker?.DecorTiles.Count} planes={baker?.DecorLayers.Count} mb={(baker?.DecorBytes ?? 0) / (1024 * 1024)}");

        var pickups = _w.Nodes.Pickups;
        var kittens = pickups.Where(p => p.Kind == EddyBoomOver.Core.Level.PickupKind.GoldenKitten).Select(p => p.Sprite).Distinct().ToList();
        Check("PF-14 pickups drawn from one shared texture per kind", pickups.Count > 0 && pickups.All(p => p.Sprite is not null) && kittens.Count == 1,
            $"pickups={pickups.Count} kittenTextures={kittens.Count}");
    }

    /// <summary>
    /// PF-18: with several physics ticks per rendered frame (240 Hz capped at 30 fps), an animated enemy on screen
    /// rebuilds its drawing at most once per frame, not once per tick.
    /// </summary>
    private async Task CheckRedrawOncePerFrame()
    {
        await Alive();
        Teleport(1640f, _w.Layout.RopeBridges[0].SurfaceY(1640f) - 4f, 1);
        int hz = Engine.PhysicsTicksPerSecond, steps = Engine.MaxPhysicsStepsPerFrame, maxFps = Engine.MaxFps;
        Engine.PhysicsTicksPerSecond = 240;
        Engine.MaxPhysicsStepsPerFrame = 16;
        Engine.MaxFps = 30;
        int draws = 0;
        void OnDraw() => draws++;
        Octo.Draw += OnDraw;
        ulong frame0 = Engine.GetProcessFrames(), tick0 = Engine.GetPhysicsFrames();
        for (int i = 0; i < 10; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ulong frames = Engine.GetProcessFrames() - frame0, ticks = Engine.GetPhysicsFrames() - tick0;
        Octo.Draw -= OnDraw;
        Engine.PhysicsTicksPerSecond = hz;
        Engine.MaxPhysicsStepsPerFrame = steps;
        Engine.MaxFps = maxFps;
        Check("PF-18 enemy redrawn at most once per frame", ticks > frames * 2 && draws > 0 && (ulong)draws <= frames + 1,
            $"draws={draws} frames={frames} ticks={ticks}");
    }

    /// <summary>
    /// PF-11: physics runs at the selected tick rate. PF-10: during a double jump the spin advances on
    /// every rendered frame, not only on physics ticks (headless renders faster than the tick rate).
    /// </summary>
    private async Task CheckSmoothJumpAnimation()
    {
        var args = OS.GetCmdlineUserArgs();
        int hz = TickRate.Select(args, FxQuality.Select(args, Engine.GetArchitectureName()));
        Check("PF-11 physics tick rate", Engine.PhysicsTicksPerSecond == hz && Engine.MaxPhysicsStepsPerFrame == TickRate.MaxStepsPerFrame(hz),
            $"hz={Engine.PhysicsTicksPerSecond} steps={Engine.MaxPhysicsStepsPerFrame}");

        Hold(JumpWhile(0f), 0.05f);
        await Seconds(0.3f);
        Hold(JumpWhile(0f), 0.05f);
        await Until(() => P.Visual.FlipProgress > 0f, 0.3f);

        int frames = 0, changed = 0;
        ulong ticks0 = Engine.GetPhysicsFrames();
        float last = P.Visual.FlipProgress;
        while (P.Visual.FlipProgress > 0.05f && frames < 120)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            frames++;
            if (P.Visual.FlipProgress != last) changed++;
            last = P.Visual.FlipProgress;
        }

        ulong ticks = Engine.GetPhysicsFrames() - ticks0;
        Check("PF-10 jump animation advances every rendered frame", frames >= 5 && changed >= frames - 1,
            $"frames={frames} changed={changed} ticks={ticks}");
        Release();
        await Until(P.IsOnFloor, 2f);
    }

    /// <summary>CP-11: every enemy animates on each rendered frame, and holds its pose while the hit-stop freezes the simulation.</summary>
    private async Task CheckActorClock()
    {
        var actors = _w.FindChildren("*", "", true, false).OfType<IAnimatedActor>().ToArray();
        var last = actors.Select(a => a.AnimTime).ToArray();
        int still = 0;
        for (int f = 0; f < 6; f++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            for (int i = 0; i < actors.Length; i++)
            {
                // The first frame only takes the reference: it may resume before or after the actors.
                if (f > 0 && actors[i].AnimTime <= last[i]) still++;
                last[i] = actors[i].AnimTime;
            }
        }

        Check("CP-11 enemies animate every rendered frame", actors.Length > 0 && still == 0, $"actors={actors.Length} still={still}");

        _w.SetPhysicsProcess(false);
        ActorClock.Frozen = true;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var held = actors.Select(a => a.AnimTime).ToArray();
        for (int f = 0; f < 4; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check("CP-11 enemies hold their pose while frozen", actors.Select((a, i) => a.AnimTime == held[i]).All(same => same));
        ActorClock.Frozen = false;
        _w.SetPhysicsProcess(true);
    }

    /// <summary>PF-02: the frame right after a teleport already shows the camera at its destination.</summary>
    private async Task CheckTeleportNotInterpolated()
    {
        Teleport(2400f, 1500f);
        var target = GetViewport().GetCamera2D().GlobalPosition;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var vp = GetViewport();
        var shown = vp.CanvasTransform.AffineInverse() * (vp.GetVisibleRect().Size * 0.5f);
        Check("PF-02 teleport not interpolated", shown.DistanceTo(target) < 40f, $"shown={shown} target={target}");
        await Ticks60(2);
    }

    // ================================================================= screenshots

    private async Task Screenshots(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        await Seconds(1.2f);
        await Shot(dir, "01-start.png");

        // Bomb cat with lit fuse chasing the hero.
        Teleport(640f, 1500f, 1);
        await Until(() => Cat(0).Model.State == BombCatState.FuseLit, 3f);
        await Seconds(0.4f);
        await Shot(dir, "02-bomb-cat.png");
        Teleport(Cat(0).Model.Position.X - 105f, 1500f, 1);
        Hold(Attack, 0.05f);
        await Until(() => P.Swing.IsHitboxActive && Cat(0).Model.State == BombCatState.Batted, 1f);
        await Ticks60(3);
        await Shot(dir, "03-whack.png");
        await Until(() => Cat(0).Model.State == BombCatState.Exploded, 3f);
        await Ticks60(4);
        await Shot(dir, "04-boum.png");
        await Alive();

        // Rope bridge with the octopus up.
        Teleport(1640f, _w.Layout.RopeBridges[0].SurfaceY(1640f) - 4f, 1);
        await Until(() => Octo.Model.Phase == OctopusPhase.Up, 6f);
        await Seconds(0.3f);
        await Shot(dir, "05-bridge-octopus.png");

        // Gueule-Plante telegraph + scaffolds + TNT.
        await Alive();
        Teleport(2780f, 1500f, 1);
        await Until(() => Chomper.Model.JawOpenness > 0.85f, 4f);
        await Shot(dir, "06-gueule-plante.png");

        // Death gag.
        await Alive();
        Teleport(3250f, 1650f, 1);
        await Until(() => _w.Lives.IsDead, 2f);
        await Seconds(0.35f);
        await Shot(dir, "07-game-over.png");
        await Until(() => !_w.Lives.IsDead, 2f);

        // Rope alcove.
        await Alive();
        await Seconds(1.1f);
        Teleport(5400f, 1550f, 1);
        await HoldUntil(Move(0f, -1f), () => P.Feet.Y < 1200f, 2f);
        Hold(Move(0f, 0f));
        await Seconds(0.2f);
        await Shot(dir, "08-rope.png");

        // Pause & level complete overlays.
        GetTree().Paused = true;
        await Ticks60(2);
        await Shot(dir, "09-pause.png");
        GetTree().Paused = false;
        Teleport(_w.Layout.Exit.X - 300f, _w.Layout.Exit.Y, 1);
        await HoldUntil(Move(1f), () => _w.IsComplete, 3f);
        await Seconds(1.6f);
        await Shot(dir, "10-complete.png");
        GetTree().Quit();
    }

    // ================================================================= fx close-ups (spec 007)

    private async Task FxShots(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        await Seconds(1.0f);

        // Run cycle with footstep dust, then a jump and a double jump.
        Hold(Move(1f));
        await Seconds(0.45f);
        await Shot(dir, "a1-run.png");
        Hold(JumpWhile(1f), 0.3f);
        await Seconds(0.22f);
        await Shot(dir, "a2-jump.png");
        Release();
        await Until(() => P.IsOnFloor(), 2f);
        await Ticks60(3);
        await Shot(dir, "a3-land.png");

        // Lit Chat-Bombe, then the whack with its smear, sparks and fire trail.
        Teleport(640f, 1500f, 1);
        await Until(() => Cat(0).Model.State == BombCatState.FuseLit, 3f);
        await Seconds(0.5f);
        await Shot(dir, "b1-fuse-lit.png");
        Teleport(Cat(0).Model.Position.X - 105f, 1500f, 1);
        Hold(Attack, 0.05f);
        await Until(() => Cat(0).Model.State == BombCatState.Batted, 1f);
        await Ticks60(2);
        await Shot(dir, "b2-whack.png");
        await Ticks60(9);
        await Shot(dir, "b3-fire-trail.png");
        await Until(() => Cat(0).Model.State == BombCatState.Exploded, 3f);
        await Alive();

        // Mushroom cloud, frame by frame: the second cat blows up at a safe distance.
        var cat = Cat(1);
        Teleport(cat.Model.Position.X - 420f, cat.Model.Position.Y, 1);
        await Seconds(0.5f);
        cat.Model.Explode();
        float[] times = [0.05f, 0.18f, 0.45f, 0.8f, 1.1f, 1.45f, 1.75f];
        float elapsed = 0f;
        for (int i = 0; i < times.Length; i++)
        {
            await Seconds(times[i] - elapsed);
            elapsed = times[i];
            await Shot(dir, $"c{i + 1}-boom-{(int)(times[i] * 100):000}.png");
        }

        // TNT.
        await Alive();
        var tnt = _w.Nodes.Tnts[0];
        Teleport(tnt.Model.Position.X - 70f, tnt.Model.Position.Y, 1);
        await Ticks60(2);
        Hold(Attack, 0.05f);
        await Until(() => tnt.Model.State == TntState.Primed, 1f);
        await Seconds(0.3f);
        await Shot(dir, "d1-tnt-primed.png");
        Teleport(2650f, 1500f, 1);
        await Until(() => tnt.Model.State == TntState.Exploded, 2f);
        await Seconds(0.3f);
        await Shot(dir, "d2-kaboom.png");

        // Octopus and Gueule-Plante.
        await Alive();
        await Seconds(1.2f);
        Teleport(1640f, _w.Layout.RopeBridges[0].SurfaceY(1640f) - 4f, 1);
        await Until(() => Octo.Model.Phase == OctopusPhase.Rising, 8f);
        await Seconds(0.25f);
        await Shot(dir, "e1-octopus.png");
        await Alive();
        Teleport(2780f, 1500f, 1);
        await Until(() => Chomper.Model.JawOpenness > 0.85f, 4f);
        await Shot(dir, "e2-gueule-plante.png");

        // Victory pose.
        await Alive();
        Teleport(_w.Layout.Exit.X - 200f, _w.Layout.Exit.Y, 1);
        await HoldUntil(Move(1f), () => _w.IsComplete, 3f);
        await Seconds(0.5f);
        await Shot(dir, "f1-victory.png");
        GetTree().Quit();
    }

    // ================================================================= demo run

    private async Task EnsureNear(float x, float y)
    {
        if (P.IsDead) await Until(() => !P.IsDead, 2f);
        if (NVec.Distance(P.Feet, new NVec(x, y)) > 320f) Teleport(x, y);
        await Ticks60(1);
    }

    private async Task PerfBench(string arg)
    {
        // "still" (standing at spawn: isolates rendering cost) or the demo route; "still,FILE" / "FILE" also writes the results.
        bool still = arg.StartsWith("still");
        string file = still ? (arg.Contains(',') ? arg.Split(',', 2)[1] : "") : arg;
        var probe = new PerfProbe();
        await Seconds(1.5f);
        GetTree().Root.AddChild(probe);
        probe.Label = () => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{P.Feet.X:0}");
        probe.Begin();
        if (still) await Seconds(6f);
        else await DemoRoute();
        probe.End();
        var summary = probe.Stats.Summary();
        GD.Print($"[perfbench] fx={EddyBoomOver.Game.Fx.FxSystem.Current?.Quality.Name} {summary}");
        if (!string.IsNullOrEmpty(file))
        {
            System.IO.File.AppendAllText(file, $"fx={EddyBoomOver.Game.Fx.FxSystem.Current?.Quality.Name} {summary}\n");
            System.IO.File.WriteAllText(System.IO.Path.ChangeExtension(file, ".csv"), probe.Csv);
        }

        // PF-06: average managed allocations must stay under budget, or the GC pauses during play.
        bool ok = probe.Stats.WithinAllocBudget;
        if (!ok) GD.PrintErr($"[perfbench] FAILED PF-06: {probe.Stats.AvgAllocBytes / 1024f:0.0} KB/frame > {FrameStats.AllocBudgetBytes / 1024} KB");
        GetTree().Quit(ok ? 0 : 1);
    }

    /// <summary>
    /// PF-16: stands still and hides one layer at a time, reporting the real (wall-clock) frame time, the game time
    /// actually simulated, render CPU / GPU time, draw calls and primitives. Shows where the frame budget goes.
    /// </summary>
    private async Task PerfDiag()
    {
        var vp = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(vp, true);
        GD.Print($"[perfdiag] window={DisplayServer.WindowGetSize()} viewport={GetViewport().GetVisibleRect().Size} hz={Engine.PhysicsTicksPerSecond}");
        var level = _w.GetNode<Node2D>("Level");
        var baked = Render.StaticArtBaker.Current?.DecorLayers ?? [];
        (string Name, Func<IEnumerable<CanvasItem>> Items)[] layers =
        [
            ("(rien)", () => []),
            ("Fond", () => _w.GetNode<CanvasLayer>("Background").GetChildren().OfType<CanvasItem>()),
            ("Décor précuit", () => baked),
            ("Bassins", () => level.GetChildren().OfType<ToxicPitNode>()),
            ("Ennemis", () => level.GetChildren().Where(n => n is BombCatNode or ChomperNode or OctopusNode or TntNode).OfType<CanvasItem>()),
            ("Pickups", () => level.GetChildren().OfType<PickupNode>()),
            ("Checkpoints", () => level.GetChildren().OfType<CheckpointNode>()),
            ("Perso", () => [P]),
            ("Effets", () => _w.GetChildren().OfType<EddyBoomOver.Game.Fx.FxSystem>()),
            ("Atmosphère", () => _w.GetChildren().OfType<SwampAtmosphereLayer>().SelectMany(l => l.GetChildren().OfType<CanvasItem>())),
            ("HUD", () => _w.GetChildren().OfType<EddyBoomOver.Game.UI.Hud>().SelectMany(l => l.GetChildren().OfType<CanvasItem>())),
            ("TOUT", () => _w.GetChildren().OfType<CanvasItem>().Concat(_w.GetChildren().OfType<CanvasLayer>().SelectMany(l => l.GetChildren().OfType<CanvasItem>()))),
        ];
        await Seconds(2f);
        foreach (var (name, items) in layers)
        {
            var list = items().ToList();
            foreach (var c in list) c.Visible = false;
            await Seconds(0.6f);
            double game = 0, gpu = 0, rcpu = 0, calls = 0, prims = 0;
            int n = 0;
            ulong t0 = Time.GetTicksUsec();
            while (Time.GetTicksUsec() - t0 < 2_000_000)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                game += GetProcessDeltaTime() * 1000.0;
                gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp);
                rcpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp);
                calls += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
                prims += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
                n++;
            }

            double wall = (Time.GetTicksUsec() - t0) / 1000.0;
            GD.Print(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"[perfdiag] masqué={name,-14} image={wall / n,6:0.0}ms fps={n * 1000.0 / wall,5:0.0} ralenti={Math.Max(0, 100 * (1 - game / wall)),4:0}% renderCPU={rcpu / n,5:0.0} GPU={gpu / n,5:0.0} drawcalls={calls / n,6:0} prims={prims / n,8:0}"));
            foreach (var c in list) c.Visible = true;
        }

        GetTree().Quit(0);
    }

    private async Task Demo()
    {
        await Seconds(1.5f);
        await DemoRoute();
        GetTree().Quit();
    }

    private async Task DemoRoute()
    {
        if (_w.Layout.Theme == Core.Level.LevelTheme.Beach)
        {
            await BeachDemoRoute();
            return;
        }

        // 1. Meadow: kittens + pliers, defuse the first Chat-Bombe.
        await HoldUntil(Move(1f), () => CatDist(0) < 260f || P.Feet.X > 1000f, 4f);
        await Until(() => CatDist(0) < 125f, 3f);
        await Tap(DefuseIn);
        await Seconds(0.9f);

        // 2. Ladder to the ledge, tacocat, back down.
        await EnsureNear(1000f, 1500f);
        await HoldUntil(Move(1f), () => P.Feet.X > 1180f, 2f);
        await HoldUntil(Move(0f, -1f), () => P.Feet.Y <= 1101f && P.IsOnFloor() && !P.Motor.IsClimbing, 2.5f);
        await HoldUntil(Move(-1f), () => P.Feet.X < 760f, 1.5f);
        await Seconds(0.2f);
        await HoldUntil(Move(1f), () => P.Feet.X > 1290f && P.IsOnFloor() && P.Feet.Y > 1400f, 3f);

        // 3. Rope bridge: wait for the octopus to sink, then cross.
        await HoldUntil(Move(1f), () => P.Feet.X > 1620f, 2f);
        await Until(() => Octo.Model.Phase == OctopusPhase.Sinking, 6f);
        await Until(() => Octo.Model.Phase == OctopusPhase.Submerged, 2f);
        await HoldUntil(Move(1f), () => P.Feet.X > 2700f, 3f);

        // 4. Gueule-Plante: wait right after a snap, bonk it, jump to the scaffold.
        await EnsureNear(2700f, 1500f);
        await HoldUntil(Move(1f), () => P.Feet.X > 2830f, 1f);
        await Until(() => Chomper.Model.State == ChomperState.Snapping, 3f);
        await Until(() => Chomper.Model.State == ChomperState.Waiting, 1f);
        await HoldUntil(Move(1f), () => P.Feet.X > 2905f, 0.6f);
        await Tap(Attack);
        await Seconds(0.25f);
        await HoldUntil(Move(1f), () => P.Feet.X > 3065f, 1f);
        Hold(JumpWhile(1f), 0.35f);
        await Seconds(0.35f);
        await HoldUntil(Move(1f), () => P.Feet.X > 3275f && P.IsOnFloor(), 1.5f);

        // 5. TNT: whack it and flee across the scaffolds to the cliff.
        await EnsureNear(3280f, 1380f);
        await Tap(Attack);
        await HoldUntil(Move(1f), () => P.Feet.X > 3430f, 1f);
        Hold(JumpWhile(1f), 0.35f);
        await Seconds(0.35f);
        await HoldUntil(Move(1f), () => P.Feet.X > 3790f, 1.5f);
        Hold(JumpWhile(1f), 0.4f);
        await Seconds(0.4f);
        await HoldUntil(Move(1f), () => P.Feet.X > 3990f && P.IsOnFloor(), 1.5f);
        await Seconds(0.3f);

        // 6. Cliff: grab pliers, whack the second Chat-Bombe off the cliff.
        await EnsureNear(4000f, 1100f);
        await HoldUntil(Move(1f), () => CatDist(1) < 150f || P.Feet.X > 4550f, 3f);
        await Tap(Attack);
        await Seconds(1.6f);

        // 7. Drop to the lowland, climb the rope to the alcove.
        await HoldUntil(Move(1f), () => P.Feet.X > 4760f, 2f);
        await HoldUntil(Move(1f), () => P.Feet.X > 5392f && P.IsOnFloor(), 3f);
        await EnsureNear(5400f, 1550f);
        await HoldUntil(Move(0f, -1f), () => P.Feet.Y <= 901f && P.IsOnFloor() && !P.Motor.IsClimbing, 3f);
        await HoldUntil(Move(-1f), () => P.Feet.X < 5200f, 1f);
        await Seconds(0.3f);
        await HoldUntil(Move(1f), () => P.Feet.X > 5470f && P.IsOnFloor() && P.Feet.Y > 1500f, 3f);

        // 8. TNT pair: whack, run back, KABOOM x2, then EXIT.
        await HoldUntil(Move(1f), () => P.Feet.X > 5870f, 2f);
        await Tap(Attack);
        await HoldUntil(Move(-1f), () => P.Feet.X < 5600f, 1.5f);
        await Until(() => _w.Nodes.Tnts.Skip(1).All(t => t.Model.State == TntState.Exploded), 2f);
        await Seconds(0.6f);
        await HoldUntil(Move(1f), () => _w.IsComplete, 5f);
        await Seconds(3.5f);
    }
}
