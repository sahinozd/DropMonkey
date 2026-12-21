using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Content;

namespace DropMonkey.Services;

/// <summary>
/// The original Drop Monkey sounds (intro jingle, wind, floor ding, banana, crash), plus a
/// chiptune soundtrack and fanfares synthesized at startup, so no extra audio files are needed.
/// </summary>
public sealed class GameSound
{
    private readonly SoundEffect _banana;
    private readonly SoundEffect _pass;
    private readonly SoundEffect _failure;
    private readonly SoundEffect _speedUp;
    private readonly SoundEffect _golden;
    private readonly SoundEffectInstance _wind;
    private readonly SoundEffectInstance _intro;
    private readonly SoundEffectInstance _music;

    /// <summary>Loads the original sounds and synthesizes the music.</summary>
    /// <param name="content">Content manager to load from.</param>
    public GameSound(ContentManager content)
    {
        _banana = content.Load<SoundEffect>("Sounds/banana");
        _pass = content.Load<SoundEffect>("Sounds/pass");
        _failure = content.Load<SoundEffect>("Sounds/failure");
        _wind = content.Load<SoundEffect>("Sounds/wind").CreateInstance();
        _intro = content.Load<SoundEffect>("Sounds/intro").CreateInstance();
        _music = Synth.Soundtrack().CreateInstance();
        _speedUp = Synth.Arpeggio([72, 76, 79, 84, 88], 0.07f);
        _golden = Synth.Arpeggio([84, 88, 91, 96], 0.045f);
        _wind.IsLooped = _intro.IsLooped = _music.IsLooped = true;
    }

    public bool On { get; set; } = true;

    /// <summary>Banana pickup: the original sound, pitched up as the combo grows.</summary>
    public void Banana(int combo, bool golden)
    {
        Play(_banana, 0.8f, Math.Min((combo - 1) * 0.08f, 0.6f));
        if (golden)
        {
            Play(_golden, 0.5f, 0);
        }
    }

    public void Pass() => Play(_pass, 0.35f, 0);

    public void SpeedUp() => Play(_speedUp, 0.55f, 0);

    public void Crash() => Play(_failure, 0.9f, 0);

    /// <summary>Switches between menu jingle, in-game music with wind, and silence.</summary>
    /// <param name="falling">True while a run is in progress.</param>
    /// <param name="depth">Run depth 0..1: the music speeds up and the wind gets louder.</param>
    public void Ambience(bool falling, float depth)
    {
        Loop(_intro, On && !falling, 0.4f);
        Loop(_music, On && falling, 0.4f);
        Loop(_wind, On && falling, 0.1f + (depth * 0.3f));
        _music.Pitch = Math.Clamp(depth * 0.3f, 0, 1);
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

/// <summary>A tiny chiptune synthesizer: square lead, triangle bass and noise drums.</summary>
public static class Synth
{
    private const int Rate = 22050;

    // Eight bars of eighth notes. MIDI note numbers; 0 holds the previous note, -1 is a rest.
    private static readonly int[] Melody =
    [
        72, 76, 79, 76, 81, 79, 76, 72,
        77, 81, 84, 81, 79, 77, 76, 74,
        74, 79, 83, 79, 81, 83, 84, 83,
        84, 0, 79, 0, 76, 0, -1, -1,
        81, 84, 88, 84, 83, 81, 79, 76,
        77, 81, 84, 81, 79, 77, 76, 77,
        79, 79, 81, 83, 84, 83, 81, 83,
        84, 0, 76, 79, 84, 0, -1, -1,
    ];

    private static readonly int[] BassRoots = [48, 41, 43, 48, 45, 41, 43, 48];

    /// <summary>Renders the looping in-game soundtrack (about 14 seconds at 140 BPM).</summary>
    /// <returns>A sound effect to loop.</returns>
    public static SoundEffect Soundtrack()
    {
        const float step = 60f / 140 / 2;
        int stepSamples = (int)(step * Rate);
        var mix = new float[stepSamples * Melody.Length];
        var noise = new Random(1);
        int held = 72;
        for (int s = 0; s < Melody.Length; s++)
        {
            int start = s * stepSamples;
            if (Melody[s] > 0)
            {
                held = Melody[s];
                int length = stepSamples;
                while (s + (length / stepSamples) < Melody.Length && Melody[s + (length / stepSamples)] == 0)
                {
                    length += stepSamples;
                }

                Tone(mix, start, length, Freq(held), 0.16f, square: true);
            }

            int bass = BassRoots[s / 8] + (s % 4 == 2 ? 12 : 0);
            if (s % 2 == 0)
            {
                Tone(mix, start, stepSamples * 2, Freq(bass), 0.22f, square: false);
            }

            int beat = s % 8;
            if (beat is 0 or 4)
            {
                Kick(mix, start);
            }

            Noise(mix, start, beat is 2 or 6 ? 0.13f : 0.04f, beat is 2 or 6 ? 0.12f : 0.03f, noise);
        }

        return ToSound(mix);
    }

    /// <summary>Renders a quick rising arpeggio, for fanfares.</summary>
    /// <param name="notes">MIDI notes to play in order.</param>
    /// <param name="noteSeconds">Length of each note.</param>
    /// <returns>The rendered sound.</returns>
    public static SoundEffect Arpeggio(int[] notes, float noteSeconds)
    {
        int n = (int)(noteSeconds * Rate);
        var mix = new float[(n * notes.Length) + (Rate / 5)];
        for (int i = 0; i < notes.Length; i++)
        {
            Tone(mix, i * n, i == notes.Length - 1 ? n * 4 : n, Freq(notes[i]), 0.3f, square: true);
        }

        return ToSound(mix);
    }

    private static float Freq(int midi) => 440f * MathF.Pow(2, (midi - 69) / 12f);

    private static void Tone(float[] mix, int start, int length, float freq, float volume, bool square)
    {
        for (int i = 0; i < length && start + i < mix.Length; i++)
        {
            float phase = (i * freq / Rate) % 1;
            float wave = square ? (phase < 0.25f ? 1 : -1) : (4 * MathF.Abs(phase - 0.5f)) - 1;
            float envelope = Math.Min(1, i / 60f) * MathF.Exp(-2.2f * i / length) * Math.Min(1, (length - i) / 200f);
            mix[start + i] += wave * volume * envelope;
        }
    }

    private static void Kick(float[] mix, int start)
    {
        int length = Rate / 8;
        for (int i = 0; i < length && start + i < mix.Length; i++)
        {
            float t = i / (float)Rate;
            mix[start + i] += MathF.Sin(MathF.Tau * (120 - (500 * t)) * t) * 0.35f * (1 - (i / (float)length));
        }
    }

    private static void Noise(float[] mix, int start, float seconds, float volume, Random random)
    {
        int length = (int)(seconds * Rate);
        for (int i = 0; i < length && start + i < mix.Length; i++)
        {
            mix[start + i] += ((random.NextSingle() * 2) - 1) * volume * (1 - (i / (float)length));
        }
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
