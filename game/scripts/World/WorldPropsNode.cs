using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.World;
using EddyBoomOver.Game.Render;
using Godot;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;

namespace EddyBoomOver.Game.World;

/// <summary>
/// Hand-inked gnarled swamp trees generated via Core <see cref="FoliageCanopy"/>:
/// twisting tapered branches, twigs, serrated leaf tuft sprays, wispy Spanish moss,
/// and a dramatic swamp tree rooted directly in the toxic pit on the right of the bridge (spec 010).
/// </summary>
public partial class WorldPropsNode : Node2D, IBakedArt
{
    private readonly record struct HeroTree(Vector2 Base, float Height, float Spread, int Facing, int Seed, bool SubmergedRoots);

    private readonly List<HeroTree> _trees = new();
    private readonly List<(Vector2 Base, int Seed)> _shrubs = new();
    private LevelTheme _theme = LevelTheme.Swamp;

    public static WorldPropsNode Create(LevelLayout layout)
    {
        var node = new WorldPropsNode { Name = "WorldProps", ZIndex = -3, _theme = layout.Theme };

        if (layout.Theme == LevelTheme.Hell)
        {
            float[] spireXs = [260f, 940f, 2260f, 2860f, 3980f, 4560f, 5240f, 6160f, 6500f, 8720f];
            for (int i = 0; i < spireXs.Length; i++)
            {
                var p = layout.Platforms.FirstOrDefault(pl => !pl.IsOneWay && pl.Rect.Width >= 250f && pl.Rect.ContainsX(spireXs[i]));
                if (p != default && p.Rect.Y < 1700f)
                    node._trees.Add(new HeroTree(new Vector2(spireXs[i], p.Rect.Y - 2f), 260f + 160f * Toon.Hash(i, 7), 110f, i % 2 == 0 ? 1 : -1, 300 + i * 19, false));
            }

            float[] crystalXs = [150f, 680f, 2400f, 2740f, 4120f, 5420f, 5900f, 6720f, 8600f, 9020f];
            for (int i = 0; i < crystalXs.Length; i++)
            {
                var p = layout.Platforms.FirstOrDefault(pl => !pl.IsOneWay && pl.Rect.Width >= 220f && pl.Rect.ContainsX(crystalXs[i]));
                if (p != default && p.Rect.Y < 1700f)
                    node._shrubs.Add((new Vector2(crystalXs[i], p.Rect.Y - 2f), 500 + i * 13));
            }

            return node;
        }

        // Hero leaning swamp trees anchored behind the solid stone platforms.
        node.PlaceTreeIfSupported(layout, 185f, 1500f, 470f, 250f, 1, 11);
        node.PlaceTreeIfSupported(layout, 35f, 1500f, 300f, 155f, -1, 19);
        node.PlaceTreeIfSupported(layout, 2680f, 1500f, 410f, 215f, 1, 29);
        node.PlaceTreeIfSupported(layout, 4180f, 1100f, 430f, 230f, -1, 41);
        node.PlaceTreeIfSupported(layout, 5050f, 1550f, 450f, 240f, 1, 53);
        node.PlaceTreeIfSupported(layout, 6480f, 1550f, 420f, 220f, -1, 67);

        // Giant gnarled swamp tree rising from the acid pit to the right of the bridge (like the target!).
        node._trees.Add(new HeroTree(new Vector2(2360f, 1795f), 680f, 340f, -1, 97, SubmergedRoots: true));

        // Smaller mossy shrubs/ferns tucked behind the 2.5D path edge.
        float[] shrubXs = [150f, 540f, 1020f, 2560f, 2860f, 4050f, 4490f, 4870f, 5650f, 6220f, 6920f];
        for (int i = 0; i < shrubXs.Length; i++)
        {
            var p = layout.Platforms.FirstOrDefault(pl => !pl.IsOneWay && pl.Rect.Width >= 250f && pl.Rect.ContainsX(shrubXs[i]));
            if (p != default && p.Rect.Y < 1700f)
                node._shrubs.Add((new Vector2(shrubXs[i], p.Rect.Y - 4f), 200 + i * 17));
        }

        return node;
    }

    public override void _Ready() => Material = ProceduralMaterials.Foliage();

    /// <summary>PF-13: each hero tree (canopy, moss, sprawling or submerged roots) and shrub, with a wide margin.</summary>
    public void CollectArtRects(List<Aabb> into)
    {
        foreach (var t in _trees)
        {
            float half = t.Spread * 1.8f + 260f;
            float top = t.Height * 1.5f + 220f;
            into.Add(new Aabb(t.Base.X - half, t.Base.Y - top, half * 2f, top + (t.SubmergedRoots ? 320f : 200f)));
        }

        foreach (var (b, _) in _shrubs) into.Add(new Aabb(b.X - 140f, b.Y - 180f, 280f, 240f));
    }

