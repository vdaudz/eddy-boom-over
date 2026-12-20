using Godot;

namespace EddyBoomOver.Game.Render;

/// <summary>
/// Reusable downward ray (world + one-way layers) for contact shadows. Replaces a per-frame
/// <c>DirectSpaceState.IntersectRay</c>, which allocated a query object, an exclusion array and a result
/// dictionary on every call (spec 011, PF-06). Must be a child of the body it measures (the parent is excluded).
/// </summary>
public partial class GroundProbe : RayCast2D
{
    public GroundProbe(Vector2 offset, float maxDistance = 420f)
    {
        Name = "GroundProbe";
        Position = offset;
        TargetPosition = new Vector2(0f, maxDistance);
        CollisionMask = 0b101;
        ExcludeParent = true;
        Enabled = false; // queried on demand with ForceRaycastUpdate
    }

    /// <summary>Distance from the probe down to the ground, or null if none within range.</summary>
    public float? Distance()
    {
        ForceRaycastUpdate();
        return IsColliding() ? GetCollisionPoint().Y - GlobalPosition.Y : null;
    }
}
