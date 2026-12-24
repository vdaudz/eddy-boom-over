using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Magic;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Audio;

public class AudioSynthesizerTests
{
    [Fact]
    public void AU01_Every_sfx_synthesizes_valid_audible_non_clipping_pcm()
    {
        foreach (var id in Enum.GetValues<SfxId>())
        {
            var clip = SfxSynthesizer.Synthesize(id);
            Assert.Equal(SynthDsp.SampleRate, clip.SampleRate);
            Assert.Equal(1, clip.Channels);
            Assert.True(clip.FrameCount > 1000, $"{id} too short: {clip.FrameCount}");
            Assert.Equal(clip.FrameCount, clip.Samples.Length);

            double sumSq = 0.0;
            float maxAbs = 0f;
            for (int i = 0; i < clip.Samples.Length; i++)
            {
                float s = clip.Samples[i];
                Assert.True(float.IsFinite(s), $"{id} contains non-finite sample at {i}");
                float a = MathF.Abs(s);
                if (a > maxAbs) maxAbs = a;
                sumSq += s * s;
            }

            float rms = (float)Math.Sqrt(sumSq / clip.Samples.Length);
            Assert.True(rms > 0.01f, $"{id} too quiet: rms={rms}");
            Assert.True(maxAbs <= 1.0f, $"{id} clips: maxAbs={maxAbs}");

            byte[] pcm = clip.ToPcm16Bytes();
            Assert.Equal(clip.FrameCount * 2, pcm.Length);
        }
    }

    [Fact]
    public void AU01_Distinct_sfx_produce_distinct_waveforms()
    {
        SfxId[] sample = [SfxId.Jump, SfxId.Explosion, SfxId.DefuseSnip, SfxId.GoldenKitten, SfxId.BatClang];
        var signatures = sample.Select(id =>
        {
            var c = SfxSynthesizer.Synthesize(id);
            double sumSq = 0.0;
            for (int i = 0; i < c.Samples.Length; i++) sumSq += c.Samples[i] * c.Samples[i];
            float rms = (float)Math.Sqrt(sumSq / c.Samples.Length);
            int zc = 0;
            for (int i = 1; i < c.Samples.Length; i++)
                if ((c.Samples[i - 1] < 0f && c.Samples[i] >= 0f) || (c.Samples[i - 1] >= 0f && c.Samples[i] < 0f)) zc++;
            return (c.FrameCount, MathF.Round(rms, 3), zc);
        }).ToList();

        Assert.Equal(signatures.Count, signatures.Distinct().Count());
    }

    [Fact]
    public void AU01_Intro_and_tip_sfx_are_distinct()
    {
        SfxId[] sample = [SfxId.TitleFuse, SfxId.TitleStinger, SfxId.TitleStart, SfxId.TipOpen, SfxId.TipClose];
        var signatures = sample.Select(id =>
        {
            var c = SfxSynthesizer.Synthesize(id);
            double sumSq = 0.0;
            for (int i = 0; i < c.Samples.Length; i++) sumSq += c.Samples[i] * c.Samples[i];
            float rms = (float)Math.Sqrt(sumSq / c.Samples.Length);
            int zc = 0;
            for (int i = 1; i < c.Samples.Length; i++)
                if ((c.Samples[i - 1] < 0f && c.Samples[i] >= 0f) || (c.Samples[i - 1] >= 0f && c.Samples[i] < 0f)) zc++;
            return (c.FrameCount, MathF.Round(rms, 3), zc);
        }).ToList();

        Assert.Equal(signatures.Count, signatures.Distinct().Count());
    }

    [Fact]
    public void AU02_MusicSelector_assigns_distinct_track_to_every_level_and_boss()
    {
        var tracks = new[]
        {
            MusicSelector.ForWorldMap,
            MusicSelector.ForLevel(LevelTheme.Swamp),
            MusicSelector.ForLevel(LevelTheme.Beach),
            MusicSelector.ForLevel(LevelTheme.Hell),
            MusicSelector.ForLevel(LevelTheme.Hell, bossActive: true),
        };

        Assert.Equal(tracks.Length, tracks.Distinct().Count());
        Assert.Equal(MusicTrackId.WorldMap, tracks[0]);
        Assert.Equal(MusicTrackId.Swamp, tracks[1]);
        Assert.Equal(MusicTrackId.Beach, tracks[2]);
        Assert.Equal(MusicTrackId.Hell, tracks[3]);
        Assert.Equal(MusicTrackId.Boss, tracks[4]);
    }

