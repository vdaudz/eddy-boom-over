using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

public partial class ClimbableNode : Node2D
{
    private ClimbableDef _def;

    public static ClimbableNode Create(ClimbableDef def) =>
        new() { _def = def, Name = def.Kind.ToString(), ZIndex = 1, Position = new Vector2(def.Rect.X, def.Rect.Y) };

    public override void _Draw()
    {
        float w = _def.Rect.Width, h = _def.Rect.Height;
        if (_def.Kind == ClimbableKind.Ladder)
        {
            for (float y = 30f; y < h; y += 34f) Toon.Stroke(this, new Vector2(6f, y), new Vector2(w - 6f, y), 7f, Palette.Wood, 3f);
            Toon.Stroke(this, new Vector2(4f, 20f), new Vector2(4f, h), 9f, Palette.WoodDark, 3.5f);
            Toon.Stroke(this, new Vector2(w - 4f, 20f), new Vector2(w - 4f, h), 9f, Palette.WoodDark, 3.5f);
        }
        else
        {
            var pts = new List<Vector2>();
            for (float y = 40f; y <= h; y += 20f) pts.Add(new Vector2(w / 2f + 4f * MathF.Sin(y * 0.08f), y));
            Toon.Polyline(this, pts.ToArray(), 9f, Palette.Rope, 4f);
            for (float y = 80f; y < h; y += 90f) Toon.Circle(this, new Vector2(w / 2f + 4f * MathF.Sin(y * 0.08f), y), 8f, Palette.Rope, 3f);
            // Pulley / hook at the top.
            Toon.Rect(this, new Rect2(w / 2f - 22f, 26f, 44f, 14f), Palette.WoodDark, 4f);
        }
    }
}
