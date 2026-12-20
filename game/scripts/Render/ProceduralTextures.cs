using Godot;

namespace EddyBoomOver.Game.Render;

/// <summary>
/// Cached 100% procedural textures generated in C# (no external image assets).
/// Spec 008: mist puffs, subtle ink-green vignette, and tileable paper grain.
/// </summary>
public static class ProceduralTextures
{
    private static Texture2D? _mistPuff;
    private static Texture2D? _vignette;
    private static Texture2D? _paperGrain;

    /// <summary>Soft radial cloud texture used for valley mist and toxic steam plumes.</summary>
    public static Texture2D MistPuff => _mistPuff ??= new GradientTexture2D
    {
        Width = 128,
        Height = 128,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1f, 0.5f),
        Gradient = new Gradient
        {
            Offsets = [0f, 0.35f, 0.72f, 1f],
            Colors =
            [
                new Color(1f, 1f, 1f, 0.78f),
                new Color(1f, 1f, 1f, 0.44f),
                new Color(1f, 1f, 1f, 0.14f),
                new Color(1f, 1f, 1f, 0f),
            ],
        },
    };

    /// <summary>256x144 illustrated frame vignette: transparent center, subtle ink-green corners (alpha &lt;= 0.24).</summary>
    public static Texture2D Vignette => _vignette ??= BuildVignette();

    /// <summary>128x128 tileable subtle watercolor paper grain texture.</summary>
    public static Texture2D PaperGrain => _paperGrain ??= BuildPaperGrain();

    private static Texture2D BuildVignette()
    {
        const int w = 256;
        const int h = 144;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        var tint = new Color("161d14");

        for (int y = 0; y < h; y++)
        {
            float ny = (y / (float)(h - 1)) * 2f - 1f;
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (float)(w - 1)) * 2f - 1f;
                float dist = MathF.Sqrt(nx * nx * 0.78f + ny * ny * 1.05f);
                float t = Mathf.Clamp((dist - 0.58f) / 0.72f, 0f, 1f);
                float a = t * t * 0.24f;
                img.SetPixel(x, y, new Color(tint.R, tint.G, tint.B, a));
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static Texture2D BuildPaperGrain()
    {
        const int size = 128;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fine = Toon.Hash(x * 37 + y * 913, 17);
                float fiberH = Toon.Hash((x / 3) * 19 + y * 211, 29);
                float fiberV = Toon.Hash(x * 131 + (y / 3) * 43, 47);
                float v = fine * 0.6f + fiberH * 0.2f + fiberV * 0.2f;
                float lum = 0.72f + v * 0.28f;
                float a = 0.35f + MathF.Abs(v - 0.5f) * 1.3f;
                img.SetPixel(x, y, new Color(lum, lum * 0.98f, lum * 0.93f, Mathf.Clamp(a, 0f, 1f)));
            }
        }

        return ImageTexture.CreateFromImage(img);
    }
}
