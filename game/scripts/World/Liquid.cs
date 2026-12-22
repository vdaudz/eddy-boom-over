using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Splash colours of the pits of each theme: acid, lava or sea.</summary>
public static class Liquid
{
    public static (Color Surface, Color Foam) Of(LevelTheme theme) => theme switch
    {
        LevelTheme.Hell => (Palette.LavaSurface, Palette.LavaCore),
        LevelTheme.Beach => (SeaNode.Surface, SeaNode.Foam),
        _ => (Palette.Acid, Palette.AcidFoam),
    };
}
