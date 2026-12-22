using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Game.Input;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;

namespace EddyBoomOver.Game.UI;

/// <summary>
/// Simplified illustrated progression map (spec 012):
/// 3 playable levels (1-1 Swamp, P-1 Beach stop, 2-1 Hell + Boss) and 1 optional coming-soon milestone (3-1).
/// </summary>
public partial class WorldMapNode : Control
{
    private readonly WorldProgress _progress;
    private readonly WorldMapNavigator _nav = new();
    private readonly Action<string> _onLaunch;
    private readonly HoldCombo _quitCombo = new(1.0f);

    private float _time;
    private Vector2 _heroPos;
    private float _moveCooldown;
    private float _shakeTimer;
    private string? _toast;
    private float _toastTimer;

    public WorldMapNode() : this(new WorldProgress(), _ => { }) { }

    public WorldMapNode(WorldProgress progress, Action<string> onLaunch, string? initialSelection = null)
    {
        _progress = progress;
        _onLaunch = onLaunch;
        Name = "WorldMap";
        MouseFilter = MouseFilterEnum.Ignore;
        if (!string.IsNullOrEmpty(initialSelection)) _nav.SelectById(initialSelection);
    }

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _heroPos = NodePos(GetViewportRect().Size, _nav.SelectedNode);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        _moveCooldown = MathF.Max(0f, _moveCooldown - dt);
        _shakeTimer = MathF.Max(0f, _shakeTimer - dt);
        _toastTimer = MathF.Max(0f, _toastTimer - dt);

        var tree = GetTree();
        bool select = Godot.Input.IsActionPressed(ActionNames.Restart);
        bool start = Godot.Input.IsActionPressed(ActionNames.Pause);
        if (_quitCombo.Update(select, start, dt) || Godot.Input.IsActionJustPressed(ActionNames.Quit))
        {
            tree.Quit();
            return;
        }

        float mx = Godot.Input.GetAxis(ActionNames.MoveLeft, ActionNames.MoveRight);
        float my = Godot.Input.GetAxis(ActionNames.MoveUp, ActionNames.MoveDown);
        if (_moveCooldown <= 0f)
        {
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
        }

        if (Godot.Input.IsActionJustPressed(ActionNames.Jump) || (Godot.Input.IsActionJustPressed(ActionNames.Pause) && !select))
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

