namespace EddyBoomOver.Core.Audio;

/// <summary>Procedural cartoon SFX synthesizer covering every SfxId (AU-01).</summary>
public static class SfxSynthesizer
{
    private const int Sr = SynthDsp.SampleRate;

    public static AudioClip Synthesize(SfxId id)
    {
        float[] samples = id switch
        {
            // Movement
            SfxId.Jump => Jump(),
            SfxId.DoubleJump => DoubleJump(),
            SfxId.Land => Land(),
            SfxId.SpringBounce => SpringBounce(),
            SfxId.DropThrough => DropThrough(),

            // Combat
            SfxId.BatSwing => BatSwing(),
            SfxId.BatWhack => BatWhack(),
            SfxId.BatClang => BatClang(),
            SfxId.BatBonk => BatBonk(),
            SfxId.StompBounce => StompBounce(),
            SfxId.Shove => Shove(),

            // Bombs & explosions
            SfxId.FuseLit => FuseLit(),
            SfxId.TntPrime => TntPrime(),
            SfxId.DefuseSnip => DefuseSnip(),
            SfxId.DefuseNoKit => DefuseNoKit(),
            SfxId.Explosion => Explosion(),
            SfxId.Splash => Splash(),
            SfxId.GrenadeThrow => GrenadeThrow(),
            SfxId.ReturnToSender => ReturnToSender(),
            SfxId.Pop => Pop(),

            // Collectibles & progression
            SfxId.GoldenKitten => GoldenKitten(),
            SfxId.Tacocat => Tacocat(),
            SfxId.DefuseKit => DefuseKit(),
            SfxId.Checkpoint => Checkpoint(),
            SfxId.LevelComplete => LevelComplete(),

            // Magic
            SfxId.MagicPickup => MagicPickup(),
            SfxId.PotionDrink => PotionDrink(),
            SfxId.MagicCastGood => MagicCastGood(),
            SfxId.MagicCastBad => MagicCastBad(),
            SfxId.MagicHex => MagicHex(),
            SfxId.MagicFireball => MagicFireball(),
            SfxId.GiantNoteWarn => GiantNoteWarn(),
            SfxId.GiantNoteCrush => GiantNoteCrush(),
            SfxId.MagicTeleport => MagicTeleport(),
            SfxId.MagicWearOff => MagicWearOff(),
            SfxId.MonsterCrunch => MonsterCrunch(),

            // Boss
            SfxId.BossRoar => BossRoar(),
            SfxId.BossLaserTelegraph => BossLaserTelegraph(),
            SfxId.BossLaserFire => BossLaserFire(),
            SfxId.BossStun => BossStun(),
            SfxId.BossButtonZap => BossButtonZap(),
            SfxId.BossDefeat => BossDefeat(),

            // Death & respawn
            SfxId.DeathCartoon => DeathCartoon(),
            SfxId.DeathBurn => DeathBurn(),
            SfxId.DeathSplash => DeathSplash(),
            SfxId.DeathChomp => DeathChomp(),
            SfxId.Respawn => Respawn(),

            // Intro / title
            SfxId.TitleFuse => TitleFuse(),
            SfxId.TitleStinger => TitleStinger(),
            SfxId.TitleStart => TitleStart(),

            // UI & tips
            SfxId.UiMove => UiMove(),
            SfxId.UiConfirm => UiConfirm(),
            SfxId.UiLocked => UiLocked(),
            SfxId.UiPause => UiPause(),
            SfxId.UiUnpause => UiUnpause(),
            SfxId.TipOpen => TipOpen(),
            SfxId.TipClose => TipClose(),

            _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Unhandled SfxId"),
        };

        SynthDsp.ApplyEdgeFades(samples, 48, 128);
        SynthDsp.Normalize(samples, 0.86f);
        return new AudioClip(Sr, 1, samples.Length, samples);
    }

    private static float[] Buf(float seconds) => new float[Math.Max(1200, (int)(seconds * Sr))];

    // ---------------------------------------------------------------- movement

    private static float[] Jump()
    {
        var s = Buf(0.18f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float u = i / (float)s.Length;
            float freq = 210f + 440f * MathF.Pow(u, 0.72f);
            p += freq / Sr;
            float env = MathF.Sin(MathF.PI * u) * MathF.Exp(-t * 6.5f);
            s[i] = (0.68f * SynthDsp.Sine(p) + 0.32f * SynthDsp.Triangle(p * 1.002f)) * env;
        }
        return s;
    }

