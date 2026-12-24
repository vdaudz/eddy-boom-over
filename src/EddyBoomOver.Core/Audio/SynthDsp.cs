namespace EddyBoomOver.Core.Audio;

/// <summary>PCM float audio buffer convertible to little-endian 16-bit PCM bytes for Godot AudioStreamWav.</summary>
public readonly record struct AudioClip(int SampleRate, int Channels, int FrameCount, float[] Samples)
{
    public byte[] ToPcm16Bytes()
    {
        var bytes = new byte[Samples.Length * 2];
        for (int i = 0; i < Samples.Length; i++)
        {
            float s = Samples[i];
            if (!float.IsFinite(s)) s = 0f;
            s = Math.Clamp(s, -1f, 1f);
            short q = (short)MathF.Round(s * 32767f);
            bytes[i * 2] = (byte)(q & 0xFF);
            bytes[i * 2 + 1] = (byte)((q >> 8) & 0xFF);
        }

        return bytes;
    }
}

/// <summary>Zero-allocation deterministic DSP building blocks for procedural SFX and music.</summary>
public static class SynthDsp
{
    public const int SampleRate = 32000;
    public const float TwoPi = MathF.PI * 2f;

    public static float MidiToHz(float midi) => 440f * MathF.Pow(2f, (midi - 69f) / 12f);

    public static float Wrap01(float phase)
    {
        phase -= MathF.Floor(phase);
        return phase;
    }

    public static float NextNoise(ref uint state)
    {
        if (state == 0) state = 0x6D2B79F5u;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state / (float)uint.MaxValue) * 2f - 1f;
    }

    public static float Sine(float phase) => MathF.Sin(TwoPi * phase);

    public static float Triangle(float phase)
    {
        float p = Wrap01(phase);
        return p < 0.5f ? (4f * p - 1f) : (3f - 4f * p);
    }

    public static float PolyBlep(float t, float dt)
    {
        if (dt <= 0f) return 0f;
        if (t < dt)
        {
            t /= dt;
            return t + t - t * t - 1f;
        }

        if (t > 1f - dt)
        {
            t = (t - 1f) / dt;
            return t * t + t + t + 1f;
        }

        return 0f;
    }

    public static float Saw(float phase, float dt)
    {
        float p = Wrap01(phase);
        return (2f * p - 1f) - PolyBlep(p, dt);
    }

    public static float Pulse(float phase, float dt, float width = 0.5f)
    {
        float p = Wrap01(phase);
        float value = p < width ? 1f : -1f;
        value += PolyBlep(p, dt);
        value -= PolyBlep(Wrap01(p - width), dt);
        return value;
    }

    /// <summary>Warm Hammond-style drawbar organ tone for reggae bubbles and boss swells.</summary>
    public static float Organ(float phase)
    {
        float w = TwoPi * phase;
        return (MathF.Sin(w)
                + 0.60f * MathF.Sin(w * 2f)
                + 0.45f * MathF.Sin(w * 3f)
                + 0.25f * MathF.Sin(w * 4f)
                + 0.12f * MathF.Sin(w * 6f)) * 0.42f;
    }

    /// <summary>Bright tropical steel pan / marimba harmonic tone.</summary>
    public static float SteelPan(float phase, float ageSeconds)
    {
        float w = TwoPi * phase;
        float h2 = MathF.Exp(-ageSeconds * 9.5f);
        float h4 = MathF.Exp(-ageSeconds * 22f);
        return (MathF.Sin(w) + 0.52f * h2 * MathF.Sin(w * 2f) + 0.22f * h4 * MathF.Sin(w * 4f)) * 0.62f;
    }

    public static float SoftClip(float x) => MathF.Tanh(x);

    public static void ApplyEdgeFades(float[] samples, int fadeInFrames = 64, int fadeOutFrames = 160)
    {
        int fi = Math.Min(fadeInFrames, samples.Length / 4);
        int fo = Math.Min(fadeOutFrames, samples.Length / 4);
        for (int i = 0; i < fi; i++) samples[i] *= i / (float)fi;
        for (int i = 0; i < fo; i++) samples[samples.Length - 1 - i] *= i / (float)fo;
    }

    public static void Normalize(float[] samples, float targetPeak = 0.85f)
    {
        float peak = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float s = samples[i];
            if (!float.IsFinite(s))
            {
                samples[i] = 0f;
                continue;
            }

            float a = MathF.Abs(s);
            if (a > peak) peak = a;
        }

        if (peak < 1e-4f) return;
        float gain = targetPeak / peak;
        for (int i = 0; i < samples.Length; i++)
            samples[i] = Math.Clamp(samples[i] * gain, -targetPeak, targetPeak);
    }

    public static float ClampFreq(float hz, float sr = SampleRate) => Math.Clamp(hz, 20f, sr * 0.42f);
}

