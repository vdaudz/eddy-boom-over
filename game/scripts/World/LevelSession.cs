using EddyBoomOver.Core.Level;
using Godot;

namespace EddyBoomOver.Game.World;

/// <summary>Level being played; survives scene reloads (spec 014, BL-05).</summary>
public static class LevelSession
{
    private static string? _current;

    public static string Current => _current ??= LevelCatalog.Select(OS.GetCmdlineUserArgs());

    public static void Advance() => _current = LevelCatalog.Next(Current);
}
