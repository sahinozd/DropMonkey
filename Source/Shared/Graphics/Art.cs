using DropMonkey.Gameplay;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace DropMonkey.Graphics;

/// <summary>
/// All game art is drawn from a few generated shapes (circle, glow, gradient, rounded panel),
/// so it stays sharp at any resolution and needs no image assets.
/// </summary>
public sealed class Art
{
    private const int CircleSize = 128;
    private const int PanelRadius = 32;

    public static readonly Color Fur = new(122, 74, 42);
    public static readonly Color FurDark = new(88, 50, 26);
    public static readonly Color Skin = new(244, 205, 156);
    public static readonly Color BananaYellow = new(255, 214, 64);
    public static readonly Color Gold = new(255, 170, 30);
    public static readonly Color Ink = new(34, 24, 40);

    /// <summary>Creates the generated textures and loads the fonts.</summary>
    /// <param name="device">Graphics device to create textures on.</param>
    /// <param name="content">Content manager that holds the fonts.</param>
    public Art(GraphicsDevice device, ContentManager content)
    {
        Pixel = Make(device, 1, 1, (_, _) => 1);
        float r = CircleSize / 2f;
        Circle = Make(device, CircleSize, CircleSize, (x, y) => Math.Clamp(r - Dist(x, y, r, r) + 0.5f, 0, 1));
        Glow = Make(device, CircleSize, CircleSize, (x, y) => MathF.Pow(Math.Clamp(1 - (Dist(x, y, r, r) / r), 0, 1), 2));
        Gradient = Make(device, 1, 256, (_, y) => y / 255f);
        int p = (PanelRadius * 2) + 2;
        Panel = Make(device, p, p, (x, y) =>
        {
            float cx = Math.Clamp(x + 0.5f, PanelRadius, p - PanelRadius);
            float cy = Math.Clamp(y + 0.5f, PanelRadius, p - PanelRadius);
            return Math.Clamp(PanelRadius - MathF.Sqrt(((x + 0.5f - cx) * (x + 0.5f - cx)) + ((y + 0.5f - cy) * (y + 0.5f - cy))) + 0.5f, 0, 1);
        });
        Font = content.Load<SpriteFont>("Font/Font");
        Big = content.Load<SpriteFont>("Font/FontBig");
    }

    public Texture2D Pixel { get; }
    public Texture2D Circle { get; }
    public Texture2D Glow { get; }
    public Texture2D Gradient { get; }
    public Texture2D Panel { get; }
    public SpriteFont Font { get; }
    public SpriteFont Big { get; }

    /// <summary>Draws a filled, optionally rotated ellipse.</summary>
    public void Ellipse(SpriteBatch sb, Vector2 center, Vector2 radii, Color color, float rotation = 0) =>
        sb.Draw(Circle, center, null, color, rotation, new Vector2(CircleSize / 2f), radii * 2 / CircleSize, SpriteEffects.None, 0);

    /// <summary>Draws a filled circle.</summary>
    public void Disc(SpriteBatch sb, Vector2 center, float radius, Color color) => Ellipse(sb, center, new Vector2(radius), color);

    /// <summary>Draws a soft radial glow.</summary>
    public void Halo(SpriteBatch sb, Vector2 center, float radius, Color color) =>
        sb.Draw(Glow, center, null, color, 0, new Vector2(CircleSize / 2f), radius * 2 / CircleSize, SpriteEffects.None, 0);

    /// <summary>Draws a filled rectangle.</summary>
    public void Rect(SpriteBatch sb, float x, float y, float w, float h, Color color) =>
        sb.Draw(Pixel, new Vector2(x, y), null, color, 0, Vector2.Zero, new Vector2(w, h), SpriteEffects.None, 0);

    /// <summary>Draws a straight line of the given thickness.</summary>
    public void Line(SpriteBatch sb, Vector2 a, Vector2 b, float thickness, Color color)
    {
        Vector2 d = b - a;
        sb.Draw(Pixel, a, null, color, MathF.Atan2(d.Y, d.X), new Vector2(0, 0.5f), new Vector2(d.Length(), thickness), SpriteEffects.None, 0);
    }

    /// <summary>Fills the area with a vertical gradient between two colors.</summary>
    public void VerticalGradient(SpriteBatch sb, Rectangle area, Color top, Color bottom)
    {
        sb.Draw(Pixel, area, top);
        sb.Draw(Gradient, area, bottom);
    }

