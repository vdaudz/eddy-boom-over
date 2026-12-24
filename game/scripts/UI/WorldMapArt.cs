using EddyBoomOver.Core.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.UI;

/// <summary>Pre-baked 16-bit pixel-art sprites for the animated world map layer.</summary>
public sealed record WorldMapPixelSprites(
    ImageTexture[] EddyFrames,
    ImageTexture[] BossCatFrames,
    ImageTexture PadGold,
    ImageTexture PadRed,
    ImageTexture PadLocked,
    ImageTexture PadMystery,
    ImageTexture[] FlagGold,
    ImageTexture[] FlagRed,
    ImageTexture Padlock,
    ImageTexture Cloud,
    ImageTexture IconTaco,
    ImageTexture IconDefuse,
    ImageTexture IconKitten);

/// <summary>
/// 16-bit retro pixel-art world map generator (spec 012, Revision 3).
/// Rasterizes at virtual 480×270 (4× integer scale on 1920×1080) with Nearest filtering,
/// extruded pixel cliffs, tiled SNES-style ocean, and solid continuous paths (no dots).
/// </summary>
public static class WorldMapArt
{
    public const int VirtualWidth = 480;
    public const int VirtualHeight = 270;

    private static readonly Rgba32 Ink = Rgba32.FromHex("1c1614");
    private static readonly Rgba32 White = Rgba32.FromHex("fffdf5");
    private static readonly Rgba32 Foam = Rgba32.FromHex("e8fffc");

    private readonly record struct PixelIslandStyle(
        int CliffHeight,
        Rgba32 TopBase,
        Rgba32 TopLight,
        Rgba32 TopDark,
        Rgba32 Lip,
        Rgba32 CliffLight,
        Rgba32 CliffMid,
        Rgba32 CliffDark,
        bool HasMagmaVeins = false,
        bool SandGrain = false);

    public static ImageTexture BuildStaticMapTexture(bool beachUnlocked, bool hellUnlocked)
    {
        var buf = new PixelBuffer(VirtualWidth, VirtualHeight);
        var size = new NVec(VirtualWidth, VirtualHeight);

        DrawTiledOcean(buf);
        DrawCompassRosePixel(buf, 24, 238);

        var swampMask = RasterMask(buf, MapIslandId.Swamp, size);
        var swampUpMask = RasterMask(buf, MapIslandId.SwampUpper, size);
        var beachMask = RasterMask(buf, MapIslandId.Beach, size);
        var volcanoMask = RasterMask(buf, MapIslandId.Volcano, size);
        var calderaMask = RasterMask(buf, MapIslandId.VolcanoCaldera, size);
        var mysteryMask = RasterMask(buf, MapIslandId.Mystery, size);

        // Coastal shallow water halos & crisp foam shoreline beneath sea-level islands.
        DrawCoastHalo(buf, beachMask, 6, 13, 6, Rgba32.FromHex("45d1e3"), Rgba32.FromHex("d8fffb"));
        DrawCoastHalo(buf, swampMask, 12, 9, 5, Rgba32.FromHex("339eb8"), Rgba32.FromHex("cfeee8"));
        DrawCoastHalo(buf, volcanoMask, 13, 10, 5, Rgba32.FromHex("265f82"), Rgba32.FromHex("b6dbe2"));
        DrawCoastHalo(buf, mysteryMask, 14, 9, 5, Rgba32.FromHex("2b638a"), Rgba32.FromHex("c0dce8"));

        // Warm subtle magma sheen on the sea off the south-east coast of the volcano.
        for (int y = 188; y < 232; y++)
        {
            for (int x = 280; x < 350; x++)
            {
                int dx = x - 314, dy = y - 208;
                if (dx * dx + dy * dy * 2 < 900 && ((x + y) & 1) == 0)
                    buf.SetPixel(x, y, Rgba32.FromHex("ff7828", 55));
            }
        }

        // Distant pixel mini-islets (clear of the compass rose).
        DrawMiniPixelIslet(buf, 23, 56, 11, 6, 5, Rgba32.FromHex("56be36"), Rgba32.FromHex("b46e38"), isGreen: true);
        DrawMiniPixelIslet(buf, 175, 195, 10, 5, 4, Rgba32.FromHex("56be36"), Rgba32.FromHex("b46e38"), isGreen: true);
        DrawMiniPixelIslet(buf, 452, 54, 11, 5, 5, Rgba32.FromHex("585275"), Rgba32.FromHex("342f4c"), isGreen: false);
        DrawMiniPixelIslet(buf, 446, 224, 13, 6, 6, Rgba32.FromHex("5c322e"), Rgba32.FromHex("351d1e"), isGreen: false);

        // Main islands back-to-front.
        DrawBeachIsland(buf, beachMask);
        DrawMysteryIsland(buf, mysteryMask);
        DrawSwampIsland(buf, swampMask, swampUpMask);
        DrawVolcanoIsland(buf, volcanoMask, calderaMask);

        // Continuous roads & wooden/stone bridges (ZERO dots/dashes!).
        DrawContinuousRoutes(buf, size, swampMask, beachMask, volcanoMask, mysteryMask, beachUnlocked, hellUnlocked);

        return ToTexture(buf);
    }

    // ================================================================= Ocean

    private static void DrawTiledOcean(PixelBuffer buf)
    {
        var deep = Rgba32.FromHex("2464b2");
        var mid = Rgba32.FromHex("2d7ad4");
        var light = Rgba32.FromHex("4296ed");
        var lagMid = Rgba32.FromHex("32b4d6");
        var lagLight = Rgba32.FromHex("50d0eb");

        for (int y = 0; y < VirtualHeight; y++)
        {
            for (int x = 0; x < VirtualWidth; x++)
            {
                // Distance from beach lagoon center (194, 92) and volcano dark sea zone (310, 170).
                float lx = (x - 194f) / 112f;
                float ly = (y - 90f) / 68f;
                float lDist = lx * lx + ly * ly;

                float dither = (((x >> 1) + (y >> 1)) & 1) == 0 ? 0.14f : -0.14f;
                bool inLagoon = lDist + dither < 1.0f;
                float mx = (x - 406f) / 96f;
                float my = (y - 134f) / 92f;
                float mDist = mx * mx + my * my;
                bool deepZone = y > 214 + (int)(MathF.Sin(x * 0.05f) * 8f) + (int)(dither * 10f) || (mDist + dither * 0.85f < 1.0f);

                // Classic 16×16 SNES water tile wave pattern.
                int tx = x & 15;
                int ty = y & 15;
                bool crest = (ty == 3 && tx >= 2 && tx <= 6) || (ty == 11 && tx >= 10 && tx <= 14);
                bool trough = (ty == 4 && tx >= 3 && tx <= 6) || (ty == 12 && tx >= 11 && tx <= 14);

                Rgba32 col;
                if (inLagoon)
                    col = crest ? lagLight : trough ? mid : lagMid;
                else if (deepZone)
                    col = crest ? mid : trough ? deep.Darken(0.18f) : deep;
                else
                    col = crest ? light : trough ? deep : mid;

                buf.SetPixel(x, y, col);
            }
        }
    }

