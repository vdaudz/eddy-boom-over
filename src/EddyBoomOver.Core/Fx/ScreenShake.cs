using System.Numerics;

namespace EddyBoomOver.Core.Fx;

/// <summary>
/// "Trauma" screen shake (spec 007, VP-01/02): impacts add trauma, amplitude follows trauma² so small
/// hits stay subtle and big blasts feel violent. Noise is deterministic (no RNG) and smooth.
/// </summary>
public sealed class ScreenShake(float maxOffset = 26f, float maxRoll = 0.025f, float decayPerSecond = 1.7f, float frequency = 34f)
{
    private float _time;

    public float Trauma { get; private set; }
    public Vector2 Offset { get; private set; }
    /// <summary>Camera roll in radians.</summary>
    public float Roll { get; private set; }

    public void Add(float trauma) => Trauma = Math.Clamp(Trauma + MathF.Max(0f, trauma), 0f, 1f);

    public void Update(float dt)
    {
        _time += dt;
        Trauma = MathF.Max(0f, Trauma - decayPerSecond * dt);
        if (Trauma <= 0f)
        {
            Offset = Vector2.Zero;
            Roll = 0f;
            return;
        }

        float amp = Trauma * Trauma;
        float t = _time * frequency;
        Offset = new Vector2(Noise(t, 0f), Noise(t, 17.3f)) * (maxOffset * amp);
        Roll = Noise(t * 0.8f, 41.7f) * maxRoll * amp;
    }

    /// <summary>Smooth pseudo-noise in [-1, 1] built from incommensurate sines.</summary>
    private static float Noise(float t, float seed) =>
        (MathF.Sin(t + seed) + MathF.Sin(t * 2.31f + seed * 1.7f) * 0.6f + MathF.Sin(t * 0.47f + seed * 3.1f) * 0.4f) / 2f;
}
