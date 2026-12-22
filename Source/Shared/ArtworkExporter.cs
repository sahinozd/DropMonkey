using DropMonkey.Graphics;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DropMonkey;

/// <summary>
/// Renders the app icons, Android splash art and README screenshots from the in-game art,
/// so branding always matches the game. Run the desktop build with --export-artwork &lt;repo&gt;.
/// </summary>
internal static class ArtworkExporter
{
    /// <summary>Writes every generated image under the repository root.</summary>
    public static void Export(Game1 game, GraphicsDevice device, SpriteBatch sb, string root)
    {
        Art art = game.Art;
        Directory.CreateDirectory(Path.Combine(root, "Artwork"));
        Directory.CreateDirectory(Path.Combine(root, "docs", "images"));

        void Icon(SpriteBatch s)
        {
            art.VerticalGradient(s, new Rectangle(0, 0, 512, 512), Art.Sky, new Color(110, 180, 250));
            art.Halo(s, new Vector2(256, 240), 300, Color.White * 0.5f);
            s.Draw(art.CloudLarge, new Vector2(-40, 330), null, Color.White, 0, Vector2.Zero, 0.9f, SpriteEffects.None, 0);
            s.Draw(art.CloudSmall, new Vector2(330, 20), null, Color.White * 0.9f, 0, Vector2.Zero, 0.8f, SpriteEffects.None, 0);
            art.BananaSprite(s, new Vector2(410, 410), 0.2f, true, 1.4f);
            art.MonkeySprite(s, new Vector2(250, 245), 0, 0.2f, 3.4f, -0.15f);
        }

        Save(device, sb, 512, 512, Icon, Path.Combine(root, "Artwork", "AppIconMaster.png"));
        Save(device, sb, 256, 512, Icon, Path.Combine(root, "Resources", "Icon.png"));
        foreach ((string folder, int size) in new[] { ("mdpi", 48), ("hdpi", 72), ("xhdpi", 96), ("xxhdpi", 144), ("xxxhdpi", 192) })
        {
            string dir = Path.Combine(root, "Resources", "Android", $"drawable-{folder}");
            Save(device, sb, size, 512, Icon, Path.Combine(dir, "icon.png"));
            Save(device, sb, size * 6, 512, s => art.MonkeySprite(s, new Vector2(256, 256), 0, 0.2f, 2.4f), Path.Combine(dir, "splash.png"));
            Save(device, sb, size * 25 / 6, 400, s => art.Text(s, "DROP MONKEY", new Vector2(200, 50), 4.5f, Art.Yellow), Path.Combine(dir, "splash_wordmark.png"), size * 25 / 24);
        }

        var ico = new List<byte[]>();
        foreach (int size in new[] { 16, 32, 48, 256 })
        {
            using var stream = new MemoryStream();
            using RenderTarget2D t = Render(device, sb, size, size, 512, Icon);
            t.SaveAsPng(stream, size, size);
            ico.Add(stream.ToArray());
            if (size == 256)
            {
                WriteBmp(t, Path.Combine(root, "Resources", "Icon.bmp"));
            }
        }

        WriteIco(ico, [16, 32, 48, 256], Path.Combine(root, "Resources", "Icon.ico"));

        (string Name, Screen Screen, int Frames)[] shots = [("menu", Screen.Menu, 0), ("play", Screen.Playing, 900), ("gameover", Screen.GameOver, 1500), ("about", Screen.About, 0)];
        foreach ((string name, Screen screen, int frames) in shots)
        {
            game.PrepareDemo(screen, frames);
            game.DrawScene();
            using var file = File.Create(Path.Combine(root, "docs", "images", $"{name}.png"));
            using RenderTarget2D small = Render(device, sb, 384, 640, 768, s => s.Draw(game.SceneTarget, Vector2.Zero, Color.White));
            small.SaveAsPng(file, 384, 640);

            // Microsoft Store screenshots: it needs at least 1366 pixels on the long side.
            Directory.CreateDirectory(Path.Combine(root, "Artwork", "Store"));
            using var storeFile = File.Create(Path.Combine(root, "Artwork", "Store", $"{name}.png"));
            using RenderTarget2D large = Render(device, sb, 1080, 1800, 768, s => s.Draw(game.SceneTarget, Vector2.Zero, Color.White));
            large.SaveAsPng(storeFile, 1080, 1800);
        }

        // Google Play wants 9:16 phone screenshots: the same screens on a taller phone (768x1366).
        string play = Path.Combine(root, "Artwork", "Store", "GooglePlay");
        Directory.CreateDirectory(play);
        game.ExportHeight = 1366;
        game.ApplyViewport();
        foreach ((string name, Screen screen, int frames) in shots)
        {
            game.PrepareDemo(screen, frames);
            game.DrawScene();
            using var file = File.Create(Path.Combine(play, $"{name}.png"));
            using RenderTarget2D tall = Render(device, sb, 1080, 1920, 768, s => s.Draw(game.SceneTarget, Vector2.Zero, Color.White));
            tall.SaveAsPng(file, 1080, 1920);
        }

        game.ExportHeight = 1280;
        game.ApplyViewport();

        // The Google Play feature graphic, 1024x500: the logo beside the monkey and bananas.
        Save(device, sb, 1024, 1024, s =>
        {
            art.VerticalGradient(s, new Rectangle(0, 0, 1024, 500), Art.Sky, new Color(110, 180, 250));
            art.Halo(s, new Vector2(780, 250), 340, Color.White * 0.45f);
            s.Draw(art.CloudLarge, new Vector2(-80, 330), null, Color.White, 0, Vector2.Zero, 0.9f, SpriteEffects.None, 0);
            s.Draw(art.CloudSmall, new Vector2(820, 20), null, Color.White * 0.9f, 0, Vector2.Zero, 0.7f, SpriteEffects.None, 0);
            float logo = 360f / art.Logo.Height;
            s.Draw(art.Logo, new Vector2(335, 250), null, Color.White, -0.04f, new Vector2(art.Logo.Width, art.Logo.Height) / 2, logo, SpriteEffects.None, 0);
            art.BananaSprite(s, new Vector2(620, 110), 0.2f, false, 1.1f);
            art.BananaSprite(s, new Vector2(950, 380), 0.6f, true, 1.3f);
            art.BananaSprite(s, new Vector2(640, 410), 1.1f, false, 0.9f);
            art.MonkeySprite(s, new Vector2(790, 250), 0, 0.2f, 2.4f, -0.15f);
        }, Path.Combine(play, "feature-graphic.png"), 500);

        device.SetRenderTarget(null);
    }