    /// <summary>Draws a rounded rectangle as a nine-slice of the generated panel texture.</summary>
    public void RoundedRect(SpriteBatch sb, Rectangle r, Color color, int radius = 24)
    {
        radius = Math.Min(radius, Math.Min(r.Width, r.Height) / 2);
        int s = PanelRadius;
        int[] sx = [0, s, s + 2];
        int[] sw = [s, 2, s];
        int[] dx = [r.X, r.X + radius, r.Right - radius];
        int[] dw = [radius, r.Width - (2 * radius), radius];
        int[] dy = [r.Y, r.Y + radius, r.Bottom - radius];
        int[] dh = [radius, r.Height - (2 * radius), radius];
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                sb.Draw(Panel, new Rectangle(dx[i], dy[j], dw[i], dh[j]), new Rectangle(sx[i], sx[j], sw[i], sw[j]), color);
            }
        }
    }

    /// <summary>Draws text centered on a point, with a soft outline and drop shadow.</summary>
    public void Text(SpriteBatch sb, SpriteFont font, string text, Vector2 center, Color color, float scale = 1, float outline = 3)
    {
        Vector2 origin = font.MeasureString(text) / 2;
        Color edge = Ink * (color.A / 255f);
        sb.DrawString(font, text, center + new Vector2(0, outline * 2), edge * 0.35f, 0, origin, scale, SpriteEffects.None, 0);
        if (outline > 0)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathF.Tau / 8;
                sb.DrawString(font, text, center + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * outline), edge, 0, origin, scale, SpriteEffects.None, 0);
            }
        }

        sb.DrawString(font, text, center, color, 0, origin, scale, SpriteEffects.None, 0);
    }

    /// <summary>Draws the monkey diving head first.</summary>
    /// <param name="sb">Sprite batch to draw into.</param>
    /// <param name="pos">Center of the monkey.</param>
    /// <param name="scale">1 is gameplay size.</param>
    /// <param name="tilt">Rotation in radians, from sideways movement.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="dazed">Shows crossed-out eyes after a crash.</param>
    public void Monkey(SpriteBatch sb, Vector2 pos, float scale, float tilt, float time, bool dazed = false)
    {
        float cos = MathF.Cos(tilt), sin = MathF.Sin(tilt);
        Vector2 P(float x, float y) => pos + (new Vector2((x * cos) - (y * sin), (x * sin) + (y * cos)) * scale);
        void E(float x, float y, float rx, float ry, Color c) => Ellipse(sb, P(x, y), new Vector2(rx, ry) * scale, c, tilt);

        // Tail curling up behind the monkey.
        for (int i = 0; i < 14; i++)
        {
            float t = i / 13f;
            float wave = MathF.Sin((t * 5) + (time * 7)) * 14 * t;
            E(18 + (t * 26) + wave, -58 - (t * 60) + (MathF.Cos(t * 4) * 6), 7 - (t * 2), 7 - (t * 2), FurDark);
        }

        // Legs kicking above the body.
        float kick = MathF.Sin(time * 11) * 6;
        for (int side = -1; side <= 1; side += 2)
        {
            float k = kick * side;
            for (int i = 0; i < 4; i++)
            {
                E(side * (16 + (i * 4)), -46 - (i * 11) + (k * i / 3), 9, 9, Fur);
            }

            E(side * 34, -92 + k, 13, 9, Skin);
        }

        // Body and belly.
        E(0, -18, 36, 42, Fur);
        E(0, -14, 23, 29, Skin);

        // Arms reaching out, flapping.
        float flap = MathF.Sin(time * 13) * 0.35f;
        for (int side = -1; side <= 1; side += 2)
        {
            float a = 1.05f + (flap * side);
            for (int i = 0; i < 5; i++)
            {
                float d = 14 + (i * 12);
                E(side * (28 + (MathF.Sin(a) * d)), -4 + (MathF.Cos(a) * d * 0.8f), 9, 9, Fur);
            }

            E(side * (28 + (MathF.Sin(a) * 66)), -4 + (MathF.Cos(a) * 53), 12, 12, Skin);
        }

        // Head, ears and face.
        for (int side = -1; side <= 1; side += 2)
        {
            E(side * 42, 34, 17, 17, Fur);
            E(side * 42, 34, 10, 10, Skin * 0.9f);
        }

        E(0, 40, 42, 40, Fur);
        E(0, 52, 31, 24, Skin);
        E(-14, 34, 17, 17, Skin);
        E(14, 34, 17, 17, Skin);
        E(-21, 56, 8, 5, new Color(255, 130, 130) * 0.45f);
        E(21, 56, 8, 5, new Color(255, 130, 130) * 0.45f);
        if (dazed)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 c = P(side * 13, 36);
                float l = 9 * scale;
                Line(sb, c - (new Vector2(l, l) * 0.7f), c + (new Vector2(l, l) * 0.7f), 4 * scale, Ink);
                Line(sb, c + (new Vector2(-l, l) * 0.7f), c + (new Vector2(l, -l) * 0.7f), 4 * scale, Ink);
            }

            E(0, 62, 9, 4, Ink);
        }
        else
        {
            for (int side = -1; side <= 1; side += 2)
            {
                E(side * 13, 36, 10, 11, Color.White);
                E(side * 12, 40, 6, 6.5f, Ink);
                E(side * 10, 37, 2, 2, Color.White);
            }

            E(0, 62, 6, 7 + (MathF.Sin(time * 5) * 1.5f), Ink);
        }
    }

    /// <summary>Draws a banana with a soft glow.</summary>
    public void Banana(SpriteBatch sb, Vector2 pos, float time, bool golden, float scale = 1)
    {
        Color body = golden ? Gold : BananaYellow;
        float bob = MathF.Sin(time * 3 + pos.X) * 0.18f;
        Halo(sb, pos, 58 * scale, (golden ? Gold : BananaYellow) * (golden ? 0.55f : 0.3f));
        for (int i = 0; i <= 12; i++)
        {
            float t = (i / 12f) - 0.5f;
            float angle = (t * 2.2f) + bob;
            float thick = 11 * (1 - (MathF.Abs(t) * 1.3f)) * scale;
            Vector2 p = pos + (new Vector2(MathF.Sin(angle) * 30, -MathF.Cos(angle) * 22 + 14) * scale);
            Disc(sb, p + new Vector2(0, 2 * scale), thick, new Color(200, 140, 20));
            Disc(sb, p, thick, body);
        }

        Disc(sb, pos + (new Vector2(MathF.Sin(-1.1f + bob) * 30, -MathF.Cos(-1.1f + bob) * 22 + 14) * scale), 4 * scale, FurDark);
        Disc(sb, pos + (new Vector2(MathF.Sin(1.1f + bob) * 30, -MathF.Cos(1.1f + bob) * 22 + 14) * scale), 3 * scale, FurDark);
        if (golden)
        {
            float twinkle = 0.5f + (0.5f * MathF.Sin(time * 8));
            Line(sb, pos + new Vector2(-28, -26) * scale, pos + new Vector2(-12, -26) * scale, 3, Color.White * twinkle);
            Line(sb, pos + new Vector2(-20, -34) * scale, pos + new Vector2(-20, -18) * scale, 3, Color.White * twinkle);
        }
    }

    /// <summary>Draws a floor: two leafy ledges either side of its gap.</summary>
    public void Floor(SpriteBatch sb, Floor floor, float time)
    {
        Color baseColor = floor.Moves ? new Color(204, 110, 60) : new Color(52, 140, 72);
        Color top = floor.Moves ? new Color(255, 170, 90) : new Color(120, 206, 92);
        Ledge(sb, -40, floor.GapLeft, floor.Y, baseColor, top, time, floor.GapWidth);
        Ledge(sb, floor.GapRight, DropRun.Width + 40, floor.Y, baseColor, top, time, floor.GapWidth + 7);
        Halo(sb, new Vector2(floor.GapLeft, floor.Y + 22), 30, Color.White * 0.25f);
        Halo(sb, new Vector2(floor.GapRight, floor.Y + 22), 30, Color.White * 0.25f);
    }

    private void Ledge(SpriteBatch sb, float x0, float x1, float y, Color body, Color top, float time, float seed)
    {
        if (x1 - x0 < 4)
        {
            return;
        }

        float h = DropRun.FloorThickness;
        RoundedRect(sb, new Rectangle((int)x0, (int)y + 10, (int)(x1 - x0), (int)h), Color.Black * 0.18f, 20);
        RoundedRect(sb, new Rectangle((int)x0, (int)y, (int)(x1 - x0), (int)h), Color.Lerp(body, Color.Black, 0.25f), 20);
        RoundedRect(sb, new Rectangle((int)x0, (int)y, (int)(x1 - x0), (int)h - 8), body, 20);
        RoundedRect(sb, new Rectangle((int)x0 + 6, (int)y + 4, (int)(x1 - x0) - 12, 10), top * 0.9f, 5);
        for (float x = x0 + 18; x < x1 - 12; x += 34)
        {
            float n = Hash(x + seed);
            Disc(sb, new Vector2(x, y + 2), 11 + (n * 6), top);
            if (n > 0.72f)
            {
                float sway = MathF.Sin(time * 2 + x) * 4;
                Line(sb, new Vector2(x, y + h - 6), new Vector2(x + sway, y + h + 18 + (n * 26)), 4, Color.Lerp(body, Color.Black, 0.35f));
                Disc(sb, new Vector2(x + sway, y + h + 18 + (n * 26)), 6, top);
            }
        }
    }

    private static float Hash(float v) => MathF.Abs(MathF.Sin(v * 12.9898f) * 43758.547f) % 1;

    private static float Dist(int x, int y, float cx, float cy) =>
        MathF.Sqrt(((x + 0.5f - cx) * (x + 0.5f - cx)) + ((y + 0.5f - cy) * (y + 0.5f - cy)));

    private static Texture2D Make(GraphicsDevice device, int w, int h, Func<int, int, float> alpha)
    {
        var data = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                data[(y * w) + x] = Color.White * alpha(x, y);
            }
        }

        var texture = new Texture2D(device, w, h);
        texture.SetData(data);
        return texture;
    }
}
