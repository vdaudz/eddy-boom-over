using System.Text.Json;

namespace EddyBoomOver.Core.Audio;

/// <summary>Persisted volume/mute state and ducking math (AU-05).</summary>
public sealed class AudioState
{
    private float _masterVolume = 0.90f;
    private float _musicVolume = 0.55f;
    private float _sfxVolume = 0.85f;

    public float MasterVolume
    {
        get => _masterVolume;
        set => _masterVolume = Clamp01(value);
    }

    public float MusicVolume
    {
        get => _musicVolume;
        set => _musicVolume = Clamp01(value);
    }

    public float SfxVolume
    {
        get => _sfxVolume;
        set => _sfxVolume = Clamp01(value);
    }

    public bool IsMuted { get; set; }

    public bool ToggleMute()
    {
        IsMuted = !IsMuted;
        return IsMuted;
    }

    public float EffectiveMusicGain(bool paused, float duckFactor = 1f)
    {
        if (IsMuted) return 0f;
        return _musicVolume * (paused ? 0.35f : 1f) * Clamp01(duckFactor);
    }

    public float EffectiveSfxGain() => IsMuted ? 0f : _sfxVolume;

    public static float LinearToDb(float linear) =>
        linear <= 0.0001f ? -80f : 20f * MathF.Log10(linear);

    public string ToJson() => JsonSerializer.Serialize(new AudioSaveData(_masterVolume, _musicVolume, _sfxVolume, IsMuted));

    public static AudioState FromJson(string? json)
    {
        var state = new AudioState();
        if (string.IsNullOrWhiteSpace(json)) return state;
        try
        {
            var data = JsonSerializer.Deserialize<AudioSaveData>(json);
            if (data is not null)
            {
                state.MasterVolume = data.MasterVolume;
                state.MusicVolume = data.MusicVolume;
                state.SfxVolume = data.SfxVolume;
                state.IsMuted = data.IsMuted;
            }
        }
        catch (JsonException)
        {
            // Keep safe defaults on corrupt input.
        }

        return state;
    }

    private static float Clamp01(float v) => float.IsFinite(v) ? Math.Clamp(v, 0f, 1f) : 0f;

    private sealed record AudioSaveData(float MasterVolume, float MusicVolume, float SfxVolume, bool IsMuted);
}

/// <summary>Throttles duplicate SFX triggers and scales GoldenKitten combo pitches (AU-04).</summary>
public sealed class SfxCooldownTracker
{
    private const float KittenComboWindow = 0.65f;
    private static readonly float[] KittenScale = [1.000f, 1.059f, 1.122f, 1.189f, 1.260f, 1.335f, 1.414f, 1.498f];

    private readonly float[] _lastPlayed;
    private float _lastKittenTime = -999f;
    private int _kittenCombo;

    public SfxCooldownTracker()
    {
        _lastPlayed = new float[Enum.GetValues<SfxId>().Length];
        Reset();
    }

    public static float MinimumInterval(SfxId id) => id switch
    {
        SfxId.Explosion => 0.06f,
        SfxId.GoldenKitten => 0.04f,
        SfxId.Land => 0.08f,
        SfxId.BatWhack or SfxId.BatBonk or SfxId.BatClang => 0.04f,
        SfxId.Splash => 0.06f,
        SfxId.UiMove => 0.04f,
        SfxId.TipOpen or SfxId.TipClose => 0.08f,
        _ => 0.025f,
    };

    public bool TryTrigger(SfxId id, float nowSeconds, out float pitchMultiplier)
    {
        int idx = (int)id;
        float minInterval = MinimumInterval(id);
        if (nowSeconds - _lastPlayed[idx] < minInterval && nowSeconds >= _lastPlayed[idx])
        {
            pitchMultiplier = 1f;
            return false;
        }

        _lastPlayed[idx] = nowSeconds;

        if (id == SfxId.GoldenKitten)
        {
            if (nowSeconds - _lastKittenTime <= KittenComboWindow && nowSeconds >= _lastKittenTime)
                _kittenCombo = Math.Min(_kittenCombo + 1, KittenScale.Length - 1);
            else
                _kittenCombo = 0;

            _lastKittenTime = nowSeconds;
            pitchMultiplier = KittenScale[_kittenCombo];
            return true;
        }

        pitchMultiplier = 1f;
        return true;
    }

    public void Reset()
    {
        Array.Fill(_lastPlayed, -999f);
        _lastKittenTime = -999f;
        _kittenCombo = 0;
    }
}
