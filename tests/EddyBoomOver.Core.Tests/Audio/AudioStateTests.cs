using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Input;

namespace EddyBoomOver.Core.Tests.Audio;

public class AudioStateTests
{
    [Fact]
    public void AU04_Cooldown_throttles_rapid_duplicates_and_scales_kitten_combo()
    {
        var tracker = new SfxCooldownTracker();

        Assert.True(tracker.TryTrigger(SfxId.Explosion, 1.00f, out float p1));
        Assert.Equal(1.0f, p1);
        Assert.False(tracker.TryTrigger(SfxId.Explosion, 1.02f, out _));
        Assert.True(tracker.TryTrigger(SfxId.Explosion, 1.08f, out _));

        // Rapid consecutive GoldenKittens climb in pitch.
        float prev = 0f;
        for (int i = 0; i < 5; i++)
        {
            Assert.True(tracker.TryTrigger(SfxId.GoldenKitten, 2.0f + i * 0.15f, out float pitch));
            Assert.True(pitch > prev, $"step {i}: expected pitch {pitch} > {prev}");
            prev = pitch;
        }

        // After a pause longer than the combo window, pitch resets.
        Assert.True(tracker.TryTrigger(SfxId.GoldenKitten, 3.6f, out float resetPitch));
        Assert.Equal(1.0f, resetPitch);
    }

    [Fact]
    public void AU05_AudioState_clamps_volumes_ducks_and_persists_json()
    {
        var state = new AudioState
        {
            MasterVolume = 1.8f,
            MusicVolume = -0.3f,
            SfxVolume = 2.0f,
        };
        Assert.Equal(1.0f, state.MasterVolume);
        Assert.Equal(0.0f, state.MusicVolume);
        Assert.Equal(1.0f, state.SfxVolume);

        state.MusicVolume = 0.6f;
        state.SfxVolume = 0.8f;
        Assert.False(state.IsMuted);
        Assert.True(state.EffectiveMusicGain(paused: true) < state.EffectiveMusicGain(paused: false));
        Assert.True(state.EffectiveMusicGain(paused: false, duckFactor: 0.3f) < state.EffectiveMusicGain(paused: false));
        Assert.Equal(0.8f, state.EffectiveSfxGain());

        Assert.True(state.ToggleMute());
        Assert.Equal(0.0f, state.EffectiveMusicGain(paused: false));
        Assert.Equal(0.0f, state.EffectiveSfxGain());
        Assert.Equal(-80f, AudioState.LinearToDb(0f));
        Assert.InRange(AudioState.LinearToDb(1f), -0.01f, 0.01f);

        string json = state.ToJson();
        var loaded = AudioState.FromJson(json);
        Assert.Equal(state.MasterVolume, loaded.MasterVolume, 3);
        Assert.Equal(state.MusicVolume, loaded.MusicVolume, 3);
        Assert.Equal(state.SfxVolume, loaded.SfxVolume, 3);
        Assert.Equal(state.IsMuted, loaded.IsMuted);

        // Corrupt / empty JSON must never throw.
        var fallbackEmpty = AudioState.FromJson("");
        var fallbackNull = AudioState.FromJson(null);
        var fallbackBad = AudioState.FromJson("{ not valid json !!!");
        Assert.InRange(fallbackEmpty.MasterVolume, 0f, 1f);
        Assert.InRange(fallbackNull.MusicVolume, 0f, 1f);
        Assert.InRange(fallbackBad.SfxVolume, 0f, 1f);
    }

    [Fact]
    public void AU07_Mute_action_is_bound_without_conflicting_with_gameplay()
    {
        var mute = DefaultBindings.For(GameActions.Mute);
        Assert.Contains("M", mute.Keys);

        var reservedKeys = DefaultBindings.All
            .Where(b => GameActions.Gameplay.Contains(b.Action) || b.Action == GameActions.Restart)
            .SelectMany(b => b.Keys)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var key in mute.Keys)
            Assert.DoesNotContain(key, reservedKeys);
    }
}
