using DropMonkey.Gameplay;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace DropMonkey.Graphics;

/// <summary>
/// The 2014 pixel art (monkey, banana, brick floors, clouds), remastered: drawn crisp at any size,
/// with animation, pixel particles and the original's chunky framed buttons and lettering.
/// </summary>
public sealed class Art
{
    public static readonly Color Sky = new(40, 122, 232);
    public static readonly Color Navy = new(8, 42, 112);
    public static readonly Color Shadow = new(36, 36, 48);
    public static readonly Color Title = new(10, 48, 128);
    public static readonly Color Lime = new(126, 231, 44);
    public static readonly Color Red = new(236, 24, 24);
    public static readonly Color Yellow = new(255, 214, 40);
    public static readonly Color Gold = new(255, 168, 20);
    public static readonly Color Paper = new(250, 252, 255);
    public static readonly Color PaperShade = new(222, 230, 242);

    /// <summary>Creates the helper textures and loads the original sprites.</summary>
    /// <param name="device">Graphics device to create textures on.</param>
    /// <param name="content">Content manager that holds the sprites.</param>
    public Art(GraphicsDevice device, ContentManager content)
    {
        Pixel = new Texture2D(device, 1, 1);
        Pixel.SetData([Color.White]);
        Gradient = new Texture2D(device, 1, 256);
        Gradient.SetData(Enumerable.Range(0, 256).Select(i => Color.White * (i / 255f)).ToArray());
        Texture2D Load(string name) => content.Load<Texture2D>("Sprites/" + name);
        Monkey = Load("monkey");
        MonkeyLeft = Load("monkeyLeft");
        MonkeyRight = Load("monkeyRight");
        Banana = Load("banana");
        Floor = Load("floor");
        FloorEdge = Load("floorEdge");
        CloudLarge = Load("cloudLarge");
        CloudSmall = Load("cloudSmall");
        Instructions = Load("instructions");
    }

    public Texture2D Pixel { get; }
    public Texture2D Gradient { get; }
    public Texture2D Monkey { get; }
    public Texture2D MonkeyLeft { get; }
    public Texture2D MonkeyRight { get; }
    public Texture2D Banana { get; }
    public Texture2D Floor { get; }
    public Texture2D FloorEdge { get; }
    public Texture2D CloudLarge { get; }
    public Texture2D CloudSmall { get; }
    public Texture2D Instructions { get; }

    /// <summary>Draws a filled rectangle.</summary>
    public void Rect(SpriteBatch sb, float x, float y, float w, float h, Color color) =>
        sb.Draw(Pixel, new Vector2(x, y), null, color, 0, Vector2.Zero, new Vector2(w, h), SpriteEffects.None, 0);

    /// <summary>Draws a straight line of the given thickness.</summary>
    public void Line(SpriteBatch sb, Vector2 a, Vector2 b, float thickness, Color color)
    {
        Vector2 d = b - a;
        sb.Draw(Pixel, a, null, color, MathF.Atan2(d.Y, d.X), new Vector2(0, 0.5f), new Vector2(d.Length(), thickness), SpriteEffects.None, 0);
    }

    /// <summary>Fills an area with a vertical gradient between two colors.</summary>
    public void VerticalGradient(SpriteBatch sb, Rectangle area, Color top, Color bottom)
    {
        sb.Draw(Pixel, area, top);
        sb.Draw(Gradient, area, bottom);
    }

    /// <summary>Draws pixel text centered on a point, with the original's hard drop shadow.</summary>
    public void Text(SpriteBatch sb, string text, Vector2 center, float px, Color color, bool shadow = true) =>
        PixelFont.Draw(sb, Pixel, text, center, px, color, shadow ? Shadow * (color.A / 255f) : null);

    /// <summary>A four-pointed pixel sparkle.</summary>
    public void Sparkle(SpriteBatch sb, Vector2 at, float size, Color color)
    {
        float u = Math.Max(2, size / 3);
        Rect(sb, at.X - (u / 2), at.Y - size, u, size * 2, color);
        Rect(sb, at.X - size, at.Y - (u / 2), size * 2, u, color);
    }

