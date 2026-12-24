namespace EddyBoomOver.Core.Audio;

public readonly record struct TrackSpec(MusicTrackId Id, float Bpm, int Bars, string StyleLabel, float Swing);

/// <summary>
/// Procedural stereo music composer (AU-03). Renders two consecutive passes through the same DSP state
/// and keeps the second pass so delay tails and note decays wrap cleanly with zero seam click.
/// </summary>
public static class MusicComposer
{
    private const int Sr = SynthDsp.SampleRate;
    private const int StepsPerBar = 16;

    public static TrackSpec SpecOf(MusicTrackId id) => id switch
    {
        MusicTrackId.Beach => new(MusicTrackId.Beach, 86f, 8, "Reggae / Dub Tropical", 0.22f),
        MusicTrackId.Swamp => new(MusicTrackId.Swamp, 114f, 8, "Bayou Cartoon", 0.18f),
        MusicTrackId.Hell => new(MusicTrackId.Hell, 142f, 8, "Volcanic Rock/Metal", 0.0f),
        MusicTrackId.Boss => new(MusicTrackId.Boss, 162f, 8, "Electro-Metal Boss", 0.0f),
        MusicTrackId.WorldMap => new(MusicTrackId.WorldMap, 108f, 8, "Cartoon Adventure", 0.10f),
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Unhandled MusicTrackId"),
    };

    public static AudioClip Synthesize(MusicTrackId id)
    {
        var spec = SpecOf(id);
        double beatSeconds = 60.0 / spec.Bpm;
        const int blend = 192; // 6 ms overlap-add crossfade for click-free looping
        int loopFrames = (int)MathF.Round((float)(spec.Bars * 4.0 * beatSeconds * Sr));
        int totalFrames = loopFrames * 2 + blend;
        var stereo = new float[loopFrames * 2];
        var overflow = new float[blend * 2];

        switch (id)
        {
            case MusicTrackId.Beach: RenderBeachReggae(spec, loopFrames, totalFrames, stereo, overflow); break;
            case MusicTrackId.Swamp: RenderSwampBayou(spec, loopFrames, totalFrames, stereo, overflow); break;
            case MusicTrackId.Hell: RenderHellRock(spec, loopFrames, totalFrames, stereo, overflow); break;
            case MusicTrackId.Boss: RenderBossMetal(spec, loopFrames, totalFrames, stereo, overflow); break;
            case MusicTrackId.WorldMap: RenderWorldMap(spec, loopFrames, totalFrames, stereo, overflow); break;
        }

        // Crossfade the natural tail continuation (overflow) into the loop start (stereo[0..blend)).
        if (loopFrames > blend * 2)
        {
            for (int i = 0; i < blend; i++)
            {
                float t = i / (float)(blend - 1);
                int idx = i * 2;
                stereo[idx] = overflow[idx] * (1f - t) + stereo[idx] * t;
                stereo[idx + 1] = overflow[idx + 1] * (1f - t) + stereo[idx + 1] * t;
            }
        }

        SynthDsp.Normalize(stereo, 0.80f);
        return new AudioClip(Sr, 2, loopFrames, stereo);
    }

    // ---------------------------------------------------------------- helper voice engine

    private static void WriteStereoFrame(float[] outBuf, float[] overflow, int frame, int loopFrames, float l, float r)
    {
        if (frame < loopFrames) return;
        int rel = frame - loopFrames;
        if (rel < loopFrames)
        {
            int idx = rel * 2;
            outBuf[idx] = SynthDsp.SoftClip(l);
            outBuf[idx + 1] = SynthDsp.SoftClip(r);
        }
        else
        {
            int oIdx = (rel - loopFrames) * 2;
            if (oIdx + 1 < overflow.Length)
            {
                overflow[oIdx] = SynthDsp.SoftClip(l);
                overflow[oIdx + 1] = SynthDsp.SoftClip(r);
            }
        }
    }

    private static double StepStartFrame(int step, int loopFrames, int totalSteps, float swing)
    {
        double baseStep = loopFrames / (double)totalSteps;
        double offset = (step % 2 == 1) ? swing * baseStep * 0.5 : 0.0;
        return step * baseStep + offset;
    }

    private static int BuildStepTable(int bars, int loopFrames, float swing, out int[] stepFrames)
    {
        int totalSteps = bars * StepsPerBar;
        stepFrames = new int[totalSteps];
        for (int s = 0; s < totalSteps; s++)
            stepFrames[s] = (int)Math.Round(StepStartFrame(s, loopFrames, totalSteps, swing));
        return totalSteps;
    }

    private struct DrumVoices
    {
        public float KickAge, KickFreq;
        public float SnareAge;
        public float RimAge;
        public float HatAge, HatDecay;
        public float CrashAge;
        public float ClickAge, ClickFreq;
        public float KickPh, RimPh, ClickPh;
        public SvfFilter SnareBp, HatHp, CrashHp, ClickBp;

        public void Reset()
        {
            KickAge = SnareAge = RimAge = HatAge = CrashAge = ClickAge = 10f;
            KickFreq = 120f;
            HatDecay = 42f;
            ClickFreq = 700f;
        }