/// <summary>Stable 2-pole Chamberlin State-Variable Filter.</summary>
public struct SvfFilter
{
    private float _low;
    private float _band;

    public void Step(float input, float cutoffHz, float q, float sampleRate, out float lp, out float bp, out float hp)
    {
        float fc = Math.Clamp(cutoffHz, 20f, sampleRate * 0.24f);
        float f = Math.Clamp(2f * MathF.Sin(MathF.PI * fc / sampleRate), 0.001f, 1.0f);
        float damp = Math.Clamp(1f / Math.Max(q, 0.5f), 0.08f, 1.6f);

        _low += f * _band;
        float high = input - _low - damp * _band;
        _band += f * high;

        if (!float.IsFinite(_low) || !float.IsFinite(_band))
        {
            _low = 0f;
            _band = 0f;
            high = 0f;
        }

        lp = _low;
        bp = _band;
        hp = high;
    }

    public float LowPass(float input, float cutoffHz, float q = 0.707f, float sampleRate = SynthDsp.SampleRate)
    {
        Step(input, cutoffHz, q, sampleRate, out float lp, out _, out _);
        return lp;
    }

    public float BandPass(float input, float cutoffHz, float q = 1.2f, float sampleRate = SynthDsp.SampleRate)
    {
        Step(input, cutoffHz, q, sampleRate, out _, out float bp, out _);
        return bp;
    }

    public float HighPass(float input, float cutoffHz, float q = 0.707f, float sampleRate = SynthDsp.SampleRate)
    {
        Step(input, cutoffHz, q, sampleRate, out _, out _, out float hp);
        return hp;
    }
}

/// <summary>Tempo-synced stereo dub delay line with filtered feedback.</summary>
public sealed class StereoDelay
{
    private readonly float[] _bufL;
    private readonly float[] _bufR;
    private readonly int _delayL;
    private readonly int _delayR;
    private int _posL;
    private int _posR;
    private float _lpL;
    private float _lpR;

    public StereoDelay(int delayFramesL, int delayFramesR)
    {
        _delayL = Math.Max(1, delayFramesL);
        _delayR = Math.Max(1, delayFramesR);
        _bufL = new float[_delayL];
        _bufR = new float[_delayR];
    }

    public void Process(float inL, float inR, float feedback, float toneLp, float crossFeed, out float wetL, out float wetR)
    {
        float tapL = _bufL[_posL];
        float tapR = _bufR[_posR];

        _lpL += toneLp * (tapL - _lpL);
        _lpR += toneLp * (tapR - _lpR);

        float writeL = inL + (_lpL * (1f - crossFeed) + _lpR * crossFeed) * feedback;
        float writeR = inR + (_lpR * (1f - crossFeed) + _lpL * crossFeed) * feedback;

        _bufL[_posL] = Math.Clamp(writeL, -2f, 2f);
        _bufR[_posR] = Math.Clamp(writeR, -2f, 2f);

        _posL++;
        if (_posL >= _delayL) _posL = 0;
        _posR++;
        if (_posR >= _delayR) _posR = 0;

        wetL = _lpL;
        wetR = _lpR;
    }
}
