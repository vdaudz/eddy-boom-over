using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Progress;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;

namespace EddyBoomOver.Game.UI;

/// <summary>Minimal HUD (spec 004) + overlays: level banner, GAME OVER gag, pause, level complete.</summary>
public partial class Hud : CanvasLayer
{
    private readonly GameWorld _world;
    private HudView _view = null!;

    public Hud(GameWorld world)
    {
        _world = world;
        Name = "Hud";
        Layer = 10;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        _view = new HudView(_world);
        AddChild(_view);
    }

    private partial class HudView : Control
    {
        private readonly GameWorld _w;
        private float _time;

        public HudView(GameWorld w)
        {
            _w = w;
            MouseFilter = MouseFilterEnum.Ignore;
            ProcessMode = ProcessModeEnum.Always;
        }

        public override void _Ready() => SetAnchorsPreset(LayoutPreset.FullRect);

        public override void _Process(double delta)
        {
            _time += (float)delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var size = GetViewportRect().Size;
            DrawLives(new Vector2(36f, 30f));
            var t = _w.Tally;
            Toon.Text(this, new Vector2(34f, 132f), HudFormatter.Defuse(t.Defused, t.BombCatsTotal), 34, Palette.Spark, 9, HorizontalAlignment.Left);
            float y = 168f;
            KittenIcon(new Vector2(52f, y + 4f));
            Toon.Text(this, new Vector2(80f, y + 18f), HudFormatter.Counter(t.GoldenKittens, t.GoldenKittensTotal), 30, Palette.White, 8, HorizontalAlignment.Left);
            TacoIcon(new Vector2(232f, y + 6f));
            Toon.Text(this, new Vector2(262f, y + 18f), HudFormatter.Counter(t.Tacocats, t.TacocatsTotal), 30, Palette.White, 8, HorizontalAlignment.Left);
            PliersIcon(new Vector2(372f, y + 4f));
            Toon.Text(this, new Vector2(396f, y + 18f), HudFormatter.Kits(t.DefuseKits), 30, t.DefuseKits > 0 ? Palette.White : Palette.Smoke, 8, HorizontalAlignment.Left);

            DrawProgress(new Vector2(size.X - 560f, 58f), 380f);
            Toon.Text(this, new Vector2(size.X / 2f, 50f), HudFormatter.Score(t.Score), 30, Palette.White, 8);

            DrawOverlays(size);
        }

        private void DrawLives(Vector2 at)
        {
            var hearts = HudFormatter.Hearts(_w.Lives.Lives, _w.Lives.MaxLives);
            for (int i = 0; i < hearts.Length; i++) CatHead(at + new Vector2(30f + i * 66f, 34f), 26f, hearts[i] ? Palette.Heart : new Color("4a4a4a"));
        }

        private void CatHead(Vector2 c, float r, Color fill)
        {
            Toon.Poly(this, [c + new Vector2(-r * 0.95f, -r * 0.2f), c + new Vector2(-r * 0.8f, -r * 1.25f), c + new Vector2(-r * 0.2f, -r * 0.75f)], fill, 4f);
            Toon.Poly(this, [c + new Vector2(r * 0.95f, -r * 0.2f), c + new Vector2(r * 0.8f, -r * 1.25f), c + new Vector2(r * 0.2f, -r * 0.75f)], fill, 4f);
            Toon.Ellipse(this, c, new Vector2(r, r * 0.85f), fill, 4.5f);
            DrawCircle(c + new Vector2(-r * 0.35f, -r * 0.1f), r * 0.16f, Palette.Ink);
            DrawCircle(c + new Vector2(r * 0.35f, -r * 0.1f), r * 0.16f, Palette.Ink);
            DrawArc(c + new Vector2(0f, r * 0.2f), r * 0.22f, 0.3f, Mathf.Pi - 0.3f, 8, Palette.Ink, 3f, true);
        }

