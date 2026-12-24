using EddyBoomOver.Core.World;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.UI;

/// <summary>
/// Static tabletop illustration for the flattened Super Mario-style world map (spec 012, Revision 2).
/// Drawn once into an offscreen <see cref="SubViewport"/> by <see cref="WorldMapNode"/> so the live screen
/// pays a single textured quad draw call for the whole background.
/// </summary>
public static class WorldMapArt
{
    private readonly record struct PlateauStyle(
        float CliffHeight,
        Color ShallowWater,
        Color Foam,
        Color CliffBase,
        Color CliffDark,
        Color CliffLight,
        Color TopFill,
        Color TopInner,
        Color LipColor,
        bool HasWaterHalo,
        bool DrawMagmaVeins = false);

    private static readonly Color OceanTop = new("257ec0");
    private static readonly Color OceanMid = new("2fa2d4");
    private static readonly Color OceanBottom = new("1a5a8c");
    private static readonly Color RoadCream = new("f1e2bd");
    private static readonly Color RoadShade = new("cbb88d");

    public static void DrawStaticMap(CanvasItem c, Vector2 size)
    {
        var nSize = new NVec(size.X, size.Y);

        DrawOceanBase(c, size);
        DrawDistantIslets(c, size);
        DrawCompassRose(c, size);

        // Pre-sample island contours once.
        var swampPts = ToGodot(WorldMapLayout.SampleIsland(MapIslandId.Swamp, nSize, 56));
        var swampUpPts = ToGodot(WorldMapLayout.SampleIsland(MapIslandId.SwampUpper, nSize, 40));
        var beachPts = ToGodot(WorldMapLayout.SampleIsland(MapIslandId.Beach, nSize, 48));
        var volcanoPts = ToGodot(WorldMapLayout.SampleIsland(MapIslandId.Volcano, nSize, 52));
        var calderaPts = ToGodot(WorldMapLayout.SampleIsland(MapIslandId.VolcanoCaldera, nSize, 44));
        var mysteryPts = ToGodot(WorldMapLayout.SampleIsland(MapIslandId.Mystery, nSize, 44));

        // 1. Water halos & coast foam (underneath all cliffs and bridges).
        DrawWaterHalo(c, beachPts, 74f, 44f, new Vector2(0f, 18f), new Color("4cd4e0") with { A = 0.58f }, new Color("d9fffb") with { A = 0.85f });
        DrawWaterHalo(c, swampPts, 52f, 34f, new Vector2(0f, 38f), new Color("2f9ea8") with { A = 0.42f }, new Color("d6f4f0") with { A = 0.72f });
        DrawWaterHalo(c, volcanoPts, 58f, 38f, new Vector2(0f, 42f), new Color("275b78") with { A = 0.46f }, new Color("b8dde4") with { A = 0.52f });
        DrawWaterHalo(c, mysteryPts, 50f, 34f, new Vector2(0f, 44f), new Color("2d618a") with { A = 0.40f }, new Color("c2dce8") with { A = 0.50f });

        // Warm reflected magma sheen on the water off the south-east coast of the volcano.
        Toon.Glow(c, new Vector2(size.X * 0.65f, size.Y * 0.77f), 190f, new Color("ff6e24") with { A = 0.16f });

        // 2. Back-to-front main plateaus (Beach -> Mystery -> Swamp -> Volcano).
        DrawBeachIsland(c, size, beachPts);
        DrawMysteryIsland(c, size, mysteryPts);
        DrawSwampIsland(c, size, swampPts, swampUpPts);
        DrawVolcanoIsland(c, size, volcanoPts, calderaPts);

        // 3. Static land roads and sea bridges linking the 4 worlds.
        DrawStaticRoutes(c, size, swampPts, beachPts, volcanoPts, mysteryPts);

        // 4. Region banners cleanly placed beneath each island's southern cliff edge.
        DrawRegionPlaque(c, new Vector2(size.X * 0.175f, size.Y * 0.818f), "1 · MARAIS DE LA LITIÈRE", new Color("dff7c6"), 320f);
        DrawRegionPlaque(c, new Vector2(size.X * 0.405f, size.Y * 0.482f), "ESCALE · PLAGE", new Color("e8fffb"), 215f);
        DrawRegionPlaque(c, new Vector2(size.X * 0.595f, size.Y * 0.835f), "2 · L'ENFER DU VOLCAN", new Color("ffe4a8"), 305f);
        DrawRegionPlaque(c, new Vector2(size.X * 0.845f, size.Y * 0.718f), "3 · BIENTÔT…", new Color("d6d0e6"), 195f);
    }

