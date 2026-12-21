<#
.SYNOPSIS
    Paints Drop Monkey's HD sprites into Content/Assets/Sprites.
.DESCRIPTION
    An HD remake of the 2014 pixel art: the same red-brown monkey, bananas, brick floors and
    clouds, drawn as smooth, shaded cartoon art with GDI+. Run it after changing the drawing
    code below, then run the game with --export-artwork to refresh icons and screenshots.
#>
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$references = @('System.Drawing.Common', 'System.Drawing.Primitives')
$references += Get-ChildItem -LiteralPath $PSHOME -Filter 'System.Private.Windows.*.dll' | Select-Object -ExpandProperty FullName
Add-Type -ReferencedAssemblies $references -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class DropMonkeyArtwork
{
    static readonly Color Outline = Color.FromArgb(74, 24, 16);
    static readonly Color Fur = Color.FromArgb(168, 62, 42);
    static readonly Color FurLight = Color.FromArgb(214, 106, 70);
    static readonly Color FurDark = Color.FromArgb(118, 38, 26);
    static readonly Color Skin = Color.FromArgb(255, 218, 176);
    static readonly Color SkinShade = Color.FromArgb(236, 174, 134);
    static readonly Color Navy = Color.FromArgb(10, 46, 120);
    const float Line = 6;

    static Bitmap Canvas(int w, int h) { return new Bitmap(w, h, PixelFormat.Format32bppArgb); }

    static Graphics Painter(Bitmap b)
    {
        var g = Graphics.FromImage(b);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        return g;
    }

    static GraphicsPath Ellipse(float cx, float cy, float rx, float ry)
    {
        var p = new GraphicsPath();
        p.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
        return p;
    }

    static GraphicsPath Rounded(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath();
        float d = r * 2;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // Fills a shape with a top-lit vertical gradient and draws a bold cartoon outline.
    static void Blob(Graphics g, GraphicsPath path, Color light, Color dark, float outline = Line)
    {
        RectangleF b = path.GetBounds();
        using (var pen = new Pen(Outline, outline) { LineJoin = LineJoin.Round })
            g.DrawPath(pen, path);
        using (var brush = new LinearGradientBrush(new RectangleF(b.X, b.Y - 1, b.Width + 1, b.Height + 2), light, dark, 90f))
            g.FillPath(brush, path);
    }

    static void Fill(Graphics g, GraphicsPath path, Color color)
    {
        using (var brush = new SolidBrush(color)) g.FillPath(brush, path);
    }

    // A limb: a thick rounded stroke with an outline underneath.
    static void Limb(Graphics g, PointF a, PointF b, float width, Color color)
    {
        using (var edge = new Pen(Outline, width + Line * 2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(edge, a, b);
        using (var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(pen, a, b);
    }

    static PointF Polar(PointF from, float degrees, float length)
    {
        double r = degrees * Math.PI / 180;
        return new PointF(from.X + (float)(Math.Sin(r) * length), from.Y + (float)(Math.Cos(r) * length));
    }

    // One monkey frame on a 240x240 canvas, diving head first like the 2014 sprite.
    // pose: 0-3 arm flap cycle, 4 lean left, 5 lean right, 6 dizzy, 7 blink.
    static void Monkey(Graphics g, int pose)
    {
        var state = g.Save();
        g.TranslateTransform(120, 120);
        if (pose == 4) g.RotateTransform(14);
        if (pose == 5) g.RotateTransform(-14);
        g.TranslateTransform(-120, -120);

        float[] flap = { 62, 88, 112, 88 };
        float arm = pose < 4 ? flap[pose] : pose == 6 ? 130 : 80;
        float leftArm = pose == 4 ? arm + 25 : pose == 5 ? arm - 20 : arm;
        float rightArm = pose == 5 ? arm + 25 : pose == 4 ? arm - 20 : arm;
        float kick = pose % 2 == 0 ? 0 : 5;

        // Tail curling up behind.
        using (var tail = new GraphicsPath())
        {
            tail.AddBezier(140, 72, 176, 64, 150, 18, 186, 14);
            using (var edge = new Pen(Outline, 12 + Line * 2) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawPath(edge, tail);
            using (var pen = new Pen(FurDark, 12) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawPath(pen, tail);
        }

        // Legs kicking up, with feet.
        Limb(g, new PointF(104, 66), new PointF(86 - kick, 30), 17, Fur);
        Limb(g, new PointF(136, 66), new PointF(154 + kick, 30 + kick), 17, Fur);
        using (var f = Ellipse(84 - kick, 24, 15, 10)) Blob(g, f, Skin, SkinShade);
        using (var f = Ellipse(156 + kick, 24 + kick, 15, 10)) Blob(g, f, Skin, SkinShade);

        // Body and belly.
        using (var body = Ellipse(120, 88, 38, 42)) Blob(g, body, FurLight, Fur);
        using (var belly = Ellipse(120, 92, 22, 28)) Fill(g, belly, Skin);

        // Arms reaching out, flapping.
        PointF ls = new PointF(92, 112), rs = new PointF(148, 112);
        PointF lh = Polar(ls, -leftArm, 58), rh = Polar(rs, rightArm, 58);
        Limb(g, ls, lh, 15, Fur);
        Limb(g, rs, rh, 15, Fur);
        using (var h = Ellipse(lh.X, lh.Y, 12, 12)) Blob(g, h, Skin, SkinShade);
        using (var h = Ellipse(rh.X, rh.Y, 12, 12)) Blob(g, h, Skin, SkinShade);

        // Ears, head and face.
        foreach (float x in new[] { 66f, 174f })
        {
            using (var ear = Ellipse(x, 150, 21, 21)) Blob(g, ear, FurLight, Fur);
            using (var inner = Ellipse(x, 151, 12, 12)) Fill(g, inner, SkinShade);
        }

        using (var head = Ellipse(120, 156, 54, 50)) Blob(g, head, FurLight, Fur);
        using (var face = new GraphicsPath(FillMode.Winding))
        {
            face.AddEllipse(84, 148, 72, 58);
            face.AddEllipse(82, 120, 42, 44);
            face.AddEllipse(116, 120, 42, 44);
            using (var region = new Region(face))
            using (var brush = new LinearGradientBrush(new RectangleF(80, 118, 80, 90), Skin, SkinShade, 90f))
                g.FillRegion(brush, region);
        }

        using (var blush = Ellipse(92, 178, 11, 7)) Fill(g, blush, Color.FromArgb(120, 255, 110, 120));
        using (var blush = Ellipse(148, 178, 11, 7)) Fill(g, blush, Color.FromArgb(120, 255, 110, 120));

        foreach (float x in new[] { 104f, 136f })
        {
            if (pose == 7)
            {
                using (var pen = new Pen(Outline, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, x - 12, 136, 24, 14, 20, 140);
            }
            else if (pose == 6)
            {
                using (var pen = new Pen(Outline, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(pen, x - 9, 134, x + 9, 152);
                    g.DrawLine(pen, x + 9, 134, x - 9, 152);
                }
            }
            else
            {
                float look = pose == 4 ? -4 : pose == 5 ? 4 : 0;
                using (var eye = Ellipse(x, 143, 14, 16)) { Blob(g, eye, Color.White, Color.FromArgb(226, 232, 240), 4); }
                using (var pupil = Ellipse(x + look, 148, 8, 9)) Fill(g, pupil, Color.FromArgb(30, 20, 30));
                using (var shine = Ellipse(x + look + 3, 144, 3, 3)) Fill(g, shine, Color.White);
            }
        }

        // Mouth: an excited "o" while falling, a wobbly line when dizzy.
        if (pose == 6)
        {
            using (var pen = new Pen(Outline, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawBezier(pen, 108, 184, 114, 178, 126, 190, 132, 184);
        }
        else
        {
            using (var mouth = Ellipse(120, 184, 8, 9 + (pose % 2))) Fill(g, mouth, Color.FromArgb(110, 30, 30));
            using (var tongue = Ellipse(120, 189, 5, 3)) Fill(g, tongue, Color.FromArgb(240, 110, 110));
        }

        g.Restore(state);
    }

    static void Banana(Graphics g, bool golden)
    {
        Color light = golden ? Color.FromArgb(255, 226, 90) : Color.FromArgb(255, 238, 100);
        Color dark = golden ? Color.FromArgb(232, 132, 10) : Color.FromArgb(246, 184, 24);
        using (var p = new GraphicsPath())
        {
            p.AddBezier(18, 40, 30, 108, 100, 118, 112, 54);
            p.AddBezier(112, 54, 96, 92, 44, 92, 30, 34);
            p.CloseFigure();
            Blob(g, p, light, dark, 5);
        }

        using (var shine = new Pen(Color.FromArgb(170, 255, 255, 220), 5) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawBezier(shine, 34, 56, 42, 84, 70, 94, 92, 86);
        using (var tip = Ellipse(23, 34, 7, 8)) Blob(g, tip, Color.FromArgb(120, 80, 30), Color.FromArgb(80, 50, 20), 3);
        using (var tip = Ellipse(112, 54, 5, 5)) Blob(g, tip, Color.FromArgb(120, 80, 30), Color.FromArgb(80, 50, 20), 3);
    }

    // A 160x96 tile of the 2014 brown bricks, with bevels and speckles.
    static void Floor(Graphics g, int w, bool edge)
    {
        var mortar = Color.FromArgb(92, 46, 24);
        using (var path = edge ? Rounded(-40, 4, w + 36, 88, 18) : Rounded(-20, 4, w + 40, 88, 4))
        using (var brush = new SolidBrush(mortar))
            g.FillPath(brush, path);

        GraphicsPath clip = edge ? Rounded(-40, 4, w + 36, 88, 18) : null;
        if (clip != null) g.SetClip(clip, CombineMode.Replace);
        var random = new Random(edge ? 5 : 3);
        for (int row = 0; row < 2; row++)
        {
            for (int col = -1; col < 3; col++)
            {
                float x = col * 80 + (row == 1 ? 40 : 0) + 4;
                float y = 10 + row * 40;
                if (x > w) continue;
                using (var brick = Rounded(x, y, 72, 34, 8))
                {
                    int tone = random.Next(-14, 14);
                    Blob(g, brick, Color.FromArgb(222 + tone / 2, 140 + tone, 72 + tone), Color.FromArgb(170 + tone, 90 + tone, 44), 3);
                    using (var hi = new Pen(Color.FromArgb(120, 255, 220, 170), 3)) g.DrawLine(hi, x + 8, y + 5, x + 64, y + 5);
                    for (int s = 0; s < 4; s++)
                        using (var dot = Ellipse(x + 10 + random.Next(52), y + 12 + random.Next(16), 2, 2)) Fill(g, dot, Color.FromArgb(70, 80, 30, 10));
                }
            }
        }

        g.ResetClip();
        using (var top = new Pen(Color.FromArgb(150, 255, 230, 190), 4)) g.DrawLine(top, 0, 6, edge ? w - 22 : w, 6);
        if (edge)
        {
            using (var cap = Rounded(-40, 4, w + 36, 88, 18))
            using (var pen = new Pen(Outline, 4))
            {
                g.SetClip(new RectangleF(w - 30, 0, 30, 96));
                g.DrawPath(pen, cap);
                g.ResetClip();
            }
        }
    }

    static void Cloud(Graphics g, float[][] puffs, int w, int h)
    {
        using (var path = new GraphicsPath(FillMode.Winding))
        {
            foreach (float[] p in puffs) path.AddEllipse(p[0] - p[2], p[1] - p[2], p[2] * 2, p[2] * 2);
            path.AddRectangle(new RectangleF(puffs[0][0], h * 0.55f, puffs[puffs.Length - 1][0] - puffs[0][0], h * 0.3f));
            using (var region = new Region(path))
            {
                using (var shadow = new LinearGradientBrush(new RectangleF(0, 0, w, h), Color.White, Color.FromArgb(196, 218, 246), 90f))
                    g.FillRegion(shadow, region);
                g.SetClip(region, CombineMode.Replace);
                using (var glow = new SolidBrush(Color.FromArgb(150, 255, 255, 255)))
                    foreach (float[] p in puffs) g.FillEllipse(glow, p[0] - p[2] * 0.7f - 4, p[1] - p[2] * 0.75f - 6, p[2] * 1.2f, p[2] * 1.1f);
                g.ResetClip();
            }
        }
    }

    // A 96x96 nine-slice frame: navy outline, white-to-blue fill and a glossy top.
    static void NineSlice(Graphics g, bool panel)
    {
        using (var border = Rounded(3, 3, 90, 90, 30)) Fill(g, border, Navy);
        using (var inner = Rounded(9, 9, 78, 78, 24))
        using (var brush = new LinearGradientBrush(new RectangleF(9, 8, 78, 80), Color.White, panel ? Color.FromArgb(214, 228, 248) : Color.FromArgb(200, 218, 244), 90f))
            g.FillPath(brush, inner);
        if (!panel)
            using (var gloss = Rounded(15, 13, 66, 28, 14)) Fill(g, gloss, Color.FromArgb(150, 255, 255, 255));
    }

    static void Icon(Graphics g, string name)
    {
        using (var brush = new SolidBrush(Navy))
        {
            if (name == "play")
            {
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new[] { new PointF(30, 16), new PointF(30, 112), new PointF(108, 64) });
                    using (var pen = new Pen(Navy, 16) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
                    g.FillPath(brush, p);
                }
            }
            else if (name == "trophy")
            {
                using (var cup = new GraphicsPath())
                {
                    cup.AddArc(28, -6, 72, 84, 0, 180);
                    cup.CloseFigure();
                    g.FillPath(brush, cup);
                }

                using (var pen = new Pen(Navy, 9)) { g.DrawArc(pen, 8, 14, 32, 34, 90, 180); g.DrawArc(pen, 88, 14, 32, 34, 270, 180); }
                g.FillRectangle(brush, 56, 76, 16, 22);
                using (var foot = Rounded(34, 96, 60, 20, 6)) g.FillPath(brush, foot);
                using (var star = new SolidBrush(Color.FromArgb(255, 214, 40)))
                    g.FillPolygon(star, Star(64, 34, 16, 7));
            }
            else
            {
                g.FillRectangle(brush, 14, 46, 24, 36);
                g.FillPolygon(brush, new[] { new PointF(34, 46), new PointF(66, 18), new PointF(66, 110), new PointF(34, 82) });
                using (var pen = new Pen(name == "mute" ? Color.FromArgb(230, 40, 40) : Navy, 9) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (name == "mute") { g.DrawLine(pen, 80, 44, 112, 84); g.DrawLine(pen, 112, 44, 80, 84); }
                    else { g.DrawArc(pen, 58, 38, 30, 52, -60, 120); g.DrawArc(pen, 60, 22, 52, 84, -60, 120); }
                }
            }
        }
    }

    static PointF[] Star(float cx, float cy, float outer, float inner)
    {
        var points = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            double a = Math.PI * i / 5 - Math.PI / 2;
            float r = i % 2 == 0 ? outer : inner;
            points[i] = new PointF(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r));
        }
        return points;
    }

    static void Sparkle(Graphics g)
    {
        using (var glow = Ellipse(32, 32, 30, 30))
        using (var brush = new PathGradientBrush(glow) { CenterColor = Color.FromArgb(150, 255, 255, 255), SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) } })
            g.FillPath(brush, glow);
        using (var white = new SolidBrush(Color.White))
            g.FillPolygon(white, new[] { new PointF(32, 2), new PointF(37, 27), new PointF(62, 32), new PointF(37, 37), new PointF(32, 62), new PointF(27, 37), new PointF(2, 32), new PointF(27, 27) });
    }

    static void Hand(Graphics g)
    {
        using (var palm = Rounded(34, 70, 76, 84, 26)) Blob(g, palm, Color.White, Color.FromArgb(214, 224, 238), 6);
        using (var finger = Rounded(40, 8, 28, 90, 14)) Blob(g, finger, Color.White, Color.FromArgb(222, 230, 242), 6);
        using (var cover = Rounded(41, 70, 26, 24, 8)) Fill(g, cover, Color.White);
        using (var pen = new Pen(Color.FromArgb(150, 160, 180), 4)) { g.DrawLine(pen, 74, 82, 74, 104); g.DrawLine(pen, 92, 82, 92, 104); }
    }

    static void Save(string dir, string name, int w, int h, Action<Graphics> draw)
    {
        using (var bitmap = Canvas(w, h))
        {
            using (var g = Painter(bitmap)) draw(g);
            bitmap.Save(Path.Combine(dir, name + ".png"), ImageFormat.Png);
        }
    }

    public static void Render(string dir)
    {
        Directory.CreateDirectory(dir);
        Save(dir, "monkey", 240 * 8, 240, g =>
        {
            for (int pose = 0; pose < 8; pose++)
            {
                g.SetClip(new Rectangle(pose * 240, 0, 240, 240));
                g.TranslateTransform(pose * 240, 0);
                Monkey(g, pose);
                g.ResetTransform();
            }
            g.ResetClip();
        });
        Save(dir, "banana", 130, 130, g => Banana(g, false));
        Save(dir, "bananaGold", 130, 130, g => Banana(g, true));
        Save(dir, "floor", 160, 96, g => Floor(g, 160, false));
        Save(dir, "floorEdge", 96, 96, g => Floor(g, 96, true));
        Save(dir, "cloudLarge", 380, 170, g => Cloud(g, new[] { new[] { 70f, 112, 48 }, new[] { 140f, 78, 62 }, new[] { 222f, 64, 70 }, new[] { 300f, 104, 52 } }, 380, 170));
        Save(dir, "cloudSmall", 240, 120, g => Cloud(g, new[] { new[] { 56f, 78, 36 }, new[] { 116f, 52, 46 }, new[] { 180f, 78, 36 } }, 240, 120));
        Save(dir, "button", 96, 96, g => NineSlice(g, false));
        Save(dir, "panel", 96, 96, g => NineSlice(g, true));
        Save(dir, "iconPlay", 128, 128, g => Icon(g, "play"));
        Save(dir, "iconTrophy", 128, 128, g => Icon(g, "trophy"));
        Save(dir, "iconSound", 128, 128, g => Icon(g, "sound"));
        Save(dir, "iconMute", 128, 128, g => Icon(g, "mute"));
        Save(dir, "sparkle", 64, 64, Sparkle);
        Save(dir, "hand", 144, 160, Hand);
    }
}
'@

$target = Join-Path $PSScriptRoot '..\Content\Assets\Sprites'
Get-ChildItem $target -Filter *.png -ErrorAction SilentlyContinue | Remove-Item
[DropMonkeyArtwork]::Render((Resolve-Path $target).Path)
Write-Host "Sprites written to $target"
