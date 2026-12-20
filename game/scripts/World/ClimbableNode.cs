using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;

namespace EddyBoomOver.Game.World;

/// <summary>Ladder or climbing rope with fine BD ink, lashings, braided texture, and pulley (spec 010).</summary>
public partial class ClimbableNode : Node2D, IBakedArt
{
    private ClimbableDef _def;

    public static ClimbableNode Create(ClimbableDef def) =>
        new() { _def = def, Name = def.Kind.ToString(), ZIndex = 1, Position = new Vector2(def.Rect.X, def.Rect.Y) };

    /// <summary>PF-13: ladder or rope with its lashings and pulley, with a wide margin.</summary>
    public void CollectArtRects(List<Aabb> into) =>
        into.Add(new Aabb(Position.X - 140f, Position.Y - 160f, _def.Rect.Width + 280f, _def.Rect.Height + 320f));

    public override void _Ready() => Material = ProceduralMaterials.Wood();

    public override void _Draw()
    {
        float w = _def.Rect.Width, h = _def.Rect.Height;
        float inkW = ProceduralMaterials.CurrentStyle.PropOutline;
        if (_def.Kind == ClimbableKind.Ladder)
        {
            DrawLine(new Vector2(8f, 22f), new Vector2(8f, h), Palette.Ink with { A = 0.2f }, 12f, true);
            DrawLine(new Vector2(w, 22f), new Vector2(w, h), Palette.Ink with { A = 0.2f }, 12f, true);

            for (float y = 30f; y < h; y += 34f)
            {
                Toon.Stroke(this, new Vector2(6f, y), new Vector2(w - 6f, y), 7f, Palette.Wood, inkW * 0.9f);
                DrawLine(new Vector2(8f, y - 1.8f), new Vector2(w - 8f, y - 1.8f), Palette.Wood.Lightened(0.28f), 1.8f, true);
            }

            Toon.Stroke(this, new Vector2(4f, 20f), new Vector2(4f, h), 9.5f, Palette.WoodDark, inkW);
            DrawLine(new Vector2(2f, 22f), new Vector2(2f, h - 2f), Palette.Wood, 2.2f, true);
            Toon.Stroke(this, new Vector2(w - 4f, 20f), new Vector2(w - 4f, h), 9.5f, Palette.WoodDark, inkW);
            DrawLine(new Vector2(w - 6f, 22f), new Vector2(w - 6f, h - 2f), Palette.Wood, 2.2f, true);

            for (float y = 30f; y < h; y += 68f)
            {
                DrawLine(new Vector2(0f, y - 5f), new Vector2(9f, y + 5f), Palette.Rope, 2.2f, true);
                DrawLine(new Vector2(w - 9f, y - 5f), new Vector2(w, y + 5f), Palette.Rope, 2.2f, true);
            }
        }
        else
        {
            var pts = new List<Vector2>();
            for (float y = 40f; y <= h; y += 20f) pts.Add(new Vector2(w / 2f + 4f * MathF.Sin(y * 0.08f), y));
            Toon.Polyline(this, pts.ToArray(), 9.5f, Palette.Rope, inkW);

            for (int i = 0; i < pts.Count - 1; i++)
            {
                var p = pts[i];
                DrawLine(p + new Vector2(-4f, -3f), p + new Vector2(4f, 3f), Palette.Rope.Darkened(0.3f), 1.8f, true);
                DrawLine(p + new Vector2(-3f, 2f), p + new Vector2(2f, -3f), Palette.Rope.Lightened(0.24f), 1.4f, true);
            }

            for (float y = 80f; y < h; y += 90f)
                Toon.ShadedEllipse(this, new Vector2(w / 2f + 4f * MathF.Sin(y * 0.08f), y), new Vector2(8.5f, 6.5f), Palette.Rope, 1.8f, shade: 0.22f);

            var beam = new Rect2(w / 2f - 24f, 24f, 48f, 16f);
            Toon.Rect(this, beam, Palette.WoodDark, inkW);
            DrawRect(new Rect2(beam.Position.X + 2f, beam.Position.Y + 2f, beam.Size.X - 4f, 4f), Palette.Wood);
            Toon.Circle(this, new Vector2(w / 2f, 32f), 8f, Palette.Metal, 2f);
            DrawCircle(new Vector2(w / 2f, 32f), 2.8f, Palette.Ink);
            Toon.Glint(this, new Vector2(w / 2f - 4f, 27f), new Vector2(w / 2f - 1f, 26f), 1.6f);
        }
    }
}
