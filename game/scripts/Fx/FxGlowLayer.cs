using Godot;

namespace EddyBoomOver.Game.Fx;

/// <summary>Additive pass of <see cref="FxSystem"/>: sparks, embers and halos (spec 007).</summary>
public partial class FxGlowLayer : Node2D
{
    private readonly FxSystem _fx;

    public FxGlowLayer(FxSystem fx)
    {
        _fx = fx;
        Name = "Glow";
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
    }

    public override void _Draw() => _fx.DrawAdditive(this);
}