    private static void DrawCompassRosePixel(PixelBuffer buf, int cx, int cy)
    {
        var c = Rgba32.FromHex("dff6ff", 95);
        var d = Rgba32.FromHex("dff6ff", 55);
        for (int i = 0; i < 32; i++)
        {
            float a = MathF.Tau * i / 32f;
            buf.SetPixel(cx + (int)MathF.Round(MathF.Cos(a) * 10f), cy + (int)MathF.Round(MathF.Sin(a) * 10f), d);
        }

        buf.DrawLine(cx, cy - 9, cx, cy + 9, c);
        buf.DrawLine(cx - 9, cy, cx + 9, cy, c);
        buf.FillRect(cx - 1, cy - 1, 3, 3, c);
        // Little pixel "N" above the north tip.
        buf.DrawLine(cx - 1, cy - 15, cx - 1, cy - 12, c);
        buf.DrawLine(cx + 1, cy - 15, cx + 1, cy - 12, c);
        buf.SetPixel(cx, cy - 14, c);
    }

    private static void DrawMiniPixelIslet(PixelBuffer buf, int cx, int cy, int rx, int ry, int cliffH, Rgba32 top, Rgba32 cliff, bool isGreen)
    {
        var mask = new bool[VirtualWidth * VirtualHeight];
        for (int dy = -ry; dy <= ry; dy++)
            for (int dx = -rx; dx <= rx; dx++)
                if (dx * dx / (float)(rx * rx) + dy * dy / (float)(ry * ry) <= 1f)
                    mask[(cy + dy) * VirtualWidth + (cx + dx)] = true;

        DrawCoastHalo(buf, mask, cliffH, 5, 3, Rgba32.FromHex("42c9e0"), Foam);
        DrawPixelIsland(buf, mask, new PixelIslandStyle(
            cliffH, top, top.Lighten(0.22f), top.Darken(0.22f), top.Lighten(0.30f),
            cliff.Lighten(0.18f), cliff, cliff.Darken(0.28f)));

        if (isGreen)
        {
            DrawPixelTree(buf, cx - 6, cy - 8);
            DrawPixelTree(buf, cx + 1, cy - 6);
        }
        else
        {
            DrawPixelRock(buf, cx - 4, cy - 3);
            DrawPixelRock(buf, cx + 2, cy - 1);
        }
    }

    // ================================================================= Island rasterizer

    private static bool[] RasterMask(PixelBuffer buf, MapIslandId id, NVec size)
    {
        var mask = new bool[VirtualWidth * VirtualHeight];
        var poly = WorldMapLayout.SampleIsland(id, size, 52);
        buf.FillPolygonMask(poly, mask);
        return mask;
    }

    private static void DrawCoastHalo(PixelBuffer buf, bool[] mask, int cliffH, int shallowR, int foamR, Rgba32 shallow, Rgba32 foam)
    {
        int w = VirtualWidth, h = VirtualHeight;
        // Shallow halo with checkered dither edge.
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!mask[y * w + x]) continue;
                int by = Math.Min(h - 1, y + cliffH);
                if (y + 1 < h && mask[(y + 1) * w + x] && y % 2 == 0) continue;

