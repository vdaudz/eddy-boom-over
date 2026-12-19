using System.Numerics;

namespace EddyBoomOver.Core.Fx;

/// <summary>One CPU particle. <see cref="Kind"/> is interpreted by the renderer.</summary>
public record struct Particle
{
    public Vector2 Position;
    public Vector2 Velocity;
    public float Age;
    public float Life;
    public float Size;
    public float SizeEnd;
    public float Rotation;
    public float Spin;
    /// <summary>Downward acceleration (px/s²); negative values rise (smoke, hearts).</summary>
    public float Gravity;
    /// <summary>Velocity damping per second.</summary>
    public float Drag;
    public int Kind;
    /// <summary>RGBA, 0..1.</summary>
    public Vector4 Color;
    public float Seed;

    /// <summary>Normalized age, 0 → 1.</summary>
    public readonly float T => Life <= 0f ? 1f : Math.Clamp(Age / Life, 0f, 1f);
}

/// <summary>Fixed-capacity particle pool (spec 007, VP-05/06): no allocation per emission, oldest recycled when full.</summary>
public sealed class ParticleSim(int capacity)
{
    private readonly Particle[] _items = new Particle[Math.Max(1, capacity)];

    public int Capacity => _items.Length;
    public int Count { get; private set; }
    public ReadOnlySpan<Particle> Live => _items.AsSpan(0, Count);

    public void Emit(in Particle p)
    {
        if (Count < _items.Length)
        {
            _items[Count++] = p;
            return;
        }

        int oldest = 0;
        float best = -1f;
        for (int i = 0; i < Count; i++)
        {
            float t = _items[i].T;
            if (t > best)
            {
                best = t;
                oldest = i;
            }
        }

        _items[oldest] = p;
    }

    public void Update(float dt)
    {
        for (int i = Count - 1; i >= 0; i--)
        {
            ref var p = ref _items[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                _items[i] = _items[--Count];
                continue;
            }

            p.Velocity.Y += p.Gravity * dt;
            if (p.Drag > 0f) p.Velocity *= MathF.Exp(-p.Drag * dt);
            p.Position += p.Velocity * dt;
            p.Rotation += p.Spin * dt;
        }
    }

    public void Clear() => Count = 0;
}
