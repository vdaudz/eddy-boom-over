using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Core.World;
using EddyBoomOver.Game.Input;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.UI;

/// <summary>
/// 16-bit retro pixel-art progression map (spec 012, Revision 3).
/// Virtual 480×270 canvas scaled with Nearest filtering, solid continuous routes (zero dots),
/// pixel-snapped animated sprites, and SNES-style framed UI panels.
/// </summary>
public partial class WorldMapNode : Control
{
    private static readonly Vector2 VirtualSize = new(WorldMapArt.VirtualWidth, WorldMapArt.VirtualHeight);

    private readonly WorldProgress _progress;
    private readonly WorldMapNavigator _nav = new();
    private readonly Action<string> _onLaunch;
    private readonly HoldCombo _quitCombo = new(1.0f);

    private ImageTexture? _mapTexture;
    private WorldMapPixelSprites? _sprites;

    private float _time;
    private int _heroFromIndex;
    private int _heroToIndex;
    private float _heroTravelT = 1f;
    private Vector2 _heroPos;
    private float _moveCooldown;
    private float _shakeTimer;
    private string? _toast;
    private float _toastTimer;

    private string? _mapShotPath;
    private int _shotFrames;
    private bool _shotTaken;

    public WorldMapNode() : this(new WorldProgress(), _ => { }) { }

    public WorldMapNode(WorldProgress progress, Action<string> onLaunch, string? initialSelection = null)
    {
        _progress = progress;
        _onLaunch = onLaunch;
        Name = "WorldMap";
        MouseFilter = MouseFilterEnum.Ignore;
        if (!string.IsNullOrEmpty(initialSelection)) _nav.SelectById(initialSelection);
        _heroFromIndex = _nav.SelectedIndex;
        _heroToIndex = _nav.SelectedIndex;
    }

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        TextureFilter = TextureFilterEnum.Nearest;

        var args = OS.GetCmdlineUserArgs();
        _mapShotPath = args.FirstOrDefault(a => a.StartsWith("--mapshot="))?.Split('=', 2)[1];

        bool beachUnlocked = _progress.IsUnlocked(LevelCatalog.BeachId);
        bool hellUnlocked = _progress.IsUnlocked(LevelCatalog.HellId);
        _mapTexture = WorldMapArt.BuildStaticMapTexture(beachUnlocked, hellUnlocked);
        _sprites = WorldMapArt.BuildSprites();

        _heroPos = NodePos(GetViewportRect().Size, _nav.SelectedNode);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        _moveCooldown = MathF.Max(0f, _moveCooldown - dt);
        _shakeTimer = MathF.Max(0f, _shakeTimer - dt);
        _toastTimer = MathF.Max(0f, _toastTimer - dt);

        var size = GetViewportRect().Size;

        var tree = GetTree();
        bool select = Godot.Input.IsActionPressed(ActionNames.Restart);
        bool start = Godot.Input.IsActionPressed(ActionNames.Pause);
        if (_quitCombo.Update(select, start, dt) || Godot.Input.IsActionJustPressed(ActionNames.Quit))
        {
            tree.Quit();
            return;
        }

        if (_mapShotPath is null && _moveCooldown <= 0f)
        {
            float mx = Godot.Input.GetAxis(ActionNames.MoveLeft, ActionNames.MoveRight);
            float my = Godot.Input.GetAxis(ActionNames.MoveUp, ActionNames.MoveDown);
            int prev = _nav.SelectedIndex;
            if (mx > 0.5f || my < -0.5f)
            {
                _nav.Move(1);
                _moveCooldown = 0.2f;
            }
            else if (mx < -0.5f || my > 0.5f)
            {
                _nav.Move(-1);
                _moveCooldown = 0.2f;
            }

            if (_nav.SelectedIndex != prev)
            {
                _heroFromIndex = prev;
                _heroToIndex = _nav.SelectedIndex;
                _heroTravelT = 0f;
            }
        }

