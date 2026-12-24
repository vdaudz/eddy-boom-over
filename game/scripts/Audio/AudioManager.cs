using EddyBoomOver.Core.Audio;
using EddyBoomOver.Game.Input;
using EddyBoomOver.Game.UI;
using EddyBoomOver.Game.World;
using Godot;

namespace EddyBoomOver.Game.Audio;

/// <summary>
/// Autoload audio engine (spec 022): creates Music/SFX buses, plays pooled procedural cartoon SFX,
/// and crossfades seamless stereo level music (Reggae Beach, Bayou Swamp, Rock Hell, Metal Boss, Adventure Map).
/// </summary>
public partial class AudioManager : Node
{
    private const string SavePath = "user://audio.json";
    private const string MusicBusName = "Music";
    private const string SfxBusName = "SFX";
    private const int SfxPoolSize = 14;
    private const float SilentDb = -80f;

    public static AudioManager? Instance { get; private set; }

    private readonly Dictionary<SfxId, AudioStreamWav> _sfxCache = new();
    private readonly Dictionary<MusicTrackId, AudioStreamWav> _musicCache = new();
    private readonly SfxCooldownTracker _cooldown = new();
    private readonly bool[] _playedSfx = new bool[Enum.GetValues<SfxId>().Length];
    private readonly RandomNumberGenerator _rng = new();

    private AudioStreamPlayer _musicA = null!;
    private AudioStreamPlayer _musicB = null!;
    private bool _useA = true;
    private float _fadeDuration = 0.65f;
    private float _fadeProgress = 1f;

    private AudioStreamPlayer[] _sfxPool = null!;
    private int _nextSfxSlot;

    private int _masterBus;
    private int _musicBus;
    private int _sfxBus;
    private float _lastMusicDb = float.NaN;
    private float _lastSfxDb = float.NaN;
    private float _lastMasterDb = float.NaN;

    private float _clock;
    private float _duckFactor = 1f;
    private float _duckTimer;
    private float _duckDuration;

    private WorldMapNode? _activeMap;
    private int _lastMapIndex;
    private float _lastMapShake;

