using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DropMonkey.Graphics;

/// <summary>
/// A chunky 5x7 pixel font drawn from rectangles, in the spirit of the 2014 game's 8-bit lettering.
/// Built into the code, so no font files or font licenses are needed.
/// </summary>
public static class PixelFont
{
    private const int GlyphWidth = 5;
    private const int GlyphHeight = 7;

    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['A'] = [".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
        ['B'] = ["####.", "#...#", "#...#", "####.", "#...#", "#...#", "####."],
        ['C'] = [".####", "#....", "#....", "#....", "#....", "#....", ".####"],
        ['D'] = ["####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####."],
        ['E'] = ["#####", "#....", "#....", "####.", "#....", "#....", "#####"],
        ['F'] = ["#####", "#....", "#....", "####.", "#....", "#....", "#...."],
        ['G'] = [".####", "#....", "#....", "#.###", "#...#", "#...#", ".####"],
        ['H'] = ["#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
        ['I'] = ["#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####"],
        ['J'] = ["..###", "...#.", "...#.", "...#.", "#..#.", "#..#.", ".##.."],
        ['K'] = ["#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#"],
        ['L'] = ["#....", "#....", "#....", "#....", "#....", "#....", "#####"],
        ['M'] = ["#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#"],
        ['N'] = ["#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#"],
        ['O'] = [".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###."],
        ['P'] = ["####.", "#...#", "#...#", "####.", "#....", "#....", "#...."],
        ['Q'] = [".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#"],
        ['R'] = ["####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#"],
        ['S'] = [".####", "#....", "#....", ".###.", "....#", "....#", "####."],
        ['T'] = ["#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.."],
        ['U'] = ["#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###."],
        ['V'] = ["#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.."],
        ['W'] = ["#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#"],
        ['X'] = ["#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#"],
        ['Y'] = ["#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.."],
        ['Z'] = ["#####", "....#", "...#.", "..#..", ".#...", "#....", "#####"],
        ['0'] = [".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###."],
        ['1'] = ["..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###."],
        ['2'] = [".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####"],
        ['3'] = ["####.", "....#", "....#", ".###.", "....#", "....#", "####."],
        ['4'] = ["...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#."],
        ['5'] = ["#####", "#....", "####.", "....#", "....#", "#...#", ".###."],
        ['6'] = [".###.", "#....", "#....", "####.", "#...#", "#...#", ".###."],
        ['7'] = ["#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..."],
        ['8'] = [".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###."],
        ['9'] = [".###.", "#...#", "#...#", ".####", "....#", "....#", ".###."],
        ['.'] = [".....", ".....", ".....", ".....", ".....", ".##..", ".##.."],
        [','] = [".....", ".....", ".....", ".....", ".##..", "..#..", ".#..."],
        ['!'] = ["..#..", "..#..", "..#..", "..#..", "..#..", ".....", "..#.."],
        ['?'] = [".###.", "#...#", "....#", "...#.", "..#..", ".....", "..#.."],
        ['-'] = [".....", ".....", ".....", ".###.", ".....", ".....", "....."],
        ['+'] = [".....", "..#..", "..#..", "#####", "..#..", "..#..", "....."],
        [':'] = [".....", ".##..", ".##..", ".....", ".##..", ".##..", "....."],
        ['/'] = ["....#", "....#", "...#.", "..#..", ".#...", "#....", "#...."],
        ['#'] = [".#.#.", ".#.#.", "#####", ".#.#.", "#####", ".#.#.", ".#.#."],
        ['('] = ["...#.", "..#..", ".#...", ".#...", ".#...", "..#..", "...#."],
        [')'] = [".#...", "..#..", "...#.", "...#.", "...#.", "..#..", ".#..."],
        ['_'] = [".....", ".....", ".....", ".....", ".....", ".....", "#####"],
        ['\''] = ["..#..", "..#..", ".#...", ".....", ".....", ".....", "....."],
        ['|'] = ["..#..", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.."],
        ['@'] = [".###.", "#...#", "#.###", "#.#.#", "#.###", "#....", ".####"],
        ['&'] = [".##..", "#..#.", "#.#..", ".#...", "#.#.#", "#..#.", ".##.#"],
    };

    /// <summary>Measures text drawn at the given pixel size.</summary>
    /// <param name="text">Text, possibly with line breaks.</param>
    /// <param name="px">Size of one font pixel in screen pixels.</param>
    /// <returns>Width and height in screen pixels.</returns>
    public static Vector2 Measure(string text, float px)
    {
        string[] lines = text.Split('\n');
        int widest = lines.Max(l => l.Length);
        return new Vector2((widest * (GlyphWidth + 1) - 1) * px, (lines.Length * (GlyphHeight + 3) - 3) * px);
    }

    /// <summary>Draws text centered on a point, with an optional hard drop shadow like the original title art.</summary>
    /// <param name="sb">Sprite batch to draw into.</param>
    /// <param name="pixel">A 1x1 white texture.</param>
    /// <param name="text">Text to draw; lowercase letters are shown as capitals.</param>
    /// <param name="center">Center of the text block.</param>
    /// <param name="px">Size of one font pixel in screen pixels.</param>
    /// <param name="color">Text color.</param>
    /// <param name="shadow">Shadow color, or null for none.</param>
    public static void Draw(SpriteBatch sb, Texture2D pixel, string text, Vector2 center, float px, Color color, Color? shadow = null)
    {
        bool bold = px >= 9;
        Vector2 size = Measure(text, px);
        string[] lines = text.ToUpperInvariant().Split('\n');
        for (int l = 0; l < lines.Length; l++)
        {
            float lineWidth = (lines[l].Length * (GlyphWidth + 1) - 1) * px;
            var origin = new Vector2(center.X - (lineWidth / 2), center.Y - (size.Y / 2) + (l * (GlyphHeight + 3) * px));
            if (shadow is Color s)
            {
                DrawLine(sb, pixel, lines[l], origin + new Vector2(px * 0.8f, px * 0.8f), px, s, bold);
            }

            DrawLine(sb, pixel, lines[l], origin, px, color, bold);
        }
    }

    private static void DrawLine(SpriteBatch sb, Texture2D pixel, string line, Vector2 origin, float px, Color color, bool bold)
    {
        for (int i = 0; i < line.Length; i++)
        {
            if (!Glyphs.TryGetValue(line[i], out string[]? rows))
            {
                continue;
            }

            float x0 = origin.X + (i * (GlyphWidth + 1) * px);
            for (int y = 0; y < GlyphHeight; y++)
            {
                // Merge horizontal runs into one rectangle to keep the draw count low.
                for (int x = 0; x < GlyphWidth; x++)
                {
                    if (rows[y][x] != '#')
                    {
                        continue;
                    }

                    int run = 1;
                    while (x + run < GlyphWidth && rows[y][x + run] == '#')
                    {
                        run++;
                    }

                    sb.Draw(pixel, new Vector2(x0 + (x * px), origin.Y + (y * px)), null, color, 0, Vector2.Zero, new Vector2((run + (bold ? 0.45f : 0)) * px, px * (bold ? 1.45f : 1)), SpriteEffects.None, 0);
                    x += run - 1;
                }
            }
        }
    }
}
