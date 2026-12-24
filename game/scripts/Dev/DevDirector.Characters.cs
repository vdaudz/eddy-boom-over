using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Player;
using EddyBoomOver.Core.World;
using EddyBoomOver.Game.Actors;
using Godot;

namespace EddyBoomOver.Game.Dev;

/// <summary>
/// <c>--charshots=DIR</c> (spec 019): the camera sticks to one character at a time; every strip is a contact sheet of
/// consecutive rendered frames, so that pops between poses show up. Also prints the draw calls of each character alone.
/// Run once per level: 1-1 (Eddy, Chat-Bombe, Gueule-Plante, Pieuvre), 2-1 (Chat-Baraqué, boss), P-1 (Grenadier).
/// <c>--only=GROUP</c> restricts the run to one group.
/// </summary>
public partial class DevDirector
{
    private const int Cell = 300;
    private Camera2D _close = null!;
    private string _charDir = "";

    private async Task CharacterShots(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        _charDir = dir;
        foreach (var layer in _w.GetChildren().OfType<CanvasLayer>())
            if (layer is not World.BackgroundNode) layer.Visible = false;
        _close = new Camera2D { IgnoreRotation = true, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off };
        _w.AddChild(_close);
        _close.MakeCurrent();
        await Seconds(0.8f);

        // --only=eddy|plante|pieuvre|chat|baraque|boss|plage|monstre: one group per process, so that they can run side by side.
        string only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?.Split('=', 2)[1] ?? "";
        bool Wants(string group) => only == "" || only == group;
        var theme = _w.Layout.Theme;
        if (theme == Core.Level.LevelTheme.Swamp)
        {
            if (Wants("eddy")) await EddyStrips();
            if (Wants("plante")) await ChomperStrips();
            if (Wants("pieuvre")) await OctopusStrips();
            if (Wants("chat")) await CatStrips();
        }
        else if (theme == Core.Level.LevelTheme.Hell)
        {
            if (Wants("baraque")) await BuffCatStrips();
            if (Wants("boss")) await BossStrips();
        }
        else
        {
            if (Wants("plage")) await BeachEnemyStrips();
            if (Wants("monstre")) await MonsterStrips();
        }

        GetTree().Quit(0);
    }

    /// <summary>Contact sheet of <paramref name="count"/> frames, one out of <paramref name="every"/>, centered on a node.</summary>
    private async Task Strip(string name, Node2D target, int count, int every = 1, float zoom = 2.4f, Vector2? offset = null, int columns = 8, int cell = Cell)
    {
        int rows = (count + columns - 1) / columns;
        var sheet = Image.CreateEmpty(columns * cell, rows * cell, false, Image.Format.Rgba8);
        _close.Zoom = new Vector2(zoom, zoom);
        void Follow() => _close.GlobalPosition = target.GlobalPosition + (offset ?? new Vector2(0f, -58f));
        Follow();
        for (int i = 0; i < count; i++)
        {
            for (int k = 0; k < every; k++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Follow();
                _close.ForceUpdateScroll();
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }

            var img = GetViewport().GetTexture().GetImage();
            img.Convert(Image.Format.Rgba8);
            var from = new Rect2I((img.GetWidth() - cell) / 2, (img.GetHeight() - cell) / 2, cell, cell);
            sheet.BlitRect(img, from, new Vector2I(i % columns * cell, i / columns * cell));
        }

        var err = sheet.SavePng(System.IO.Path.Combine(_charDir, name + ".png"));
        GD.Print($"[charshots] {name} {err}");
    }

    /// <summary>Draw calls of a character alone: everything else is hidden for a few frames.</summary>
    private async Task CountDrawCalls(string name, Node2D target)
    {
        var hidden = new List<CanvasItem>();
        void Hide(Node parent)
        {
            foreach (var child in parent.GetChildren())
            {
                if (child == target || child == this || child is Camera2D) continue;
                if (child.IsAncestorOf(target)) Hide(child);
                else if (child is CanvasItem { Visible: true } item) { item.Visible = false; hidden.Add(item); }
                else if (child is CanvasLayer) Hide(child);
            }
        }

        Hide(_w);
        _close.Zoom = Vector2.One;
        _close.GlobalPosition = target.GlobalPosition;
        double calls = 0;
        const int frames = 20;
        for (int i = 0; i < frames; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (i >= 5) calls += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        }

        GD.Print($"[charshots] drawcalls {name} = {calls / (frames - 5):0}");
        foreach (var item in hidden) item.Visible = true;
    }

