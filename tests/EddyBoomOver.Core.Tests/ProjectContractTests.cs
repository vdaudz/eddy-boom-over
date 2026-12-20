namespace EddyBoomOver.Core.Tests;

/// <summary>IP-06: the Godot project stays Raspberry Pi friendly and exportable.</summary>
public class ProjectContractTests
{
    private static string RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "global.json"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine([dir!.FullName, .. parts]));
    }

    [Fact]
    public void IP06_Uses_the_compatibility_renderer()
    {
        var project = RepoFile("game", "project.godot");
        Assert.Contains("renderer/rendering_method=\"gl_compatibility\"", project);
        Assert.Contains("renderer/rendering_method.mobile=\"gl_compatibility\"", project);
    }

    [Fact]
    public void IP06_Has_windows_and_linux_arm64_export_presets()
    {
        var presets = RepoFile("game", "export_presets.cfg");
        Assert.Contains("platform=\"Windows Desktop\"", presets);
        Assert.Contains("binary_format/architecture=\"x86_64\"", presets);
        Assert.Contains("platform=\"Linux\"", presets);
        Assert.Contains("binary_format/architecture=\"arm64\"", presets);
    }

    [Fact]
    public void IP06_Godot_project_targets_net10()
    {
        var csproj = RepoFile("game", "EddyBoomOver.csproj");
        Assert.Contains("<TargetFramework>net10.0</TargetFramework>", csproj);
    }

    [Fact]
    public void PF01_Physics_interpolation_is_enabled()
    {
        var project = RepoFile("game", "project.godot");
        Assert.Contains("common/physics_interpolation=true", project);
    }

    [Fact]
    public void PF12_Physics_jitter_fix_is_disabled_with_interpolation()
    {
        // Godot : « physics_jitter_fix doit valoir 0 quand l'interpolation physique est active ».
        var project = RepoFile("game", "project.godot");
        Assert.Contains("common/physics_jitter_fix=0.0", project);
    }
}