        public void TriggerKick(float startFreq = 125f) { KickAge = 0f; KickFreq = startFreq; KickPh = 0f; }
        public void TriggerSnare() { SnareAge = 0f; }
        public void TriggerRim() { RimAge = 0f; RimPh = 0f; }
        public void TriggerHat(bool open = false) { HatAge = 0f; HatDecay = open ? 11f : 44f; }
        public void TriggerCrash() { CrashAge = 0f; }
        public void TriggerClick(float freq) { ClickAge = 0f; ClickFreq = freq; ClickPh = 0f; }

        public float Step(ref uint rng, out float rimSample, out float hatSample, out float snareSample)
        {
            float dt = 1f / Sr;
            float n = SynthDsp.NextNoise(ref rng);

            float kick = 0f;
            if (KickAge < 0.35f)
            {
                float f = KickFreq * MathF.Exp(-KickAge * 26f) + 46f;
                KickPh += f * dt;
                kick = SynthDsp.Sine(KickPh) * MathF.Exp(-KickAge * 10.5f);
                KickAge += dt;
            }

            snareSample = 0f;
            if (SnareAge < 0.25f)
            {
                float body = SynthDsp.Sine(SnareAge * 195f) * MathF.Exp(-SnareAge * 26f) * 0.45f;
                float snap = SnareBp.BandPass(n, 1750f, 0.9f) * MathF.Exp(-SnareAge * 19f) * 0.9f;
                snareSample = body + snap;
                SnareAge += dt;
            }

            rimSample = 0f;
            if (RimAge < 0.14f)
            {
                RimPh += (820f * MathF.Exp(-RimAge * 24f) + 390f) * dt;
                float wood = SynthDsp.Sine(RimPh) * MathF.Exp(-RimAge * 36f) + n * 0.35f * MathF.Exp(-RimAge * 65f);
                rimSample = wood;
                RimAge += dt;
            }

            hatSample = 0f;
            if (HatAge < 0.28f)
            {
                hatSample = HatHp.HighPass(n, 6200f) * MathF.Exp(-HatAge * HatDecay);
                HatAge += dt;
            }

            float crash = 0f;
            if (CrashAge < 0.85f)
            {
                crash = CrashHp.HighPass(n, 4800f) * MathF.Exp(-CrashAge * 4.2f) * 0.55f;
                CrashAge += dt;
            }

            float click = 0f;
            if (ClickAge < 0.12f)
            {
                ClickPh += ClickFreq * dt;
                click = ClickBp.BandPass(SynthDsp.Triangle(ClickPh) + n * 0.25f, ClickFreq, 2.2f) * MathF.Exp(-ClickAge * 28f);
                ClickAge += dt;
            }

            return kick + crash + click * 0.55f;
        }
    }

    // ---------------------------------------------------------------- 1. BEACH: REGGAE / DUB TROPICAL

