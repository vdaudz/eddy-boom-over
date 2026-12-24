using Godot;

namespace EddyBoomOver.Game.Render;

/// <summary>Flat colors in the Exploding Kittens spirit: thick black ink + bold fills.</summary>
public static class Palette
{
    public static readonly Color Ink = new("231c17");
    public static readonly Color White = new("fffdf5");
    public static readonly Color Skin = new("f3c89b");
    public static readonly Color Tunic = new("7b3fa0");
    public static readonly Color TunicDark = new("5a2c78");
    public static readonly Color Pants = new("3d4f8f");
    public static readonly Color Boots = new("7a4a24");
    public static readonly Color Leather = new("9a6332");
    public static readonly Color Helmet = new("e5b737");
    public static readonly Color HelmetDark = new("b9891f");
    public static readonly Color Horn = new("f4ecd6");
    public static readonly Color Bat = new("8c5a2b");
    public static readonly Color BatDark = new("5e3a19");
    public static readonly Color Metal = new("b8bcc4");

    public static readonly Color CatPurple = new("7a5cc4");
    public static readonly Color CatPurpleDark = new("5a3f9a");
    public static readonly Color CatEye = new("ffe14d");
    public static readonly Color Fuse = new("d9b98a");
    public static readonly Color Spark = new("ffd23f");
    public static readonly Color SparkHot = new("ff7b1c");

    public static readonly Color Plant = new("5dbb3f");
    public static readonly Color PlantDark = new("3c8a2a");
    public static readonly Color PlantLip = new("93dc5c");
    public static readonly Color PlantTongue = new("ee3b34");
    public static readonly Color PlantSoil = new("5f3f27");
    public static readonly Color Mouth = new("b8233a");

    public static readonly Color Stone = new("8d877b");
    public static readonly Color StoneDark = new("6c665c");
    public static readonly Color StoneLight = new("a8a294");
    public static readonly Color Moss = new("6fae3c");
    public static readonly Color MossDark = new("4f8a2a");
    public static readonly Color Wood = new("a8723f");
    public static readonly Color WoodDark = new("7a4f28");
    public static readonly Color Rope = new("c9a46a");

    public static readonly Color Acid = new("8be04e");
    public static readonly Color AcidDeep = new("4fae2a");
    public static readonly Color AcidFoam = new("d6ff9e");

    public static readonly Color Octopus = new("9b5cc7");
    public static readonly Color OctopusDark = new("6e3a96");

    public static readonly Color Gold = new("ffd23f");
    public static readonly Color GoldDark = new("e09b12");
    public static readonly Color Taco = new("f2b84b");
    public static readonly Color Lettuce = new("6cc644");
    public static readonly Color TntRed = new("d7262e");
    public static readonly Color Crate = new("b5713a");
    public static readonly Color CrateDark = new("7e4a22");
    public static readonly Color Heart = new("e8433a");
    public static readonly Color Explosion = new("ffb22e");
    public static readonly Color ExplosionCore = new("fff2a8");
    public static readonly Color Smoke = new("6b6b6b");
    public static readonly Color SmokeDark = new("3d3a38");
    public static readonly Color Fire = new("ff6a1a");
    public static readonly Color FireDeep = new("d6331c");
    public static readonly Color Dust = new("d9cdb0");
    public static readonly Color CatBelly = new("a48be0");
    public static readonly Color Pink = new("f08fb4");
    public static readonly Color Water = new("9be3ff");
    public static readonly Color Sucker = new("e6b8f2");

    // --- Spec 008: Swamp atmosphere, terrain, foliage & water ---
    public static readonly Color SkyTop = new("9ab9ad");
    public static readonly Color SkyMid = new("b8cec0");
    public static readonly Color SkyHorizon = new("cdd9c5");
    public static readonly Color Mist = new("d7e4d3");
    public static readonly Color Steam = new("d4f2b8");

    public static readonly Color HillFar = new("87a698");
    public static readonly Color HillMid = new("6c8d7b");
    public static readonly Color TreeMid = new("526f5a");
    public static readonly Color TreeMidDark = new("3d5746");
    public static readonly Color TreeNearBark = new("574331");
    public static readonly Color TreeNearBarkDark = new("3b2c1f");
    public static readonly Color TreeNearBarkLight = new("765c44");
    public static readonly Color TreeNearCanopy = new("475d39");
    public static readonly Color TreeNearCanopyDark = new("2f4126");
    public static readonly Color TreeNearCanopyLight = new("657e4a");
    public static readonly Color SpanishMoss = new("7d924e");
    public static readonly Color SpanishMossDark = new("546831");
    public static readonly Color ForegroundSilhouette = new("182018");