    private void PlaceTreeIfSupported(LevelLayout layout, float x, float expectedY, float height, float spread, int facing, int seed)
    {
        var p = layout.Platforms.FirstOrDefault(pl => !pl.IsOneWay && pl.Rect.Width >= 250f && pl.Rect.ContainsX(x) && MathF.Abs(pl.Rect.Y - expectedY) < 40f);
        if (p != default) _trees.Add(new HeroTree(new Vector2(x, p.Rect.Y - 2f), height, spread, facing, seed, SubmergedRoots: false));
    }

    public override void _Draw()
    {
        if (_theme == LevelTheme.Hell)
        {
            foreach (var sh in _shrubs) DrawLavaCrystal(sh.Base, sh.Seed);
            foreach (var t in _trees) DrawHellSpire(t);
            return;
        }

        foreach (var sh in _shrubs) DrawShrub(sh.Base, sh.Seed);
        foreach (var t in _trees) DrawHeroTree(t);
    }

    private void DrawHellSpire(HeroTree t)
    {
        float h = t.Height, w = 34f + Toon.Hash(t.Seed, 2) * 28f;
        float lean = t.Facing * (20f + 30f * Toon.Hash(t.Seed, 3));
        Vector2[] poly =
        [
            t.Base + new Vector2(-w, 4f),
            t.Base + new Vector2(-w * 0.62f + lean * 0.35f, -h * 0.56f),
            t.Base + new Vector2(lean, -h),
            t.Base + new Vector2(w * 0.58f + lean * 0.42f, -h * 0.5f),
            t.Base + new Vector2(w, 4f),
        ];
        this.SpanColoredPolygon(poly, Palette.HellRockDark);
        this.SpanColoredPolygon([t.Base + new Vector2(-w * 0.2f, 2f), t.Base + new Vector2(lean, -h), t.Base + new Vector2(w * 0.58f + lean * 0.42f, -h * 0.5f), t.Base + new Vector2(w * 0.72f, 2f)], Palette.HellRock);
        this.SpanPolyline([t.Base + new Vector2(-w * 0.1f, -h * 0.1f), t.Base + new Vector2(lean * 0.35f, -h * 0.45f), t.Base + new Vector2(lean * 0.7f, -h * 0.72f)], Palette.LavaSurface with { A = 0.78f }, 3.2f, true);
        Toon.Closed(this, poly, Palette.Ink, 2.4f);
    }

    private void DrawLavaCrystal(Vector2 root, int seed)
    {
        for (int i = -1; i <= 1; i++)
        {
            float h = 24f + 22f * Toon.Hash(seed + i, 1);
            float w = 8f + 5f * Toon.Hash(seed + i, 2);
            float tilt = i * 11f;
            Vector2[] shard = [root + new Vector2(i * 10f - w * 0.5f, 2f), root + new Vector2(tilt - w * 0.2f, -h * 0.68f), root + new Vector2(tilt, -h), root + new Vector2(tilt + w * 0.35f, -h * 0.62f), root + new Vector2(i * 10f + w * 0.5f, 2f)];
            this.SpanColoredPolygon(shard, i == 0 ? Palette.LavaSurface : Palette.LavaMid);
            Toon.Closed(this, shard, Palette.Ink with { A = 0.78f }, 1.8f);
        }
    }

    private void DrawShrub(Vector2 root, int seed)
    {
        float s = 0.72f + 0.42f * Toon.Hash(seed, 1);
        Toon.OrganicLeafSpray(this, root + new Vector2(0f, -10f * s), 32f * s, 16f * s, 0f,
            Palette.LeafMid, Palette.LeafDeep, Palette.Ink with { A = 0.6f }, seed);

        for (int i = -2; i <= 2; i++)
        {
            float ang = -Mathf.Pi / 2f + i * 0.44f + (Toon.Hash(seed + i, 2) - 0.5f) * 0.14f;
            float len = (24f + 16f * Toon.Hash(seed + i, 3)) * s;
            var tip = root + Vector2.FromAngle(ang) * len;
            var mid = root.Lerp(tip, 0.55f) + new Vector2(i * 4f * s, -6f * s);
            this.SpanPolyline([root, mid, tip], Palette.SpanishMossDark, 3.2f * s, true);
            this.SpanPolyline([root, mid, tip], Palette.SpanishMoss, 1.6f * s, true);
        }

        if (Toon.Hash(seed, 5) > 0.35f)
        {
            for (int i = 0; i < 3; i++)
            {
                var fp = root + new Vector2((Toon.Hash(seed + i, 6) - 0.5f) * 44f * s, -12f * s - Toon.Hash(seed + i, 7) * 14f * s);
                DrawCircle(fp, 3.8f, Palette.Ink with { A = 0.72f });
                DrawCircle(fp, 2.5f, Palette.Gold);
            }
        }
    }

