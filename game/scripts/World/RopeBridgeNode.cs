using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;

namespace EddyBoomOver.Game.World;

/// <summary>Sagging 3/4-perspective rope bridge with shaded wooden planks and fine ink (spec 010).</summary>
public partial class RopeBridgeNode : StaticBody2D, IBakedArt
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

    /// <summary>PF-13: ropes, rails and planks along the sagging span, with a wide margin.</summary>
    public void CollectArtRects(List<Aabb> into) =>
        into.Add(new Aabb(_def.StartX - 140f, _def.Y - 240f, _def.EndX - _def.StartX + 280f, MathF.Abs(_def.Sag) + 520f));

    public override void _Ready() => Material = ProceduralMaterials.Wood();

    private Vector2 Surface(float t)
    {
        float x = Mathf.Lerp(_def.StartX, _def.EndX, t);
        return new Vector2(x, _def.SurfaceY(x));
    }

    public override void _Draw()
    {
        float inkW = ProceduralMaterials.CurrentStyle.PropOutline;

        // Back hand-rope with fine braided highlight.
        var rail = new Vector2[Segments + 1];
        for (int i = 0; i <= Segments; i++)
            rail[i] = Surface(i / (float)Segments) + new Vector2(0f, -72f + 26f * MathF.Sin(MathF.PI * i / Segments));
        Toon.Polyline(this, rail, 5.5f, Palette.Rope.Darkened(0.18f), inkW * 0.85f);
        this.SpanPolyline(rail.Select(p => p + new Vector2(0f, -1.2f)).ToArray(), Palette.Rope.Lightened(0.24f), 1.8f, true);

        // Vertical rope ties with knots.
        int planks = (int)((_def.EndX - _def.StartX) / 34f);
        for (int i = 0; i < planks; i++)
        {
            if (i % 3 != 0) continue;
            float t0 = (i + 0.12f) / planks;
            var a = Surface(t0);
            var top = rail[(int)Math.Round(t0 * Segments)];
            DrawLine(a + new Vector2(0f, -3f), top, Palette.Ink with { A = 0.65f }, 4f, true);
            DrawLine(a + new Vector2(0f, -3f), top, Palette.Rope, 2.2f, true);
            Toon.Circle(this, top, 3.8f, Palette.Rope.Darkened(0.12f), 1.6f);
        }

        // 3/4 perspective wooden planks (lit top deck + shaded front edge thickness).
        for (int i = 0; i < planks; i++)
        {
            float t0 = (i + 0.08f) / planks, t1 = (i + 0.92f) / planks;
            float jy = (Toon.Hash(i, 7) - 0.5f) * 3f;
            var a = Surface(t0) + new Vector2(0f, jy);
            var b = Surface(t1) + new Vector2(0f, -jy * 0.6f);
            var n = (b - a).Normalized().Orthogonal() * -1f;
            if (n.Y < 0) n = -n;
            float deckDepth = 9f;
            float frontThick = 11f + 2.5f * Toon.Hash(i, 9);
            var baseWood = Toon.Hash(i, 3) > 0.5f ? Palette.Wood : Palette.Wood.Darkened(0.1f);

            // Top face (angled slightly in 3/4 depth behind Y=0).
            Vector2[] topFace = [a - n * deckDepth, b - n * deckDepth, b + n * 1f, a + n * 1f];
            this.SpanColoredPolygon(topFace, baseWood.Lightened(0.16f));
            DrawLine(a.Lerp(b, 0.2f) - n * 4f, a.Lerp(b, 0.8f) - n * 4f, baseWood, 1.4f, true);
            Toon.Closed(this, topFace, Palette.Ink with { A = 0.72f }, 1.6f);

            // Front face thickness (darker).
            Vector2[] frontFace = [a + n * 1f, b + n * 1f, b + n * (1f + frontThick), a + n * (1f + frontThick)];
            this.SpanColoredPolygon(frontFace, baseWood.Darkened(0.24f));
            DrawLine(a.Lerp(b, 0.22f) + n * 6f, a.Lerp(b, 0.74f) + n * 6f, Palette.Ink with { A = 0.35f }, 1.3f, true);
            Toon.Closed(this, frontFace, Palette.Ink with { A = 0.82f }, inkW * 0.9f);

            // Tiny iron nails.
            DrawCircle(a.Lerp(b, 0.2f) - n * 3f, 1.5f, Palette.Ink with { A = 0.75f });
            DrawCircle(a.Lerp(b, 0.8f) - n * 3f, 1.5f, Palette.Ink with { A = 0.75f });
        }

        // Front deck ropes.
        var deck = new Vector2[Segments + 1];
        for (int i = 0; i <= Segments; i++) deck[i] = Surface(i / (float)Segments) + new Vector2(0f, 3f);
        Toon.Polyline(this, deck, 4.2f, Palette.Rope, 1.8f);
        this.SpanPolyline(deck.Select(p => p + new Vector2(0f, -1f)).ToArray(), Palette.Rope.Lightened(0.2f), 1.4f, true);

        // Weathered wooden anchor posts with rope wraps & hanging moss wisps.
        for (int idx = 0; idx < 2; idx++)
        {
            float x = idx == 0 ? _def.StartX : _def.EndX;
            var post = new Rect2(x - 11f, _def.Y - 98f, 22f, 104f);
            DrawRect(post, Palette.WoodDark);
            DrawRect(new Rect2(post.Position.X + 2f, post.Position.Y, 6f, post.Size.Y), Palette.Wood);
            DrawRect(new Rect2(post.End.X - 6f, post.Position.Y, 6f, post.Size.Y), Palette.Ink with { A = 0.24f });
            Toon.Closed(this, [post.Position, new(post.End.X, post.Position.Y), post.End, new(post.Position.X, post.End.Y)], Palette.Ink with { A = 0.85f }, inkW);
            Toon.ShadedEllipse(this, new Vector2(x, _def.Y - 98f), new Vector2(11.5f, 7f), Palette.Wood, inkW * 0.9f, shade: 0.22f);

            for (int c = 0; c < 3; c++)
                Toon.Stroke(this, new Vector2(x - 12f, _def.Y - 76f + c * 6f), new Vector2(x + 12f, _def.Y - 74f + c * 6f), 4f, Palette.Rope, 1.5f);

            Toon.MossClump(this, new Vector2(x + (idx == 0 ? -8f : 8f), _def.Y - 2f), 26f, 11f,
                Palette.MossLush, Palette.MossDeep, Palette.MossHighlight, 1.6f);
            this.SpanColoredPolygon([new(x + (idx == 0 ? 4f : -12f), _def.Y + 6f), new(x + (idx == 0 ? 12f : -4f), _def.Y + 6f), new(x + (idx == 0 ? 9f : -8f), _def.Y + 34f)],
                Palette.SpanishMossDark with { A = 0.8f });
        }
    }
}