    public static readonly Color StonePath = new("cbbda0");
    public static readonly Color StonePathEdge = new("a89a7e");
    public static readonly Color StoneWarm = new("948977");
    public static readonly Color StoneCool = new("7d7b74");
    public static readonly Color StoneDeep = new("524d46");
    public static readonly Color Mortar = new("2b2722");
    public static readonly Color MossLush = new("6c8f32");
    public static readonly Color MossHighlight = new("99b848");
    public static readonly Color MossDeep = new("425e1e");
    public static readonly Color RootBark = new("4c3726");
    public static readonly Color RootBarkLight = new("6d5139");

    public static readonly Color SwampSurface = new("96d852");
    public static readonly Color SwampMid = new("5ca139");
    public static readonly Color SwampDeep = new("275224");
    public static readonly Color SwampShimmer = new("d9f8a6");
    public static readonly Color SwampSunken = new("2d4f25");

    // --- Spec 009: Character organic polish ---
    public static readonly Color Hair = new("7a4927");
    public static readonly Color HairDark = new("4f2d16");
    public static readonly Color SkinBlush = new("e58e7c");
    public static readonly Color SkinShade = new("d69d72");
    public static readonly Color FurTrim = new("e8dcc2");
    public static readonly Color FurTrimShade = new("bda986");
    public static readonly Color HornShade = new("c8b893");
    public static readonly Color CatFur = new("6c509e");
    public static readonly Color CatFurDark = new("4b3573");
    public static readonly Color CatFurLight = new("8b70be");
    public static readonly Color FuseCap = new("3d3b45");
    public static readonly Color Slime = new("b8f06a");

    // --- Spec 010: Painterly ink hierarchy, 2.5D walkway, lavender cat & leaf clusters ---
    public static readonly Color InkSoft = new("3d332a");
    public static readonly Color GoldInk = new("915614");
    public static readonly Color GoldGlow = new("fff09e");
    public static readonly Color WalkwayTop = new("d8ccb0");
    public static readonly Color WalkwayMid = new("bfb191");
    public static readonly Color WalkwayShadow = new("8b7d63");
    public static readonly Color CatLavender = new("8770c4");
    public static readonly Color CatLavenderDark = new("5f4999");
    public static readonly Color CatLavenderLight = new("ad99e0");
    public static readonly Color LeafSun = new("7c984c");
    public static readonly Color LeafMid = new("55733b");
    public static readonly Color LeafDeep = new("354c29");

    // --- Spec 012/013/014: Hell theme, BuffCat abs & Supreme Boss Cat ---
    public static readonly Color HellSkyTop = new("2b0f1b");
    public static readonly Color HellSkyMid = new("6b1e1a");
    public static readonly Color HellSkyHorizon = new("e05d22");
    public static readonly Color HellRock = new("4f3636");
    public static readonly Color HellRockDark = new("2c1b1d");
    public static readonly Color HellRockLight = new("734e47");
    public static readonly Color HellWalkwayTop = new("875341");
    public static readonly Color HellWalkwayMid = new("63382c");
    public static readonly Color HellWalkwayShadow = new("3d1e1b");
    public static readonly Color LavaCore = new("fff4a8");
    public static readonly Color LavaSurface = new("ff9b1a");
    public static readonly Color LavaMid = new("e64212");
    public static readonly Color LavaDeep = new("7d1208");
    public static readonly Color EmberGlow = new("ffbe3d");
    public static readonly Color AshMist = new("57322d");
    public static readonly Color BuffFur = new("d96b2b");
    public static readonly Color BuffFurDark = new("9e4216");
    public static readonly Color BuffFurLight = new("f29a57");
    public static readonly Color BuffAbsHighlight = new("ffd1a3");
    public static readonly Color BuffBelt = new("f0c430");
    public static readonly Color LaserRed = new("ff2436");
    public static readonly Color LaserCore = new("fff0f0");
    public static readonly Color DefuseGreen = new("39d353");
    public static readonly Color DefuseGreenBright = new("8aff80");
}
