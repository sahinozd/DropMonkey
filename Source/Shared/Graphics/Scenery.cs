using DropMonkey.Gameplay;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DropMonkey.Graphics;

/// <summary>
/// Everything behind and around the playfield: the 2014 blue sky with a glowing sun that
/// slowly turns to sunset and a starry night as the fall gets deeper, three depths of clouds,
/// passing bird flocks, speed lines, particles and confetti.
/// </summary>
public sealed class Scenery
{
    private static readonly (Color Top, Color Bottom)[] Palettes =
    [
        (new Color(30, 110, 226), new Color(120, 190, 252)),
        (new Color(48, 96, 206), new Color(255, 176, 120)),
        (new Color(52, 44, 138), new Color(226, 104, 132)),
        (new Color(10, 16, 54), new Color(38, 48, 116)),
    ];

    private static readonly Color[] Confetti =
    [
        new(255, 214, 40), new(240, 60, 50), new(80, 200, 255), new(140, 236, 60), new(255, 255, 255),
    ];

    private static readonly float[] CloudSpeeds = [0.1f, 0.35f, 1.4f];
    private static readonly float[] CloudScales = [0.4f, 0.7f, 1.3f];
    private static readonly float[] LineSpeeds = [1.3f, 2.2f, 3.4f];
    private static readonly float[] CloudPans = [0.08f, 0.25f, 0.65f];
    private static readonly float[] LinePans = [0.12f, 0.3f, 0.75f];

    private readonly Random _random = new(7);
    private readonly List<Cloud> _clouds = [];
    private readonly Vector3[] _stars = new Vector3[70];
    private readonly Vector4[] _lines = new Vector4[30];
    private readonly List<Particle> _particles = [];
    private Vector2 _flock = new(-400, 300);
    private float _flockSpeed = 90;

    /// <summary>Scatters the clouds, stars and speed lines.</summary>
    public Scenery()
    {
        for (int layer = 0; layer < 3; layer++)
        {
            for (int i = 0; i < (layer == 2 ? 2 : 7 - (layer * 2)); i++)
            {
                _clouds.Add(new Cloud(layer, Rand(-150, DropRun.Width), Rand(0, DropRun.MaxHeight), _random.Next(2) == 0));
            }
        }

        for (int i = 0; i < _stars.Length; i++)
        {
            _stars[i] = new Vector3(Rand(0, DropRun.Width), Rand(0, DropRun.MaxHeight), Rand(0, 10));
        }

        for (int i = 0; i < _lines.Length; i++)
        {
            _lines[i] = NewLine(i % 3, Rand(0, DropRun.MaxHeight));
        }
    }

    /// <summary>Height of the screen in virtual pixels: 1280, or more on tall phones.</summary>
    public float Height { get; set; } = DropRun.Height;

    /// <summary>How far the playfield sits below the top of the screen. Bursts are thrown at
    /// playfield positions and moved down by this.</summary>
    public float WorldOffset { get; set; }

    /// <summary>0 at the start of a run, 1 at full speed: drives the sky color.</summary>
    public float Depth { get; set; }

    /// <summary>Horizontal camera offset (the monkey's distance from the middle): layers shift
    /// against it, far layers a little and near layers a lot, for parallax.</summary>
    public float Pan { get; set; }

    /// <summary>Strength of the speed lines, from 0 to 1.</summary>
    public float Rush { get; set; }

