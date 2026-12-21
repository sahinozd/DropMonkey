<#
.SYNOPSIS
    Paints Drop Monkey's HD sprites into Content/Assets/Sprites.
.DESCRIPTION
    An HD remake of the 2014 pixel art (with the monkey's silver helmet): the same red-brown monkey, bananas, brick floors and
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
    static readonly Color Outline = Color.FromArgb(58, 22, 14);
    static readonly Color Fur = Color.FromArgb(170, 70, 40);
    static readonly Color FurLight = Color.FromArgb(222, 120, 72);
    static readonly Color FurDark = Color.FromArgb(120, 44, 26);
    static readonly Color Skin = Color.FromArgb(255, 226, 190);
    static readonly Color SkinShade = Color.FromArgb(240, 178, 136);
    static readonly Color Navy = Color.FromArgb(10, 46, 120);
    const float Line = 4.5f;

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

    static GraphicsPath Moved(GraphicsPath path, float dx, float dy)
    {
        var copy = (GraphicsPath)path.Clone();
        using (var m = new Matrix()) { m.Translate(dx, dy); copy.Transform(m); }
        return copy;
    }

    // Fills the part of a shape that a shifted copy of it does not cover: a crescent of
    // shadow (shift up-left) or light (shift down-right) that follows the shape's outline.
    static void Crescent(Graphics g, GraphicsPath path, float dx, float dy, Color color)
    {
        GraphicsState state = g.Save();
        RectangleF b = path.GetBounds();
        g.SetClip(path, CombineMode.Intersect);
        using (var shifted = Moved(path, dx, dy)) g.SetClip(shifted, CombineMode.Exclude);
        using (var brush = new SolidBrush(color)) g.FillRectangle(brush, b.X - 2, b.Y - 2, b.Width + 4, b.Height + 4);
        g.Restore(state);
    }

    // The house style: an outline outside the shape, a top-lit gradient, a soft shadow on the
    // lower right and a light rim on the upper left.
    static void Blob(Graphics g, GraphicsPath path, Color light, Color dark, float outline = Line)
    {
        RectangleF b = path.GetBounds();
        if (outline > 0)
            using (var pen = new Pen(Outline, outline * 2) { LineJoin = LineJoin.Round })
                g.DrawPath(pen, path);
        using (var brush = new LinearGradientBrush(new RectangleF(b.X, b.Y - 1, b.Width + 1, b.Height + 2), light, dark, 90f))
            g.FillPath(brush, path);
        Crescent(g, path, -b.Width * 0.07f - 1, -b.Height * 0.09f - 1, Color.FromArgb(60, 70, 20, 40));
        Crescent(g, path, b.Width * 0.06f + 1, b.Height * 0.08f + 1, Color.FromArgb(90, 255, 255, 255));
    }

    static void Fill(Graphics g, GraphicsPath path, Color color)
    {
        using (var brush = new SolidBrush(color)) g.FillPath(brush, path);
    }

    // A limb: a thick rounded stroke with an outline underneath and a highlight along the top.
    static void Limb(Graphics g, PointF a, PointF b, float width, Color color)
    {
        using (var edge = new Pen(Outline, width + Line * 2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(edge, a, b);
        using (var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(pen, a, b);
        using (var shade = new Pen(Color.FromArgb(70, 70, 20, 30), width * 0.35f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(shade, a.X + width * 0.25f, a.Y + width * 0.25f, b.X + width * 0.25f, b.Y + width * 0.25f);
        using (var shine = new Pen(Color.FromArgb(90, 255, 230, 200), width * 0.25f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(shine, a.X - width * 0.22f, a.Y - width * 0.22f, b.X - width * 0.22f, b.Y - width * 0.22f);
    }

    static PointF Polar(PointF from, float degrees, float length)
    {
        double r = degrees * Math.PI / 180;
        return new PointF(from.X + (float)(Math.Sin(r) * length), from.Y + (float)(Math.Cos(r) * length));
    }

    // One monkey frame on a 240x240 canvas, diving head first in his silver 2014 helmet.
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
        float sway = pose < 4 ? (pose - 1.5f) * 3 : 0;

        // Tail curling up behind, ending in a little loop.
        using (var tail = new GraphicsPath())
        {
            tail.AddBezier(140, 74, 182, 66, 146 + sway, 26, 184 + sway, 18);
            tail.AddBezier(184 + sway, 18, 204 + sway, 12, 202 + sway, 36, 188 + sway, 34);
            using (var edge = new Pen(Outline, 11 + Line * 2) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawPath(edge, tail);
            using (var pen = new Pen(Fur, 11) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawPath(pen, tail);
            using (var hi = new Pen(Color.FromArgb(80, 255, 220, 190), 3) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { using (var m = new Matrix()) { m.Translate(-2, -2); tail.Transform(m); } g.DrawPath(hi, tail); }
        }

        // Legs kicking up, with feet.
        Limb(g, new PointF(104, 66), new PointF(86 - kick, 30), 17, Fur);
        Limb(g, new PointF(136, 66), new PointF(154 + kick, 30 + kick), 17, Fur);
        using (var f = Ellipse(84 - kick, 24, 16, 11)) Blob(g, f, Skin, SkinShade);
        using (var f = Ellipse(156 + kick, 24 + kick, 16, 11)) Blob(g, f, Skin, SkinShade);

        // Body and belly.
        using (var body = Ellipse(120, 88, 38, 42)) Blob(g, body, FurLight, Fur);
        using (var belly = Ellipse(120, 94, 23, 28))
        using (var brush = new LinearGradientBrush(new RectangleF(96, 66, 48, 58), Skin, SkinShade, 90f))
            g.FillPath(brush, belly);

        // Arms reaching out, flapping.
        PointF ls = new PointF(92, 112), rs = new PointF(148, 112);
        PointF lh = Polar(ls, -leftArm, 58), rh = Polar(rs, rightArm, 58);
        Limb(g, ls, lh, 15, Fur);
        Limb(g, rs, rh, 15, Fur);
        using (var h = Ellipse(lh.X, lh.Y, 12, 12)) Blob(g, h, Skin, SkinShade);
        using (var h = Ellipse(rh.X, rh.Y, 12, 12)) Blob(g, h, Skin, SkinShade);

        // Ears and head.
        foreach (float x in new[] { 66f, 174f })
        {
            using (var ear = Ellipse(x, 154, 21, 21)) Blob(g, ear, FurLight, Fur);
            using (var inner = Ellipse(x, 155, 12, 12))
            using (var brush = new LinearGradientBrush(new RectangleF(x - 12, 143, 24, 24), SkinShade, Color.FromArgb(214, 140, 110), 90f))
                g.FillPath(brush, inner);
        }

        using (var head = Ellipse(120, 158, 54, 50)) Blob(g, head, FurLight, Fur);

        // Face: heart-shaped mask with a soft gradient and a muzzle.
        using (var face = new GraphicsPath(FillMode.Winding))
        {
            face.AddEllipse(84, 152, 72, 54);
            face.AddEllipse(82, 124, 42, 44);
            face.AddEllipse(116, 124, 42, 44);
            using (var region = new Region(face))
            using (var brush = new LinearGradientBrush(new RectangleF(80, 122, 80, 86), Skin, SkinShade, 90f))
                g.FillRegion(brush, region);
            Crescent(g, face, -4, -5, Color.FromArgb(40, 120, 40, 20));
        }

        using (var muzzle = Ellipse(120, 186, 22, 15))
        using (var brush = new LinearGradientBrush(new RectangleF(98, 171, 44, 30), Color.FromArgb(255, 238, 212), SkinShade, 90f))
            g.FillPath(brush, muzzle);
        using (var nose = new SolidBrush(Color.FromArgb(150, 80, 40, 30)))
        {
            g.FillEllipse(nose, 113, 172, 5, 4);
            g.FillEllipse(nose, 122, 172, 5, 4);
        }

        using (var blush = Ellipse(90, 178, 11, 7)) Fill(g, blush, Color.FromArgb(110, 255, 110, 120));
        using (var blush = Ellipse(150, 178, 11, 7)) Fill(g, blush, Color.FromArgb(110, 255, 110, 120));

        // The silver helmet from 2014: a dome with a red racing stripe and a strap.
        using (var dome = new GraphicsPath())
        {
            dome.AddArc(64, 102, 112, 52, 180, 180);
            dome.CloseFigure();
            Blob(g, dome, Color.FromArgb(246, 248, 252), Color.FromArgb(150, 160, 182));
            GraphicsState s = g.Save();
            g.SetClip(dome, CombineMode.Intersect);
            using (var stripe = new LinearGradientBrush(new RectangleF(110, 100, 20, 30), Color.FromArgb(240, 70, 56), Color.FromArgb(180, 30, 30), 90f))
                g.FillRectangle(stripe, 111, 100, 18, 30);
            using (var shine = Ellipse(94, 112, 14, 5)) Fill(g, shine, Color.FromArgb(200, 255, 255, 255));
            g.Restore(s);
        }

        using (var brim = Rounded(62, 124, 116, 10, 5)) Blob(g, brim, Color.FromArgb(220, 226, 238), Color.FromArgb(130, 140, 164), 3);
        using (var strap = new Pen(Color.FromArgb(110, 70, 40), 4)) { g.DrawLine(strap, 66, 132, 78, 170); g.DrawLine(strap, 174, 132, 162, 170); }

        foreach (float x in new[] { 104f, 136f })
        {
            if (pose == 7)
            {
                using (var pen = new Pen(Outline, 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, x - 12, 142, 24, 14, 20, 140);
            }
            else if (pose == 6)
            {
                using (var pen = new Pen(Outline, 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawArc(pen, x - 10, 138, 20, 20, 0, 300);
                    g.DrawArc(pen, x - 5, 143, 10, 10, 60, 270);
                }
            }
            else
            {
                float look = pose == 4 ? -4 : pose == 5 ? 4 : 0;
                using (var eye = Ellipse(x, 150, 13, 15)) Blob(g, eye, Color.White, Color.FromArgb(222, 230, 242), 3);
                using (var iris = Ellipse(x + look, 154, 8.5f, 9.5f))
                using (var brush = new LinearGradientBrush(new RectangleF(x + look - 9, 144, 18, 20), Color.FromArgb(120, 72, 36), Color.FromArgb(50, 26, 14), 90f))
                    g.FillPath(brush, iris);
                using (var pupil = Ellipse(x + look, 155, 4.5f, 5)) Fill(g, pupil, Color.FromArgb(20, 10, 14));
                using (var shine = Ellipse(x + look + 3, 150, 3, 3)) Fill(g, shine, Color.White);
                using (var shine = Ellipse(x + look - 3, 159, 1.5f, 1.5f)) Fill(g, shine, Color.White);
            }
        }

        // Mouth: an excited "o" while falling, a wobbly line when dizzy.
        if (pose == 6)
        {
            using (var pen = new Pen(Outline, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawBezier(pen, 108, 190, 114, 184, 126, 196, 132, 190);
        }
        else
        {
            using (var mouth = Ellipse(120, 191, 7, 8 + (pose % 2)))
            {
                using (var pen = new Pen(Outline, 3)) g.DrawPath(pen, mouth);
                Fill(g, mouth, Color.FromArgb(120, 30, 34));
            }
            using (var tongue = Ellipse(120, 196, 4.5f, 3)) Fill(g, tongue, Color.FromArgb(244, 120, 120));
        }

        g.Restore(state);
    }

    // A plump, ridged banana with a stem; the golden one is shinier and deeper.
    static void Banana(Graphics g, bool golden)
    {
        Color light = golden ? Color.FromArgb(255, 244, 160) : Color.FromArgb(255, 240, 110);
        Color dark = golden ? Color.FromArgb(226, 128, 8) : Color.FromArgb(240, 176, 20);
        using (var p = new GraphicsPath())
        {
            p.AddBezier(22, 30, 8, 106, 86, 134, 120, 70);
            p.AddBezier(120, 70, 88, 86, 46, 64, 40, 24);
            p.CloseFigure();

            using (var shadow = Moved(p, 4, 6)) Fill(g, shadow, Color.FromArgb(50, 40, 20, 0));
            Blob(g, p, light, dark, 4);

            GraphicsState s = g.Save();
            g.SetClip(p, CombineMode.Intersect);
            using (var ridge = new Pen(Color.FromArgb(70, 170, 100, 0), 2.5f)) g.DrawBezier(ridge, 30, 30, 26, 88, 80, 108, 118, 72);
            using (var shine = new Pen(Color.FromArgb(golden ? 230 : 190, 255, 255, 235), 6) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawBezier(shine, 30, 50, 30, 84, 56, 104, 84, 104);
            g.Restore(s);
        }

        using (var stem = new Pen(Outline, 14) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(stem, 29, 28, 31, 10);
        using (var stem = new Pen(golden ? Color.FromArgb(200, 130, 30) : Color.FromArgb(132, 150, 50), 7) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(stem, 29, 28, 31, 10);
        using (var tip = Ellipse(117, 70, 5, 5)) Blob(g, tip, Color.FromArgb(120, 80, 30), Color.FromArgb(70, 44, 20), 2);
        if (golden)
            using (var star = new SolidBrush(Color.White)) g.FillPolygon(star, Star(64, 86, 10, 3.5f));
    }

    // Floor tiles, one style per zone: 0 the 2014 bricks under a mossy stone ledge, 1 jungle
    // planks under grass and vines, 2 ice blocks under snow, 3 night temple stone with a gold
    // ledge and glowing gems. A tile is a seamless 160x96 strip; the edge is the 96x96 end cap.
    static void Floor(Graphics g, int w, bool edge, int zone)
    {
        Color[] mortars = { Color.FromArgb(108, 56, 30), Color.FromArgb(70, 40, 22), Color.FromArgb(90, 140, 196), Color.FromArgb(28, 24, 60) };
        Color[] lights = { Color.FromArgb(232, 142, 76), Color.FromArgb(196, 132, 74), Color.FromArgb(214, 244, 255), Color.FromArgb(104, 96, 168) };
        Color[] darks = { Color.FromArgb(176, 88, 42), Color.FromArgb(132, 80, 40), Color.FromArgb(120, 190, 240), Color.FromArgb(54, 46, 110) };

        GraphicsPath shape = edge ? Rounded(-40, 2, w + 36, 92, 20) : new GraphicsPath();
        if (!edge) shape.AddRectangle(new RectangleF(-1, 2, w + 2, 92));
        using (var mortar = new SolidBrush(mortars[zone])) g.FillPath(mortar, shape);
        GraphicsState s = g.Save();
        g.SetClip(shape, CombineMode.Intersect);

        var random = new Random(edge ? 5 : 3);
        bool planks = zone == 1;
        for (int row = 0; row < 2; row++)
        {
            for (int col = -1; col < 3; col++)
            {
                float bw = planks ? 156 : 74;
                float step = planks ? 160 : 80;
                float x = col * step + (row == 1 ? step / 2 : 0) + 2;
                float y = 30 + row * 32;
                if (x > w) continue;
                using (var brick = Rounded(x, y, bw, 28, zone == 2 ? 4 : 6))
                {
                    int tone = random.Next(-14, 14);
                    Color l = Color.FromArgb(Clamp(lights[zone].R + tone), Clamp(lights[zone].G + tone), Clamp(lights[zone].B + tone));
                    Color d = Color.FromArgb(Clamp(darks[zone].R + tone), Clamp(darks[zone].G + tone), Clamp(darks[zone].B + tone));
                    Blob(g, brick, l, d, 0);
                    if (planks)
                    {
                        using (var grain = new Pen(Color.FromArgb(70, 90, 50, 20), 2))
                            for (int k = 0; k < 3; k++)
                            {
                                float gy = y + 7 + k * 7;
                                g.DrawBezier(grain, x + 6, gy, x + 50, gy - 3, x + 100, gy + 3, x + bw - 6, gy);
                            }
                        using (var nail = new SolidBrush(Color.FromArgb(160, 60, 40, 30))) { g.FillEllipse(nail, x + 6, y + 11, 5, 5); g.FillEllipse(nail, x + bw - 11, y + 11, 5, 5); }
                    }
                    else if (zone == 2)
                    {
                        using (var facet = new SolidBrush(Color.FromArgb(110, 255, 255, 255)))
                            g.FillPolygon(facet, new[] { new PointF(x + 4, y + 4), new PointF(x + 30, y + 4), new PointF(x + 12, y + 24), new PointF(x + 4, y + 24) });
                    }
                    else if (zone == 3 && col % 2 == 0)
                    {
                        using (var glow = Ellipse(x + 37, y + 14, 12, 12))
                        using (var brush = new PathGradientBrush(glow) { CenterColor = Color.FromArgb(200, 120, 255, 240), SurroundColors = new[] { Color.FromArgb(0, 120, 255, 240) } })
                            g.FillPath(brush, glow);
                        using (var gem = new GraphicsPath())
                        {
                            gem.AddPolygon(new[] { new PointF(x + 37, y + 6), new PointF(x + 44, y + 14), new PointF(x + 37, y + 22), new PointF(x + 30, y + 14) });
                            Blob(g, gem, Color.FromArgb(200, 255, 255), Color.FromArgb(40, 190, 220), 1.5f);
                        }
                    }
                    else if (zone == 0)
                    {
                        for (int d2 = 0; d2 < 5; d2++)
                            using (var dot = Ellipse(x + 8 + random.Next(58), y + 8 + random.Next(14), 1.6f, 1.6f)) Fill(g, dot, Color.FromArgb(60, 90, 30, 10));
                    }
                }
            }
        }

        // The ledge along the top.
        Color[] ledgeTop = { Color.FromArgb(236, 226, 206), Color.FromArgb(150, 230, 80), Color.FromArgb(255, 255, 255), Color.FromArgb(255, 230, 120) };
        Color[] ledgeBottom = { Color.FromArgb(170, 156, 136), Color.FromArgb(60, 150, 50), Color.FromArgb(196, 224, 250), Color.FromArgb(196, 130, 20) };
        using (var shadow = new SolidBrush(Color.FromArgb(90, 20, 10, 30))) g.FillRectangle(shadow, -2, 26, w + 4, 6);
        using (var ledge = new LinearGradientBrush(new RectangleF(0, 2, w, 26), ledgeTop[zone], ledgeBottom[zone], 90f))
            g.FillRectangle(ledge, -2, 2, w + 4, 24);
        using (var hi = new SolidBrush(Color.FromArgb(200, 255, 255, 250))) g.FillRectangle(hi, -2, 4, w + 4, 3);
        if (zone == 0 || zone == 3)
            using (var seam = new Pen(zone == 3 ? Color.FromArgb(140, 150, 90, 10) : Color.FromArgb(90, 110, 96, 80), 2))
                for (float x = edge ? 30 : 60; x < w; x += 80) g.DrawLine(seam, x, 8, x, 24);

        for (float x = 6; x < w; x += 23)
        {
            float r = 4 + (float)random.NextDouble() * 4;
            if (zone == 0)
            {
                using (var moss = Ellipse(x + random.Next(8), 4, r * 1.6f, r))
                using (var brush = new LinearGradientBrush(new RectangleF(x - 8, -4, 30, 18), Color.FromArgb(150, 210, 80), Color.FromArgb(70, 140, 40), 90f))
                    g.FillPath(brush, moss);
            }
            else if (zone == 1)
            {
                // Grass blades and a hanging vine now and then.
                using (var blade = new Pen(Color.FromArgb(90, 180, 50), 3) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(blade, x, 8, x + 4, 2);
                if (((int)x / 23) % 3 == 1)
                {
                    float len = 30 + r * 5;
                    using (var vine = new Pen(Color.FromArgb(60, 150, 50), 4) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawBezier(vine, x, 24, x + 8, 24 + len / 3, x - 6, 24 + len * 0.66f, x + 3, 24 + len);
                    using (var leaf = Ellipse(x + 5, 24 + len, 6, 4)) Fill(g, leaf, Color.FromArgb(110, 200, 70));
                }
            }
            else if (zone == 2)
            {
                using (var bump = Ellipse(x + random.Next(8), 6, r * 2, r * 0.9f)) Fill(g, bump, Color.White);
                using (var icicle = new SolidBrush(Color.FromArgb(220, 230, 248, 255)))
                    g.FillPolygon(icicle, new[] { new PointF(x + 2, 26), new PointF(x + 12, 26), new PointF(x + 7, 34 + r * 2) });
            }
        }

        using (var bottom = new SolidBrush(Color.FromArgb(70, 0, 0, 20))) g.FillRectangle(bottom, -2, 86, w + 4, 10);
        g.Restore(s);

        using (var pen = new Pen(Outline, 3.5f))
        {
            if (edge) g.DrawPath(pen, shape);
            else { g.DrawLine(pen, -2, 2, w + 2, 2); g.DrawLine(pen, -2, 94, w + 2, 94); }
        }

        shape.Dispose();
    }

    static int Clamp(int v) { return Math.Max(0, Math.Min(255, v)); }

    // A glossy power-up bubble, 128x128: blue shield, red magnet or purple slow-motion clock.
    static void Power(Graphics g, int kind)
    {
        Color[] tints = { Color.FromArgb(70, 170, 255), Color.FromArgb(255, 80, 80), Color.FromArgb(170, 100, 255) };
        Color tint = tints[kind];
        using (var bubble = Ellipse(64, 64, 56, 56))
        {
            using (var brush = new PathGradientBrush(bubble) { CenterPoint = new PointF(54, 50), CenterColor = Color.FromArgb(120, 255, 255, 255), SurroundColors = new[] { Color.FromArgb(230, tint) } })
                g.FillPath(brush, bubble);
            using (var rim = new Pen(Color.FromArgb(230, 255, 255, 255), 5)) g.DrawPath(rim, bubble);
        }

        using (var ink = new SolidBrush(Color.White))
        using (var line = new Pen(Color.White, 9) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        using (var shade = new Pen(Color.FromArgb(120, 0, 0, 40), 9) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            if (kind == 0)
            {
                using (var shield = new GraphicsPath())
                {
                    shield.AddBezier(64, 34, 78, 42, 88, 40, 90, 40);
                    shield.AddBezier(90, 40, 92, 70, 82, 88, 64, 98);
                    shield.AddBezier(64, 98, 46, 88, 36, 70, 38, 40);
                    shield.AddBezier(38, 40, 40, 40, 50, 42, 64, 34);
                    shield.CloseFigure();
                    using (var shadow = Moved(shield, 0, 4)) Fill(g, shadow, Color.FromArgb(110, 0, 20, 60));
                    g.FillPath(ink, shield);
                    using (var mid = new SolidBrush(tint)) g.FillPolygon(mid, new[] { new PointF(64, 44), new PointF(82, 48), new PointF(64, 90) });
                }
            }
            else if (kind == 1)
            {
                using (var magnet = new GraphicsPath())
                {
                    magnet.AddArc(40, 36, 48, 48, 180, -180);
                    using (var thick = new Pen(Color.White, 16)) { using (var sh = Moved(magnet, 0, 4)) using (var p = new Pen(Color.FromArgb(110, 60, 0, 0), 16)) g.DrawPath(p, sh); g.DrawPath(thick, magnet); }
                }
                using (var tip = new SolidBrush(Color.FromArgb(70, 80, 100))) { g.FillRectangle(tip, 32, 54, 16, 14); g.FillRectangle(tip, 80, 54, 16, 14); }
                g.FillRectangle(ink, 32, 40, 16, 14);
                g.FillRectangle(ink, 80, 40, 16, 14);
            }
            else
            {
                using (var face = Ellipse(64, 66, 30, 30))
                {
                    using (var sh = Moved(face, 0, 4)) Fill(g, sh, Color.FromArgb(110, 30, 0, 60));
                    g.FillPath(ink, face);
                }
                using (var hand = new Pen(tint, 6) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { g.DrawLine(hand, 64, 66, 64, 46); g.DrawLine(hand, 64, 66, 78, 72); }
                g.FillRectangle(ink, 56, 28, 16, 8);
            }
        }

        using (var shine = Ellipse(46, 36, 16, 9)) Fill(g, shine, Color.FromArgb(200, 255, 255, 255));
    }

    // A soft, puffy cloud: white tops, blue-grey bellies and a feathered edge.
    static void Cloud(Graphics g, float[][] puffs, int w, int h)
    {
        using (var path = new GraphicsPath(FillMode.Winding))
        {
            foreach (float[] p in puffs) path.AddEllipse(p[0] - p[2], p[1] - p[2], p[2] * 2, p[2] * 2);
            path.AddRectangle(new RectangleF(puffs[0][0], h * 0.55f, puffs[puffs.Length - 1][0] - puffs[0][0], h * 0.3f));
            using (var region = new Region(path))
            {
                for (int i = 4; i >= 1; i--)
                    using (var pen = new Pen(Color.FromArgb(22, 255, 255, 255), i * 4) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
                using (var shadow = new LinearGradientBrush(new RectangleF(0, 0, w, h), Color.White, Color.FromArgb(178, 202, 238), 90f))
                    g.FillRegion(shadow, region);
                g.SetClip(region, CombineMode.Replace);
                foreach (float[] p in puffs)
                {
                    using (var glow = Ellipse(p[0] - p[2] * 0.25f, p[1] - p[2] * 0.3f, p[2] * 0.9f, p[2] * 0.85f))
                    using (var brush = new PathGradientBrush(glow) { CenterColor = Color.FromArgb(235, 255, 255, 255), SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) } })
                        g.FillPath(brush, glow);
                }
                using (var belly = new LinearGradientBrush(new RectangleF(0, h * 0.6f, w, h * 0.4f), Color.FromArgb(0, 150, 176, 226), Color.FromArgb(90, 150, 176, 226), 90f))
                    g.FillRectangle(belly, 0, h * 0.6f, w, h * 0.4f);
                g.ResetClip();
            }
        }
    }

    // A warm sun with a soft corona, 256x256.
    static void Sun(Graphics g)
    {
        using (var corona = Ellipse(128, 128, 126, 126))
        using (var brush = new PathGradientBrush(corona) { CenterColor = Color.FromArgb(150, 255, 244, 200), SurroundColors = new[] { Color.FromArgb(0, 255, 230, 170) } })
            g.FillPath(brush, corona);
        using (var disc = Ellipse(128, 128, 58, 58))
        {
            using (var rim = new Pen(Color.FromArgb(120, 255, 255, 230), 8)) g.DrawPath(rim, disc);
            using (var brush = new PathGradientBrush(disc) { CenterPoint = new PointF(116, 114), CenterColor = Color.FromArgb(255, 255, 252, 236), SurroundColors = new[] { Color.FromArgb(255, 255, 206, 110) } })
                g.FillPath(brush, disc);
        }
    }

    // Candy button, 96x96 and tintable: a light body over a darker lip. The gloss is a
    // separate untinted overlay so it stays white on every color.
    static void CandyButton(Graphics g)
    {
        using (var lip = Rounded(3, 12, 90, 81, 28)) { using (var pen = new Pen(Color.FromArgb(50, 50, 50), 6)) g.DrawPath(pen, lip); Fill(g, lip, Color.FromArgb(120, 120, 120)); }
        using (var body = Rounded(3, 3, 90, 80, 28))
        {
            using (var pen = new Pen(Color.FromArgb(50, 50, 50), 6)) g.DrawPath(pen, body);
            using (var brush = new LinearGradientBrush(new RectangleF(3, 2, 90, 82), Color.FromArgb(255, 255, 255), Color.FromArgb(200, 200, 200), 90f))
                g.FillPath(brush, body);
        }
    }

    static void CandyGloss(Graphics g)
    {
        using (var gloss = Rounded(12, 8, 72, 22, 11))
        using (var brush = new LinearGradientBrush(new RectangleF(12, 7, 72, 24), Color.FromArgb(190, 255, 255, 255), Color.FromArgb(40, 255, 255, 255), 90f))
            g.FillPath(brush, gloss);
    }

    // The title logo: Lilita One letters with a gradient face, gloss, a thick outline and a
    // 3D extrusion, plus a banana tucked next to DROP.
    static void Logo(Graphics g, string fontFile)
    {
        using (var fonts = new System.Drawing.Text.PrivateFontCollection())
        {
            fonts.AddFontFile(fontFile);
            LogoLine(g, fonts.Families[0], "DROP", 200, 20, Color.FromArgb(255, 246, 150), Color.FromArgb(255, 168, 20), Color.FromArgb(200, 92, 14));
            LogoLine(g, fonts.Families[0], "MONKEY", 168, 196, Color.White, Color.FromArgb(178, 214, 255), Color.FromArgb(30, 96, 200));
        }

        GraphicsState s = g.Save();
        g.TranslateTransform(612, 20);
        g.RotateTransform(28);
        g.ScaleTransform(1.15f, 1.15f);
        Banana(g, false);
        g.Restore(s);
    }

    static void LogoLine(Graphics g, FontFamily family, string text, float size, float top, Color light, Color dark, Color side)
    {
        using (var path = new GraphicsPath())
        {
            path.AddString(text, family, 0, size, new PointF(0, 0), StringFormat.GenericTypographic);
            RectangleF b = path.GetBounds();
            using (var m = new Matrix()) { m.Translate(380 - b.Width / 2 - b.X, top - b.Y + 10); path.Transform(m); }
            b = path.GetBounds();
            const int depth = 16;
            using (var pen = new Pen(Outline, 20) { LineJoin = LineJoin.Round })
                for (int d = depth; d >= 0; d -= 2)
                    using (var p = Moved(path, 0, d)) g.DrawPath(pen, p);
            for (int d = depth; d >= 1; d--)
                using (var p = Moved(path, 0, d)) Fill(g, p, Color.FromArgb(Math.Max(0, side.R - d * 3), Math.Max(0, side.G - d * 3), Math.Max(0, side.B - d * 3)));
            using (var brush = new LinearGradientBrush(new RectangleF(b.X, b.Y - 1, b.Width, b.Height + 2), light, dark, 90f))
                g.FillPath(brush, path);
            GraphicsState s = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            using (var gloss = Ellipse(b.X + b.Width / 2, b.Y - b.Height * 0.25f, b.Width * 0.7f, b.Height * 0.62f))
                Fill(g, gloss, Color.FromArgb(80, 255, 255, 255));
            g.Restore(s);
            using (var inner = new Pen(Color.FromArgb(120, 255, 255, 255), 3) { LineJoin = LineJoin.Round })
            using (var p = Moved(path, 0, 2))
            {
                g.SetClip(path, CombineMode.Replace);
                g.DrawPath(inner, path);
                g.ResetClip();
            }
        }
    }

    // Edge darkening: transparent middle, soft navy corners.
    static void Vignette(Graphics g)
    {
        using (var back = new SolidBrush(Color.FromArgb(150, 6, 20, 60))) g.FillRectangle(back, 0, 0, 128, 128);
        g.CompositingMode = CompositingMode.SourceCopy;
        using (var oval = Ellipse(64, 64, 92, 92))
        using (var brush = new PathGradientBrush(oval) { CenterColor = Color.FromArgb(0, 6, 20, 60), SurroundColors = new[] { Color.FromArgb(150, 6, 20, 60) }, FocusScales = new PointF(0.55f, 0.55f) })
            g.FillPath(brush, oval);
        g.CompositingMode = CompositingMode.SourceOver;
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

    static void Icon(Graphics g, string name, Color ink)
    {
        using (var brush = new SolidBrush(ink))
        {
            if (name == "play")
            {
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new[] { new PointF(30, 16), new PointF(30, 112), new PointF(108, 64) });
                    using (var pen = new Pen(ink, 16) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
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

                using (var pen = new Pen(ink, 9)) { g.DrawArc(pen, 8, 14, 32, 34, 90, 180); g.DrawArc(pen, 88, 14, 32, 34, 270, 180); }
                g.FillRectangle(brush, 56, 76, 16, 22);
                using (var foot = Rounded(34, 96, 60, 20, 6)) g.FillPath(brush, foot);
                using (var star = new SolidBrush(Color.FromArgb(255, 214, 40)))
                    g.FillPolygon(star, Star(64, 34, 16, 7));
            }
            else
            {
                g.FillRectangle(brush, 14, 46, 24, 36);
                g.FillPolygon(brush, new[] { new PointF(34, 46), new PointF(66, 18), new PointF(66, 110), new PointF(34, 82) });
                using (var pen = new Pen(name == "mute" ? Color.FromArgb(230, 40, 40) : ink, 9) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (name == "mute") { g.DrawLine(pen, 80, 44, 112, 84); g.DrawLine(pen, 112, 44, 80, 84); }
                    else { g.DrawArc(pen, 58, 38, 30, 52, -60, 120); g.DrawArc(pen, 60, 22, 52, 84, -60, 120); }
                }
            }
        }
    }

    static void IconWithShadow(Graphics g, string name)
    {
        g.ScaleTransform(0.86f, 0.86f);
        g.TranslateTransform(10, 14);
        Icon(g, name, Color.FromArgb(110, 8, 24, 70));
        g.TranslateTransform(0, -6);
        Icon(g, name, Color.White);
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

    public static void Render(string dir, string font)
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
        for (int zone = 0; zone < 4; zone++)
        {
            int z = zone;
            Save(dir, "floor" + z, 160, 96, g => Floor(g, 160, false, z));
            Save(dir, "floorEdge" + z, 96, 96, g => Floor(g, 96, true, z));
        }

        for (int kind = 0; kind < 3; kind++)
        {
            int k = kind;
            Save(dir, "power" + k, 128, 128, g => Power(g, k));
        }
        Save(dir, "cloudLarge", 380, 170, g => Cloud(g, new[] { new[] { 70f, 112, 44 }, new[] { 140f, 86, 56 }, new[] { 222f, 78, 60 }, new[] { 304f, 108, 46 } }, 380, 170));
        Save(dir, "cloudSmall", 240, 120, g => Cloud(g, new[] { new[] { 56f, 80, 32 }, new[] { 116f, 60, 42 }, new[] { 182f, 80, 32 } }, 240, 120));
        Save(dir, "button", 96, 96, CandyButton);
        Save(dir, "buttonGloss", 96, 96, CandyGloss);
        Save(dir, "logo", 760, 420, g => Logo(g, font));
        Save(dir, "vignette", 128, 128, Vignette);
        Save(dir, "panel", 96, 96, g => NineSlice(g, true));
        Save(dir, "iconPlay", 128, 128, g => IconWithShadow(g, "play"));
        Save(dir, "iconTrophy", 128, 128, g => IconWithShadow(g, "trophy"));
        Save(dir, "iconSound", 128, 128, g => IconWithShadow(g, "sound"));
        Save(dir, "iconMute", 128, 128, g => IconWithShadow(g, "mute"));
        Save(dir, "sun", 256, 256, Sun);
        Save(dir, "sparkle", 64, 64, Sparkle);
        Save(dir, "hand", 144, 160, Hand);
    }
}
'@

$target = Join-Path $PSScriptRoot '..\Content\Assets\Sprites'
Get-ChildItem $target -Filter *.png -ErrorAction SilentlyContinue | Remove-Item
[DropMonkeyArtwork]::Render((Resolve-Path $target).Path, (Resolve-Path (Join-Path $PSScriptRoot "..\Artwork\Fonts\LilitaOne-Regular.ttf")).Path)
Write-Host "Sprites written to $target"