    private static void RenderBeachReggae(TrackSpec spec, int loopFrames, int totalFrames, float[] stereo, float[] overflow)
    {
        // G | G | Em | Em | C | C | D | D7  (86 BPM)
        int[][] chords =
        [
            [55, 59, 62], [55, 59, 62],
            [52, 55, 59], [52, 55, 59],
            [48, 52, 55], [48, 52, 55],
            [50, 54, 57], [50, 54, 57, 60],
        ];
        int[] bassRoots = [43, 43, 40, 40, 36, 36, 38, 38]; // G2, E2, C2, D2
        int[] bassFifths = [38, 38, 35, 35, 43, 43, 45, 45];

        // Sunny tropical steel-pan melody (0 = rest).
        int[] melody =
        [
            // Bar 1 (G)
            0, 0, 74, 0, 0, 0, 71, 0, 74, 0, 76, 0, 74, 0, 71, 0,
            // Bar 2 (G)
            67, 0, 0, 0, 71, 0, 74, 0, 79, 0, 0, 0, 76, 0, 74, 0,
            // Bar 3 (Em)
            71, 0, 0, 0, 74, 0, 71, 0, 67, 0, 64, 0, 67, 0, 71, 0,
            // Bar 4 (Em)
            71, 0, 67, 0, 64, 0, 0, 0, 0, 0, 67, 0, 71, 0, 74, 0,
            // Bar 5 (C)
            76, 0, 0, 0, 72, 0, 76, 0, 79, 0, 0, 0, 76, 0, 72, 0,
            // Bar 6 (C)
            74, 0, 72, 0, 67, 0, 0, 0, 72, 0, 0, 0, 76, 0, 74, 0,
            // Bar 7 (D)
            74, 0, 0, 0, 69, 0, 74, 0, 78, 0, 0, 0, 74, 0, 69, 0,
            // Bar 8 (D7)
            72, 0, 71, 0, 69, 0, 66, 0, 69, 0, 0, 0, 0, 0, 71, 0,
        ];

        int totalSteps = BuildStepTable(spec.Bars, loopFrames, spec.Swing, out var stepFrames);
        int beatFrames = (int)MathF.Round(60f / spec.Bpm * Sr);
        var dubDelay = new StereoDelay((int)(beatFrames * 0.75f), beatFrames); // dotted-8th L / quarter R dub echo!

        DrumVoices drums = default;
        drums.Reset();
        SvfFilter bassLp = default, skankHp = default, organLp = default;
        uint rng = 0xB3AC4001u;

        float bassHz = 98f, bassPh = 0f, bassAge = 10f, bassDur = 0.2f;
        float skankAge = 10f;
        float[] skankPh = new float[4];
        int[] skankChord = chords[0];
        float organAge = 10f;
        float[] organPh = new float[4];
        int[] organChord = chords[0];
        float leadHz = 392f, leadPh = 0f, leadAge = 10f;

        int nextStep = 0;
        int passOffset = 0;
        float dt = 1f / Sr;

        for (int f = 0; f < totalFrames; f++)
        {
            if (f == loopFrames) { nextStep = 0; passOffset = loopFrames; }
            if (nextStep < totalSteps && f - passOffset >= stepFrames[nextStep])
            {
                int bar = nextStep / StepsPerBar;
                int s = nextStep % StepsPerBar;
                var ch = chords[bar];

                // Authentic one-drop reggae drums: kick + rimshot drop hard on beat 3 (step 8).
                if (s == 8) { drums.TriggerKick(110f); drums.TriggerRim(); }
                if (s == 14 && (bar % 2 == 1)) drums.TriggerKick(96f);
                if (s == 0 && bar == 0) drums.TriggerCrash();
                if (s % 2 == 0) drums.TriggerHat(open: s == 10);
                else if (s == 7 || s == 15) drums.TriggerHat(open: false);

                // Iconic offbeat guitar SKANK (beats "and" of 1, 2, 3, 4 -> steps 2, 6, 10, 14).
                if (s is 2 or 6 or 10 or 14)
                {
                    skankChord = ch;
                    skankAge = 0f;
                }
                else if ((s == 3 || s == 11) && bar % 2 == 1)
                {
                    // Occasional upbeat double-skank feel.
                    skankChord = ch;
                    skankAge = 0.02f;
                }

                // Hammond organ "bubble" syncopation around the skank.
                if (s is 1 or 3 or 5 or 7 or 9 or 11 or 13 or 15)
                {
                    organChord = ch;
                    organAge = 0f;
                }

                // Deep dub bass: breathes on beat 1 of odd bars, hits hard on offbeats & beat 3.
                int root = bassRoots[bar];
                int fifth = bassFifths[bar];
                if (s == 0 && bar % 2 == 0) { bassHz = SynthDsp.MidiToHz(root); bassAge = 0f; bassDur = 0.38f; }
                else if (s == 6) { bassHz = SynthDsp.MidiToHz(fifth); bassAge = 0f; bassDur = 0.24f; }
                else if (s == 8) { bassHz = SynthDsp.MidiToHz(root); bassAge = 0f; bassDur = 0.42f; }
                else if (s == 12) { bassHz = SynthDsp.MidiToHz(root + 7); bassAge = 0f; bassDur = 0.24f; }
                else if (s == 14) { bassHz = SynthDsp.MidiToHz(root + (bar % 2 == 0 ? 5 : 3)); bassAge = 0f; bassDur = 0.20f; }

                int note = melody[nextStep];
                if (note > 0)
                {
                    leadHz = SynthDsp.MidiToHz(note);
                    leadAge = 0f;
                }

                nextStep++;
            }

            float drumC = drums.Step(ref rng, out float rim, out float hat, out float _);

            // Round dub bass.
            float bass = 0f;
            if (bassAge < bassDur + 0.2f)
            {
                bassPh += bassHz * dt;
                float raw = SynthDsp.Sine(bassPh) * 0.85f + SynthDsp.Triangle(bassPh) * 0.35f;
                float env = MathF.Min(1f, bassAge * 110f) * MathF.Exp(-bassAge * (bassAge < bassDur ? 3.2f : 12f));
                bass = bassLp.LowPass(raw, 280f, 0.9f) * env;
                bassAge += dt;
            }

            // Crisp offbeat reggae skank guitar (panned right + dub echo).
            float skank = 0f;
            if (skankAge < 0.14f)
            {
                float sum = 0f;
                for (int i = 0; i < skankChord.Length; i++)
                {
                    float hz = SynthDsp.MidiToHz(skankChord[i] + 12);
                    skankPh[i] += hz * dt;
                    sum += SynthDsp.Saw(skankPh[i], hz * dt) * 0.28f;
                }
                float env = MathF.Min(1f, skankAge * 450f) * MathF.Exp(-skankAge * 26f);
                skank = skankHp.HighPass(sum, 650f, 0.8f) * env;
                skankAge += dt;
            }

            // Hammond organ bubble (panned left).
            float organ = 0f;
            if (organAge < 0.18f)
            {
                float sum = 0f;
                for (int i = 0; i < organChord.Length; i++)
                {
                    float hz = SynthDsp.MidiToHz(organChord[i]);
                    organPh[i] += hz * dt;
                    sum += SynthDsp.Organ(organPh[i]) * 0.30f;
                }
                float env = MathF.Sin(MathF.PI * Math.Min(1f, organAge / 0.15f)) * MathF.Exp(-organAge * 8.5f);
                organ = organLp.LowPass(sum, 1450f, 0.8f) * env;
                organAge += dt;
            }

            // Tropical steel-pan melody.
            float lead = 0f;
            if (leadAge < 0.55f)
            {
                leadPh += leadHz * dt;
                lead = SynthDsp.SteelPan(leadPh, leadAge) * MathF.Min(1f, leadAge * 240f) * MathF.Exp(-leadAge * 5.2f);
                leadAge += dt;
            }

            // Dub echo on skank + steel pan!
            float sendL = skank * 0.16f + lead * 0.36f;
            float sendR = skank * 0.42f + lead * 0.18f;
            dubDelay.Process(sendL, sendR, feedback: 0.38f, toneLp: 0.22f, crossFeed: 0.28f, out float wetL, out float wetR);

            float outL = drumC * 0.52f + rim * 0.28f + hat * 0.18f + bass * 0.56f + organ * 0.44f + skank * 0.24f + lead * 0.28f + wetL * 0.48f;
            float outR = drumC * 0.52f + rim * 0.36f + hat * 0.24f + bass * 0.56f + organ * 0.18f + skank * 0.62f + lead * 0.38f + wetR * 0.48f;
            WriteStereoFrame(stereo, overflow, f, loopFrames, outL, outR);
        }
    }