    /// <summary>A notched pixel frame like the 2014 buttons: navy border, two-tone fill.</summary>
    public void Frame(SpriteBatch sb, Rectangle r, Color top, Color bottom, int u = 6)
    {
        Notched(sb, r, Navy, u);
        var inner = new Rectangle(r.X + u, r.Y + u, r.Width - (2 * u), r.Height - (2 * u));
        Notched(sb, inner, bottom, u);
        Notched(sb, new Rectangle(inner.X, inner.Y, inner.Width, inner.Height / 2), top, u, roundBottom: false);
        Rect(sb, inner.X + u, inner.Y + (u / 2), inner.Width - (2 * u), u / 2, Color.White * 0.9f);
    }

    /// <summary>The 2014 score panel: notched navy frame with a steel-to-white gradient.</summary>
    public void Panel(SpriteBatch sb, Rectangle r, int u = 6)
    {
        Notched(sb, new Rectangle(r.X + u, r.Y + (2 * u), r.Width, r.Height), Color.Black * 0.25f, u);
        Notched(sb, r, Navy, u);
        var inner = new Rectangle(r.X + u, r.Y + u, r.Width - (2 * u), r.Height - (2 * u));
        Notched(sb, inner, Paper, u);
        sb.Draw(Gradient, new Rectangle(inner.X + u, inner.Y, inner.Width - (2 * u), inner.Height), null, new Color(110, 140, 190) * 0.9f, 0, Vector2.Zero, SpriteEffects.FlipVertically, 0);
    }

    /// <summary>A pressable pixel button with a text label or a drawn icon.</summary>
    public void Button(SpriteBatch sb, Rectangle r, string label, bool pressed, Action<Vector2>? icon = null, float px = 7)
    {
        Notched(sb, new Rectangle(r.X, r.Y + 10, r.Width, r.Height), Color.Black * 0.3f, 6);
        if (pressed)
        {
            r.Offset(0, 6);
        }

        Frame(sb, r, Paper, PaperShade);
        if (icon != null)
        {
            icon(r.Center.ToVector2());
        }
        else
        {
            Text(sb, label, r.Center.ToVector2() + new Vector2(0, 2), px, Navy, false);
        }
    }

    /// <summary>The play triangle from the 2014 menu.</summary>
    public void PlayIcon(SpriteBatch sb, Vector2 c)
    {
        for (int i = 0; i < 12; i++)
        {
            float h = 72 - (i * 6);
            Rect(sb, c.X - 22 + (i * 5), c.Y - (h / 2), 5, h, Navy);
        }
    }

    /// <summary>The 1-2-3 podium from the 2014 menu.</summary>
    public void PodiumIcon(SpriteBatch sb, Vector2 c)
    {
        Rect(sb, c.X - 25, c.Y - 40, 50, 76, Navy);
        Rect(sb, c.X - 75, c.Y - 5, 52, 41, Navy);
        Rect(sb, c.X + 23, c.Y + 5, 52, 31, Navy);
        PixelFont.Draw(sb, Pixel, "1", c + new Vector2(0, -24), 3, Color.White);
        PixelFont.Draw(sb, Pixel, "2", c + new Vector2(-49, 14), 3, Color.White);
        PixelFont.Draw(sb, Pixel, "3", c + new Vector2(49, 20), 3, Color.White);
    }

    /// <summary>The speaker from the 2014 menu, with sound waves or a cross.</summary>
    public void SpeakerIcon(SpriteBatch sb, Vector2 c, bool on, float time)
    {
        Rect(sb, c.X - 50, c.Y - 18, 26, 36, Navy);
        for (int i = 0; i < 6; i++)
        {
            Rect(sb, c.X - 24 + (i * 5), c.Y - 18 - (i * 6), 5, 36 + (i * 12), Navy);
        }

        if (!on)
        {
            Line(sb, c + new Vector2(18, -22), c + new Vector2(58, 22), 9, Red);
            Line(sb, c + new Vector2(18, 22), c + new Vector2(58, -22), 9, Red);
            return;
        }

        for (int w = 0; w < 3; w++)
        {
            float pulse = 0.55f + (0.45f * MathF.Sin((time * 6) - w));
            float x = c.X + 16 + (w * 15);
            float h = 18 + (w * 18);
            Rect(sb, x, c.Y - h, 6, h * 2, Navy * pulse);
        }
    }

