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

    // Helmet colors for each skin: dome light and dark, stripe light and dark, brim light and dark.
    // Skin 0 is the silver 2014 helmet with its red racing stripe.
    static readonly Color[][] Helmets =
    {
        new[] { Color.FromArgb(246, 248, 252), Color.FromArgb(150, 160, 182), Color.FromArgb(240, 70, 56), Color.FromArgb(180, 30, 30), Color.FromArgb(220, 226, 238), Color.FromArgb(130, 140, 164) },
        new[] { Color.FromArgb(255, 120, 100), Color.FromArgb(196, 36, 30), Color.FromArgb(255, 255, 255), Color.FromArgb(206, 212, 228), Color.FromArgb(240, 90, 76), Color.FromArgb(160, 30, 28) },
        new[] { Color.FromArgb(150, 232, 100), Color.FromArgb(52, 146, 44), Color.FromArgb(255, 226, 70), Color.FromArgb(226, 160, 20), Color.FromArgb(124, 208, 84), Color.FromArgb(40, 120, 36) },
        new[] { Color.FromArgb(204, 242, 255), Color.FromArgb(84, 166, 226), Color.FromArgb(52, 104, 214), Color.FromArgb(22, 54, 150), Color.FromArgb(176, 226, 255), Color.FromArgb(70, 140, 210) },
        new[] { Color.FromArgb(170, 128, 250), Color.FromArgb(70, 40, 162), Color.FromArgb(255, 222, 60), Color.FromArgb(255, 160, 20), Color.FromArgb(150, 110, 236), Color.FromArgb(60, 34, 140) },
        new[] { Color.FromArgb(255, 238, 120), Color.FromArgb(214, 146, 16), Color.FromArgb(240, 70, 56), Color.FromArgb(180, 30, 30), Color.FromArgb(255, 224, 100), Color.FromArgb(190, 124, 12) },
    };

    // One monkey frame on a 240x240 canvas, diving head first in his 2014 helmet.
    // pose: 0-3 arm flap cycle, 4 lean left, 5 lean right, 6 dizzy, 7 blink.
    static void Monkey(Graphics g, int pose, Color[] helmet)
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

        // The helmet from 2014: a dome with a racing stripe and a strap.
        using (var dome = new GraphicsPath())
        {
            dome.AddArc(64, 102, 112, 52, 180, 180);
            dome.CloseFigure();
            Blob(g, dome, helmet[0], helmet[1]);
            GraphicsState s = g.Save();
            g.SetClip(dome, CombineMode.Intersect);
            using (var stripe = new LinearGradientBrush(new RectangleF(110, 100, 20, 30), helmet[2], helmet[3], 90f))
                g.FillRectangle(stripe, 111, 100, 18, 30);
            using (var shine = Ellipse(94, 112, 14, 5)) Fill(g, shine, Color.FromArgb(200, 255, 255, 255));
            g.Restore(s);
        }

        using (var brim = Rounded(62, 124, 116, 10, 5)) Blob(g, brim, helmet[4], helmet[5], 3);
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

    // Floors are rounded slabs, one style per zone: a calm body with a few big soft details,
    // under a wavy top layer (grass, jungle grass, snow, gold) that drips over the edge.
    // A tile is a seamless 160x96 strip; the edge is the 96x96 rounded end. The end overlaps
    // the last tile from tile x 112, so its wave continues that phase.
    static void Floor(Graphics g, int w, bool edge, int zone)
    {
        Color[] bodyTop = { Color.FromArgb(240, 176, 116), Color.FromArgb(180, 116, 66), Color.FromArgb(196, 236, 255), Color.FromArgb(104, 96, 178) };
        Color[] bodyBottom = { Color.FromArgb(190, 104, 60), Color.FromArgb(112, 66, 36), Color.FromArgb(104, 166, 232), Color.FromArgb(48, 40, 104) };
        Color[] layerTop = { Color.FromArgb(160, 234, 86), Color.FromArgb(120, 210, 76), Color.White, Color.FromArgb(255, 232, 120) };
        Color[] layerBottom = { Color.FromArgb(74, 172, 52), Color.FromArgb(36, 124, 44), Color.FromArgb(196, 224, 250), Color.FromArgb(206, 134, 26) };
        float offset = edge ? 112 : 0;

        using (var body = edge ? Rounded(-44, 6, w + 38, 86, 30) : Rounded(-30, 6, w + 60, 86, 4))
        using (var outer = edge ? Rounded(-46, 4, w + 42, 90, 32) : Rounded(-30, 4, w + 60, 90, 4))
        {
            using (var pen = new Pen(Outline, 9) { LineJoin = LineJoin.Round }) g.DrawPath(pen, body);
            using (var brush = new LinearGradientBrush(new RectangleF(0, 5, w, 88), bodyTop[zone], bodyBottom[zone], 90f)) g.FillPath(brush, body);

            GraphicsState s = g.Save();
            g.SetClip(body, CombineMode.Intersect);
            Details(g, w, edge, zone);
            using (var under = new LinearGradientBrush(new RectangleF(0, 70, w, 24), Color.FromArgb(0, 0, 0, 30), Color.FromArgb(90, 0, 0, 30), 90f))
                g.FillRectangle(under, -50, 70, w + 100, 24);

            // The top layer with its wavy, dripping lower edge.
            using (var layer = new GraphicsPath())
            {
                int n = (w + 60) / 2 + 1;
                var wave = new PointF[n];
                for (int i = 0; i < n; i++) { float x = -50 + i * 2; wave[i] = new PointF(x, Wave(x + offset, edge ? x : -999)); }
                var points = new PointF[n + 2];
                Array.Copy(wave, points, n);
                points[n] = new PointF(wave[n - 1].X, -10);
                points[n + 1] = new PointF(-50, -10);
                layer.AddPolygon(points);
                g.SetClip(outer, CombineMode.Replace);
                using (var shadow = Moved(layer, 0, 5)) Fill(g, shadow, Color.FromArgb(70, 0, 0, 30));
                using (var brush = new LinearGradientBrush(new RectangleF(0, 4, w, 36), layerTop[zone], layerBottom[zone], 90f)) g.FillPath(brush, layer);
                using (var pen = new Pen(Outline, 4) { LineJoin = LineJoin.Round })
                    g.DrawLines(pen, wave);
                using (var shine = new Pen(Color.FromArgb(zone == 2 ? 255 : 150, 255, 255, 255), 4) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(shine, -50, 12, edge ? w - 26 : w + 10, 12);
                if (zone == 1 || zone == 0)
                    using (var blade = new Pen(Color.FromArgb(120, 255, 255, 200), 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        for (float x = 10 - offset % 20; x < w - (edge ? 30 : 0); x += 20) g.DrawLine(blade, x, 20, x + 3, 15);
            }

            g.Restore(s);
            using (var pen = new Pen(Outline, 4.5f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, body);
        }
    }

    // The lower edge of the top layer: a gentle wave (three per tile) with two drips per tile
    // and one on the rounded end.
    static float Wave(float x, float capX)
    {
        double y = 30 + 3 * Math.Sin(x * Math.PI * 2 / (160.0 / 3));
        double t = ((x % 160) + 160) % 160;
        foreach (double drip in new[] { 34.0, 94.0 })
            y += 11 * Math.Exp(-Math.Pow((t - drip) / 7, 2));
        if (capX > -999) y += 13 * Math.Exp(-Math.Pow((capX - 30) / 7, 2));
        return (float)y;
    }

    static void Details(Graphics g, int w, bool edge, int zone)
    {
        var random = new Random(edge ? 11 : 7);
        if (zone == 0)
        {
            // A few big, softly bevelled sandstone blocks.
            foreach (float[] b in edge ? new[] { new[] { -40f, 40, 70 }, new[] { 34f, 40, 34 } } : new[] { new[] { 4f, 40, 72 }, new[] { 82f, 40, 74 } })
                using (var block = Rounded(b[0], b[1], b[2], 40, 12))
                {
                    Crescent(g, block, -4, -4, Color.FromArgb(60, 90, 30, 0));
                    Crescent(g, block, 3, 3, Color.FromArgb(90, 255, 240, 210));
                }
        }
        else if (zone == 1)
        {
            using (var grain = new Pen(Color.FromArgb(70, 60, 30, 10), 3) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawBezier(grain, -10, 52, 50, 48, 110, 56, w + 10, 52);
                g.DrawBezier(grain, -10, 70, 40, 74, 120, 66, w + 10, 70);
            }
            using (var knot = Ellipse(edge ? 40 : 110, 61, 9, 5))
            using (var pen = new Pen(Color.FromArgb(110, 60, 30, 10), 3)) g.DrawPath(pen, knot);
        }
        else if (zone == 2)
        {
            using (var facet = new SolidBrush(Color.FromArgb(90, 255, 255, 255)))
            {
                g.FillPolygon(facet, new[] { new PointF(10, 40), new PointF(52, 40), new PointF(24, 86), new PointF(-2, 86) });
                if (!edge) g.FillPolygon(facet, new[] { new PointF(96, 40), new PointF(120, 40), new PointF(100, 86), new PointF(86, 86) });
            }
            using (var star = new SolidBrush(Color.White)) g.FillPolygon(star, Star(edge ? 50 : 140, 58, 6, 2));
        }
        else
        {
            using (var inlay = new Pen(Color.FromArgb(200, 240, 190, 70), 3)) g.DrawLine(inlay, -50, 64, w + 10, 64);
            foreach (float x in edge ? new[] { 36f } : new[] { 40f, 120f })
            {
                using (var glow = Ellipse(x, 64, 16, 16))
                using (var brush = new PathGradientBrush(glow) { CenterColor = Color.FromArgb(220, 120, 255, 240), SurroundColors = new[] { Color.FromArgb(0, 120, 255, 240) } })
                    g.FillPath(brush, glow);
                using (var gem = new GraphicsPath())
                {
                    gem.AddPolygon(new[] { new PointF(x, 54), new PointF(x + 8, 64), new PointF(x, 74), new PointF(x - 8, 64) });
                    Blob(g, gem, Color.FromArgb(210, 255, 255), Color.FromArgb(40, 190, 220), 1.5f);
                }
            }
        }
    }

    static int Clamp(int v) { return Math.Max(0, Math.Min(255, v)); }

    // A glossy power-up bubble, 128x128: blue shield, red magnet, purple slow-motion clock,
    // green shrink arrows (tiny monkey) or an orange cloud raining bananas.
    static void Power(Graphics g, int kind)
    {
        Color[] tints = { Color.FromArgb(70, 170, 255), Color.FromArgb(255, 80, 80), Color.FromArgb(170, 100, 255), Color.FromArgb(40, 190, 110), Color.FromArgb(255, 150, 20) };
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
            else if (kind == 3)
            {
                // Four arrows pointing in at a small dot: shrink.
                using (var dot = Ellipse(64, 64, 9, 9)) { using (var sh = Moved(dot, 0, 4)) Fill(g, sh, Color.FromArgb(110, 0, 50, 20)); g.FillPath(ink, dot); }
                foreach (var d in new[] { new PointF(-1, -1), new PointF(1, -1), new PointF(-1, 1), new PointF(1, 1) })
                {
                    PointF tip = new PointF(64 + d.X * 20, 64 + d.Y * 20), tail = new PointF(64 + d.X * 38, 64 + d.Y * 38);
                    g.DrawLine(shade, tail.X, tail.Y + 4, tip.X, tip.Y + 4);
                    g.DrawLine(line, tail, tip);
                    g.DrawLine(line, tip, new PointF(tip.X + d.X * 12, tip.Y));
                    g.DrawLine(line, tip, new PointF(tip.X, tip.Y + d.Y * 12));
                }
            }
            else if (kind == 4)
            {
                // A little cloud raining three bananas.
                using (var cloud = new GraphicsPath(FillMode.Winding))
                {
                    cloud.AddEllipse(32, 36, 30, 28);
                    cloud.AddEllipse(48, 24, 34, 34);
                    cloud.AddEllipse(68, 36, 28, 26);
                    cloud.AddRectangle(new RectangleF(46, 48, 36, 14));
                    using (var sh = Moved(cloud, 0, 4)) Fill(g, sh, Color.FromArgb(110, 90, 40, 0));
                    g.FillPath(ink, cloud);
                }
                using (var fruit = new SolidBrush(Color.FromArgb(255, 236, 90)))
                using (var edge = new Pen(Color.FromArgb(150, 90, 10), 2.5f))
                {
                    foreach (var at in new[] { new PointF(42, 82), new PointF(64, 94), new PointF(86, 82) })
                    {
                        using (var b = new GraphicsPath())
                        {
                            b.AddBezier(at.X - 9, at.Y - 9, at.X - 12, at.Y + 6, at.X + 4, at.Y + 12, at.X + 11, at.Y + 2);
                            b.AddBezier(at.X + 11, at.Y + 2, at.X + 2, at.Y + 4, at.X - 4, at.Y - 2, at.X - 5, at.Y - 10);
                            b.CloseFigure();
                            g.FillPath(fruit, b);
                            g.DrawPath(edge, b);
                        }
                    }
                }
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

    // A round cartoon bird flying left, on a 160x120 frame: wings up (frame 0) or down (frame 1).
    static void Bird(Graphics g, int frame)
    {
        Color blue = Color.FromArgb(80, 170, 255), blueDark = Color.FromArgb(30, 90, 200);
        using (var tail = new GraphicsPath())
        {
            tail.AddPolygon(new[] { new PointF(112, 60), new PointF(146, 44), new PointF(140, 64), new PointF(148, 82) });
            Blob(g, tail, blue, blueDark);
        }
        using (var body = Ellipse(84, 66, 40, 32)) Blob(g, body, blue, blueDark);
        using (var belly = Ellipse(80, 78, 24, 14)) Fill(g, belly, Color.FromArgb(255, 246, 220));
        using (var beak = new GraphicsPath())
        {
            beak.AddPolygon(new[] { new PointF(50, 56), new PointF(22, 66), new PointF(50, 74) });
            Blob(g, beak, Color.FromArgb(255, 200, 60), Color.FromArgb(240, 130, 20), 3);
        }
        using (var eye = Ellipse(64, 56, 10, 11)) Blob(g, eye, Color.White, Color.FromArgb(222, 230, 242), 2.5f);
        using (var pupil = Ellipse(60, 58, 4.5f, 5.5f)) Fill(g, pupil, Color.FromArgb(20, 10, 14));
        using (var brow = new Pen(Outline, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(brow, 52, 42, 74, 48);
        using (var wing = new GraphicsPath())
        {
            // A curved wing with a scalloped trailing edge, raised or lowered from the shoulder.
            float dir = frame == 0 ? -1 : 1;
            float root = frame == 0 ? 58 : 72;
            wing.AddBezier(74, root, 78, root + dir * 30, 92, root + dir * 48, 112, root + dir * 50);
            wing.AddBezier(112, root + dir * 50, 108, root + dir * 40, 116, root + dir * 34, 114, root + dir * 26);
            wing.AddBezier(114, root + dir * 26, 110, root + dir * 18, 116, root + dir * 12, 110, root + dir * 4);
            wing.AddLine(110, root + dir * 4, 104, root);
            wing.CloseFigure();
            Blob(g, wing, Color.FromArgb(150, 210, 255), blue);
        }
    }

    // A hairy brown coconut, 112x112, with its three eyes.
    static void Coconut(Graphics g)
    {
        using (var nut = Ellipse(56, 56, 44, 42)) Blob(g, nut, Color.FromArgb(170, 104, 56), Color.FromArgb(92, 50, 24));
        using (var hair = new Pen(Color.FromArgb(120, 60, 30, 12), 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            var random = new Random(5);
            for (int i = 0; i < 26; i++)
            {
                double a = random.NextDouble() * Math.PI * 2;
                float r = 14 + (float)random.NextDouble() * 24;
                float x = 56 + (float)Math.Cos(a) * r, y = 56 + (float)Math.Sin(a) * r;
                g.DrawLine(hair, x, y, x + 6, y + 3);
            }
        }
        foreach (var at in new[] { new PointF(44, 34), new PointF(58, 30), new PointF(52, 44) })
            using (var eye = Ellipse(at.X, at.Y, 5, 5)) Fill(g, eye, Color.FromArgb(60, 30, 14));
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
        for (int skin = 0; skin < Helmets.Length; skin++)
        {
            Color[] helmet = Helmets[skin];
            Save(dir, skin == 0 ? "monkey" : "monkey" + skin, 240 * 8, 240, g =>
            {
                for (int pose = 0; pose < 8; pose++)
                {
                    g.SetClip(new Rectangle(pose * 240, 0, 240, 240));
                    g.TranslateTransform(pose * 240, 0);
                    Monkey(g, pose, helmet);
                    g.ResetTransform();
                }
                g.ResetClip();
            });
        }
        Save(dir, "banana", 130, 130, g => Banana(g, false));
        Save(dir, "bananaGold", 130, 130, g => Banana(g, true));
        for (int zone = 0; zone < 4; zone++)
        {
            int z = zone;
            Save(dir, "floor" + z, 160, 96, g => Floor(g, 160, false, z));
            Save(dir, "floorEdge" + z, 96, 96, g => Floor(g, 96, true, z));
        }

        for (int kind = 0; kind < 5; kind++)
        {
            int k = kind;
            Save(dir, "power" + k, 128, 128, g => Power(g, k));
        }
        Save(dir, "bird", 2 * 160, 120, g =>
        {
            for (int frame = 0; frame < 2; frame++)
            {
                g.TranslateTransform(frame * 160, 0);
                Bird(g, frame);
                g.ResetTransform();
            }
        });
        Save(dir, "coconut", 112, 112, Coconut);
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
