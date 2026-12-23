using EddyBoomOver.Core.Fx;

namespace EddyBoomOver.Core.Tests.Fx;

public class MaterialTextureTests
{
    public static TheoryData<CharacterMaterial> All => new(Enum.GetValues<CharacterMaterial>());

    [Theory, MemberData(nameof(All))]
    public void CP01_Material_is_deterministic_bright_and_moderately_contrasted(CharacterMaterial material)
    {
        var a = MaterialTexture.Build(material);
        var b = MaterialTexture.Build(material);
        Assert.Equal(MaterialTexture.Size * MaterialTexture.Size, a.Length);
        Assert.Equal(a, b);
        Assert.All(a, v => Assert.InRange(v, 0f, 1f));
        Assert.InRange(a.Max() - a.Min(), 0.1f, 0.75f);
        Assert.True(a.Average() >= 0.7f, $"mean={a.Average()}");
    }

    [Theory, MemberData(nameof(All))]
    public void CP02_Material_tiles_without_a_visible_seam(CharacterMaterial material)
    {
        const int n = MaterialTexture.Size;
        var t = MaterialTexture.Build(material);
        double insideX = 0, insideY = 0, seamX = 0, seamY = 0;
        for (int i = 0; i < n; i++)
        {
            seamX += Math.Abs(t[i * n] - t[i * n + n - 1]);
            seamY += Math.Abs(t[i] - t[(n - 1) * n + i]);
            for (int j = 1; j < n; j++)
            {
                insideX += Math.Abs(t[i * n + j] - t[i * n + j - 1]);
                insideY += Math.Abs(t[j * n + i] - t[(j - 1) * n + i]);
            }
        }

        // Average step across the seam vs. average step between neighbours inside the tile.
        Assert.True(seamX <= insideX / (n - 1) * 2.2 + 0.4, $"seamX={seamX / n:0.0000} inside={insideX / (n - 1) / n:0.0000}");
        Assert.True(seamY <= insideY / (n - 1) * 2.2 + 0.4, $"seamY={seamY / n:0.0000} inside={insideY / (n - 1) / n:0.0000}");
    }
}