    private static void DrawOceanBase(CanvasItem c, Vector2 size)
    {
        float w = size.X, h = size.Y;
        Toon.GradientRect(c, new Rect2(0f, 0f, w, h * 0.48f), OceanTop, OceanMid);
        Toon.GradientRect(c, new Rect2(0f, h * 0.48f, w, h * 0.52f), OceanMid, OceanBottom);

        // Broad sunlit turquoise pools for depth and a cheerful Nintendo palette.
        Toon.Glow(c, new Vector2(w * 0.41f, h * 0.34f), w * 0.24f, new Color("5ae0ea") with { A = 0.28f });
        Toon.Glow(c, new Vector2(w * 0.24f, h * 0.52f), w * 0.19f, new Color("3fc1d9") with { A = 0.18f });
        Toon.Glow(c, new Vector2(w * 0.72f, h * 0.22f), w * 0.16f, new Color("66c9eb") with { A = 0.12f });

        // Subtle curved map contour lines across the open sea.
        Color band = new Color("d7f6ff") with { A = 0.08f };
        Span<Vector2> wave = stackalloc Vector2[17];
        for (int i = 0; i < 6; i++)
        {
            float y = h * (0.16f + i * 0.13f);
            for (int k = 0; k < wave.Length; k++)
            {
                float x = w * k / (wave.Length - 1);
                wave[k] = new Vector2(x, y + MathF.Sin(k * 0.9f + i * 1.4f) * 9f);
            }

            c.SpanPolyline(wave, band, 3f, true);
        }

        // Static subtle wave crests (animated glints are overlaid in WorldMapNode).
        var crest = new Color("e8fbff") with { A = 0.22f };
        for (int i = 0; i < 36; i++)
        {
            float x = 60f + Toon.Hash(i, 41) * (w - 120f);
            float y = 130f + Toon.Hash(i, 42) * (h - 240f);
            float lw = 22f + Toon.Hash(i, 43) * 28f;
            Span<Vector2> pts =
            [
                new(x - lw * 0.5f, y),
                new(x - lw * 0.16f, y - 5f),
                new(x + lw * 0.16f, y + 3f),
                new(x + lw * 0.5f, y - 2f),
            ];
            c.SpanPolyline(pts, crest, 2.5f, true);
        }
    }

    private static void DrawDistantIslets(CanvasItem c, Vector2 size)
    {
        float w = size.X, h = size.Y;
        DrawMiniIslet(c, new Vector2(w * 0.048f, h * 0.21f), new Vector2(48f, 23f), 19f, new Color("65a843"), new Color("96673d"), 1);
        DrawMiniIslet(c, new Vector2(w * 0.365f, h * 0.72f), new Vector2(40f, 19f), 17f, new Color("5fa845"), new Color("96673d"), 2);
        DrawMiniIslet(c, new Vector2(w * 0.942f, h * 0.20f), new Vector2(46f, 21f), 17f, new Color("5a5572"), new Color("39354d"), 3);
        DrawMiniIslet(c, new Vector2(w * 0.930f, h * 0.83f), new Vector2(56f, 25f), 21f, new Color("5c322f"), new Color("361e1f"), 4);
    }

    private static void DrawMiniIslet(CanvasItem c, Vector2 center, Vector2 radii, float cliffH, Color top, Color cliff, int seed)
    {
        Span<Vector2> pts = stackalloc Vector2[20];
        for (int i = 0; i < pts.Length; i++)
        {
            float a = Mathf.Tau * i / pts.Length;
            float r = 0.88f + 0.16f * MathF.Sin(a * 3f + seed * 1.9f);
            pts[i] = center + new Vector2(Mathf.Cos(a) * radii.X * r, Mathf.Sin(a) * radii.Y * r);
        }

        DrawWaterHalo(c, pts, 24f, 14f, new Vector2(0f, cliffH * 0.7f), new Color("4ecbe0") with { A = 0.35f }, new Color("e2fffb") with { A = 0.62f });
        DrawPlateauGeometry(c, pts, new PlateauStyle(
            cliffH,
            Colors.Transparent,
            Colors.Transparent,
            cliff,
            cliff.Darkened(0.3f),
            cliff.Lightened(0.18f),
            top,
            top.Lightened(0.12f),
            top.Lightened(0.22f),
            false));

        if (seed <= 2)
        {
            DrawRoundTree(c, center + new Vector2(-6f, -6f), 14f, seed + 10);
            DrawRoundTree(c, center + new Vector2(12f, -2f), 11f, seed + 20);
        }
        else
        {
            DrawObsidianRock(c, center + new Vector2(-10f, -2f), 0.72f);
            DrawObsidianRock(c, center + new Vector2(12f, 2f), 0.56f);
        }
    }

    private static void DrawCompassRose(CanvasItem c, Vector2 size)
    {
        var p = new Vector2(96f, size.Y - 122f);
        var faint = new Color("eef9ff") with { A = 0.32f };
        var fill = new Color("eef9ff") with { A = 0.18f };
        c.DrawArc(p, 40f, 0f, Mathf.Tau, 32, faint, 2.2f, true);
        c.DrawArc(p, 33f, 0f, Mathf.Tau, 28, faint with { A = 0.18f }, 1.4f, true);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi * 0.5f - Mathf.Pi * 0.5f;
            var dir = Vector2.FromAngle(a);
            var perp = new Vector2(-dir.Y, dir.X);
            c.SpanColoredPolygon([p + dir * 38f, p + perp * 7f, p], faint);
            c.SpanColoredPolygon([p + dir * 38f, p - perp * 7f, p], fill);
        }

