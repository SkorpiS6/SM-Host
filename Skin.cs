// The panel's look: colour themes, custom controls and backgrounds.
// Backgrounds and glyphs are drawn in code (pixel landscapes); the only images are the logos.
//
// Everything is drawn with GDI+ into a buffer. Stock Windows controls (TextBox etc.) draw with GDI
// and don't fill the alpha channel, so on systems with translucent windows they look lighter
// than the given colour. That is why the input fields here are custom too.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace McPanel
{
    // A window that hands its child controls a ready background picture so they look transparent.
    interface IBackdropHost
    {
        Bitmap Backdrop { get; }
    }

    enum Glyph { None, Play, Stop, Restart, Players, Wifi, Gear, Copy, External, Folder, Puzzle, Backup, Send, Cube, Plus, Pulse,
        Home, Servers, Edit, Dots, Download, Heart, Search, Trash, Console, File, Chip, Bars, Chevron, Left, Right, Clock }

    // Night — purple night (default), Nether, Overworld — daytime world, Deep — the Deep Dark.
    enum ThemeKind { Night, Nether, Overworld, Deep }

    static class Theme
    {
        public static float Scale = 1f;
        public static ThemeKind Kind = ThemeKind.Night;

        public static Color Accent, AccentBright, Text, TextDim, Muted, Field, FieldBorder, DialogBack;
        public static Color WindowBack, WindowBorder, TitleShade, CapHover, PanelFill, Selection, ScrollTrack, TextShadow;
        public static Color ButtonTop, ButtonBottom, PrimaryTop, PrimaryBottom;
        public static Color DisabledTop, DisabledBottom, DisabledBorder, DisabledText;
        public static Color ConsoleText, LogInfo;
        public static int PanelAlphaAdd;    // denser on a light panel background so text stays readable

        static Theme() { Apply(ThemeKind.Night); }

        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

        public static void Apply(ThemeKind kind)
        {
            Kind = kind;
            PanelAlphaAdd = 0;
            switch (kind)
            {
                case ThemeKind.Nether:
                    Accent = C(255, 92, 56); AccentBright = C(255, 178, 132); Text = C(252, 236, 228); TextDim = C(222, 168, 150);
                    Muted = C(200, 140, 128); Field = C(40, 10, 8); FieldBorder = C(184, 62, 44); DialogBack = C(46, 12, 10);
                    WindowBack = C(26, 6, 4); WindowBorder = C(176, 60, 40); TitleShade = C(22, 6, 4); CapHover = C(255, 130, 90);
                    PanelFill = C(26, 6, 4); Selection = C(220, 80, 50); ScrollTrack = C(120, 40, 30); TextShadow = C(16, 3, 2);
                    ButtonTop = C(92, 28, 20); ButtonBottom = C(52, 12, 8); PrimaryTop = C(245, 96, 52); PrimaryBottom = C(180, 40, 24);
                    DisabledTop = C(62, 20, 16); DisabledBottom = C(40, 11, 9); DisabledBorder = C(136, 62, 52); DisabledText = C(166, 118, 110);
                    ConsoleText = C(244, 226, 220); LogInfo = C(220, 170, 160);
                    PanelAlphaAdd = 30;
                    break;
                case ThemeKind.Overworld:
                    Accent = C(96, 200, 80); AccentBright = C(176, 240, 150); Text = C(240, 250, 236); TextDim = C(180, 214, 170);
                    Muted = C(140, 190, 130); Field = C(10, 30, 12); FieldBorder = C(70, 150, 60); DialogBack = C(14, 36, 16);
                    WindowBack = C(8, 24, 10); WindowBorder = C(70, 150, 60); TitleShade = C(8, 26, 10); CapHover = C(130, 220, 110);
                    PanelFill = C(6, 22, 8); Selection = C(80, 170, 70); ScrollTrack = C(40, 100, 40); TextShadow = C(2, 10, 3);
                    ButtonTop = C(30, 80, 30); ButtonBottom = C(14, 46, 16); PrimaryTop = C(92, 196, 72); PrimaryBottom = C(40, 130, 36);
                    DisabledTop = C(22, 52, 24); DisabledBottom = C(12, 34, 14); DisabledBorder = C(62, 112, 60); DisabledText = C(118, 150, 114);
                    ConsoleText = C(232, 246, 228); LogInfo = C(170, 210, 160);
                    PanelAlphaAdd = 45;
                    break;
                case ThemeKind.Deep:
                    Accent = C(40, 190, 230); AccentBright = C(150, 230, 250); Text = C(228, 242, 250); TextDim = C(150, 186, 206);
                    Muted = C(110, 160, 190); Field = C(4, 16, 28); FieldBorder = C(30, 110, 150); DialogBack = C(6, 18, 32);
                    WindowBack = C(2, 8, 16); WindowBorder = C(30, 120, 160); TitleShade = C(2, 8, 16); CapHover = C(80, 200, 240);
                    PanelFill = C(2, 10, 20); Selection = C(30, 140, 190); ScrollTrack = C(20, 70, 100); TextShadow = C(0, 3, 8);
                    ButtonTop = C(14, 52, 80); ButtonBottom = C(6, 26, 44); PrimaryTop = C(30, 170, 215); PrimaryBottom = C(10, 92, 140);
                    DisabledTop = C(14, 36, 54); DisabledBottom = C(8, 22, 36); DisabledBorder = C(40, 84, 110); DisabledText = C(100, 136, 156);
                    ConsoleText = C(220, 236, 246); LogInfo = C(150, 190, 210);
                    break;
                default:
                    Accent = C(160, 100, 255); AccentBright = C(205, 170, 255); Text = C(238, 232, 252); TextDim = C(176, 160, 214);
                    Muted = C(150, 130, 200); Field = C(19, 10, 40); FieldBorder = C(104, 68, 184); DialogBack = C(22, 12, 46);
                    WindowBack = C(10, 6, 26); WindowBorder = C(96, 60, 176); TitleShade = C(8, 4, 22); CapHover = C(170, 130, 255);
                    PanelFill = C(10, 5, 26); Selection = C(120, 70, 220); ScrollTrack = C(60, 40, 120); TextShadow = C(6, 3, 16);
                    ButtonTop = C(44, 26, 92); ButtonBottom = C(22, 12, 52); PrimaryTop = C(132, 72, 245); PrimaryBottom = C(78, 34, 180);
                    DisabledTop = C(30, 20, 62); DisabledBottom = C(18, 11, 40); DisabledBorder = C(84, 62, 136); DisabledText = C(128, 114, 166);
                    ConsoleText = C(226, 220, 240); LogInfo = C(180, 165, 220);
                    break;
            }
        }

        public static string TitleOf(ThemeKind kind)
        {
            switch (kind)
            {
                case ThemeKind.Nether: return L.T("Незер", "Nether");
                case ThemeKind.Overworld: return L.T("Дневной мир", "Overworld");
                case ThemeKind.Deep: return L.T("Тёмные глубины", "Deep Dark");
                default: return L.T("Фиолетовая ночь", "Purple night");
            }
        }

        public static ThemeKind ParseKind(string s)
        {
            foreach (ThemeKind k in Enum.GetValues(typeof(ThemeKind)))
                if (string.Equals(k.ToString(), s, StringComparison.OrdinalIgnoreCase)) return k;
            return ThemeKind.Night;
        }

        public static readonly Font Ui = new Font("Segoe UI", 10F);
        public static readonly Font UiBold = new Font("Segoe UI Semibold", 10.5F);
        public static readonly Font Mono = new Font("Consolas", 10.5F);
        public static readonly Font Small = new Font("Segoe UI", 9F);
        public static readonly Font H2 = new Font("Segoe UI Semibold", 13F);
        public static readonly Font Title = new Font("Segoe UI Semibold", 21F);
        public static readonly Font Brand = new Font("Segoe UI Black", 17F);
        public static readonly Font Value = new Font("Segoe UI Semibold", 15F);
        public static readonly Font Nav = new Font("Segoe UI", 11.5F);
        public static readonly Font CardTitle = new Font("Segoe UI Semibold", 12.5F);

        public static int S(float v) { return (int)Math.Round(v * Scale); }

        static StringFormat Format(StringAlignment align, bool ellipsis)
        {
            StringFormat f = new StringFormat(StringFormat.GenericTypographic);
            f.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
            f.Alignment = align;
            f.LineAlignment = StringAlignment.Center;
            f.Trimming = ellipsis ? StringTrimming.EllipsisCharacter : StringTrimming.None;
            return f;
        }

        // One line of text, vertically centred in the rectangle.
        public static void DrawText(Graphics g, string text, Font font, Color color, RectangleF r, StringAlignment align, bool ellipsis)
        {
            if (string.IsNullOrEmpty(text) || r.Width <= 0 || r.Height <= 0) return;
            // Grid fitting gives crisp monospaced text but breaks the spacing of a normal font.
            g.TextRenderingHint = font == Mono ? TextRenderingHint.ClearTypeGridFit : TextRenderingHint.AntiAlias;
            using (StringFormat f = Format(align, ellipsis))
            using (SolidBrush b = new SolidBrush(color))
                g.DrawString(text, font, b, r, f);
        }

        public static SizeF Measure(Graphics g, string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return new SizeF(0, font.GetHeight(g));
            using (StringFormat f = Format(StringAlignment.Near, false))
                return g.MeasureString(text, font, new PointF(0, 0), f);
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            GraphicsPath p = new GraphicsPath();
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void GlowBorder(Graphics g, GraphicsPath path, Color color, bool glow)
        {
            GlowBorder(g, path, color, glow ? 1f : 0f);
        }

        // Glowing border of a given strength (0 — no glow, 1 — full): for smooth hover.
        public static void GlowBorder(Graphics g, GraphicsPath path, Color color, float glow)
        {
            if (glow > 0.01f)
            {
                float[] widths = { 7f, 4f };
                int[] alphas = { 28, 60 };
                for (int i = 0; i < widths.Length; i++)
                    using (Pen p = new Pen(Color.FromArgb((int)(alphas[i] * Math.Min(1f, glow)), color), widths[i] * Scale))
                    {
                        p.LineJoin = LineJoin.Round;
                        g.DrawPath(p, path);
                    }
            }
            using (Pen p = new Pen(color, Math.Max(1f, 1.3f * Scale)))
                g.DrawPath(p, path);
        }

        public static Color Lerp(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // Translucent panel with a glowing border.
        public static void Panel(Graphics g, Rectangle r, int alpha)
        {
            using (GraphicsPath path = Round(r, 12 * Scale))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Math.Min(255, alpha + PanelAlphaAdd), PanelFill)))
                    g.FillPath(b, path);
                GlowBorder(g, path, Accent, true);
            }
        }

        public static void DrawGlyph(Graphics g, Glyph kind, RectangleF r, Color color)
        {
            if (kind == Glyph.None) return;
            float w = r.Width, x = r.X, y = r.Y, cx = x + w / 2, cy = y + w / 2;
            float t = Math.Max(1.4f, w / 9f);
            using (SolidBrush b = new SolidBrush(color))
            using (Pen p = new Pen(color, t))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                switch (kind)
                {
                    case Glyph.Play:
                        g.FillPolygon(b, new PointF[] {
                            new PointF(x + w * 0.24f, y + w * 0.12f), new PointF(x + w * 0.90f, cy), new PointF(x + w * 0.24f, y + w * 0.88f) });
                        break;
                    case Glyph.Stop:
                        using (GraphicsPath sq = Round(new RectangleF(x + w * 0.16f, y + w * 0.16f, w * 0.68f, w * 0.68f), w * 0.1f))
                            g.FillPath(b, sq);
                        break;
                    case Glyph.Restart:
                        Arrow(g, p, b, cx, cy, w * 0.36f, 200, 130);
                        Arrow(g, p, b, cx, cy, w * 0.36f, 20, 130);
                        break;
                    case Glyph.Backup:
                        Arrow(g, p, b, cx, cy, w * 0.36f, 300, -285);
                        break;
                    case Glyph.Players:
                        g.FillEllipse(b, x + w * 0.50f, y + w * 0.14f, w * 0.30f, w * 0.30f);
                        g.FillPie(b, x + w * 0.40f, y + w * 0.50f, w * 0.56f, w * 0.66f, 180, 180);
                        g.FillEllipse(b, x + w * 0.10f, y + w * 0.08f, w * 0.36f, w * 0.36f);
                        g.FillPie(b, x - w * 0.02f, y + w * 0.50f, w * 0.62f, w * 0.72f, 180, 180);
                        break;
                    case Glyph.Wifi:
                        for (int i = 0; i < 3; i++)
                        {
                            float rad = w * (0.20f + 0.16f * i);
                            g.DrawArc(p, cx - rad, y + w * 0.80f - rad, rad * 2, rad * 2, 225, 90);
                        }
                        g.FillEllipse(b, cx - w * 0.07f, y + w * 0.74f, w * 0.14f, w * 0.14f);
                        break;
                    case Glyph.Gear:
                        using (GraphicsPath gear = new GraphicsPath(FillMode.Alternate))
                        {
                            PointF[] pts = new PointF[32];
                            for (int i = 0; i < 32; i++)
                            {
                                bool tooth = (i % 4) < 2;
                                double a = (i - 0.5) * Math.PI / 16;
                                float rad = w * (tooth ? 0.46f : 0.34f);
                                pts[i] = new PointF(cx + (float)Math.Cos(a) * rad, cy + (float)Math.Sin(a) * rad);
                            }
                            gear.AddPolygon(pts);
                            gear.AddEllipse(cx - w * 0.14f, cy - w * 0.14f, w * 0.28f, w * 0.28f);
                            g.FillPath(b, gear);
                        }
                        break;
                    case Glyph.Copy:
                        using (GraphicsPath back = Round(new RectangleF(x + w * 0.14f, y + w * 0.10f, w * 0.50f, w * 0.60f), w * 0.07f))
                            g.DrawPath(p, back);
                        using (GraphicsPath front = Round(new RectangleF(x + w * 0.36f, y + w * 0.30f, w * 0.50f, w * 0.60f), w * 0.07f))
                            g.FillPath(b, front);
                        break;
                    case Glyph.External:
                        g.DrawLines(p, new PointF[] {
                            new PointF(x + w * 0.46f, y + w * 0.20f), new PointF(x + w * 0.16f, y + w * 0.20f),
                            new PointF(x + w * 0.16f, y + w * 0.84f), new PointF(x + w * 0.80f, y + w * 0.84f),
                            new PointF(x + w * 0.80f, y + w * 0.54f) });
                        g.DrawLine(p, x + w * 0.44f, y + w * 0.56f, x + w * 0.86f, y + w * 0.14f);
                        g.DrawLines(p, new PointF[] {
                            new PointF(x + w * 0.60f, y + w * 0.14f), new PointF(x + w * 0.86f, y + w * 0.14f), new PointF(x + w * 0.86f, y + w * 0.40f) });
                        break;
                    case Glyph.Folder:
                        g.FillPolygon(b, new PointF[] {
                            new PointF(x + w * 0.06f, y + w * 0.20f), new PointF(x + w * 0.40f, y + w * 0.20f),
                            new PointF(x + w * 0.50f, y + w * 0.32f), new PointF(x + w * 0.90f, y + w * 0.32f),
                            new PointF(x + w * 0.90f, y + w * 0.44f), new PointF(x + w * 0.06f, y + w * 0.44f) });
                        g.FillPolygon(b, new PointF[] {
                            new PointF(x + w * 0.14f, y + w * 0.50f), new PointF(x + w * 0.98f, y + w * 0.50f),
                            new PointF(x + w * 0.86f, y + w * 0.84f), new PointF(x + w * 0.06f, y + w * 0.84f),
                            new PointF(x + w * 0.06f, y + w * 0.50f) });
                        break;
                    case Glyph.Puzzle:
                        g.FillRectangle(b, x + w * 0.12f, y + w * 0.34f, w * 0.54f, w * 0.54f);
                        g.FillEllipse(b, x + w * 0.27f, y + w * 0.12f, w * 0.26f, w * 0.26f);
                        g.FillEllipse(b, x + w * 0.60f, y + w * 0.48f, w * 0.26f, w * 0.26f);
                        break;
                    case Glyph.Home:
                        g.FillPolygon(b, new PointF[] {
                            new PointF(cx, y + w * 0.10f), new PointF(x + w * 0.94f, y + w * 0.50f), new PointF(x + w * 0.82f, y + w * 0.50f),
                            new PointF(x + w * 0.82f, y + w * 0.90f), new PointF(x + w * 0.60f, y + w * 0.90f), new PointF(x + w * 0.60f, y + w * 0.64f),
                            new PointF(x + w * 0.40f, y + w * 0.64f), new PointF(x + w * 0.40f, y + w * 0.90f), new PointF(x + w * 0.18f, y + w * 0.90f),
                            new PointF(x + w * 0.18f, y + w * 0.50f), new PointF(x + w * 0.06f, y + w * 0.50f) });
                        break;
                    case Glyph.Servers:
                        for (int i = 0; i < 3; i++)
                        {
                            RectangleF rr = new RectangleF(x + w * 0.08f, y + w * (0.10f + i * 0.29f), w * 0.84f, w * 0.22f);
                            using (GraphicsPath sp = Round(rr, w * 0.05f)) g.FillPath(b, sp);
                            using (SolidBrush hole = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                            {
                                g.FillEllipse(hole, rr.X + w * 0.10f, rr.Y + w * 0.07f, w * 0.08f, w * 0.08f);
                                g.FillRectangle(hole, rr.X + w * 0.36f, rr.Y + w * 0.09f, w * 0.36f, w * 0.04f);
                            }
                        }
                        break;
                    case Glyph.Edit:
                        g.DrawLine(p, x + w * 0.22f, y + w * 0.78f, x + w * 0.74f, y + w * 0.26f);
                        g.FillPolygon(b, new PointF[] { new PointF(x + w * 0.12f, y + w * 0.88f), new PointF(x + w * 0.16f, y + w * 0.66f), new PointF(x + w * 0.34f, y + w * 0.84f) });
                        g.DrawLine(p, x + w * 0.66f, y + w * 0.18f, x + w * 0.82f, y + w * 0.34f);
                        break;
                    case Glyph.Dots:
                        for (int i = 0; i < 3; i++) g.FillEllipse(b, cx - w * 0.08f, y + w * (0.12f + i * 0.30f), w * 0.16f, w * 0.16f);
                        break;
                    case Glyph.Download:
                        g.DrawLine(p, cx, y + w * 0.10f, cx, y + w * 0.62f);
                        g.DrawLines(p, new PointF[] { new PointF(x + w * 0.28f, y + w * 0.42f), new PointF(cx, y + w * 0.66f), new PointF(x + w * 0.72f, y + w * 0.42f) });
                        g.DrawLines(p, new PointF[] { new PointF(x + w * 0.12f, y + w * 0.66f), new PointF(x + w * 0.12f, y + w * 0.88f), new PointF(x + w * 0.88f, y + w * 0.88f), new PointF(x + w * 0.88f, y + w * 0.66f) });
                        break;
                    case Glyph.Heart:
                        g.FillEllipse(b, x + w * 0.08f, y + w * 0.16f, w * 0.46f, w * 0.44f);
                        g.FillEllipse(b, x + w * 0.46f, y + w * 0.16f, w * 0.46f, w * 0.44f);
                        g.FillPolygon(b, new PointF[] { new PointF(x + w * 0.10f, y + w * 0.46f), new PointF(x + w * 0.90f, y + w * 0.46f), new PointF(cx, y + w * 0.90f) });
                        break;
                    case Glyph.Search:
                        g.DrawEllipse(p, x + w * 0.12f, y + w * 0.12f, w * 0.52f, w * 0.52f);
                        g.DrawLine(p, x + w * 0.58f, y + w * 0.58f, x + w * 0.88f, y + w * 0.88f);
                        break;
                    case Glyph.Trash:
                        g.DrawLine(p, x + w * 0.14f, y + w * 0.24f, x + w * 0.86f, y + w * 0.24f);
                        g.DrawLine(p, x + w * 0.38f, y + w * 0.12f, x + w * 0.62f, y + w * 0.12f);
                        g.FillPolygon(b, new PointF[] { new PointF(x + w * 0.22f, y + w * 0.32f), new PointF(x + w * 0.78f, y + w * 0.32f),
                            new PointF(x + w * 0.72f, y + w * 0.90f), new PointF(x + w * 0.28f, y + w * 0.90f) });
                        break;
                    case Glyph.Console:
                        using (GraphicsPath cp = Round(new RectangleF(x + w * 0.06f, y + w * 0.14f, w * 0.88f, w * 0.72f), w * 0.08f)) g.DrawPath(p, cp);
                        g.DrawLines(p, new PointF[] { new PointF(x + w * 0.24f, y + w * 0.36f), new PointF(x + w * 0.40f, y + w * 0.50f), new PointF(x + w * 0.24f, y + w * 0.64f) });
                        g.DrawLine(p, x + w * 0.48f, y + w * 0.66f, x + w * 0.74f, y + w * 0.66f);
                        break;
                    case Glyph.File:
                        g.FillPolygon(b, new PointF[] { new PointF(x + w * 0.20f, y + w * 0.08f), new PointF(x + w * 0.60f, y + w * 0.08f),
                            new PointF(x + w * 0.82f, y + w * 0.30f), new PointF(x + w * 0.82f, y + w * 0.92f), new PointF(x + w * 0.20f, y + w * 0.92f) });
                        using (SolidBrush cut = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                        {
                            g.FillRectangle(cut, x + w * 0.32f, y + w * 0.50f, w * 0.38f, w * 0.06f);
                            g.FillRectangle(cut, x + w * 0.32f, y + w * 0.66f, w * 0.38f, w * 0.06f);
                        }
                        break;
                    case Glyph.Chip:
                        g.FillRectangle(b, x + w * 0.24f, y + w * 0.24f, w * 0.52f, w * 0.52f);
                        for (int i = 0; i < 3; i++)
                        {
                            float o = w * (0.32f + i * 0.16f);
                            g.DrawLine(p, x + o, y + w * 0.06f, x + o, y + w * 0.22f);
                            g.DrawLine(p, x + o, y + w * 0.78f, x + o, y + w * 0.94f);
                            g.DrawLine(p, x + w * 0.06f, y + o, x + w * 0.22f, y + o);
                            g.DrawLine(p, x + w * 0.78f, y + o, x + w * 0.94f, y + o);
                        }
                        break;
                    case Glyph.Bars:
                        g.FillRectangle(b, x + w * 0.10f, y + w * 0.58f, w * 0.20f, w * 0.32f);
                        g.FillRectangle(b, x + w * 0.40f, y + w * 0.36f, w * 0.20f, w * 0.54f);
                        g.FillRectangle(b, x + w * 0.70f, y + w * 0.12f, w * 0.20f, w * 0.78f);
                        break;
                    case Glyph.Chevron:
                        g.DrawLines(p, new PointF[] { new PointF(x + w * 0.22f, y + w * 0.38f), new PointF(cx, y + w * 0.64f), new PointF(x + w * 0.78f, y + w * 0.38f) });
                        break;
                    case Glyph.Left:
                        g.DrawLines(p, new PointF[] { new PointF(x + w * 0.62f, y + w * 0.20f), new PointF(x + w * 0.34f, cy), new PointF(x + w * 0.62f, y + w * 0.80f) });
                        break;
                    case Glyph.Right:
                        g.DrawLines(p, new PointF[] { new PointF(x + w * 0.38f, y + w * 0.20f), new PointF(x + w * 0.66f, cy), new PointF(x + w * 0.38f, y + w * 0.80f) });
                        break;
                    case Glyph.Pulse:
                        g.DrawLines(p, new PointF[] {
                            new PointF(x + w * 0.04f, cy), new PointF(x + w * 0.28f, cy), new PointF(x + w * 0.40f, y + w * 0.16f),
                            new PointF(x + w * 0.58f, y + w * 0.86f), new PointF(x + w * 0.70f, cy), new PointF(x + w * 0.96f, cy) });
                        break;
                    case Glyph.Clock:
                        g.DrawEllipse(p, x + w * 0.10f, y + w * 0.10f, w * 0.80f, w * 0.80f);
                        g.DrawLines(p, new PointF[] { new PointF(cx, y + w * 0.26f), new PointF(cx, cy), new PointF(x + w * 0.68f, y + w * 0.62f) });
                        break;
                    case Glyph.Plus:
                        g.DrawLine(p, cx, y + w * 0.18f, cx, y + w * 0.82f);
                        g.DrawLine(p, x + w * 0.18f, cy, x + w * 0.82f, cy);
                        break;
                    case Glyph.Send:
                        g.FillPolygon(b, new PointF[] {
                            new PointF(x + w * 0.06f, y + w * 0.46f), new PointF(x + w * 0.94f, y + w * 0.08f),
                            new PointF(x + w * 0.62f, y + w * 0.92f), new PointF(x + w * 0.46f, y + w * 0.58f) });
                        break;
                    case Glyph.Cube:
                        g.FillPolygon(b, new PointF[] {
                            new PointF(cx, y + w * 0.06f), new PointF(x + w * 0.92f, y + w * 0.28f),
                            new PointF(cx, y + w * 0.50f), new PointF(x + w * 0.08f, y + w * 0.28f) });
                        using (SolidBrush left = new SolidBrush(Color.FromArgb(color.A, color.R * 5 / 10, color.G * 5 / 10, color.B * 7 / 10)))
                            g.FillPolygon(left, new PointF[] {
                                new PointF(x + w * 0.08f, y + w * 0.34f), new PointF(cx - w * 0.03f, y + w * 0.56f),
                                new PointF(cx - w * 0.03f, y + w * 0.96f), new PointF(x + w * 0.08f, y + w * 0.74f) });
                        using (SolidBrush right = new SolidBrush(Color.FromArgb(color.A, color.R * 7 / 10, color.G * 7 / 10, color.B * 85 / 100)))
                            g.FillPolygon(right, new PointF[] {
                                new PointF(x + w * 0.92f, y + w * 0.34f), new PointF(cx + w * 0.03f, y + w * 0.56f),
                                new PointF(cx + w * 0.03f, y + w * 0.96f), new PointF(x + w * 0.92f, y + w * 0.74f) });
                        break;
                }
            }
        }

        // Arc with an arrowhead at the end (for the "restart" and "backup" glyphs).
        static void Arrow(Graphics g, Pen p, Brush b, float cx, float cy, float rad, float start, float sweep)
        {
            g.DrawArc(p, cx - rad, cy - rad, rad * 2, rad * 2, start, sweep);
            double a = (start + sweep) * Math.PI / 180;
            float ex = cx + (float)Math.Cos(a) * rad, ey = cy + (float)Math.Sin(a) * rad;
            double dir = a + (sweep > 0 ? Math.PI / 2 : -Math.PI / 2);
            float h = rad * 0.62f;
            PointF tip = new PointF(ex + (float)Math.Cos(dir) * h, ey + (float)Math.Sin(dir) * h);
            PointF l = new PointF(ex + (float)Math.Cos(a) * h * 0.75f, ey + (float)Math.Sin(a) * h * 0.75f);
            PointF r = new PointF(ex - (float)Math.Cos(a) * h * 0.75f, ey - (float)Math.Sin(a) * h * 0.75f);
            g.FillPolygon(b, new PointF[] { tip, l, r });
        }
    }

    // Pixel night landscape. Drawn at low resolution and stretched without smoothing.
    static class Art
    {
        public const int W = 480, H = 300;

        public static Bitmap Render(ThemeKind kind)
        {
            switch (kind)
            {
                case ThemeKind.Nether: return RenderNether();
                case ThemeKind.Overworld: return RenderOverworld();
                case ThemeKind.Deep: return RenderDeep();
                default: return RenderNight();
            }
        }

        static Graphics Begin(Bitmap bmp)
        {
            Graphics g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.None;
            return g;
        }

        // Stepped glow around a rectangle.
        static void Glow(Graphics g, Color c, int x, int y, int w, int h, int layers, int step, int alpha)
        {
            for (int k = layers; k >= 1; k--)
                Fill(g, Color.FromArgb(alpha, c), x - k * step, y - k * step, w + 2 * k * step, h + 2 * k * step);
        }

        static void Cloud(Graphics g, Random rnd, Color c, int minY, int rangeY, int minW, int rangeW)
        {
            int cx = rnd.Next(-30, W - 40), cy = minY + rnd.Next(rangeY), cw = minW + rnd.Next(rangeW);
            Fill(g, c, cx, cy, cw, 6);
            Fill(g, c, cx + 12, cy - 5, cw - 32, 5);
            Fill(g, c, cx + 20, cy + 6, cw - 44, 4);
        }

        // Steps, two columns and a wall with an opening — the shared frame of the "structure on the left" in every theme.
        static void Ruins(Graphics g, Random rnd, Color stone, Color stoneAlt)
        {
            for (int i = 0; i < 7; i++)
                Fill(g, i % 2 == 0 ? stone : stoneAlt, 24 + i * 7, 292 - i * 7, 170 - i * 7, 8);
            Fill(g, stone, 50, 162, 14, 88);
            Fill(g, stone, 146, 176, 14, 74);
            Fill(g, stoneAlt, 44, 154, 26, 9);
            Fill(g, stoneAlt, 140, 168, 26, 9);
            Fill(g, stone, 68, 178, 76, 72);
            for (int i = 0; i < 12; i++)
                Fill(g, stoneAlt, 70 + rnd.Next(11) * 6, 182 + rnd.Next(10) * 6, 6, 3);
        }

        // ---------- Nether: crimson haze, netherrack, lava, fortress, ghast, blaze, wither skeleton ----------
        static Bitmap RenderNether()
        {
            Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppRgb);
            Random rnd = new Random(9127);
            using (Graphics g = Begin(bmp))
            {
                for (int y = 0; y < H; y += 3)
                {
                    double t = Math.Pow(Math.Min(1.0, y / 225.0), 1.4);
                    Fill(g, Color.FromArgb((int)(22 + 150 * t), (int)(4 + 40 * t), (int)(6 + 14 * t)), 0, y, W, 3);
                }
                // netherrack ceiling with stalactites and glowstone
                for (int x = 0; x < W; x += 6)
                {
                    int d = 6 + rnd.Next(4) * 3 + (rnd.Next(6) == 0 ? 12 + rnd.Next(4) * 3 : 0);
                    Fill(g, Color.FromArgb(48, 9, 9), x, 0, 6, d);
                    Fill(g, Color.FromArgb(70, 14, 12), x, 0, 6, Math.Max(0, d - 6));
                }
                foreach (int gx0 in new int[] { 66, 178, 346, 436 })
                {
                    Glow(g, Color.FromArgb(255, 200, 90), gx0, 4, 12, 9, 3, 4, 16);
                    Fill(g, Color.FromArgb(232, 178, 86), gx0, 4, 12, 9);
                    Fill(g, Color.FromArgb(255, 236, 160), gx0 + 2, 6, 3, 3);
                    Fill(g, Color.FromArgb(255, 236, 160), gx0 + 7, 9, 3, 3);
                }
                // ash and sparks
                for (int i = 0; i < 150; i++)
                {
                    bool ember = rnd.Next(3) == 0;
                    Fill(g, ember ? Color.FromArgb(90 + rnd.Next(150), 255, 140 + rnd.Next(70), 60) : Color.FromArgb(60 + rnd.Next(90), 150, 120, 115),
                        rnd.Next(W), 24 + rnd.Next(160), 1 + rnd.Next(2), 1);
                }
                for (int i = 0; i < 9; i++) Cloud(g, rnd, Color.FromArgb(110, 70, 16, 12), 30, 110, 44, 70);

                Ghast(g, 262, 54);

                // lavafall on the right
                int lx = 404;
                Glow(g, Color.FromArgb(255, 120, 30), lx, 18, 8, 240, 4, 3, 14);
                for (int y = 18; y < 258; y += 3) Fill(g, Color.FromArgb(232, 96 + rnd.Next(60), 20), lx, y, 8, 3);
                for (int i = 0; i < 30; i++) Fill(g, Color.FromArgb(250, 206, 110), lx + rnd.Next(4) * 2, 18 + rnd.Next(80) * 3, 2, 3);

                Hills(g, rnd, 4, 182, 16, Color.FromArgb(106, 30, 26), 52, 0);
                Hills(g, rnd, 5, 214, 16, Color.FromArgb(70, 18, 16), 44, 1);

                // lava lake and the heat haze above it
                Fill(g, Color.FromArgb(46, 255, 140, 40), 180, 232, W - 180, 8);
                Fill(g, Color.FromArgb(70, 255, 140, 40), 180, 240, W - 180, 6);
                for (int y = 246; y < H; y += 3)
                {
                    double t = (y - 246) / 54.0;
                    Fill(g, Color.FromArgb((int)(226 - 40 * t), (int)(104 - 50 * t), (int)(22 - 14 * t)), 180, y, W - 180, 3);
                }
                for (int i = 0; i < 70; i++)
                    Fill(g, rnd.Next(3) == 0 ? Color.FromArgb(250, 210, 110) : Color.FromArgb(240, 150, 44), 180 + rnd.Next((W - 180) / 3) * 3, 249 + rnd.Next(17) * 3, 3 + rnd.Next(2) * 3, 2);
                // netherrack islands in the lava
                Color rack = Color.FromArgb(40, 9, 9), rackTop = Color.FromArgb(66, 16, 14);
                foreach (int ix in new int[] { 300, 372, 440 })
                {
                    int iw = 24 + rnd.Next(4) * 6;
                    Fill(g, rack, ix, 262, iw, 38);
                    Fill(g, rack, ix + 6, 256, iw - 12, 6);
                    Fill(g, rackTop, ix + 6, 256, iw - 12, 2);
                }

                // Nether fortress: steps, columns, wall, bridge
                Color brick = Color.FromArgb(34, 8, 12), brickAlt = Color.FromArgb(54, 14, 18), brickLit = Color.FromArgb(96, 34, 28);
                Ruins(g, rnd, brick, brickAlt);
                Fill(g, brick, 156, 196, 160, 8);
                Fill(g, brickAlt, 156, 196, 160, 2);
                foreach (int px in new int[] { 206, 256, 306 })
                {
                    Fill(g, brick, px, 204, 8, 60);
                    Fill(g, brickAlt, px - 2, 204, 12, 4);
                }
                for (int x = 160; x < 314; x += 10) Fill(g, brick, x, 188, 2, 8);
                Fill(g, brick, 160, 186, 154, 2);

                // portal in the wall
                int gx = 90, gy = 194, gw = 32, gh = 50;
                for (int k = 6; k >= 1; k--)
                    Fill(g, Color.FromArgb(14, 200, 80, 255), gx - k * 5, gy - k * 5, gw + k * 10, gh + k * 7);
                for (int y = 0; y < gh; y += 2)
                {
                    double t = y / (double)gh;
                    Fill(g, Color.FromArgb((int)(200 - 70 * t), (int)(90 - 50 * t), (int)(255 - 30 * t)), gx, gy + y, gw, 2);
                }
                for (int i = 0; i < 70; i++)
                    Fill(g, Color.FromArgb(110 + rnd.Next(130), 236, 190, 255), gx + rnd.Next(gw / 2) * 2, gy + rnd.Next(gh / 2) * 2, 2, 2);
                Color obsidian = Color.FromArgb(24, 10, 36), obsidianLit = Color.FromArgb(58, 28, 86);
                Fill(g, obsidian, gx - 5, gy - 5, gw + 10, 5);
                Fill(g, obsidian, gx - 5, gy, 5, gh);
                Fill(g, obsidian, gx + gw, gy, 5, gh);
                Fill(g, obsidianLit, gx - 5, gy - 5, gw + 10, 1);
                for (int i = 0; i < 6; i++)
                    Fill(g, Color.FromArgb(60 - i * 9, 255, 120, 60), gx - 3 - i * 4, gy + gh + i * 7, gw + 6 + i * 8, 7);
                Fill(g, brickLit, 44, 154, 26, 2);
                Fill(g, brickLit, 140, 168, 26, 2);

                Blaze(g, rnd, 214, 140);
                WitherSkeleton(g, 262, 196);

                // sparks above the lava
                for (int i = 0; i < 70; i++)
                {
                    int px = rnd.Next(W), py = 120 + rnd.Next(175), s = rnd.Next(4) == 0 ? 3 : 2;
                    Fill(g, Color.FromArgb(80 + rnd.Next(160), 255, 120 + rnd.Next(100), 40), px, py, s, s);
                }
            }
            return bmp;
        }

        static void Ghast(Graphics g, int x, int y)
        {
            int s = 36;
            Glow(g, Color.FromArgb(255, 220, 210), x, y, s, s, 4, 5, 10);
            Color body = Color.FromArgb(236, 234, 232), shade = Color.FromArgb(204, 200, 198), face = Color.FromArgb(86, 84, 84);
            for (int i = 0; i < 9; i++)
            {
                int len = 10 + (i * 7) % 15;
                Fill(g, i % 2 == 0 ? shade : body, x + 2 + i * 4, y + s, 2, len);
            }
            Fill(g, body, x, y, s, s);
            Fill(g, shade, x, y + s - 6, s, 6);
            Fill(g, Color.FromArgb(250, 250, 248), x, y, s, 3);
            Fill(g, face, x + 7, y + 12, 7, 3);
            Fill(g, face, x + 22, y + 12, 7, 3);
            Fill(g, Color.FromArgb(150, 146, 146), x + 9, y + 15, 3, 6);    // tears
            Fill(g, Color.FromArgb(150, 146, 146), x + 24, y + 15, 3, 6);
            Fill(g, face, x + 13, y + 23, 10, 5);
        }

        static void Blaze(Graphics g, Random rnd, int x, int y)
        {
            Glow(g, Color.FromArgb(255, 170, 40), x - 4, y - 4, 16, 30, 4, 4, 14);
            Color rod = Color.FromArgb(255, 178, 44), rodDark = Color.FromArgb(214, 120, 24);
            int[,] rods = { { -9, 4 }, { 15, 2 }, { -6, 14 }, { 12, 16 }, { 1, 22 }, { -11, 24 }, { 13, 28 } };
            for (int i = 0; i < rods.GetLength(0); i++)
                Fill(g, i % 2 == 0 ? rod : rodDark, x + rods[i, 0], y + rods[i, 1], 3, 9);
            Fill(g, Color.FromArgb(250, 206, 70), x, y, 9, 9);
            Fill(g, Color.FromArgb(214, 140, 30), x, y + 6, 9, 3);
            Fill(g, Color.FromArgb(40, 16, 6), x + 1, y + 3, 3, 2);
            Fill(g, Color.FromArgb(40, 16, 6), x + 5, y + 3, 3, 2);
            for (int i = 0; i < 12; i++)
                Fill(g, Color.FromArgb(120 + rnd.Next(120), 90, 80, 80), x - 10 + rnd.Next(30), y - 12 + rnd.Next(12), 2, 2);   // smoke
        }

        static void WitherSkeleton(Graphics g, int x, int floorY)
        {
            Color bone = Color.FromArgb(28, 28, 32), lit = Color.FromArgb(58, 58, 64);
            int top = floorY - 26;
            Fill(g, bone, x, top, 7, 7);                         // head
            Fill(g, Color.FromArgb(8, 8, 10), x + 1, top + 3, 2, 2);
            Fill(g, Color.FromArgb(8, 8, 10), x + 4, top + 3, 2, 2);
            Fill(g, lit, x, top, 7, 1);
            Fill(g, bone, x + 2, top + 7, 3, 9);                 // spine
            Fill(g, bone, x, top + 8, 7, 1);
            Fill(g, bone, x, top + 10, 7, 1);
            Fill(g, bone, x, top + 12, 7, 1);
            Fill(g, bone, x - 2, top + 8, 2, 9);                 // arms
            Fill(g, bone, x + 7, top + 8, 2, 8);
            Fill(g, bone, x + 1, top + 16, 2, 10);               // legs
            Fill(g, bone, x + 4, top + 16, 2, 10);
            Fill(g, Color.FromArgb(118, 118, 120), x + 9, top + 2, 1, 13);   // stone sword
            Fill(g, Color.FromArgb(84, 60, 40), x + 8, top + 14, 3, 1);
        }

        // ---------- Overworld: blue sky, sun, meadows, village, villagers ----------
        static Bitmap RenderOverworld()
        {
            Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppRgb);
            Random rnd = new Random(5501);
            using (Graphics g = Begin(bmp))
            {
                for (int y = 0; y < H; y += 3)
                {
                    double t = Math.Min(1.0, y / 220.0);
                    Fill(g, Color.FromArgb((int)(66 + 110 * t), (int)(136 + 84 * t), (int)(226 + 24 * t)), 0, y, W, 3);
                }
                // sun
                int sx = 262, sy = 44, ss = 36;
                for (int k = 4; k >= 1; k--)
                    Fill(g, Color.FromArgb(22, 255, 246, 190), sx - k * 6, sy - k * 6, ss + k * 12, ss + k * 12);
                Fill(g, Color.FromArgb(255, 236, 130), sx, sy, ss, ss);
                Fill(g, Color.FromArgb(255, 250, 200), sx + 6, sy + 6, ss - 12, ss - 12);
                // clouds
                for (int i = 0; i < 10; i++)
                {
                    int cx = rnd.Next(-30, W - 40), cy = 18 + rnd.Next(100), cw = 50 + rnd.Next(70);
                    Fill(g, Color.FromArgb(226, 234, 248), cx + 4, cy + 6, cw - 8, 5);
                    Fill(g, Color.FromArgb(252, 253, 255), cx, cy, cw, 7);
                    Fill(g, Color.FromArgb(252, 253, 255), cx + 12, cy - 6, cw - 30, 6);
                }
                // birds
                foreach (int bx in new int[] { 120, 136, 330 })
                {
                    int by = bx == 330 ? 96 : 70 + (bx - 120) / 2;
                    Fill(g, Color.FromArgb(50, 60, 80), bx, by, 3, 1);
                    Fill(g, Color.FromArgb(50, 60, 80), bx + 4, by, 3, 1);
                    Fill(g, Color.FromArgb(50, 60, 80), bx + 3, by + 1, 1, 1);
                }

                Hills(g, rnd, 4, 178, 16, Color.FromArgb(120, 174, 132), 46, 0);
                Hills(g, rnd, 5, 208, 16, Color.FromArgb(80, 152, 64), 40, 1);
                Hills(g, rnd, 6, 248, 14, Color.FromArgb(54, 126, 44), 58, 2);
                // flowers in the front meadow
                Color[] petals = { Color.FromArgb(226, 44, 44), Color.FromArgb(250, 222, 64), Color.FromArgb(96, 150, 240), Color.FromArgb(240, 240, 240) };
                for (int i = 0; i < 70; i++)
                {
                    int fx = rnd.Next(W / 2) * 2, fy = 268 + rnd.Next(15) * 2;
                    Fill(g, Color.FromArgb(40, 104, 34), fx, fy, 1, 3);
                    Fill(g, petals[rnd.Next(petals.Length)], fx - 1, fy - 2, 3, 2);
                }

                // village on the left: path, two houses, a well, villagers
                Color path = Color.FromArgb(150, 112, 70), pathDark = Color.FromArgb(124, 92, 56);
                for (int i = 0; i < 5; i++) Fill(g, i % 2 == 0 ? path : pathDark, 34 + i * 10, 286 - i * 4, 200 - i * 16, 5);
                House(g, rnd, 52, 198, 62, 56);
                House(g, rnd, 134, 212, 50, 44);
                Well(g, 196, 240);
                Villager(g, 120, 266);
                Villager(g, 226, 268);
            }
            return bmp;
        }

        static void House(Graphics g, Random rnd, int x, int y, int w, int h)
        {
            Color plank = Color.FromArgb(178, 136, 84), plankLine = Color.FromArgb(148, 108, 62), log = Color.FromArgb(106, 78, 46);
            Color cobble = Color.FromArgb(126, 126, 126), cobbleDark = Color.FromArgb(98, 98, 100), roof = Color.FromArgb(96, 62, 36), roofLit = Color.FromArgb(124, 84, 50);
            Fill(g, plank, x, y, w, h);
            for (int ly = y + 5; ly < y + h - 8; ly += 6) Fill(g, plankLine, x, ly, w, 1);
            Fill(g, cobble, x - 2, y + h - 8, w + 4, 8);
            for (int i = 0; i < 8; i++) Fill(g, cobbleDark, x - 2 + rnd.Next((w + 4) / 4) * 4, y + h - 8 + rnd.Next(2) * 4, 4, 3);
            Fill(g, log, x - 3, y, 5, h - 8);
            Fill(g, log, x + w - 2, y, 5, h - 8);
            Fill(g, log, x - 3, y, w + 6, 4);
            // windows and door
            int win = 11;
            Fill(g, log, x + 7, y + 12, win + 2, win + 2);
            Fill(g, Color.FromArgb(176, 218, 238), x + 8, y + 13, win, win);
            Fill(g, Color.FromArgb(226, 244, 252), x + 8, y + 13, 3, 3);
            Fill(g, Color.FromArgb(122, 86, 50), x + w - 20, y + h - 26, 12, 18);
            Fill(g, Color.FromArgb(96, 66, 38), x + w - 20, y + h - 26, 12, 2);
            Fill(g, Color.FromArgb(60, 44, 26), x + w - 11, y + h - 18, 2, 2);
            // stepped roof
            int layers = 6;
            for (int i = 0; i < layers; i++)
            {
                int inset = i * (w + 12) / (layers * 2 + 1);
                Fill(g, i % 2 == 0 ? roof : roofLit, x - 6 + inset, y - 5 - i * 5, w + 12 - inset * 2, 5);
            }
        }

        static void Well(Graphics g, int x, int y)
        {
            Color cobble = Color.FromArgb(126, 126, 126), cobbleDark = Color.FromArgb(98, 98, 100), log = Color.FromArgb(106, 78, 46);
            Fill(g, cobble, x, y, 22, 14);
            Fill(g, cobbleDark, x + 4, y + 6, 4, 3);
            Fill(g, cobbleDark, x + 14, y + 9, 4, 3);
            Fill(g, Color.FromArgb(58, 118, 222), x + 3, y, 16, 3);
            Fill(g, log, x + 1, y - 18, 2, 18);
            Fill(g, log, x + 19, y - 18, 2, 18);
            Fill(g, Color.FromArgb(96, 62, 36), x - 2, y - 22, 26, 4);
        }

        static void Villager(Graphics g, int x, int floorY)
        {
            Color robe = Color.FromArgb(118, 80, 50), robeDark = Color.FromArgb(94, 62, 38), skin = Color.FromArgb(196, 148, 116);
            int top = floorY - 24;
            Fill(g, skin, x, top, 7, 8);                            // head
            Fill(g, Color.FromArgb(70, 50, 36), x, top + 2, 7, 1);  // brow
            Fill(g, Color.FromArgb(40, 110, 50), x + 1, top + 3, 1, 1);
            Fill(g, Color.FromArgb(40, 110, 50), x + 5, top + 3, 1, 1);
            Fill(g, Color.FromArgb(172, 122, 94), x + 3, top + 4, 2, 4);   // nose
            Fill(g, robe, x, top + 8, 7, 16);
            Fill(g, robeDark, x - 1, top + 11, 9, 3);               // folded arms
            Fill(g, robeDark, x + 3, top + 16, 1, 8);
        }

        // ---------- Deep Dark: gloom, deepslate, ancient city with its portal, warden, sculk ----------
        static Bitmap RenderDeep()
        {
            Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppRgb);
            Random rnd = new Random(7719);
            using (Graphics g = Begin(bmp))
            {
                for (int y = 0; y < H; y += 3)
                {
                    double t = Math.Pow(Math.Min(1.0, y / 230.0), 1.6);
                    Fill(g, Color.FromArgb((int)(2 + 10 * t), (int)(5 + 34 * t), (int)(12 + 50 * t)), 0, y, W, 3);
                }
                // deepslate ceiling
                for (int x = 0; x < W; x += 6)
                {
                    int d = 6 + rnd.Next(4) * 3 + (rnd.Next(6) == 0 ? 14 + rnd.Next(4) * 3 : 0);
                    Fill(g, Color.FromArgb(12, 14, 20), x, 0, 6, d);
                    Fill(g, Color.FromArgb(20, 23, 31), x, 0, 6, Math.Max(0, d - 6));
                }
                // glimmering sculk veins in the dark
                for (int i = 0; i < 120; i++)
                    Fill(g, Color.FromArgb(40 + rnd.Next(140), 40, 210, 230), rnd.Next(W), 20 + rnd.Next(150), 1, 1);
                for (int i = 0; i < 8; i++) Cloud(g, rnd, Color.FromArgb(90, 10, 34, 50), 34, 110, 44, 70);

                // soul lantern on a chain instead of the moon
                int lx = 272, ly = 58;
                for (int y = 0; y < ly; y += 4) Fill(g, Color.FromArgb(44, 48, 58), lx + 6, y, 2, 3);
                for (int k = 5; k >= 1; k--)
                    Fill(g, Color.FromArgb(12, 80, 210, 255), lx - k * 6, ly - k * 6, 14 + k * 12, 18 + k * 12);
                Fill(g, Color.FromArgb(30, 34, 44), lx, ly, 14, 18);
                Fill(g, Color.FromArgb(90, 214, 255), lx + 3, ly + 4, 8, 10);
                Fill(g, Color.FromArgb(196, 244, 255), lx + 5, ly + 7, 4, 4);
                Fill(g, Color.FromArgb(44, 48, 58), lx - 1, ly, 16, 3);

                Hills(g, rnd, 4, 182, 16, Color.FromArgb(22, 36, 52), 100000, 0);
                Hills(g, rnd, 5, 212, 16, Color.FromArgb(14, 24, 38), 100000, 0);
                Hills(g, rnd, 6, 250, 12, Color.FromArgb(7, 12, 22), 100000, 0);

                // sculk along the bottom (raised so it shows above the input field)
                for (int x = 0; x < W; x += 3)
                {
                    int top = 254 + rnd.Next(5) * 3;
                    Fill(g, Color.FromArgb(8, 42, 54), x, top, 3, H - top);
                    if (rnd.Next(4) == 0) Fill(g, Color.FromArgb(40, 214, 232), x, top + rnd.Next(8) * 3, 2, 2);
                }
                foreach (int sx in new int[] { 196, 300, 352, 430 })     // sculk sensors
                {
                    Fill(g, Color.FromArgb(12, 60, 72), sx, 250, 10, 7);
                    for (int i = 0; i < 3; i++)
                    {
                        Fill(g, Color.FromArgb(40, 60, 214, 232), sx + 1 + i * 4 - 2, 238, 6, 12);
                        Fill(g, Color.FromArgb(60, 224, 240), sx + 1 + i * 4, 242, 1, 8);
                    }
                }
                // sculk veins on the far slopes
                for (int i = 0; i < 40; i++)
                    Fill(g, Color.FromArgb(60 + rnd.Next(120), 40, 200, 225), rnd.Next(W / 3) * 3, 196 + rnd.Next(18) * 3, 3, 1);

                // the ancient city and its portal
                Color slate = Color.FromArgb(22, 25, 33), slateAlt = Color.FromArgb(34, 38, 48), slateLit = Color.FromArgb(56, 92, 110);
                for (int i = 0; i < 7; i++)
                    Fill(g, i % 2 == 0 ? slate : slateAlt, 24 + i * 7, 292 - i * 7, 170 - i * 7, 8);
                AncientPortal(g, rnd, 46, 250, 4);
                Warden(g, 236, 256);
                SoulFire(g, rnd, 30, 286);
                SoulFire(g, rnd, 176, 286);

                for (int i = 0; i < 80; i++)
                {
                    int px = rnd.Next(W), py = 90 + rnd.Next(205), s = rnd.Next(4) == 0 ? 3 : 2;
                    Fill(g, Color.FromArgb(70 + rnd.Next(160), 50 + rnd.Next(60), 210 + rnd.Next(40), 240), px, py, s, s);
                }
            }
            return bmp;
        }

        static void SoulFire(Graphics g, Random rnd, int x, int floorY)
        {
            Fill(g, Color.FromArgb(34, 38, 48), x, floorY - 12, 4, 12);
            Glow(g, Color.FromArgb(80, 200, 255), x - 1, floorY - 18, 6, 6, 3, 3, 18);
            Fill(g, Color.FromArgb(70, 190, 250), x - 1, floorY - 18, 6, 6);
            Fill(g, Color.FromArgb(190, 242, 255), x + 1, floorY - 17, 2, 3);
        }

        // Ancient city portal: a warden-head silhouette of deepslate bricks, the opening framed with
        // reinforced deepslate, the masonry overgrown with sculk from below. A 38×26 grid of b-pixel blocks.
        static void AncientPortal(Graphics g, Random rnd, int x0, int baseY, int b)
        {
            const int cols = 38, rows = 26;
            int top = baseY - rows * b;
            int[,] map = new int[cols, rows];   // 0 empty, 1 brick, 2 reinforced deepslate, 3 opening
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    int m = 0;
                    if (r <= 3 && ((c >= 4 && c <= 7) || (c >= 30 && c <= 33))) m = 1;                       // "ears"
                    if (r >= 2 && r <= 3 && ((c >= 3 && c <= 8) || (c >= 29 && c <= 34))) m = 1;
                    if (r >= 4 && r <= 6 && c >= 3 && c <= 34) m = 1;                                         // top beam
                    if (r >= 7)
                    {
                        int outer = r >= 19 ? 0 : r >= 13 ? 1 : 3;                                            // "shoulder" ledges
                        if ((c >= outer && c <= 9) || (c >= 28 && c <= cols - 1 - outer)) m = 1;
                    }
                    if ((r >= 6 && (c == 9 || c == 28)) || ((r == 6 || r == 25) && c >= 9 && c <= 28)) m = 2;
                    if (r >= 7 && r <= 24 && c >= 10 && c <= 27) m = 3;
                    map[c, r] = m;
                }

            int ox = x0 + 10 * b, oy = top + 7 * b, ow = 18 * b, oh = 18 * b;
            Color cyan = Color.FromArgb(46, 222, 236);
            // dark opening with a teal haze that thickens towards the bottom
            for (int y = 0; y < oh; y += 2)
            {
                double t = y / (double)oh;
                Fill(g, Color.FromArgb((int)(3 + 6 * t), (int)(7 + 16 * t), (int)(13 + 22 * t)), ox, oy + y, ow, 2);
            }
            for (int y = oh / 4; y < oh; y += 2)
            {
                double t = (y - oh / 4) / (double)(oh * 3 / 4);
                Fill(g, Color.FromArgb((int)(8 + 70 * t * t), 40, 200, 230), ox, oy + y, ow, 2);
            }
            for (int i = 0; i < 45; i++)
                Fill(g, Color.FromArgb(90 + rnd.Next(150), 90, 230, 245), ox + rnd.Next(ow / 2) * 2, oy + oh / 3 + rnd.Next(oh / 3) * 2, 2, 2);

            Color mortar = Color.FromArgb(14, 16, 22), lit = Color.FromArgb(62, 68, 84);
            Color pale = Color.FromArgb(116, 120, 112), paleLit = Color.FromArgb(150, 152, 140), core = Color.FromArgb(30, 32, 40);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    int m = map[c, r], px = x0 + c * b, py = top + r * b;
                    if (m == 1)
                    {
                        int j = rnd.Next(3) * 4;
                        Fill(g, Color.FromArgb(28 + j, 31 + j, 40 + j), px, py, b, b);
                        Fill(g, mortar, px, py + b - 1, b, 1);
                        Fill(g, mortar, px + (r % 2 == 0 ? 0 : b / 2), py, 1, b - 1);
                        if (r == 0 || map[c, r - 1] == 0) Fill(g, lit, px, py, b, 1);
                    }
                    else if (m == 2)
                    {
                        Fill(g, pale, px, py, b, b);
                        Fill(g, core, px + 1, py + 1, b - 2, b - 2);
                        if (b >= 5) Fill(g, Color.FromArgb(70, 74, 72), px + b / 2, py + 1, 1, b - 2);
                        Fill(g, paleLit, px, py, b, 1);
                    }
                }

            // sculk: denser at the base, sparser towards the top
            Color sk = Color.FromArgb(8, 46, 58), skLit = Color.FromArgb(12, 66, 80);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    if (map[c, r] != 1 && map[c, r] != 2) continue;
                    double chance = 0.85 - r / (double)rows * 1.05 + (map[c, r] == 2 ? 0.1 : 0);
                    if (rnd.NextDouble() >= chance) continue;
                    int px = x0 + c * b, py = top + r * b;
                    Fill(g, rnd.Next(3) == 0 ? skLit : sk, px, py, b, b);
                    if (rnd.Next(2) == 0) Fill(g, cyan, px + rnd.Next(b - 1), py + rnd.Next(b - 1), 1, 1);
                }
            // sculk shriekers on the "ears"
            Color bone = Color.FromArgb(222, 214, 196);
            foreach (int ec in new int[] { 4, 30 })
            {
                int sx = x0 + ec * b, sy = top - b, sw = 4 * b;
                Fill(g, Color.FromArgb(22, 58, 66), sx, sy, sw, b);
                Fill(g, Color.FromArgb(40, 200, 220), sx + b, sy + 1, sw - 2 * b, 1);
                Fill(g, bone, sx, sy - b, 2, b + 1);
                Fill(g, bone, sx + sw - 2, sy - b, 2, b + 1);
                Fill(g, bone, sx + b, sy - b / 2, 1, b / 2 + 1);
                Fill(g, bone, sx + sw - b - 1, sy - b / 2, 1, b / 2 + 1);
            }
            Glow(g, cyan, ox + ow / 2 - b, baseY - b, 2 * b, b, 3, b / 2 + 1, 14);   // catalyst at the base
            Fill(g, Color.FromArgb(200, 250, 255), ox + ow / 2 - 1, baseY - b + 1, 2, b - 2);

            // soul lanterns in the opening
            foreach (int lc in new int[] { 12, 25 })
            {
                int lx = x0 + lc * b, chain = 3 * b;
                for (int y = 0; y < chain; y += 3) Fill(g, Color.FromArgb(48, 52, 62), lx + 1, oy + y, 1, 2);
                int ly = oy + chain;
                Glow(g, Color.FromArgb(80, 210, 255), lx - 1, ly, 5, 6, 3, 2, 16);
                Fill(g, Color.FromArgb(34, 38, 48), lx - 1, ly, 5, 6);
                Fill(g, Color.FromArgb(100, 220, 255), lx, ly + 2, 3, 3);
                Fill(g, Color.FromArgb(48, 52, 62), lx - 2, ly, 7, 1);
            }
        }

        static void Warden(Graphics g, int x, int floorY)
        {
            Color body = Color.FromArgb(20, 62, 76), dark = Color.FromArgb(12, 42, 54), glow = Color.FromArgb(46, 222, 236);
            int top = floorY - 46;
            Glow(g, glow, x + 2, top + 16, 18, 14, 3, 4, 10);
            Fill(g, dark, x - 1, top + 8, 24, 3);
            Fill(g, body, x + 1, top, 20, 12);                      // head
            Fill(g, glow, x - 3, top - 7, 4, 9);                    // "horns"
            Fill(g, glow, x + 21, top - 7, 4, 9);
            Fill(g, Color.FromArgb(150, 250, 255), x - 2, top - 7, 2, 2);
            Fill(g, Color.FromArgb(150, 250, 255), x + 22, top - 7, 2, 2);
            Fill(g, body, x, top + 12, 22, 22);                     // body
            Fill(g, dark, x - 6, top + 13, 6, 22);                  // arms
            Fill(g, dark, x + 22, top + 13, 6, 22);
            Fill(g, glow, x + 6, top + 16, 3, 3);                   // souls in the chest
            Fill(g, glow, x + 13, top + 18, 3, 3);
            Fill(g, glow, x + 9, top + 23, 3, 3);
            Fill(g, Color.FromArgb(20, 110, 120), x + 4, top + 20, 14, 1);
            Fill(g, body, x + 2, top + 34, 7, 12);                  // legs
            Fill(g, body, x + 13, top + 34, 7, 12);
        }

        static Bitmap RenderNight()
        {
            Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppRgb);
            Random rnd = new Random(7341);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.None;
                g.PixelOffsetMode = PixelOffsetMode.None;

                // sky: from almost black to bright purple at the horizon, in 3-pixel steps
                for (int y = 0; y < H; y += 3)
                {
                    double t = Math.Pow(Math.Min(1.0, y / 215.0), 1.5);
                    Fill(g, Color.FromArgb((int)(10 + 96 * t), (int)(6 + 46 * t), (int)(30 + 160 * t)), 0, y, W, 3);
                }
                // stars
                for (int i = 0; i < 150; i++)
                    Fill(g, Color.FromArgb(70 + rnd.Next(180), 215, 195, 255), rnd.Next(W), rnd.Next(150), 1 + rnd.Next(2) / 1, 1);

                // moon: a square with a stepped glow and random spots
                int mx = 262, my = 66, ms = 36;
                for (int k = 4; k >= 1; k--)
                    Fill(g, Color.FromArgb(11, 200, 160, 255), mx - k * 5, my - k * 5, ms + k * 10, ms + k * 10);
                Fill(g, Color.FromArgb(212, 192, 255), mx, my, ms, ms);
                Fill(g, Color.FromArgb(234, 222, 255), mx, my, ms, 3);
                Fill(g, Color.FromArgb(234, 222, 255), mx, my, 3, ms);
                for (int i = 0; i < 11; i++)
                {
                    int s = 3 + rnd.Next(3) * 3;
                    Fill(g, Color.FromArgb(178, 150, 240), mx + 4 + rnd.Next((ms - s - 6) / 3) * 3, my + 4 + rnd.Next((ms - s - 6) / 3) * 3, s, s);
                }

                // blocky clouds
                for (int i = 0; i < 11; i++)
                {
                    int cx = rnd.Next(-30, W - 40), cy = 24 + rnd.Next(120), cw = 44 + rnd.Next(70);
                    Color cc = Color.FromArgb(130, 52, 28, 108);
                    Fill(g, cc, cx, cy, cw, 6);
                    Fill(g, cc, cx + 12, cy - 5, cw - 32, 5);
                    Fill(g, cc, cx + 20, cy + 6, cw - 44, 4);
                }

                // three layers of blocky hills with trees
                Hills(g, rnd, 4, 178, 16, Color.FromArgb(66, 32, 132), 46, 0);
                Hills(g, rnd, 5, 208, 16, Color.FromArgb(42, 19, 90), 40, 1);
                Hills(g, rnd, 6, 248, 14, Color.FromArgb(22, 10, 50), 58, 2);

                // ruins with a glowing gate (left)
                Color stone = Color.FromArgb(15, 7, 36), stoneAlt = Color.FromArgb(24, 12, 54), stoneLit = Color.FromArgb(58, 30, 112);
                for (int i = 0; i < 7; i++)                      // steps
                    Fill(g, i % 2 == 0 ? stone : stoneAlt, 24 + i * 7, 292 - i * 7, 170 - i * 7, 8);
                Fill(g, stone, 50, 162, 14, 88);                  // columns
                Fill(g, stone, 146, 176, 14, 74);
                Fill(g, stoneAlt, 44, 154, 26, 9);
                Fill(g, stoneAlt, 140, 168, 26, 9);
                Fill(g, stone, 68, 178, 76, 72);                  // wall
                for (int i = 0; i < 12; i++)                      // masonry
                    Fill(g, stoneAlt, 70 + rnd.Next(11) * 6, 182 + rnd.Next(10) * 6, 6, 3);
                int gx = 90, gy = 194, gw = 32, gh = 50;          // gate
                for (int k = 6; k >= 1; k--)
                    Fill(g, Color.FromArgb(15, 180, 100, 255), gx - k * 5, gy - k * 5, gw + k * 10, gh + k * 7);
                for (int y = 0; y < gh; y += 2)
                {
                    double t = y / (double)gh;
                    Fill(g, Color.FromArgb((int)(205 - 80 * t), (int)(140 - 80 * t), 255), gx, gy + y, gw, 2);
                }
                for (int i = 0; i < 70; i++)
                    Fill(g, Color.FromArgb(110 + rnd.Next(130), 240, 215, 255), gx + rnd.Next(gw / 2) * 2, gy + rnd.Next(gh / 2) * 2, 2, 2);
                Fill(g, stoneLit, gx - 5, gy - 5, gw + 10, 5);    // gate frame
                Fill(g, stoneLit, gx - 5, gy, 5, gh);
                Fill(g, stoneLit, gx + gw, gy, 5, gh);
                for (int i = 0; i < 6; i++)                       // light on the steps
                    Fill(g, Color.FromArgb(70 - i * 10, 180, 110, 255), gx - 3 - i * 4, gy + gh + i * 7, gw + 6 + i * 8, 7);

                // glowing particles
                for (int i = 0; i < 80; i++)
                {
                    int px = rnd.Next(W), py = 90 + rnd.Next(205), s = rnd.Next(4) == 0 ? 3 : 2;
                    Fill(g, Color.FromArgb(80 + rnd.Next(160), 200 + rnd.Next(40), 100, 255), px, py, s, s);
                }
            }
            return bmp;
        }

        static void Fill(Graphics g, Color c, int x, int y, int w, int h)
        {
            if (w <= 0 || h <= 0) return;
            using (SolidBrush b = new SolidBrush(c))
                g.FillRectangle(b, x, y, w, h);
        }

        static void Hills(Graphics g, Random rnd, int step, int baseY, int amp, Color c, int treeEvery, int treeSize)
        {
            int h = baseY, nextTree = rnd.Next(treeEvery);
            for (int x = 0; x < W; x += step)
            {
                h += (rnd.Next(3) - 1) * step;
                if (h < baseY - amp) h = baseY - amp;
                if (h > baseY + amp) h = baseY + amp;
                Fill(g, c, x, h, step, H - h);
                if (x >= nextTree)
                {
                    nextTree = x + treeEvery / 2 + rnd.Next(treeEvery);
                    int tw = 3 + treeSize * 2, th = 8 + treeSize * 9 + rnd.Next(8);
                    int cw = 12 + treeSize * 10, ch = 8 + treeSize * 6;
                    Fill(g, c, x, h - th, tw, th);
                    Fill(g, c, x + tw / 2 - cw / 2, h - th - ch + 4, cw, ch);
                    Fill(g, c, x + tw / 2 - cw / 2 + 4, h - th - ch - 2, cw - 8, 6);
                    Fill(g, c, x + tw / 2 - cw / 2 - 4, h - th - ch / 2 + 2, cw + 8, ch / 2);
                }
            }
        }
    }

    // The theme's logo: icon.png for purple night, logo-nether/overworld/deep.png for the others (embedded resources).
    static class Logo
    {
        static readonly Dictionary<ThemeKind, Bitmap> cache = new Dictionary<ThemeKind, Bitmap>();
        static readonly object sync = new object();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr handle);

        // Shared copy for the UI thread.
        public static Bitmap For(ThemeKind kind)
        {
            lock (sync)
            {
                Bitmap b;
                if (!cache.TryGetValue(kind, out b))
                {
                    b = Create(kind);
                    if (b != null) cache[kind] = b;
                }
                return b;
            }
        }

        static string Resource(ThemeKind kind)
        {
            switch (kind)
            {
                case ThemeKind.Nether: return "logo-nether.png";
                case ThemeKind.Overworld: return "logo-overworld.png";
                case ThemeKind.Deep: return "logo-deep.png";
                default: return "icon.png";
            }
        }

        // A private copy (e.g. for the splash on another thread). null — no such resource.
        public static Bitmap Create(ThemeKind kind)
        {
            try
            {
                using (System.IO.Stream s = typeof(Logo).Assembly.GetManifestResourceStream(Resource(kind)))
                {
                    if (s == null) return null;
                    using (Bitmap src = new Bitmap(s))
                        return src.Clone(new Rectangle(0, 0, src.Width, src.Height), PixelFormat.Format32bppArgb);
                }
            }
            catch { return null; }
        }

        // Window and taskbar icon from the theme logo (a private copy; the caller frees the old one).
        public static Icon WindowIcon(ThemeKind kind)
        {
            Bitmap logo = For(kind);
            if (logo == null) return null;
            using (Bitmap small = new Bitmap(64, 64, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(small))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(logo, 0, 0, 64, 64);
                }
                IntPtr h = small.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(h)) return (Icon)tmp.Clone();
                }
                finally { DestroyIcon(h); }
            }
        }
    }

    interface IAnimated
    {
        bool Step(float dt);   // advance the animation by dt seconds; false — everything has arrived, no more ticks needed
    }

    // Smooth control transitions: one shared ~60 fps timer that runs only while something is animating.
    // If "Show animations" is off in Windows, controls switch instantly.
    static class Anim
    {
        public static readonly bool Enabled = SystemInformation.UIEffectsEnabled;
        static readonly List<IAnimated> active = new List<IAnimated>();
        static Timer timer;
        static DateTime last;

        public static void Start(IAnimated a)
        {
            if (!active.Contains(a)) active.Add(a);
            if (timer == null)
            {
                timer = new Timer();
                timer.Interval = 15;
                timer.Tick += delegate { Tick(); };
            }
            if (!timer.Enabled)
            {
                last = DateTime.Now;
                timer.Start();
            }
        }

        static void Tick()
        {
            DateTime now = DateTime.Now;
            float dt = (float)Math.Min(0.1, (now - last).TotalSeconds);
            last = now;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                IAnimated a = active[i];
                Control c = a as Control;
                bool more = false;
                if (c == null || !c.IsDisposed)
                    try { more = a.Step(dt); } catch { more = false; }
                if (!more) active.RemoveAt(i);
            }
            if (active.Count == 0) timer.Stop();
        }

        // Moves a value linearly towards the target so that the whole 0→1 path takes duration seconds.
        public static float Approach(float v, float target, float dt, float duration)
        {
            if (!Enabled || duration <= 0) return target;
            float step = dt / duration;
            return v < target ? Math.Min(target, v + step) : Math.Max(target, v - step);
        }

        // Exponential approach (for movement: the menu highlight, the tab selection).
        public static float Follow(float v, float target, float dt, float speed)
        {
            if (!Enabled) return target;
            float k = 1f - (float)Math.Exp(-speed * dt);
            float n = v + (target - v) * k;
            return Math.Abs(target - n) < 0.002f ? target : n;
        }

        public static float EaseOut(float t) { t = Math.Max(0, Math.Min(1, t)); return 1 - (1 - t) * (1 - t) * (1 - t); }

        // With a slight overshoot past 1 (the checkmark "pops out").
        public static float EaseOutBack(float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * (float)Math.Pow(t - 1, 3) + c1 * (float)Math.Pow(t - 1, 2);
        }
    }

    // Base control: paints the piece of the window background under itself, so it looks transparent.
    class Skinned : Control
    {
        public Skinned()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected void PaintBackdrop(Graphics g)
        {
            IBackdropHost host = Parent as IBackdropHost;
            Bitmap b = host == null ? null : host.Backdrop;
            if (b != null)
                g.DrawImage(b, ClientRectangle, new Rectangle(Left, Top, Width, Height), GraphicsUnit.Pixel);
            else
                g.Clear(Parent != null ? Parent.BackColor : Theme.DialogBack);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }
    }

    // Button: on hover the highlight and glow fade in, on press the button sinks a little,
    // after a click a short neon flash spreads from the border.
    class NeonButton : Skinned, IAnimated
    {
        public Glyph Glyph;
        public bool Primary;
        bool hover, down;
        float hoverT, pressT, pulseT;

        public NeonButton(string text, Glyph glyph)
        {
            Glyph = glyph;
            Font = Theme.Ui;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PushButton;
            SetStyle(ControlStyles.Selectable, false);
            Text = text;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            AccessibleName = Text;
            base.OnTextChanged(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x00F5)   // BM_CLICK: a press without the mouse (accessibility, automation)
            {
                if (Enabled) OnClick(EventArgs.Empty);
                return;
            }
            base.WndProc(ref m);
        }

        void Kick() { Anim.Start(this); Step(0); }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Kick(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Kick(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Kick(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Kick(); base.OnMouseUp(e); }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled && Anim.Enabled) { pulseT = 1; Kick(); }
            base.OnClick(e);
        }

        public bool Step(float dt)
        {
            float h = hover && Enabled ? 1 : 0, p = down && Enabled ? 1 : 0;
            hoverT = Anim.Approach(hoverT, h, dt, 0.13f);
            pressT = Anim.Approach(pressT, p, dt, 0.06f);
            pulseT = Math.Max(0, pulseT - dt / 0.38f);
            Invalidate();
            return hoverT != h || pressT != p || pulseT > 0;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            float press = Anim.EaseOut(pressT), hv = Anim.EaseOut(hoverT);
            RectangleF r = new RectangleF(3 * s, 3 * s, Width - 6 * s - 1, Height - 6 * s - 1);
            r.Inflate(-1.5f * s * press, -1.5f * s * press);
            if (r.Width <= 2 || r.Height <= 2) return;

            Color top, bottom, border, fore;
            if (!Enabled)
            {
                top = Color.FromArgb(120, Theme.DisabledTop);
                bottom = Color.FromArgb(120, Theme.DisabledBottom);
                border = Theme.DisabledBorder;
                fore = Theme.DisabledText;
            }
            else if (Primary)
            {
                top = Color.FromArgb(235, Theme.PrimaryTop);
                bottom = Color.FromArgb(235, Theme.PrimaryBottom);
                border = Theme.AccentBright;
                fore = Color.White;
            }
            else
            {
                top = Color.FromArgb(190, Theme.ButtonTop);
                bottom = Color.FromArgb(190, Theme.ButtonBottom);
                border = Theme.Accent;
                fore = Theme.Text;
            }
            if (Enabled)
            {
                top = Theme.Lerp(top, Shade(top, 26), hv);
                bottom = Theme.Lerp(bottom, Shade(bottom, 26), hv);
                border = Theme.Lerp(border, Theme.AccentBright, hv);
                top = Theme.Lerp(top, Shade(top, -40), press);
                bottom = Theme.Lerp(bottom, Shade(bottom, -40), press);
            }

            using (GraphicsPath path = Theme.Round(r, 8 * s))
            {
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), top, bottom, 90f))
                    g.FillPath(b, path);
                Theme.GlowBorder(g, path, border, Enabled ? (Primary ? 1f : hv) : 0f);
            }
            if (pulseT > 0)
            {
                // flash after a click: the border spreads outwards and fades
                float t = Anim.EaseOut(1 - pulseT);
                RectangleF pr = RectangleF.Inflate(r, 2.6f * s * t, 2.6f * s * t);
                using (GraphicsPath pp = Theme.Round(pr, 8 * s + 2.6f * s * t))
                using (Pen pen = new Pen(Color.FromArgb((int)(200 * pulseT), Theme.AccentBright), (1.2f + 2.2f * pulseT) * s))
                    g.DrawPath(pen, pp);
            }

            float tw = Text.Length > 0 ? Theme.Measure(g, Text, Font).Width : 0;
            float icon = Glyph == Glyph.None ? 0 : Math.Min(20 * s, r.Height - 12 * s);
            float gap = (icon > 0 && tw > 0) ? 10 * s : 0;
            float x = (Width - (icon + gap + tw)) / 2f;
            if (icon > 0)
                Theme.DrawGlyph(g, Glyph, new RectangleF(x, (Height - icon) / 2f, icon, icon), Enabled ? (Primary ? Color.White : Theme.AccentBright) : fore);
            if (tw > 0)
                Theme.DrawText(g, Text, Font, fore, new RectangleF(x + icon + gap, 0, tw + 4 * s, Height), StringAlignment.Near, false);
        }

        static Color Shade(Color c, int d)
        {
            return Color.FromArgb(c.A, Clamp(c.R + d), Clamp(c.G + d), Clamp(c.B + d));
        }

        static int Clamp(int v) { return v < 0 ? 0 : (v > 255 ? 255 : v); }
    }

    // A label over the background; can show a coloured status dot on the left.
    class GlowLabel : Skinned
    {
        public bool Dot;
        public Color DotColor = Theme.Accent;
        public bool Wrap;   // multi-line text with word wrap

        public GlowLabel()
        {
            Font = Theme.Ui;
            ForeColor = Theme.Text;
            AccessibleRole = AccessibleRole.StaticText;
            SetStyle(ControlStyles.Selectable, false);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            AccessibleName = Text;
            base.OnTextChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            float s = Theme.Scale, x = 0;
            if (Dot)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float d = 14 * s, cy = Height / 2f;
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(60, DotColor)))
                    g.FillEllipse(halo, 0, cy - d / 2 - 3 * s, d + 6 * s, d + 6 * s);
                using (SolidBrush b = new SolidBrush(DotColor))
                    g.FillEllipse(b, 3 * s, cy - d / 2, d, d);
                x = d + 16 * s;
            }
            if (Wrap)
            {
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                using (SolidBrush b = new SolidBrush(ForeColor))
                    g.DrawString(Text, Font, b, new RectangleF(0, 0, Width, Height));
                return;
            }
            Theme.DrawText(g, Text, Font, ForeColor, new RectangleF(x, 0, Width - x, Height), StringAlignment.Near, true);
        }
    }

    // Single-line input field: typing, caret, selection, clipboard.
    class NeonTextBox : Skinned
    {
        int caret, anchor, scroll;
        bool caretOn;
        public string Placeholder;   // grey hint while the field is empty
        readonly Timer blink = new Timer();

        public NeonTextBox()
        {
            Font = Theme.Ui;
            ForeColor = Theme.Text;
            Cursor = Cursors.IBeam;
            AccessibleRole = AccessibleRole.Text;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            blink.Interval = 530;
            blink.Tick += delegate { caretOn = !caretOn; Invalidate(); };
        }

        float Pad { get { return 12 * Theme.Scale; } }

        public void Clear()
        {
            Text = "";
            caret = anchor = scroll = 0;
        }

        public void CaretToEnd()
        {
            caret = anchor = Text.Length;
            ShowCaret();
        }

        void ShowCaret()
        {
            caretOn = Focused;
            Invalidate();
        }

        void Normalize()
        {
            int n = Text.Length;
            caret = Math.Max(0, Math.Min(n, caret));
            anchor = Math.Max(0, Math.Min(n, anchor));
            scroll = Math.Max(0, Math.Min(caret, scroll));
        }

        float Offset(Graphics g, int index)
        {
            if (index <= scroll) return 0;
            return Theme.Measure(g, Text.Substring(scroll, index - scroll), Font).Width;
        }

        int IndexAt(int x)
        {
            Normalize();
            string text = Text;
            using (Graphics g = CreateGraphics())
            {
                float target = x - Pad, prev = 0;
                for (int i = scroll + 1; i <= text.Length; i++)
                {
                    float w = Theme.Measure(g, text.Substring(scroll, i - scroll), Font).Width;
                    if (target < (prev + w) / 2) return i - 1;
                    prev = w;
                }
            }
            return text.Length;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            using (GraphicsPath path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), 7 * s))
            {
                using (SolidBrush b = new SolidBrush(Theme.Field))
                    g.FillPath(b, path);
                Theme.GlowBorder(g, path, Focused ? Theme.Accent : Theme.FieldBorder, false);
            }

            Normalize();
            float avail = Width - Pad * 2;
            while (scroll < caret && Offset(g, caret) > avail) scroll++;

            g.SetClip(new RectangleF(Pad - 1, 2, avail + 2, Height - 4));
            string text = Text;
            if (anchor != caret)
            {
                float x1 = Offset(g, Math.Min(anchor, caret)), x2 = Offset(g, Math.Max(anchor, caret));
                using (SolidBrush sel = new SolidBrush(Color.FromArgb(150, Theme.Selection)))
                    g.FillRectangle(sel, Pad + x1, Height * 0.2f, x2 - x1, Height * 0.6f);
            }
            if (text.Length > scroll)
                Theme.DrawText(g, text.Substring(scroll), Font, ForeColor, new RectangleF(Pad, 0, 100000, Height), StringAlignment.Near, false);
            else if (text.Length == 0 && !Focused && !string.IsNullOrEmpty(Placeholder))
                Theme.DrawText(g, Placeholder, Font, Theme.Muted, new RectangleF(Pad, 0, avail, Height), StringAlignment.Near, true);
            if (Focused && caretOn)
            {
                float cx = Pad + Offset(g, caret);
                using (Pen p = new Pen(Theme.AccentBright, Math.Max(1f, 1.4f * s)))
                    g.DrawLine(p, cx, Height * 0.22f, cx, Height * 0.78f);
            }
            g.ResetClip();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            caretOn = true;
            blink.Start();
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            blink.Stop();
            caretOn = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button == MouseButtons.Left)
            {
                caret = anchor = IndexAt(e.X);
                ShowCaret();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                caret = IndexAt(e.X);
                ShowCaret();
            }
            base.OnMouseMove(e);
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            anchor = 0;
            caret = Text.Length;
            ShowCaret();
            base.OnDoubleClick(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down ||
                   k == Keys.Home || k == Keys.End || k == Keys.Enter || base.IsInputKey(keyData);
        }

        void DeleteSelection()
        {
            if (anchor == caret) return;
            int a = Math.Min(anchor, caret), b = Math.Max(anchor, caret);
            caret = anchor = a;
            Text = Text.Remove(a, b - a);
        }

        void Insert(string s)
        {
            if (s.Length == 0) return;
            Normalize();
            DeleteSelection();
            int at = caret;
            caret = anchor = at + s.Length;
            Text = Text.Insert(at, s);
        }

        string Selected
        {
            get
            {
                Normalize();
                int a = Math.Min(anchor, caret), b = Math.Max(anchor, caret);
                return Text.Substring(a, b - a);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || e.SuppressKeyPress) return;
            Normalize();
            bool handled = true;
            if (e.Control)
            {
                if (e.KeyCode == Keys.A) { anchor = 0; caret = Text.Length; }
                else if (e.KeyCode == Keys.C || e.KeyCode == Keys.X)
                {
                    string sel = Selected;
                    if (sel.Length > 0)
                    {
                        try { Clipboard.SetText(sel); } catch { }
                        if (e.KeyCode == Keys.X) DeleteSelection();
                    }
                }
                else if (e.KeyCode == Keys.V)
                {
                    try
                    {
                        if (Clipboard.ContainsText())
                            Insert(Clipboard.GetText().Replace("\r", "").Replace("\n", " ").Trim());
                    }
                    catch { }
                }
                else handled = false;
                if (handled) e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Left) { if (caret > 0) caret--; if (!e.Shift) anchor = caret; }
            else if (e.KeyCode == Keys.Right) { if (caret < Text.Length) caret++; if (!e.Shift) anchor = caret; }
            else if (e.KeyCode == Keys.Home) { caret = 0; if (!e.Shift) anchor = caret; }
            else if (e.KeyCode == Keys.End) { caret = Text.Length; if (!e.Shift) anchor = caret; }
            else if (e.KeyCode == Keys.Back)
            {
                if (anchor != caret) DeleteSelection();
                else if (caret > 0) { caret--; anchor = caret; Text = Text.Remove(caret, 1); }
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Delete)
            {
                if (anchor != caret) DeleteSelection();
                else if (caret < Text.Length) Text = Text.Remove(caret, 1);
            }
            else handled = false;
            if (handled)
            {
                e.Handled = true;
                ShowCaret();
            }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (e.Handled || char.IsControl(e.KeyChar)) return;
            Insert(e.KeyChar.ToString());
            ShowCaret();
            e.Handled = true;
        }
    }

    // Console: coloured lines over the background, wheel scrolling, line selection with the mouse, Ctrl+C.
    class ConsoleView : Skinned
    {
        struct Entry { public string Text; public Color Color; }
        struct Row { public int Entry, Start, Length; }       // a piece of the entry entries[Entry]
        struct Pos { public int Entry, Offset; }               // Entry — running entry number (first + index)

        const string Delims = " \t\n()[]{}<>'\"`,;|";

        readonly List<Entry> entries = new List<Entry>();
        readonly List<Row> rows = new List<Row>();
        int first;              // running number of entries[0]; grows when old entries are dropped
        int top, cols = 80, rowHeight = 16;
        float charWidth = 8;
        bool stick = true, draggingBar, selecting, hasSel;
        Pos anchor, caret;
        int clicks;
        DateTime lastClick = DateTime.MinValue;
        Point lastClickAt, dragAt;
        readonly Timer dragTimer = new Timer();

        public ConsoleView()
        {
            Font = Theme.Mono;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(L.T("Копировать выделенное", "Copy selection"), null, delegate { Copy(false); });
            menu.Items.Add(L.T("Копировать всё", "Copy all"), null, delegate { Copy(true); });
            ContextMenuStrip = menu;
            dragTimer.Interval = 50;
            dragTimer.Tick += delegate { DragTick(); };
        }

        int VisibleRows { get { return Math.Max(1, (Height - Theme.S(4)) / rowHeight); } }
        int MaxTop { get { return Math.Max(0, rows.Count - VisibleRows); } }
        int BarWidth { get { return Theme.S(8); } }
        int TextX { get { return Theme.S(6); } }

        public void AppendLine(string text, Color color)
        {
            if (entries.Count > 5000)
            {
                entries.RemoveRange(0, 1500);
                first += 1500;
                if (hasSel && Min(anchor, caret).Entry < first) hasSel = false;
                Rewrap();
            }
            Entry e = new Entry();
            e.Text = (text ?? "").Replace("\r", "").Replace("\t", "    ");
            e.Color = color;
            entries.Add(e);
            Wrap(entries.Count - 1);
            if (stick) top = MaxTop;
            Invalidate();
        }

        // After a theme change: old lines in the default colour are recoloured to the new theme's colour.
        public void ReplaceColor(Color from, Color to)
        {
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].Color.ToArgb() == from.ToArgb())
                {
                    Entry e = entries[i];
                    e.Color = to;
                    entries[i] = e;
                }
            Invalidate();
        }

        public void Clear()
        {
            first += entries.Count;
            entries.Clear();
            rows.Clear();
            top = 0;
            hasSel = false;
            Invalidate();
        }

        void Wrap(int index)
        {
            string t = entries[index].Text;
            int start = 0;
            while (true)
            {
                int nl = t.IndexOf('\n', start);
                int end = nl < 0 ? t.Length : nl;
                if (end == start) AddRow(index, start, 0);
                else
                    for (int i = start; i < end; i += cols)
                        AddRow(index, i, Math.Min(cols, end - i));
                if (nl < 0) break;
                start = nl + 1;
            }
        }

        void AddRow(int entry, int start, int length)
        {
            Row r = new Row();
            r.Entry = entry;
            r.Start = start;
            r.Length = length;
            rows.Add(r);
        }

        void Rewrap()
        {
            rows.Clear();
            for (int i = 0; i < entries.Count; i++) Wrap(i);
            top = stick ? MaxTop : Math.Min(top, MaxTop);
        }

        static int Cmp(Pos a, Pos b) { return a.Entry != b.Entry ? a.Entry.CompareTo(b.Entry) : a.Offset.CompareTo(b.Offset); }
        static Pos Min(Pos a, Pos b) { return Cmp(a, b) <= 0 ? a : b; }
        static Pos Max(Pos a, Pos b) { return Cmp(a, b) >= 0 ? a : b; }

        static Pos MakePos(int entry, int offset)
        {
            Pos p = new Pos();
            p.Entry = entry;
            p.Offset = offset;
            return p;
        }

        bool HasSelection { get { return hasSel && Cmp(anchor, caret) != 0; } }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width <= 0 || Height <= 0) return;
            using (Graphics g = CreateGraphics())
            {
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;   // as in Theme.DrawText for the monospaced font
                charWidth = Math.Max(1f, Theme.Measure(g, new string('M', 100), Font).Width / 100f);
                rowHeight = Math.Max(1, (int)Math.Ceiling(Font.GetHeight(g)) + Theme.S(2));
            }
            int newCols = Math.Max(20, (int)((Width - Theme.S(6) - BarWidth - Theme.S(8)) / charWidth));
            if (newCols != cols)
            {
                cols = newCols;
                Rewrap();
            }
            else top = stick ? MaxTop : Math.Min(top, MaxTop);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            int x = TextX, y = Theme.S(2), last = Math.Min(rows.Count, top + VisibleRows + 1);
            bool sel = HasSelection;
            Pos lo = Min(anchor, caret), hi = Max(anchor, caret);
            using (SolidBrush selBrush = new SolidBrush(Color.FromArgb(110, Theme.Selection)))
                for (int i = top; i < last; i++)
                {
                    Row row = rows[i];
                    int ry = y + (i - top) * rowHeight, abs = first + row.Entry, rowEnd = row.Start + row.Length;
                    if (sel && abs >= lo.Entry && abs <= hi.Entry)
                    {
                        int s = abs == lo.Entry ? lo.Offset : int.MinValue;
                        int en = abs == hi.Entry ? hi.Offset : int.MaxValue;
                        int a = Math.Max(s, row.Start), b = Math.Min(en, rowEnd);
                        bool cont = en > rowEnd;   // the selection goes past the end of this line
                        bool wrapsOn = i + 1 < rows.Count && rows[i + 1].Entry == row.Entry && rows[i + 1].Start == rowEnd;
                        if (a < b || (a == b && cont && !(wrapsOn && a == rowEnd)))
                        {
                            float w = (b - a) * charWidth + (cont && !wrapsOn ? charWidth * 0.6f : 0);
                            g.FillRectangle(selBrush, x + (a - row.Start) * charWidth, ry, w, rowHeight);
                        }
                    }
                    if (row.Length > 0)
                    {
                        Entry entry = entries[row.Entry];
                        string text = entry.Text.Substring(row.Start, row.Length);
                        // dark shadow so text stays readable over light parts of the background
                        Theme.DrawText(g, text, Font, Color.FromArgb(200, Theme.TextShadow), new RectangleF(x + 1, ry + 1, Width, rowHeight), StringAlignment.Near, false);
                        Theme.DrawText(g, text, Font, entry.Color, new RectangleF(x, ry, Width, rowHeight), StringAlignment.Near, false);
                    }
                }
            if (rows.Count > VisibleRows)
            {
                Rectangle track = new Rectangle(Width - BarWidth, 0, BarWidth, Height);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush t = new SolidBrush(Color.FromArgb(70, Theme.ScrollTrack)))
                using (GraphicsPath p = Theme.Round(track, BarWidth / 2f))
                    g.FillPath(t, p);
                using (SolidBrush t = new SolidBrush(Color.FromArgb(220, Theme.Accent)))
                using (GraphicsPath p = Theme.Round(ThumbRect(), BarWidth / 2f))
                    g.FillPath(t, p);
            }
        }

        Rectangle ThumbRect()
        {
            int h = Math.Max(Theme.S(24), Height * VisibleRows / Math.Max(1, rows.Count));
            int y = MaxTop == 0 ? 0 : (int)((long)(Height - h) * top / MaxTop);
            return new Rectangle(Width - BarWidth, y, BarWidth, h);
        }

        void ScrollTo(int value)
        {
            top = Math.Max(0, Math.Min(MaxTop, value));
            stick = top >= MaxTop;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            ScrollTo(top - e.Delta / 120 * 3);
            base.OnMouseWheel(e);
        }

        bool OnBar(int x) { return x >= Width - BarWidth - Theme.S(4) && rows.Count > VisibleRows; }

        // Character position under a window point: the nearest boundary between characters.
        Pos PosAt(Point p)
        {
            int ri = top + (int)Math.Floor((p.Y - Theme.S(2)) / (double)rowHeight);
            if (ri < 0) return MakePos(first + rows[0].Entry, rows[0].Start);
            if (ri >= rows.Count)
            {
                Row lr = rows[rows.Count - 1];
                return MakePos(first + lr.Entry, lr.Start + lr.Length);
            }
            Row r = rows[ri];
            int col = (int)Math.Round((p.X - TextX) / charWidth);
            col = Math.Max(0, Math.Min(r.Length, col));
            return MakePos(first + r.Entry, r.Start + col);
        }

        string EntryText(int abs)
        {
            int i = abs - first;
            return i >= 0 && i < entries.Count ? entries[i].Text : "";
        }

        static bool IsDelim(char c) { return Delims.IndexOf(c) >= 0; }

        void SelectWord(Pos p)
        {
            string t = EntryText(p.Entry);
            int o = Math.Min(p.Offset, t.Length);
            if ((o >= t.Length || IsDelim(t[o])) && o > 0 && !IsDelim(t[o - 1])) o--;
            if (o >= t.Length || IsDelim(t[o]))
            {
                anchor = caret = p;
                return;
            }
            int s = o, e = o;
            while (s > 0 && !IsDelim(t[s - 1])) s--;
            while (e < t.Length && !IsDelim(t[e])) e++;
            anchor = MakePos(p.Entry, s);
            caret = MakePos(p.Entry, e);
        }

        void SelectLine(Pos p)
        {
            string t = EntryText(p.Entry);
            int o = Math.Min(p.Offset, t.Length);
            int s = o > 0 ? t.LastIndexOf('\n', o - 1) + 1 : 0;
            int e = t.IndexOf('\n', o);
            anchor = MakePos(p.Entry, s);
            caret = MakePos(p.Entry, e < 0 ? t.Length : e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button == MouseButtons.Left && rows.Count > 0)
            {
                if (OnBar(e.X))
                {
                    draggingBar = true;
                    DragBar(e.Y);
                }
                else
                {
                    Size near = SystemInformation.DoubleClickSize;
                    bool again = (DateTime.Now - lastClick).TotalMilliseconds <= SystemInformation.DoubleClickTime &&
                                 Math.Abs(e.X - lastClickAt.X) <= near.Width && Math.Abs(e.Y - lastClickAt.Y) <= near.Height;
                    clicks = again ? clicks % 3 + 1 : 1;
                    lastClick = DateTime.Now;
                    lastClickAt = e.Location;
                    Pos p = PosAt(e.Location);
                    if (clicks == 2) SelectWord(p);
                    else if (clicks == 3) SelectLine(p);
                    else if ((ModifierKeys & Keys.Shift) != 0 && hasSel) caret = p;
                    else anchor = caret = p;
                    hasSel = true;
                    selecting = clicks == 1;
                    Invalidate();
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = OnBar(e.X) || rows.Count == 0 ? Cursors.Default : Cursors.IBeam;
            if (e.Button == MouseButtons.Left && rows.Count > 0)
            {
                if (draggingBar) DragBar(e.Y);
                else if (selecting)
                {
                    dragAt = e.Location;
                    caret = PosAt(e.Location);
                    if (e.Y < 0 || e.Y > Height) { if (!dragTimer.Enabled) dragTimer.Start(); }
                    else dragTimer.Stop();
                    Invalidate();
                }
            }
            base.OnMouseMove(e);
        }

        // While the mouse is held above or below the console, the text scrolls and the selection follows.
        void DragTick()
        {
            if (!selecting || (MouseButtons & MouseButtons.Left) == 0) { dragTimer.Stop(); return; }
            if (dragAt.Y < 0) ScrollTo(top - 1);
            else if (dragAt.Y > Height) ScrollTo(top + 1);
            else { dragTimer.Stop(); return; }
            caret = PosAt(dragAt);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            draggingBar = false;
            selecting = false;
            dragTimer.Stop();
            base.OnMouseUp(e);
        }

        void DragBar(int y)
        {
            int h = ThumbRect().Height;
            if (Height - h <= 0) return;
            ScrollTo((int)((long)(y - h / 2) * MaxTop / (Height - h)));
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return (keyData & Keys.KeyCode) != Keys.Tab;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.C) Copy(false);
            else if (e.Control && e.KeyCode == Keys.A)
            {
                if (entries.Count > 0)
                {
                    anchor = MakePos(first, 0);
                    caret = MakePos(first + entries.Count - 1, entries[entries.Count - 1].Text.Length);
                    hasSel = true;
                    Invalidate();
                }
            }
            else if (e.KeyCode == Keys.PageUp) ScrollTo(top - VisibleRows);
            else if (e.KeyCode == Keys.PageDown) ScrollTo(top + VisibleRows);
            else if (e.KeyCode == Keys.End) ScrollTo(MaxTop);
            else if (e.KeyCode == Keys.Home) ScrollTo(0);
            base.OnKeyDown(e);
        }

        void Copy(bool all)
        {
            string text = SelectedText(all);
            if (text.Length == 0) return;
            // the clipboard may be held by another program (clipboard managers, Win+V history): several attempts
            try { Clipboard.SetDataObject(text, true, 10, 50); } catch { }
        }

        string SelectedText(bool all)
        {
            if (entries.Count == 0) return "";
            Pos lo, hi;
            if (all)
            {
                lo = MakePos(first, 0);
                hi = MakePos(first + entries.Count - 1, entries[entries.Count - 1].Text.Length);
            }
            else
            {
                if (!HasSelection) return "";
                lo = Min(anchor, caret);
                hi = Max(anchor, caret);
            }
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int abs = Math.Max(lo.Entry, first); abs <= hi.Entry && abs - first < entries.Count; abs++)
            {
                string t = EntryText(abs);
                int s = abs == lo.Entry ? Math.Min(lo.Offset, t.Length) : 0;
                int e = abs == hi.Entry ? Math.Min(hi.Offset, t.Length) : t.Length;
                if (e > s) sb.Append(t.Substring(s, e - s).Replace("\n", "\r\n"));
                if (abs < hi.Entry) sb.Append("\r\n");
            }
            return sb.ToString();
        }
    }

    // Player list over the background.
    class PlayersView : Skinned
    {
        readonly List<string> names = new List<string>();
        int selected = -1, top;

        public PlayersView()
        {
            Font = Theme.Ui;
            SetStyle(ControlStyles.Selectable, false);
        }

        public int Count { get { return names.Count; } }
        public string SelectedName { get { return selected >= 0 && selected < names.Count ? names[selected] : null; } }
        public IEnumerable<string> Names { get { return names; } }

        public void Add(string name)
        {
            if (names.Contains(name)) return;
            names.Add(name);
            Invalidate();
        }

        public void Remove(string name)
        {
            names.Remove(name);
            selected = -1;
            top = Math.Max(0, Math.Min(top, names.Count - 1));
            Invalidate();
        }

        public void Clear()
        {
            names.Clear();
            selected = -1;
            top = 0;
            Invalidate();
        }

        int RowHeight { get { return Theme.S(28); } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i = top + e.Y / RowHeight;
            selected = i >= 0 && i < names.Count ? i : -1;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int max = Math.Max(0, names.Count - Math.Max(1, Height / RowHeight));
            top = Math.Max(0, Math.Min(max, top - e.Delta / 120));
            Invalidate();
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            if (names.Count == 0)
            {
                float icon = Math.Min(40 * s, Height - 26 * s);
                if (icon > 12 * s)
                    Theme.DrawGlyph(g, Glyph.Players, new RectangleF((Width - icon) / 2f, Math.Max(0, (Height - icon - 22 * s) / 2f), icon, icon),
                        Color.FromArgb(130, Theme.Muted));
                Theme.DrawText(g, L.T("Игроки отсутствуют", "No players"), Font, Theme.TextDim,
                    new RectangleF(0, Height - 24 * s, Width, 22 * s), StringAlignment.Center, false);
                return;
            }
            for (int i = top; i < names.Count; i++)
            {
                int y = (i - top) * RowHeight;
                if (y > Height) break;
                if (i == selected)
                    using (GraphicsPath p = Theme.Round(new RectangleF(0, y + 1, Width - 1, RowHeight - 2), 6 * s))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(120, Theme.Selection)))
                        g.FillPath(b, p);
                float hs = RowHeight - 10 * s;
                Heads.Draw(g, new RectangleF(6 * s, y + (RowHeight - hs) / 2f, hs, hs), names[i]);
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(90, 220, 130)))
                    g.FillEllipse(dot, 6 * s + hs + 9 * s, y + RowHeight / 2f - 4 * s, 8 * s, 8 * s);
                float nx = 6 * s + hs + 25 * s;
                Theme.DrawText(g, names[i], Font, Theme.Text, new RectangleF(nx, y, Width - nx - 4 * s, RowHeight), StringAlignment.Near, true);
            }
        }
    }

    // Number field with arrows.
    class Stepper : Skinned
    {
        int value = 4, minimum = 2, maximum = 32;
        public event EventHandler ValueChanged;

        public Stepper()
        {
            Font = Theme.Ui;
            SetStyle(ControlStyles.Selectable, false);
        }

        public int Minimum { get { return minimum; } set { minimum = value; Value = this.value; } }
        public int Maximum { get { return maximum; } set { maximum = Math.Max(minimum, value); Value = this.value; } }

        public int Value
        {
            get { return value; }
            set
            {
                int v = Math.Max(minimum, Math.Min(maximum, value));
                if (v == this.value) return;
                this.value = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        int ArrowWidth { get { return Theme.S(26); } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.X >= Width - ArrowWidth)
                Value += e.Y < Height / 2 ? 1 : -1;
            base.OnMouseDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Value += e.Delta > 0 ? 1 : -1;
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            RectangleF r = new RectangleF(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = Theme.Round(r, 7 * s))
            {
                using (SolidBrush b = new SolidBrush(Theme.Field))
                    g.FillPath(b, path);
                Theme.GlowBorder(g, path, Enabled ? Theme.Accent : Theme.DisabledBorder, false);
            }
            Color fore = Enabled ? Theme.Text : Theme.DisabledText;
            Theme.DrawText(g, value.ToString(), Font, fore, new RectangleF(10 * s, 0, Width - ArrowWidth - 10 * s, Height), StringAlignment.Near, false);
            float ax = Width - ArrowWidth / 2f - 2 * s, w = 4.5f * s;
            using (Pen p = new Pen(Enabled ? Theme.AccentBright : fore, 1.6f * s))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                float y1 = Height * 0.34f, y2 = Height * 0.66f;
                g.DrawLines(p, new PointF[] { new PointF(ax - w, y1 + w / 2), new PointF(ax, y1 - w / 2), new PointF(ax + w, y1 + w / 2) });
                g.DrawLines(p, new PointF[] { new PointF(ax - w, y2 - w / 2), new PointF(ax, y2 + w / 2), new PointF(ax + w, y2 - w / 2) });
            }
        }
    }

    // Checkbox with a label.
    class NeonCheck : Skinned, IAnimated
    {
        bool isChecked;
        float checkT = 1;   // 0→1 after the user turns it on: the checkmark "pops out"
        public event EventHandler CheckedChanged;   // only on user action

        public NeonCheck(string text)
        {
            Font = Theme.Ui;
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.CheckButton;
            SetStyle(ControlStyles.Selectable, false);
            Text = text;
        }

        public bool Checked
        {
            get { return isChecked; }
            set { isChecked = value; checkT = 1; Invalidate(); }   // set by code, no event and no animation
        }

        public bool Step(float dt)
        {
            checkT = Math.Min(1, checkT + dt / 0.22f);
            Invalidate();
            return checkT < 1;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x00F5)   // BM_CLICK
            {
                if (Enabled) OnClick(EventArgs.Empty);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnClick(EventArgs e)
        {
            if (!Enabled) return;
            isChecked = !isChecked;
            if (isChecked && Anim.Enabled) { checkT = 0; Anim.Start(this); }
            Invalidate();
            base.OnClick(e);
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale, box = 18 * s, by = (Height - box) / 2f;
            Color fore = Enabled ? ForeColor : Theme.DisabledText;
            using (GraphicsPath path = Theme.Round(new RectangleF(1, by, box, box), 4 * s))
            {
                using (SolidBrush b = new SolidBrush(isChecked && Enabled ? Theme.Accent : Theme.Field))
                    g.FillPath(b, path);
                Theme.GlowBorder(g, path, Enabled ? Theme.Accent : Theme.DisabledBorder, false);
            }
            if (isChecked)
                using (Pen p = new Pen(Enabled ? Color.White : fore, 2f * s))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    p.LineJoin = LineJoin.Round;
                    float k = Anim.EaseOutBack(checkT), cx = 1 + box / 2f, cy = by + box / 2f;
                    GraphicsState st = g.Save();
                    g.TranslateTransform(cx, cy);
                    g.ScaleTransform(Math.Max(0.01f, k), Math.Max(0.01f, k));
                    g.TranslateTransform(-cx, -cy);
                    g.DrawLines(p, new PointF[] {
                        new PointF(1 + box * 0.24f, by + box * 0.52f), new PointF(1 + box * 0.44f, by + box * 0.72f),
                        new PointF(1 + box * 0.78f, by + box * 0.30f) });
                    g.Restore(st);
                }
            Theme.DrawText(g, Text, Font, fore, new RectangleF(box + 10 * s, 0, Width - box - 10 * s, Height), StringAlignment.Near, true);
        }
    }

    // Drop-down list.
    class NeonCombo : Skinned
    {
        readonly List<string> items = new List<string>();
        int selected = -1;
        bool hover;
        ComboPopup popup;
        DateTime popupClosed = DateTime.MinValue;
        public event EventHandler SelectedIndexChanged;   // only when the user picks an item

        public NeonCombo()
        {
            Font = Theme.Ui;
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.ComboBox;
            SetStyle(ControlStyles.Selectable, false);
        }

        public int Count { get { return items.Count; } }
        public int SelectedIndex { get { return selected; } }
        public string SelectedItem { get { return selected >= 0 && selected < items.Count ? items[selected] : null; } }
        internal List<string> Items { get { return items; } }

        // Sets the list and the selected item by code, no event.
        public void SetItems(IEnumerable<string> list, int select)
        {
            items.Clear();
            items.AddRange(list);
            selected = items.Count == 0 ? -1 : Math.Max(0, Math.Min(items.Count - 1, select));
            Text = SelectedItem ?? "";
            Invalidate();
        }

        internal void Choose(int index)
        {
            if (index < 0 || index >= items.Count) return;
            bool changed = index != selected;
            selected = index;
            Text = items[index];
            Invalidate();
            if (changed && SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x000C)   // WM_SETTEXT from outside: select the item with this text (accessibility, automation)
            {
                int i = items.IndexOf(Text);
                if (i >= 0 && i != selected && Enabled) Choose(i);
                else if (SelectedItem != null && Text != SelectedItem) Text = SelectedItem;
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled || items.Count == 0) return;
            if ((DateTime.Now - popupClosed).TotalMilliseconds < 250) return;   // a click on the list that has just closed
            popup = new ComboPopup(this);
            popup.FormClosed += delegate { popupClosed = DateTime.Now; popup = null; Invalidate(); };
            popup.Show(FindForm());
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            Color fore = Enabled ? ForeColor : Theme.DisabledText;
            using (GraphicsPath path = Theme.Round(new RectangleF(1, 1, Width - 3, Height - 3), 7 * s))
            {
                using (SolidBrush b = new SolidBrush(Theme.Field))
                    g.FillPath(b, path);
                Theme.GlowBorder(g, path, !Enabled ? Theme.DisabledBorder : (hover || popup != null ? Theme.AccentBright : Theme.Accent), false);
            }
            Theme.DrawText(g, SelectedItem ?? "", Font, fore, new RectangleF(12 * s, 0, Width - 44 * s, Height), StringAlignment.Near, true);
            float ax = Width - 20 * s, ay = Height / 2f, w = 5 * s;
            using (Pen p = new Pen(Enabled ? Theme.AccentBright : fore, 1.7f * s))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLines(p, new PointF[] { new PointF(ax - w, ay - w / 2), new PointF(ax, ay + w / 2), new PointF(ax + w, ay - w / 2) });
            }
        }
    }

    // Window with the drop-down list items.
    class ComboPopup : Form
    {
        readonly NeonCombo owner;
        readonly int rowHeight, visible;
        int top, hover = -1;

        public ComboPopup(NeonCombo owner)
        {
            this.owner = owner;
            rowHeight = Theme.S(30);
            visible = Math.Min(10, owner.Count);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Theme.Field;
            Font = Theme.Ui;
            Size = new Size(owner.Width, visible * rowHeight + 4);
            Point p = owner.PointToScreen(new Point(0, owner.Height + 2));
            Rectangle wa = Screen.FromControl(owner).WorkingArea;
            if (p.Y + Height > wa.Bottom) p = owner.PointToScreen(new Point(0, -Height - 2));
            Location = p;
            top = Math.Max(0, Math.Min(owner.Count - visible, owner.SelectedIndex - visible / 2));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;   // shadow
                return cp;
            }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Close();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            base.OnKeyDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            top = Math.Max(0, Math.Min(owner.Count - visible, top - e.Delta / 120 * 2));
            Invalidate();
            base.OnMouseWheel(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = top + (e.Y - 2) / rowHeight;
            if (i != hover) { hover = i; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int i = top + (e.Y - 2) / rowHeight;
            if (i < 0 || i >= owner.Count) return;
            NeonCombo o = owner;
            Close();
            o.Choose(i);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Field);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            bool scroll = owner.Count > visible;
            int textWidth = Width - (scroll ? Theme.S(14) : 0);
            for (int r = 0; r < visible; r++)
            {
                int i = top + r, y = 2 + r * rowHeight;
                if (i >= owner.Count) break;
                if (i == hover || i == owner.SelectedIndex)
                    using (GraphicsPath path = Theme.Round(new RectangleF(3, y + 1, textWidth - 6, rowHeight - 2), 5 * s))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(i == hover ? 150 : 80, Theme.Selection)))
                        g.FillPath(b, path);
                Theme.DrawText(g, owner.Items[i], Font, Theme.Text, new RectangleF(12 * s, y, textWidth - 20 * s, rowHeight), StringAlignment.Near, true);
            }
            if (scroll)
            {
                int bar = Theme.S(6), trackH = Height - 8;
                int thumbH = Math.Max(Theme.S(20), trackH * visible / owner.Count);
                int thumbY = 4 + (int)((long)(trackH - thumbH) * top / Math.Max(1, owner.Count - visible));
                using (SolidBrush t = new SolidBrush(Color.FromArgb(220, Theme.Accent)))
                using (GraphicsPath path = Theme.Round(new RectangleF(Width - bar - 4, thumbY, bar, thumbH), bar / 2f))
                    g.FillPath(t, path);
            }
            using (Pen border = new Pen(Theme.Accent))
                g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        }
    }
}
