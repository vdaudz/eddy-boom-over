using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.World;
using EddyBoomOver.Game.Render;
using Godot;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;

namespace EddyBoomOver.Game.World;

/// <summary>
/// Painterly 2.5D mossy stone cliff block (solid) or shaded wooden scaffold plank (one-way).
/// Collision stays strictly flush at Y = 0 while the sandy walkway extends behind/in front for depth (spec 010).
/// </summary>
public partial class PlatformNode : StaticBody2D, IBakedArt
{
    private PlatformDef _def;
    public static readonly Color SandLight = new("f3d899");
    public static readonly Color SandMid = new("dfb96f");
    public static readonly Color SandDeep = new("a9743f");

    private float _legDepth;
    private LevelTheme _theme = LevelTheme.Swamp;
    private PainterlyStyle _style = PainterlyStyle.High;

    public static PlatformNode Create(PlatformDef def, float legDepth, LevelTheme theme = LevelTheme.Swamp)
    {
        var node = new PlatformNode { _def = def, _legDepth = legDepth, _theme = theme, Name = $"{def.Kind}_{(int)def.Rect.X}_{(int)def.Rect.Y}" };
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

    /// <summary>PF-13: block, walkway caps, moss drips, hanging roots and scaffold legs, with a wide margin.</summary>
    public void CollectArtRects(List<Aabb> into) =>
        into.Add(new Aabb(Position.X - 160f, Position.Y - 200f, _def.Rect.Width + 320f, _def.Rect.Height + _legDepth + 420f));

    public override void _Ready()
    {
        _style = ProceduralMaterials.CurrentStyle;
        Material = _def.IsOneWay ? ProceduralMaterials.Wood() : ProceduralMaterials.Stone();
    }

    public override void _Draw()
    {
        var w = _def.Rect.Width;
        var h = _def.Rect.Height;
        if (_def.IsOneWay) DrawWood(w, h);
        else if (_theme == LevelTheme.Beach) DrawSand(w, h);
        else DrawStone(w, h);
    }

    /// <summary>Spec 018: strata of sand for the ground, sandstone blocks for low walls (dune, pyramid), sand cap on top.</summary>
    private void DrawSand(float w, float h)
    {
        int seed = (int)_def.Rect.X * 7 + (int)_def.Rect.Y * 13;
        if (h <= 200f)
        {
            DrawRect(new Rect2(0f, 0f, w, h), SandDeep.Darkened(0.35f));
            var plan = StoneWallLayout.Build(w, h, seed);
            for (int i = 0; i < plan.Blocks.Length; i++)
            {
                var b = plan.Blocks[i];
                Toon.BeveledStone(this, new Rect2(b.X, b.Y, b.Width, b.Height), SandMid.Lerp(SandDeep, 0.15f + 0.35f * b.Tone), _style.MasonryOutline, seed + i * 31);
            }
        }
        else
        {
            Toon.GradientRect(this, new Rect2(0f, 0f, w, h), SandMid, SandDeep.Darkened(0.25f));
            for (int band = 0; band < h / 95f; band++)
            {
                float y0 = 62f + band * 95f + 20f * Toon.Hash(seed, band);
                var line = new Vector2[(int)(w / 40f) + 2];
                for (int i = 0; i < line.Length; i++)
                    line[i] = new Vector2(MathF.Min(w, i * 40f), MathF.Min(h - 3f, y0 + 11f * MathF.Sin(i * 0.33f + band * 1.9f) + 5f * MathF.Sin(i * 0.81f + band)));
                this.SpanPolyline(line, SandDeep.Darkened(0.2f) with { A = 0.42f }, 3.2f, true);
            }

            // Buried shells, bones and pebbles.
            for (int i = 0; i < w * h / 42000f; i++)
            {
                var p = new Vector2(24f + Toon.Hash(seed + i, 3) * (w - 48f), 70f + Toon.Hash(seed + i, 4) * MathF.Max(1f, h - 100f));
                float r = 6f + 8f * Toon.Hash(seed + i, 5);
                if (i % 5 == 0)
                {
                    Toon.Stroke(this, p, p + new Vector2(26f, -8f), 6f, Palette.Horn, 2f);
                    Toon.Circle(this, p, 6f, Palette.Horn, 1.8f);
                    Toon.Circle(this, p + new Vector2(28f, -9f), 6f, Palette.Horn, 1.8f);
                }
                else Toon.Ellipse(this, p, new Vector2(r, r * 0.7f), i % 2 == 0 ? SandDeep : SandDeep.Lightened(0.25f), 1.8f);
            }
        }

        Toon.Closed(this, [Vector2.Zero, new(w, 0f), new(w, h), new(0f, h)], Palette.Ink with { A = 0.9f }, 3.2f);

        // Bright cap: walkway behind the feet, wavy overhang in front.
        float back = h >= 80f ? _style.WalkwayBackDepth : 4f;
        Toon.GradientRect(this, new Rect2(-3f, -back, w + 6f, back + 1f), SandLight.Lightened(0.25f), SandLight);
        int n = Math.Max(4, (int)(w / 24f));
        var cap = new Vector2[n + 3];
        for (int i = 0; i <= n; i++)
            cap[i] = new Vector2(-3f + (w + 6f) * i / n, 17f + 6f * MathF.Sin(i * 0.9f + seed) + 5f * Toon.Hash(seed, i));
        cap[n + 1] = new Vector2(w + 3f, -1f);
        cap[n + 2] = new Vector2(-3f, -1f);
        this.SpanColoredPolygon(cap, SandLight);
        this.SpanPolyline(cap.AsSpan(0, n + 1), Palette.Ink with { A = 0.75f }, 2.4f, true);
        DrawLine(new Vector2(-3f, -back), new Vector2(w + 3f, -back), Palette.Ink with { A = 0.6f }, 2f, true);
        for (int i = 0; i < w / 70f; i++)
        {
            float x = 14f + Toon.Hash(seed + i, 8) * (w - 40f);
            DrawLine(new Vector2(x, -back * 0.5f + 7f * Toon.Hash(seed + i, 9)), new Vector2(x + 16f, -back * 0.5f + 7f * Toon.Hash(seed + i, 9)), SandMid, 2f, true);
        }
    }

    private void DrawStone(float w, float h)
    {
        bool hell = _theme == LevelTheme.Hell;
        int seed = (int)_def.Rect.X * 7 + (int)_def.Rect.Y * 13;
        var plan = StoneWallLayout.Build(w, h, seed);
        float backD = h >= 80f ? _style.WalkwayBackDepth : 4f;
        float frontD = MathF.Min(_style.WalkwayFrontDepth, h);

        var outline = new List<Vector2>();
        int hSteps = Math.Max(2, (int)(w / 90f));
        for (int i = 0; i <= hSteps; i++) outline.Add(new Vector2(w * i / hSteps, 0f));

        int vSteps = plan.RightNotches.Length - 1;
        for (int i = 1; i <= vSteps; i++)
            outline.Add(new Vector2(w + plan.RightNotches[i] * 1.15f, h * i / vSteps));
        for (int i = hSteps - 1; i >= 0; i--) outline.Add(new Vector2(w * i / hSteps, h));
        for (int i = vSteps - 1; i >= 1; i--)
            outline.Add(new Vector2(-plan.LeftNotches[i] * 1.15f, h * i / vSteps));

        var pts = outline.ToArray();
        var mortar = hell ? new Color("1f0d10") : Palette.Mortar;
        this.SpanColoredPolygon(pts, mortar);
        Toon.GradientRect(this, new Rect2(4f, 4f, MathF.Max(2f, w - 8f), MathF.Max(2f, h - 8f)),
            hell ? new Color("3d1414") : Palette.Mortar.Lightened(0.08f), Palette.Ink);

        var inkMasonry = Palette.Ink with { A = 0.68f };
        var hatchCol = Palette.InkSoft with { A = 0.32f };
        for (int i = 0; i < plan.Blocks.Length; i++)
        {
            var blk = plan.Blocks[i];
            float depthT = Mathf.Clamp((blk.Y - StoneWallLayout.TopCap) / MathF.Max(220f, MathF.Min(h, 640f)), 0f, 1f);
            Color baseCol;
            if (hell)
            {
                baseCol = blk.Tone < 0.36f ? Palette.HellRockLight
                    : blk.Tone < 0.72f ? Palette.HellRock
                    : Palette.HellRockDark.Lightened(0.12f);
                baseCol = baseCol.Lerp(Palette.HellRockDark, depthT * 0.56f);
                if (blk.MossTint > 0.74f) baseCol = baseCol.Lerp(Palette.LavaMid, 0.22f);
            }
            else
            {
                baseCol = blk.Tone < 0.36f ? Palette.StoneWarm.Lightened(0.05f)
                    : blk.Tone < 0.68f ? Palette.StoneWarm
                    : blk.Tone < 0.88f ? Palette.StoneCool
                    : Palette.Stone;
                baseCol = baseCol.Lerp(Palette.StoneDeep, depthT * 0.50f);
                if (blk.MossTint > 0.72f) baseCol = baseCol.Lerp(Palette.MossDeep, 0.16f);
            }

            if (blk.Y < StoneWallLayout.TopCap + 26f) baseCol = baseCol.Darkened(0.16f);

            var rect = new Rect2(blk.X, blk.Y, blk.Width, blk.Height);
            Toon.BeveledStone(this, rect, baseCol, _style.MasonryOutline, seed + i * 31);

            if (_style.HatchingEnabled && Toon.Hash(seed + i, 83) > 0.64f && blk.Width >= 32f && blk.Height >= 26f)
            {
                int lines = blk.Width > 72f ? 5 : 3;
                Toon.HatchLines(this, new Vector2(blk.X + 4f, blk.Y + blk.Height * 0.42f),
                    new Vector2(blk.Width - 8f, blk.Height * 0.52f), lines, 2.22f, hatchCol, 1.15f);
            }

            if (blk.HasCrack)
            {
                float cx = blk.X + blk.Width * (0.28f + 0.44f * Toon.Hash(seed + i, 5));
                float cy = blk.Y + 3f;
                var cMid = new Vector2(cx + (Toon.Hash(seed + i, 6) - 0.5f) * 14f, blk.Y + blk.Height * 0.52f);
                var cEnd = new Vector2(cMid.X + (Toon.Hash(seed + i, 7) - 0.5f) * 12f, blk.Y + blk.Height - 5f);
                this.SpanPolyline([new(cx, cy), cMid, cEnd], hell ? Palette.LavaSurface with { A = 0.78f } : inkMasonry, hell ? 2.1f : 1.5f, true);
            }
        }

        Toon.Closed(this, pts, Palette.Ink with { A = 0.88f }, _style.PropOutline + 0.6f);

        if (w >= 80f)
        {
            Vector2[] backTrim = [new(-2f, -backD - 2f), new(w + 2f, -backD - 2f), new(w + 2f, -backD + 4f), new(-2f, -backD + 4f)];
            this.SpanColoredPolygon(backTrim, hell ? Palette.LavaDeep with { A = 0.82f } : Palette.MossDeep with { A = 0.72f });

            Toon.GradientRect(this, new Rect2(-1f, -backD, w + 2f, backD + 2f),
                hell ? Palette.HellWalkwayTop : Palette.WalkwayTop,
                hell ? Palette.HellWalkwayMid : Palette.WalkwayMid);
            Toon.GradientRect(this, new Rect2(-1f, 0f, w + 2f, frontD),
                hell ? Palette.HellWalkwayMid : Palette.WalkwayMid,
                hell ? Palette.HellWalkwayShadow : Palette.WalkwayShadow);

            if (h > frontD + 8f)
                Toon.GradientRect(this, new Rect2(0f, frontD, w, 10f), Palette.Ink with { A = 0.30f }, Palette.Ink with { A = 0f });

            for (float gx = 18f; gx < w - 16f; gx += 42f + 26f * Toon.Hash(seed + (int)gx, 11))
            {
                float gh = 6f + 7f * Toon.Hash(seed + (int)gx, 12);
                if (hell)
                {
                    DrawLine(new Vector2(gx, -backD + 1f), new Vector2(gx - 2f, -backD - gh * 0.85f), Palette.LavaMid, 2f, true);
                    DrawLine(new Vector2(gx + 3f, -backD + 1f), new Vector2(gx + 4f, -backD - gh * 0.55f), Palette.EmberGlow, 1.5f, true);
                }
                else
                {
                    DrawLine(new Vector2(gx, -backD + 1f), new Vector2(gx - 3f, -backD - gh), Palette.MossDeep with { A = 0.82f }, 2f, true);
                    DrawLine(new Vector2(gx + 3f, -backD + 1f), new Vector2(gx + 5f, -backD - gh * 0.78f), Palette.MossLush with { A = 0.85f }, 1.6f, true);
                }
            }

            float jx = 64f + 36f * Toon.Hash(seed, 41);
            while (jx < w - 30f)
            {
                DrawLine(new Vector2(jx + 6f, -backD + 2f), new Vector2(jx - 6f, frontD - 1f),
                    (hell ? Palette.HellWalkwayShadow : Palette.WalkwayShadow) with { A = 0.45f }, 1.5f, true);
                jx += 86f + 70f * Toon.Hash(seed + (int)jx, 42);
            }

            for (int p = 0; p < (int)(w / 95f); p++)
            {
                float px = 22f + Toon.Hash(seed + p, 48) * (w - 44f);
                float py = -backD + 4f + Toon.Hash(seed + p, 49) * (backD + frontD - 8f);
                this.SpanColoredPolygon(Toon.EllipsePoints(new(px, py), new Vector2(3.5f + 2.5f * Toon.Hash(seed + p, 50), 1.8f), 8),
                    (hell ? Palette.HellWalkwayShadow : Palette.WalkwayShadow) with { A = 0.55f });
            }

            DrawLine(new Vector2(0f, -backD), new Vector2(w, -backD), Palette.Ink with { A = 0.48f }, 1.6f, true);
            DrawLine(new Vector2(0f, frontD), new Vector2(w, frontD), hell ? Palette.LavaSurface with { A = 0.65f } : Palette.Ink with { A = 0.78f }, 2.1f, true);
        }

        if (hell)
        {
            foreach (var r in plan.Roots)
            {
                float sh = 24f + r.Length * 0.45f;
                Vector2[] st = [new(r.X - 10f, frontD - 1f), new(r.X + 10f, frontD - 1f), new(r.X, frontD + sh)];
                this.SpanColoredPolygon(st, Palette.HellRockDark);
                Toon.Closed(this, st, Palette.Ink, 1.8f);
            }
        }
        else
        {
            foreach (var r in plan.Roots) DrawHangingRoot(new Vector2(r.X, frontD - 2f), r.Length, r.Seed);
            if (h >= 240f && w >= 400f)
            {
                DrawSideRoot(new Vector2(w - 2f, 150f + 70f * Toon.Hash(seed, 91)), 1, seed + 501);
                DrawSideRoot(new Vector2(w - 4f, 220f + 90f * Toon.Hash(seed, 93)), 1, seed + 521);
                if (w >= 600f)
                    DrawSideRoot(new Vector2(2f, 180f + 80f * Toon.Hash(seed, 92)), -1, seed + 509);
            }

            for (int i = 0; i < plan.Moss.Length; i++)
            {
                var m = plan.Moss[i];
                DrawMossOverhang(m, frontD, seed + i * 19);

                int tufts = m.Width > 54f ? 3 : 2;
                for (int t = 0; t < tufts; t++)
                {
                    float tx = m.X + (t - (tufts - 1) * 0.5f) * (m.Width * 0.28f);
                    float hTuft = 8f + 9f * Toon.Hash(seed + i * 7 + t, 61);
                    float bend = (Toon.Hash(seed + i * 7 + t, 62) - 0.5f) * 8f;
                    DrawLine(new Vector2(tx, 1f), new Vector2(tx + bend, -hTuft), Palette.MossDeep, 2.2f, true);
                    DrawLine(new Vector2(tx, 1f), new Vector2(tx - bend * 0.5f, -hTuft * 0.8f), Palette.MossHighlight, 1.5f, true);
                }

                if (Toon.Hash(seed + i, 73) > 0.72f)
                {
                    var fp = new Vector2(m.X + (Toon.Hash(seed + i, 74) - 0.5f) * m.Width * 0.4f, -6f - 4f * Toon.Hash(seed + i, 75));
                    DrawCircle(fp, 3.2f, Palette.Ink with { A = 0.72f });
                    DrawCircle(fp, 2.1f, Palette.Gold);
                }
            }
        }
    }

    private void DrawMossOverhang(MossCushion m, float capH, int seed)
    {
        float hw = MathF.Min(m.Width * 0.56f, _def.Rect.Width * 0.45f);
        float topY = -4.5f - 3f * Toon.Hash(seed, 1);
        float edgeY = capH * 0.72f + m.Depth * 0.28f;
        float dripY = m.DripLength > 8f ? capH + m.DripLength * 0.85f : edgeY + 6f;
        float dripX = m.X + (Toon.Hash(seed, 2) - 0.5f) * hw * 0.45f;

        Vector2[] shape =
        [
            new(m.X - hw, 1f),
            new(m.X - hw * 0.82f, topY * 0.85f),
            new(m.X - hw * 0.36f, topY - 2f),
            new(m.X + hw * 0.28f, topY - 1.5f),
            new(m.X + hw * 0.80f, topY * 0.8f),
            new(m.X + hw, 1f),
            new(m.X + hw * 0.90f, edgeY * 0.78f),
            new(m.X + hw * 0.52f, edgeY + 4f),
            new(dripX + 9f, edgeY + 6f),
            new(dripX + 4f, (edgeY + dripY) * 0.58f),
            new(dripX, dripY),
            new(dripX - 5f, (edgeY + dripY) * 0.60f),
            new(dripX - 10f, edgeY + 5f),
            new(m.X - hw * 0.52f, edgeY + 3f),
            new(m.X - hw * 0.90f, edgeY * 0.76f),
        ];

        this.SpanColoredPolygon(shape.Select(p => p + new Vector2(0f, 3f)).ToArray(), Palette.Ink with { A = 0.20f });
        this.SpanColoredPolygon(shape, Palette.MossDeep);
        Vector2[] mid =
        [
            new(m.X - hw + 2.5f, 1.5f),
            new(m.X - hw * 0.76f, topY + 1.5f),
            new(m.X, topY - 0.5f),
            new(m.X + hw * 0.76f, topY + 1.5f),
            new(m.X + hw - 2.5f, 1.5f),
            new(m.X + hw * 0.74f, edgeY - 3f),
            new(dripX, MathF.Min(edgeY + 12f, dripY - 6f)),
            new(m.X - hw * 0.74f, edgeY - 3f),
        ];
        this.SpanColoredPolygon(mid, Palette.MossLush);
        this.SpanColoredPolygon(Toon.EllipsePoints(new Vector2(m.X - hw * 0.14f, topY + 3.5f), new Vector2(hw * 0.54f, 4.0f), 12),
            Palette.MossHighlight with { A = 0.78f });
        Toon.Closed(this, shape, Palette.Ink with { A = 0.58f }, 1.6f);
    }

    private void DrawHangingRoot(Vector2 origin, float length, int seed)
    {
        var p0 = origin;
        var p1 = origin + new Vector2((Toon.Hash(seed, 1) - 0.5f) * 24f, length * 0.34f);
        var p2 = p1 + new Vector2((Toon.Hash(seed, 2) - 0.5f) * 34f, length * 0.36f);
        var p3 = p2 + new Vector2((Toon.Hash(seed, 3) - 0.5f) * 24f, length * 0.3f);

        this.SpanColoredPolygon(Toon.EllipsePoints(p0 + new Vector2(0f, 3f), new Vector2(18f, 6f), 12), Palette.Ink with { A = 0.36f });
        Toon.TaperedStroke(this, [p0, p1, p2, p3], 14f, 3f, Palette.RootBark, Palette.RootBarkLight with { A = 0.6f }, Palette.TreeNearBarkDark, 1.9f);

        float dir1 = Toon.Hash(seed, 4) > 0.5f ? 1f : -1f;
        var f1a = p1 + new Vector2(dir1 * (22f + 16f * Toon.Hash(seed, 5)), 22f + 16f * Toon.Hash(seed, 6));
        Toon.TaperedStroke(this, [p1, p1.Lerp(f1a, 0.5f) + new Vector2(dir1 * 5f, -3f), f1a], 8.5f, 2f, Palette.RootBark, null, Palette.TreeNearBarkDark, 1.6f);

        var f2a = p2 + new Vector2(-dir1 * (18f + 14f * Toon.Hash(seed, 7)), 16f + 14f * Toon.Hash(seed, 8));
        Toon.TaperedStroke(this, [p2, f2a], 6.5f, 1.8f, Palette.RootBark, null, Palette.TreeNearBarkDark, 1.5f);
    }

    private void DrawSideRoot(Vector2 origin, int side, int seed)
    {
        var p1 = origin + new Vector2(side * (26f + 22f * Toon.Hash(seed, 1)), 22f);
        var p2 = p1 + new Vector2(side * (18f + 18f * Toon.Hash(seed, 2)), 48f + 26f * Toon.Hash(seed, 3));
        Toon.TaperedStroke(this, [origin, p1, p2], 12f, 3f, Palette.RootBark, Palette.RootBarkLight with { A = 0.55f }, Palette.TreeNearBarkDark, 1.8f);
    }

    private void DrawWood(float w, float h)
    {
        int seed = (int)_def.Rect.X * 11 + (int)_def.Rect.Y;
        float inkW = _style.PropOutline;

        foreach (float lx in new[] { 18f, w - 18f })
        {
            var leg = new Rect2(lx - 9f, h - 2f, 18f, _legDepth);
            DrawRect(leg, Palette.WoodDark);
            DrawRect(new Rect2(leg.Position.X + 2f, leg.Position.Y, 5f, leg.Size.Y), Palette.Wood with { A = 0.65f });
            DrawRect(new Rect2(leg.End.X - 5f, leg.Position.Y, 5f, leg.Size.Y), Palette.Ink with { A = 0.25f });
            for (float gy = 26f; gy < _legDepth - 20f; gy += 64f)
                DrawLine(new Vector2(lx - 4f, h + gy), new Vector2(lx - 2f, h + gy + 24f), Palette.Ink with { A = 0.24f }, 1.5f, true);

            if (_legDepth > 80f)
                DrawRect(new Rect2(leg.Position.X, leg.End.Y - 90f, leg.Size.X, 90f), Palette.MossDeep with { A = 0.5f });

            Toon.Closed(this, [leg.Position, new(leg.End.X, leg.Position.Y), leg.End, new(leg.Position.X, leg.End.Y)], Palette.Ink with { A = 0.85f }, inkW);
        }

        if (_legDepth > 120f)
        {
            float braceEnd = h + MathF.Min(_legDepth - 30f, 160f);
            Toon.Stroke(this, new Vector2(22f, h + 20f), new Vector2(w - 22f, braceEnd), 9f, Palette.Wood, inkW * 0.85f);
            DrawLine(new Vector2(22f, h + 18f), new Vector2(w - 22f, braceEnd - 2f), Palette.StonePath with { A = 0.22f }, 2f, true);
            DrawCircle(new Vector2(26f, h + 22f), 2.5f, Palette.Metal);
            DrawCircle(new Vector2(w - 26f, braceEnd - 2f), 2.5f, Palette.Metal);
        }

        int planks = Math.Max(1, (int)(w / 50f));
        float pw = w / planks;
        for (int i = 0; i < planks; i++)
        {
            float jitter = 2.4f * (Toon.Hash(seed, i) - 0.5f);
            var r = new Rect2(i * pw, jitter, pw, h);
            var fill = i % 2 == 0 ? Palette.Wood : Palette.Wood.Darkened(0.1f);
            DrawRect(r, fill);
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 5f), fill.Lightened(0.24f));
            DrawRect(new Rect2(r.Position.X, r.End.Y - 6f, r.Size.X, 6f), fill.Darkened(0.28f));

            float gy = r.Position.Y + r.Size.Y * (0.42f + 0.2f * Toon.Hash(seed + i, 5));
            DrawLine(new Vector2(r.Position.X + 7f, gy), new Vector2(r.End.X - 7f, gy + (Toon.Hash(seed + i, 6) - 0.5f) * 3f),
                Palette.WoodDark with { A = 0.52f }, 1.5f, true);

            Toon.Closed(this, [r.Position, new(r.End.X, r.Position.Y), r.End, new(r.Position.X, r.End.Y)], Palette.Ink with { A = 0.85f }, inkW);
            DrawCircle(new Vector2(r.Position.X + 8f, r.Position.Y + h * 0.5f), 2.3f, Palette.Ink);
            DrawCircle(new Vector2(r.Position.X + 7.4f, r.Position.Y + h * 0.5f - 0.6f), 1.0f, Palette.Metal);
            DrawCircle(new Vector2(r.End.X - 8f, r.Position.Y + h * 0.5f), 2.3f, Palette.Ink);
            DrawCircle(new Vector2(r.End.X - 8.6f, r.Position.Y + h * 0.5f - 0.6f), 1.0f, Palette.Metal);
        }
    }
}