    private async Task EddyStrips()
    {
        float x = _w.Layout.PlayerSpawn.X, y = _w.Layout.PlayerSpawn.Y;
        foreach (var cat in _w.Nodes.Cats) cat.Model.Hex(); // nobody disturbs the hero
        Release();
        await Seconds(0.3f);
        await CountDrawCalls("Eddy", P);
        await Strip("eddy-1-idle", P, 1, zoom: 6f, cell: 860, columns: 1);
        Teleport(x, y);
        Hold(Move(1f));
        await Strip("eddy-2-start-run", P, 24);
        Teleport(x, y);
        Hold(Move(1f));
        await Seconds(0.35f);
        await Strip("eddy-3-run-close", P, 1, zoom: 6f, cell: 860, columns: 1);
        Teleport(x, y);
        Hold(JumpWhile(1f), 0.3f);
        await Strip("eddy-4-jump-fall-land", P, 48);
        Teleport(x, y);
        await Seconds(0.3f);
        Hold(JumpWhile(0f), 0.1f);
        await Seconds(0.25f);
        Hold(JumpWhile(0f), 0.1f);
        await Strip("eddy-5-double-jump", P, 24);
        await Until(P.IsOnFloor, 2f);
        await Seconds(0.3f);
        Hold(Attack, 0.05f);
        await Strip("eddy-6-swing", P, 24);
        Hold(Attack, 0.05f);
        await Seconds(0.1f);
        await Strip("eddy-7-swing-close", P, 1, zoom: 5f, cell: 860, columns: 1);
        await Seconds(0.5f);
        P.StartDefuse();
        await Strip("eddy-8-defuse", P, 32);
        P.StartDefuse();
        await Seconds(0.2f);
        await Strip("eddy-9-defuse-close", P, 1, zoom: 6f, cell: 860, columns: 1);
        Hold(Move(1f));
        await Seconds(0.3f);
        Hold(Move(-1f));
        await Strip("eddy-a-turn", P, 16);
        Release();
        if (_w.Layout.Climbables.Count > 0)
        {
            var c = _w.Layout.Climbables[0].Rect;
            Teleport(c.Center.X, c.Bottom - 10f);
            Hold(Move(0f, -1f));
            await Seconds(0.25f);
            await Strip("eddy-b-climb", P, 16, every: 2);
            Release();
        }

        Teleport(x, y);
        await Seconds(0.4f);
        P.Die(Core.Progress.DeathCause.Explosion);
        await Seconds(0.3f);
        await Strip("eddy-c-death", P, 1, zoom: 4f, cell: 860, columns: 1);
        P.Respawn(new Vector2(x, y));
    }

    /// <summary><c>--charreel</c>: same script every time, so that two versions can be compared side by side.</summary>
    private async Task EddyReel()
    {
        foreach (var layer in _w.GetChildren().OfType<CanvasLayer>())
            if (layer is not World.BackgroundNode) layer.Visible = false;
        foreach (var cat in _w.Nodes.Cats) cat.Model.Hex();
        float x = _w.Layout.PlayerSpawn.X, y = _w.Layout.PlayerSpawn.Y;
        // A child of the player: the camera never lags behind the action.
        var close = new Camera2D { Zoom = new Vector2(4f, 4f), Position = new Vector2(0f, -62f), IgnoreRotation = true };
        P.AddChild(close);
        close.MakeCurrent();
        Teleport(x, y);
        await Seconds(1.2f);
        await Moves();
        if (_w.Layout.Climbables.Count > 0)
        {
            var c = _w.Layout.Climbables[0].Rect;
            Teleport(c.Center.X, c.Bottom - 10f);
            Hold(Move(0f, -1f));
            await Seconds(0.9f);
            Release();
        }

        Teleport(x, y);
        P.StartDefuse();
        await Seconds(1f);
        Engine.TimeScale = 0.3;
        await Moves();
        Engine.TimeScale = 1.0;

        async Task Moves()
        {
            Teleport(x, y);
            Hold(Move(1f));
            await Seconds(0.75f);
            Hold(Move(-1f));
            await Seconds(0.6f);
            Release();
            await Seconds(0.35f);
            Hold(JumpWhile(0f), 0.3f);
            await Seconds(0.45f);
            Hold(JumpWhile(0f), 0.1f);
            await Until(P.IsOnFloor, 2f);
            await Seconds(0.4f);
            Hold(Attack, 0.05f);
            await Seconds(0.6f);
        }
    }