    private static float[] DoubleJump()
    {
        var s = Buf(0.22f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float u = i / (float)s.Length;
            float freq = u < 0.42f
                ? 360f + 360f * (u / 0.42f)
                : 520f + 560f * ((u - 0.42f) / 0.58f);
            p += freq / Sr;
            float env = (1f - u) * (u < 0.08f ? u / 0.08f : 1f);
            if (u > 0.38f && u < 0.44f) env *= 0.4f;
            s[i] = (0.6f * SynthDsp.Triangle(p) + 0.4f * SynthDsp.Pulse(p, freq / Sr, 0.3f)) * env;
        }
        return s;
    }

    private static float[] Land()
    {
        var s = Buf(0.14f);
        float p = 0f;
        uint rng = 12345u;
        SvfFilter lp = default;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float freq = 145f * MathF.Exp(-t * 19f) + 46f;
            p += freq / Sr;
            float thud = SynthDsp.Sine(p) * MathF.Exp(-t * 24f);
            float dust = lp.LowPass(SynthDsp.NextNoise(ref rng), 900f * MathF.Exp(-t * 10f) + 180f) * MathF.Exp(-t * 22f);
            s[i] = thud * 0.85f + dust * 0.55f;
        }
        return s;
    }

    private static float[] SpringBounce()
    {
        var s = Buf(0.38f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float u = i / (float)s.Length;
            float vibrato = MathF.Sin(SynthDsp.TwoPi * 19f * t) * 95f * MathF.Exp(-t * 4.5f);
            float freq = 190f + 460f * (1f - MathF.Exp(-t * 11f)) + vibrato;
            p += Math.Max(40f, freq) / Sr;
            float env = MathF.Exp(-t * 5.2f) * (1f - u * 0.25f);
            s[i] = (0.65f * SynthDsp.Sine(p) + 0.35f * SynthDsp.Saw(p, freq / Sr)) * env;
        }
        return s;
    }

    private static float[] DropThrough()
    {
        var s = Buf(0.14f);
        float p = 0f;
        uint rng = 777u;
        SvfFilter bp = default;
        for (int i = 0; i < s.Length; i++)
        {
            float u = i / (float)s.Length;
            float freq = 340f - 210f * u;
            p += freq / Sr;
            float whoosh = bp.BandPass(SynthDsp.NextNoise(ref rng), 1100f - 700f * u, 1.5f);
            s[i] = (0.5f * SynthDsp.Triangle(p) + 0.45f * whoosh) * (1f - u);
        }
        return s;
    }

    // ---------------------------------------------------------------- combat

    private static float[] BatSwing()
    {
        var s = Buf(0.16f);
        uint rng = 2222u;
        SvfFilter bp = default;
        for (int i = 0; i < s.Length; i++)
        {
            float u = i / (float)s.Length;
            float cutoff = 320f + 2200f * MathF.Sin(MathF.PI * u);
            float env = MathF.Pow(MathF.Sin(MathF.PI * u), 0.7f);
            s[i] = bp.BandPass(SynthDsp.NextNoise(ref rng), cutoff, 1.8f) * env;
        }
        return s;
    }

    private static float[] BatWhack()
    {
        var s = Buf(0.22f);
        float p = 0f;
        uint rng = 9182u;
        SvfFilter bp = default;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float freq = 520f * MathF.Exp(-t * 28f) + 125f;
            p += freq / Sr;
            float wood = SynthDsp.Sine(p) * MathF.Exp(-t * 17f) + 0.35f * SynthDsp.Triangle(p * 2.15f) * MathF.Exp(-t * 28f);
            float crack = bp.BandPass(SynthDsp.NextNoise(ref rng), 1850f, 1.1f) * MathF.Exp(-t * 48f);
            s[i] = SynthDsp.SoftClip(wood * 1.1f + crack * 1.25f);
        }
        return s;
    }

    private static float[] BatClang()
    {
        var s = Buf(0.42f);
        float p1 = 0f, p2 = 0f, p3 = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            p1 += 620f / Sr;
            p2 += 1412f / Sr;
            p3 += 2385f / Sr;
            float ring = 0.55f * SynthDsp.Sine(p1) * MathF.Exp(-t * 6.5f)
                       + 0.38f * SynthDsp.Sine(p2) * MathF.Exp(-t * 8.5f)
                       + 0.25f * SynthDsp.Sine(p3) * MathF.Exp(-t * 12f);
            s[i] = SynthDsp.SoftClip(ring * 1.2f);
        }
        return s;
    }

    private static float[] BatBonk()
    {
        var s = Buf(0.20f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float freq = 340f * MathF.Exp(-t * 22f) + 150f + 40f * MathF.Sin(SynthDsp.TwoPi * 36f * t) * MathF.Exp(-t * 15f);
            p += freq / Sr;
            s[i] = (0.75f * SynthDsp.Sine(p) + 0.25f * SynthDsp.Triangle(p * 1.6f)) * MathF.Exp(-t * 14f);
        }
        return s;
    }

    private static float[] StompBounce()
    {
        var s = Buf(0.24f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float freq = t < 0.05f ? 140f + t * 2400f : 260f + 380f * (1f - MathF.Exp(-(t - 0.05f) * 14f));
            p += freq / Sr;
            s[i] = (0.7f * SynthDsp.Sine(p) + 0.3f * SynthDsp.Triangle(p * 2f)) * MathF.Exp(-t * 9f);
        }
        return s;
    }

    private static float[] Shove()
    {
        var s = Buf(0.20f);
        float p = 0f;
        uint rng = 5511u;
        SvfFilter lp = default;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float freq = 165f - 80f * (t / 0.20f);
            p += Math.Max(45f, freq) / Sr;
            float grunt = SynthDsp.Saw(p, freq / Sr) * 0.45f + SynthDsp.Sine(p) * 0.55f;
            float puff = lp.LowPass(SynthDsp.NextNoise(ref rng), 550f) * 0.45f;
            s[i] = (grunt + puff) * MathF.Exp(-t * 13f);
        }
        return s;
    }

    // ---------------------------------------------------------------- bombs & explosions

    private static float[] FuseLit()
    {
        var s = Buf(0.32f);
        float p = 0f;
        uint rng = 3313u;
        SvfFilter hp = default;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float u = i / (float)s.Length;
            // Surprised cat meow sweep + fuse sizzle.
            float freq = u < 0.38f ? 420f + 560f * (u / 0.38f) : 980f - 460f * ((u - 0.38f) / 0.62f);
            freq += MathF.Sin(SynthDsp.TwoPi * 24f * t) * 24f;
            p += freq / Sr;
            float meow = (0.55f * SynthDsp.Saw(p, freq / Sr) + 0.45f * SynthDsp.Sine(p)) * MathF.Sin(MathF.PI * Math.Min(1f, u * 1.15f));
            float sizzle = hp.HighPass(SynthDsp.NextNoise(ref rng), 3400f) * 0.38f * (0.4f + 0.6f * (1f - u));
            s[i] = meow * 0.72f + sizzle;
        }
        return s;
    }

    private static float[] TntPrime()
    {
        var s = Buf(0.28f);
        float p = 0f;
        uint rng = 8181u;
        SvfFilter hp = default;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            bool tick = t < 0.055f || (t > 0.14f && t < 0.195f);
            float tone = 0f;
            if (tick)
            {
                float f = t < 0.1f ? 980f : 1320f;
                p += f / Sr;
                tone = SynthDsp.Pulse(p, f / Sr, 0.35f) * 0.6f;
            }
            float fizz = hp.HighPass(SynthDsp.NextNoise(ref rng), 4200f) * 0.25f;
            s[i] = tone + fizz;
        }
        return s;
    }

    private static float[] DefuseSnip()
    {
        var s = Buf(0.42f);
        uint rng = 4242u;
        SvfFilter hp = default;
        float[] notes = [659.25f, 783.99f, 1046.5f];
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float snip = t < 0.07f ? hp.HighPass(SynthDsp.NextNoise(ref rng), 3200f) * MathF.Exp(-t * 60f) : 0f;
            float chime = 0f;
            if (t >= 0.05f)
            {
                float nt = t - 0.05f;
                int idx = Math.Min(notes.Length - 1, (int)(nt / 0.075f));
                float local = nt - idx * 0.075f;
                p += notes[idx] / Sr;
                chime = (0.7f * SynthDsp.Sine(p) + 0.3f * SynthDsp.Triangle(p * 2f)) * MathF.Exp(-local * 7.5f);
            }
            s[i] = snip * 0.9f + chime * 0.8f;
        }
        return s;
    }

    private static float[] DefuseNoKit()
    {
        var s = Buf(0.28f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f = t < 0.13f ? 190f : 145f;
            p += f / Sr;
            float env = (t > 0.12f && t < 0.14f) ? 0.1f : MathF.Exp(-t * 3.5f);
            s[i] = SynthDsp.SoftClip(SynthDsp.Saw(p, f / Sr) * 0.65f + SynthDsp.Pulse(p * 0.5f, f * 0.5f / Sr) * 0.35f) * env;
        }
        return s;
    }

    private static float[] Explosion()
    {
        var s = Buf(0.72f);
        float p = 0f;
        uint rng = 1337u;
        SvfFilter lp = default;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f = 112f * MathF.Exp(-t * 8.5f) + 28f;
            p += f / Sr;
            float sub = SynthDsp.Sine(p) * MathF.Exp(-t * 5.2f) * 1.15f;
            float cutoff = 2800f * MathF.Exp(-t * 4.8f) + 120f;
            float roar = lp.LowPass(SynthDsp.NextNoise(ref rng), cutoff, 1.0f) * MathF.Exp(-t * 4.2f) * 1.35f;
            float crack = i < 1800 ? SynthDsp.NextNoise(ref rng) * (1f - i / 1800f) * 0.55f : 0f;
            s[i] = SynthDsp.SoftClip(sub + roar + crack);
        }
        return s;
    }

    private static float[] Splash()
    {
        var s = Buf(0.36f);
        uint rng = 9090u;
        SvfFilter bp = default;
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float u = i / (float)s.Length;
            float spray = bp.BandPass(SynthDsp.NextNoise(ref rng), 900f + 1600f * MathF.Sin(MathF.PI * u), 1.4f) * MathF.Exp(-t * 7.5f);
            float bubbleFreq = 260f + 320f * ((t * 11f) % 1f);
            p += bubbleFreq / Sr;
            float bubbles = SynthDsp.Sine(p) * MathF.Exp(-t * 9.5f) * 0.35f;
            s[i] = spray * 0.9f + bubbles;
        }
        return s;
    }

    private static float[] GrenadeThrow()
    {
        var s = Buf(0.22f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float u = i / (float)s.Length;
            float f = 220f + 460f * u * u;
            p += f / Sr;
            s[i] = SynthDsp.Triangle(p) * MathF.Sin(MathF.PI * u);
        }
        return s;
    }

    private static float[] ReturnToSender()
    {
        float[] notes = [523.25f, 659.25f, 783.99f, 1046.5f];
        return Arpeggio(notes, 0.065f, 0.45f, bright: true);
    }

    private static float[] Pop()
    {
        var s = Buf(0.11f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f = 240f + 560f * MathF.Exp(-t * 36f);
            p += f / Sr;
            s[i] = SynthDsp.Sine(p) * MathF.Exp(-t * 30f);
        }
        return s;
    }

    // ---------------------------------------------------------------- collectibles

    private static float[] GoldenKitten()
    {
        var s = Buf(0.24f);
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f = t < 0.055f ? 987.77f : 1318.51f; // B5 -> E6 coin/kitten chime
            p1 += f / Sr;
            p2 += (f * 2f) / Sr;
            float env = MathF.Exp(-t * 9.5f);
            s[i] = (0.72f * SynthDsp.Sine(p1) + 0.28f * SynthDsp.Sine(p2) * MathF.Exp(-t * 16f)) * env;
        }
        return s;
    }

    private static float[] Tacocat()
    {
        float[] notes = [587.33f, 739.99f, 880f, 1174.66f, 1479.98f];
        return Arpeggio(notes, 0.06f, 0.52f, bright: true);
    }

    private static float[] DefuseKit()
    {
        float[] notes = [523.25f, 659.25f, 987.77f];
        return Arpeggio(notes, 0.06f, 0.34f, bright: false);
    }

    private static float[] Checkpoint()
    {
        float[] notes = [523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f];
        return Arpeggio(notes, 0.075f, 0.65f, bright: true);
    }

    private static float[] LevelComplete()
    {
        var s = Buf(1.15f);
        float[] notes = [523.25f, 659.25f, 783.99f, 1046.50f, 783.99f, 1046.50f];
        float[] starts = [0.00f, 0.11f, 0.22f, 0.34f, 0.54f, 0.68f];
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            int idx = 0;
            for (int k = 0; k < starts.Length; k++)
                if (t >= starts[k]) idx = k;
            float lt = t - starts[idx];
            float f = notes[idx];
            p1 += f / Sr;
            p2 += (f * 0.5f) / Sr;
            float decay = idx == notes.Length - 1 ? 2.8f : 7.5f;
            float env = MathF.Exp(-lt * decay);
            s[i] = (0.55f * SynthDsp.Organ(p1) + 0.35f * SynthDsp.Triangle(p2) + 0.25f * SynthDsp.Sine(p1 * 2f)) * env;
        }
        return s;
    }

    // ---------------------------------------------------------------- magic

    private static float[] MagicPickup()
    {
        float[] notes = [659.25f, 830.61f, 987.77f, 1318.51f];
        return Arpeggio(notes, 0.055f, 0.44f, bright: true);
    }

    private static float[] PotionDrink()
    {
        var s = Buf(0.38f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            // Three cartoon glugs ("GLOP!").
            float cycle = (t * 8.5f) % 1f;
            float f = 220f + 360f * cycle * cycle;
            p += f / Sr;
            float env = MathF.Sin(MathF.PI * cycle) * MathF.Exp(-t * 2.2f);
            s[i] = SynthDsp.Sine(p) * env;
        }
        return s;
    }

    private static float[] MagicCastGood()
    {
        float[] notes = [523.25f, 659.25f, 783.99f, 987.77f, 1046.50f, 1318.51f];
        return Arpeggio(notes, 0.05f, 0.52f, bright: true);
    }

    private static float[] MagicCastBad()
    {
        var s = Buf(0.45f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float u = i / (float)s.Length;
            float f = 460f - 280f * u + MathF.Sin(SynthDsp.TwoPi * 16f * t) * 35f;
            p += Math.Max(60f, f) / Sr;
            s[i] = (0.6f * SynthDsp.Saw(p, f / Sr) + 0.4f * SynthDsp.Triangle(p * 1.49f)) * (1f - u * 0.7f);
        }
        return s;
    }

    private static float[] MagicHex()
    {
        var s = Buf(0.46f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f = 320f + 620f * MathF.Pow(t / 0.46f, 0.6f) + MathF.Sin(SynthDsp.TwoPi * 26f * t) * 90f;
            p += f / Sr;
            s[i] = (0.55f * SynthDsp.Sine(p) + 0.45f * SynthDsp.Pulse(p, f / Sr, 0.25f)) * MathF.Exp(-t * 4.5f);
        }
        return s;
    }

    private static float[] MagicFireball()
    {
        var s = Buf(0.48f);
        uint rng = 6161u;
        SvfFilter lp = default;
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float u = i / (float)s.Length;
            float f = 180f + 220f * MathF.Exp(-t * 6f);
            p += f / Sr;
            float whoosh = lp.LowPass(SynthDsp.NextNoise(ref rng), 500f + 2400f * (1f - u), 1.5f);
            s[i] = SynthDsp.SoftClip((whoosh * 1.3f + SynthDsp.Saw(p, f / Sr) * 0.4f) * MathF.Exp(-t * 3.8f));
        }
        return s;
    }

    private static float[] GiantNoteWarn()
    {
        var s = Buf(0.75f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float u = i / (float)s.Length;
            // Classic falling cartoon whistle.
            float f = 1480f * MathF.Pow(0.22f, u);
            p += f / Sr;
            s[i] = (0.8f * SynthDsp.Sine(p) + 0.2f * SynthDsp.Triangle(p)) * MathF.Sin(MathF.PI * Math.Min(1f, u * 1.05f));
        }
        return s;
    }

    private static float[] GiantNoteCrush()
    {
        var s = Buf(0.55f);
        float[] chord = [65.41f, 82.41f, 92.50f, 130.81f]; // low comical tuba slam
        float[] ph = new float[chord.Length];
        uint rng = 4455u;
        SvfFilter lp = default;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float sum = 0f;
            for (int c = 0; c < chord.Length; c++)
            {
                ph[c] += chord[c] / Sr;
                sum += SynthDsp.Saw(ph[c], chord[c] / Sr) * 0.3f;
            }
            float impact = lp.LowPass(SynthDsp.NextNoise(ref rng), 1100f * MathF.Exp(-t * 8f) + 90f) * MathF.Exp(-t * 9f);
            s[i] = SynthDsp.SoftClip((sum * MathF.Exp(-t * 4.5f) + impact * 1.2f));
        }
        return s;
    }

    private static float[] MagicTeleport()
    {
        var s = Buf(0.36f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float u = i / (float)s.Length;
            float f = 260f + 1200f * u + MathF.Sin(SynthDsp.TwoPi * 30f * t) * 140f;
            p += f / Sr;
            s[i] = SynthDsp.Sine(p) * MathF.Sin(MathF.PI * u);
        }
        return s;
    }

    private static float[] MagicWearOff()
    {
        var s = Buf(0.26f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float u = i / (float)s.Length;
            float f = 680f * MathF.Pow(0.32f, u);
            p += f / Sr;
            s[i] = SynthDsp.Triangle(p) * (1f - u);
        }
        return s;
    }

    private static float[] MonsterCrunch()
    {
        var s = Buf(0.24f);
        uint rng = 7171u;
        SvfFilter bp = default;
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f = 140f * MathF.Exp(-t * 16f) + 45f;
            p += f / Sr;
            float crunch = bp.BandPass(SynthDsp.NextNoise(ref rng), 1300f, 1.3f) * MathF.Exp(-t * 20f);
            s[i] = SynthDsp.SoftClip(SynthDsp.Saw(p, f / Sr) * MathF.Exp(-t * 12f) + crunch * 1.4f);
        }
        return s;
    }

    // ---------------------------------------------------------------- boss

    private static float[] BossRoar()
    {
        var s = Buf(0.95f);
        uint rng = 6666u;
        SvfFilter lp = default;
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float u = i / (float)s.Length;
            float f = 140f - 78f * u + MathF.Sin(SynthDsp.TwoPi * 11f * t) * 14f;
            p1 += f / Sr;
            p2 += (f * 1.505f) / Sr;
            float body = SynthDsp.Saw(p1, f / Sr) * 0.6f + SynthDsp.Pulse(p2, f * 1.5f / Sr, 0.3f) * 0.4f;
            float growl = lp.LowPass(SynthDsp.NextNoise(ref rng), 950f * (1f - u * 0.55f), 2.1f) * 0.85f;
            float env = MathF.Min(1f, u * 12f) * MathF.Exp(-t * 1.9f);
            s[i] = SynthDsp.SoftClip((body + growl) * env * 1.4f);
        }
        return s;
    }

    private static float[] BossLaserTelegraph()
    {
        var s = Buf(0.55f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float u = i / (float)s.Length;
            float f = 220f + 1380f * u * u;
            p += f / Sr;
            s[i] = (0.65f * SynthDsp.Sine(p) + 0.35f * SynthDsp.Saw(p, f / Sr)) * (0.25f + 0.75f * u);
        }
        return s;
    }

    private static float[] BossLaserFire()
    {
        var s = Buf(0.45f);
        uint rng = 1593u;
        SvfFilter hp = default;
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f = 1600f * MathF.Exp(-t * 7f) + 180f;
            p += f / Sr;
            float zap = SynthDsp.Pulse(p, f / Sr, 0.2f) * 0.6f + hp.HighPass(SynthDsp.NextNoise(ref rng), 2400f) * 0.45f;
            s[i] = SynthDsp.SoftClip(zap * MathF.Exp(-t * 4.5f) * 1.3f);
        }
        return s;
    }

    private static float[] BossStun()
    {
        var s = Buf(0.52f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f = 440f + 180f * MathF.Sin(SynthDsp.TwoPi * 12f * t);
            p += f / Sr;
            s[i] = (0.65f * SynthDsp.Sine(p) + 0.35f * SynthDsp.Triangle(p * 1.5f)) * MathF.Exp(-t * 3.8f);
        }
        return s;
    }

    private static float[] BossButtonZap()
    {
        var s = Buf(0.46f);
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f1 = 220f + 560f * (t / 0.46f);
            float f2 = t < 0.16f ? 880f : 1174.66f;
            p1 += f1 / Sr;
            p2 += f2 / Sr;
            s[i] = SynthDsp.SoftClip((SynthDsp.Pulse(p1, f1 / Sr, 0.25f) * 0.45f + SynthDsp.Sine(p2) * 0.55f) * MathF.Exp(-t * 4.2f));
        }
        return s;
    }

    private static float[] BossDefeat()
    {
        var s = Buf(1.25f);
        uint rng = 9999u;
        SvfFilter lp = default;
        float[] notes = [523.25f, 659.25f, 783.99f, 1046.50f];
        float[] ph = new float[notes.Length];
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float boom = lp.LowPass(SynthDsp.NextNoise(ref rng), 1500f * MathF.Exp(-t * 2.5f) + 120f) * MathF.Exp(-t * 3.2f);
            float fanfare = 0f;
            if (t > 0.22f)
            {
                float ft = t - 0.22f;
                for (int c = 0; c < notes.Length; c++)
                {
                    ph[c] += notes[c] / Sr;
                    fanfare += SynthDsp.Organ(ph[c]) * 0.35f;
                }
                fanfare *= MathF.Exp(-ft * 2.2f);
            }
            s[i] = SynthDsp.SoftClip(boom * 0.85f + fanfare * 0.95f);
        }
        return s;
    }

    // ---------------------------------------------------------------- death & respawn

    private static float[] DeathCartoon()
    {
        // Classic sad trombone: wah-wah-waaah.
        var s = Buf(0.88f);
        float[] notes = [293.66f, 277.18f, 261.63f, 246.94f];
        float[] starts = [0.00f, 0.20f, 0.40f, 0.58f];
        float p = 0f;
        SvfFilter lp = default;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            int idx = 0;
            for (int k = 0; k < starts.Length; k++)
                if (t >= starts[k]) idx = k;
            float lt = t - starts[idx];
            float f = notes[idx];
            if (idx == 3) f -= 22f * Math.Min(1f, lt / 0.3f) + MathF.Sin(SynthDsp.TwoPi * 6f * lt) * 6f;
            p += f / Sr;
            float raw = SynthDsp.Saw(p, f / Sr);
            float cutoff = idx == 3 ? 650f : 900f;
            float env = idx == 3 ? MathF.Exp(-lt * 3.0f) : MathF.Exp(-lt * 5.2f);
            s[i] = lp.LowPass(raw, cutoff, 2.0f) * env;
        }
        return s;
    }

    private static float[] DeathBurn()
    {
        var s = Buf(0.62f);
        uint rng = 2468u;
        SvfFilter hp = default;
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f = 220f * MathF.Exp(-t * 3.5f) + 60f;
            p += f / Sr;
            float sizzle = hp.HighPass(SynthDsp.NextNoise(ref rng), 1900f) * (0.65f + 0.35f * MathF.Sin(SynthDsp.TwoPi * 29f * t));
            s[i] = SynthDsp.SoftClip((sizzle * 0.9f + SynthDsp.Saw(p, f / Sr) * 0.35f) * MathF.Exp(-t * 2.8f));
        }
        return s;
    }

    private static float[] DeathSplash()
    {
        var s = Buf(0.58f);
        uint rng = 1357u;
        SvfFilter bp = default;
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float u = i / (float)s.Length;
            float spray = bp.BandPass(SynthDsp.NextNoise(ref rng), 1400f - 900f * u, 1.3f) * MathF.Exp(-t * 4.5f);
            float bf = 190f + 260f * ((t * 7.5f) % 1f);
            p += bf / Sr;
            float glug = SynthDsp.Sine(p) * MathF.Sin(MathF.PI * ((t * 7.5f) % 1f)) * MathF.Exp(-t * 3.2f) * 0.55f;
            s[i] = spray * 0.85f + glug;
        }
        return s;
    }

    private static float[] DeathChomp()
    {
        var s = Buf(0.32f);
        uint rng = 3579u;
        SvfFilter bp = default;
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f = 260f * MathF.Exp(-t * 25f) + 65f;
            p += f / Sr;
            float snap = t < 0.08f ? bp.BandPass(SynthDsp.NextNoise(ref rng), 2100f, 1.5f) * MathF.Exp(-t * 38f) : 0f;
            float bite2 = t > 0.14f ? bp.BandPass(SynthDsp.NextNoise(ref rng), 1800f, 1.5f) * MathF.Exp(-(t - 0.14f) * 35f) : 0f;
            s[i] = SynthDsp.SoftClip(SynthDsp.Triangle(p) * MathF.Exp(-t * 14f) + (snap + bite2) * 1.4f);
        }
        return s;
    }

    private static float[] Respawn()
    {
        float[] notes = [392.00f, 523.25f, 659.25f];
        return Arpeggio(notes, 0.06f, 0.36f, bright: false);
    }

    // ---------------------------------------------------------------- UI

    private static float[] UiMove()
    {
        var s = Buf(0.08f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            p += 660f / Sr;
            s[i] = SynthDsp.Triangle(p) * MathF.Exp(-t * 38f);
        }
        return s;
    }

    private static float[] UiConfirm()
    {
        float[] notes = [523.25f, 783.99f];
        return Arpeggio(notes, 0.055f, 0.24f, bright: true);
    }

    private static float[] UiLocked()
    {
        var s = Buf(0.22f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float f = t < 0.10f ? 210f : 155f;
            p += f / Sr;
            s[i] = (0.6f * SynthDsp.Pulse(p, f / Sr, 0.4f) + 0.4f * SynthDsp.Triangle(p)) * MathF.Exp(-t * 8f);
        }
        return s;
    }

    private static float[] UiPause()
    {
        float[] notes = [659.25f, 440.00f];
        return Arpeggio(notes, 0.06f, 0.24f, bright: false);
    }

    private static float[] UiUnpause()
    {
        float[] notes = [440.00f, 659.25f];
        return Arpeggio(notes, 0.06f, 0.24f, bright: false);
    }

    // ---------------------------------------------------------------- intro / title & tips

    private static float[] TitleFuse()
    {
        // Dedicated sizzling gunpowder fuse (no cat meow) swelling right into the BOOM.
        var s = Buf(0.55f);
        uint rng = 0xF05E2022u;
        SvfFilter bp = default, hp = default;
        for (int i = 0; i < s.Length; i++)
        {
            float u = i / (float)s.Length;
            float n = SynthDsp.NextNoise(ref rng);
            float cutoff = 2400f + 2800f * u;
            float fizz = bp.BandPass(n, cutoff, 1.35f) * 0.78f + hp.HighPass(n, 3900f) * 0.42f;
            float crackle = (SynthDsp.NextNoise(ref rng) > 0.945f) ? 1.15f : 0f;
            float swell = 0.28f + 0.72f * u * u;
            s[i] = SynthDsp.SoftClip((fizz + crackle * 0.45f) * swell);
        }
        return s;
    }

    private static float[] TitleStinger()
    {
        // Heroic cartoon reveal jingle in F major: F4 -> A4 -> C5 -> F5 with warm bass support.
        var s = Buf(0.85f);
        float[] notes = [349.23f, 440.00f, 523.25f, 698.46f];
        float[] starts = [0.00f, 0.08f, 0.16f, 0.24f];
        float[] ph = new float[notes.Length];
        float bassPh = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float sum = 0f;
            for (int k = 0; k < notes.Length; k++)
            {
                if (t < starts[k]) continue;
                float lt = t - starts[k];
                float f = notes[k];
                ph[k] += f / Sr;
                float decay = k == notes.Length - 1 ? 3.0f : 6.2f;
                float brass = 0.55f * SynthDsp.Organ(ph[k]) + 0.35f * SynthDsp.SteelPan(ph[k], lt) + 0.20f * SynthDsp.Saw(ph[k], f / Sr);
                sum += brass * MathF.Min(1f, lt * 140f) * MathF.Exp(-lt * decay) * 0.42f;
            }
            bassPh += 174.61f / Sr; // F3 bass anchor
            float bass = SynthDsp.Triangle(bassPh) * MathF.Exp(-t * 2.8f) * 0.38f;
            s[i] = SynthDsp.SoftClip(sum + bass);
        }
        return s;
    }

    private static float[] TitleStart()
    {
        // Bright ascending game-start chime: C5 -> E5 -> G5 -> C6.
        float[] notes = [523.25f, 659.25f, 783.99f, 1046.50f];
        return Arpeggio(notes, 0.055f, 0.38f, bright: true);
    }

    private static float[] TipOpen()
    {
        // Friendly comic-bubble "plop-ding": rising bubble pop then soft G5 -> C6 chime.
        var s = Buf(0.26f);
        float pPop = 0f, pChime = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            float pop = 0f;
            if (t < 0.055f)
            {
                float u = t / 0.055f;
                float f = 280f + 500f * u;
                pPop += f / Sr;
                pop = SynthDsp.Sine(pPop) * MathF.Sin(MathF.PI * u) * 0.72f;
            }

            float chime = 0f;
            if (t >= 0.045f)
            {
                float ct = t - 0.045f;
                float f = ct < 0.075f ? 783.99f : 1046.50f;
                float lt = ct < 0.075f ? ct : ct - 0.075f;
                pChime += f / Sr;
                chime = (0.72f * SynthDsp.Sine(pChime) + 0.28f * SynthDsp.Triangle(pChime)) * MathF.Exp(-lt * 11f) * 0.78f;
            }

            s[i] = pop + chime;
        }
        return s;
    }

    private static float[] TipClose()
    {
        // Subtle soft descending "poop" when a tip bubble fades away.
        var s = Buf(0.13f);
        float p = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float u = i / (float)s.Length;
            float f = 540f - 320f * u;
            p += f / Sr;
            s[i] = SynthDsp.Sine(p) * MathF.Sin(MathF.PI * (1f - u * 0.85f)) * (1f - u);
        }
        return s;
    }

    private static float[] Arpeggio(float[] notes, float stepSeconds, float totalSeconds, bool bright)
    {
        var s = Buf(totalSeconds);
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Sr;
            int idx = Math.Min(notes.Length - 1, (int)(t / stepSeconds));
            float lt = t - idx * stepSeconds;
            float f = notes[idx];
            p1 += f / Sr;
            p2 += (f * 2f) / Sr;
            float env = MathF.Exp(-lt * (idx == notes.Length - 1 ? 6.5f : 11f));
            s[i] = (0.72f * SynthDsp.Sine(p1) + (bright ? 0.28f * SynthDsp.Triangle(p2) : 0.22f * SynthDsp.Triangle(p1))) * env;
        }
        return s;
    }
}
