using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Magic;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;

namespace EddyBoomOver.Game.UI;

/// <summary>Illustrated BD HUD (spec 004 + spec 008 polish) + overlays: banner, GAME OVER gag, pause, level complete.</summary>
public partial class Hud : CanvasLayer
{
    private readonly GameWorld _world;

    public Hud(GameWorld world)
    {
        _world = world;
        Name = "Hud";
        Layer = 10;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <summary>The static panel (PF-09): redrawn only when one of its values changes.</summary>
    internal Control StaticPanel { get; private set; } = null!;

    public override void _Ready()
    {
        StaticPanel = new HudView(_world, isStatic: true) { Name = "Static" };
        AddChild(StaticPanel);
        AddChild(new HudView(_world, isStatic: false) { Name = "Dynamic" });
    }

    /// <summary>Everything the static panel shows: when it is unchanged the panel is not redrawn (spec 011, PF-09).</summary>
    private readonly record struct StaticKey(
        int Lives, int MaxLives, int Defused, int Cats, int Kittens, int KittensTotal,
        int Tacos, int TacosTotal, int Kits, int Score, int BestPx, Vector2 Size,
        MagicItemKind? Item, int Charges);

    /// <summary>
    /// Two layers: the static panel (lives, counters, score, progress track) is rebuilt only when a value changes;
    /// the dynamic layer (pulsing progress dot, banners, gags, pause, level complete) is cheap and redrawn every frame.
    /// </summary>
    private partial class HudView : Control
    {
        private const float ProgressWidth = 360f;

        private readonly GameWorld _w;
        private readonly bool _static;
        private float _time;
        private StaticKey? _drawnKey;
        private string? _levelTitle;
        private StyleBoxFlat? _barStyle;

        public HudView(GameWorld w, bool isStatic)
        {
            _w = w;
            _static = isStatic;
            MouseFilter = MouseFilterEnum.Ignore;
            ProcessMode = ProcessModeEnum.Always;
        }

        public override void _Ready() => SetAnchorsPreset(LayoutPreset.FullRect);

        public override void _Process(double delta)
        {
            _time += (float)delta;
            if (!_static)
            {
                QueueRedraw();
                return;
            }

            var key = CurrentKey();
            if (key == _drawnKey) return;
            _drawnKey = key;
            QueueRedraw();
        }

        private StaticKey CurrentKey()
        {
            var t = _w.Tally;
            return new StaticKey(_w.Lives.Lives, _w.Lives.MaxLives, t.Defused, t.BombCatsTotal, t.GoldenKittens, t.GoldenKittensTotal,
                t.Tacocats, t.TacocatsTotal, t.DefuseKits, t.Score, (int)MathF.Round(_w.Progress.Best * ProgressWidth), GetViewportRect().Size,
                _w.Magic.Held, _w.Magic.Charges);
        }

        private Vector2 ProgressAt(Vector2 size) => new(size.X - 540f, 52f);

        public override void _Draw()
        {
            var size = GetViewportRect().Size;
            if (!_static)
            {
                DrawProgressDot(ProgressAt(size), ProgressWidth);
                DrawOverlays(size);
                return;
            }

            DrawLives(new Vector2(36f, 30f));
            var t = _w.Tally;
            string defuseText = HudFormatter.Defuse(t.Defused, t.BombCatsTotal);
            Toon.Text(this, new Vector2(34f, 132f), defuseText, 34, Palette.Spark, 6, HorizontalAlignment.Left);
            DrawSetTransform(new Vector2(34f + defuseText.Length * 18.5f + 36f, 119f), 0.22f, new Vector2(0.84f, 0.84f));
            PliersIcon(Vector2.Zero);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            float y = 168f;
            KittenIcon(new Vector2(52f, y + 4f));
            Toon.Text(this, new Vector2(80f, y + 18f), HudFormatter.Counter(t.GoldenKittens, t.GoldenKittensTotal), 30, Palette.White, 6, HorizontalAlignment.Left);
            TacoIcon(new Vector2(232f, y + 6f));
            Toon.Text(this, new Vector2(262f, y + 18f), HudFormatter.Counter(t.Tacocats, t.TacocatsTotal), 30, Palette.White, 6, HorizontalAlignment.Left);
            PliersIcon(new Vector2(372f, y + 4f));
            Toon.Text(this, new Vector2(396f, y + 18f), HudFormatter.Kits(t.DefuseKits), 30, t.DefuseKits > 0 ? Palette.White : Palette.Smoke, 6, HorizontalAlignment.Left);

            // Magic item (spec 016): icon, charges and its button.
            if (_w.Magic.Held is { } item)
            {
                MagicArt.Draw(this, item, new Vector2(56f, 246f), 0.72f);
                Toon.Text(this, new Vector2(88f, 258f), $"x{_w.Magic.Charges}   Y / L", 30, MagicArt.Magenta.Lightened(0.35f), 6, HorizontalAlignment.Left);
            }

            // Top-center: score only (level name appears in the intro banner).
            Toon.Text(this, new Vector2(size.X / 2f, 54f), HudFormatter.Score(t.Score), 30, Palette.Spark, 6, HorizontalAlignment.Center, 360f);

            DrawProgress(ProgressAt(size), ProgressWidth);
        }

        private void DrawLives(Vector2 at)
        {
            var hearts = HudFormatter.Hearts(_w.Lives.Lives, _w.Lives.MaxLives);
            // Bonus lives (PT-05): tighten the row so up to 9 heads stay in the corner.
            bool crowded = hearts.Length > 5;
            float step = crowded ? 50f : 68f;
            float radius = crowded ? 20f : 26f;
            for (int i = 0; i < hearts.Length; i++)
                CatHead(at + new Vector2(30f + i * step, 34f), radius, hearts[i] ? Palette.Heart : new Color("4d4a4c"));
        }

        private void CatHead(Vector2 c, float r, Color fill)
        {
            // Outer ears + darker inner triangles.
            ReadOnlySpan<Vector2> leftEar = [c + new Vector2(-r * 0.96f, -r * 0.16f), c + new Vector2(-r * 0.8f, -r * 1.28f), c + new Vector2(-r * 0.2f, -r * 0.72f)];
            ReadOnlySpan<Vector2> rightEar = [c + new Vector2(r * 0.96f, -r * 0.16f), c + new Vector2(r * 0.8f, -r * 1.28f), c + new Vector2(r * 0.2f, -r * 0.72f)];
            Toon.Poly(this, leftEar, fill, 2.4f);
            Toon.Poly(this, rightEar, fill, 2.4f);
            this.SpanColoredPolygon([c + new Vector2(-r * 0.74f, -r * 0.42f), c + new Vector2(-r * 0.71f, -r * 0.98f), c + new Vector2(-r * 0.34f, -r * 0.68f)], fill.Darkened(0.35f));
            this.SpanColoredPolygon([c + new Vector2(r * 0.74f, -r * 0.42f), c + new Vector2(r * 0.71f, -r * 0.98f), c + new Vector2(r * 0.34f, -r * 0.68f)], fill.Darkened(0.35f));

            // Volumetric shaded head.
            Toon.ShadedEllipse(this, c, new Vector2(r, r * 0.84f), fill, 2.6f, shade: 0.26f);

            // Expressive eyes with white specular dot.
            var le = c + new Vector2(-r * 0.36f, -r * 0.1f);
            var re = c + new Vector2(r * 0.36f, -r * 0.1f);
            DrawCircle(le, r * 0.18f, Palette.Ink);
            DrawCircle(re, r * 0.18f, Palette.Ink);
            DrawCircle(le + new Vector2(-r * 0.06f, -r * 0.06f), r * 0.07f, Palette.White);
            DrawCircle(re + new Vector2(-r * 0.06f, -r * 0.06f), r * 0.07f, Palette.White);

            // Little snout & whiskers.
            DrawArc(c + new Vector2(-r * 0.12f, r * 0.22f), r * 0.14f, 0.1f, Mathf.Pi - 0.1f, 6, Palette.Ink, 2.0f, true);
            DrawArc(c + new Vector2(r * 0.12f, r * 0.22f), r * 0.14f, 0.1f, Mathf.Pi - 0.1f, 6, Palette.Ink, 2.0f, true);
            DrawCircle(c + new Vector2(0f, r * 0.14f), r * 0.09f, Palette.Ink);
            DrawLine(c + new Vector2(-r * 0.62f, r * 0.12f), c + new Vector2(-r * 1.02f, r * 0.04f), Palette.Ink with { A = 0.85f }, 1.6f, true);
            DrawLine(c + new Vector2(-r * 0.62f, r * 0.26f), c + new Vector2(-r * 0.98f, r * 0.32f), Palette.Ink with { A = 0.85f }, 1.6f, true);
            DrawLine(c + new Vector2(r * 0.62f, r * 0.12f), c + new Vector2(r * 1.02f, r * 0.04f), Palette.Ink with { A = 0.85f }, 1.6f, true);
            DrawLine(c + new Vector2(r * 0.62f, r * 0.26f), c + new Vector2(r * 0.98f, r * 0.32f), Palette.Ink with { A = 0.85f }, 1.6f, true);
        }

        private void KittenIcon(Vector2 c)
        {
            Toon.Poly(this, [c + new Vector2(-14f, -4f), c + new Vector2(-11f, -22f), c + new Vector2(-2f, -11f)], Palette.Gold, 2.2f);
            Toon.Poly(this, [c + new Vector2(14f, -4f), c + new Vector2(11f, -22f), c + new Vector2(2f, -11f)], Palette.Gold, 2.2f);
            Toon.ShadedEllipse(this, c, new Vector2(16f, 14f), Palette.Gold, 2.2f, shade: 0.22f);
            DrawCircle(c + new Vector2(-5f, -1f), 2.3f, Palette.Ink);
            DrawCircle(c + new Vector2(5f, -1f), 2.3f, Palette.Ink);
            Toon.Glint(this, c + new Vector2(-8f, -8f), c + new Vector2(-3f, -9f), 2f, 0.5f);
        }

        private void TacoIcon(Vector2 c)
        {
            Span<Vector2> shell = stackalloc Vector2[13];
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.Pi * i / 12f;
                shell[i] = c + new Vector2(-Mathf.Cos(a) * 20f, 8f - Mathf.Sin(a) * 20f);
            }

            Toon.Poly(this, shell, Palette.Taco, 2.2f);
            DrawCircle(c + new Vector2(-10f, -2f), 2f, Palette.GoldDark with { A = 0.6f });
            DrawCircle(c + new Vector2(8f, -5f), 2.2f, Palette.GoldDark with { A = 0.6f });
            DrawLine(c + new Vector2(-18f, 8f), c + new Vector2(18f, 8f), Palette.Lettuce, 4.5f);
            Toon.Glint(this, c + new Vector2(-9f, -11f), c + new Vector2(-2f, -12f), 2f, 0.45f);
        }

        private void PliersIcon(Vector2 c)
        {
            Toon.Polyline(this, [c + new Vector2(-3f, -2f), c + new Vector2(-10f, 16f)], 5.6f, Palette.TntRed, 2.0f);
            Toon.Polyline(this, [c + new Vector2(3f, -2f), c + new Vector2(10f, 16f)], 5.6f, Palette.TntRed, 2.0f);
            Toon.Poly(this, [c + new Vector2(-3f, 0f), c + new Vector2(-5f, -18f), c + new Vector2(5f, -18f), c + new Vector2(3f, 0f)], Palette.Metal, 2.0f);
            Toon.Circle(this, c + new Vector2(0f, -2f), 3.4f, Palette.Metal.Darkened(0.2f), 1.6f);
            Toon.Glint(this, c + new Vector2(-2f, -15f), c + new Vector2(-1f, -8f), 1.6f);
        }

        private void DrawProgress(Vector2 at, float width)
        {
            var skull = at;
            var a = at + new Vector2(34f, 0f);
            var b = at + new Vector2(width, 0f);

            // Soft drop shadow behind bar & skull.
            DrawLine(a + new Vector2(0f, 4f), b + new Vector2(0f, 4f), Palette.Ink with { A = 0.3f }, 11f, true);
            DrawCircle(skull + new Vector2(0f, 4f), 21f, Palette.Ink with { A = 0.3f });

            Toon.ShadedEllipse(this, skull, new Vector2(20f, 19f), Palette.White, 2.6f, shade: 0.2f);
            Toon.Rect(this, new Rect2(skull + new Vector2(-10f, 11f), new Vector2(20f, 11f)), Palette.White, 2.2f);
            DrawCircle(skull + new Vector2(-7f, -2f), 4.8f, Palette.Ink);
            DrawCircle(skull + new Vector2(7f, -2f), 4.8f, Palette.Ink);
            DrawLine(skull + new Vector2(-3f, 14f), skull + new Vector2(-3f, 21f), Palette.Ink, 1.8f);
            DrawLine(skull + new Vector2(3f, 14f), skull + new Vector2(3f, 21f), Palette.Ink, 1.8f);

            Toon.Stroke(this, a, b, 6.5f, Palette.White, 2.2f);
            Toon.Poly(this, [b + new Vector2(-2f, -14f), b + new Vector2(22f, 0f), b + new Vector2(-2f, 14f)], Palette.White, 2.2f);

            var bestDot = a.Lerp(b, _w.Progress.Best);
            Toon.Circle(this, bestDot, 7.5f, Palette.Smoke, 1.8f);

            Toon.Text(this, b + new Vector2(34f, 13f), "EXIT", 34, Palette.White, 6, HorizontalAlignment.Left);
        }

        private void DrawProgressDot(Vector2 at, float width)
        {
            var dot = (at + new Vector2(34f, 0f)).Lerp(at + new Vector2(width, 0f), _w.Progress.Current);
            Toon.Glow(this, dot, 24f, Palette.Gold with { A = 0.45f + 0.15f * MathF.Sin(_time * 4f) });
            Toon.ShadedEllipse(this, dot, new Vector2(11.5f, 11.5f), Palette.Gold, 2.2f, shade: 0.22f);
            Toon.Glint(this, dot + new Vector2(-4f, -4f), dot + new Vector2(-1f, -6f), 2f);
        }

        private void DrawOverlays(Vector2 size)
        {
            var center = size / 2f;
            float age = _w.ElapsedTime;

            if (_w.Magic.Active is { } effect && !_w.IsComplete)
            {
                var bar = new Rect2(center.X - 150f, 112f, 300f, 16f);
                Toon.Text(this, new Vector2(center.X, 100f), MagicTable.Label(effect), 34, MagicArt.Magenta.Lightened(0.3f), 7);
                Toon.Rect(this, bar, Palette.Ink, 3f);
                DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * _w.Magic.RemainingRatio, bar.Size.Y)), MagicArt.Magenta);
            }

            if (age < 3.2f && !_w.IsComplete)
            {
                float a = Mathf.Clamp(3.2f - age, 0f, 1f);
                Toon.Text(this, center + new Vector2(0f, -250f), _w.Layout.Id, 52, Palette.Gold with { A = a }, 9);
                Toon.Text(this, center + new Vector2(0f, -180f), _levelTitle ??= _w.Layout.Name.ToUpperInvariant(), 72, Palette.White with { A = a }, 12, HorizontalAlignment.Center, 1600f);
            }

            if (_w.Boss is { Model.ShowHudBar: true } boss && !_w.IsComplete)
                DrawBossBar(size, boss.Model);

            if (age < 9f && !_w.IsComplete)
            {
                float a = Mathf.Clamp(9f - age, 0f, 1f);
                float barW = MathF.Min(size.X - 120f, 1560f);
                var barRect = new Rect2(center.X - barW / 2f, size.Y - 68f, barW, 44f);
                var barStyle = _barStyle ??= new StyleBoxFlat
                {
                    BorderWidthBottom = 1,
                    BorderWidthTop = 1,
                    BorderWidthLeft = 1,
                    BorderWidthRight = 1,
                    CornerRadiusTopLeft = 16,
                    CornerRadiusTopRight = 16,
                    CornerRadiusBottomLeft = 16,
                    CornerRadiusBottomRight = 16,
                };
                barStyle.BgColor = new Color(0.08f, 0.11f, 0.08f, 0.56f * a);
                barStyle.BorderColor = new Color(0.95f, 0.90f, 0.78f, 0.22f * a);
                DrawStyleBox(barStyle, barRect);
                Toon.Text(this, new Vector2(center.X, size.Y - 38f),
                    "Courir : stick/croix · Sauter (x2) : A / Espace · Batte : X / J · Désamorcer : B / K · Magie : Y / L · Pause : Start / Échap",
                    24, Palette.White with { A = a }, 4, HorizontalAlignment.Center, barW - 24f);
            }

            if (_w.Lives.IsDead && _w.CurrentGag is { } gag)
            {
                float k = _w.Lives.DeathProgress;
                float s = 0.7f + 0.4f * MathF.Min(1f, k * 5f);
                DrawSetTransform(center + new Vector2(0f, -40f), -0.06f, new Vector2(s, s));
                Toon.Text(this, Vector2.Zero, DeathGags.Title, 120, Palette.TntRed, 16, HorizontalAlignment.Center, 1400f);
                Toon.Text(this, new Vector2(0f, 80f), gag, 52, Palette.White, 9, HorizontalAlignment.Center, 1400f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }

            if (_w.IsComplete) DrawComplete(size);
            if (GetTree().Paused) DrawPause(size);

            if (_w.QuitProgress > 0f)
            {
                DrawArc(new Vector2(size.X - 70f, size.Y - 70f), 36f, -Mathf.Pi / 2f, -Mathf.Pi / 2f + Mathf.Tau * _w.QuitProgress, 32, Palette.TntRed, 10f, true);
                Toon.Text(this, new Vector2(size.X - 70f, size.Y - 130f), "Quitter…", 26, Palette.White, 5, HorizontalAlignment.Center, 300f);
            }
        }

        private void DrawBossBar(Vector2 size, EddyBoomOver.Core.Enemies.SupremeBossCat boss)
        {
            float cx = size.X / 2f;
            float w = 680f;
            var r = new Rect2(cx - w / 2f, 92f, w, 32f);
            Toon.Text(this, new Vector2(cx, 82f), "BOSS : CHAT-BOMBE SUPRÊME", 26, Palette.White, 6, HorizontalAlignment.Center, 720f);
            Toon.Rect(this, r, new Color("231c17"), 3.2f);
            float fillW = (w - 8f) * boss.Hp / boss.MaxHealth;
            if (fillW > 0f)
                DrawRect(new Rect2(r.Position.X + 4f, r.Position.Y + 4f, fillW, r.Size.Y - 8f), boss.IsButtonArmed ? Palette.DefuseGreenBright : Palette.TntRed);
            for (int i = 1; i < boss.MaxHealth; i++)
            {
                float sx = r.Position.X + w * i / boss.MaxHealth;
                DrawLine(new Vector2(sx, r.Position.Y), new Vector2(sx, r.End.Y), Palette.Ink, 3f);
            }
            CatHead(new Vector2(r.Position.X - 24f, r.Position.Y + 16f), 20f, Palette.White);
            CatHead(new Vector2(r.End.X + 24f, r.Position.Y + 16f), 20f, Palette.White);
            // PT-06: always tell the player what to do next.
            string hint = HudFormatter.BossHint(boss.State);
            if (hint.Length > 0)
                Toon.Text(this, new Vector2(cx, r.End.Y + 34f), hint, 24, boss.IsButtonArmed ? Palette.DefuseGreenBright : Palette.White, 6, HorizontalAlignment.Center, 900f);
        }

        private void Panel(Vector2 size)
        {
            DrawRect(new Rect2(Vector2.Zero, size), new Color(0.05f, 0.08f, 0.06f, 0.58f));
            var r = new Rect2(size / 2f - new Vector2(560f, 300f), new Vector2(1120f, 600f));

            // Beveled dark slate card with wood frame and corner rivets.
            DrawRect(new Rect2(r.Position + new Vector2(0f, 12f), r.Size), Palette.Ink with { A = 0.45f });
            Toon.Rect(this, r.Grow(12f), Palette.WoodDark, 3.6f);
            DrawRect(new Rect2(r.Position - new Vector2(10f, 10f), new Vector2(r.Size.X + 20f, 10f)), Palette.Wood);
            Toon.GradientRect(this, r, new Color("2f3730"), new Color("1c221d"));
            Toon.Closed(this, [r.Position, new(r.End.X, r.Position.Y), r.End, new(r.Position.X, r.End.Y)], Palette.Ink, 3.6f);
            DrawRect(new Rect2(r.Position + new Vector2(14f, 14f), r.Size - new Vector2(28f, 28f)), Palette.Gold with { A = 0.85f }, false, 3f);

            // Corner brass rivets.
            ReadOnlySpan<Vector2> rivets =
            [
                r.Position + new Vector2(-4f, -4f),
                new(r.End.X + 4f, r.Position.Y - 4f),
                r.End + new Vector2(4f, 4f),
                new(r.Position.X - 4f, r.End.Y + 4f),
            ];
            foreach (var rv in rivets)
            {
                Toon.Circle(this, rv, 7f, Palette.Gold, 2.0f);
                DrawCircle(rv + new Vector2(-2f, -2f), 2f, Palette.White);
            }
        }

        private void DrawComplete(Vector2 size)
        {
            Panel(size);
            var c = size / 2f;
            var t = _w.Tally;
            string title = _w.Boss is { Model.State: EddyBoomOver.Core.Enemies.BossState.Defeated }
                ? "BOSS VAINCU !"
                : _w.UnlockedNextLevel ? "2-1 ENFER DÉBLOQUÉ !" : "NIVEAU TERMINÉ !";
            Toon.Text(this, c + new Vector2(0f, -190f), title, 76, Palette.Gold, 16, HorizontalAlignment.Center, 1100f);
            string[] lines =
            [
                $"Chatons dorés : {HudFormatter.Counter(t.GoldenKittens, t.GoldenKittensTotal)}",
                $"Tacocats : {HudFormatter.Counter(t.Tacocats, t.TacocatsTotal)}",
                HudFormatter.Defuse(t.Defused, t.BombCatsTotal) + (_w.Nodes.Grenadiers.Count > 0 ? $"   ·   Retours à l'envoyeur : {t.GrenadesReturned}" : ""),
                $"Morts : {_w.Lives.DeathCount}   ·   Temps : {_w.CompletionTime:0.0} s",
                $"Score : {HudFormatter.Score(t.Score)}",
            ];
            for (int i = 0; i < lines.Length; i++)
                Toon.Text(this, c + new Vector2(0f, -90f + i * 56f), lines[i], 40, Palette.White, 9, HorizontalAlignment.Center, 1100f);
            if (_w.CompleteFor > 1f && (int)(_time * 2f) % 2 == 0)
                Toon.Text(this, c + new Vector2(0f, 240f), "A / Espace : carte du monde   ·   R : rejouer", 34, Palette.TntRed, 8, HorizontalAlignment.Center, 1100f);
        }

        private void DrawPause(Vector2 size)
        {
            Panel(size);
            var c = size / 2f;
            Toon.Text(this, c + new Vector2(0f, -170f), "PAUSE", 110, Palette.Gold, 18, HorizontalAlignment.Center, 1100f);
            bool muted = EddyBoomOver.Game.Audio.AudioManager.Instance?.State.IsMuted == true;
            string[] lines =
            [
                "Start / Échap : reprendre",
                "Select / R : recommencer le niveau",
                "B / K : carte du monde",
                muted ? "M : son (coupé)" : "M : son (activé)",
                "Maintenir Select + Start (ou Q) : quitter",
            ];
            for (int i = 0; i < lines.Length; i++)
                Toon.Text(this, c + new Vector2(0f, -55f + i * 52f), lines[i], 36, Palette.White, 9, HorizontalAlignment.Center, 1100f);
            var pads = Godot.Input.GetConnectedJoypads();
            string padInfo = pads.Count == 0 ? "Aucune manette détectée" : string.Join("  ·  ", pads.Select(p => Godot.Input.GetJoyName(p)));
            Toon.Text(this, c + new Vector2(0f, 235f), padInfo, 26, Palette.Metal, 0, HorizontalAlignment.Center, 1100f);
        }
    }
}