        private void KittenIcon(Vector2 c)
        {
            Toon.Poly(this, [c + new Vector2(-14f, -4f), c + new Vector2(-11f, -22f), c + new Vector2(-2f, -11f)], Palette.Gold, 3.5f);
            Toon.Poly(this, [c + new Vector2(14f, -4f), c + new Vector2(11f, -22f), c + new Vector2(2f, -11f)], Palette.Gold, 3.5f);
            Toon.Ellipse(this, c, new Vector2(16f, 14f), Palette.Gold, 3.5f);
            DrawCircle(c + new Vector2(-5f, -1f), 2.5f, Palette.Ink);
            DrawCircle(c + new Vector2(5f, -1f), 2.5f, Palette.Ink);
        }

        private void TacoIcon(Vector2 c)
        {
            var shell = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.Pi * i / 12f;
                shell.Add(c + new Vector2(-Mathf.Cos(a) * 20f, 8f - Mathf.Sin(a) * 20f));
            }

            Toon.Poly(this, shell.ToArray(), Palette.Taco, 3.5f);
            DrawLine(c + new Vector2(-18f, 8f), c + new Vector2(18f, 8f), Palette.Lettuce, 5f);
        }

        private void PliersIcon(Vector2 c)
        {
            Toon.Polyline(this, [c + new Vector2(-3f, -2f), c + new Vector2(-10f, 16f)], 6f, Palette.TntRed, 3f);
            Toon.Polyline(this, [c + new Vector2(3f, -2f), c + new Vector2(10f, 16f)], 6f, Palette.TntRed, 3f);
            Toon.Poly(this, [c + new Vector2(-3f, 0f), c + new Vector2(-5f, -18f), c + new Vector2(5f, -18f), c + new Vector2(3f, 0f)], Palette.Metal, 3f);
        }

        private void DrawProgress(Vector2 at, float width)
        {
            // Skull --o--> EXIT
            var skull = at + new Vector2(0f, 0f);
            Toon.Circle(this, skull, 20f, Palette.White, 4f);
            Toon.Rect(this, new Rect2(skull + new Vector2(-10f, 12f), new Vector2(20f, 12f)), Palette.White, 3.5f);
            DrawCircle(skull + new Vector2(-7f, -2f), 5f, Palette.Ink);
            DrawCircle(skull + new Vector2(7f, -2f), 5f, Palette.Ink);
            var a = at + new Vector2(34f, 0f);
            var b = at + new Vector2(width, 0f);
            Toon.Stroke(this, a, b, 6f, Palette.White, 3f);
            Toon.Poly(this, [b + new Vector2(0f, -14f), b + new Vector2(22f, 0f), b + new Vector2(0f, 14f)], Palette.White, 3.5f);
            var dot = a.Lerp(b, _w.Progress.Current);
            Toon.Circle(this, a.Lerp(b, _w.Progress.Best), 7f, Palette.Smoke, 2.5f);
            Toon.Circle(this, dot, 11f, Palette.Gold, 3.5f);
            Toon.Text(this, b + new Vector2(36f, 14f), "EXIT", 38, Palette.White, 9, HorizontalAlignment.Left);
        }

