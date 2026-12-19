using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Stone block (solid) or wooden scaffold plank (one-way). Drawn once.</summary>
public partial class PlatformNode : StaticBody2D
{
    private PlatformDef _def;
    private float _legDepth;

    public static PlatformNode Create(PlatformDef def, float legDepth)
    {
        var node = new PlatformNode { _def = def, _legDepth = legDepth, Name = $"{def.Kind}_{(int)def.Rect.X}_{(int)def.Rect.Y}" };
        var r = def.Rect;
        node.Position = new Vector2(r.X, r.Y);
        node.CollisionLayer = PhysicsLayers.Bit(def.IsOneWay ? PhysicsLayers.OneWay : PhysicsLayers.World);
        node.CollisionMask = 0;
        var shape = new CollisionShape2D
        {
            Shape = new RectangleShape2D { Size = new Vector2(r.Width, r.Height) },
            Position = new Vector2(r.Width / 2f, r.Height / 2f),
            OneWayCollision = def.IsOneWay,
            OneWayCollisionMargin = 10f,
        };
        node.AddChild(shape);
        node.ZIndex = def.IsOneWay ? 1 : 0;
        return node;
    }

    public override void _Draw()
    {
        var w = _def.Rect.Width;
        var h = _def.Rect.Height;
        if (_def.IsOneWay) DrawWood(w, h);
        else DrawStone(w, h);
    }

    private void DrawStone(float w, float h)
    {
        int seed = (int)_def.Rect.X * 7 + (int)_def.Rect.Y;
        // Slightly irregular silhouette for a hand-drawn look.
        var outline = new List<Vector2>();
        int steps = Math.Max(2, (int)(w / 90f));
        for (int i = 0; i <= steps; i++) outline.Add(new Vector2(w * i / steps, (i == 0 || i == steps) ? 0f : -4f + 8f * Toon.Hash(seed, i)));
        int vsteps = Math.Max(2, (int)(h / 120f));
        for (int i = 1; i <= vsteps; i++) outline.Add(new Vector2(w + (i == vsteps ? 0f : -6f + 10f * Toon.Hash(seed + 1, i)), h * i / vsteps));
        for (int i = steps - 1; i >= 0; i--) outline.Add(new Vector2(w * i / steps, h));
        for (int i = vsteps - 1; i >= 1; i--) outline.Add(new Vector2(-4f + 10f * Toon.Hash(seed + 2, i), h * i / vsteps));
        var pts = outline.ToArray();
        DrawColoredPolygon(pts, Palette.Stone);

        // Brick-ish stones.
        float rowH = 58f;
        for (int row = 0; row * rowH < h; row++)
        {
            float y = 26f + row * rowH;
            if (y > h - 10f) break;
            float x = (row % 2) * 40f - 20f;
            int col = 0;
            while (x < w - 10f)
            {
                float bw = 70f + 50f * Toon.Hash(seed + row, col);
                var rect = new Rect2(MathF.Max(x + 6f, 8f), y + 4f, MathF.Min(bw - 10f, w - 16f - MathF.Max(x + 6f, 8f)), MathF.Min(rowH - 10f, h - y - 10f));
                if (rect.Size.X > 12f && rect.Size.Y > 12f)
                {
                    var shade = Toon.Hash(seed + 5, row * 31 + col) > 0.5f ? Palette.StoneLight : Palette.StoneDark;
                    DrawRect(rect, shade.Lerp(Palette.Stone, 0.55f));
                    DrawRect(rect, Palette.Ink with { A = 0.35f }, false, 2.5f);
                }

                x += bw;
                col++;
            }
        }

        // Mossy top with drips.
        var moss = new List<Vector2> { new(-2f, -6f) };
        int drips = Math.Max(2, (int)(w / 60f));
        for (int i = 0; i <= drips; i++)
        {
            float x = w * i / drips;
            float d = 14f + 22f * Toon.Hash(seed + 9, i);
            moss.Add(new Vector2(x - 12f, 14f));
            moss.Add(new Vector2(x, d));
            moss.Add(new Vector2(x + 12f, 14f));
        }

        moss.Add(new Vector2(w + 2f, -6f));
        DrawColoredPolygon(moss.ToArray(), Palette.Moss);
        DrawPolyline(moss.Skip(1).Take(moss.Count - 2).ToArray(), Palette.MossDark, 3f, true);
        Toon.Closed(this, pts, Palette.Ink, 6f);
        // Grass tufts.
        for (int i = 0; i < w / 45f; i++)
        {
            float x = 12f + i * 45f + 14f * Toon.Hash(seed + 3, i);
            if (x > w - 10f) break;
            DrawLine(new Vector2(x, -4f), new Vector2(x - 6f, -16f), Palette.MossDark, 3f, true);
            DrawLine(new Vector2(x, -4f), new Vector2(x + 4f, -18f), Palette.MossDark, 3f, true);
        }
    }

    private void DrawWood(float w, float h)
    {
        // Legs down into the swamp.
        foreach (float lx in new[] { 18f, w - 18f })
        {
            Toon.Rect(this, new Rect2(lx - 9f, h - 2f, 18f, _legDepth), Palette.WoodDark, 4f);
        }

        if (_legDepth > 120f)
        {
            Toon.Stroke(this, new Vector2(22f, h + 20f), new Vector2(w - 22f, h + MathF.Min(_legDepth - 30f, 160f)), 8f, Palette.Wood, 3f);
        }

        int planks = Math.Max(1, (int)(w / 52f));
        float pw = w / planks;
        for (int i = 0; i < planks; i++)
        {
            float jitter = 3f * (Toon.Hash((int)_def.Rect.X, i) - 0.5f);
            Toon.Rect(this, new Rect2(i * pw, jitter, pw, h), i % 2 == 0 ? Palette.Wood : Palette.Wood.Darkened(0.08f), 4f);
            DrawCircle(new Vector2(i * pw + 8f, h / 2f), 2.5f, Palette.Ink);
            DrawCircle(new Vector2(i * pw + pw - 8f, h / 2f), 2.5f, Palette.Ink);
        }
    }
}