        Toon.Text(c, p + new Vector2(0f, -46f), "N", 16, faint with { A = 0.55f }, 2, HorizontalAlignment.Center, 36f);
        Toon.Text(c, p + new Vector2(0f, 58f), "S", 14, faint with { A = 0.42f }, 0, HorizontalAlignment.Center, 36f);
        Toon.Text(c, p + new Vector2(-50f, 5f), "O", 14, faint with { A = 0.42f }, 0, HorizontalAlignment.Center, 36f);
        Toon.Text(c, p + new Vector2(50f, 5f), "E", 14, faint with { A = 0.42f }, 0, HorizontalAlignment.Center, 36f);
    }

    private static void DrawWaterHalo(CanvasItem c, ReadOnlySpan<Vector2> contour, float padX, float padY, Vector2 offset, Color shallow, Color foam)
    {
        var nContour = Toon.AsNum(contour);
        Span<NVec> outer = stackalloc NVec[contour.Length];
        Span<NVec> inner = stackalloc NVec[contour.Length];
        WorldMapLayout.ExpandRadial(nContour, padX, padY, new NVec(offset.X, offset.Y), outer);
        WorldMapLayout.ExpandRadial(nContour, padX * 0.34f, padY * 0.36f, new NVec(offset.X * 0.86f, offset.Y * 0.86f), inner);

        c.SpanColoredPolygon(Toon.AsGodot(outer), shallow);
        c.SpanColoredPolygon(Toon.AsGodot(inner), foam);
    }

    private static void DrawPlateauGeometry(CanvasItem c, ReadOnlySpan<Vector2> contour, PlateauStyle style)
    {
        // Soft shadow cast downward beneath the cliff base.
        var nContour = Toon.AsNum(contour);
        Span<NVec> shadowPts = stackalloc NVec[contour.Length];
        WorldMapLayout.ExpandRadial(nContour, 6f, 4f, new NVec(0f, style.CliffHeight + 8f), shadowPts);
        c.SpanColoredPolygon(Toon.AsGodot(shadowPts), new Color("0f2738") with { A = 0.28f });

        // Convex south-facing cliff facets sorted back-to-front.
        var facets = WorldMapLayout.BuildCliffFacets(nContour, style.CliffHeight);
        for (int i = 0; i < facets.Count; i++)
        {
            var f = facets[i];
            var ta = new Vector2(f.TopA.X, f.TopA.Y);
            var tb = new Vector2(f.TopB.X, f.TopB.Y);
            var bb = new Vector2(f.BottomB.X, f.BottomB.Y);
            var ba = new Vector2(f.BottomA.X, f.BottomA.Y);

            Color col = f.LightBias >= 0f
                ? style.CliffBase.Lerp(style.CliffLight, f.LightBias * 0.65f)
                : style.CliffBase.Lerp(style.CliffDark, -f.LightBias * 0.72f);

            c.SpanColoredPolygon([ta, tb, bb, ba], col);

            // Darker contact band along the waterline.
            var midA = ta.Lerp(ba, 0.74f);
            var midB = tb.Lerp(bb, 0.74f);
            c.SpanColoredPolygon([midA, midB, bb, ba], col.Darkened(0.28f));

            // Occasional vertical cliff strata / cracks.
            if (i % 2 == 0)
            {
                var sTop = ta.Lerp(tb, 0.45f) + new Vector2(0f, 5f);
                var sBot = ba.Lerp(bb, 0.45f) + new Vector2(0f, -6f);
                c.DrawLine(sTop, sBot, col.Darkened(0.36f) with { A = 0.72f }, 2.0f, true);
            }

            if (style.DrawMagmaVeins && i % 4 == 1)
            {
                var m0 = ta.Lerp(tb, 0.55f) + new Vector2(0f, 8f);
                var m1 = ta.Lerp(bb, 0.52f);
                var m2 = ba.Lerp(bb, 0.62f) + new Vector2(0f, -4f);
                c.SpanPolyline([m0, m1, m2], Palette.LavaSurface with { A = 0.75f }, 2.6f, true);
            }

            // Crisp bottom shoreline ink border.
            c.DrawLine(ba, bb, Palette.Ink, 3.0f, true);
        }

        // Flat tabletop surface.
        c.SpanColoredPolygon(contour, style.TopFill);

        // Slightly raised/lighter interior wash for soft Mario-style ground reading.
        Span<NVec> innerN = stackalloc NVec[contour.Length];
        WorldMapLayout.ExpandRadial(nContour, -18f, -13f, new NVec(-4f, -3f), innerN);
        c.SpanColoredPolygon(Toon.AsGodot(innerN), style.TopInner);

        // Overhanging bright lip along the south-facing rim of the plateau.
        for (int i = 0; i < facets.Count; i++)
        {
            var f = facets[i];
            var ta = new Vector2(f.TopA.X, f.TopA.Y);
            var tb = new Vector2(f.TopB.X, f.TopB.Y);
            c.SpanColoredPolygon([ta, tb, tb + new Vector2(0f, 8f), ta + new Vector2(0f, 8f)], style.LipColor);
            c.DrawLine(ta + new Vector2(0f, 8f), tb + new Vector2(0f, 8f), Palette.Ink with { A = 0.85f }, 2.2f, true);
        }

        // Crisp outer ink loop around the whole tabletop.
        Toon.Closed(c, contour, Palette.Ink, 3.2f);
    }

    // ================================================================= Biomes

    private static void DrawSwampIsland(CanvasItem c, Vector2 size, Vector2[] pts, Vector2[] upperPts)
    {
        DrawPlateauGeometry(c, pts, new PlateauStyle(
            48f,
            Colors.Transparent,
            Colors.Transparent,
            new Color("a87447"),
            new Color("6d4727"),
            new Color("c48d59"),
            new Color("5ba138"),
            new Color("74bc47"),
            new Color("8ed255"),
            false));

        float w = size.X, h = size.Y;

        // Sunken toxic swamp pool on the east/south-east side of the island.
        var poolCenter = new Vector2(w * 0.225f, h * 0.625f);
        Span<Vector2> rim = stackalloc Vector2[24];
        Span<Vector2> water = stackalloc Vector2[24];
        Span<Vector2> shine = stackalloc Vector2[16];
        Toon.EllipsePoints(rim, poolCenter, new Vector2(w * 0.055f, h * 0.068f), -0.18f);
        Toon.EllipsePoints(water, poolCenter + new Vector2(0f, 4f), new Vector2(w * 0.049f, h * 0.058f), -0.18f);
        Toon.EllipsePoints(shine, poolCenter + new Vector2(-10f, -8f), new Vector2(w * 0.028f, h * 0.025f), -0.18f);
        c.SpanColoredPolygon(rim, new Color("355e22"));
        Toon.Closed(c, rim, Palette.Ink, 2.4f);
        c.SpanColoredPolygon(water, Palette.SwampMid);
        c.SpanColoredPolygon(shine, Palette.SwampSurface);

        // Two lily pads.
        DrawLilyPad(c, poolCenter + new Vector2(-42f, 22f), 11f, 0.5f);
        DrawLilyPad(c, poolCenter + new Vector2(36f, 26f), 9f, 2.4f);

        // Mini wooden dock extending into the swamp pool.
        var dock = new Rect2(poolCenter + new Vector2(-w * 0.064f, -14f), new Vector2(46f, 22f));
        Toon.Rect(c, dock, Palette.Wood, 2.2f);
        for (int i = 1; i < 4; i++)
        {
            float px = dock.Position.X + i * dock.Size.X / 4f;
            c.DrawLine(new Vector2(px, dock.Position.Y + 2f), new Vector2(px, dock.End.Y - 2f), Palette.WoodDark, 1.8f, true);
        }

        // Three iconic purple octopus tentacles curling out of the pool.
        DrawMiniTentacle(c, poolCenter + new Vector2(-10f, -12f), poolCenter + new Vector2(-28f, -52f), poolCenter + new Vector2(-6f, -86f), 14f, 4f);
        DrawMiniTentacle(c, poolCenter + new Vector2(18f, -2f), poolCenter + new Vector2(32f, -44f), poolCenter + new Vector2(48f, -72f), 13f, 3.8f);
        DrawMiniTentacle(c, poolCenter + new Vector2(4f, 12f), poolCenter + new Vector2(2f, -24f), poolCenter + new Vector2(22f, -46f), 11f, 3.5f);

        // Raised north-west terrace with stone ruin and mini Gueule-Plante.
        DrawPlateauGeometry(c, upperPts, new PlateauStyle(
            24f,
            Colors.Transparent,
            Colors.Transparent,
            new Color("9e6b3f"),
            new Color("684324"),
            new Color("be8857"),
            new Color("68af3f"),
            new Color("82c752"),
            new Color("9ae062"),
            false));

        // Mini wooden ladder leading up to the terrace.
        var ladPos = new Vector2(w * 0.145f, h * 0.448f);
        Toon.Stroke(c, ladPos + new Vector2(-7f, 0f), ladPos + new Vector2(-7f, 28f), 3.6f, Palette.Wood, 1.5f);
        Toon.Stroke(c, ladPos + new Vector2(7f, 0f), ladPos + new Vector2(7f, 28f), 3.6f, Palette.Wood, 1.5f);
        for (int i = 0; i < 4; i++)
        {
            float ry = ladPos.Y + 4f + i * 7f;
            c.DrawLine(new Vector2(ladPos.X - 7f, ry), new Vector2(ladPos.X + 7f, ry), Palette.Ink, 2.5f, true);
        }

        // Ruined stone fort & peeking Gueule-Plante on the upper terrace.
        var fortPos = new Vector2(w * 0.118f, h * 0.375f);
        Toon.Rect(c, new Rect2(fortPos + new Vector2(-34f, -18f), new Vector2(68f, 30f)), Palette.Stone, 2.4f);
        Toon.Rect(c, new Rect2(fortPos + new Vector2(-38f, -26f), new Vector2(18f, 10f)), Palette.StoneLight, 2.0f);
        Toon.Rect(c, new Rect2(fortPos + new Vector2(-8f, -26f), new Vector2(16f, 10f)), Palette.StoneLight, 2.0f);
        Toon.Rect(c, new Rect2(fortPos + new Vector2(20f, -26f), new Vector2(18f, 10f)), Palette.StoneLight, 2.0f);
        Toon.Rect(c, new Rect2(fortPos + new Vector2(-10f, -4f), new Vector2(20f, 16f)), Palette.Ink, 1.5f);
        DrawMiniChomper(c, fortPos + new Vector2(0f, -24f));

        // Clusters of round Mario-style trees framing the swamp plateau.
        DrawRoundTree(c, new Vector2(w * 0.088f, h * 0.54f), 20f, 1);
        DrawRoundTree(c, new Vector2(w * 0.108f, h * 0.58f), 17f, 2);
        DrawRoundTree(c, new Vector2(w * 0.095f, h * 0.65f), 22f, 3);
        DrawRoundTree(c, new Vector2(w * 0.125f, h * 0.685f), 18f, 4);
        DrawRoundTree(c, new Vector2(w * 0.225f, h * 0.42f), 21f, 5);
        DrawRoundTree(c, new Vector2(w * 0.252f, h * 0.455f), 18f, 6);
        DrawRoundTree(c, new Vector2(w * 0.175f, h * 0.705f), 16f, 7);
    }

    private static void DrawBeachIsland(CanvasItem c, Vector2 size, Vector2[] pts)
    {
        DrawPlateauGeometry(c, pts, new PlateauStyle(
            24f,
            Colors.Transparent,
            Colors.Transparent,
            PlatformNode.SandDeep,
            PlatformNode.SandDeep.Darkened(0.28f),
            PlatformNode.SandMid,
            PlatformNode.SandMid,
            PlatformNode.SandLight,
            new Color("fae6b5"),
            false));

        float w = size.X, h = size.Y;

        // Soft curved dune crest lines.
        c.SpanPolyline([new(w * 0.32f, h * 0.33f), new(w * 0.355f, h * 0.31f), new(w * 0.39f, h * 0.325f)], PlatformNode.SandDeep with { A = 0.4f }, 2.4f, true);
        c.SpanPolyline([new(w * 0.43f, h * 0.27f), new(w * 0.465f, h * 0.255f), new(w * 0.495f, h * 0.275f)], PlatformNode.SandDeep with { A = 0.35f }, 2.4f, true);

        // Small bright oasis pond.
        var oasis = new Vector2(w * 0.345f, h * 0.355f);
        Span<Vector2> oasisRim = stackalloc Vector2[18];
        Span<Vector2> oasisWater = stackalloc Vector2[18];
        Toon.EllipsePoints(oasisRim, oasis, new Vector2(36f, 18f), 0.15f);
        Toon.EllipsePoints(oasisWater, oasis + new Vector2(0f, 2f), new Vector2(30f, 13f), 0.15f);
        c.SpanColoredPolygon(oasisRim, SeaNode.Foam with { A = 0.85f });
        c.SpanColoredPolygon(oasisWater, SeaNode.Surface);
        Toon.Closed(c, oasisWater, Palette.Ink with { A = 0.7f }, 1.8f);

        // Stepped mini pyramid on the east dune.
        var pyr = new Vector2(w * 0.470f, h * 0.315f);
        Toon.GroundShadow(c, pyr + new Vector2(0f, 14f), 32f, 0.22f);
        Toon.Rect(c, new Rect2(pyr + new Vector2(-28f, -2f), new Vector2(56f, 16f)), new Color("d29c53"), 2.0f);
        Toon.Rect(c, new Rect2(pyr + new Vector2(-19f, -15f), new Vector2(38f, 14f)), new Color("e2af63"), 2.0f);
        Toon.Rect(c, new Rect2(pyr + new Vector2(-10f, -26f), new Vector2(20f, 12f)), new Color("f0c274"), 2.0f);
        Toon.Poly(c, [pyr + new Vector2(-8f, -26f), pyr + new Vector2(0f, -38f), pyr + new Vector2(8f, -26f)], Palette.Gold, 1.8f);

        // Striped red-and-white parasol near P-1.
        var para = new Vector2(w * 0.445f, h * 0.365f);
        Toon.GroundShadow(c, para + new Vector2(2f, 4f), 18f, 0.25f);
        Toon.Stroke(c, para + new Vector2(0f, 4f), para + new Vector2(4f, -24f), 3.4f, Palette.White, 1.6f);
        var pTop = para + new Vector2(4f, -32f);
        Toon.Poly(c, [pTop + new Vector2(-20f, 10f), pTop + new Vector2(-12f, -2f), pTop, pTop + new Vector2(12f, -2f), pTop + new Vector2(20f, 10f)], Palette.TntRed, 2.0f);
        c.SpanColoredPolygon([pTop + new Vector2(-8f, 9f), pTop + new Vector2(-4f, -1f), pTop + new Vector2(4f, -1f), pTop + new Vector2(8f, 9f)], Palette.White);
        c.DrawCircle(pTop + new Vector2(0f, -2f), 2.5f, Palette.Gold);

        // Three curved palm trees with ground shadows.
        DrawPalmTree(c, new Vector2(w * 0.328f, h * 0.295f), 0.95f, -1);
        DrawPalmTree(c, new Vector2(w * 0.365f, h * 0.262f), 0.80f, 1);
        DrawPalmTree(c, new Vector2(w * 0.490f, h * 0.365f), 0.72f, -1);

        // Playful mini TNT crate.
        DrawMiniTnt(c, new Vector2(w * 0.442f, h * 0.278f), 0.85f);
    }

    private static void DrawVolcanoIsland(CanvasItem c, Vector2 size, Vector2[] pts, Vector2[] calderaPts)
    {
        DrawPlateauGeometry(c, pts, new PlateauStyle(
            52f,
            Colors.Transparent,
            Colors.Transparent,
            Palette.HellRock,
            Palette.HellRockDark,
            Palette.HellRockLight,
            new Color("5b2d2a"),
            new Color("6e3731"),
            new Color("8c4738"),
            false,
            DrawMagmaVeins: true));

        float w = size.X, h = size.Y;

        // Cracked dark basalt rings & glowing fissures on the main floor.
        c.SpanPolyline([new(w * 0.50f, h * 0.63f), new(w * 0.54f, h * 0.67f), new(w * 0.52f, h * 0.73f)], Palette.LavaMid with { A = 0.72f }, 3.4f, true);
        c.SpanPolyline([new(w * 0.67f, h * 0.62f), new(w * 0.70f, h * 0.67f), new(w * 0.69f, h * 0.73f)], Palette.LavaSurface with { A = 0.78f }, 3.6f, true);

        // Flattened 3/4 volcanic mesa / caldera (not a sharp side-profile triangle!).
        DrawPlateauGeometry(c, calderaPts, new PlateauStyle(
            56f,
            Colors.Transparent,
            Colors.Transparent,
            new Color("4f3130"),
            new Color("2c1718"),
            new Color("7a483c"),
            new Color("542925"),
            new Color("733322"),
            new Color("a84b26"),
            false,
            DrawMagmaVeins: true));

        // Large wide elliptical glowing lava crater atop the flattened caldera.
        var crater = new Vector2(w * 0.595f, h * 0.482f);
        Span<Vector2> outer = stackalloc Vector2[28];
        Span<Vector2> mid = stackalloc Vector2[28];
        Span<Vector2> core = stackalloc Vector2[24];
        Toon.EllipsePoints(outer, crater, new Vector2(w * 0.052f, h * 0.036f));
        Toon.EllipsePoints(mid, crater + new Vector2(0f, 1f), new Vector2(w * 0.041f, h * 0.027f));
        Toon.EllipsePoints(core, crater + new Vector2(-4f, 0f), new Vector2(w * 0.024f, h * 0.015f));
        c.SpanColoredPolygon(outer, Palette.LavaDeep);
        Toon.Closed(c, outer, Palette.Ink, 2.8f);
        c.SpanColoredPolygon(mid, Palette.LavaMid);
        c.SpanColoredPolygon(core, Palette.LavaSurface);
        Toon.Ellipse(c, crater + new Vector2(-6f, -1f), new Vector2(18f, 6f), Palette.LavaCore, 0f);

        // Two winding lava rivers spilling over the front rim of the caldera down toward the coast.
        ReadOnlySpan<Vector2> riverA =
        [
            crater + new Vector2(-34f, 24f),
            new(w * 0.556f, h * 0.556f),
            new(w * 0.542f, h * 0.612f),
            new(w * 0.525f, h * 0.685f),
            new(w * 0.535f, h * 0.768f),
        ];
        c.SpanPolyline(riverA, Palette.Ink, 15f, true);
        c.SpanPolyline(riverA, Palette.LavaMid, 10f, true);
        c.SpanPolyline(riverA, Palette.LavaSurface, 5f, true);

        ReadOnlySpan<Vector2> riverB =
        [
            crater + new Vector2(40f, 22f),
            new(w * 0.635f, h * 0.555f),
            new(w * 0.665f, h * 0.612f),
            new(w * 0.682f, h * 0.685f),
            new(w * 0.668f, h * 0.760f),
        ];
        c.SpanPolyline(riverB, Palette.Ink, 16f, true);
        c.SpanPolyline(riverB, Palette.LavaMid, 11f, true);
        c.SpanPolyline(riverB, Palette.LavaSurface, 5.5f, true);

        // Small volcanic boulders & craters.
        DrawObsidianRock(c, new Vector2(w * 0.505f, h * 0.68f), 1.0f);
        DrawObsidianRock(c, new Vector2(w * 0.655f, h * 0.72f), 0.9f);
        DrawObsidianRock(c, new Vector2(w * 0.692f, h * 0.56f), 0.85f);
        DrawMiniCrater(c, new Vector2(w * 0.522f, h * 0.61f), 18f);
        DrawMiniCrater(c, new Vector2(w * 0.680f, h * 0.66f), 16f);

        // Iconic TNT crates flanking the arena.
        DrawMiniTnt(c, new Vector2(w * 0.545f, h * 0.715f), 1.0f);
        DrawMiniTnt(c, new Vector2(w * 0.652f, h * 0.678f), 0.95f);
    }

    private static void DrawMysteryIsland(CanvasItem c, Vector2 size, Vector2[] pts)
    {
        DrawPlateauGeometry(c, pts, new PlateauStyle(
            54f,
            Colors.Transparent,
            Colors.Transparent,
            new Color("433e5c"),
            new Color("262338"),
            new Color("5f597d"),
            new Color("514b6a"),
            new Color("615b7d"),
            new Color("7c759a"),
            false));

        float w = size.X, h = size.Y;

        // Subtle silhouette of a future Bomb-Cat factory (nod to docs/concept-art/01-world-map.jpg).
        var fx = w * 0.845f;
        var fy = h * 0.395f;
        Color sil = new Color("2f2b42") with { A = 0.72f };
        c.DrawRect(new Rect2(fx - 54f, fy - 24f, 108f, 44f), sil);
        c.DrawRect(new Rect2(fx - 40f, fy - 64f, 18f, 42f), sil);
        c.DrawRect(new Rect2(fx + 10f, fy - 74f, 20f, 52f), sil);
        // Tiny cat ears on the factory roofline.
        c.SpanColoredPolygon([new(fx - 20f, fy - 24f), new(fx - 12f, fy - 42f), new(fx - 2f, fy - 24f)], sil);
        c.SpanColoredPolygon([new(fx + 2f, fy - 24f), new(fx + 12f, fy - 42f), new(fx + 20f, fy - 24f)], sil);
        // Faint warm factory windows.
        Color win = Palette.Gold with { A = 0.28f };
        for (int i = 0; i < 4; i++)
            c.DrawRect(new Rect2(fx - 38f + i * 22f, fy - 10f, 12f, 10f), win);

        // Dead gnarled trees on the misty plateau edges.
        DrawDeadTree(c, new Vector2(w * 0.785f, h * 0.43f), 0.95f);
        DrawDeadTree(c, new Vector2(w * 0.915f, h * 0.46f), 0.85f);
        DrawDeadTree(c, new Vector2(w * 0.885f, h * 0.56f), 0.75f);
    }

    // ================================================================= Roads & Bridges

    private static void DrawStaticRoutes(CanvasItem c, Vector2 size, Vector2[] swampPts, Vector2[] beachPts, Vector2[] volcanoPts, Vector2[] mysteryPts)
    {
        var nSize = new NVec(size.X, size.Y);
        Span<Vector2> curve = stackalloc Vector2[29];
        Span<NVec> curveN = stackalloc NVec[29];
        Span<bool> onLand = stackalloc bool[28];

        for (int seg = 0; seg < WorldMapLayout.RouteSegmentCount; seg++)
        {
            WorldMapLayout.SampleRoute(seg, nSize, curveN);
            for (int i = 0; i < curve.Length; i++) curve[i] = new Vector2(curveN[i].X, curveN[i].Y);

            for (int i = 0; i < curve.Length - 1; i++)
            {
                var a = curve[i];
                var b = curve[i + 1];
                var mid = new NVec((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f);
                onLand[i] =
                    WorldMapLayout.PointInPolygon(Toon.AsNum(swampPts), mid) ||
                    WorldMapLayout.PointInPolygon(Toon.AsNum(beachPts), mid) ||
                    WorldMapLayout.PointInPolygon(Toon.AsNum(volcanoPts), mid) ||
                    WorldMapLayout.PointInPolygon(Toon.AsNum(mysteryPts), mid);
            }

            // Pass 1: sea bridges & stepping stones behind road ends.
            for (int i = 0; i < curve.Length - 1; i++)
            {
                if (onLand[i]) continue;
                var a = curve[i];
                var b = curve[i + 1];
                if (seg == 0)
                    DrawBridgePlankSegment(c, a, b, Palette.Wood, Palette.WoodDark, stilts: i % 2 == 0);
                else if (seg == 1)
                    DrawBridgePlankSegment(c, a, b, new Color("8d7a6c"), new Color("4d3e37"), stilts: i % 2 == 0);
                else if (i % 2 == 0)
                    DrawSteppingStone(c, a.Lerp(b, 0.5f));
            }

            // Pass 2: land road outer ink border (all segments before any fill so no joint cuts a cream line).
            for (int i = 0; i < curve.Length - 1; i++)
            {
                if (!onLand[i]) continue;
                c.DrawLine(curve[i], curve[i + 1], Palette.Ink, 23f, true);
                c.DrawCircle(curve[i], 11.5f, Palette.Ink);
                c.DrawCircle(curve[i + 1], 11.5f, Palette.Ink);
            }

            // Pass 3: road edge shade.
            for (int i = 0; i < curve.Length - 1; i++)
            {
                if (!onLand[i]) continue;
                c.DrawLine(curve[i], curve[i + 1], RoadShade, 17f, true);
                c.DrawCircle(curve[i], 8.5f, RoadShade);
                c.DrawCircle(curve[i + 1], 8.5f, RoadShade);
            }

            // Pass 4: smooth cream Mario path center.
            for (int i = 0; i < curve.Length - 1; i++)
            {
                if (!onLand[i]) continue;
                c.DrawLine(curve[i] + new Vector2(0f, -1.5f), curve[i + 1] + new Vector2(0f, -1.5f), RoadCream, 12.5f, true);
                c.DrawCircle(curve[i] + new Vector2(0f, -1.5f), 6.25f, RoadCream);
                c.DrawCircle(curve[i + 1] + new Vector2(0f, -1.5f), 6.25f, RoadCream);
            }
        }
    }

    private static void DrawBridgePlankSegment(CanvasItem c, Vector2 a, Vector2 b, Color fill, Color dark, bool stilts)
    {
        var dir = (b - a).Normalized();
        var perp = new Vector2(-dir.Y, dir.X);
        var mid = a.Lerp(b, 0.5f);

        if (stilts)
        {
            var s = mid + new Vector2(0f, 16f);
            c.DrawLine(mid, s, Palette.Ink, 6f, true);
            c.DrawLine(mid, s, dark, 3.6f, true);
        }

        Span<Vector2> plank =
        [
            a - perp * 11f,
            b - perp * 11f,
            b + perp * 11f,
            a + perp * 11f,
        ];
        c.SpanColoredPolygon(plank, fill);
        Toon.Closed(c, plank, Palette.Ink, 2.2f);
        // Side rail notch.
        c.DrawLine(a + perp * 9f, b + perp * 9f, dark, 2.2f, true);
    }

    private static void DrawSteppingStone(CanvasItem c, Vector2 p)
    {
        Toon.GroundShadow(c, p + new Vector2(0f, 12f), 14f, 0.3f);
        Toon.ShadedEllipse(c, p + new Vector2(0f, 5f), new Vector2(14f, 8f), new Color("48445c"), 2.0f, shade: 0.25f);
        Toon.ShadedEllipse(c, p, new Vector2(13f, 7f), new Color("746f8e"), 2.0f, shade: 0.15f);
    }

    // ================================================================= Mini props

    private static void DrawRoundTree(CanvasItem c, Vector2 p, float r, int seed)
    {
        Toon.GroundShadow(c, p + new Vector2(0f, r * 0.45f), r * 0.85f, 0.26f);
        Toon.Rect(c, new Rect2(p + new Vector2(-r * 0.2f, -r * 0.1f), new Vector2(r * 0.4f, r * 0.62f)), Palette.WoodDark, 2.0f);
        Color main = seed % 2 == 0 ? new Color("3f8f34") : new Color("4ca63b");
        Color shade = main.Darkened(0.26f);
        Color hi = main.Lightened(0.28f);
        Toon.OrganicLeafSpray(c, p + new Vector2(0f, -r * 0.45f), r * 0.96f, r * 0.82f, 0f, main, shade, Palette.Ink, seed * 7);
        c.DrawCircle(p + new Vector2(-r * 0.28f, -r * 0.72f), r * 0.26f, hi with { A = 0.75f });
    }

    private static void DrawPalmTree(CanvasItem c, Vector2 root, float scale, int leanDir)
    {
        Toon.GroundShadow(c, root + new Vector2(leanDir * 6f * scale, 4f * scale), 18f * scale, 0.24f);
        var mid = root + new Vector2(leanDir * 12f * scale, -22f * scale);
        var top = root + new Vector2(leanDir * 20f * scale, -44f * scale);
        Toon.TaperedStroke(c, [root, mid, top], 8.5f * scale, 4.5f * scale, Palette.Wood, null, Palette.WoodDark, 2.0f);
        c.DrawCircle(top + new Vector2(-3f * scale, 3f * scale), 3.6f * scale, Palette.WoodDark);
        c.DrawCircle(top + new Vector2(3f * scale, 4f * scale), 3.6f * scale, Palette.WoodDark);

        for (int i = 0; i < 6; i++)
        {
            float a = Mathf.Tau * i / 6f + 0.25f;
            var tip = top + new Vector2(Mathf.Cos(a) * 26f * scale, Mathf.Sin(a) * 14f * scale + 5f * scale);
            var side = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * 6f * scale;
            var m = top.Lerp(tip, 0.52f) + new Vector2(0f, -4f * scale);
            Toon.Poly(c, [top, m + side, tip, m - side], i % 2 == 0 ? Palette.Lettuce : new Color("4da83a"), 1.6f);
        }
    }

    private static void DrawMiniTentacle(CanvasItem c, Vector2 p0, Vector2 p1, Vector2 p2, float w0, float w1)
    {
        Span<Vector2> spine = stackalloc Vector2[9];
        Toon.Quadratic(spine, new NVec(p0.X, p0.Y), new NVec(p1.X, p1.Y), new NVec(p2.X, p2.Y));
        Toon.TaperedStroke(c, spine, w0, w1, Palette.Octopus, Palette.Octopus.Lightened(0.22f), Palette.OctopusDark, 2.2f);
        for (int i = 2; i < spine.Length - 1; i += 2)
            c.DrawCircle(spine[i] + new Vector2(-2.2f, 0f), 2.2f, Palette.Sucker);
    }

    private static void DrawMiniChomper(CanvasItem c, Vector2 p)
    {
        Toon.Stroke(c, p + new Vector2(0f, 10f), p + new Vector2(0f, -8f), 6f, Palette.PlantDark, 1.8f);
        Toon.Ellipse(c, p + new Vector2(0f, -15f), new Vector2(15f, 11f), Palette.Plant, 2.2f);
        Toon.Poly(c, [p + new Vector2(-12f, -18f), p + new Vector2(12f, -24f), p + new Vector2(10f, -12f)], Palette.Mouth, 1.6f);
        c.DrawCircle(p + new Vector2(-3f, -18f), 2f, Palette.White);
        c.DrawCircle(p + new Vector2(4f, -19f), 2f, Palette.White);
    }

    private static void DrawLilyPad(CanvasItem c, Vector2 p, float r, float rot)
    {
        Span<Vector2> pts = stackalloc Vector2[14];
        pts[0] = p;
        for (int i = 1; i < pts.Length; i++)
        {
            float a = rot + 0.35f + (Mathf.Tau - 0.7f) * (i - 1) / (pts.Length - 2);
            pts[i] = p + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.72f);
        }

        Toon.Poly(c, pts, Palette.MossLush, 1.6f);
    }

    private static void DrawMiniTnt(CanvasItem c, Vector2 p, float scale)
    {
        float s = 22f * scale;
        Toon.GroundShadow(c, p + new Vector2(0f, s * 0.55f), s * 0.65f, 0.28f);
        var r = new Rect2(p - new Vector2(s * 0.5f, s * 0.5f), new Vector2(s, s));
        Toon.Rect(c, r, Palette.TntRed, 2.0f);
        c.DrawRect(new Rect2(r.Position.X, r.Position.Y + s * 0.28f, s, s * 0.44f), Palette.Crate);
        Toon.Text(c, p + new Vector2(0f, 4f * scale), "TNT", (int)(9 * scale), Palette.Ink, 0, HorizontalAlignment.Center, s + 10f);
    }

    private static void DrawObsidianRock(CanvasItem c, Vector2 p, float scale)
    {
        Toon.GroundShadow(c, p + new Vector2(0f, 8f * scale), 18f * scale, 0.32f);
        Toon.Poly(c,
        [
            p + new Vector2(-16f * scale, 6f * scale),
            p + new Vector2(-10f * scale, -14f * scale),
            p + new Vector2(4f * scale, -18f * scale),
            p + new Vector2(16f * scale, -4f * scale),
            p + new Vector2(14f * scale, 8f * scale),
        ], Palette.HellRock, 2.0f);
        c.DrawLine(p + new Vector2(-8f * scale, -10f * scale), p + new Vector2(3f * scale, -14f * scale), Palette.HellRockLight, 2.2f, true);
    }

    private static void DrawMiniCrater(CanvasItem c, Vector2 p, float rx)
    {
        Toon.Ellipse(c, p, new Vector2(rx, rx * 0.58f), Palette.HellRockDark, 2.0f);
        Toon.Ellipse(c, p + new Vector2(0f, 1f), new Vector2(rx * 0.6f, rx * 0.34f), Palette.LavaMid, 0f);
    }

    private static void DrawDeadTree(CanvasItem c, Vector2 p, float scale)
    {
        var ink = new Color("2a263b");
        Toon.TaperedStroke(c, [p, p + new Vector2(-2f * scale, -16f * scale), p + new Vector2(2f * scale, -32f * scale)], 6f * scale, 2.5f * scale, ink, null, null, 0f);
        c.DrawLine(p + new Vector2(0f, -18f * scale), p + new Vector2(-12f * scale, -28f * scale), ink, 2.8f * scale, true);
        c.DrawLine(p + new Vector2(1f, -22f * scale), p + new Vector2(13f * scale, -34f * scale), ink, 2.4f * scale, true);
    }

    private static void DrawRegionPlaque(CanvasItem c, Vector2 center, string text, Color fill, float width)
    {
        var r = new Rect2(center.X - width * 0.5f, center.Y - 19f, width, 34f);
        c.DrawRect(new Rect2(r.Position + new Vector2(0f, 4f), r.Size), new Color("0f2230") with { A = 0.45f });
        Toon.Rect(c, r, new Color("241f1c") with { A = 0.88f }, 2.6f);
        c.DrawRect(r.Grow(-3.5f), fill with { A = 0.32f }, false, 1.4f);
        Toon.Text(c, new Vector2(center.X, center.Y + 6f), text, 19, fill, 3, HorizontalAlignment.Center, width - 12f);
    }

    private static Vector2[] ToGodot(NVec[] src)
    {
        var dst = new Vector2[src.Length];
        for (int i = 0; i < src.Length; i++) dst[i] = new Vector2(src[i].X, src[i].Y);
        return dst;
    }
}