    /// <summary>Moves everything as the monkey falls.</summary>
    /// <param name="dt">Seconds since the last update.</param>
    /// <param name="speed">Fall speed in virtual pixels per second.</param>
    public void Update(float dt, float speed)
    {
        foreach (Cloud cloud in _clouds)
        {
            cloud.Y -= speed * dt * CloudSpeeds[cloud.Layer];
            cloud.X += dt * (6 + (cloud.Layer * 4));
            if (cloud.Y < -220 || cloud.X > DropRun.Width + 40)
            {
                cloud.Y = cloud.Y < -220 ? Height + Rand(40, 300) : cloud.Y;
                cloud.X = Rand(-300, DropRun.Width - 100);
            }
        }

        _flock += new Vector2(_flockSpeed * dt, -speed * dt * 0.2f);
        if (_flock.X > DropRun.Width + 200 || _flock.Y < -200)
        {
            _flock = new Vector2(-260, Rand(200, Height - 200));
            _flockSpeed = Rand(70, 130);
        }

        for (int i = 0; i < _lines.Length; i++)
        {
            _lines[i].Y -= speed * dt * LineSpeeds[(int)_lines[i].W];
            if (_lines[i].Y < -_lines[i].Z)
            {
                _lines[i] = NewLine((int)_lines[i].W, Height + Rand(0, 300));
            }
        }

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            Particle p = _particles[i];
            p.Life -= dt;
            p.Velocity += p.Gravity * dt;
            p.Velocity *= 1 - (dt * p.Drag);
            p.Position += p.Velocity * dt;
            p.Spin += dt * p.SpinSpeed;
            if (p.Life <= 0)
            {
                _particles.RemoveAt(i);
            }
        }
    }

    /// <summary>Throws out a burst of soft round particles.</summary>
    /// <param name="at">Where the burst starts, on the playfield.</param>
    /// <param name="color">Particle color.</param>
    /// <param name="count">Number of particles.</param>
    /// <param name="force">Initial speed in pixels per second.</param>
    /// <param name="gravity">Downward acceleration; negative values float up.</param>
    public void Burst(Vector2 at, Color color, int count, float force, float gravity = 900)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Rand(0, MathF.Tau);
            float s = Rand(0.3f, 1) * force;
            _particles.Add(new Particle(at + new Vector2(0, WorldOffset), new Vector2(MathF.Cos(a) * s, MathF.Sin(a) * s), gravity, color, Rand(4, 11), Rand(0.4f, 0.9f), false));
        }
    }

    /// <summary>Rains colorful confetti from the top of the screen, for a new best score.</summary>
    public void ConfettiShower()
    {
        for (int i = 0; i < 90; i++)
        {
            var at = new Vector2(Rand(0, DropRun.Width), Rand(-200, 0));
            _particles.Add(new Particle(at, new Vector2(Rand(-120, 120), Rand(100, 400)), 260, Confetti[i % Confetti.Length], Rand(8, 14), Rand(2.5f, 4), true));
        }
    }

    /// <summary>Draws the sky, sun, stars, birds and the two back cloud layers.</summary>
    public void DrawBack(SpriteBatch sb, Art art, float time)
    {
        float t = Math.Clamp(Depth, 0, 1) * (Palettes.Length - 1);
        int i = Math.Min((int)t, Palettes.Length - 2);
        float f = t - i;
        art.VerticalGradient(sb, new Rectangle(0, 0, (int)DropRun.Width, (int)Height),
            Color.Lerp(Palettes[i].Top, Palettes[i + 1].Top, f), Color.Lerp(Palettes[i].Bottom, Palettes[i + 1].Bottom, f));

        float night = Math.Clamp((Depth - 0.55f) / 0.4f, 0, 1);
        float day = 1 - night;
        var sun = new Vector2(DropRun.Width - 110 - (Pan * 0.04f), 120 + (Depth * 260));
        for (int r = 0; r < 12; r++)
        {
            float a = (time * 0.08f) + (r * MathF.Tau / 12);
            art.Line(sb, sun, sun + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * 900), 70, Color.White * 0.035f * day);
        }

        art.Halo(sb, sun, 340, new Color(255, 236, 190) * 0.3f * day);
        sb.Draw(art.Sun, sun, null, Color.White * day, 0, new Vector2(128), 1.3f + (MathF.Sin(time * 1.3f) * 0.03f), SpriteEffects.None, 0);

        if (night > 0)
        {
            foreach (Vector3 s in _stars)
            {
                float twinkle = 0.4f + (0.6f * MathF.Abs(MathF.Sin((time * 1.5f) + s.Z)));
                art.Disc(sb, new Vector2(WrapX(s.X - (Pan * 0.03f), 0), s.Y), 1.5f + (s.Z / 5), Color.White * night * twinkle);
                if (s.Z > 9.3f)
                {
                    art.Sparkle(sb, new Vector2(WrapX(s.X - (Pan * 0.03f), 0), s.Y), 6 * twinkle, Color.White * night * twinkle);
                }
            }
        }

        DrawClouds(sb, art, 0, night);
        DrawBirds(sb, art, time, day);
        DrawClouds(sb, art, 1, night);
        DrawLines(sb, art, 0);
        DrawLines(sb, art, 1);
    }

    /// <summary>Draws the front cloud layer, speed lines and particles over the playfield.</summary>
    public void DrawFront(SpriteBatch sb, Art art)
    {
        DrawClouds(sb, art, 2, Math.Clamp((Depth - 0.55f) / 0.4f, 0, 1));
        DrawLines(sb, art, 2);

        foreach (Particle p in _particles)
        {
            float k = Math.Clamp(p.Life / p.MaxLife, 0, 1);
            if (p.Confetti)
            {
                var size = new Vector2(p.Size, p.Size * 0.55f * MathF.Abs(MathF.Cos(p.Spin * 2)) + 1);
                sb.Draw(art.Pixel, p.Position, null, p.Color * Math.Min(1, k * 3), p.Spin, new Vector2(0.5f), size, SpriteEffects.None, 0);
            }
            else
            {
                art.Disc(sb, p.Position, p.Size * (0.4f + (0.6f * k)), p.Color * k);
            }
        }

        sb.Draw(art.Vignette, new Rectangle(0, 0, (int)DropRun.Width, (int)Height), Color.White * 0.75f);
    }

    // Speed lines at three depths: far lines are thin, faint and slow; near lines are long,
    // bold and fast, and pass in front of the floors.
    private void DrawLines(SpriteBatch sb, Art art, int layer)
    {
        float rush = Math.Clamp(Rush, 0, 1.4f);
        if (rush < 0.01f)
        {
            return;
        }

        float width = 2 + (layer * 2.5f);
        float alpha = (0.22f + (layer * 0.16f)) * rush;
        foreach (Vector4 l in _lines.Where(l => (int)l.W == layer))
        {
            var top = new Vector2(WrapX(l.X - (Pan * LinePans[layer]), 0), l.Y);
            var end = top + new Vector2(0, l.Z);
            art.Line(sb, top, end, width * 2.2f, Color.White * alpha * 0.35f);
            art.Line(sb, top + new Vector2(0, l.Z * 0.15f), end, width, Color.White * alpha);
        }
    }

    private Vector4 NewLine(int layer, float y) =>
        new(Rand(0, DropRun.Width), y, Rand(60, 140) * (1 + (layer * 1.2f)), layer);

    private void DrawClouds(SpriteBatch sb, Art art, int layer, float night)
    {
        float scale = CloudScales[layer];
        float alpha = (layer == 2 ? 0.4f : 0.7f + (layer * 0.25f)) * (1 - (night * 0.65f));
        Color tint = Color.Lerp(Color.White, new Color(150, 160, 220), night);
        foreach (Cloud c in _clouds.Where(c => c.Layer == layer))
        {
            sb.Draw(c.Large ? art.CloudLarge : art.CloudSmall, new Vector2(WrapX(c.X - (Pan * CloudPans[layer]), 500), c.Y), null, tint * alpha, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
        }
    }

    private void DrawBirds(SpriteBatch sb, Art art, float time, float day)
    {
        if (day <= 0)
        {
            return;
        }

        for (int b = 0; b < 4; b++)
        {
            var at = _flock - new Vector2(Pan * 0.1f, 0) + new Vector2(-b * 46, (b % 2 * 26) + (b * 8));
            float flap = MathF.Sin((time * 9) + b) * 8;
            Color c = new Color(30, 50, 90) * 0.65f * day;
            art.Line(sb, at, at + new Vector2(-16, -8 + flap), 4, c);
            art.Line(sb, at, at + new Vector2(16, -8 + flap), 4, c);
        }
    }

    // Keeps a shifted x on screen by wrapping it around; margin allows for wide sprites.
    private static float WrapX(float x, float margin)
    {
        float span = DropRun.Width + (2 * margin);
        return ((((x + margin) % span) + span) % span) - margin;
    }

    private float Rand(float min, float max) => min + (_random.NextSingle() * (max - min));

    private sealed class Cloud(int layer, float x, float y, bool large)
    {
        public int Layer = layer;
        public float X = x;
        public float Y = y;
        public bool Large = large;
    }

    private sealed class Particle(Vector2 position, Vector2 velocity, float gravity, Color color, float size, float life, bool confetti)
    {
        public Vector2 Position = position;
        public Vector2 Velocity = velocity;
        public Vector2 Gravity = new(0, gravity);
        public Color Color = color;
        public float Size = size;
        public float Life = life;
        public float MaxLife = life;
        public bool Confetti = confetti;
        public float Drag = confetti ? 1.2f : 0.5f;
        public float Spin;
        public float SpinSpeed = confetti ? (position.X % 7) - 3.5f : 0;
    }
}