    /// <summary>Draws the monkey sprite, leaning with its movement, squashing as it wobbles.</summary>
    /// <param name="sb">Sprite batch to draw into.</param>
    /// <param name="pos">Center of the monkey.</param>
    /// <param name="velocity">Sideways speed, picks the leaning sprite.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="scale">Size relative to the 2014 sprite.</param>
    /// <param name="spin">Rotation, used when it tumbles after a crash.</param>
    public void MonkeySprite(SpriteBatch sb, Vector2 pos, float velocity, float time, float scale = 1.2f, float spin = 0)
    {
        Texture2D t = velocity < -80 ? MonkeyLeft : velocity > 80 ? MonkeyRight : Monkey;
        float wobble = MathF.Sin(time * 14) * 0.05f;
        var s = new Vector2(scale * (1 + wobble), scale * (1 - wobble));
        sb.Draw(t, pos, null, Color.White, spin, new Vector2(t.Width, t.Height) / 2, s, SpriteEffects.None, 0);
    }

    /// <summary>Draws a bobbing banana; golden ones are tinted and sparkle.</summary>
    public void BananaSprite(SpriteBatch sb, Vector2 pos, float time, bool golden, float scale = 1.15f)
    {
        float bob = MathF.Sin((time * 4) + pos.X) * 5;
        float pulse = 1 + (MathF.Sin((time * 6) + pos.X) * 0.06f);
        Vector2 at = pos + new Vector2(0, bob);
        sb.Draw(Banana, at, null, golden ? new Color(255, 190, 60) : Color.White, MathF.Sin((time * 3) + pos.X) * 0.15f,
            new Vector2(Banana.Width, Banana.Height) / 2, scale * pulse, SpriteEffects.None, 0);
        if (golden)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = (time * 3) + (i * MathF.Tau / 3);
                float twinkle = 0.5f + (0.5f * MathF.Sin((time * 9) + i));
                Sparkle(sb, at + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * 46), 7 * twinkle + 3, Color.White * twinkle);
            }
        }
    }

    /// <summary>Draws a floor of the 2014 brick tiles, with the gap edges marked.</summary>
    public void FloorSprite(SpriteBatch sb, Floor floor, float time)
    {
        Color tint = floor.Moves ? new Color(255, 196, 170) : Color.White;
        Bricks(sb, floor.GapLeft, floor.Y, -1, tint);
        Bricks(sb, floor.GapRight, floor.Y, 1, tint);
        float blink = 0.5f + (0.5f * MathF.Sin(time * 8));
        Sparkle(sb, new Vector2(floor.GapLeft, floor.Y - 4), 6, Color.White * blink);
        Sparkle(sb, new Vector2(floor.GapRight, floor.Y - 4), 6, Color.White * blink);
        if (floor.Moves)
        {
            float dir = MathF.Cos(floor.DriftPhase) >= 0 ? 1 : -1;
            for (int i = 0; i < 3; i++)
            {
                float x = floor.GapCenter + (dir * (i * 16 - 16));
                Rect(sb, x - 3, floor.Y + 26 + (i % 2 * 2), 6, 14, Color.White * 0.8f);
            }
        }
    }

    private void Bricks(SpriteBatch sb, float edge, float y, int direction, Color tint)
    {
        Rect(sb, direction < 0 ? 0 : edge, y + 67, direction < 0 ? edge : DropRun.Width - edge, 8, Color.Black * 0.18f);
        float x = edge;
        while (direction < 0 ? x > 0 : x < DropRun.Width)
        {
            float left = direction < 0 ? x - Floor.Width : x;
            sb.Draw(Floor, new Vector2(left, y), tint);
            x += direction * Floor.Width;
        }

        sb.Draw(FloorEdge, new Vector2(direction < 0 ? edge - FloorEdge.Width : edge, y), null, tint, 0, Vector2.Zero, 1,
            direction < 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);
    }

    private void Notched(SpriteBatch sb, Rectangle r, Color color, int u, bool roundBottom = true)
    {
        Rect(sb, r.X + u, r.Y, r.Width - (2 * u), r.Height, color);
        Rect(sb, r.X, r.Y + u, u, r.Height - (roundBottom ? 2 * u : u), color);
        Rect(sb, r.Right - u, r.Y + u, u, r.Height - (roundBottom ? 2 * u : u), color);
    }
}
