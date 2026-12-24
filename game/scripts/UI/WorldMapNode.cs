using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Core.World;
using EddyBoomOver.Game.Input;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.UI;

/// <summary>
/// Flattened Super Mario-style illustrated progression map (spec 012, Revision 2).
/// The static ocean, extruded tabletop islands, bridges, and landmarks are baked once into a SubViewport
/// so each live frame only draws lightweight animated overlays, level pads, chibi Eddy, and UI chrome.
/// </summary>
public partial class WorldMapNode : Control
{
    private readonly WorldProgress _progress;
    private readonly WorldMapNavigator _nav = new();
    private readonly Action<string> _onLaunch;
    private readonly HoldCombo _quitCombo = new(1.0f);

    private SubViewport? _bakeViewport;
    private ArtProxy? _bakeProxy;
    private Vector2 _bakedSize;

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
        var args = OS.GetCmdlineUserArgs();
        _mapShotPath = args.FirstOrDefault(a => a.StartsWith("--mapshot="))?.Split('=', 2)[1];

        _bakeViewport = new SubViewport
        {
            Name = "WorldMapBake",
            TransparentBg = false,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
        };
        _bakeProxy = new ArtProxy(c => WorldMapArt.DrawStaticMap(c, _bakedSize)) { Name = "WorldMapStaticArt" };
        _bakeViewport.AddChild(_bakeProxy);
        AddChild(_bakeViewport);