        private void DrawOverlays(Vector2 size)
        {
            var center = size / 2f;
            float age = _w.ElapsedTime;

            if (age < 3.2f && !_w.IsComplete)
            {
                float a = Mathf.Clamp(3.2f - age, 0f, 1f);
                Toon.Text(this, center + new Vector2(0f, -250f), "1-1", 52, Palette.Gold with { A = a }, 12);
                Toon.Text(this, center + new Vector2(0f, -180f), _w.Layout.Name.ToUpperInvariant(), 72, Palette.White with { A = a }, 16, HorizontalAlignment.Center, 1600f);
            }

            if (age < 9f && !_w.IsComplete)
            {
                float a = Mathf.Clamp(9f - age, 0f, 1f);
                Toon.Text(this, new Vector2(center.X, size.Y - 40f),
                    "Courir : stick/croix · Sauter (x2) : A / Espace · Batte : X / J · Désamorcer : B / K · Pause : Start / Échap",
                    26, Palette.White with { A = a }, 7, HorizontalAlignment.Center, 1800f);
            }

            if (_w.Lives.IsDead && _w.CurrentGag is { } gag)
            {
                float k = _w.Lives.DeathProgress;
                float s = 0.7f + 0.4f * MathF.Min(1f, k * 5f);
                DrawSetTransform(center + new Vector2(0f, -40f), -0.06f, new Vector2(s, s));
                Toon.Text(this, Vector2.Zero, DeathGags.Title, 120, Palette.TntRed, 22, HorizontalAlignment.Center, 1400f);
                Toon.Text(this, new Vector2(0f, 80f), gag, 52, Palette.White, 12, HorizontalAlignment.Center, 1400f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }

            if (_w.IsComplete) DrawComplete(size);
            if (GetTree().Paused) DrawPause(size);

            if (_w.QuitProgress > 0f)
            {
                DrawArc(new Vector2(size.X - 70f, size.Y - 70f), 36f, -Mathf.Pi / 2f, -Mathf.Pi / 2f + Mathf.Tau * _w.QuitProgress, 32, Palette.TntRed, 10f, true);
                Toon.Text(this, new Vector2(size.X - 70f, size.Y - 130f), "Quitter…", 26, Palette.White, 7, HorizontalAlignment.Center, 300f);
            }
        }

        private void Panel(Vector2 size)
        {
            DrawRect(new Rect2(Vector2.Zero, size), new Color(0f, 0f, 0f, 0.55f));
            var r = new Rect2(size / 2f - new Vector2(560f, 300f), new Vector2(1120f, 600f));
            Toon.Rect(this, r, new Color("2b2433"), 8f);
            DrawRect(new Rect2(r.Position + new Vector2(16f, 16f), r.Size - new Vector2(32f, 32f)), Palette.Gold, false, 4f);
        }

        private void DrawComplete(Vector2 size)
        {
            Panel(size);
            var c = size / 2f;
            var t = _w.Tally;
            Toon.Text(this, c + new Vector2(0f, -190f), "NIVEAU TERMINÉ !", 84, Palette.Gold, 16, HorizontalAlignment.Center, 1100f);
            string[] lines =
            [
                $"Chatons dorés : {HudFormatter.Counter(t.GoldenKittens, t.GoldenKittensTotal)}",
                $"Tacocats : {HudFormatter.Counter(t.Tacocats, t.TacocatsTotal)}",
                HudFormatter.Defuse(t.Defused, t.BombCatsTotal),
                $"Morts : {_w.Lives.DeathCount}   ·   Temps : {_w.CompletionTime:0.0} s",
                $"Score : {HudFormatter.Score(t.Score)}",
            ];
            for (int i = 0; i < lines.Length; i++)
                Toon.Text(this, c + new Vector2(0f, -90f + i * 56f), lines[i], 40, Palette.White, 9, HorizontalAlignment.Center, 1100f);
            if (_w.CompleteFor > 1f && (int)(_time * 2f) % 2 == 0)
                Toon.Text(this, c + new Vector2(0f, 240f), "A / Espace : rejouer", 38, Palette.TntRed, 8, HorizontalAlignment.Center, 1100f);
        }

        private void DrawPause(Vector2 size)
        {
            Panel(size);
            var c = size / 2f;
            Toon.Text(this, c + new Vector2(0f, -170f), "PAUSE", 110, Palette.Gold, 18, HorizontalAlignment.Center, 1100f);
            string[] lines =
            [
                "Start / Échap : reprendre",
                "Select / R : recommencer le niveau",
                "Maintenir Select + Start (ou Q) : quitter",
            ];
            for (int i = 0; i < lines.Length; i++)
                Toon.Text(this, c + new Vector2(0f, -30f + i * 70f), lines[i], 42, Palette.White, 9, HorizontalAlignment.Center, 1100f);
            var pads = Godot.Input.GetConnectedJoypads();
            string padInfo = pads.Count == 0 ? "Aucune manette détectée" : string.Join("  ·  ", pads.Select(p => Godot.Input.GetJoyName(p)));
            Toon.Text(this, c + new Vector2(0f, 230f), padInfo, 26, Palette.Metal, 0, HorizontalAlignment.Center, 1100f);
        }
    }
}