        if (_mapShotPath is null && (Godot.Input.IsActionJustPressed(ActionNames.Jump) || (Godot.Input.IsActionJustPressed(ActionNames.Pause) && !select)))
        {
            switch (_nav.TryActivate(_progress, out var id))
            {
                case MapSelectResult.EnterLevel when id is not null:
                    _onLaunch(id);
                    return;
                case MapSelectResult.Locked:
                    _shakeTimer = 0.35f;
                    _toast = "FINIS 1-1 D'ABORD !";
                    _toastTimer = 1.6f;
                    break;
                case MapSelectResult.ComingSoon:
                    _shakeTimer = 0.28f;
                    _toast = "BIENTÔT !";
                    _toastTimer = 1.4f;
                    break;
            }
        }

        if (_heroTravelT < 1f)
            _heroTravelT = MathF.Min(1f, _heroTravelT + dt * 3.2f);
        var hp = WorldMapLayout.EvalHeroPosition(_heroFromIndex, _heroToIndex, _heroTravelT, new NVec(size.X, size.Y));
        _heroPos = new Vector2(hp.X, hp.Y);

        QueueRedraw();

        if (_mapShotPath is not null && !_shotTaken)
        {
            _shotFrames++;
            if (_shotFrames >= 8)
            {
                _shotTaken = true;
                _ = CaptureMapShot(_mapShotPath);
            }
        }
    }

    private async Task CaptureMapShot(string path)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var dir = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
        var img = GetViewport().GetTexture().GetImage();
        var err = img.SavePng(path);
        GD.Print($"[mapshot] {path} {err}");
        GetTree().Quit(err == Error.Ok ? 0 : 1);
    }

    private static Vector2 NodePos(Vector2 size, MapNodeDef n) => new(n.MapNormPos.X * size.X, n.MapNormPos.Y * size.Y);

    private static Vector2 Snap(Vector2 p, Vector2 px) => new(MathF.Floor(p.X / px.X) * px.X, MathF.Floor(p.Y / px.Y) * px.Y);

    private void BlitSprite(Texture2D tex, Vector2 center, Vector2 px, float extraScale = 1f)
    {
        var drawSize = tex.GetSize() * px * extraScale;
        var pos = Snap(center - drawSize * 0.5f, px);
        DrawTextureRect(tex, new Rect2(pos, drawSize), false);
    }

    public override void _Draw()
    {
        var size = GetViewportRect().Size;
        var px = size / VirtualSize;

        if (_mapTexture is not null)
            DrawTextureRect(_mapTexture, new Rect2(Vector2.Zero, size), false);

        if (_sprites is null) return;

        DrawAnimatedOverlay(size, px, _sprites);
        DrawNodes(size, px, _sprites);
        DrawRegionPlaques(size, px);
        DrawHeroMarker(px, _sprites);
        DrawTopRibbon(size, px, _sprites);
        DrawBottomCard(size, px);

        if (_toastTimer > 0f && _toast is not null)
        {
            float a = MathF.Min(1f, _toastTimer * 1.5f);
            Toon.Text(this, _heroPos + new Vector2(0f, -118f), _toast, 30, Palette.Gold with { A = a }, 7, HorizontalAlignment.Center, 500f);
        }

        if (_quitCombo.Progress > 0f)
        {
            DrawArc(new Vector2(size.X - 70f, size.Y - 70f), 36f, -Mathf.Pi / 2f, -Mathf.Pi / 2f + Mathf.Tau * _quitCombo.Progress, 32, Palette.TntRed, 10f, true);
        }
    }

    private void DrawAnimatedOverlay(Vector2 size, Vector2 px, WorldMapPixelSprites sprites)
    {
        // 1. Crisp blinking SNES sea glints (2-3 Hz rhythm).
        int blinkTick = (int)(_time * 3f);
        for (int i = 0; i < 14; i++)
        {
            if (((blinkTick + i * 3) & 3) != 0) continue;
            float gx = (18f + Toon.Hash(i, 61) * 440f) * px.X;
            float gy = (48f + Toon.Hash(i, 62) * 180f) * px.Y;
            float w = (i % 2 == 0 ? 6f : 4f) * px.X;
            var pos = Snap(new Vector2(gx, gy), px);
            DrawRect(new Rect2(pos, new Vector2(w, px.Y)), new Color("e8fffc") with { A = 0.72f });
        }

        // 2. Square pixel bubbles popping in the toxic swamp pool (1-1).
        var pool = new Vector2(109f * px.X, 169f * px.Y);
        for (int i = 0; i < 3; i++)
        {
            float phase = (_time * 0.9f + i * 0.34f) % 1f;
            int bs = phase < 0.5f ? 2 : 3;
            var bp = Snap(pool + new Vector2((Toon.Hash(i, 71) - 0.5f) * 28f * px.X, (Toon.Hash(i, 72) - 0.5f) * 16f * px.Y), px);
            var col = phase < 0.75f ? new Color("d6ff9e") : new Color("fffdf5");
            DrawRect(new Rect2(bp, new Vector2(bs * px.X, bs * px.Y)), col);
        }

        // 3. Pulsing lava pixel squares + rising square smoke + animated mini Boss Cat atop 2-1.
        var crater = new Vector2(286f * px.X, 130f * px.Y);
        int lavaTick = (int)(_time * 4f);
        for (int i = 0; i < 4; i++)
        {
            float ox = MathF.Floor((Toon.Hash(i + lavaTick % 2, 81) - 0.5f) * 22f);
            float oy = MathF.Floor((Toon.Hash(i + lavaTick % 3, 82) - 0.5f) * 6f);
            var lp = Snap(crater + new Vector2(ox * px.X, oy * px.Y), px);
            DrawRect(new Rect2(lp, new Vector2(2f * px.X, px.Y)), (i + lavaTick) % 2 == 0 ? new Color("fff6a8") : new Color("ff9b1a"));
        }

        for (int i = 0; i < 3; i++)
        {
            float p = (_time * 0.32f + i * 0.33f) % 1f;
            var sp = Snap(crater + new Vector2((9f + p * 18f) * px.X, (-6f - p * 24f) * px.Y), px);
            float s = (3f + MathF.Floor(p * 4f));
            DrawRect(new Rect2(sp, new Vector2(s * px.X, s * px.Y)), new Color("6e4d48") with { A = (1f - p) * 0.65f });
        }

        int bossFrame = ((int)(_time * 6f)) & 1;
        BlitSprite(sprites.BossCatFrames[bossFrame], crater + new Vector2(0f, -8f * px.Y), px, 1.0f);

        // 4. Crisp 16-bit pixel clouds drifting gently around World 3 (3-1).
        float cDrift = MathF.Round(MathF.Sin(_time * 0.9f) * 3f) * px.X;
        BlitSprite(sprites.Cloud, new Vector2(364f * px.X + cDrift, 86f * px.Y), px, 1.0f);
        BlitSprite(sprites.Cloud, new Vector2(448f * px.X - cDrift, 82f * px.Y), px, 1.0f);
        BlitSprite(sprites.Cloud, new Vector2(444f * px.X + cDrift, 162f * px.Y), px, 1.0f);
        BlitSprite(sprites.Cloud, new Vector2(368f * px.X - cDrift, 160f * px.Y), px, 1.0f);

        // Floating "?" above the coming-soon factory.
        float qBob = MathF.Round(MathF.Sin(_time * 2.8f) * 2f) * px.Y;
        Toon.Text(this, new Vector2(size.X * 0.845f, size.Y * 0.305f + qBob), "?", 60, Palette.White, 8, HorizontalAlignment.Center, 120f);
    }

    private void DrawNodes(Vector2 size, Vector2 px, WorldMapPixelSprites sprites)
    {
        int flagFrame = ((int)(_time * 5f)) & 1;

        for (int i = 0; i < _nav.Nodes.Count; i++)
        {
            var n = _nav.Nodes[i];
            var p = Snap(NodePos(size, n), px);
            bool sel = i == _nav.SelectedIndex;
            bool unlocked = _progress.IsUnlocked(n.Id);
            bool done = n.IsPlayable && _progress.GetRecord(n.Id).Completed;

            // Retro stepped selection brackets pulsing around the active node.
            if (sel)
            {
                bool big = ((int)(_time * 4f) & 1) == 0;
                float rx = (big ? 16f : 14f) * px.X;
                float ry = (big ? 10f : 9f) * px.Y;
                var selCol = unlocked ? Palette.Gold : Palette.TntRed;
                DrawPixelBrackets(p, rx, ry, px, selCol);
            }

            var padTex = !n.IsPlayable ? sprites.PadMystery
                : done ? sprites.PadGold
                : unlocked ? sprites.PadRed
                : sprites.PadLocked;
            BlitSprite(padTex, p, px, 1.0f);

            if (n.IsPlayable && unlocked)
            {
                var flagTex = done ? sprites.FlagGold[flagFrame] : sprites.FlagRed[flagFrame];
                BlitSprite(flagTex, p + new Vector2(5f * px.X, -11f * px.Y), px, 1.0f);
            }
            else if (!n.IsPlayable)
            {
                Toon.Text(this, p + new Vector2(0f, 7f), "?", 28, Palette.White, 6, HorizontalAlignment.Center, 60f);
            }
            else
            {
                BlitSprite(sprites.Padlock, p + new Vector2(0f, -6f * px.Y), px, 1.0f);
            }

            // Crisp retro pill label beneath each pad (plenty of inner breathing room).
            var pillW = 86f;
            var pillH = 38f;
            var pillRect = new Rect2(p.X - pillW * 0.5f, p.Y + 34f, pillW, pillH);
            DrawRetroBox(pillRect, n.HasBoss ? new Color("5a1a1a") : new Color("f7ecd0"), n.HasBoss ? Palette.LavaSurface : new Color("1c1614"), 2.5f);
            Toon.Text(this, new Vector2(p.X, pillRect.Position.Y + 26f), n.Id, 22, n.HasBoss ? Palette.LavaCore : Palette.Ink, 0, HorizontalAlignment.Center, pillW);

            if (n.HasBoss)
            {
                var bossRect = new Rect2(p.X - 38f, pillRect.End.Y + 4f, 76f, 28f);
                DrawRetroBox(bossRect, Palette.TntRed, Palette.Gold, 2.2f);
                Toon.Text(this, new Vector2(p.X, bossRect.Position.Y + 20f), "BOSS", 16, Palette.Gold, 2, HorizontalAlignment.Center, 76f);
            }
        }
    }

    private void DrawPixelBrackets(Vector2 center, float rx, float ry, Vector2 px, Color col)
    {
        float armX = 5f * px.X;
        float armY = 3f * px.Y;
        var ink = new Color("1c1614");
        void Corner(float sx, float sy)
        {
            var c = new Vector2(center.X + sx * rx, center.Y + sy * ry);
            var hPos = new Vector2(sx > 0 ? c.X - armX : c.X, sy > 0 ? c.Y - px.Y : c.Y);
            var vPos = new Vector2(sx > 0 ? c.X - px.X : c.X, sy > 0 ? c.Y - armY : c.Y);
            DrawRect(new Rect2(hPos - new Vector2(px.X * 0.5f, px.Y * 0.5f), new Vector2(armX + px.X, 2f * px.Y)), ink);
            DrawRect(new Rect2(vPos - new Vector2(px.X * 0.5f, px.Y * 0.5f), new Vector2(2f * px.X, armY + px.Y)), ink);
            DrawRect(new Rect2(hPos, new Vector2(armX, px.Y)), col);
            DrawRect(new Rect2(vPos, new Vector2(px.X, armY)), col);
        }

        Corner(-1f, -1f);
        Corner(1f, -1f);
        Corner(-1f, 1f);
        Corner(1f, 1f);
    }

    private void DrawRegionPlaques(Vector2 size, Vector2 px)
    {
        DrawPlaque(new Vector2(size.X * 0.175f, size.Y * 0.815f), "1 · MARAIS DE LA LITIÈRE", new Color("dff7c6"), 328f, px.X);
        DrawPlaque(new Vector2(size.X * 0.405f, size.Y * 0.478f), "ESCALE · PLAGE", new Color("e8fffb"), 220f, px.X);
        DrawPlaque(new Vector2(size.X * 0.595f, size.Y * 0.835f), "2 · L'ENFER DU VOLCAN", new Color("ffe4a8"), 312f, px.X);
        DrawPlaque(new Vector2(size.X * 0.845f, size.Y * 0.718f), "3 · BIENTÔT…", new Color("ded8ec"), 200f, px.X);
    }

    private void DrawPlaque(Vector2 center, string text, Color fill, float width, float border)
    {
        var r = new Rect2(center.X - width * 0.5f, center.Y - 19f, width, 36f);
        DrawRect(new Rect2(r.Position + new Vector2(border, border), r.Size), new Color("0f2230") with { A = 0.52f });
        DrawRetroBox(r, new Color("221c19") with { A = 0.94f }, fill with { A = 0.65f }, border);
        Toon.Text(this, new Vector2(center.X, center.Y + 6f), text, 19, fill, 3, HorizontalAlignment.Center, width - 14f);
    }

    private void DrawHeroMarker(Vector2 px, WorldMapPixelSprites sprites)
    {
        bool moving = _heroTravelT < 1f;
        float hop = moving
            ? MathF.Abs(MathF.Sin(_heroTravelT * MathF.PI * 2f)) * 24f
            : MathF.Abs(MathF.Sin(_time * 4.8f)) * 6f;
        float shake = _shakeTimer > 0f ? MathF.Round(MathF.Sin(_time * 55f) * 2f) * px.X : 0f;

        // Crisp dark pixel contact shadow beneath Eddy.
        var sp = Snap(_heroPos + new Vector2(shake, -1f * px.Y), px);
        DrawRect(new Rect2(sp + new Vector2(-5f * px.X, -px.Y), new Vector2(10f * px.X, 2f * px.Y)), new Color("1c1614") with { A = 0.45f });

        int frame = moving
            ? ((int)(_heroTravelT * 8f) & 1)
            : ((int)(_time * 3.5f) & 1);
        var eddyCenter = _heroPos + new Vector2(shake, -10f * px.Y - hop);
        BlitSprite(sprites.EddyFrames[frame], eddyCenter, px, 1.0f);
    }

    private void DrawTopRibbon(Vector2 size, Vector2 px, WorldMapPixelSprites sprites)
    {
        var cx = size.X / 2f;
        var b = MathF.Max(3f, px.X);

        // Retro SNES title plaque.
        var ribbon = new Rect2(cx - 472f, 16f, 944f, 64f);
        DrawRect(new Rect2(ribbon.Position + new Vector2(b, b), ribbon.Size), new Color("0d2238") with { A = 0.55f });
        DrawRetroBox(ribbon, new Color("f4e7c8"), new Color("c99636"), b);
        Toon.Text(this, new Vector2(cx, 60f), "SÉLECTION DU MONDE — CARTE DES DANGERS", 34, Palette.Ink, 0, HorizontalAlignment.Center, 900f);

        // Retro counter bar with crisp pixel icons.
        var statsRect = new Rect2(cx - 418f, 86f, 836f, 44f);
        DrawRect(new Rect2(statsRect.Position + new Vector2(b, b), statsRect.Size), new Color("0d2238") with { A = 0.45f });
        DrawRetroBox(statsRect, new Color("221c19") with { A = 0.94f }, Palette.Gold, b * 0.75f);

        float cy = statsRect.Position.Y + 22f;
        float startX = cx - 355f;
        BlitSprite(sprites.IconTaco, new Vector2(startX, cy), px * 0.8f);
        Toon.Text(this, new Vector2(startX + 26f, cy + 8f), $"TACOS : {_progress.TotalTacocatsCollected:00}/{_progress.TotalTacocatsAll:00}", 21, Palette.Gold, 4, HorizontalAlignment.Left, 220f);

        float midX = cx - 102f;
        BlitSprite(sprites.IconDefuse, new Vector2(midX, cy), px * 0.8f);
        Toon.Text(this, new Vector2(midX + 26f, cy + 8f), $"DEFUSE : {_progress.TotalDefused:00}/{_progress.TotalBombCatsAll:00}", 21, Palette.Gold, 4, HorizontalAlignment.Left, 220f);

        float rightX = cx + 150f;
        BlitSprite(sprites.IconKitten, new Vector2(rightX, cy), px * 0.8f);
        Toon.Text(this, new Vector2(rightX + 26f, cy + 8f), $"CHATONS : {_progress.TotalKittensCollected:00}/{_progress.TotalKittensAll:00}", 21, Palette.Gold, 4, HorizontalAlignment.Left, 240f);
    }

    private void DrawBottomCard(Vector2 size, Vector2 px)
    {
        var n = _nav.SelectedNode;
        bool unlocked = _progress.IsUnlocked(n.Id);
        var rec = _progress.GetRecord(n.Id);
        var b = MathF.Max(3f, px.X);
        var r = new Rect2(size.X / 2f - 460f, size.Y - 144f, 920f, 122f);

        DrawRect(new Rect2(r.Position + new Vector2(b, b), r.Size), new Color("0d2238") with { A = 0.55f });
        DrawRetroBox(r, new Color("221c19") with { A = 0.94f }, n.HasBoss ? Palette.LavaSurface : Palette.Gold, b);

        string badge = n.HasBoss ? "  [BOSS]" : "";
        string status = !n.IsPlayable ? "BIENTÔT DISPONIBLE"
            : !unlocked ? "VERROUILLÉ — FINIS 1-1 D'ABORD"
            : rec.Completed ? $"COMPLÉTÉ  ·  Score : {rec.BestScore:000000}  ·  Temps : {rec.BestTime:0.0} s"
            : "PRÊT À JOUER !";

        Toon.Text(this, new Vector2(size.X / 2f, r.Position.Y + 41f), $"{n.Id} — {n.Name}{badge}", 32, n.HasBoss ? Palette.LavaCore : Palette.Gold, 5, HorizontalAlignment.Center, 880f);
        Toon.Text(this, new Vector2(size.X / 2f, r.Position.Y + 76f), status, 22, unlocked ? Palette.White : Palette.Smoke, 3, HorizontalAlignment.Center, 880f);
        Toon.Text(this, new Vector2(size.X / 2f, r.Position.Y + 107f), "← / → : choisir   ·   A / Espace : jouer   ·   Select + Start (ou Q) : quitter", 20, Palette.Metal, 0, HorizontalAlignment.Center, 880f);
    }

    /// <summary>Draws a crisp SNES-style box with outer black border, inner colored trim, and notched corners.</summary>
    private void DrawRetroBox(Rect2 r, Color fill, Color trim, float border)
    {
        var ink = new Color("1c1614");
        float b = MathF.Max(2f, border);
        // Outer ink frame with 1-step pixel-notched corners.
        DrawRect(new Rect2(r.Position.X + b, r.Position.Y, r.Size.X - b * 2f, r.Size.Y), ink);
        DrawRect(new Rect2(r.Position.X, r.Position.Y + b, r.Size.X, r.Size.Y - b * 2f), ink);
        // Inner trim.
        var inner = r.Grow(-b);
        DrawRect(inner, trim);
        // Panel fill.
        DrawRect(inner.Grow(-b * 0.75f), fill);
    }
}
