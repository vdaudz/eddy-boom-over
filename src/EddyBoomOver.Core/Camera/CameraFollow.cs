using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Camera;

/// <summary>Smooth, wide "Rayman-like" camera (VS-07, VS-08).</summary>
public sealed class CameraFollow
{
    /// <summary>Godot Camera2D zoom: &lt; 1 shows more of the world.</summary>
    public const float Zoom = 0.8f;
    public const float LookAhead = 260f;
    public const float VerticalOffset = -140f;
    public const float Sharpness = 5.5f;
    public const float LookAheadSharpness = 2.5f;

    private float _look;

    public CameraFollow(Aabb levelBounds, Vector2 viewportSize)
    {
        LevelBounds = levelBounds;
        ViewSize = viewportSize / Zoom;
    }

    public Aabb LevelBounds { get; }
    /// <summary>World-space size visible on screen.</summary>
    public Vector2 ViewSize { get; }
    public Vector2 Position { get; private set; }

    public Vector2 Update(Vector2 target, int facing, float dt)
    {
        _look += (facing * LookAhead - _look) * MathUtil.SmoothingFactor(LookAheadSharpness, dt);
        var desired = Clamp(target + new Vector2(_look, VerticalOffset));
        Position += (desired - Position) * MathUtil.SmoothingFactor(Sharpness, dt);
        Position = Clamp(Position);
        return Position;
    }

    public void Snap(Vector2 target, int facing)
    {
        _look = facing * LookAhead;
        Position = Clamp(target + new Vector2(_look, VerticalOffset));
    }

    public Vector2 Clamp(Vector2 p)
    {
        float halfW = ViewSize.X / 2f, halfH = ViewSize.Y / 2f;
        float x = LevelBounds.Width <= ViewSize.X
            ? LevelBounds.Center.X
            : Math.Clamp(p.X, LevelBounds.Left + halfW, LevelBounds.Right - halfW);
        float y = LevelBounds.Height <= ViewSize.Y
            ? LevelBounds.Center.Y
            : Math.Clamp(p.Y, LevelBounds.Top + halfH, LevelBounds.Bottom - halfH);
        return new Vector2(x, y);
    }
}
