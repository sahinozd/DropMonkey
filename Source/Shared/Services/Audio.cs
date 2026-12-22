using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Content;

namespace DropMonkey.Services;

/// <summary>
/// The 2014 Drop Monkey sounds, mixed for play: the intro jingle on the menu, wind that grows
/// with speed while falling, a soft whoosh through every gap, a banana sound that rises with
/// the combo, and a clear crash.
/// </summary>
public sealed class GameSound
{
    private readonly Random _random = new();
    private readonly SoundEffect _banana;
    private readonly SoundEffect _pass;
    private readonly SoundEffect _failure;
    private readonly SoundEffect _whoosh;
    private readonly SoundEffect _thump;
    private readonly SoundEffectInstance _wind;
    private readonly SoundEffectInstance _intro;
    private readonly SoundEffectInstance _fever;
    private readonly SoundEffect _fanfare;
    private readonly SoundEffectInstance _stinger;

    /// <summary>Loads the original sounds and renders the whoosh and crash thump.</summary>
    /// <param name="content">Content manager to load from.</param>
    public GameSound(ContentManager content)
    {
        _banana = content.Load<SoundEffect>("Sounds/banana");
        _pass = content.Load<SoundEffect>("Sounds/pass");
        _failure = content.Load<SoundEffect>("Sounds/failure");
        _wind = content.Load<SoundEffect>("Sounds/wind").CreateInstance();
        _intro = content.Load<SoundEffect>("Sounds/intro").CreateInstance();
        _whoosh = Synth.Whoosh();
        _thump = Synth.Thump();
        _fever = Synth.FeverLoop().CreateInstance();
        _fever.IsLooped = true;
        _fanfare = Synth.Fanfare();
        _stinger = Synth.FeverStinger().CreateInstance();
        _wind.IsLooped = _intro.IsLooped = true;
    }

    public bool On { get; set; } = true;

    /// <summary>Banana pickup: the original sound, pitched up as the combo grows.</summary>
    public void Banana(int combo, bool golden) =>
        Play(_banana, golden ? 1 : 0.8f, Math.Min(((combo - 1) * 0.08f) + (golden ? 0.25f : 0), 0.7f));

    /// <summary>Passing a floor: a soft whoosh with the original ding underneath.</summary>
    public void Pass()
    {
        Play(_whoosh, 0.55f, (_random.NextSingle() * 0.3f) - 0.15f);
        Play(_pass, 0.22f, 0);
    }

    /// <summary>Every ten floors: the ding, brighter, with a bigger whoosh.</summary>
    public void SpeedUp()
    {
        Play(_pass, 0.6f, 0.5f);
        Play(_whoosh, 0.8f, -0.3f);
    }

    /// <summary>Picking up a power-up: a bright banana chime over a whoosh.</summary>
    public void PowerUp()
    {
        Play(_banana, 1, 0.9f);
        Play(_whoosh, 0.7f, 0.4f);
    }

    /// <summary>The shield smashing through a floor.</summary>
    public void Smash()
    {
        Play(_thump, 1, 0.3f);
        Play(_whoosh, 0.9f, -0.5f);
    }

    /// <summary>A close call: a quick high ding.</summary>
    public void NearMiss() => Play(_pass, 0.5f, 0.9f);

    public void Crash()
    {
        Play(_thump, 0.9f, 0);
        Play(_failure, 0.9f, 0);
    }

    /// <summary>A bouncy floor throwing the monkey back up: a springy thump.</summary>
    public void Bounce()
    {
        Play(_thump, 0.7f, 0.8f);
        Play(_whoosh, 0.6f, 0.7f);
    }

    /// <summary>A cracked floor crumbling.</summary>
    public void Crumble()
    {
        Play(_thump, 0.7f, -0.3f);
        Play(_whoosh, 0.5f, -0.6f);
    }

    /// <summary>Picking up banana frenzy: a retro fanfare over a whoosh.</summary>
    public void Frenzy()
    {
        Play(_fanfare, 0.9f, 0);
        Play(_whoosh, 0.7f, 0.4f);
    }

    /// <summary>Banana fever starting: its stinger over a whoosh; the fever loop follows it.</summary>
    public void Fever()
    {
        if (On)
        {
            _stinger.Stop();
            _stinger.Volume = 0.9f;
            _stinger.Play();
        }

        Play(_whoosh, 0.9f, 0.2f);
    }

    /// <summary>A mission done: the bright ding, twice.</summary>
    public void Mission()
    {
        Play(_pass, 0.8f, 0.7f);
        Play(_banana, 0.7f, 1);
    }

