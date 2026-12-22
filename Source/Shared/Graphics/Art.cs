using DropMonkey.Gameplay;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace DropMonkey.Graphics;

/// <summary>
/// The HD remake of the 2014 art: the sprites painted by Tools/RefreshArtwork.ps1, animated
/// and lit at runtime, with the Lilita One font for all text.
/// </summary>
public sealed class Art
{
    public static readonly Color Sky = new(40, 122, 232);
    public static readonly Color Navy = new(10, 46, 120);
    public static readonly Color Shadow = new(16, 30, 70);
    public static readonly Color Title = new(255, 255, 255);
    public static readonly Color Lime = new(140, 236, 60);
    public static readonly Color Red = new(240, 60, 50);
    public static readonly Color Yellow = new(255, 214, 40);
    public static readonly Color Gold = new(255, 168, 20);

    private const int MonkeyFrame = 240;
    private const int CircleSize = 64;

    /// <summary>Creates helper textures and loads the sprites and fonts.</summary>
    /// <param name="device">Graphics device to create textures on.</param>
    /// <param name="content">Content manager that holds the sprites.</param>
    public Art(GraphicsDevice device, ContentManager content)
    {
        Pixel = new Texture2D(device, 1, 1);
        Pixel.SetData([Color.White]);
        Gradient = new Texture2D(device, 1, 256);
        Gradient.SetData(Enumerable.Range(0, 256).Select(i => Color.White * (i / 255f)).ToArray());
        float r = CircleSize / 2f;
        var glow = new Color[CircleSize * CircleSize];
        var circle = new Color[CircleSize * CircleSize];
        for (int i = 0; i < glow.Length; i++)
        {
            float d = Vector2.Distance(new Vector2((i % CircleSize) + 0.5f, (i / CircleSize) + 0.5f), new Vector2(r));
            glow[i] = Color.White * MathF.Pow(Math.Clamp(1 - (d / r), 0, 1), 2);
            circle[i] = Color.White * Math.Clamp(r - d, 0, 1);
        }

        Glow = new Texture2D(device, CircleSize, CircleSize);
        Glow.SetData(glow);
        Circle = new Texture2D(device, CircleSize, CircleSize);
        Circle.SetData(circle);

        Texture2D Load(string name) => content.Load<Texture2D>("Sprites/" + name);
        Monkeys = [.. Enumerable.Range(0, Progress.Skins.Length).Select(s => Load(s == 0 ? "monkey" : "monkey" + s))];
        Banana = Load("banana");
        BananaGold = Load("bananaGold");
        FloorTiles = [.. Enumerable.Range(0, 4).Select(z => Load("floor" + z))];
        FloorEdges = [.. Enumerable.Range(0, 4).Select(z => Load("floorEdge" + z))];
        Powers = [.. Enumerable.Range(0, PowerTints.Length).Select(k => Load("power" + k))];
        Bird = Load("bird");
        Coconut = Load("coconut");
        CloudLarge = Load("cloudLarge");
        CloudSmall = Load("cloudSmall");
        ButtonTexture = Load("button");
        PanelTexture = Load("panel");
        IconPlay = Load("iconPlay");
        IconTrophy = Load("iconTrophy");
        IconSound = Load("iconSound");
        IconMute = Load("iconMute");
        SparkleTexture = Load("sparkle");
        HandTexture = Load("hand");
        Sun = Load("sun");
        ButtonGloss = Load("buttonGloss");
        Logo = Load("logo");
        Vignette = Load("vignette");
        Font = content.Load<SpriteFont>("Font/Font");
        Big = content.Load<SpriteFont>("Font/Big");
    }

    public Texture2D Pixel { get; }
    public Texture2D Gradient { get; }
    public Texture2D Glow { get; }
    public Texture2D Circle { get; }
    /// <summary>Power-up colors: shield, magnet, slow motion, tiny monkey, banana frenzy.</summary>
    public static readonly Color[] PowerTints = [new(70, 170, 255), new(255, 80, 80), new(170, 100, 255), new(40, 190, 110), new(255, 150, 20)];

