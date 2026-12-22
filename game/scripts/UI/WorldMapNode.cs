using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Game.Input;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.UI;

/// <summary>
/// Fullscreen illustrated progression map inspired by docs/concept-art/01-world-map.jpg (spec 012).
/// Shows the 5 biomes (Swamp, Cemetery, Potato Craters &amp; TNT, Bomb-Cat Factory, Volcano/Hell),
/// global counters, animated mini Petit Barbare cursor, and selected level card.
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
        // Base sky/earth parchment gradient.
        Toon.GradientRect(this, new Rect2(0f, 0f, w, h * 0.45f), new Color("7d6480"), new Color("d99b6a"));
        Toon.GradientRect(this, new Rect2(0f, h * 0.45f, w, h * 0.55f), new Color("8c7d5e"), new Color("4d5c3e"));

        // 1. World 1 — Swamp (bottom-left).
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[20], new Vector2(w * 0.16f, h * 0.78f), new Vector2(w * 0.24f, h * 0.26f)), Palette.SwampMid);
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[16], new Vector2(w * 0.15f, h * 0.74f), new Vector2(w * 0.14f, h * 0.12f)), Palette.SwampSurface);
        // Tiny purple tentacles peeking out.
        Toon.TaperedStroke(this, [new(w * 0.21f, h * 0.62f), new(w * 0.23f, h * 0.54f), new(w * 0.20f, h * 0.48f)], 16f, 5f, Palette.Octopus, null, Palette.OctopusDark, 2.2f);
        Toon.TaperedStroke(this, [new(w * 0.25f, h * 0.60f), new(w * 0.27f, h * 0.51f), new(w * 0.29f, h * 0.47f)], 14f, 5f, Palette.Octopus, null, Palette.OctopusDark, 2.2f);
        Toon.Text(this, new Vector2(w * 0.16f, h * 0.90f), "MARAIS DE LA LITIÈRE", 22, Palette.White, 5, HorizontalAlignment.Center, 380f);

        // 2. Cemetery of Lost Lives (top-left).
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[18], new Vector2(w * 0.16f, h * 0.32f), new Vector2(w * 0.20f, h * 0.18f)), new Color("4d4354"));
        for (int i = 0; i < 3; i++)
        {
            var gx = w * (0.08f + i * 0.06f);
            var gy = h * (0.31f + (i % 2) * 0.03f);
            Toon.Rect(this, new Rect2(gx, gy, 24f, 32f), Palette.Stone, 2.0f);
        }
        Toon.Text(this, new Vector2(w * 0.16f, h * 0.21f), "CIMETIÈRE DES VIES PERDUES", 20, Palette.White, 5, HorizontalAlignment.Center, 380f);

        // 3. Potato Craters & TNT Hills (bottom-center).
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[20], new Vector2(w * 0.56f, h * 0.78f), new Vector2(w * 0.26f, h * 0.24f)), new Color("c49b6c"));
        Toon.ShadedEllipse(this, new Vector2(w * 0.48f, h * 0.76f), new Vector2(56f, 22f), new Color("7d5b3e"), 2.4f, shade: 0.2f);
        Toon.Rect(this, new Rect2(w * 0.63f, h * 0.70f, 38f, 38f), Palette.Crate, 2.4f);
        Toon.Text(this, new Vector2(w * 0.649f, h * 0.728f), "TNT", 12, Palette.TntRed, 3, HorizontalAlignment.Center, 60f);
        Toon.Text(this, new Vector2(w * 0.56f, h * 0.90f), "CRATÈRE PATATE & TNT", 22, Palette.White, 5, HorizontalAlignment.Center, 380f);

        // 4. Bomb-Cat Factory (center).
        var fx = w * 0.46f;
        var fy = h * 0.40f;
        Toon.Rect(this, new Rect2(fx, fy, 170f, 108f), new Color("9e4b3c"), 3.0f);
        Toon.Rect(this, new Rect2(fx + 26f, fy - 48f, 24f, 48f), Palette.Metal.Darkened(0.2f), 2.4f);
        Toon.Rect(this, new Rect2(fx + 74f, fy - 62f, 26f, 62f), Palette.Metal.Darkened(0.2f), 2.4f);
        DrawLine(new Vector2(fx + 20f, fy + 26f), new Vector2(fx + 145f, fy + 76f), Palette.LaserRed, 3.5f, true);
        DrawLine(new Vector2(fx + 145f, fy + 26f), new Vector2(fx + 20f, fy + 76f), Palette.LaserRed, 3.5f, true);
        Toon.Text(this, new Vector2(fx + 85f, fy + 132f), "USINE DE CHATS-BOMBES", 20, Palette.White, 5, HorizontalAlignment.Center, 360f);

        // 5. Volcano / Hell (right).
        var vx = w * 0.83f;
        var vy = h * 0.46f;
        this.SpanColoredPolygon(Toon.EllipsePoints(stackalloc Vector2[20], new Vector2(w * 0.85f, h * 0.58f), new Vector2(w * 0.24f, h * 0.34f)), Palette.HellRockDark);
        this.SpanColoredPolygon([new(vx - 190f, vy + 180f), new(vx - 54f, vy - 180f), new(vx + 54f, vy - 180f), new(vx + 190f, vy + 180f)], Palette.HellRock);
        Toon.Closed(this, [new(vx - 190f, vy + 180f), new(vx - 54f, vy - 180f), new(vx + 54f, vy - 180f), new(vx + 190f, vy + 180f)], Palette.Ink, 3.2f);
        // Lava crater + glowing flow.
        this.SpanColoredPolygon([new(vx - 46f, vy - 180f), new(vx + 46f, vy - 180f), new(vx + 18f, vy - 130f), new(vx - 18f, vy - 130f)], Palette.LavaSurface);
        this.SpanPolyline([new(vx - 10f, vy - 150f), new(vx - 42f, vy - 30f), new(vx - 26f, vy + 120f)], Palette.LavaSurface, 12f, true);
        Toon.Glow(this, new Vector2(vx, vy - 180f), 110f, Palette.LavaSurface with { A = 0.45f });
        Toon.Text(this, new Vector2(vx, h * 0.20f), "L'ENFER DU VOLCAN", 24, Palette.LavaCore, 6, HorizontalAlignment.Center, 360f);
    }

    private void DrawPaths(Vector2 size)
    {
        var nodes = _nav.Nodes;
        for (int i = 0; i < nodes.Count - 1; i++)
        {
            var a = NodePos(size, nodes[i]);
            var b = NodePos(size, nodes[i + 1]);
            DrawDashed(a, b, Palette.White with { A = 0.85f });
        }

        // Direct unlock arc from 1-1 to 2-1 so the progression link is unmistakable!
        var n1 = LevelCatalog.FindNode(LevelCatalog.SwampId);
        var n2 = LevelCatalog.FindNode(LevelCatalog.HellId);
        if (n1 is { } s && n2 is { } e)
            DrawDashed(NodePos(size, s), NodePos(size, e), _progress.IsUnlocked(LevelCatalog.HellId) ? Palette.Gold : Palette.Smoke);
    }

    private void DrawDashed(Vector2 a, Vector2 b, Color col)
    {
        int steps = Math.Max(4, (int)(a.DistanceTo(b) / 28f));
        for (int i = 0; i < steps; i += 2)
        {
            var p0 = a.Lerp(b, i / (float)steps);
            var p1 = a.Lerp(b, MathF.Min(1f, (i + 1) / (float)steps));
            DrawLine(p0, p1, col, 5f, true);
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

            float pulse = sel ? 1.16f + 0.08f * MathF.Sin(_time * 8f) : 1f;
            if (sel) Toon.Glow(this, p, 64f, (unlocked ? Palette.Gold : Palette.TntRed) with { A = 0.45f });

            DrawSetTransform(p, 0f, new Vector2(pulse, pulse));
            var disc = !n.IsPlayable ? Palette.Smoke : done ? Palette.Gold : unlocked ? Palette.Spark : new Color("5c5557");
            Toon.ShadedEllipse(this, Vector2.Zero, new Vector2(36f, 22f), disc, 3.0f, shade: 0.22f);

            if (n.IsPlayable && unlocked)
            {
                // Flag on unlocked / completed nodes.
                Toon.Stroke(this, new Vector2(0f, -6f), new Vector2(0f, -58f), 5f, Palette.WoodDark, 2.2f);
                var fCol = done ? Palette.Gold : Palette.TntRed;
                Toon.Poly(this, [new(2f, -58f), new(36f, -46f), new(2f, -34f)], fCol, 2.2f);
            }
            else
            {
                // Padlock on locked or coming-soon milestones.
                Toon.Rect(this, new Rect2(-12f, -24f, 24f, 20f), Palette.Metal, 2.2f);
                DrawArc(new Vector2(0f, -24f), 8f, Mathf.Pi, Mathf.Tau, 10, Palette.Ink, 3.2f, true);
            }

            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            Toon.Text(this, p + new Vector2(0f, 44f), n.Id, 24, n.HasBoss ? Palette.LavaCore : Palette.White, 6, HorizontalAlignment.Center, 120f);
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
