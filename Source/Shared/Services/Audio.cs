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

    /// <summary>Banana fever starting: a rising double chime.</summary>
    public void Fever()
    {
        Play(_banana, 1, 0.5f);
        Play(_banana, 0.8f, 1);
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

    /// <summary>Menu jingle on the menus; wind during a run, louder and higher the faster the fall.</summary>
    /// <param name="falling">True while a run is in progress.</param>
    /// <param name="rush">How fast the fall feels, from 0 to about 1.5 when diving at full speed.</param>
    public void Ambience(bool falling, float rush)
    {
        Loop(_intro, On && !falling, 0.4f);
        Loop(_wind, On && falling, 0.2f + (rush * 0.5f));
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
