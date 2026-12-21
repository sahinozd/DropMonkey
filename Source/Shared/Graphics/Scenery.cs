using DropMonkey.Gameplay;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DropMonkey.Graphics;

/// <summary>
/// The sky behind the game: the original bright blue that slowly turns to sunset and a starry
/// night the deeper the monkey falls, three layers of the 2014 pixel clouds, speed lines and
/// pixel particles.
/// </summary>
public sealed class Scenery
{
    private static readonly (Color Top, Color Bottom)[] Palettes =
    [
        (new Color(32, 112, 226), new Color(88, 166, 246)),
        (new Color(40, 90, 200), new Color(250, 150, 110)),
        (new Color(48, 40, 130), new Color(214, 92, 128)),
        (new Color(10, 14, 52), new Color(36, 44, 110)),
    ];

    private readonly Random _random = new(7);
    private readonly List<Cloud> _clouds = [];
    private readonly Vector3[] _stars = new Vector3[60];
    private readonly Vector3[] _lines = new Vector3[16];
    private readonly List<Particle> _particles = [];

    /// <summary>Scatters the clouds, stars and speed lines.</summary>
    public Scenery()
    {
        for (int layer = 0; layer < 3; layer++)
        {
            for (int i = 0; i < 10 - (layer * 3) - (layer == 2 ? 2 : 0); i++)
            {
                _clouds.Add(new Cloud(layer, Rand(-40, DropRun.Width), Rand(0, DropRun.Height), _random.Next(2) == 0));
            }
        }

        for (int i = 0; i < _stars.Length; i++)
        {
            _stars[i] = new Vector3(Rand(0, DropRun.Width), Rand(0, DropRun.Height), Rand(0, 10));
        }

        for (int i = 0; i < _lines.Length; i++)
        {
            _lines[i] = new Vector3(Rand(0, DropRun.Width), Rand(0, DropRun.Height), Rand(60, 200));
        }
    }

    /// <summary>0 at the start of a run, 1 at full speed: drives the sky color.</summary>
    public float Depth { get; set; }

    /// <summary>Strength of the speed lines, from 0 to 1.</summary>
    public float Rush { get; set; }

    /// <summary>Moves clouds, lines and particles as the monkey falls.</summary>
    /// <param name="dt">Seconds since the last update.</param>
    /// <param name="speed">Fall speed in virtual pixels per second.</param>
    public void Update(float dt, float speed)
    {
        foreach (Cloud cloud in _clouds)
        {
            cloud.Y -= speed * dt * (0.15f + (cloud.Layer * 0.3f));
            if (cloud.Y < -120)
            {
                cloud.Y = DropRun.Height + Rand(20, 200);
                cloud.X = Rand(-40, DropRun.Width);
            }
        }

        for (int i = 0; i < _lines.Length; i++)
        {
            _lines[i].Y -= speed * dt * 1.8f;
            if (_lines[i].Y < -_lines[i].Z)
            {
                _lines[i] = new Vector3(Rand(0, DropRun.Width), DropRun.Height + Rand(0, 300), Rand(60, 200));
            }
        }

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            Particle p = _particles[i];
            p.Life -= dt;
            p.Velocity += p.Gravity * dt;
            p.Position += p.Velocity * dt;
            if (p.Life <= 0)
            {
                _particles.RemoveAt(i);
            }
        }
    }

    /// <summary>Throws out a burst of square pixel particles.</summary>
    /// <param name="at">Where the burst starts.</param>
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
            float life = Rand(0.4f, 0.9f);
            _particles.Add(new Particle(at, new Vector2(MathF.Cos(a) * s, MathF.Sin(a) * s), new Vector2(0, gravity), color, (int)Rand(2, 5) * 3, life));
        }
    }

    /// <summary>Draws the sky, stars and the two back cloud layers.</summary>
    public void DrawBack(SpriteBatch sb, Art art, float time)
    {
        float t = Math.Clamp(Depth, 0, 1) * (Palettes.Length - 1);
        int i = Math.Min((int)t, Palettes.Length - 2);
        float f = t - i;
        art.VerticalGradient(sb, new Rectangle(0, 0, (int)DropRun.Width, (int)DropRun.Height),
            Color.Lerp(Palettes[i].Top, Palettes[i + 1].Top, f), Color.Lerp(Palettes[i].Bottom, Palettes[i + 1].Bottom, f));

        float night = Math.Clamp((Depth - 0.55f) / 0.4f, 0, 1);
        if (night > 0)
        {
            foreach (Vector3 s in _stars)
            {
                float twinkle = 0.4f + (0.6f * MathF.Abs(MathF.Sin((time * 1.5f) + s.Z)));
                float size = s.Z > 8 ? 6 : 3;
                art.Rect(sb, s.X, s.Y, size, size, Color.White * night * twinkle);
            }
        }

        DrawClouds(sb, art, 0, night);
        DrawClouds(sb, art, 1, night);
    }

    /// <summary>Draws the front cloud layer, speed lines and particles over the playfield.</summary>
    public void DrawFront(SpriteBatch sb, Art art)
    {
        DrawClouds(sb, art, 2, Math.Clamp((Depth - 0.55f) / 0.4f, 0, 1));
        float rush = Math.Clamp(Rush, 0, 1);
        if (rush > 0.01f)
        {
            foreach (Vector3 l in _lines)
            {
                art.Rect(sb, l.X, l.Y, 3, l.Z, Color.White * 0.3f * rush);
            }
        }

        foreach (Particle p in _particles)
        {
            float k = Math.Clamp(p.Life / p.MaxLife, 0, 1);
            float size = p.Size * (0.5f + (0.5f * k));
            art.Rect(sb, p.Position.X - (size / 2), p.Position.Y - (size / 2), size, size, p.Color * k);
        }
    }

    private void DrawClouds(SpriteBatch sb, Art art, int layer, float night)
    {
        float scale = 1 + layer;
        float alpha = (layer == 2 ? 0.35f : 0.65f + (layer * 0.3f)) * (1 - (night * 0.6f));
        foreach (Cloud c in _clouds.Where(c => c.Layer == layer))
        {
            sb.Draw(c.Large ? art.CloudLarge : art.CloudSmall, new Vector2(c.X, c.Y), null, Color.White * alpha, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
        }
    }

    private float Rand(float min, float max) => min + (_random.NextSingle() * (max - min));

    private sealed class Cloud(int layer, float x, float y, bool large)
    {
        public int Layer = layer;
        public float X = x;
        public float Y = y;
        public bool Large = large;
    }

    private sealed class Particle(Vector2 position, Vector2 velocity, Vector2 gravity, Color color, float size, float life)
    {
        public Vector2 Position = position;
        public Vector2 Velocity = velocity;
        public Vector2 Gravity = gravity;
        public Color Color = color;
        public float Size = size;
        public float Life = life;
        public float MaxLife = life;
    }
}