    // ---------------------------------------------------------------- 2. SWAMP: BAYOU CARTOON

    private static void RenderSwampBayou(TrackSpec spec, int loopFrames, int totalFrames, float[] stereo, float[] overflow)
    {
        // Dm | Dm | G7 | Dm | Bb | A7 | Dm | A7  (114 BPM)
        int[][] chords =
        [
            [50, 53, 57], [50, 53, 57],
            [55, 59, 62, 65], [50, 53, 57],
            [46, 50, 53], [45, 49, 52, 55],
            [50, 53, 57], [45, 49, 52, 55],
        ];
        int[] bassNotes = [38, 38, 43, 38, 34, 33, 38, 33];

        // Mischievous bayou cartoon clarinet melody.
        int[] melody =
        [
            62, 0, 65, 67, 69, 0, 67, 0, 65, 0, 62, 0, 60, 0, 62, 0,
            62, 0, 69, 0, 68, 0, 67, 0, 65, 0, 64, 0, 62, 0, 0, 0,
            67, 0, 71, 0, 74, 0, 72, 0, 71, 0, 67, 0, 65, 0, 67, 0,
            69, 0, 65, 0, 62, 0, 65, 0, 62, 0, 0, 0, 64, 0, 65, 0,
            70, 0, 65, 0, 62, 0, 65, 0, 70, 0, 72, 0, 70, 0, 65, 0,
            69, 0, 64, 0, 61, 0, 64, 0, 69, 0, 71, 0, 73, 0, 0, 0,
            74, 0, 72, 0, 69, 0, 65, 0, 67, 0, 65, 0, 62, 0, 0, 0,
            64, 0, 65, 0, 67, 0, 69, 0, 73, 0, 69, 0, 64, 0, 0, 0,
        ];

        int totalSteps = BuildStepTable(spec.Bars, loopFrames, spec.Swing, out var stepFrames);
        int beatFrames = (int)MathF.Round(60f / spec.Bpm * Sr);
        var delay = new StereoDelay(beatFrames / 2, (int)(beatFrames * 0.75f));

        DrumVoices drums = default;
        drums.Reset();
        SvfFilter bassLp = default, leadBp = default;
        uint rng = 0x54A39002u;

        float bassHz = 73f, bassPh = 0f, bassAge = 10f;
        float banjoAge = 10f;
        float[] banjoPh = new float[4];
        int[] banjoChord = chords[0];
        float leadHz = 293.66f, leadPh = 0f, leadAge = 10f;

        int nextStep = 0;
        int passOffset = 0;
        float dt = 1f / Sr;

        for (int f = 0; f < totalFrames; f++)
        {
            if (f == loopFrames) { nextStep = 0; passOffset = loopFrames; }
            if (nextStep < totalSteps && f - passOffset >= stepFrames[nextStep])
            {
                int bar = nextStep / StepsPerBar;
                int s = nextStep % StepsPerBar;

                if (s is 0 or 8) drums.TriggerKick(132f);
                if (s is 4 or 12) drums.TriggerSnare();
                if (s is 2 or 6 or 10 or 14) drums.TriggerHat();
                if (s == 11 && bar % 2 == 0) drums.TriggerClick(540f); // frog / woodblock pop
                if (s == 15 && bar % 2 == 1) drums.TriggerClick(420f);

                // Bouncy oom-pah swamp tuba bass.
                if (s is 0 or 4 or 8 or 12)
                {
                    int shift = (s is 4 or 12) ? 7 : 0;
                    bassHz = SynthDsp.MidiToHz(bassNotes[bar] + shift);
                    bassAge = 0f;
                }

                // Plucky banjo/marimba on upbeat bounces.
                if (s is 2 or 6 or 10 or 14)
                {
                    banjoChord = chords[bar];
                    banjoAge = 0f;
                }

                int note = melody[nextStep];
                if (note > 0) { leadHz = SynthDsp.MidiToHz(note); leadAge = 0f; }

                nextStep++;
            }

            float drumC = drums.Step(ref rng, out float _, out float hat, out float snare);

            float bass = 0f;
            if (bassAge < 0.28f)
            {
                bassPh += bassHz * dt;
                float raw = SynthDsp.Saw(bassPh, bassHz * dt) * 0.6f + SynthDsp.Sine(bassPh) * 0.6f;
                bass = bassLp.LowPass(raw, 420f, 1.3f) * MathF.Exp(-bassAge * 7.8f);
                bassAge += dt;
            }

            float banjo = 0f;
            if (banjoAge < 0.16f)
            {
                float sum = 0f;
                for (int i = 0; i < banjoChord.Length; i++)
                {
                    float hz = SynthDsp.MidiToHz(banjoChord[i] + 12);
                    banjoPh[i] += hz * dt;
                    sum += SynthDsp.Triangle(banjoPh[i]) * 0.34f;
                }
                banjo = sum * MathF.Exp(-banjoAge * 17f);
                banjoAge += dt;
            }

            float lead = 0f;
            if (leadAge < 0.34f)
            {
                float vib = MathF.Sin(SynthDsp.TwoPi * 5.8f * leadAge) * 0.008f;
                float hz = leadHz * (1f + vib);
                leadPh += hz * dt;
                float wood = SynthDsp.Pulse(leadPh, hz * dt, 0.42f) * 0.55f + SynthDsp.Triangle(leadPh) * 0.45f;
                lead = leadBp.BandPass(wood, hz * 2.2f, 1.0f) * MathF.Min(1f, leadAge * 120f) * MathF.Exp(-leadAge * 5.5f);
                leadAge += dt;
            }

            delay.Process(banjo * 0.25f, lead * 0.25f, feedback: 0.26f, toneLp: 0.28f, crossFeed: 0.22f, out float wetL, out float wetR);

            float outL = drumC * 0.48f + snare * 0.30f + hat * 0.18f + bass * 0.54f + banjo * 0.52f + lead * 0.36f + wetL * 0.30f;
            float outR = drumC * 0.48f + snare * 0.34f + hat * 0.24f + bass * 0.54f + banjo * 0.26f + lead * 0.52f + wetR * 0.30f;
            WriteStereoFrame(stereo, overflow, f, loopFrames, outL, outR);
        }
    }