    /// <summary>A coconut starting to fall: a short high whoosh, as a warning.</summary>
    public void Warning() => Play(_whoosh, 0.5f, 1);

    /// <summary>Menu jingle on the menus; wind during a run, louder and higher the faster the
    /// fall; and the fever tune during banana fever, faster and higher as it runs out.</summary>
    /// <param name="falling">True while a run is in progress.</param>
    /// <param name="rush">How fast the fall feels, from 0 to about 1.3 in a fever at full speed.</param>
    /// <param name="fever">True during banana fever.</param>
    /// <param name="ending">True in the last moments of a fever.</param>
    public void Ambience(bool falling, float rush, bool fever = false, bool ending = false)
    {
        Loop(_intro, On && !falling, 0.4f);
        Loop(_fever, On && falling && fever && _stinger.State != SoundState.Playing, 0.55f);
        _fever.Pitch = ending ? 0.25f : 0;
        Loop(_wind, On && falling, (0.2f + (rush * 0.5f)) * (fever ? 0.5f : 1));
        _wind.Pitch = Math.Clamp((rush * 0.35f) - 0.05f, -1, 1);
    }

    private static void Loop(SoundEffectInstance sound, bool play, float volume)
    {
        sound.Volume = Math.Clamp(volume, 0, 1);
        if (play && sound.State != SoundState.Playing)
        {
            sound.Play();
        }
        else if (!play && sound.State == SoundState.Playing)
        {
            sound.Stop();
        }
    }

    private void Play(SoundEffect effect, float volume, float pitch)
    {
        if (On)
        {
            effect.Play(volume, pitch, 0);
        }
    }
}

/// <summary>Renders the two short sounds the 2014 game did not have: a whoosh and a crash thump.</summary>
public static class Synth
{
    private const int Rate = 22050;