        var target = NodePos(GetViewportRect().Size, _nav.SelectedNode);
        _heroPos = _heroPos.Lerp(target, MathF.Min(1f, dt * 10f));
        QueueRedraw();
    }

    private static Vector2 NodePos(Vector2 size, MapNodeDef n) => new(n.MapNormPos.X * size.X, n.MapNormPos.Y * size.Y);

    public override void _Draw()
    {
        var size = GetViewportRect().Size;
        DrawBiomes(size);
        DrawPaths(size);
        DrawNodes(size);
        DrawHeroMarker();
        DrawTopRibbon(size);
        DrawBottomCard(size);

        if (_toastTimer > 0f && _toast is not null)
        {
            float a = MathF.Min(1f, _toastTimer * 1.5f);
            Toon.Text(this, _heroPos + new Vector2(0f, -110f), _toast, 30, Palette.Gold with { A = a }, 7, HorizontalAlignment.Center, 500f);
        }

        if (_quitCombo.Progress > 0f)
        {
            DrawArc(new Vector2(size.X - 70f, size.Y - 70f), 36f, -Mathf.Pi / 2f, -Mathf.Pi / 2f + Mathf.Tau * _quitCombo.Progress, 32, Palette.TntRed, 10f, true);
        }
    }

    private void DrawBiomes(Vector2 size)
    {
        float w = size.X, h = size.Y;
        // Soft dusk-to-parchment sky & warm horizon backdrop.
        Toon.GradientRect(this, new Rect2(0f, 0f, w, h * 0.42f), new Color("5a4c6e"), new Color("c98d66"));
        Toon.GradientRect(this, new Rect2(0f, h * 0.42f, w, h * 0.58f), new Color("35545e"), new Color("1f353d"));

        // Soft drifting background clouds.
        DrawMapCloud(new Vector2(w * 0.16f, h * 0.24f), 1.0f, new Color("f4e6d2") with { A = 0.22f });
        DrawMapCloud(new Vector2(w * 0.78f, h * 0.23f), 1.2f, new Color("f4e6d2") with { A = 0.18f });

        // 1. World 1 — Le Marais de la Litière (left island).
        var swC = new Vector2(w * 0.20f, h * 0.62f);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[24], swC + new Vector2(0f, 18f), new Vector2(w * 0.165f, h * 0.155f)), new Color("2f4d28"));
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[24], swC, new Vector2(w * 0.155f, h * 0.135f)), Palette.SwampMid);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[20], swC + new Vector2(-12f, -6f), new Vector2(w * 0.10f, h * 0.07f)), Palette.SwampSurface);
        // Tiny wooden dock & bubbling pool.
        Toon.Rect(this, new Rect2(swC + new Vector2(-w * 0.115f, -14f), new Vector2(54f, 22f)), Palette.Wood, 2.2f);
        DrawCircle(swC + new Vector2(-w * 0.06f, -38f), 6f, Palette.SwampShimmer with { A = 0.8f });
        DrawCircle(swC + new Vector2(-w * 0.04f, -26f), 4f, Palette.SwampShimmer with { A = 0.75f });
        // Two playful purple tentacles peeking behind the swamp.
        Toon.TaperedStroke(this, [swC + new Vector2(w * 0.06f, -30f), swC + new Vector2(w * 0.075f, -72f), swC + new Vector2(w * 0.055f, -104f)], 16f, 5f, Palette.Octopus, null, Palette.OctopusDark, 2.2f);
        Toon.TaperedStroke(this, [swC + new Vector2(w * 0.095f, -22f), swC + new Vector2(w * 0.112f, -58f), swC + new Vector2(w * 0.125f, -84f)], 13f, 4f, Palette.Octopus, null, Palette.OctopusDark, 2.2f);
        Toon.Text(this, new Vector2(swC.X, h * 0.785f), "1. MARAIS DE LA LITIÈRE", 22, Palette.White, 5, HorizontalAlignment.Center, 380f);

        // 2. World 2 — L'Enfer du Volcan + Boss (center island).
        var hC = new Vector2(w * 0.52f, h * 0.52f);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[24], hC + new Vector2(0f, 34f), new Vector2(w * 0.175f, h * 0.165f)), Palette.HellRockDark);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[24], hC + new Vector2(0f, 18f), new Vector2(w * 0.16f, h * 0.14f)), new Color("5c2624"));
        // Volcano cone behind node 2-1.
        var vBase = hC + new Vector2(0f, 10f);
        ReadOnlySpan<Vector2> volcano =
        [
            vBase + new Vector2(-148f, 34f),
            vBase + new Vector2(-46f, -158f),
            vBase + new Vector2(46f, -158f),
            vBase + new Vector2(148f, 34f),
        ];
        this.SpanColoredPolygon(volcano, Palette.HellRock);
        Toon.Closed(this, volcano, Palette.Ink, 3.0f);
        // Glowing lava crater + flow.
        this.SpanColoredPolygon([vBase + new Vector2(-42f, -158f), vBase + new Vector2(42f, -158f), vBase + new Vector2(18f, -124f), vBase + new Vector2(-18f, -124f)], Palette.LavaSurface);
        this.SpanPolyline([vBase + new Vector2(-10f, -138f), vBase + new Vector2(-30f, -68f), vBase + new Vector2(-16f, 10f)], Palette.LavaSurface, 10f, true);
        Toon.Glow(this, vBase + new Vector2(0f, -158f), 110f, Palette.LavaSurface with { A = 0.42f });
        // Smoke puff & mini Boss Chat-Bombe silhouette atop the crater.
        DrawMapCloud(vBase + new Vector2(48f, -206f), 0.72f, Palette.AshMist with { A = 0.55f });
        var bc = vBase + new Vector2(0f, -182f);
        Toon.Poly(this, [bc + new Vector2(-20f, -4f), bc + new Vector2(-19f, -26f), bc + new Vector2(-6f, -14f)], Palette.CatPurple, 2.2f);
        Toon.Poly(this, [bc + new Vector2(20f, -4f), bc + new Vector2(19f, -26f), bc + new Vector2(6f, -14f)], Palette.CatPurple, 2.2f);
        Toon.ShadedEllipse(this, bc, new Vector2(24f, 20f), Palette.CatPurple, 2.4f, shade: 0.25f);
        DrawCircle(bc + new Vector2(-8f, -3f), 5.2f, Palette.White);
        DrawCircle(bc + new Vector2(8f, -3f), 5.2f, Palette.White);
        DrawCircle(bc + new Vector2(-8f, -3f), 2.1f, Palette.Ink);
        DrawCircle(bc + new Vector2(8f, -3f), 2.1f, Palette.Ink);
        Toon.Text(this, new Vector2(hC.X, h * 0.785f), "2. L'ENFER DU VOLCAN", 22, Palette.LavaCore, 5, HorizontalAlignment.Center, 380f);

        DrawBeachIslet(size);

        // 3. Optional 3rd world — À venir (right misty island).
        var nC = new Vector2(w * 0.82f, h * 0.58f);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[22], nC + new Vector2(0f, 18f), new Vector2(w * 0.125f, h * 0.125f)), new Color("363547"));
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[22], nC, new Vector2(w * 0.115f, h * 0.105f)), new Color("4d4a61"));
        DrawMapCloud(nC + new Vector2(-w * 0.06f, -52f), 0.72f, new Color("cfc8dc") with { A = 0.28f });
        DrawMapCloud(nC + new Vector2(w * 0.05f, -38f), 0.65f, new Color("cfc8dc") with { A = 0.24f });
        Toon.Text(this, nC + new Vector2(0f, -68f), "?", 74, Palette.White with { A = 0.36f }, 8, HorizontalAlignment.Center, 120f);
        Toon.Text(this, new Vector2(nC.X, h * 0.785f), "3. BIENTÔT…", 22, Palette.Metal, 5, HorizontalAlignment.Center, 320f);
    }

    /// <summary>Optional beach stop between worlds 1 and 2 (spec 018): sand islet, palm tree and parasol.</summary>
    private void DrawBeachIslet(Vector2 size)
    {
        float w = size.X, h = size.Y;
        var c = new Vector2(w * 0.335f, h * 0.37f); // under node P-1
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[24], c + new Vector2(0f, 16f), new Vector2(w * 0.092f, h * 0.082f)), SeaNode.Foam);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[24], c + new Vector2(0f, 14f), new Vector2(w * 0.086f, h * 0.074f)), SeaNode.Surface);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[24], c + new Vector2(0f, 6f), new Vector2(w * 0.068f, h * 0.054f)), PlatformNode.SandMid);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[24], c, new Vector2(w * 0.064f, h * 0.048f)), PlatformNode.SandLight);

        var top = c + new Vector2(-96f, -92f);
        Toon.TaperedStroke(this, [c + new Vector2(-72f, 8f), c + new Vector2(-78f, -44f), top], 13f, 8f, Palette.Wood, null, Palette.Ink, 2f);
        for (int i = 0; i < 5; i++)
        {
            float a = Mathf.Pi * (1.12f + 0.19f * i);
            var tip = top + new Vector2(Mathf.Cos(a) * 52f, Mathf.Sin(a) * 26f + 12f);
            Toon.Poly(this, [top, top.Lerp(tip, 0.5f) + new Vector2(0f, -15f), tip, top.Lerp(tip, 0.5f) + new Vector2(0f, 2f)], Palette.Lettuce, 2f);
        }

        Toon.Stroke(this, c + new Vector2(76f, 8f), c + new Vector2(84f, -46f), 4f, Palette.White, 2f);
        Toon.Poly(this, [c + new Vector2(50f, -40f), c + new Vector2(64f, -62f), c + new Vector2(87f, -68f), c + new Vector2(108f, -58f), c + new Vector2(118f, -34f)], Palette.TntRed, 2.2f);
        Toon.Text(this, c + new Vector2(0f, 92f), "ESCALE PLAGE", 20, SeaNode.Foam, 5, HorizontalAlignment.Center, 300f);
    }

    private void DrawMapCloud(Vector2 c, float scale, Color col)
    {
        DrawCircle(c + new Vector2(-28f * scale, 4f * scale), 22f * scale, col);
        DrawCircle(c + new Vector2(0f, -6f * scale), 30f * scale, col);
        DrawCircle(c + new Vector2(30f * scale, 4f * scale), 21f * scale, col);
    }

    private void DrawPaths(Vector2 size)
    {
        var nodes = _nav.Nodes;
        for (int i = 0; i < nodes.Count - 1; i++)
        {
            var a = NodePos(size, nodes[i]);
            var b = NodePos(size, nodes[i + 1]);
            bool unlocked = nodes[i + 1].IsPlayable && _progress.IsUnlocked(nodes[i + 1].Id);
            var col = unlocked ? Palette.Gold : nodes[i + 1].IsPlayable ? Palette.Smoke : Palette.White with { A = 0.38f };
            DrawDashedCurve(a, b, i == 0 ? -42f : 34f, col);
        }
    }

    private void DrawDashedCurve(Vector2 a, Vector2 b, float arcHeight, Color col)
    {
        var mid = a.Lerp(b, 0.5f) + new Vector2(0f, arcHeight);
        var curve = Toon.Quadratic(stackalloc Vector2[25], new System.Numerics.Vector2(a.X, a.Y), new System.Numerics.Vector2(mid.X, mid.Y), new System.Numerics.Vector2(b.X, b.Y));
        for (int i = 0; i < curve.Length - 1; i += 2)
            DrawLine(curve[i], curve[i + 1], col, 6f, true);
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

            float pulse = sel ? 1.15f + 0.08f * MathF.Sin(_time * 8f) : 1f;
            if (sel) Toon.Glow(this, p, 72f, (unlocked ? Palette.Gold : Palette.TntRed) with { A = 0.45f });

            DrawSetTransform(p, 0f, new Vector2(pulse, pulse));
            var disc = !n.IsPlayable ? Palette.Smoke : done ? Palette.Gold : unlocked ? Palette.Spark : new Color("5c5557");
            Toon.ShadedEllipse(this, Vector2.Zero, new Vector2(42f, 25f), disc, 3.2f, shade: 0.22f);

            if (n.IsPlayable && unlocked)
            {
                Toon.Stroke(this, new Vector2(0f, -6f), new Vector2(0f, -62f), 5.5f, Palette.WoodDark, 2.2f);
                var fCol = done ? Palette.Gold : Palette.TntRed;
                Toon.Poly(this, [new(2f, -62f), new(40f, -49f), new(2f, -36f)], fCol, 2.2f);
            }
            else if (!n.IsPlayable)
            {
                Toon.Text(this, new Vector2(0f, 8f), "?", 28, Palette.White, 5, HorizontalAlignment.Center, 60f);
            }
            else
            {
                Toon.Rect(this, new Rect2(-12f, -25f, 24f, 20f), Palette.Metal, 2.2f);
                DrawArc(new Vector2(0f, -25f), 8f, Mathf.Pi, Mathf.Tau, 10, Palette.Ink, 3.2f, true);
            }

            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            Toon.Text(this, p + new Vector2(0f, 48f), n.Id, 26, n.HasBoss ? Palette.LavaCore : Palette.White, 6, HorizontalAlignment.Center, 120f);
            if (n.HasBoss)
                Toon.Text(this, p + new Vector2(0f, 74f), "BOSS", 16, Palette.Gold, 4, HorizontalAlignment.Center, 100f);
        }
    }

    private void DrawHeroMarker()
    {
        float hop = MathF.Abs(MathF.Sin(_time * 6.5f)) * 10f;
        float shake = _shakeTimer > 0f ? MathF.Sin(_time * 60f) * 8f : 0f;
        var p = _heroPos + new Vector2(shake, -34f - hop);

        // Mini Petit Barbare silhouette (tunic + horned golden helmet + bat).
        Toon.Rect(this, new Rect2(p + new Vector2(-11f, -26f), new Vector2(22f, 24f)), Palette.Tunic, 2.4f);
        Toon.Circle(this, p + new Vector2(0f, -36f), 14f, Palette.Skin, 2.4f);
        Toon.Poly(this, [p + new Vector2(-14f, -40f), p + new Vector2(14f, -40f), p + new Vector2(10f, -54f), p + new Vector2(-10f, -54f)], Palette.Helmet, 2.4f);
        Toon.Poly(this, [p + new Vector2(-12f, -48f), p + new Vector2(-24f, -58f), p + new Vector2(-8f, -56f)], Palette.Horn, 2.0f);
        Toon.Poly(this, [p + new Vector2(12f, -48f), p + new Vector2(24f, -58f), p + new Vector2(8f, -56f)], Palette.Horn, 2.0f);
        DrawCircle(p + new Vector2(-4f, -36f), 2.2f, Palette.Ink);
        DrawCircle(p + new Vector2(4f, -36f), 2.2f, Palette.Ink);
    }

    private void DrawTopRibbon(Vector2 size)
    {
        var cx = size.X / 2f;
        Toon.Rect(this, new Rect2(cx - 470f, 18f, 940f, 64f), new Color("f0e2c4"), 3.6f);
        Toon.Text(this, new Vector2(cx, 62f), "SÉLECTION DU MONDE — CARTE DES DANGERS", 34, Palette.Ink, 0, HorizontalAlignment.Center, 900f);

        Toon.Rect(this, new Rect2(cx - 400f, 88f, 800f, 44f), new Color("292320") with { A = 0.88f }, 2.6f);
        string stats =
            $"TACOS : {_progress.TotalTacocatsCollected:00}/{_progress.TotalTacocatsAll:00}   ·   " +
            $"DEFUSE : {_progress.TotalDefused:00}/{_progress.TotalBombCatsAll:00}   ·   " +
            $"CHATONS : {_progress.TotalKittensCollected:00}/{_progress.TotalKittensAll:00}";
        Toon.Text(this, new Vector2(cx, 118f), stats, 22, Palette.Gold, 4, HorizontalAlignment.Center, 780f);
    }

    private void DrawBottomCard(Vector2 size)
    {
        var n = _nav.SelectedNode;
        bool unlocked = _progress.IsUnlocked(n.Id);
        var rec = _progress.GetRecord(n.Id);
        var r = new Rect2(size.X / 2f - 460f, size.Y - 150f, 920f, 126f);
        Toon.Rect(this, r, new Color("221c19") with { A = 0.90f }, 3.2f);
        DrawRect(r.Grow(-6f), Palette.Gold with { A = 0.7f }, false, 2f);

        string badge = n.HasBoss ? "  [BOSS]" : "";
        string status = !n.IsPlayable ? "BIENTÔT DISPONIBLE"
            : !unlocked ? "VERROUILLÉ — FINIS 1-1 D'ABORD"
            : rec.Completed ? $"COMPLÉTÉ  ·  Score : {rec.BestScore:000000}  ·  Temps : {rec.BestTime:0.0} s"
            : "PRÊT À JOUER !";

        Toon.Text(this, new Vector2(size.X / 2f, r.Position.Y + 42f), $"{n.Id} — {n.Name}{badge}", 32, n.HasBoss ? Palette.LavaCore : Palette.Gold, 5, HorizontalAlignment.Center, 880f);
        Toon.Text(this, new Vector2(size.X / 2f, r.Position.Y + 78f), status, 22, unlocked ? Palette.White : Palette.Smoke, 3, HorizontalAlignment.Center, 880f);
        Toon.Text(this, new Vector2(size.X / 2f, r.Position.Y + 110f), "← / → : choisir   ·   A / Espace : jouer   ·   Select + Start (ou Q) : quitter", 20, Palette.Metal, 0, HorizontalAlignment.Center, 880f);
    }
}
