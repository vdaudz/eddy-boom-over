using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Sagging rope bridge: one-way concave collision following the curve.</summary>
public partial class RopeBridgeNode : StaticBody2D
{
    private const int Segments = 28;
    private RopeBridgeDef _def;

    public static RopeBridgeNode Create(RopeBridgeDef def)
    {
        var node = new RopeBridgeNode { _def = def, Name = "RopeBridge", ZIndex = 1 };
        node.CollisionLayer = PhysicsLayers.Bit(PhysicsLayers.OneWay);
        node.CollisionMask = 0;
        var segs = new Vector2[Segments * 2];
        for (int i = 0; i < Segments; i++)
        {
            segs[i * 2] = node.Surface(i / (float)Segments);
            segs[i * 2 + 1] = node.Surface((i + 1) / (float)Segments);
        }

        node.AddChild(new CollisionShape2D
        {
            Shape = new ConcavePolygonShape2D { Segments = segs },
            OneWayCollision = true,
            OneWayCollisionMargin = 12f,
        });
        return node;
    }

    private Vector2 Surface(float t)
    {
        float x = Mathf.Lerp(_def.StartX, _def.EndX, t);
        return new Vector2(x, _def.SurfaceY(x));
    }

    public override void _Draw()
    {
        // Back hand-rope.
        var rail = new Vector2[Segments + 1];
        for (int i = 0; i <= Segments; i++) rail[i] = Surface(i / (float)Segments) + new Vector2(0f, -70f + 25f * MathF.Sin(MathF.PI * i / Segments));
        Toon.Polyline(this, rail, 5f, Palette.Rope, 3f);

        // Planks.
        int planks = (int)((_def.EndX - _def.StartX) / 34f);
        for (int i = 0; i < planks; i++)
        {
            float t0 = (i + 0.1f) / planks, t1 = (i + 0.9f) / planks;
            var a = Surface(t0);
            var b = Surface(t1);
            var n = (b - a).Normalized().Orthogonal() * -1f;
            if (n.Y < 0) n = -n;
            var shade = Toon.Hash(i, 3) > 0.5f ? Palette.Wood : Palette.WoodDark;
            Toon.Poly(this, [a - n * 2f, b - n * 2f, b + n * 16f, a + n * 16f], shade, 3.5f);
            // Vertical rope ties.
            if (i % 3 == 0) DrawLine(a + new Vector2(0f, -2f), rail[(int)Math.Round(t0 * Segments)], Palette.Rope, 3f, true);
        }

        // Deck ropes.
        var deck = new Vector2[Segments + 1];
        for (int i = 0; i <= Segments; i++) deck[i] = Surface(i / (float)Segments) + new Vector2(0f, 2f);
        Toon.Polyline(this, deck, 4f, Palette.Rope, 2.5f);

        // Posts.
        foreach (float x in new[] { _def.StartX, _def.EndX })
        {
            Toon.Rect(this, new Rect2(x - 10f, _def.Y - 95f, 20f, 100f), Palette.WoodDark, 4f);
            Toon.Circle(this, new Vector2(x, _def.Y - 95f), 9f, Palette.Wood, 3f);
        }
    }
}
