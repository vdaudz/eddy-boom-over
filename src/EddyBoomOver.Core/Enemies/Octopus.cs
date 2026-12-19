using System.Numerics;
using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Enemies;

public enum OctopusPhase { Submerged, Bubbling, Rising, Up, Sinking }

/// <summary>Three-eyed giant octopus living in the toxic pit (CB-14).</summary>
public sealed class Octopus
{
    public const float SubmergedDuration = 1.8f;
    public const float BubblingDuration = 0.8f;
    public const float RiseDuration = 0.35f;
    public const float UpDuration = 1.1f;
    public const float SinkDuration = 0.45f;
    public const float CycleDuration = SubmergedDuration + BubblingDuration + RiseDuration + UpDuration + SinkDuration;
    public const float Reach = 330f;
    public const float Width = 220f;

    private float _t;

    /// <param name="surfaceCenter">Center of the octopus at the acid surface.</param>
    public Octopus(Vector2 surfaceCenter, float phaseOffset = 0f)
    {
        SurfaceCenter = surfaceCenter;
        _t = ((phaseOffset % CycleDuration) + CycleDuration) % CycleDuration;
    }

    public Vector2 SurfaceCenter { get; }

    public OctopusPhase Phase
    {
        get
        {
            float t = _t;
            if ((t -= SubmergedDuration) < 0) return OctopusPhase.Submerged;
            if ((t -= BubblingDuration) < 0) return OctopusPhase.Bubbling;
            if ((t -= RiseDuration) < 0) return OctopusPhase.Rising;
            if ((t -= UpDuration) < 0) return OctopusPhase.Up;
            return OctopusPhase.Sinking;
        }
    }

    /// <summary>0 = fully under the acid, 1 = tentacles at full reach.</summary>
    public float Height
    {
        get
        {
            float riseStart = SubmergedDuration + BubblingDuration;
            float upStart = riseStart + RiseDuration;
            float sinkStart = upStart + UpDuration;
            return Phase switch
            {
                OctopusPhase.Rising => (_t - riseStart) / RiseDuration,
                OctopusPhase.Up => 1f,
                OctopusPhase.Sinking => 1f - (_t - sinkStart) / SinkDuration,
                _ => 0f,
            };
        }
    }

    public bool IsLethal => Height >= 0.5f;

    public Aabb GrabZone
    {
        get
        {
            float h = Reach * Height;
            return new Aabb(SurfaceCenter.X - Width / 2f, SurfaceCenter.Y - h, Width, MathF.Max(h, 1f));
        }
    }

    public void Update(float dt) => _t = (_t + dt) % CycleDuration;
}