    private static void Save(GraphicsDevice device, SpriteBatch sb, int size, int space, Action<SpriteBatch> draw, string path, int? height = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        int h = height ?? size;
        using RenderTarget2D t = Render(device, sb, size, h, space, draw);
        using FileStream file = File.Create(path);
        t.SaveAsPng(file, size, h);
    }

    private static RenderTarget2D Render(GraphicsDevice device, SpriteBatch sb, int w, int h, int space, Action<SpriteBatch> draw)
    {
        // Draw at 4x and let the GPU filter down once, for smooth edges at small sizes.
        var big = new RenderTarget2D(device, w * 4, h * 4);
        device.SetRenderTarget(big);
        device.Clear(Color.Transparent);
        sb.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: Matrix.CreateScale(w * 4f / space));
        draw(sb);
        sb.End();
        var target = new RenderTarget2D(device, w, h);
        device.SetRenderTarget(target);
        device.Clear(Color.Transparent);
        sb.Begin(blendState: BlendState.Opaque, samplerState: SamplerState.LinearClamp);
        sb.Draw(big, new Rectangle(0, 0, w, h), Color.White);

        sb.End();
        big.Dispose();
        return target;
    }

    private static void WriteIco(List<byte[]> images, int[] sizes, string path)
    {
        using var w = new BinaryWriter(File.Create(path));
        w.Write((short)0);
        w.Write((short)1);
        w.Write((short)images.Count);
        int offset = 6 + (16 * images.Count);
        for (int i = 0; i < images.Count; i++)
        {
            w.Write((byte)(sizes[i] % 256));
            w.Write((byte)(sizes[i] % 256));
            w.Write((byte)0);
            w.Write((byte)0);
            w.Write((short)1);
            w.Write((short)32);
            w.Write(images[i].Length);
            w.Write(offset);
            offset += images[i].Length;
        }

        images.ForEach(w.Write);
    }

    private static void WriteBmp(Texture2D t, string path)
    {
        var data = new Color[t.Width * t.Height];
        t.GetData(data);
        int row = t.Width * 3, pad = (4 - (row % 4)) % 4, size = (row + pad) * t.Height;
        using var w = new BinaryWriter(File.Create(path));
        w.Write((byte)'B');
        w.Write((byte)'M');
        w.Write(54 + size);
        w.Write(0);
        w.Write(54);
        w.Write(40);
        w.Write(t.Width);
        w.Write(t.Height);
        w.Write((short)1);
        w.Write((short)24);
        w.Write(0);
        w.Write(size);
        w.Write(2835);
        w.Write(2835);
        w.Write(0);
        w.Write(0);
        for (int y = t.Height - 1; y >= 0; y--)
        {
            for (int x = 0; x < t.Width; x++)
            {
                Color c = data[(y * t.Width) + x];
                w.Write(c.B);
                w.Write(c.G);
                w.Write(c.R);
            }

            w.Write(new byte[pad]);
        }
    }
}
