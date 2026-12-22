using EddyBoomOver.Core.Fx;
using Godot;

namespace EddyBoomOver.Game.Render;

/// <summary>
/// Cached GLSL ShaderMaterials for painterly surfaces and toxic swamp water (spec 010).
/// Automatically returns null in Low FX quality (Raspberry Pi).
/// </summary>
public static class ProceduralMaterials
{
    private static Shader? _surfaceShader;
    private static Shader? _waterShader;
    private static ShaderMaterial? _stone;
    private static ShaderMaterial? _foliage;
    private static ShaderMaterial? _backdrop;
    private static ShaderMaterial? _wood;
    private static ShaderMaterial? _water;
    private static ShaderMaterial? _lava;

    public static PainterlyStyle CurrentStyle =>
        PainterlyStyle.From(FxQuality.Select(OS.GetCmdlineUserArgs(), Engine.GetArchitectureName()));

    public static ShaderMaterial? Stone()
    {
        var style = CurrentStyle;
        if (style.ShaderGrainStrength <= 0f) return null;
        return _stone ??= MakeSurface(style.ShaderGrainStrength, 0.015f, 0.06f);
    }

    public static ShaderMaterial? Foliage()
    {
        var style = CurrentStyle;
        if (style.ShaderGrainStrength <= 0f) return null;
        return _foliage ??= MakeSurface(style.ShaderGrainStrength * 0.85f, 0.013f, 0.05f);
    }

    public static ShaderMaterial? Backdrop()
    {
        var style = CurrentStyle;
        if (style.ShaderGrainStrength <= 0f) return null;
        return _backdrop ??= MakeSurface(style.ShaderGrainStrength * 0.58f, 0.007f, 0.035f);
    }

    public static ShaderMaterial? Wood()
    {
        var style = CurrentStyle;
        if (style.ShaderGrainStrength <= 0f) return null;
        return _wood ??= MakeSurface(style.ShaderGrainStrength * 0.78f, 0.022f, 0.07f);
    }

    public static ShaderMaterial? SwampWater()
    {
        var style = CurrentStyle;
        if (!style.WaterShaderEnabled) return null;
        _waterShader ??= ResourceLoader.Load<Shader>("res://shaders/swamp_water.gdshader");
        if (_waterShader is null) return null;
        return _water ??= new ShaderMaterial { Shader = _waterShader };
    }

    public static ShaderMaterial? LavaWater()
    {
        var style = CurrentStyle;
        if (!style.WaterShaderEnabled) return null;
        _waterShader ??= ResourceLoader.Load<Shader>("res://shaders/swamp_water.gdshader");
        if (_waterShader is null) return null;
        if (_lava is not null) return _lava;
        _lava = new ShaderMaterial { Shader = _waterShader };
        _lava.SetShaderParameter("glow_color", new Vector3(1.0f, 0.72f, 0.22f));
        _lava.SetShaderParameter("caustic_strength", 0.24f);
        _lava.SetShaderParameter("flow_speed", 0.65f);
        return _lava;
    }

    private static ShaderMaterial? MakeSurface(float grainStrength, float washScale, float warmShift)
    {
        _surfaceShader ??= ResourceLoader.Load<Shader>("res://shaders/painterly_surface.gdshader");
        if (_surfaceShader is null) return null;
        var mat = new ShaderMaterial { Shader = _surfaceShader };
        mat.SetShaderParameter("grain_strength", grainStrength);
        mat.SetShaderParameter("wash_scale", washScale);
        mat.SetShaderParameter("warm_shift", warmShift);
        return mat;
    }
}