    // ---------------------------------------------------------------- 3. HELL: VOLCANIC ROCK / METAL

    private static void RenderHellRock(TrackSpec spec, int loopFrames, int totalFrames, float[] stereo, float[] overflow)
    {
        // Em | Em | F | Em | C | D | F | B7  (142 BPM, E phrygian)
        int[] roots = [40, 40, 41, 40, 36, 38, 41, 35]; // E2, F2, C2, D2, B1
        int[] lead =
        [
            64, 0, 65, 0, 67, 0, 64, 0, 71, 0, 69, 0, 67, 0, 65, 0,
            64, 0, 64, 65, 64, 0, 62, 0, 64, 0, 0, 0, 0, 0, 67, 0,
            65, 0, 69, 0, 72, 0, 69, 0, 71, 0, 69, 0, 65, 0, 64, 0,
            64, 0, 67, 0, 71, 0, 72, 0, 71, 0, 67, 0, 65, 0, 64, 0,
            72, 0, 71, 0, 69, 0, 67, 0, 64, 0, 67, 0, 72, 0, 0, 0,
            74, 0, 72, 0, 71, 0, 69, 0, 67, 0, 69, 0, 71, 0, 0, 0,
            72, 0, 72, 0, 71, 0, 69, 0, 65, 0, 69, 0, 72, 0, 76, 0,
            75, 0, 71, 0, 69, 0, 66, 0, 71, 0, 75, 0, 76, 0, 0, 0,
        ];

        int totalSteps = BuildStepTable(spec.Bars, loopFrames, spec.Swing, out var stepFrames);
        int beatFrames = (int)MathF.Round(60f / spec.Bpm * Sr);
        var delay = new StereoDelay(beatFrames / 2, beatFrames);

        DrumVoices drums = default;
        drums.Reset();
        SvfFilter cabL = default, cabR = default, leadLp = default;
        uint rng = 0x666E0003u;

        float gtrHz = 82.4f, gtrPhL = 0f, gtrPhR = 0.008f, gtrAge = 10f;
        float bassPh = 0f;
        float leadHz = 329.6f, leadPh = 0f, leadAge = 10f;

        int nextStep = 0;
        int passOffset = 0;
        float dt = 1f / Sr;

        for (int f = 0; f < totalFrames; f++)
        {
            if (f == loopFrames) { nextStep = 0; passOffset = loopFrames; }
            if (nextStep < totalSteps && f - passOffset >= stepFrames[nextStep])
            {
                int bar = nextStep / StepsPerBar;
                int s = nextStep % StepsPerBar;

                // Driving double-kick rock beat.
                if (s is 0 or 6 or 8 or 10 or 14) drums.TriggerKick(145f);
                if (s is 4 or 12) drums.TriggerSnare();
                if (s % 2 == 0) drums.TriggerHat(open: s == 0 && bar % 2 == 1);
                if (s == 0 && (bar == 0 || bar == 4)) drums.TriggerCrash();

                // Chugging power chords (root + fifth).
                if (s is 0 or 2 or 6 or 8 or 10 or 12 or 14)
                {
                    gtrHz = SynthDsp.MidiToHz(roots[bar]);
                    gtrAge = 0f;
                }

                int note = lead[nextStep];
                if (note > 0) { leadHz = SynthDsp.MidiToHz(note); leadAge = 0f; }

                nextStep++;
            }

            float drumC = drums.Step(ref rng, out float _, out float hat, out float snare);

            float gtrL = 0f, gtrR = 0f, bass = 0f;
            if (gtrAge < 0.24f)
            {
                float fifth = gtrHz * 1.4983f;
                gtrPhL += gtrHz * dt;
                gtrPhR += gtrHz * 1.0045f * dt;
                float rawL = SynthDsp.Saw(gtrPhL, gtrHz * dt) + 0.7f * SynthDsp.Saw(gtrPhL * 1.4983f, fifth * dt);
                float rawR = SynthDsp.Saw(gtrPhR, gtrHz * dt) + 0.7f * SynthDsp.Saw(gtrPhR * 1.4983f, fifth * dt);
                float env = MathF.Exp(-gtrAge * 10.5f);
                gtrL = cabL.LowPass(SynthDsp.SoftClip(rawL * 2.4f), 2600f, 1.0f) * env;
                gtrR = cabR.LowPass(SynthDsp.SoftClip(rawR * 2.4f), 2600f, 1.0f) * env;

                bassPh += gtrHz * 0.5f * dt;
                bass = SynthDsp.SoftClip(SynthDsp.Triangle(bassPh) * 1.6f) * MathF.Exp(-gtrAge * 8.5f);
                gtrAge += dt;
            }

            float leadS = 0f;
            if (leadAge < 0.30f)
            {
                float vib = MathF.Sin(SynthDsp.TwoPi * 7.2f * leadAge) * 0.01f;
                float hz = leadHz * (1f + vib);
                leadPh += hz * dt;
                leadS = leadLp.LowPass(SynthDsp.SoftClip(SynthDsp.Saw(leadPh, hz * dt) * 1.8f), 3200f, 1.1f)
                        * MathF.Min(1f, leadAge * 160f) * MathF.Exp(-leadAge * 5.0f);
                leadAge += dt;
            }

            delay.Process(leadS * 0.30f, leadS * 0.22f, feedback: 0.28f, toneLp: 0.25f, crossFeed: 0.35f, out float wetL, out float wetR);

            float outL = drumC * 0.54f + snare * 0.38f + hat * 0.16f + bass * 0.42f + gtrL * 0.42f + gtrR * 0.12f + leadS * 0.28f + wetL * 0.28f;
            float outR = drumC * 0.54f + snare * 0.42f + hat * 0.22f + bass * 0.42f + gtrR * 0.42f + gtrL * 0.12f + leadS * 0.36f + wetR * 0.28f;
            WriteStereoFrame(stereo, overflow, f, loopFrames, outL, outR);
        }
    }