    private void DrawHeroTree(HeroTree t)
    {
        var style = ProceduralMaterials.CurrentStyle;
        var plan = FoliageCanopy.Build(new System.Numerics.Vector2(t.Base.X, t.Base.Y), t.Height, t.Spread, t.Facing, t.Seed);

        // Buttress roots sprawling across the ground / plunging into the toxic water.
        float f = t.Facing;
        float spreadR = t.SubmergedRoots ? 175f : 96f;
        float baseW = MathF.Max(18f, t.Height * 0.062f);
        Vector2[] r1 = [t.Base + new Vector2(-f * 14f, -38f), t.Base + new Vector2(-f * spreadR * 0.5f, -14f), t.Base + new Vector2(-f * spreadR, t.SubmergedRoots ? 24f : 4f)];
        Vector2[] r2 = [t.Base + new Vector2(f * 14f, -36f), t.Base + new Vector2(f * spreadR * 0.52f, -10f), t.Base + new Vector2(f * spreadR * 0.92f, t.SubmergedRoots ? 26f : 5f)];
        Vector2[] r3 = [t.Base + new Vector2(-4f, -24f), t.Base + new Vector2(f * 32f, t.SubmergedRoots ? 20f : 4f)];

        // Precompute branch splines once so pass 1 (outlines) and pass 2 (fills) match perfectly.
        var spines = new Vector2[plan.Branches.Length][];
        for (int i = 0; i < plan.Branches.Length; i++)
        {
            var br = plan.Branches[i];
            var a = new Vector2(br.A.X, br.A.Y);
            var b = new Vector2(br.B.X, br.B.Y);
            var mid = a.Lerp(b, 0.5f) + new Vector2((Toon.Hash(t.Seed + br.Depth * 7 + (int)a.X, 1) - 0.5f) * 14f, -4f);
            spines[i] = [a, mid, b];
        }

        // Pass 1: ALL outer ink outlines first (zero black seam caps crossing the trunk!).
        var treeInk = Palette.Ink with { A = 0.88f };
        Toon.TaperedOutline(this, r1, baseW, 4f, style.PropOutline, treeInk);
        Toon.TaperedOutline(this, r2, baseW * 0.95f, 4f, style.PropOutline, treeInk);
        Toon.TaperedOutline(this, r3, baseW * 0.65f, 3f, style.PropOutline * 0.85f, treeInk);
        for (int i = 0; i < plan.Branches.Length; i++)
        {
            var br = plan.Branches[i];
            float outlineW = br.Depth == 0 ? style.PropOutline : style.PropOutline * 0.72f;
            Toon.TaperedOutline(this, spines[i], br.WidthA, br.WidthB, outlineW, treeInk);
        }

        // Pass 2: Seamless bark fills + directional shadow/highlight.
        Toon.TaperedFill(this, r1, baseW, 4f, Palette.TreeNearBark, Palette.TreeNearBarkLight with { A = 0.45f }, Palette.TreeNearBarkDark);
        Toon.TaperedFill(this, r2, baseW * 0.95f, 4f, Palette.TreeNearBark, Palette.TreeNearBarkLight with { A = 0.42f }, Palette.TreeNearBarkDark);
        Toon.TaperedFill(this, r3, baseW * 0.65f, 3f, Palette.TreeNearBark, null, Palette.TreeNearBarkDark);
        for (int i = 0; i < plan.Branches.Length; i++)
        {
            var br = plan.Branches[i];
            Toon.TaperedFill(this, spines[i], br.WidthA, br.WidthB, Palette.TreeNearBark,
                Palette.TreeNearBarkLight with { A = 0.50f }, Palette.TreeNearBarkDark);
        }

        // Subtle organic vertical bark ridges along the main trunk.
        if (style.HatchingEnabled)
        {
            for (int i = 0; i < plan.Branches.Length; i++)
            {
                var br = plan.Branches[i];
                if (br.Depth != 0) continue;
                var a = spines[i][0];
                var b = spines[i][2];
                Toon.HatchLines(this, new Vector2(MathF.Min(a.X, b.X) - br.WidthA * 0.24f, MathF.Min(a.Y, b.Y) + 8f),
                    new Vector2(br.WidthA * 0.48f, MathF.Abs(b.Y - a.Y) - 16f), 2, 1.50f, Palette.TreeNearBarkDark with { A = 0.45f }, 1.4f);
            }
        }

        // Muted organic olive vine wrapping gently around hero trunk.
        if (plan.Branches.Length >= 3)
        {
            var p0 = new Vector2(plan.Branches[0].A.X - 18f, plan.Branches[0].A.Y - 12f);
            var p1 = new Vector2(plan.Branches[1].A.X + 12f, plan.Branches[1].A.Y - 6f);
            var p2 = new Vector2(plan.Branches[2].A.X - 10f, plan.Branches[2].A.Y - 4f);
            var p3 = new Vector2(plan.Branches[2].B.X + 6f, plan.Branches[2].B.Y);
            this.SpanPolyline([p0, p1, p2, p3], Palette.TreeNearBarkDark with { A = 0.52f }, 3.8f, true);
            this.SpanPolyline([p0, p1, p2, p3], Palette.MossDeep with { A = 0.55f }, 2.0f, true);
        }

        // Lush layered watercolor canopy (dark under, soft midtones, sunlit crowns, delicate rim ink).
        var sortedLeaves = plan.Leaves.OrderBy(l => l.Shade).ToArray();
        for (int i = 0; i < sortedLeaves.Length; i++)
        {
            var l = sortedLeaves[i];
            var fill = l.Shade < 0.38f ? Palette.LeafDeep.Lerp(Palette.LeafMid, l.Shade / 0.38f)
                : l.Shade < 0.72f ? Palette.LeafMid
                : Palette.LeafMid.Lerp(Palette.LeafSun, (l.Shade - 0.72f) / 0.28f);
            var shade = fill.Darkened(0.22f);
            Color? ink = l.Shade < 0.28f ? Palette.Ink with { A = 0.28f } : null;
            Toon.OrganicLeafSpray(this, new Vector2(l.Pos.X, l.Pos.Y), l.Rx * 1.15f, l.Ry * 1.12f, l.Rotation, fill, shade, ink, t.Seed + i * 13);
        }

        // Wispy hanging Spanish moss curtains from the branch anchors.
        for (int i = 0; i < plan.MossAnchors.Length; i++)
        {
            var m = new Vector2(plan.MossAnchors[i].X, plan.MossAnchors[i].Y);
            float mLen = 48f + 68f * Toon.Hash(t.Seed + i, 21);
            float mW = 8f + 6f * Toon.Hash(t.Seed + i, 22);
            DrawMossWisp(m, mLen, mW, t.Seed + i * 17);
        }

        // Tiny yellow swamp blossoms near dry-land roots.
        if (!t.SubmergedRoots)
        {
            for (int i = 0; i < 4; i++)
            {
                float fx = t.Base.X + (Toon.Hash(t.Seed + i, 31) - 0.5f) * 140f;
                float fy = t.Base.Y - 4f - Toon.Hash(t.Seed + i, 32) * 16f;
                DrawCircle(new Vector2(fx, fy), 3.8f, Palette.Ink with { A = 0.65f });
                DrawCircle(new Vector2(fx, fy), 2.5f, Palette.Gold);
            }
        }
    }

    private void DrawMossWisp(Vector2 top, float len, float w, int seed)
    {
        for (int s = 0; s < 2; s++)
        {
            float ox = (s - 0.5f) * w * 0.7f;
            float slen = len * (0.65f + 0.35f * Toon.Hash(seed + s, 1));
            float sway = (Toon.Hash(seed + s, 2) - 0.5f) * 14f;
            var root = top + new Vector2(ox, 0f);
            float hw = w * 0.28f;
            Vector2[] pts =
            [
                root + new Vector2(-hw, 0f),
                root + new Vector2(hw, 0f),
                root + new Vector2(hw * 0.75f + sway * 0.4f, slen * 0.45f),
                root + new Vector2(sway, slen),
                root + new Vector2(-hw * 0.75f + sway * 0.35f, slen * 0.42f),
            ];
            this.SpanColoredPolygon(pts, Palette.SpanishMossDark with { A = 0.85f });
            DrawLine(root, root + new Vector2(sway * 0.85f, slen * 0.85f), Palette.SpanishMoss with { A = 0.8f }, 2f, true);
        }
    }
}