    private async Task ChomperStrips()
    {
        var chomper = _w.Nodes.Chompers[0];
        Teleport(_w.Layout.PlayerSpawn.X, _w.Layout.PlayerSpawn.Y);
        await Until(() => chomper.Model.State == ChomperState.Snapping, 4f);
        await CountDrawCalls("Gueule-Plante", chomper);
        await Until(() => chomper.Model.State == ChomperState.Waiting && chomper.Model.JawOpenness > 0.4f, 4f);
        await Strip("plante-1-bite", chomper, 32, every: 2, zoom: 1.9f, offset: new Vector2(20f * chomper.Model.Facing, -76f));
        await Until(() => chomper.Model.JawOpenness > 0.8f, 4f);
        await Strip("plante-2-close", chomper, 1, zoom: 4.6f, offset: new Vector2(20f * chomper.Model.Facing, -76f), cell: 860, columns: 1);
        chomper.Model.Stun();
        await Strip("plante-3-stun", chomper, 16, every: 5, zoom: 1.9f, offset: new Vector2(20f * chomper.Model.Facing, -76f));
    }

    private async Task OctopusStrips()
    {
        var octo = _w.Nodes.Octopuses[0];
        await Until(() => octo.Model.Phase == OctopusPhase.Rising, 5f);
        await Strip("pieuvre-1-rise", octo, 16, every: 4, zoom: 0.72f, offset: new Vector2(0f, -140f));
        await Until(() => octo.Model.Phase == OctopusPhase.Up, 5f);
        await CountDrawCalls("Pieuvre", octo);
        await Until(() => octo.Model.Phase == OctopusPhase.Up, 5f);
        await Strip("pieuvre-2-close", octo, 1, zoom: 1.9f, offset: new Vector2(0f, -150f), cell: 860, columns: 1);
        await Until(() => octo.Model.Phase == OctopusPhase.Sinking, 5f);
        await Strip("pieuvre-3-sink", octo, 8, every: 4, zoom: 0.72f, offset: new Vector2(0f, -140f));
    }

    private async Task CatStrips()
    {
        // A cat of its own for the shoot, on the start meadow.
        float x = _w.Layout.PlayerSpawn.X, y = _w.Layout.PlayerSpawn.Y;
        var def = _w.Layout.BombCats[0] with { Feet = new(x + 500f, y), PatrolMinX = x + 380f, PatrolMaxX = x + 620f };
        var cat = BombCatNode.Create(77, def);
        _w.AddChild(cat);
        const float dt = 1f / 60f;
        var feet = new System.Numerics.Vector2(x, y);
        void Live() => cat.Tick((float)GetPhysicsProcessDeltaTime(), feet, true);
        GetTree().PhysicsFrame += Live;
        await Seconds(0.8f);
        await CountDrawCalls("Chat-Bombe", cat);
        await Strip("chat-1-close", cat, 1, zoom: 7f, offset: new Vector2(0f, -40f), cell: 860, columns: 1);
        await Strip("chat-2-patrol", cat, 16, every: 2, zoom: 3f, offset: new Vector2(0f, -40f));
        feet = new(cat.GlobalPosition.X - 240f, y);
        await Strip("chat-3-fuse", cat, 32, zoom: 3f, offset: new Vector2(0f, -44f));
        await Strip("chat-4-fuse-close", cat, 1, zoom: 7f, offset: new Vector2(0f, -46f), cell: 860, columns: 1);
        cat.Model.Defuse();
        await Strip("chat-5-defused", cat, 24, zoom: 3f, offset: new Vector2(0f, -44f));
        cat.QueueFree();
        cat = BombCatNode.Create(78, def);
        _w.AddChild(cat);
        await Seconds(0.3f);
        cat.Bat(1);
        await Strip("chat-6-batted", cat, 16, every: 1, zoom: 3f, offset: new Vector2(0f, -40f));
        cat.QueueFree();
        GetTree().PhysicsFrame -= Live;
        await Seconds(dt);
    }