    /// <summary>The monkey sprite sheets, one per helmet skin.</summary>
    public Texture2D[] Monkeys { get; }

    /// <summary>The skin the player picked.</summary>
    public int Skin { get; set; }

    public Texture2D Monkey => Monkeys[Math.Clamp(Skin, 0, Monkeys.Length - 1)];
    public Texture2D Bird { get; }
    public Texture2D Coconut { get; }
    public Texture2D Banana { get; }
    public Texture2D BananaGold { get; }
    public Texture2D[] FloorTiles { get; }
    public Texture2D[] FloorEdges { get; }
    public Texture2D[] Powers { get; }
    public Texture2D CloudLarge { get; }
    public Texture2D CloudSmall { get; }
    public Texture2D ButtonTexture { get; }
    public Texture2D PanelTexture { get; }
    public Texture2D IconPlay { get; }
    public Texture2D IconTrophy { get; }
    public Texture2D IconSound { get; }
    public Texture2D IconMute { get; }
    public Texture2D SparkleTexture { get; }
    public Texture2D HandTexture { get; }
    public Texture2D Sun { get; }
    public Texture2D ButtonGloss { get; }
    public Texture2D Logo { get; }
    public Texture2D Vignette { get; }
    public SpriteFont Font { get; }
    public SpriteFont Big { get; }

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

    /// <summary>A soft round glow.</summary>
    public void Halo(SpriteBatch sb, Vector2 at, float radius, Color color) =>
        sb.Draw(Glow, at, null, color, 0, new Vector2(CircleSize / 2f), radius * 2 / CircleSize, SpriteEffects.None, 0);

    /// <summary>A filled, anti-aliased circle.</summary>
    public void Disc(SpriteBatch sb, Vector2 at, float radius, Color color) =>
        sb.Draw(Circle, at, null, color, 0, new Vector2(CircleSize / 2f), radius * 2 / CircleSize, SpriteEffects.None, 0);

    /// <summary>A four-pointed sparkle with a soft glow.</summary>
    public void Sparkle(SpriteBatch sb, Vector2 at, float size, Color color, float rotation = 0) =>
        sb.Draw(SparkleTexture, at, null, color, rotation, new Vector2(32), size / 16, SpriteEffects.None, 0);

    /// <summary>Measures text drawn with <see cref="Text"/> at the given size.</summary>
    /// <param name="text">The text.</param>
    /// <param name="px">Size: capital letters are about 7 times this tall.</param>
    /// <returns>Width and height in screen pixels.</returns>
    public Vector2 Measure(string text, float px)
    {
        (SpriteFont font, float scale) = Pick(px);
        return font.MeasureString(text) * scale;
    }

    /// <summary>Draws text centered on a point, with a navy outline and drop shadow.</summary>
    /// <param name="sb">Sprite batch to draw into.</param>
    /// <param name="text">The text.</param>
    /// <param name="center">Center of the text block.</param>
    /// <param name="px">Size: capital letters are about 7 times this tall.</param>
    /// <param name="color">Fill color.</param>
    /// <param name="outline">False draws plain text, for use on light panels.</param>
    public void Text(SpriteBatch sb, string text, Vector2 center, float px, Color color, bool outline = true)
    {
        if (text.Contains('\n'))
        {
            string[] lines = text.Split('\n');
            float step = px * 9.5f;
            for (int l = 0; l < lines.Length; l++)
            {
                Text(sb, lines[l], center + new Vector2(0, (l - ((lines.Length - 1) / 2f)) * step), px, color, outline);
            }

            return;
        }

        (SpriteFont font, float scale) = Pick(px);
        Vector2 origin = font.MeasureString(text) / 2;
        float alpha = color.A / 255f;
        if (outline)
        {
            float o = Math.Max(2, px * 0.45f);
            sb.DrawString(font, text, center + new Vector2(0, o * 1.6f), Shadow * 0.5f * alpha, 0, origin, scale, SpriteEffects.None, 0);
            for (int i = 0; i < 12; i++)
            {
                float a = i * MathF.Tau / 12;
                sb.DrawString(font, text, center + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * o), Shadow * alpha, 0, origin, scale, SpriteEffects.None, 0);
            }
        }

