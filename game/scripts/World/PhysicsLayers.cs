namespace EddyBoomOver.Game.World;

/// <summary>Physics layer numbers (1-based, as in project.godot layer_names).</summary>
public static class PhysicsLayers
{
    public const int World = 1;
    public const int Player = 2;
    public const int OneWay = 3;
    public const int Enemies = 4;

    public static uint Bit(int layer) => 1u << (layer - 1);
}