        var size = GetViewportRect().Size;
        EnsureBaked(size);
        _heroPos = NodePos(size, _nav.SelectedNode);
    }

    private void EnsureBaked(Vector2 size)
    {
        if (_bakeViewport is null || _bakeProxy is null) return;
        if (size.X < 64f || size.Y < 64f) return;
        if ((size - _bakedSize).LengthSquared() < 1f) return;

        _bakedSize = size;
        _bakeViewport.Size = new Vector2I(Math.Max(1, (int)MathF.Round(size.X)), Math.Max(1, (int)MathF.Round(size.Y)));
        _bakeViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        _bakeProxy.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        _moveCooldown = MathF.Max(0f, _moveCooldown - dt);
        _shakeTimer = MathF.Max(0f, _shakeTimer - dt);
        _toastTimer = MathF.Max(0f, _toastTimer - dt);

        var size = GetViewportRect().Size;
        EnsureBaked(size);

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

    public override void _Draw()
    {
        var size = GetViewportRect().Size;

        if (_bakeViewport is not null && _bakedSize.X > 0f && _bakedSize.Y > 0f)
            DrawTextureRect(_bakeViewport.GetTexture(), new Rect2(Vector2.Zero, size), false);

        DrawAnimatedOverlay(size);
        DrawDynamicRoutes(size);
        DrawNodes(size);
        DrawHeroMarker();
        DrawTopRibbon(size);
        DrawBottomCard(size);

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

    private void DrawAnimatedOverlay(Vector2 size)
    {
        float w = size.X, h = size.Y;

        // 1. Gently drifting ocean sparkles / wave crests.
        for (int i = 0; i < 16; i++)
        {
            float speed = 9f + Toon.Hash(i, 61) * 10f;
            float baseX = Toon.Hash(i, 62) * w;
            float x = (baseX + _time * speed) % (w + 80f) - 40f;
            float y = h * (0.17f + Toon.Hash(i, 63) * 0.66f);
            float pulse = 0.14f + 0.18f * MathF.Max(0f, MathF.Sin(_time * 2.1f + i * 1.7f));
            float len = 20f + Toon.Hash(i, 64) * 26f;
            DrawLine(new Vector2(x, y), new Vector2(x + len, y), new Color("ecfdff") with { A = pulse }, 2.6f, true);
        }

        // 2. Breathing shoreline foam accents (light arcs near southern coasts).
        float breath = 1f + 0.03f * MathF.Sin(_time * 2.2f);
        DrawArc(new Vector2(w * 0.405f, h * 0.34f), 192f * breath, 0.2f, 2.95f, 22, SeaNode.Foam with { A = 0.25f }, 3.2f, true);

        // 3. Bubbling toxic swamp pool on 1-1.
        var pool = new Vector2(w * 0.225f, h * 0.625f);
        for (int i = 0; i < 4; i++)
        {
            float phase = (_time * 0.85f + i * 0.27f) % 1f;
            var bp = pool + new Vector2((Toon.Hash(i, 71) - 0.5f) * 90f, (Toon.Hash(i, 72) - 0.5f) * 58f);
            float r = 2.5f + phase * 6.5f;
            float a = MathF.Sin(phase * MathF.PI) * 0.85f;
            DrawCircle(bp, r, Palette.SwampShimmer with { A = a * 0.65f });
            DrawArc(bp, r, 0f, Mathf.Tau, 12, Palette.Ink with { A = a * 0.45f }, 1.2f, true);
        }

        // 4. Volcano crater glow, drifting smoke puffs & mini Supreme Boss Cat atop 2-1.
        var crater = new Vector2(w * 0.595f, h * 0.482f);
        float glowR = 115f + 16f * MathF.Sin(_time * 3.1f);
        Toon.Glow(this, crater, glowR, Palette.LavaSurface with { A = 0.32f + 0.08f * MathF.Sin(_time * 2.4f) });

        for (int i = 0; i < 3; i++)
        {
            float p = (_time * 0.24f + i * 0.33f) % 1f;
            var sp = crater + new Vector2(36f + p * 66f + MathF.Sin(_time * 1.4f + i * 2f) * 10f, -18f - p * 84f);
            float sr = 14f + p * 18f;
            DrawCircle(sp, sr, Palette.AshMist with { A = (1f - p) * 0.42f });
        }

        DrawMiniBossCat(crater + new Vector2(0f, -20f));

        // 5. Lush NSMBU-style drifting clouds around the mystery plateau (3-1).
        float cDrift = MathF.Sin(_time * 0.8f) * 10f;
        DrawNsmbuCloud(new Vector2(w * 0.760f + cDrift, h * 0.320f), 1.18f, new Color("f7f4fc"));
        DrawNsmbuCloud(new Vector2(w * 0.935f - cDrift * 0.7f, h * 0.310f), 1.10f, new Color("ece6f7"));
        DrawNsmbuCloud(new Vector2(w * 0.922f + cDrift * 0.5f, h * 0.600f), 1.02f, new Color("e3dcf2"));
        DrawNsmbuCloud(new Vector2(w * 0.765f - cDrift * 0.6f, h * 0.590f), 0.88f, new Color("ede9f8"));

        // Floating "?" above the coming-soon world factory.
        float qBob = MathF.Sin(_time * 2.6f) * 5f;
        Toon.Text(this, new Vector2(w * 0.845f, h * 0.295f + qBob), "?", 62, Palette.White with { A = 0.92f }, 7, HorizontalAlignment.Center, 120f);
    }

    private void DrawMiniBossCat(Vector2 c)
    {
        float breathe = 1f + 0.06f * MathF.Sin(_time * 3.8f);
        var p = c + new Vector2(0f, -4f * breathe);

        // Mini ears + rounded chubby purple body.
        Toon.Poly(this, [p + new Vector2(-20f, -6f), p + new Vector2(-20f, -28f), p + new Vector2(-6f, -15f)], Palette.CatPurple, 2.2f);
        Toon.Poly(this, [p + new Vector2(20f, -6f), p + new Vector2(20f, -28f), p + new Vector2(6f, -15f)], Palette.CatPurple, 2.2f);
        Toon.ShadedEllipse(this, p, new Vector2(25f * breathe, 20f / MathF.Sqrt(breathe)), Palette.CatPurple, 2.6f, shade: 0.28f);

        // Red TNT belt strap & eyes.
        DrawRect(new Rect2(p + new Vector2(-22f, 4f), new Vector2(44f, 6f)), Palette.TntRed);
        DrawCircle(p + new Vector2(-8f, -4f), 5.6f, Palette.White);
        DrawCircle(p + new Vector2(8f, -4f), 5.6f, Palette.White);
        DrawCircle(p + new Vector2(-7.5f, -3.5f), 2.3f, Palette.Ink);
        DrawCircle(p + new Vector2(8.5f, -3.5f), 2.3f, Palette.Ink);

        // Fuse + crackling spark.
        var fTip = p + new Vector2(4f, -33f);
        Toon.Stroke(this, p + new Vector2(0f, -18f), fTip, 3.6f, Palette.Fuse, 1.4f);
        float sparkR = 5.5f + 2.5f * MathF.Abs(MathF.Sin(_time * 18f));
        DrawCircle(fTip, sparkR + 2f, Palette.SparkHot with { A = 0.85f });
        DrawCircle(fTip, sparkR * 0.65f, Palette.LavaCore);
    }

    private void DrawNsmbuCloud(Vector2 c, float s, Color top)
    {
        var shadow = new Color("b6aed0");
        var ink = new Color("4d4669") with { A = 0.55f };
        DrawCircle(c + new Vector2(-28f * s, 9f * s), 20f * s, shadow);
        DrawCircle(c + new Vector2(0f, 11f * s), 25f * s, shadow);
        DrawCircle(c + new Vector2(28f * s, 9f * s), 19f * s, shadow);

        DrawCircle(c + new Vector2(-28f * s, 2f * s), 20f * s, top);
        DrawCircle(c + new Vector2(-8f * s, -9f * s), 24f * s, top);
        DrawCircle(c + new Vector2(14f * s, -6f * s), 22f * s, top);
        DrawCircle(c + new Vector2(28f * s, 4f * s), 18f * s, top);
        DrawArc(c + new Vector2(0f, 12f * s), 26f * s, 0.2f, 2.95f, 14, ink, 1.8f, true);
    }

    private void DrawDynamicRoutes(Vector2 size)
    {
        var nSize = new NVec(size.X, size.Y);
        var nodes = _nav.Nodes;

        for (int seg = 0; seg < nodes.Count - 1; seg++)
        {
            bool unlocked = nodes[seg + 1].IsPlayable && _progress.IsUnlocked(nodes[seg + 1].Id);
            var col = unlocked ? Palette.Gold : nodes[seg + 1].IsPlayable ? new Color("908882") : Palette.White with { A = 0.55f };

            const int dots = 7;
            for (int d = 1; d < dots; d++)
            {
                float t = d / (float)dots;
                var np = WorldMapLayout.SampleRoutePoint(seg, t, nSize);
                var p = new Vector2(np.X, np.Y);
                float r = unlocked ? 6.2f + 0.8f * MathF.Sin(_time * 4.5f - d * 0.7f) : 4.8f;
                DrawCircle(p, r + 2.2f, Palette.Ink with { A = unlocked ? 0.9f : 0.55f });
                DrawCircle(p, r, col);
            }
        }
    }

    private void DrawNodes(Vector2 size)
    {
        for (int i = 0; i < _nav.Nodes.Count; i++)
        {
            var n = _nav.Nodes[i];
            var p = NodePos(size, n);
            bool sel = i == _nav.SelectedIndex;
            bool unlocked = _progress.IsUnlocked(n.Id);
            bool done = n.IsPlayable && _progress.GetRecord(n.Id).Completed;

            float pulse = sel ? 1.12f + 0.06f * MathF.Sin(_time * 7.5f) : 1f;
            if (sel)
            {
                var ringCol = unlocked ? Palette.Gold : Palette.TntRed;
                Toon.Glow(this, p, 78f, ringCol with { A = 0.44f });
                DrawArc(p + new Vector2(0f, 3f), 56f * pulse, 0f, Mathf.Tau, 32, ringCol with { A = 0.88f }, 4.2f, true);
            }

            DrawSetTransform(p, 0f, new Vector2(pulse, pulse));

            // 3D beveled Mario disc pad.
            var discTop = !n.IsPlayable ? new Color("8d88a3") : done ? Palette.Gold : unlocked ? Palette.SparkHot : new Color("6e676a");
            var discSide = discTop.Darkened(0.38f);
            Toon.Ellipse(this, new Vector2(0f, 8f), new Vector2(44f, 24f), discSide, 3.0f);
            Toon.ShadedEllipse(this, Vector2.Zero, new Vector2(44f, 24f), discTop, 3.0f, shade: 0.16f);
            DrawArc(Vector2.Zero, 31f, 0f, Mathf.Tau, 24, Palette.White with { A = 0.35f }, 2.0f, true);

            if (n.IsPlayable && unlocked)
            {
                // Waving flag atop the cleared / active level pad.
                float wave = MathF.Sin(_time * 7f + i) * 4.5f;
                Toon.Stroke(this, new Vector2(0f, -6f), new Vector2(0f, -64f), 5.2f, Palette.WoodDark, 2.2f);
                DrawCircle(new Vector2(0f, -66f), 4.5f, Palette.Gold);
                var fCol = done ? Palette.Gold : Palette.TntRed;
                Toon.Poly(this, [new(2f, -62f), new(42f, -49f + wave), new(2f, -35f)], fCol, 2.2f);
            }
            else if (!n.IsPlayable)
            {
                Toon.Text(this, new Vector2(0f, 8f), "?", 28, Palette.White, 5, HorizontalAlignment.Center, 60f);
            }
            else
            {
                // Crisp padlock icon for locked nodes.
                DrawArc(new Vector2(0f, -22f), 9f, Mathf.Pi, Mathf.Tau, 12, Palette.Ink, 5.2f, true);
                DrawArc(new Vector2(0f, -22f), 9f, Mathf.Pi, Mathf.Tau, 12, Palette.Metal, 2.4f, true);
                Toon.Rect(this, new Rect2(-13f, -22f, 26f, 20f), Palette.Metal, 2.4f);
                DrawCircle(new Vector2(0f, -13f), 3.0f, Palette.Ink);
            }

            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

            // High-contrast pill label beneath each pad.
            var pillCenter = p + new Vector2(0f, 48f);
            var pillW = 78f;
            var pill = new Rect2(pillCenter.X - pillW * 0.5f, pillCenter.Y - 15f, pillW, 28f);
            Toon.Rect(this, pill, n.HasBoss ? new Color("541b1b") : new Color("f7ecd0"), 2.4f);
            Toon.Text(this, new Vector2(pillCenter.X, pillCenter.Y + 7f), n.Id, 21, n.HasBoss ? Palette.LavaCore : Palette.Ink, 0, HorizontalAlignment.Center, pillW);

            if (n.HasBoss)
            {
                var bp = p + new Vector2(0f, 77f);
                Toon.Rect(this, new Rect2(bp.X - 34f, bp.Y - 11f, 68f, 21f), Palette.TntRed, 2.0f);
                Toon.Text(this, new Vector2(bp.X, bp.Y + 6f), "BOSS", 15, Palette.Gold, 2, HorizontalAlignment.Center, 68f);
            }
        }
    }

    private void DrawHeroMarker()
    {
        bool moving = _heroTravelT < 1f;
        float hop = moving
            ? MathF.Abs(MathF.Sin(_heroTravelT * MathF.PI * 2f)) * 22f
            : MathF.Abs(MathF.Sin(_time * 5.8f)) * 8f;
        float squash = moving
            ? 1f + 0.08f * MathF.Sin(_heroTravelT * MathF.PI * 4f)
            : 1f + 0.04f * MathF.Sin(_time * 5.8f);
        float shake = _shakeTimer > 0f ? MathF.Sin(_time * 60f) * 8f : 0f;

        // Soft contact shadow planted on the map surface.
        Toon.GroundShadow(this, _heroPos + new Vector2(shake, -6f), MathF.Max(16f, 24f - hop * 0.35f), 0.40f);

        var baseP = _heroPos + new Vector2(shake, -10f - hop);
        DrawSetTransform(baseP, 0f, new Vector2(1f / MathF.Sqrt(squash), squash));

        // Wooden spiked bat resting behind shoulder.
        Toon.TaperedStroke(this, [new(12f, -18f), new(28f, -38f), new(36f, -54f)], 6f, 11f, Palette.Bat, Palette.Wood, Palette.BatDark, 2.2f);

        // Boots + fur cuffs.
        Toon.Ellipse(this, new Vector2(-8f, -3f), new Vector2(8f, 5.5f), Palette.Boots, 2.2f);
        Toon.Ellipse(this, new Vector2(8f, -3f), new Vector2(8f, 5.5f), Palette.Boots, 2.2f);
        DrawLine(new Vector2(-13f, -8f), new Vector2(-3f, -8f), Palette.FurTrim, 3.6f, true);
        DrawLine(new Vector2(3f, -8f), new Vector2(13f, -8f), Palette.FurTrim, 3.6f, true);

        // Tunic + golden belt buckle.
        Toon.Poly(this, [new(-14f, -10f), new(-11f, -30f), new(11f, -30f), new(14f, -10f)], Palette.Tunic, 2.6f);
        DrawRect(new Rect2(-13f, -18f, 26f, 5f), Palette.Leather);
        Toon.Rect(this, new Rect2(-5f, -19f, 10f, 7f), Palette.Gold, 1.6f);

        // Round chibi head + cheeks + clean cartoon eyes + happy smile.
        var head = new Vector2(0f, -43f);
        Toon.Ellipse(this, head, new Vector2(17.5f, 16f), Palette.Skin, 2.4f);
        DrawCircle(head + new Vector2(-10f, 5f), 3.8f, Palette.SkinBlush with { A = 0.65f });
        DrawCircle(head + new Vector2(10f, 5f), 3.8f, Palette.SkinBlush with { A = 0.65f });
        Toon.Circle(this, head + new Vector2(-6f, -1f), 5.2f, Palette.White, 1.8f);
        Toon.Circle(this, head + new Vector2(6f, -1f), 5.2f, Palette.White, 1.8f);
        DrawCircle(head + new Vector2(-5f, -0.5f), 2.3f, Palette.Ink);
        DrawCircle(head + new Vector2(7f, -0.5f), 2.3f, Palette.Ink);
        DrawCircle(head + new Vector2(-5.8f, -1.6f), 0.9f, Palette.White);
        DrawCircle(head + new Vector2(6.2f, -1.6f), 0.9f, Palette.White);
        DrawArc(head + new Vector2(0f, 5.5f), 5.2f, 0.25f, Mathf.Pi - 0.25f, 10, Palette.Ink, 1.8f, true);

        // Viking horned golden helmet + glossy highlight.
        Toon.Poly(this, [head + new Vector2(-16f, -11f), head + new Vector2(-30f, -24f), head + new Vector2(-11f, -20f)], Palette.Horn, 2.2f);
        Toon.Poly(this, [head + new Vector2(16f, -11f), head + new Vector2(30f, -24f), head + new Vector2(11f, -20f)], Palette.Horn, 2.2f);
        Toon.Poly(this, [head + new Vector2(-18f, -6f), head + new Vector2(-14f, -21f), head + new Vector2(0f, -25f), head + new Vector2(14f, -21f), head + new Vector2(18f, -6f)], Palette.Helmet, 2.6f);
        Toon.Glint(this, head + new Vector2(-8f, -18f), head + new Vector2(0f, -20f), 3.2f, 0.62f);

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawTopRibbon(Vector2 size)
    {
        var cx = size.X / 2f;

        // Swallowtail parchment ribbon ends.
        Toon.Poly(this, [new(cx - 535f, 28f), new(cx - 462f, 28f), new(cx - 462f, 82f), new(cx - 535f, 82f), new(cx - 510f, 55f)], new Color("d6c39c"), 3.2f);
        Toon.Poly(this, [new(cx + 535f, 28f), new(cx + 462f, 28f), new(cx + 462f, 82f), new(cx + 535f, 82f), new(cx + 510f, 55f)], new Color("d6c39c"), 3.2f);

        var ribbon = new Rect2(cx - 472f, 16f, 944f, 66f);
        DrawRect(new Rect2(ribbon.Position + new Vector2(0f, 5f), ribbon.Size), new Color("102433") with { A = 0.42f });
        Toon.Rect(this, ribbon, new Color("f4e7c8"), 3.6f);
        DrawRect(ribbon.Grow(-5f), Palette.GoldDark with { A = 0.45f }, false, 1.8f);
        Toon.Text(this, new Vector2(cx, 61f), "SÉLECTION DU MONDE — CARTE DES DANGERS", 34, Palette.Ink, 0, HorizontalAlignment.Center, 900f);

        var statsRect = new Rect2(cx - 405f, 86f, 810f, 42f);
        Toon.Rect(this, statsRect, new Color("241f1c") with { A = 0.90f }, 2.6f);
        string stats =
            $"TACOS : {_progress.TotalTacocatsCollected:00}/{_progress.TotalTacocatsAll:00}   ·   " +
            $"DEFUSE : {_progress.TotalDefused:00}/{_progress.TotalBombCatsAll:00}   ·   " +
            $"CHATONS : {_progress.TotalKittensCollected:00}/{_progress.TotalKittensAll:00}";
        Toon.Text(this, new Vector2(cx, 115f), stats, 22, Palette.Gold, 4, HorizontalAlignment.Center, 780f);
    }

    private void DrawBottomCard(Vector2 size)
    {
        var n = _nav.SelectedNode;
        bool unlocked = _progress.IsUnlocked(n.Id);
        var rec = _progress.GetRecord(n.Id);
        var r = new Rect2(size.X / 2f - 460f, size.Y - 144f, 920f, 122f);
        DrawRect(new Rect2(r.Position + new Vector2(0f, 5f), r.Size), new Color("0f2230") with { A = 0.45f });
        Toon.Rect(this, r, new Color("221c19") with { A = 0.92f }, 3.2f);
        DrawRect(r.Grow(-6f), (n.HasBoss ? Palette.LavaSurface : Palette.Gold) with { A = 0.72f }, false, 2f);

        string badge = n.HasBoss ? "  [BOSS]" : "";
        string status = !n.IsPlayable ? "BIENTÔT DISPONIBLE"
            : !unlocked ? "VERROUILLÉ — FINIS 1-1 D'ABORD"
            : rec.Completed ? $"COMPLÉTÉ  ·  Score : {rec.BestScore:000000}  ·  Temps : {rec.BestTime:0.0} s"
            : "PRÊT À JOUER !";

        Toon.Text(this, new Vector2(size.X / 2f, r.Position.Y + 41f), $"{n.Id} — {n.Name}{badge}", 32, n.HasBoss ? Palette.LavaCore : Palette.Gold, 5, HorizontalAlignment.Center, 880f);
        Toon.Text(this, new Vector2(size.X / 2f, r.Position.Y + 76f), status, 22, unlocked ? Palette.White : Palette.Smoke, 3, HorizontalAlignment.Center, 880f);
        Toon.Text(this, new Vector2(size.X / 2f, r.Position.Y + 107f), "← / → : choisir   ·   A / Espace : jouer   ·   Select + Start (ou Q) : quitter", 20, Palette.Metal, 0, HorizontalAlignment.Center, 880f);
    }
}