    private async Task BuffCatStrips()
    {
        var buff = _w.Nodes.BuffCats[0];
        var o = new Vector2(0f, -76f);
        await CountDrawCalls("Chat-Baraqué", buff);
        await Strip("baraque-1-close", buff, 1, zoom: 4.6f, offset: o, cell: 860, columns: 1);
        await Strip("baraque-2-patrol", buff, 16, every: 2, zoom: 1.9f, offset: o);
        Teleport(buff.Model.Position.X + 300f * buff.Model.Direction, buff.Model.Position.Y);
        await Until(() => buff.Model.State == BuffCatState.Flexing, 3f);
        await Strip("baraque-3-flex-charge", buff, 48, every: 2, zoom: 1.9f, offset: o);
        buff.Model.OnStomped();
        await Strip("baraque-4-dazed", buff, 16, every: 4, zoom: 1.9f, offset: o);
        buff.Model.DefeatByBlast();
        await Strip("baraque-5-defeat", buff, 8, every: 3, zoom: 1.9f, offset: o);
    }

    private async Task BossStrips()
    {
        if (_w.Nodes.Boss is not { } boss) return;
        var arena = boss.Model.Arena;
        Teleport(arena.DefuseButtonFeet.X - 60f, arena.DefuseButtonFeet.Y);
        await Until(() => boss.Model.State == BossState.Active, 4f);
        await Seconds(0.3f);
        await Strip("boss-1-close", boss, 1, zoom: 1.75f, offset: new Vector2(0f, -200f), cell: 860, columns: 1);
        await CountDrawCalls("Boss", boss);
        await Strip("boss-2-active", boss, 16, every: 4, zoom: 0.6f, offset: new Vector2(0f, -200f));
        await Until(() => boss.Model.LaserPhase == BossLaserPhase.Telegraph, 4f);
        _w.ApplyMagic(Core.Magic.MagicEffect.Monster); // survives the lasers: a death would reset the boss
        await Strip("boss-3-laser", boss, 24, every: 6, zoom: 0.6f, offset: new Vector2(0f, -200f));
        Teleport(arena.ArenaTriggerX + 40f, arena.BossFeet.Y); // away from the button
        boss.Model.OnBombHit();
        await Strip("boss-4-dizzy", boss, 8, every: 8, zoom: 0.6f, offset: new Vector2(0f, -200f));
        for (int i = 0; i < SupremeBossCat.MaxHp; i++)
        {
            boss.Model.OnBombHit();
            boss.Model.PressDefuseButton();
            if (i > 0 && i < SupremeBossCat.MaxHp - 1)
            {
                await Seconds(SupremeBossCat.HurtDuration + 0.1f);
                continue;
            }

            await Strip(i == 0 ? "boss-5-hurt" : "boss-6-defeated", boss, 8, every: 5, zoom: 0.6f, offset: new Vector2(0f, -200f));
            if (i == 0) await Seconds(SupremeBossCat.HurtDuration + 0.1f);
        }
    }

    private async Task BeachEnemyStrips()
    {
        var g = _w.Nodes.Grenadiers[0];
        var o = new Vector2(0f, -70f);
        await CountDrawCalls("Grenadier", g);
        await Strip("grenadier-1-close", g, 1, zoom: 4.8f, offset: o, cell: 860, columns: 1);
        Teleport(g.Model.Feet.X - 420f, g.Model.Feet.Y);
        await Until(() => g.Model.State == GrenadierState.Aiming, 4f);
        await Strip("grenadier-2-aim-throw", g, 40, every: 2, zoom: 1.9f, offset: o);
        await Until(() => g.Model.AimProgress > 0.8f, 4f);
        await Strip("grenadier-3-aim-close", g, 1, zoom: 4.2f, offset: o, cell: 860, columns: 1);
        g.Model.Stun();
        await Strip("grenadier-4-stun", g, 16, every: 4, zoom: 1.9f, offset: o);
    }

    /// <summary>Eddy under the "Monstre" potion.</summary>
    private async Task MonsterStrips()
    {
        foreach (var other in _w.Nodes.Grenadiers) other.Model.Hex();
        Teleport(_w.Layout.PlayerSpawn.X, _w.Layout.PlayerSpawn.Y);
        _w.ApplyMagic(Core.Magic.MagicEffect.Monster);
        Hold(Move(1f));
        await Seconds(0.8f);
        await Strip("monstre-1-run", P, 16, every: 2, offset: new Vector2(0f, -70f), zoom: 1.7f);
    }
}