    [Fact]
    public void AU03_Every_music_track_synthesizes_clean_seamless_stereo_loop()
    {
        foreach (var id in Enum.GetValues<MusicTrackId>())
        {
            var spec = MusicComposer.SpecOf(id);
            var clip = MusicComposer.Synthesize(id);

            Assert.Equal(SynthDsp.SampleRate, clip.SampleRate);
            Assert.Equal(2, clip.Channels);
            int expectedFrames = (int)MathF.Round(spec.Bars * 4f * 60f / spec.Bpm * SynthDsp.SampleRate);
            Assert.InRange(clip.FrameCount, expectedFrames - 2, expectedFrames + 2);
            Assert.Equal(clip.FrameCount * 2, clip.Samples.Length);

            double sumSq = 0.0;
            float maxAbs = 0f;
            for (int i = 0; i < clip.Samples.Length; i++)
            {
                float s = clip.Samples[i];
                Assert.True(float.IsFinite(s), $"{id} non-finite sample at {i}");
                float a = MathF.Abs(s);
                if (a > maxAbs) maxAbs = a;
                sumSq += s * s;
            }

            float rms = (float)Math.Sqrt(sumSq / clip.Samples.Length);
            Assert.True(rms > 0.04f, $"{id} too quiet: rms={rms}");
            Assert.True(maxAbs <= 1.0f, $"{id} clips: maxAbs={maxAbs}");

            float seamL = MathF.Abs(clip.Samples[(clip.FrameCount - 1) * 2] - clip.Samples[0]);
            float seamR = MathF.Abs(clip.Samples[(clip.FrameCount - 1) * 2 + 1] - clip.Samples[1]);
            Assert.True(seamL < 0.25f, $"{id} left loop seam click: {seamL}");
            Assert.True(seamR < 0.25f, $"{id} right loop seam click: {seamR}");

            byte[] pcm = clip.ToPcm16Bytes();
            Assert.Equal(clip.FrameCount * 4, pcm.Length);
        }
    }

    [Fact]
    public void AU03_Beach_reggae_has_relaxed_tempo_and_offbeat_skank_character()
    {
        float beachBpm = MusicComposer.SpecOf(MusicTrackId.Beach).Bpm;
        float mapBpm = MusicComposer.SpecOf(MusicTrackId.WorldMap).Bpm;
        float swampBpm = MusicComposer.SpecOf(MusicTrackId.Swamp).Bpm;
        float hellBpm = MusicComposer.SpecOf(MusicTrackId.Hell).Bpm;
        float bossBpm = MusicComposer.SpecOf(MusicTrackId.Boss).Bpm;

        Assert.InRange(beachBpm, 80f, 95f);
        Assert.InRange(mapBpm, 100f, 115f);
        Assert.InRange(swampBpm, 105f, 122f);
        Assert.InRange(hellBpm, 135f, 150f);
        Assert.InRange(bossBpm, 155f, 175f);
        Assert.True(beachBpm < mapBpm && mapBpm < swampBpm && swampBpm < hellBpm && hellBpm < bossBpm);
        Assert.Contains("Reggae", MusicComposer.SpecOf(MusicTrackId.Beach).StyleLabel, StringComparison.OrdinalIgnoreCase);

        // Check substantial energy on the offbeat 8th notes (reggae skank beats "and" of 1, 2, 3, 4).
        var spec = MusicComposer.SpecOf(MusicTrackId.Beach);
        var clip = MusicComposer.Synthesize(MusicTrackId.Beach);
        int totalEighths = spec.Bars * 8;
        double eighthFrames = clip.FrameCount / (double)totalEighths;
        double offbeatSq = 0.0;
        long offbeatSamples = 0;

        for (int e = 1; e < totalEighths; e += 2)
        {
            int start = (int)(e * eighthFrames);
            int len = Math.Min((int)(eighthFrames * 0.45), clip.FrameCount - start);
            for (int f = start; f < start + len; f++)
            {
                float l = clip.Samples[f * 2];
                float r = clip.Samples[f * 2 + 1];
                offbeatSq += l * l + r * r;
                offbeatSamples += 2;
            }
        }

        float offbeatRms = (float)Math.Sqrt(offbeatSq / offbeatSamples);
        Assert.True(offbeatRms > 0.06f, $"Beach reggae offbeat energy too weak: {offbeatRms}");
    }

    [Fact]
    public void AU06_Every_death_cause_and_magic_effect_maps_to_sfx()
    {
        foreach (var cause in Enum.GetValues<DeathCause>())
        {
            var sfx = AudioEvents.ForDeath(cause);
            Assert.True(Enum.IsDefined(sfx));
        }

        foreach (var effect in Enum.GetValues<MagicEffect>())
        {
            var sfx = AudioEvents.ForMagic(effect);
            Assert.True(Enum.IsDefined(sfx));
        }

        Assert.Equal(SfxId.DeathSplash, AudioEvents.ForDeath(DeathCause.Toxic));
        Assert.Equal(SfxId.DeathSplash, AudioEvents.ForDeath(DeathCause.Drowned));
        Assert.Equal(SfxId.DeathBurn, AudioEvents.ForDeath(DeathCause.Lava));
        Assert.Equal(SfxId.DeathChomp, AudioEvents.ForDeath(DeathCause.Chomped));
        Assert.Equal(SfxId.GiantNoteWarn, AudioEvents.ForMagic(MagicEffect.GiantNote));
        Assert.Equal(SfxId.MagicFireball, AudioEvents.ForMagic(MagicEffect.Fireball));
        Assert.Equal(SfxId.MagicHex, AudioEvents.ForMagic(MagicEffect.Hex));
        Assert.Equal(SfxId.MagicTeleport, AudioEvents.ForMagic(MagicEffect.Recall));
    }
}