        sb.DrawString(font, text, center, color, 0, origin, scale, SpriteEffects.None, 0);
    }

    /// <summary>Draws a word with each letter bouncing in a wave, for titles.</summary>
    public void WaveText(SpriteBatch sb, string text, Vector2 center, float px, Color color, float time)
    {
        float x = center.X - (Measure(text, px).X / 2);
        for (int i = 0; i < text.Length; i++)
        {
            string letter = text[i].ToString();
            float w = Measure(letter, px).X;
            float lift = MathF.Max(0, MathF.Sin((time * 3) - (i * 0.45f))) * px * 2.2f;
            Text(sb, letter, new Vector2(x + (w / 2), center.Y - lift), px, color);
            x += w;
        }
    }

    /// <summary>A rounded panel frame, as a nine-slice of the painted panel.</summary>
    public void Panel(SpriteBatch sb, Rectangle r, int u = 6)
    {
        NineSlice(sb, PanelTexture, new Rectangle(r.X + 4, r.Y + 12, r.Width, r.Height), Color.Black * 0.25f);
        NineSlice(sb, PanelTexture, r, Color.White);
    }

    /// <summary>A text box or plain frame.</summary>
    public void Frame(SpriteBatch sb, Rectangle r, Color top, Color bottom, int u = 6) => NineSlice(sb, PanelTexture, r, Color.White);

    /// <summary>A glossy button with a label or an icon; pressed buttons sink.</summary>
    public void Button(SpriteBatch sb, Rectangle r, string label, bool pressed, Action<Vector2>? icon = null, float px = 7, Color? tint = null)
    {
        NineSlice(sb, ButtonTexture, new Rectangle(r.X, r.Y + 10, r.Width, r.Height), Color.Black * 0.3f);
        if (pressed)
        {
            r.Offset(0, 7);
        }

        NineSlice(sb, ButtonTexture, r, tint ?? new Color(60, 160, 245));
        NineSlice(sb, ButtonGloss, r, Color.White);
        if (icon != null)
        {
            icon(r.Center.ToVector2());
        }
        else
        {
            // Long labels shrink to fit the button.
            float size = px * Math.Min(1, r.Height / 120f);
            size *= Math.Min(1, (r.Width - 40) / Math.Max(1, Measure(label, size).X));
            Text(sb, label, r.Center.ToVector2() - new Vector2(0, 3), size, Color.White);
        }
    }

    public void PlayIcon(SpriteBatch sb, Vector2 c) => Icon(sb, IconPlay, c + new Vector2(8, 0), 96);

    public void PodiumIcon(SpriteBatch sb, Vector2 c) => Icon(sb, IconTrophy, c, 100);

    public void SpeakerIcon(SpriteBatch sb, Vector2 c, bool on, float time) =>
        Icon(sb, on ? IconSound : IconMute, c, 96 * (on ? 1 + (MathF.Sin(time * 5) * 0.04f) : 1));

    /// <summary>Draws the animated monkey: flapping arms, blinking, leaning into turns, dizzy after a crash.</summary>
    /// <param name="sb">Sprite batch to draw into.</param>
    /// <param name="pos">Center of the monkey.</param>
    /// <param name="velocity">Sideways speed; picks the leaning frames.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="scale">1.2 is gameplay size.</param>
    /// <param name="spin">Rotation, used when it tumbles.</param>
    /// <param name="dazed">Shows the dizzy face.</param>
    /// <param name="skin">Helmet skin to draw, or -1 for the player's skin.</param>
    /// <param name="tint">Color to draw with, such as gray for a locked skin.</param>
    public void MonkeySprite(SpriteBatch sb, Vector2 pos, float velocity, float time, float scale = 1.2f, float spin = 0, bool dazed = false, int skin = -1, Color? tint = null)
    {
        int frame = dazed ? 6
            : velocity < -140 ? 4
            : velocity > 140 ? 5
            : time % 3.1f < 0.13f ? 7
            : (int)(time * 11) % 4;
        float wobble = MathF.Sin(time * 9) * 0.035f;
        var size = new Vector2(1 + wobble, 1 - wobble) * scale * 0.56f;
        Texture2D sheet = skin < 0 ? Monkey : Monkeys[Math.Clamp(skin, 0, Monkeys.Length - 1)];
        sb.Draw(sheet, pos, new Rectangle(frame * MonkeyFrame, 0, MonkeyFrame, MonkeyFrame), tint ?? Color.White, spin,
            new Vector2(MonkeyFrame / 2f), size, SpriteEffects.None, 0);
        if (dazed)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = (time * 5) + (i * MathF.Tau / 3);
                Sparkle(sb, pos + new Vector2(MathF.Cos(a) * 60 * scale, 50 * scale + (MathF.Sin(a) * 16 * scale)), 10, Yellow, a);
            }
        }
    }

    /// <summary>Draws a bobbing, glowing banana; golden ones twinkle.</summary>
    public void BananaSprite(SpriteBatch sb, Vector2 pos, float time, bool golden, float scale = 1.15f)
    {
        float bob = MathF.Sin((time * 4) + pos.X) * 6;
        Vector2 at = pos + new Vector2(0, bob);
        Halo(sb, at, 64 * scale, (golden ? Gold : Yellow) * (golden ? 0.6f : 0.35f));
        Texture2D t = golden ? BananaGold : Banana;
        float pulse = 1 + (MathF.Sin((time * 6) + pos.X) * 0.06f);
        sb.Draw(t, at, null, Color.White, MathF.Sin((time * 3) + pos.X) * 0.2f, new Vector2(t.Width, t.Height) / 2, 0.58f * scale * pulse, SpriteEffects.None, 0);
        if (golden)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = (time * 2.5f) + (i * MathF.Tau / 3);
                float twinkle = 0.4f + (0.6f * MathF.Abs(MathF.Sin((time * 5) + i)));
                Sparkle(sb, at + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * 50 * scale), 9 * twinkle, Color.White * twinkle, a);
            }
        }
    }

    /// <summary>
    /// Draws a floor of HD bricks with rounded ends at its openings. Each kind has its own tint
    /// and marks: arrows on sliding gaps (and pause bars when a stop-and-go gap waits), inward
    /// arrows on closing gaps, springs on bouncy floors, a golden glow under a second gap and
    /// cracks on a cracked panel. During banana fever (gold from 0 to 1) every floor turns a
    /// shimmering gold, to show it can be smashed.
    /// </summary>
    public void FloorSprite(SpriteBatch sb, Floor floor, float time, float gold = 0)
    {
        Color tint = floor.Smashed ? Color.White : floor.Kind switch
        {
            FloorKind.Moving => new Color(255, 205, 190),
            FloorKind.StopGo => new Color(255, 226, 160),
            FloorKind.Closing => new Color(200, 222, 255),
            FloorKind.Bouncy => new Color(190, 255, 190),
            _ => Color.White,
        };

        if (gold > 0)
        {
            float shimmer = 0.5f + (0.5f * MathF.Sin((time * 6) + (floor.Number * 0.9f)));
            tint = Color.Lerp(tint, Color.Lerp(new Color(255, 190, 50), new Color(255, 236, 140), shimmer), gold * 0.9f);
        }

        // The openings, left to right; the bricks fill everything in between.
        var openings = new List<(float L, float R)> { (floor.GapLeft, floor.GapRight) };
        bool cracked = floor.Kind == FloorKind.Cracked && floor.HasSide;
        if (floor.HasSide)
        {
            openings.Add((floor.SideLeft, floor.SideRight));
            openings.Sort();
        }

        float from = float.NegativeInfinity;
        foreach ((float l, float r) in openings)
        {
            Span(sb, from, l, floor.Y, tint, floor.Zone);
            from = r;
        }

        Span(sb, from, float.PositiveInfinity, floor.Y, tint, floor.Zone);
        if (gold > 0)
        {
            // A shimmering gold layer over the bricks, inside their rounded ends.
            float cap = FloorEdges[floor.Zone].Width * DropRun.FloorThickness / 96f;
            Color glaze = Color.Lerp(Gold, Yellow, 0.5f + (0.5f * MathF.Sin((time * 6) + (floor.Number * 0.9f)))) * (0.45f * gold);
            float left = 0;
            foreach ((float l, float r) in openings.Append((DropRun.Width + cap, DropRun.Width + cap)))
            {
                float x0 = left <= 0 ? 0 : left + cap, x1 = Math.Min(DropRun.Width, l - cap);
                if (x1 > x0)
                {
                    Rect(sb, x0, floor.Y + 6, x1 - x0, DropRun.FloorThickness - 14, glaze);
                }

                left = r;
            }
        }

        if (floor.Smashed)
        {
            return;
        }

        var c = new Vector2(floor.GapCenter, floor.Y + 34);
        Color mark = Color.White * 0.85f;
        if (cracked && !floor.Crumbled)
        {
            CrackedSlab(sb, floor, time);
        }

        if (floor.Kind == FloorKind.TwoGap && floor.HasSide)
        {
            Halo(sb, new Vector2(floor.SideCenter, floor.Y + 40), 70 + (MathF.Sin(time * 6) * 8), Gold * 0.45f);
        }

        if (floor.Kind == FloorKind.Bouncy)
        {
            for (float x = 50; x < DropRun.Width; x += 110)
            {
                if (x > floor.GapLeft - 20 && x < floor.GapRight + 20)
                {
                    continue;
                }

                // Two stacked chevrons that hop, outlined so they read on every zone's floor.
                float hop = floor.Bounced ? 0 : MathF.Abs(MathF.Sin((time * 5) + x)) * 6;
                for (int k = 0; k < 2; k++)
                {
                    var p = new Vector2(x, floor.Y - 6 - hop - (k * 14));
                    foreach ((float width, Color color) in new[] { (11f, Shadow), (6f, Lime) })
                    {
                        Line(sb, p + new Vector2(-17, 0), p + new Vector2(0, -14), width, color);
                        Line(sb, p + new Vector2(0, -14), p + new Vector2(17, 0), width, color);
                    }
                }
            }
        }

        if (floor.Kind == FloorKind.Closing)
        {
            foreach (float dir in new[] { -1f, 1f })
            {
                var e = new Vector2(dir < 0 ? floor.GapLeft + 16 : floor.GapRight - 16, c.Y);
                Line(sb, e, e - new Vector2(dir * 22, 0), 6, mark);
                Line(sb, e - new Vector2(dir * 24, 0), e - new Vector2(dir * 10, 12), 6, mark);
                Line(sb, e - new Vector2(dir * 24, 0), e - new Vector2(dir * 10, -12), 6, mark);
            }
        }

        if (floor.Moves)
        {
            bool waiting = floor.Kind == FloorKind.StopGo && (floor.DriftPhase / MathF.PI) % 1 > 0.55f;
            if (waiting)
            {
                Rect(sb, c.X - 14, c.Y - 14, 9, 28, mark);
                Rect(sb, c.X + 5, c.Y - 14, 9, 28, mark);
            }
            else
            {
                float dir = floor.Kind == FloorKind.StopGo
                    ? ((int)MathF.Floor(floor.DriftPhase / MathF.PI) % 2 == 0 ? 1 : -1)
                    : MathF.Cos(floor.DriftPhase) >= 0 ? 1 : -1;
                Line(sb, c - new Vector2(dir * 22, 0), c + new Vector2(dir * 22, 0), 6, mark);
                Line(sb, c + new Vector2(dir * 24, 0), c + new Vector2(dir * 8, -12), 6, mark);
                Line(sb, c + new Vector2(dir * 24, 0), c + new Vector2(dir * 8, 12), 6, mark);
            }
        }
    }

    // A cracked panel: a separate pale slab in the opening, split by thick jagged cracks. It
    // trembles and sheds crumbs, so it reads as "this breaks" from the corner of the eye.
    private void CrackedSlab(SpriteBatch sb, Floor floor, float time)
    {
        const float t = DropRun.FloorThickness;
        float l = floor.SideLeft + 4, r = floor.SideRight - 4, w = r - l;
        float y = floor.Y + (MathF.Sin((time * 22) + floor.Number) * 2);
        Span(sb, l, r, y, new Color(200, 190, 180), floor.Zone);
        Rect(sb, l + 8, y + 7, w - 16, t - 14, new Color(240, 214, 160) * 0.8f);

        // One crack zigzags across the slab, with two branches running down from it.
        var points = new Vector2[7];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = new Vector2(l + 10 + ((w - 20) * i / (points.Length - 1)), y + (t * (i % 2 == 0 ? 0.32f : 0.62f)));
        }

        foreach ((float width, Color color) in new[] { (10f, new Color(90, 50, 30)), (5f, new Color(40, 20, 10)) })
        {
            for (int i = 1; i < points.Length; i++)
            {
                Line(sb, points[i - 1], points[i], width, color);
            }

            foreach (int i in new[] { 2, 4 })
            {
                Vector2 mid = points[i] + new Vector2(14, (t * 0.2f) + 4);
                Line(sb, points[i], mid, width * 0.8f, color);
                Line(sb, mid, new Vector2(mid.X - 10, y + t - 4), width * 0.8f, color);
            }
        }

        // Crumbs trickling off its underside.
        for (int i = 0; i < 5; i++)
        {
            float phase = ((time * 0.9f) + (i * 0.37f) + (floor.Number * 0.13f)) % 1;
            float x = l + (w * (0.12f + (0.76f * ((i * 0.618f) % 1))));
            Rect(sb, x - 4, y + t + (phase * 70), 8, 8, new Color(170, 120, 70) * (1 - phase));
        }
    }

    // A run of bricks from x0 to x1, with a rounded end wherever it meets an opening (an
    // infinite end runs off the screen). Tiles start at a rounded end, so the wave on top
    // continues into the end piece; a run with two rounded ends trims its last tile.
    private void Span(SpriteBatch sb, float x0, float x1, float y, Color tint, int zone)
    {
        Texture2D tileTexture = FloorTiles[zone], edgeTexture = FloorEdges[zone];
        const float s = DropRun.FloorThickness / 96f;
        float tile = tileTexture.Width * s;
        float cap = edgeTexture.Width * s;
        bool capLeft = !float.IsInfinity(x0), capRight = !float.IsInfinity(x1);
        float left = capLeft ? x0 : -tile, right = capRight ? x1 : DropRun.Width + tile;
        if (right - left < 1)
        {
            return;
        }

        Rect(sb, Math.Max(0, left), y + DropRun.FloorThickness - 2, Math.Min(DropRun.Width, right) - Math.Max(0, left), 10, Color.Black * 0.16f);
        if (capRight && !capLeft)
        {
            for (float x = right - (cap * 0.5f); x > left; x -= tile)
            {
                sb.Draw(tileTexture, new Vector2(x - tile, y), null, tint, 0, Vector2.Zero, s, SpriteEffects.None, 0);
            }
        }
        else
        {
            float end = capRight ? right - (cap * 0.5f) : right;
            for (float x = capLeft ? left + (cap * 0.5f) : left; x < end; x += tile)
            {
                float w = Math.Min(tile, end - x);
                sb.Draw(tileTexture, new Vector2(x, y), new Rectangle(0, 0, (int)MathF.Ceiling(w / s), tileTexture.Height), tint, 0, Vector2.Zero, s, SpriteEffects.None, 0);
            }
        }

        if (capRight)
        {
            sb.Draw(edgeTexture, new Vector2(right - cap, y), null, tint, 0, Vector2.Zero, s, SpriteEffects.None, 0);
        }

        if (capLeft)
        {
            sb.Draw(edgeTexture, new Vector2(left, y), null, tint, 0, Vector2.Zero, s, SpriteEffects.FlipHorizontally, 0);
        }
    }

    /// <summary>A bird flapping across, facing the way it flies.</summary>
    public void BirdSprite(SpriteBatch sb, Hazard bird, float time)
    {
        int frame = (int)(time * 8) % 2;
        sb.Draw(Bird, new Vector2(bird.X, bird.Y + (MathF.Sin(time * 8) * 4)), new Rectangle(frame * 160, 0, 160, 120), Color.White, 0,
            new Vector2(80, 60), 0.8f, bird.VX > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }

    /// <summary>A tumbling coconut.</summary>
    public void CoconutSprite(SpriteBatch sb, Vector2 at, float time) =>
        sb.Draw(Coconut, at, null, Color.White, time * 5, new Vector2(56), 0.75f, SpriteEffects.None, 0);

    /// <summary>A bobbing power-up bubble: 0 shield, 1 magnet, 2 slow motion, 3 tiny monkey, 4 banana frenzy.</summary>
    public void PowerUpSprite(SpriteBatch sb, Vector2 pos, float time, int kind, float scale = 1)
    {
        Color[] tints = PowerTints;
        Vector2 at = pos + new Vector2(0, MathF.Sin((time * 3) + pos.X) * 8);
        float pulse = 1 + (MathF.Sin(time * 7) * 0.06f);
        Halo(sb, at, 80 * scale * pulse, tints[kind] * 0.55f);
        sb.Draw(Powers[kind], at, null, Color.White, MathF.Sin(time * 2) * 0.12f, new Vector2(64), 0.8f * scale * pulse, SpriteEffects.None, 0);
        Sparkle(sb, at + (new Vector2(MathF.Cos(time * 3), MathF.Sin(time * 3)) * 52 * scale), 8, Color.White, time);
    }

    /// <summary>The protective bubble around a shielded monkey.</summary>
    public void ShieldBubble(SpriteBatch sb, Vector2 at, float time)
    {
        float r = 96 + (MathF.Sin(time * 5) * 4);
        Halo(sb, at, r * 1.4f, new Color(90, 180, 255) * 0.35f);
        Disc(sb, at, r, new Color(150, 210, 255) * 0.16f);
        for (int i = 0; i < 3; i++)
        {
            float a = (time * 2) + (i * MathF.Tau / 3);
            Sparkle(sb, at + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * r), 10, Color.White * 0.9f, a);
        }
    }

    /// <summary>The pointing hand for the "drag to steer" hint.</summary>
    public void Hand(SpriteBatch sb, Vector2 at, float alpha = 1) =>
        sb.Draw(HandTexture, at, null, Color.White * alpha, 0, new Vector2(56, 12), 0.8f, SpriteEffects.None, 0);

    // Picks the sharpest font for a size and the scale that makes capitals about 7*px tall.
    private (SpriteFont Font, float Scale) Pick(float px)
    {
        SpriteFont font = px >= 7 ? Big : Font;
        return (font, 7 * px / (font.MeasureString("H").Y * 0.62f));
    }

    private void Icon(SpriteBatch sb, Texture2D icon, Vector2 c, float size) =>
        sb.Draw(icon, c, null, Color.White, 0, new Vector2(icon.Width, icon.Height) / 2, size / icon.Width, SpriteEffects.None, 0);

    private void NineSlice(SpriteBatch sb, Texture2D t, Rectangle r, Color color)
    {
        const int s = 32;
        int k = Math.Min(s, Math.Min(r.Width, r.Height) / 2);
        int[] sx = [0, s, t.Width - s];
        int[] sw = [s, t.Width - (2 * s), s];
        int[] dx = [r.X, r.X + k, r.Right - k];
        int[] dw = [k, r.Width - (2 * k), k];
        int[] dy = [r.Y, r.Y + k, r.Bottom - k];
        int[] dh = [k, r.Height - (2 * k), k];
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                sb.Draw(t, new Rectangle(dx[i], dy[j], dw[i], dh[j]), new Rectangle(sx[i], sx[j], sw[i], sw[j]), color);
            }
        }
    }
}