                for (int dy = -shallowR / 2; dy <= shallowR / 2 + 2; dy++)
                {
                    int py = by + dy;
                    if ((uint)py >= (uint)h) continue;
                    for (int dx = -shallowR; dx <= shallowR; dx++)
                    {
                        int px = x + dx;
                        if ((uint)px >= (uint)w) continue;
                        float d = (dx * dx) / (float)(shallowR * shallowR) + (dy * dy) / (float)((shallowR * 0.6f) * (shallowR * 0.6f));
                        if (d <= 0.72f || (d <= 1.0f && ((px + py) & 1) == 0))
                            buf.SetPixel(px, py, shallow);
                    }
                }
            }
        }

        // Crisp pixel foam ring along the shoreline.
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!mask[y * w + x]) continue;
                bool edge = !MaskAt(mask, x - 1, y) || !MaskAt(mask, x + 1, y) || !MaskAt(mask, x, y - 1) || !MaskAt(mask, x, y + 1);
                if (!edge) continue;
                int by = Math.Min(h - 1, y + cliffH);
                for (int dy = -1; dy <= foamR / 2; dy++)
                    for (int dx = -foamR / 2; dx <= foamR / 2; dx++)
                        if (dx * dx + dy * dy <= (foamR * foamR) / 4 + 1)
                            buf.SetPixel(x + dx, by + dy, Foam);
            }
        }
    }

    private static void DrawPixelIsland(PixelBuffer buf, bool[] mask, PixelIslandStyle s)
    {
        int w = VirtualWidth, h = VirtualHeight;

        // 1. Extruded vertical south-facing cliff columns.
        for (int x = 0; x < w; x++)
        {
            for (int y = h - 2; y >= 0; y--)
            {
                if (!mask[y * w + x] || mask[(y + 1) * w + x]) continue;

                // Estimate slope for sunlit west vs shaded east cliff tone.
                bool dropLeft = !MaskAt(mask, x - 3, y + 1);
                bool dropRight = !MaskAt(mask, x + 3, y + 1);
                var cliffCol = dropLeft && !dropRight ? s.CliffLight
                    : dropRight && !dropLeft ? s.CliffDark
                    : s.CliffMid;

                bool crack = (x % 7 == 0) || (x % 13 == 4);
                bool magma = s.HasMagmaVeins && (x % 19 == 7 || x % 23 == 11);

                for (int d = 1; d <= s.CliffHeight; d++)
                {
                    int cy = y + d;
                    if (cy >= h) break;

                    Rgba32 col;
                    if (d <= 2) col = s.Lip;
                    else if (d == 3) col = Ink;
                    else if (d == s.CliffHeight) col = Ink;
                    else if (d >= s.CliffHeight - 2) col = cliffCol.Darken(0.32f);
                    else if (magma && d >= 5 && d <= s.CliffHeight - 3) col = d % 2 == 0 ? Rgba32.FromHex("ff961a") : Rgba32.FromHex("e04a14");
                    else if (crack && d >= 5 && d <= s.CliffHeight - 3) col = cliffCol.Darken(0.38f);
                    else col = (d % 4 == 0 && PixelBuffer.Hash(x, cy, 3) > 0.65f) ? cliffCol.Lighten(0.14f) : cliffCol;

                    buf.SetPixel(x, cy, col);
                }

                // Vertical side border ink on cliff edges.
                if (!MaskAt(mask, x - 1, y))
                    for (int d = 1; d <= s.CliffHeight; d++) buf.SetPixel(x - 1, y + d, Ink);
                if (!MaskAt(mask, x + 1, y))
                    for (int d = 1; d <= s.CliffHeight; d++) buf.SetPixel(x + 1, y + d, Ink);
            }
        }

        // 2. Textured tabletop top surface.
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!mask[y * w + x]) continue;
                bool border = !MaskAt(mask, x - 1, y) || !MaskAt(mask, x + 1, y) || !MaskAt(mask, x, y - 1) || !MaskAt(mask, x, y + 1);
                if (border)
                {
                    buf.SetPixel(x, y, Ink);
                    continue;
                }

                bool innerRim = !MaskAt(mask, x - 2, y) || !MaskAt(mask, x + 2, y) || !MaskAt(mask, x, y - 2) || !MaskAt(mask, x, y + 2);
                if (innerRim)
                {
                    buf.SetPixel(x, y, s.TopLight);
                    continue;
                }

                float n = PixelBuffer.Hash(x, y, 7);
                var col = s.TopBase;
                if (s.SandGrain)
                {
                    if (n > 0.90f) col = s.TopLight;
                    else if (n < 0.08f) col = s.TopDark;
                }
                else
                {
                    // Classic pixel tufts / pebbles every few pixels.
                    if (n > 0.93f) col = s.TopLight;
                    else if (n < 0.06f) col = s.TopDark;
                    if (x % 9 == 2 && y % 9 == 4 && n > 0.5f)
                    {
                        buf.SetPixel(x, y, s.TopDark);
                        buf.SetPixel(x + 1, y, s.TopDark);
                        continue;
                    }
                }

                buf.SetPixel(x, y, col);
            }
        }
    }

    private static bool MaskAt(bool[] mask, int x, int y) =>
        (uint)x < VirtualWidth && (uint)y < VirtualHeight && mask[y * VirtualWidth + x];

    // ================================================================= Biomes

    private static void DrawSwampIsland(PixelBuffer buf, bool[] mask, bool[] upperMask)
    {
        DrawPixelIsland(buf, mask, new PixelIslandStyle(
            CliffHeight: 12,
            TopBase: Rgba32.FromHex("56be36"),
            TopLight: Rgba32.FromHex("82e050"),
            TopDark: Rgba32.FromHex("3b9624"),
            Lip: Rgba32.FromHex("7ad444"),
            CliffLight: Rgba32.FromHex("da965a"),
            CliffMid: Rgba32.FromHex("b46e38"),
            CliffDark: Rgba32.FromHex("7f4822")));

        // Sunken toxic swamp pool (right/bottom-right of 1-1).
        const int px = 109, py = 169;
        buf.FillEllipse(px, py, 24, 17, Ink);
        buf.FillEllipse(px, py, 23, 16, Rgba32.FromHex("3a7022"));
        buf.FillEllipse(px, py + 1, 21, 14, Rgba32.FromHex("60b636"));
        buf.FillEllipse(px - 4, py - 2, 13, 7, Rgba32.FromHex("96df52"));
        // Two pixel lily pads.
        buf.FillEllipse(px - 10, py + 6, 3, 2, Rgba32.FromHex("398824"));
        buf.SetPixel(px - 8, py + 6, Rgba32.FromHex("60b636"));
        buf.FillEllipse(px + 9, py + 7, 3, 2, Rgba32.FromHex("398824"));
        buf.SetPixel(px + 11, py + 7, Rgba32.FromHex("60b636"));
        // Mini wooden dock extending into the pool.
        buf.FillRect(px - 29, py - 3, 11, 6, Ink);
        buf.FillRect(px - 28, py - 2, 9, 4, Rgba32.FromHex("b0743c"));
        for (int dx = 2; dx < 9; dx += 3) buf.DrawLine(px - 28 + dx, py - 2, px - 28 + dx, py + 1, Rgba32.FromHex("784a22"));
        // Three iconic purple pixel octopus tentacles.
        DrawPixelTentacle(buf, px - 2, py + 1, px - 7, py - 14);
        DrawPixelTentacle(buf, px + 6, py + 2, px + 11, py - 12);
        DrawPixelTentacle(buf, px + 1, py + 5, px + 4, py - 7);

        // Raised north-west terrace + ladder + mini fort + Gueule-Plante.
        DrawPixelIsland(buf, upperMask, new PixelIslandStyle(
            CliffHeight: 6,
            TopBase: Rgba32.FromHex("66c940"),
            TopLight: Rgba32.FromHex("92ea5d"),
            TopDark: Rgba32.FromHex("479e2d"),
            Lip: Rgba32.FromHex("94e860"),
            CliffLight: Rgba32.FromHex("cf8b50"),
            CliffMid: Rgba32.FromHex("a66634"),
            CliffDark: Rgba32.FromHex("73411e")));

        // Mini wooden ladder connecting the terrace to the lower grass.
        const int lx = 68, ly = 122;
        buf.FillRect(lx, ly, 6, 8, Ink);
        buf.DrawLine(lx + 1, ly, lx + 1, ly + 7, Rgba32.FromHex("cc8a4e"));
        buf.DrawLine(lx + 4, ly, lx + 4, ly + 7, Rgba32.FromHex("cc8a4e"));
        for (int ry = ly + 1; ry < ly + 7; ry += 2) buf.DrawLine(lx + 2, ry, lx + 3, ry, Rgba32.FromHex("ecc080"));

        // Stone fort & peeking Gueule-Plante.
        DrawPixelFort(buf, 49, 94);
        DrawPixelChomper(buf, 54, 88);

        // Dense SMW-style round pixel tree groves.
        (int x, int y)[] trees =
        [
            (37, 134), (47, 139), (32, 146), (41, 157), (35, 170),
            (49, 171), (42, 181), (58, 181), (72, 183),
            (99, 102), (110, 105), (120, 113), (105, 114),
        ];
        foreach (var (tx, ty) in trees) DrawPixelTree(buf, tx, ty);
    }

    private static void DrawBeachIsland(PixelBuffer buf, bool[] mask)
    {
        DrawPixelIsland(buf, mask, new PixelIslandStyle(
            CliffHeight: 6,
            TopBase: Rgba32.FromHex("f2d282"),
            TopLight: Rgba32.FromHex("fae6a8"),
            TopDark: Rgba32.FromHex("d8ae5d"),
            Lip: Rgba32.FromHex("fff0be"),
            CliffLight: Rgba32.FromHex("d99a54"),
            CliffMid: Rgba32.FromHex("b8783c"),
            CliffDark: Rgba32.FromHex("885426"),
            SandGrain: true));

        // Tiny bright oasis pond.
        buf.FillEllipse(164, 96, 9, 5, Ink);
        buf.FillEllipse(164, 96, 8, 4, Rgba32.FromHex("4fd0e4"));
        buf.DrawLine(160, 94, 164, 94, White);

        // Stepped mini pyramid.
        const int pyX = 224, pyY = 82;
        buf.FillRect(pyX - 7, pyY + 1, 15, 5, Ink);
        buf.FillRect(pyX - 6, pyY + 2, 13, 3, Rgba32.FromHex("cf9448"));
        buf.FillRect(pyX - 5, pyY - 2, 11, 4, Ink);
        buf.FillRect(pyX - 4, pyY - 1, 9, 2, Rgba32.FromHex("e2aa5a"));
        buf.FillRect(pyX - 3, pyY - 5, 7, 4, Ink);
        buf.FillRect(pyX - 2, pyY - 4, 5, 2, Rgba32.FromHex("f3c46e"));
        buf.FillRect(pyX - 1, pyY - 7, 3, 2, Rgba32.FromHex("ffd23f"));

        // Striped red-and-white parasol.
        const int ux = 212, uy = 95;
        buf.DrawLine(ux, uy + 2, ux, uy - 5, Ink);
        buf.FillRect(ux - 4, uy - 7, 9, 3, Ink);
        buf.FillRect(ux - 3, uy - 6, 2, 2, Rgba32.FromHex("e03030"));
        buf.FillRect(ux - 1, uy - 6, 3, 2, White);
        buf.FillRect(ux + 2, uy - 6, 2, 2, Rgba32.FromHex("e03030"));

        // Curved pixel palm trees.
        DrawPixelPalm(buf, 156, 78);
        DrawPixelPalm(buf, 174, 70);
        DrawPixelPalm(buf, 232, 98);

        // Mini TNT crate.
        DrawPixelTnt(buf, 208, 72);
    }

    private static void DrawVolcanoIsland(PixelBuffer buf, bool[] mask, bool[] calderaMask)
    {
        DrawPixelIsland(buf, mask, new PixelIslandStyle(
            CliffHeight: 13,
            TopBase: Rgba32.FromHex("5c2d2a"),
            TopLight: Rgba32.FromHex("783d36"),
            TopDark: Rgba32.FromHex("421f1e"),
            Lip: Rgba32.FromHex("8e4838"),
            CliffLight: Rgba32.FromHex("6f4842"),
            CliffMid: Rgba32.FromHex("4e3130"),
            CliffDark: Rgba32.FromHex("2e1b1c"),
            HasMagmaVeins: true));

        // Glowing basalt floor fissures.
        buf.DrawLine(242, 168, 256, 180, Rgba32.FromHex("e65014"));
        buf.DrawLine(256, 180, 252, 198, Rgba32.FromHex("ff9b1a"));
        buf.DrawLine(322, 166, 336, 178, Rgba32.FromHex("ff9b1a"));
        buf.DrawLine(336, 178, 330, 196, Rgba32.FromHex("e65014"));

        // Flattened 3/4 volcanic caldera mesa.
        DrawPixelIsland(buf, calderaMask, new PixelIslandStyle(
            CliffHeight: 14,
            TopBase: Rgba32.FromHex("542925"),
            TopLight: Rgba32.FromHex("803a28"),
            TopDark: Rgba32.FromHex("3b1b18"),
            Lip: Rgba32.FromHex("aa4c24"),
            CliffLight: Rgba32.FromHex("7c4a3c"),
            CliffMid: Rgba32.FromHex("52302d"),
            CliffDark: Rgba32.FromHex("2c1718"),
            HasMagmaVeins: true));

        // Wide elliptical bubbling lava crater.
        const int cx = 286, cy = 130;
        buf.FillEllipse(cx, cy, 24, 10, Ink);
        buf.FillEllipse(cx, cy, 23, 9, Rgba32.FromHex("8a180a"));
        buf.FillEllipse(cx, cy, 19, 7, Rgba32.FromHex("e64212"));
        buf.FillEllipse(cx - 1, cy, 12, 4, Rgba32.FromHex("ff9b1a"));
        buf.FillEllipse(cx - 2, cy, 6, 2, Rgba32.FromHex("fff2a0"));

        // Two pixel lava rivers cascading down toward the southern coast.
        DrawPixelLavaRiver(buf, [(cx - 10, cy + 7), (266, 151), (260, 168), (255, 192), (258, 208)]);
        DrawPixelLavaRiver(buf, [(cx + 10, cy + 7), (306, 151), (318, 168), (326, 189), (320, 205)]);

        // Volcanic boulders & TNT crates.
        DrawPixelRock(buf, 240, 182);
        DrawPixelRock(buf, 314, 194);
        DrawPixelRock(buf, 332, 150);
        DrawPixelTnt(buf, 258, 190);
        DrawPixelTnt(buf, 312, 180);
    }

    private static void DrawMysteryIsland(PixelBuffer buf, bool[] mask)
    {
        DrawPixelIsland(buf, mask, new PixelIslandStyle(
            CliffHeight: 14,
            TopBase: Rgba32.FromHex("514b6a"),
            TopLight: Rgba32.FromHex("686187"),
            TopDark: Rgba32.FromHex("3d3852"),
            Lip: Rgba32.FromHex("787098"),
            CliffLight: Rgba32.FromHex("5b5578"),
            CliffMid: Rgba32.FromHex("413b59"),
            CliffDark: Rgba32.FromHex("262238")));

        // Silhouette of a future Bomb-Cat factory (nod to docs/concept-art/01-world-map.jpg).
        var sil = Rgba32.FromHex("2d2840");
        buf.FillRect(392, 102, 27, 13, sil);
        buf.FillRect(395, 91, 5, 12, sil);
        buf.FillRect(408, 88, 6, 15, sil);
        // Little cat ears on the roof.
        buf.DrawLine(400, 101, 402, 97, sil); buf.DrawLine(402, 97, 404, 101, sil); buf.FillRect(401, 99, 3, 3, sil);
        buf.DrawLine(406, 101, 408, 97, sil); buf.DrawLine(408, 97, 410, 101, sil); buf.FillRect(407, 99, 3, 3, sil);
        var win = Rgba32.FromHex("ffd23f", 100);
        for (int i = 0; i < 4; i++) buf.FillRect(395 + i * 6, 106, 3, 3, win);

        // Dead gnarled pixel trees.
        DrawPixelDeadTree(buf, 376, 114);
        DrawPixelDeadTree(buf, 439, 124);
        DrawPixelDeadTree(buf, 424, 150);
    }

    // ================================================================= Continuous routes (NO DOTS)

    private static void DrawContinuousRoutes(
        PixelBuffer buf,
        NVec size,
        bool[] swampMask,
        bool[] beachMask,
        bool[] volcanoMask,
        bool[] mysteryMask,
        bool beachUnlocked,
        bool hellUnlocked)
    {
        const int samples = 96;
        Span<NVec> pts = stackalloc NVec[samples];
        Span<bool> onLand = stackalloc bool[samples];

        var roadInk = Ink;
        var roadEdgeOpen = Rgba32.FromHex("c7ae7a");
        var roadFillOpen = Rgba32.FromHex("f6e6b4");
        var roadEdgeLock = Rgba32.FromHex("635b57");
        var roadFillLock = Rgba32.FromHex("8d847c");

        var woodOpen = Rgba32.FromHex("b8783c");
        var woodOpenAlt = Rgba32.FromHex("d69656");
        var woodLock = Rgba32.FromHex("6c5848");
        var woodLockAlt = Rgba32.FromHex("846e5a");

        for (int seg = 0; seg < WorldMapLayout.RouteSegmentCount; seg++)
        {
            WorldMapLayout.SampleRoute(seg, size, pts);
            for (int i = 0; i < samples; i++)
            {
                int ix = Math.Clamp((int)MathF.Round(pts[i].X), 0, VirtualWidth - 1);
                int iy = Math.Clamp((int)MathF.Round(pts[i].Y), 0, VirtualHeight - 1);
                onLand[i] =
                    MaskAt(swampMask, ix, iy) ||
                    MaskAt(beachMask, ix, iy) ||
                    MaskAt(volcanoMask, ix, iy) ||
                    MaskAt(mysteryMask, ix, iy);
            }

            bool segUnlocked = seg == 0 ? beachUnlocked : seg == 1 ? hellUnlocked : false;
            var edgeCol = segUnlocked ? roadEdgeOpen : roadEdgeLock;
            var fillCol = segUnlocked ? roadFillOpen : roadFillLock;

            // Pass 1: sea bridges & stepping pillars behind road ends.
            for (int i = 0; i < samples - 1; i++)
            {
                if (onLand[i] && onLand[i + 1]) continue;
                int x0 = (int)MathF.Round(pts[i].X), y0 = (int)MathF.Round(pts[i].Y);
                int x1 = (int)MathF.Round(pts[i + 1].X), y1 = (int)MathF.Round(pts[i + 1].Y);

                if (seg == 0)
                {
                    if (i % 6 == 0)
                    {
                        buf.DrawLine(x0, y0, x0, y0 + 5, Ink);
                        buf.DrawLine(x0 + 1, y0, x0 + 1, y0 + 4, Rgba32.FromHex("784a22"));
                        buf.SetPixel(x0, y0 + 5, Foam);
                    }

                    buf.DrawThickLine(x0, y0, x1, y1, 3, Ink);
                    buf.DrawThickLine(x0, y0, x1, y1, 2, (i / 2) % 2 == 0 ? (segUnlocked ? woodOpen : woodLock) : (segUnlocked ? woodOpenAlt : woodLockAlt));
                }
                else if (seg == 1)
                {
                    if (i % 6 == 0)
                    {
                        buf.DrawLine(x0, y0, x0, y0 + 5, Ink);
                        buf.SetPixel(x0, y0 + 5, Foam);
                    }

                    buf.DrawThickLine(x0, y0, x1, y1, 3, Ink);
                    buf.DrawThickLine(x0, y0, x1, y1, 2, (i / 2) % 2 == 0 ? (segUnlocked ? Rgba32.FromHex("9c8678") : Rgba32.FromHex("5a4e4b")) : (segUnlocked ? Rgba32.FromHex("b59e8d") : Rgba32.FromHex("6e625e")));
                }
                else if (i % 8 == 3)
                {
                    // Broken misty stone pillars toward 3-1 (no dotted line!).
                    buf.FillEllipse(x0, y0 + 1, 3, 2, Ink);
                    buf.FillRect(x0 - 2, y0 - 1, 5, 3, Rgba32.FromHex("585272"));
                    buf.DrawLine(x0 - 2, y0 - 1, x0 + 2, y0 - 1, Rgba32.FromHex("837ba0"));
                }
            }

            // Pass 2: solid land road outline (clean unbroken border).
            for (int i = 0; i < samples - 1; i++)
            {
                if (!onLand[i] || !onLand[i + 1]) continue;
                buf.DrawThickLine(
                    (int)MathF.Round(pts[i].X), (int)MathF.Round(pts[i].Y),
                    (int)MathF.Round(pts[i + 1].X), (int)MathF.Round(pts[i + 1].Y),
                    4, roadInk);
            }

            // Pass 3: solid road edge tone.
            for (int i = 0; i < samples - 1; i++)
            {
                if (!onLand[i] || !onLand[i + 1]) continue;
                buf.DrawThickLine(
                    (int)MathF.Round(pts[i].X), (int)MathF.Round(pts[i].Y),
                    (int)MathF.Round(pts[i + 1].X), (int)MathF.Round(pts[i + 1].Y),
                    3, edgeCol);
            }

            // Pass 4: solid cream road center (zero dots!).
            for (int i = 0; i < samples - 1; i++)
            {
                if (!onLand[i] || !onLand[i + 1]) continue;
                buf.DrawThickLine(
                    (int)MathF.Round(pts[i].X), (int)MathF.Round(pts[i].Y),
                    (int)MathF.Round(pts[i + 1].X), (int)MathF.Round(pts[i + 1].Y),
                    2, fillCol);
            }
        }
    }

    // ================================================================= Inline pixel props

    private static void DrawPixelLavaRiver(PixelBuffer buf, ReadOnlySpan<(int X, int Y)> pts)
    {
        for (int i = 0; i < pts.Length - 1; i++)
            buf.DrawThickLine(pts[i].X, pts[i].Y, pts[i + 1].X, pts[i + 1].Y, 2, Ink);
        for (int i = 0; i < pts.Length - 1; i++)
            buf.DrawThickLine(pts[i].X, pts[i].Y, pts[i + 1].X, pts[i + 1].Y, 1, Rgba32.FromHex("e64212"));
        for (int i = 0; i < pts.Length - 1; i++)
            buf.DrawLine(pts[i].X, pts[i].Y, pts[i + 1].X, pts[i + 1].Y, Rgba32.FromHex("ffb428"));
    }

    private static void DrawPixelTentacle(PixelBuffer buf, int x0, int y0, int x1, int y1)
    {
        buf.DrawThickLine(x0, y0, x1, y1, 2, Ink);
        buf.DrawThickLine(x0, y0, x1, y1, 1, Rgba32.FromHex("9b5cc7"));
        buf.DrawLine(x0, y0, x1, y1, Rgba32.FromHex("be7ee8"));
        buf.SetPixel((x0 + x1) / 2, (y0 + y1) / 2, Rgba32.FromHex("f2b8ff"));
        buf.SetPixel(x1, y1, Rgba32.FromHex("f2b8ff"));
    }

    private static void DrawPixelTree(PixelBuffer buf, int x, int y)
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['K'] = Ink,
            ['G'] = Rgba32.FromHex("2c8020"),
            ['g'] = Rgba32.FromHex("42b432"),
            ['L'] = Rgba32.FromHex("82e050"),
            ['B'] = Rgba32.FromHex("784a22"),
        };
        ReadOnlySpan<string> rows =
        [
            "...KKKK...",
            "..KLLggK..",
            ".KLggLggK.",
            ".KggLgggK.",
            "KggGgggGgK",
            "KggggggggK",
            "KGGGGGGGGK",
            ".KKKBBKKK.",
            "...KBBK...",
            "...KKKK...",
        ];
        buf.DrawSpritePattern(x, y, rows, pal);
    }

    private static void DrawPixelPalm(PixelBuffer buf, int x, int y)
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['K'] = Ink,
            ['g'] = Rgba32.FromHex("54bc3c"),
            ['L'] = Rgba32.FromHex("90e45c"),
            ['B'] = Rgba32.FromHex("a8723f"),
            ['D'] = Rgba32.FromHex("6e4420"),
        };
        ReadOnlySpan<string> rows =
        [
            ".KK..KK..KK.",
            "KLLKKLLKKggK",
            ".KggKDDKggK.",
            "..K.KBBK.K..",
            "....KBBK....",
            "...KBBK.....",
            "...KBBK.....",
            "...KBBK.....",
            "..KBBBBK....",
            "..KKKKKK....",
        ];
        buf.DrawSpritePattern(x - 6, y - 9, rows, pal);
    }

    private static void DrawPixelFort(PixelBuffer buf, int x, int y)
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['K'] = Ink,
            ['S'] = Rgba32.FromHex("9c968a"),
            ['L'] = Rgba32.FromHex("bfb8ac"),
            ['D'] = Rgba32.FromHex("6e685e"),
        };
        ReadOnlySpan<string> rows =
        [
            "KKK..KKK..KKK",
            "KLK..KLK..KLK",
            "KSSKKSSSKKSSK",
            "KSSSSSSSSSSSK",
            "KSSDKKKKKDSSK",
            "KSSDKKKKKDSSK",
            "KSSDKKKKKDSSK",
            "KKKKKKKKKKKKK",
        ];
        buf.DrawSpritePattern(x, y, rows, pal);
    }

    private static void DrawPixelChomper(PixelBuffer buf, int x, int y)
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['K'] = Ink,
            ['G'] = Rgba32.FromHex("5dbb3f"),
            ['L'] = Rgba32.FromHex("9be862"),
            ['R'] = Rgba32.FromHex("d8243a"),
            ['W'] = White,
        };
        ReadOnlySpan<string> rows =
        [
            ".KKK.",
            "KLGGK",
            "KWRWK",
            "KGGGK",
            ".KGK.",
            ".KGK.",
        ];
        buf.DrawSpritePattern(x, y, rows, pal);
    }

    private static void DrawPixelTnt(PixelBuffer buf, int x, int y)
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['K'] = Ink,
            ['R'] = Rgba32.FromHex("d7262e"),
            ['C'] = Rgba32.FromHex("e8c488"),
        };
        ReadOnlySpan<string> rows =
        [
            "KKKKKK",
            "KRRRRK",
            "KCCCCK",
            "KRRRRK",
            "KKKKKK",
        ];
        buf.DrawSpritePattern(x, y, rows, pal);
    }

    private static void DrawPixelRock(PixelBuffer buf, int x, int y)
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['K'] = Ink,
            ['D'] = Rgba32.FromHex("3b2929"),
            ['M'] = Rgba32.FromHex("5d403d"),
            ['L'] = Rgba32.FromHex("825c54"),
        };
        ReadOnlySpan<string> rows =
        [
            "..KKK..",
            ".KLLMK.",
            "KLMMMDK",
            "KMMMMDK",
            "KKKKKKK",
        ];
        buf.DrawSpritePattern(x, y, rows, pal);
    }

    private static void DrawPixelDeadTree(PixelBuffer buf, int x, int y)
    {
        var c = Rgba32.FromHex("2c273d");
        buf.DrawLine(x, y, x, y - 8, c);
        buf.DrawLine(x, y - 4, x - 3, y - 7, c);
        buf.DrawLine(x, y - 5, x + 3, y - 8, c);
        buf.SetPixel(x - 1, y - 9, c);
        buf.SetPixel(x + 1, y - 9, c);
    }

    // ================================================================= Animated pixel sprites

    public static WorldMapPixelSprites BuildSprites() => new(
        EddyFrames: [BuildEddyFrame(hop: false), BuildEddyFrame(hop: true)],
        BossCatFrames: [BuildBossCatFrame(sparkAlt: false), BuildBossCatFrame(sparkAlt: true)],
        PadGold: BuildPad(Rgba32.FromHex("ffd23f"), Rgba32.FromHex("fff09e"), Rgba32.FromHex("b87b12")),
        PadRed: BuildPad(Rgba32.FromHex("ff7828"), Rgba32.FromHex("ffbf69"), Rgba32.FromHex("9e3410")),
        PadLocked: BuildPad(Rgba32.FromHex("787074"), Rgba32.FromHex("9c9498"), Rgba32.FromHex("453f42")),
        PadMystery: BuildPad(Rgba32.FromHex("8e88a6"), Rgba32.FromHex("b8b2cf"), Rgba32.FromHex("4d4864")),
        FlagGold: [BuildFlag(Rgba32.FromHex("ffd23f"), Rgba32.FromHex("d69610"), false), BuildFlag(Rgba32.FromHex("ffd23f"), Rgba32.FromHex("d69610"), true)],
        FlagRed: [BuildFlag(Rgba32.FromHex("e83232"), Rgba32.FromHex("a01b1b"), false), BuildFlag(Rgba32.FromHex("e83232"), Rgba32.FromHex("a01b1b"), true)],
        Padlock: BuildPadlock(),
        Cloud: BuildCloud(),
        IconTaco: BuildIconTaco(),
        IconDefuse: BuildIconDefuse(),
        IconKitten: BuildIconKitten());

    private static ImageTexture BuildEddyFrame(bool hop)
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['H'] = Rgba32.FromHex("e5b737"),
            ['h'] = Rgba32.FromHex("fff09e"),
            ['N'] = Rgba32.FromHex("f4ecd6"),
            ['S'] = Rgba32.FromHex("f6cf9e"),
            ['P'] = Rgba32.FromHex("ee8a84"),
            ['W'] = White,
            ['K'] = Ink,
            ['T'] = Rgba32.FromHex("7b3fa0"),
            ['t'] = Rgba32.FromHex("5a2c78"),
            ['G'] = Rgba32.FromHex("ffd23f"),
            ['L'] = Rgba32.FromHex("9a6332"),
            ['B'] = Rgba32.FromHex("7a4a24"),
            ['F'] = Rgba32.FromHex("e8dcc2"),
            ['b'] = Rgba32.FromHex("8c5a2b"),
        };
        ReadOnlySpan<string> rows0 =
        [
            "N.............N.",
            "NN..hhhhhH...NN.",
            ".NN.hHHHHH..NN..",
            "..HHHHHHHHHHH...",
            "..HHSSSSSSSHH.bb",
            "..SSKWKSSKWKSbbb",
            "..SSKKKSSKKKSbb.",
            "..SSPSSSSSSPSb..",
            "...SSSKKKSSSbb..",
            "...TTTTTTTTTb...",
            "..tTTTTTTTTTt...",
            "..LLLLGGGLLLL...",
            "...TTTTTTTTT....",
            "...tTT...TTt....",
            "...FFF...FFF....",
            "...BBB...BBB....",
            "...BBB...BBB....",
        ];
        ReadOnlySpan<string> rows1 =
        [
            "N.............N.",
            "NN..hhhhhH...NN.",
            ".NN.hHHHHH..NN..",
            "..HHHHHHHHHHH.bb",
            "..HHSSSSSSSHHbbb",
            "..SSKWKSSKWKSbb.",
            "..SSKKKSSKKKSb..",
            "..SSPSSSSSSPSb..",
            "...SSSKKKSSSbb..",
            "...TTTTTTTTTb...",
            "..tTTTTTTTTTt...",
            "..LLLLGGGLLLL...",
            "...TTTTTTTTT....",
            "..tTT....TTt....",
            "..FFF....FFF....",
            "..BBB....BBB....",
            "................",
        ];
        var buf = new PixelBuffer(18, 19);
        buf.DrawSpritePattern(1, 1, hop ? rows1 : rows0, pal);
        buf.ApplyOutline(Ink);
        return ToTexture(buf);
    }

    private static ImageTexture BuildBossCatFrame(bool sparkAlt)
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['P'] = Rgba32.FromHex("7a5cc4"),
            ['p'] = Rgba32.FromHex("5a3f9a"),
            ['L'] = Rgba32.FromHex("ad99e0"),
            ['W'] = White,
            ['K'] = Ink,
            ['R'] = Rgba32.FromHex("e03030"),
            ['F'] = Rgba32.FromHex("d9b98a"),
            ['Y'] = Rgba32.FromHex("fff2a0"),
            ['O'] = Rgba32.FromHex("ff7b1c"),
        };
        ReadOnlySpan<string> rows0 =
        [
            ".......O.Y......",
            "......YOOOY.....",
            ".......F........",
            "..PP...F...PP...",
            "..PPP.PPP.PPP...",
            ".PPLPPPPPPPPPP..",
            ".PPPPPPPPPPPPP..",
            ".PPWWPPPPPPWWP..",
            ".PPWKPPPPPPWKP..",
            ".PPPPPPPPPPPPP..",
            ".RRRRRRRRRRRRR..",
            ".pPPPPPPPPPPPp..",
            "..pPPPPPPPPPp...",
            "...pPP...PPp....",
        ];
        ReadOnlySpan<string> rows1 =
        [
            "......Y.O.Y.....",
            ".......OOO......",
            ".......F........",
            "..PP...F...PP...",
            "..PPP.PPP.PPP...",
            ".PPLPPPPPPPPPP..",
            ".PPPPPPPPPPPPP..",
            ".PPWWPPPPPPWWP..",
            ".PPKWPPPPPPKWP..",
            ".PPPPPPPPPPPPP..",
            ".RRRRRRRRRRRRR..",
            ".pPPPPPPPPPPPp..",
            "..pPPPPPPPPPp...",
            "...pPP...PPp....",
        ];
        var buf = new PixelBuffer(17, 16);
        buf.DrawSpritePattern(1, 1, sparkAlt ? rows1 : rows0, pal);
        buf.ApplyOutline(Ink);
        return ToTexture(buf);
    }

    private static ImageTexture BuildPad(Rgba32 top, Rgba32 hi, Rgba32 side)
    {
        var buf = new PixelBuffer(24, 15);
        buf.FillEllipse(12, 9, 10, 5, Ink);
        buf.FillEllipse(12, 8, 9, 4, side);
        buf.FillEllipse(12, 6, 10, 5, Ink);
        buf.FillEllipse(12, 6, 9, 4, top);
        buf.FillEllipse(11, 5, 6, 2, hi);
        return ToTexture(buf);
    }

    private static ImageTexture BuildFlag(Rgba32 fill, Rgba32 shade, bool waveAlt)
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['P'] = Rgba32.FromHex("8c5a2b"),
            ['G'] = Rgba32.FromHex("ffd23f"),
            ['F'] = fill,
            ['S'] = shade,
        };
        ReadOnlySpan<string> rows0 =
        [
            ".G..........",
            ".PFF........",
            ".PFFFFF.....",
            ".PFFFFFFF...",
            ".PSSSSSS....",
            ".PSSS.......",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
        ];
        ReadOnlySpan<string> rows1 =
        [
            ".G..........",
            ".PFFFF......",
            ".PFFFFFFF...",
            ".PSSSSFFFF..",
            ".PSSSSSS....",
            ".PS.........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
            ".P..........",
        ];
        var buf = new PixelBuffer(14, 18);
        buf.DrawSpritePattern(1, 1, waveAlt ? rows1 : rows0, pal);
        buf.ApplyOutline(Ink);
        return ToTexture(buf);
    }

    private static ImageTexture BuildPadlock()
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['M'] = Rgba32.FromHex("c8ccd4"),
            ['D'] = Rgba32.FromHex("888c96"),
            ['K'] = Ink,
        };
        ReadOnlySpan<string> rows =
        [
            "..MMMM..",
            ".M....M.",
            ".M....M.",
            "MMMMMMMM",
            "MDMMMMDM",
            "MDMKKMDM",
            "MDMKKMDM",
            "MDDDDDDM",
        ];
        var buf = new PixelBuffer(10, 10);
        buf.DrawSpritePattern(1, 1, rows, pal);
        buf.ApplyOutline(Ink);
        return ToTexture(buf);
    }

    private static ImageTexture BuildCloud()
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['W'] = Rgba32.FromHex("f8f5ff"),
            ['L'] = Rgba32.FromHex("dfd8f2"),
            ['S'] = Rgba32.FromHex("b6aed0"),
        };
        ReadOnlySpan<string> rows =
        [
            "..........WWWWWW............",
            "........WWWWWWWWWW..........",
            "...WWWWWWWWWWWWWWWWWW.......",
            "..WWWWWWWWWWWWWWWWWWWWWW....",
            ".WWWWWWWWWWWWWWWWWWWWWWWW...",
            "WWWWWWWWWWWWWWWWWWWWWWWWWW..",
            "WWLLLLWWWWWWLLLLWWWWWWLLLLW.",
            "LLLLLLLLLLLLLLLLLLLLLLLLLLL.",
            ".SSSSSSSSSSSSSSSSSSSSSSSSS..",
            "...SSSSSSS...SSSSS...SSSS...",
        ];
        var buf = new PixelBuffer(30, 12);
        buf.DrawSpritePattern(1, 1, rows, pal);
        buf.ApplyOutline(Rgba32.FromHex("4b4466"));
        return ToTexture(buf);
    }

    private static ImageTexture BuildIconTaco()
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['Y'] = Rgba32.FromHex("f2b84b"),
            ['L'] = Rgba32.FromHex("ffd86b"),
            ['G'] = Rgba32.FromHex("6cc644"),
            ['R'] = Rgba32.FromHex("d83a2e"),
        };
        ReadOnlySpan<string> rows =
        [
            "..GGGGGR..",
            ".GLLLLLLG.",
            "LYYYYYYYYL",
            "YYYYYYYYYY",
            "YYYYYYYYYY",
        ];
        var buf = new PixelBuffer(12, 7);
        buf.DrawSpritePattern(1, 1, rows, pal);
        buf.ApplyOutline(Ink);
        return ToTexture(buf);
    }

    private static ImageTexture BuildIconDefuse()
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['M'] = Rgba32.FromHex("d0d4dc"),
            ['R'] = Rgba32.FromHex("e03030"),
        };
        ReadOnlySpan<string> rows =
        [
            "..M..M..",
            "..M..M..",
            "...MM...",
            "..R..R..",
            ".R....R.",
            "RR....RR",
        ];
        var buf = new PixelBuffer(10, 8);
        buf.DrawSpritePattern(1, 1, rows, pal);
        buf.ApplyOutline(Ink);
        return ToTexture(buf);
    }

    private static ImageTexture BuildIconKitten()
    {
        var pal = new Dictionary<char, Rgba32>
        {
            ['G'] = Rgba32.FromHex("ffd23f"),
            ['L'] = Rgba32.FromHex("fff09e"),
            ['K'] = Ink,
        };
        ReadOnlySpan<string> rows =
        [
            "G.....G",
            "GG...GG",
            "GGLGGGL",
            "GKGGGKG",
            "GGGGGGG",
            ".GGGGG.",
        ];
        var buf = new PixelBuffer(9, 8);
        buf.DrawSpritePattern(1, 1, rows, pal);
        buf.ApplyOutline(Ink);
        return ToTexture(buf);
    }

    private static ImageTexture ToTexture(PixelBuffer buf)
    {
        var img = Image.CreateFromData(buf.Width, buf.Height, false, Image.Format.Rgba8, buf.Bytes);
        return ImageTexture.CreateFromImage(img);
    }
}