    public AudioState State { get; private set; } = new();
    public MusicTrackId? CurrentTrack { get; private set; }
    public bool IsMusicPlaying => (_useA ? _musicA : _musicB)?.Playing ?? false;
    public int SfxPlayCount { get; private set; }
    public SfxId? LastSfxPlayed { get; private set; }
    public bool HasPlayedSfx(SfxId id) => _playedSfx[(int)id];

    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        _rng.Randomize();
        State = LoadState();
        SetupBuses();
    }

    public override void _Ready()
    {
        _musicA = new AudioStreamPlayer { Name = "MusicA", Bus = MusicBusName, VolumeDb = SilentDb };
        _musicB = new AudioStreamPlayer { Name = "MusicB", Bus = MusicBusName, VolumeDb = SilentDb };
        AddChild(_musicA);
        AddChild(_musicB);

        _sfxPool = new AudioStreamPlayer[SfxPoolSize];
        for (int i = 0; i < SfxPoolSize; i++)
        {
            var p = new AudioStreamPlayer { Name = $"Sfx{i}", Bus = SfxBusName };
            _sfxPool[i] = p;
            AddChild(p);
        }

        // Pre-build SFX cache once (fast, ~20 ms total); music tracks are built lazily and cached.
        foreach (var id in Enum.GetValues<SfxId>())
            _sfxCache[id] = ToStream(SfxSynthesizer.Synthesize(id), loop: false);

        GetTree().NodeAdded += OnNodeAdded;
        ApplyBusVolumes(force: true);
    }

    public override void _ExitTree()
    {
        if (GetTree() is { } tree) tree.NodeAdded -= OnNodeAdded;
        if (Instance == this) Instance = null;
    }

    private void OnNodeAdded(Node node)
    {
        if (node is WorldMapNode map)
        {
            _activeMap = map;
            _lastMapIndex = map.AudioSelectedIndex;
            _lastMapShake = map.AudioShakeTimer;
            PlayMusic(MusicSelector.ForWorldMap);
        }
        else if (node is GameWorld && _activeMap is not null)
        {
            PlaySfx(SfxId.UiConfirm);
            _activeMap = null;
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _clock += dt;

        if (_activeMap is not null)
        {
            if (!GodotObject.IsInstanceValid(_activeMap))
            {
                _activeMap = null;
            }
            else
            {
                int idx = _activeMap.AudioSelectedIndex;
                float shake = _activeMap.AudioShakeTimer;
                if (idx != _lastMapIndex)
                {
                    PlaySfx(SfxId.UiMove);
                    _lastMapIndex = idx;
                }

                if (shake > _lastMapShake + 0.05f)
                    PlaySfx(SfxId.UiLocked);

                _lastMapShake = shake;
            }
        }

        if (Godot.Input.IsActionJustPressed(ActionNames.Mute))
        {
            State.ToggleMute();
            SaveState();
            ApplyBusVolumes(force: true);
        }

        // Advance temporary ducking (death / fanfare).
        if (_duckTimer > 0f)
        {
            _duckTimer = MathF.Max(0f, _duckTimer - dt);
            if (_duckTimer <= 0f) _duckFactor = 1f;
            else if (_duckTimer < 0.25f && _duckDuration > 0.25f)
            {
                float recover = 1f - _duckTimer / 0.25f;
                _duckFactor = Mathf.Lerp(_duckFactor, 1f, MathF.Min(1f, dt * 8f + recover * 0.1f));
            }
        }

        // Advance music crossfade.
        if (_fadeProgress < 1f)
        {
            _fadeProgress = MathF.Min(1f, _fadeProgress + dt / MathF.Max(0.05f, _fadeDuration));
            var incoming = _useA ? _musicA : _musicB;
            var outgoing = _useA ? _musicB : _musicA;
            incoming.VolumeDb = AudioState.LinearToDb(_fadeProgress);
            outgoing.VolumeDb = AudioState.LinearToDb(1f - _fadeProgress);
            if (_fadeProgress >= 1f && outgoing.Playing)
                outgoing.Stop();
        }

        ApplyBusVolumes(force: false);
    }

    // ---------------------------------------------------------------- static helpers

    public static void Sfx(SfxId id, float volumeScale = 1f) => Instance?.PlaySfx(id, volumeScale);

    public static void Music(MusicTrackId track, float fadeSeconds = 0.65f) => Instance?.PlayMusic(track, fadeSeconds);

    public static void Duck(float factor, float durationSeconds) => Instance?.TriggerDuck(factor, durationSeconds);

    // ---------------------------------------------------------------- playback API

    public void PlayMusic(MusicTrackId track, float fadeSeconds = 0.65f)
    {
        if (CurrentTrack == track && IsMusicPlaying) return;
        CurrentTrack = track;

        if (!_musicCache.TryGetValue(track, out var stream))
        {
            stream = ToStream(MusicComposer.Synthesize(track), loop: true);
            _musicCache[track] = stream;
        }

        var oldActive = _useA ? _musicA : _musicB;
        bool hadMusic = oldActive.Playing;

        _useA = !_useA;
        var next = _useA ? _musicA : _musicB;
        next.Stream = stream;

        if (!hadMusic || fadeSeconds <= 0.02f)
        {
            oldActive.Stop();
            oldActive.VolumeDb = SilentDb;
            next.VolumeDb = 0f;
            next.Play();
            _fadeProgress = 1f;
        }
        else
        {
            _fadeDuration = fadeSeconds;
            _fadeProgress = 0f;
            next.VolumeDb = SilentDb;
            next.Play();
        }
    }

    public void PlaySfx(SfxId id, float volumeScale = 1f)
    {
        if (!_cooldown.TryTrigger(id, _clock, out float comboPitch)) return;
        if (!_sfxCache.TryGetValue(id, out var stream)) return;

        var player = PickSfxPlayer();
        player.Stream = stream;
        player.VolumeDb = AudioState.LinearToDb(Math.Clamp(volumeScale, 0.01f, 1.5f));
        player.PitchScale = UseOrganicPitch(id) ? comboPitch * _rng.RandfRange(0.965f, 1.035f) : comboPitch;
        player.Play();

        SfxPlayCount++;
        LastSfxPlayed = id;
        _playedSfx[(int)id] = true;
    }

    public void TriggerDuck(float factor, float durationSeconds)
    {
        _duckFactor = Math.Clamp(factor, 0.05f, 1f);
        _duckDuration = MathF.Max(0.1f, durationSeconds);
        _duckTimer = _duckDuration;
    }

    public void ResetCooldowns() => _cooldown.Reset();

    // ---------------------------------------------------------------- internals

    private AudioStreamPlayer PickSfxPlayer()
    {
        for (int i = 0; i < _sfxPool.Length; i++)
        {
            int idx = (_nextSfxSlot + i) % _sfxPool.Length;
            if (!_sfxPool[idx].Playing)
            {
                _nextSfxSlot = (idx + 1) % _sfxPool.Length;
                return _sfxPool[idx];
            }
        }

        var chosen = _sfxPool[_nextSfxSlot];
        _nextSfxSlot = (_nextSfxSlot + 1) % _sfxPool.Length;
        return chosen;
    }

    private static bool UseOrganicPitch(SfxId id) => id is not (
        SfxId.GoldenKitten or SfxId.Tacocat or SfxId.DefuseKit or SfxId.Checkpoint or SfxId.LevelComplete
        or SfxId.TitleFuse or SfxId.TitleStinger or SfxId.TitleStart
        or SfxId.UiMove or SfxId.UiConfirm or SfxId.UiLocked or SfxId.UiPause or SfxId.UiUnpause
        or SfxId.TipOpen or SfxId.TipClose or SfxId.BossDefeat);

    private void SetupBuses()
    {
        _masterBus = AudioServer.GetBusIndex("Master");
        _musicBus = EnsureBus(MusicBusName);
        _sfxBus = EnsureBus(SfxBusName);
    }

    private static int EnsureBus(string name)
    {
        int idx = AudioServer.GetBusIndex(name);
        if (idx >= 0) return idx;
        AudioServer.AddBus();
        idx = AudioServer.BusCount - 1;
        AudioServer.SetBusName(idx, name);
        AudioServer.SetBusSend(idx, "Master");
        return idx;
    }

    private void ApplyBusVolumes(bool force)
    {
        bool paused = GetTree().Paused;
        float masterDb = AudioState.LinearToDb(State.IsMuted ? 0f : State.MasterVolume);
        float musicDb = AudioState.LinearToDb(State.EffectiveMusicGain(paused, _duckFactor));
        float sfxDb = AudioState.LinearToDb(State.EffectiveSfxGain());

        if (force || MathF.Abs(masterDb - _lastMasterDb) > 0.05f)
        {
            AudioServer.SetBusVolumeDb(_masterBus, masterDb);
            _lastMasterDb = masterDb;
        }

        if (force || MathF.Abs(musicDb - _lastMusicDb) > 0.05f)
        {
            AudioServer.SetBusVolumeDb(_musicBus, musicDb);
            _lastMusicDb = musicDb;
        }

        if (force || MathF.Abs(sfxDb - _lastSfxDb) > 0.05f)
        {
            AudioServer.SetBusVolumeDb(_sfxBus, sfxDb);
            _lastSfxDb = sfxDb;
        }
    }

    private static AudioStreamWav ToStream(AudioClip clip, bool loop)
    {
        var wav = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = clip.SampleRate,
            Stereo = clip.Channels == 2,
            Data = clip.ToPcm16Bytes(),
        };
        if (loop)
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = clip.FrameCount; // In frames per channel, NOT bytes!
        }

        return wav;
    }

    private static AudioState LoadState()
    {
        if (!Godot.FileAccess.FileExists(SavePath)) return new AudioState();
        using var f = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Read);
        return f is null ? new AudioState() : AudioState.FromJson(f.GetAsText());
    }

    private void SaveState()
    {
        using var f = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Write);
        f?.StoreString(State.ToJson());
    }
}