    /// <summary>Filtered noise that swells and fades, like air rushing past.</summary>
    public static SoundEffect Whoosh()
    {
        int length = (int)(0.35f * Rate);
        var mix = new float[length];
        var random = new Random(2);
        float low = 0, band = 0;
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)length;
            float cutoff = 0.02f + (0.18f * MathF.Sin(t * MathF.PI));
            float noise = (random.NextSingle() * 2) - 1;
            low += cutoff * band;
            float high = noise - low - (0.6f * band);
            band += cutoff * high;
            mix[i] = band * 0.9f * MathF.Pow(MathF.Sin(t * MathF.PI), 1.5f);
        }

        return ToSound(mix);
    }

    /// <summary>A bright chiptune loop for banana fever: a square-wave arpeggio over a bass line
    /// and a ticking hat, 150 beats a minute, through C, F, G and C. It loops seamlessly.</summary>
    public static SoundEffect FeverLoop()
    {
        const float step = 0.1f;
        float[][] chords =
        [
            [523.25f, 659.25f, 783.99f, 1046.5f],
            [698.46f, 880f, 1046.5f, 1396.91f],
            [783.99f, 987.77f, 1174.66f, 1567.98f],
            [523.25f, 659.25f, 783.99f, 1046.5f],
        ];
        float[] bass = [130.81f, 174.61f, 196f, 130.81f];
        int[] pattern = [0, 1, 2, 3, 2, 1, 0, 1];
        int stepLength = (int)(step * Rate);
        var mix = new float[stepLength * 32];
        var random = new Random(4);
        for (int s = 0; s < 32; s++)
        {
            int chord = s / 8;
            float lead = chords[chord][pattern[s % 8]];
            for (int i = 0; i < stepLength; i++)
            {
                float t = i / (float)Rate;
                float edge = Math.Min(1, Math.Min(t, step - t) / 0.004f);
                float phase = (lead * t) % 1;
                float square = phase < 0.25f ? 1 : -1;
                float sample = square * 0.22f * ((MathF.Exp(-t * 14) * 0.7f) + 0.3f);

                // The bass plays eighth notes as a soft triangle wave.
                float bt = (((s % 2) * stepLength) + i) / (float)Rate;
                float bp = (bass[chord] * bt) % 1;
                sample += ((4 * MathF.Abs(bp - 0.5f)) - 1) * 0.3f * MathF.Exp(-bt * 3);

                // A short noise tick on every off-beat eighth.
                if (s % 4 == 2)
                {
                    sample += ((random.NextSingle() * 2) - 1) * 0.12f * MathF.Exp(-t * 60);
                }

                mix[(s * stepLength) + i] = sample * edge;
            }
        }

        return ToSound(mix);
    }

    /// <summary>The banana frenzy fanfare: a quick rising square-wave arpeggio up two octaves,
    /// then a sparkling trill at the top over a low triangle note, about a second long.</summary>
    public static SoundEffect Fanfare()
    {
        float[] run = [523.25f, 659.25f, 783.99f, 1046.5f, 1318.51f, 1567.98f];
        const float note = 0.055f, trill = 0.5f;
        float runEnd = run.Length * note, total = runEnd + trill + 0.25f;
        var mix = new float[(int)(total * Rate)];
        for (int i = 0; i < mix.Length; i++)
        {
            float t = i / (float)Rate;
            float freq, env;
            if (t < runEnd)
            {
                int n = (int)(t / note);
                float local = t - (n * note);
                freq = run[n];
                env = Math.Min(1, Math.Min(local, note - local) / 0.003f) * 0.9f;
            }
            else
            {
                // Trill between the top two notes, every 40 ms, fading out.
                float local = t - runEnd;
                freq = (int)(local / 0.04f) % 2 == 0 ? 2093f : 1567.98f;
                env = MathF.Exp(-local * 3.2f) * Math.Min(1, local / 0.003f);
            }

            float lead = ((freq * t) % 1) < 0.5f ? 0.22f : -0.22f;
            float bp = (130.81f * t) % 1;
            float bass = t > runEnd ? ((4 * MathF.Abs(bp - 0.5f)) - 1) * 0.35f * MathF.Exp(-(t - runEnd) * 2.5f) * Math.Min(1, (t - runEnd) / 0.005f) : 0;
            float fadeOut = Math.Min(1, (total - t) / 0.02f);
            mix[i] = ((lead * env) + bass) * fadeOut;
        }

        return ToSound(mix);
    }

    /// <summary>The banana fever stinger: two quick pickup notes, a fast run up and a held top
    /// chord with a noise snare under each hit, about 0.8 seconds. The fever loop starts after it.</summary>
    public static SoundEffect FeverStinger()
    {
        // (start, length, frequencies) of each hit: G, G, then C-E-G up to a held C chord.
        (float Start, float Length, float[] Freqs)[] hits =
        [
            (0.00f, 0.07f, [783.99f]),
            (0.10f, 0.07f, [783.99f]),
            (0.20f, 0.05f, [1046.5f]),
            (0.25f, 0.05f, [1318.51f]),
            (0.30f, 0.05f, [1567.98f]),
            (0.36f, 0.45f, [1046.5f, 1318.51f, 1567.98f, 2093f]),
        ];
        float total = 0.85f;
        var mix = new float[(int)(total * Rate)];
        var random = new Random(5);
        foreach ((float start, float length, float[] freqs) in hits)
        {
            int from = (int)(start * Rate), count = (int)(length * Rate);
            for (int j = 0; j < count && from + j < mix.Length; j++)
            {
                float t = j / (float)Rate;
                float edge = Math.Min(1, Math.Min(t, length - t) / 0.004f);
                float decay = length > 0.2f ? MathF.Exp(-t * 3) : 1;
                float sample = 0;
                foreach (float f in freqs)
                {
                    sample += ((f * t) % 1) < 0.5f ? 0.2f : -0.2f;
                }

                sample /= MathF.Sqrt(freqs.Length);
                sample += ((random.NextSingle() * 2) - 1) * 0.3f * MathF.Exp(-t * 45);
                float bp = ((freqs[0] / 4) * t) % 1;
                sample += ((4 * MathF.Abs(bp - 0.5f)) - 1) * 0.25f;
                mix[from + j] += sample * edge * decay;
            }
        }

        return ToSound(mix);
    }

    /// <summary>A short, low impact under the original crash sound.</summary>
    public static SoundEffect Thump()
    {
        int length = (int)(0.3f * Rate);
        var mix = new float[length];
        var random = new Random(3);
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)Rate;
            float fade = 1 - (i / (float)length);
            mix[i] = ((MathF.Sin(MathF.Tau * (90 - (140 * t)) * t) * 0.8f) + (((random.NextSingle() * 2) - 1) * 0.25f * fade)) * fade * fade;
        }

        return ToSound(mix);
    }

    private static SoundEffect ToSound(float[] mix)
    {
        var bytes = new byte[mix.Length * 2];
        for (int i = 0; i < mix.Length; i++)
        {
            short v = (short)(Math.Clamp(mix[i], -1, 1) * short.MaxValue);
            bytes[2 * i] = (byte)v;
            bytes[(2 * i) + 1] = (byte)(v >> 8);
        }

        return new SoundEffect(bytes, Rate, AudioChannels.Mono);
    }
}