    // ---------------------------------------------------------------- 4. BOSS: ELECTRO-METAL SYMPHONIC

    private static void RenderBossMetal(TrackSpec spec, int loopFrames, int totalFrames, float[] stereo, float[] overflow)
    {
        // Cm | Ab | Fm | G7 | Cm | Bb | Ab | G7  (162 BPM, C harmonic minor)
        int[] roots = [36, 32, 29, 31, 36, 34, 32, 31];
        int[][] stabs =
        [
            [48, 51, 55], [44, 48, 51], [41, 44, 48], [43, 47, 50, 53],
            [48, 51, 55], [46, 50, 53], [44, 48, 51], [43, 47, 50, 53],
        ];
        int[] lead =
        [
            72, 0, 75, 0, 79, 0, 75, 0, 74, 0, 72, 0, 71, 0, 72, 0,
            68, 0, 72, 0, 75, 0, 72, 0, 74, 0, 75, 0, 79, 0, 0, 0,
            77, 0, 75, 0, 72, 0, 68, 0, 72, 0, 75, 0, 77, 0, 79, 0,
            79, 0, 74, 0, 71, 0, 74, 0, 79, 0, 80, 0, 83, 0, 0, 0,
            84, 0, 79, 0, 75, 0, 72, 0, 75, 0, 79, 0, 84, 0, 0, 0,
            82, 0, 77, 0, 74, 0, 70, 0, 74, 0, 77, 0, 82, 0, 0, 0,
            80, 0, 75, 0, 72, 0, 68, 0, 72, 0, 75, 0, 80, 0, 83, 0,
            83, 0, 79, 0, 74, 0, 71, 0, 74, 0, 79, 0, 83, 82, 80, 79,
        ];

        int totalSteps = BuildStepTable(spec.Bars, loopFrames, spec.Swing, out var stepFrames);
        int beatFrames = (int)MathF.Round(60f / spec.Bpm * Sr);
        var delay = new StereoDelay(beatFrames / 2, (int)(beatFrames * 0.75f));

        DrumVoices drums = default;
        drums.Reset();
        SvfFilter bassLp = default, stabLp = default;
        uint rng = 0xB0550004u;

        float bassHz = 65.4f, bassPh = 0f, bassAge = 10f;
        float stabAge = 10f;
        float[] stabPh = new float[4];
        int[] stabChord = stabs[0];
        float leadHz = 523.25f, leadPh = 0f, leadAge = 10f;

        int nextStep = 0;
        int passOffset = 0;
        float dt = 1f / Sr;

        for (int f = 0; f < totalFrames; f++)
        {
            if (f == loopFrames) { nextStep = 0; passOffset = loopFrames; }
            if (nextStep < totalSteps && f - passOffset >= stepFrames[nextStep])
            {
                int bar = nextStep / StepsPerBar;
                int s = nextStep % StepsPerBar;

                // Thrash double-kick + dramatic snare rolls at bars 4 and 8.
                if (s % 2 == 0) drums.TriggerKick(158f);
                if (s is 4 or 12 || ((bar == 3 || bar == 7) && s >= 12)) drums.TriggerSnare();
                if (s % 2 == 1) drums.TriggerHat();
                if (s == 0 && (bar == 0 || bar == 4 || bar == 7)) drums.TriggerCrash();

                // Galloping octave bass on every 16th note.
                int oct = (s % 4 == 2) ? 12 : 0;
                bassHz = SynthDsp.MidiToHz(roots[bar] + oct);
                bassAge = 0f;

                // Dramatic brass/organ stabs.
                if (s is 0 or 6 or 12)
                {
                    stabChord = stabs[bar];
                    stabAge = 0f;
                }

                int note = lead[nextStep];
                if (note > 0) { leadHz = SynthDsp.MidiToHz(note); leadAge = 0f; }

                nextStep++;
            }

            float drumC = drums.Step(ref rng, out float _, out float hat, out float snare);

            float bass = 0f;
            if (bassAge < 0.14f)
            {
                bassPh += bassHz * dt;
                bass = bassLp.LowPass(SynthDsp.SoftClip(SynthDsp.Saw(bassPh, bassHz * dt) * 1.9f), 680f, 1.4f) * MathF.Exp(-bassAge * 14f);
                bassAge += dt;
            }

            float stab = 0f;
            if (stabAge < 0.28f)
            {
                float sum = 0f;
                for (int i = 0; i < stabChord.Length; i++)
                {
                    float hz = SynthDsp.MidiToHz(stabChord[i]);
                    stabPh[i] += hz * dt;
                    sum += SynthDsp.Organ(stabPh[i]) * 0.30f + SynthDsp.Saw(stabPh[i], hz * dt) * 0.14f;
                }
                stab = stabLp.LowPass(SynthDsp.SoftClip(sum * 1.6f), 2200f, 1.0f) * MathF.Exp(-stabAge * 7.5f);
                stabAge += dt;
            }

            float leadS = 0f;
            if (leadAge < 0.25f)
            {
                leadPh += leadHz * dt;
                leadS = SynthDsp.SoftClip(SynthDsp.Pulse(leadPh, leadHz * dt, 0.32f) * 1.3f + SynthDsp.Saw(leadPh * 1.003f, leadHz * dt) * 0.7f)
                        * MathF.Min(1f, leadAge * 200f) * MathF.Exp(-leadAge * 5.8f);
                leadAge += dt;
            }

            delay.Process(stab * 0.24f + leadS * 0.22f, stab * 0.24f + leadS * 0.26f, feedback: 0.26f, toneLp: 0.26f, crossFeed: 0.32f, out float wetL, out float wetR);

            float outL = drumC * 0.56f + snare * 0.40f + hat * 0.16f + bass * 0.48f + stab * 0.44f + leadS * 0.24f + wetL * 0.26f;
            float outR = drumC * 0.56f + snare * 0.42f + hat * 0.22f + bass * 0.48f + stab * 0.32f + leadS * 0.34f + wetR * 0.26f;
            WriteStereoFrame(stereo, overflow, f, loopFrames, outL, outR);
        }
    }

    // ---------------------------------------------------------------- 5. WORLD MAP: CARTOON ADVENTURE

    private static void RenderWorldMap(TrackSpec spec, int loopFrames, int totalFrames, float[] stereo, float[] overflow)
    {
        // F | C | Dm | Bb | F | C | Bb | C7  (108 BPM, F major)
        int[][] chords =
        [
            [53, 57, 60], [48, 52, 55],
            [50, 53, 57], [46, 50, 53],
            [53, 57, 60], [48, 52, 55],
            [46, 50, 53], [48, 52, 55, 58],
        ];
        int[] bassRoots = [41, 36, 38, 34, 41, 36, 34, 36];
        int[] melody =
        [
            65, 0, 69, 0, 72, 0, 69, 0, 74, 0, 72, 0, 69, 0, 0, 0,
            67, 0, 72, 0, 76, 0, 74, 0, 72, 0, 67, 0, 0, 0, 0, 0,
            69, 0, 74, 0, 72, 0, 69, 0, 65, 0, 69, 0, 72, 0, 0, 0,
            70, 0, 69, 0, 67, 0, 65, 0, 67, 0, 0, 0, 0, 0, 0, 0,
            65, 0, 69, 0, 72, 0, 77, 0, 76, 0, 74, 0, 72, 0, 0, 0,
            72, 0, 76, 0, 79, 0, 76, 0, 74, 0, 72, 0, 67, 0, 0, 0,
            70, 0, 74, 0, 77, 0, 74, 0, 72, 0, 70, 0, 65, 0, 0, 0,
            67, 0, 70, 0, 72, 0, 76, 0, 72, 0, 0, 0, 69, 0, 67, 0,
        ];

        int totalSteps = BuildStepTable(spec.Bars, loopFrames, spec.Swing, out var stepFrames);
        int beatFrames = (int)MathF.Round(60f / spec.Bpm * Sr);
        var delay = new StereoDelay(beatFrames / 2, (int)(beatFrames * 0.75f));

        DrumVoices drums = default;
        drums.Reset();
        uint rng = 0xAA990005u;

        float bassHz = 87f, bassPh = 0f, bassAge = 10f;
        float arpHz = 349f, arpPh = 0f, arpAge = 10f;
        float arpPan = 0f;
        float leadHz = 349f, leadPh = 0f, leadAge = 10f;

        int nextStep = 0;
        int passOffset = 0;
        float dt = 1f / Sr;

        for (int f = 0; f < totalFrames; f++)
        {
            if (f == loopFrames) { nextStep = 0; passOffset = loopFrames; }
            if (nextStep < totalSteps && f - passOffset >= stepFrames[nextStep])
            {
                int bar = nextStep / StepsPerBar;
                int s = nextStep % StepsPerBar;

                if (s is 0 or 8) drums.TriggerKick(118f);
                if (s is 4 or 12) drums.TriggerRim();
                if (s % 4 == 2) drums.TriggerHat();

                if (s is 0 or 4 or 8 or 12)
                {
                    int shift = s is 4 or 12 ? 7 : 0;
                    bassHz = SynthDsp.MidiToHz(bassRoots[bar] + shift);
                    bassAge = 0f;
                }

                // Cheerful stereo marimba arpeggio.
                if (s % 2 == 0)
                {
                    var ch = chords[bar];
                    int tone = ch[(s / 2) % ch.Length] + 12;
                    arpHz = SynthDsp.MidiToHz(tone);
                    arpAge = 0f;
                    arpPan = (s % 4 == 0) ? -0.45f : 0.45f;
                }

                int note = melody[nextStep];
                if (note > 0) { leadHz = SynthDsp.MidiToHz(note); leadAge = 0f; }

                nextStep++;
            }

            float drumC = drums.Step(ref rng, out float rim, out float hat, out float _);

            float bass = 0f;
            if (bassAge < 0.25f)
            {
                bassPh += bassHz * dt;
                bass = (SynthDsp.Triangle(bassPh) * 0.7f + SynthDsp.Sine(bassPh) * 0.5f) * MathF.Exp(-bassAge * 10f);
                bassAge += dt;
            }

            float arp = 0f;
            if (arpAge < 0.22f)
            {
                arpPh += arpHz * dt;
                arp = SynthDsp.SteelPan(arpPh, arpAge) * MathF.Exp(-arpAge * 12f);
                arpAge += dt;
            }

            float lead = 0f;
            if (leadAge < 0.40f)
            {
                float vib = MathF.Sin(SynthDsp.TwoPi * 5.2f * leadAge) * 0.006f;
                leadPh += leadHz * (1f + vib) * dt;
                lead = (SynthDsp.Sine(leadPh) * 0.78f + SynthDsp.Triangle(leadPh * 2f) * 0.16f)
                       * MathF.Min(1f, leadAge * 90f) * MathF.Exp(-leadAge * 4.5f);
                leadAge += dt;
            }

            float arpL = arp * (0.5f - arpPan * 0.5f);
            float arpR = arp * (0.5f + arpPan * 0.5f);
            delay.Process(arpL * 0.35f + lead * 0.16f, arpR * 0.35f + lead * 0.24f, feedback: 0.28f, toneLp: 0.25f, crossFeed: 0.24f, out float wetL, out float wetR);

            float outL = drumC * 0.40f + rim * 0.24f + hat * 0.16f + bass * 0.48f + arpL * 0.52f + lead * 0.38f + wetL * 0.32f;
            float outR = drumC * 0.40f + rim * 0.28f + hat * 0.20f + bass * 0.48f + arpR * 0.52f + lead * 0.42f + wetR * 0.32f;
            WriteStereoFrame(stereo, overflow, f, loopFrames, outL, outR);
        }
    }
}
