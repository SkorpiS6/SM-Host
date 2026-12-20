// Controls of the window layout: sidebar, tabs, stat tiles, TPS chart, server cards,
// the shared card list (plugins, mods, backups), pager, category chips, details panel, player heads.
// Same style as Skin.cs: drawn over the shared window background, colours come from Theme.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace McPanel
{
    static class Ui2
    {
        static int S(float v) { return Theme.S(v); }

        public static string Count(long n)
        {
            if (n >= 1000000) return (n / 1000000.0).ToString(n >= 10000000 ? "0" : "0.#") + "M";
            if (n >= 1000) return (n / 1000.0).ToString(n >= 10000 ? "0" : "0.#") + "K";
            return n.ToString();
        }

        // Translucent card with a glowing border; hover 0…1 — how much it is highlighted on hover.
        public static void Card(Graphics g, RectangleF r, bool selected, float hover)
        {
            using (GraphicsPath path = Theme.Round(r, 10 * Theme.Scale))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Math.Min(255, 172 + Theme.PanelAlphaAdd), Theme.PanelFill)))
                    g.FillPath(b, path);
                int a = selected ? 40 : (int)(22 * hover);
                if (a > 0)
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(a, Theme.Accent)))
                        g.FillPath(b, path);
                Theme.GlowBorder(g, path, selected ? Theme.AccentBright : Theme.Lerp(Theme.FieldBorder, Theme.Accent, hover), selected ? 1f : hover * 0.5f);
            }
        }

        public static void Chip(Graphics g, RectangleF r, Glyph glyph, string text, Font font)
        {
            using (GraphicsPath path = Theme.Round(r, 7 * Theme.Scale))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(170, Theme.Field)))
                    g.FillPath(b, path);
                Theme.GlowBorder(g, path, Color.FromArgb(160, Theme.FieldBorder), false);
            }
            float x = r.X + S(10);
            if (glyph != Glyph.None)
            {
                float gs = Math.Min(S(16), r.Height - S(10));
                Theme.DrawGlyph(g, glyph, new RectangleF(x, r.Y + (r.Height - gs) / 2, gs, gs), Theme.AccentBright);
                x += gs + S(7);
            }
            Theme.DrawText(g, text, font, Theme.Text, new RectangleF(x, r.Y, r.Right - x - S(6), r.Height), StringAlignment.Near, true);
        }

        public static float ChipWidth(Graphics g, Glyph glyph, string text, Font font)
        {
            return S(20) + (glyph != Glyph.None ? S(23) : 0) + Theme.Measure(g, text, font).Width;
        }

        // A NeonButton-style button drawn right inside another control (list rows).
        public static void Button(Graphics g, RectangleF r, string text, Glyph glyph, bool primary, bool danger, bool hover, bool enabled)
        {
            Button(g, r, text, glyph, primary, danger, hover ? 1f : 0f, enabled);
        }

        public static void Button(Graphics g, RectangleF r, string text, Glyph glyph, bool primary, bool danger, float hover, bool enabled)
        {
            float s = Theme.Scale;
            Color top, bottom, border, fore;
            if (!enabled)
            {
                top = Color.FromArgb(120, Theme.DisabledTop); bottom = Color.FromArgb(120, Theme.DisabledBottom);
                border = Theme.DisabledBorder; fore = Theme.DisabledText;
            }
            else if (primary)
            {
                top = Color.FromArgb(235, Theme.PrimaryTop); bottom = Color.FromArgb(235, Theme.PrimaryBottom);
                border = Theme.AccentBright; fore = Color.White;
            }
            else
            {
                top = Color.FromArgb(190, Theme.ButtonTop); bottom = Color.FromArgb(190, Theme.ButtonBottom);
                border = danger ? Color.FromArgb(220, 90, 100) : Theme.Accent; fore = Theme.Text;
            }
            if (enabled && hover > 0)
            {
                top = Theme.Lerp(top, Shade(top, 26), hover);
                bottom = Theme.Lerp(bottom, Shade(bottom, 26), hover);
                if (!danger) border = Theme.Lerp(border, Theme.AccentBright, hover);
            }
            using (GraphicsPath path = Theme.Round(r, 8 * s))
            {
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), top, bottom, 90f))
                    g.FillPath(b, path);
                Theme.GlowBorder(g, path, border, enabled ? (primary ? 1f : hover) : 0f);
            }
            float tw = string.IsNullOrEmpty(text) ? 0 : Theme.Measure(g, text, Theme.Ui).Width;
            float icon = glyph == Glyph.None ? 0 : Math.Min(18 * s, r.Height - 14 * s);
            float gap = icon > 0 && tw > 0 ? 9 * s : 0;
            float x = r.X + (r.Width - icon - gap - tw) / 2;
            if (icon > 0)
                Theme.DrawGlyph(g, glyph, new RectangleF(x, r.Y + (r.Height - icon) / 2, icon, icon),
                    !enabled ? fore : danger ? Color.FromArgb(240, 120, 130) : (primary ? Color.White : Theme.AccentBright));
            if (tw > 0)
                Theme.DrawText(g, text, Theme.Ui, fore, new RectangleF(x + icon + gap, r.Y, tw + 4 * s, r.Height), StringAlignment.Near, false);
        }

        static Color Shade(Color c, int d)
        {
            return Color.FromArgb(c.A, Math.Max(0, Math.Min(255, c.R + d)), Math.Max(0, Math.Min(255, c.G + d)), Math.Max(0, Math.Min(255, c.B + d)));
        }

        // An image fitted into a rounded rectangle (cropped at the edges, no distortion).
        public static void Picture(Graphics g, Image img, RectangleF r, float radius, bool pixelArt)
        {
            if (img == null) return;
            GraphicsState st = g.Save();
            using (GraphicsPath clip = Theme.Round(r, radius)) g.SetClip(clip);
            g.InterpolationMode = pixelArt ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            float sc = Math.Max(r.Width / img.Width, r.Height / img.Height);
            float w = img.Width * sc, h = img.Height * sc;
            g.DrawImage(img, r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
            g.Restore(st);
        }

        // A line of text with word wrap and an ellipsis.
        public static void Wrap(Graphics g, string text, Font font, Color color, RectangleF r)
        {
            if (string.IsNullOrEmpty(text) || r.Width <= 0 || r.Height <= 0) return;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            using (StringFormat f = new StringFormat())
            using (SolidBrush b = new SolidBrush(color))
            {
                f.Trimming = StringTrimming.EllipsisWord;
                f.FormatFlags |= StringFormatFlags.LineLimit;   // whole lines only, no line cut off at the bottom
                g.DrawString(text, font, b, r, f);
            }
        }

        public static void Sparkline(Graphics g, List<double> data, RectangleF r, Color color)
        {
            if (data == null || data.Count < 2) return;
            double lo = 0, hi = 21;
            int n = Math.Min(data.Count, 30), start = data.Count - n;
            PointF[] pts = new PointF[n];
            for (int i = 0; i < n; i++)
            {
                double v = Math.Max(lo, Math.Min(hi, data[start + i]));
                pts[i] = new PointF(r.X + r.Width * i / (n - 1), r.Bottom - (float)((v - lo) / (hi - lo)) * r.Height);
            }
            using (Pen p = new Pen(color, 1.8f * Theme.Scale))
            {
                p.LineJoin = LineJoin.Round;
                g.DrawLines(p, pts);
            }
        }
    }

    // Smooth highlight of the item under the mouse: the new one lights up, the previous one fades.
    class HoverFade
    {
        public int Index = -1, Prev = -1;
        float t, prevT;

        // true — the item under the mouse changed, the animation must be started.
        public bool Set(int i)
        {
            if (i == Index) return false;
            if (Index >= 0) { Prev = Index; prevT = t; }
            Index = i;
            t = 0;
            return true;
        }

        public bool Step(float dt)
        {
            if (Index >= 0) t = Anim.Approach(t, 1, dt, 0.13f);
            prevT = Anim.Approach(prevT, 0, dt, 0.18f);
            if (prevT <= 0) Prev = -1;
            return (Index >= 0 && t < 1) || prevT > 0;
        }

        public float Of(int i)
        {
            if (i < 0) return 0;
            if (i == Index) return Anim.EaseOut(t);
            if (i == Prev) return Anim.EaseOut(prevT);
            return 0;
        }
    }

    // Pixel player head: the authors' real faces (heads\<nick>.png, embedded as head-<nick>.png),
    // otherwise generated from the nick, so the same nick always gives the same face.
    static class Heads
    {
        static readonly Color[] Skins = { Color.FromArgb(198, 150, 110), Color.FromArgb(232, 190, 150), Color.FromArgb(150, 104, 72), Color.FromArgb(96, 64, 42) };
        static readonly Color[] Hair = { Color.FromArgb(60, 40, 22), Color.FromArgb(30, 28, 30), Color.FromArgb(206, 166, 70), Color.FromArgb(126, 62, 30), Color.FromArgb(220, 220, 224) };
        static readonly Color[] Eyes = { Color.FromArgb(70, 110, 210), Color.FromArgb(60, 150, 70), Color.FromArgb(100, 64, 36), Color.FromArgb(120, 70, 200) };
        static readonly Dictionary<string, Bitmap> embedded = new Dictionary<string, Bitmap>();

        // The embedded 8×8 face for this nick, or null.
        public static Bitmap Embedded(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            Bitmap b;
            if (embedded.TryGetValue(name, out b)) return b;
            try
            {
                using (System.IO.Stream s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("head-" + name + ".png"))
                    if (s != null) b = new Bitmap(s);
            }
            catch { b = null; }
            embedded[name] = b;
            return b;
        }

        public static void Draw(Graphics g, RectangleF r, string name)
        {
            Bitmap face = Embedded(name);
            if (face != null)
            {
                InterpolationMode im = g.InterpolationMode; PixelOffsetMode pm = g.PixelOffsetMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(face, r);
                g.InterpolationMode = im; g.PixelOffsetMode = pm;
                return;
            }
            int h = 17;
            foreach (char c in name ?? "") h = unchecked(h * 31 + c);
            Random rnd = new Random(h);
            Color skin = Skins[rnd.Next(Skins.Length)], hair = Hair[rnd.Next(Hair.Length)], eye = Eyes[rnd.Next(Eyes.Length)];
            Color dark = Color.FromArgb(skin.R * 7 / 10, skin.G * 7 / 10, skin.B * 7 / 10);
            bool beard = rnd.Next(4) == 0, longHair = rnd.Next(3) == 0;
            float p = r.Width / 8f;
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    Color c = skin;
                    if (y < 2 || (y == 2 && (x == 0 || x == 7 || rnd.Next(3) == 0)) || (longHair && y < 6 && (x == 0 || x == 7))) c = hair;
                    if (y == 4 && (x == 1 || x == 6)) c = Color.White;
                    if (y == 4 && (x == 2 || x == 5)) c = eye;
                    if (y == 5 && (x == 3 || x == 4)) c = dark;
                    if (y == 6 && x >= 2 && x <= 5) c = beard ? hair : Color.FromArgb(skin.R * 6 / 10, skin.G * 5 / 10, skin.B * 5 / 10);
                    if (beard && y == 7 && x >= 1 && x <= 6) c = hair;
                    using (SolidBrush b = new SolidBrush(c))
                        g.FillRectangle(b, r.X + x * p, r.Y + y * p, p + 0.5f, p + 0.5f);
                }
        }
    }

    // Slider: track filled with the accent, knob, value on the right. Mouse, arrows, Home/End.
    class NeonSlider : Skinned
    {
        int min, max = 100, value;
        bool dragging;
        public string Suffix = "";
        public event EventHandler ValueChanged;

        public NeonSlider(int minimum, int maximum, int current)
        {
            min = minimum;
            max = Math.Max(minimum + 1, maximum);
            value = Math.Max(min, Math.Min(max, current));
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public int Value
        {
            get { return value; }
            set
            {
                int v = Math.Max(min, Math.Min(max, value));
                if (v == this.value) return;
                this.value = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        float LabelW { get { return 64 * Theme.Scale; } }
        RectangleF Track { get { float s = Theme.Scale; return new RectangleF(10 * s, Height / 2f - 3 * s, Width - LabelW - 22 * s, 6 * s); } }

        void SetFromX(int x)
        {
            RectangleF t = Track;
            float k = Math.Max(0, Math.Min(1, (x - t.X) / t.Width));
            Value = min + (int)Math.Round(k * (max - min));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button == MouseButtons.Left) { dragging = true; SetFromX(e.X); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) SetFromX(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) { dragging = false; base.OnMouseUp(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int step = Math.Max(1, (max - min) / 20);
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Value -= e.Shift ? step : 1;
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Value += e.Shift ? step : 1;
            else if (e.KeyCode == Keys.Home) Value = min;
            else if (e.KeyCode == Keys.End) Value = max;
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            RectangleF t = Track;
            float k = (value - min) / (float)(max - min);
            using (GraphicsPath p = Theme.Round(t, t.Height / 2))
            using (SolidBrush b = new SolidBrush(Enabled ? Theme.Field : Theme.DisabledBottom))
            {
                g.FillPath(b, p);
                Theme.GlowBorder(g, p, Enabled ? Theme.FieldBorder : Theme.DisabledBorder, false);
            }
            if (k > 0)
            {
                RectangleF fill = new RectangleF(t.X, t.Y, Math.Max(t.Height, t.Width * k), t.Height);
                using (GraphicsPath p = Theme.Round(fill, t.Height / 2))
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(fill.X - 1, fill.Y, fill.Width + 2, fill.Height),
                    Enabled ? Theme.Accent : Theme.DisabledBorder, Enabled ? Theme.AccentBright : Theme.DisabledBorder, 0f))
                    g.FillPath(b, p);
            }
            float kx = t.X + t.Width * k, kr = 9 * s;
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(Focused || dragging ? 90 : 50, Theme.Accent)))
                g.FillEllipse(halo, kx - kr - 3 * s, Height / 2f - kr - 3 * s, (kr + 3 * s) * 2, (kr + 3 * s) * 2);
            using (SolidBrush b = new SolidBrush(Enabled ? Theme.AccentBright : Theme.DisabledText))
                g.FillEllipse(b, kx - kr, Height / 2f - kr, kr * 2, kr * 2);
            Theme.DrawText(g, value + Suffix, Theme.UiBold, Enabled ? Theme.Text : Theme.DisabledText,
                new RectangleF(Width - LabelW, 0, LabelW, Height), StringAlignment.Far, true);
        }
    }

    class NavItem
    {
        public Glyph Glyph;
        public string Text;
    }

    // Vertical section menu on the left. The highlight moves to the selected item.
    class SideNav : Skinned, IAnimated
    {
        public readonly List<NavItem> Items = new List<NavItem>();
        int selected;
        float selPos;
        readonly HoverFade hover = new HoverFade();
        public event EventHandler SelectedChanged;

        public SideNav()
        {
            SetStyle(ControlStyles.Selectable, false);
            Cursor = Cursors.Hand;
        }

        public int Selected
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                selected = value;
                Anim.Start(this);
                Invalidate();
            }
        }

        public void Add(Glyph glyph, string text)
        {
            NavItem i = new NavItem();
            i.Glyph = glyph;
            i.Text = text;
            Items.Add(i);
            Invalidate();
        }

        int ItemH { get { return Theme.S(50); } }
        int Gap { get { return Theme.S(8); } }

        int IndexAt(Point p)
        {
            int i = p.Y / (ItemH + Gap);
            if (i < 0 || i >= Items.Count || p.Y - i * (ItemH + Gap) > ItemH) return -1;
            return i;
        }

        public void Snap()
        {
            selPos = selected;
            Invalidate();
        }

        public bool Step(float dt)
        {
            selPos = Anim.Follow(selPos, selected, dt, 16f);
            bool more = hover.Step(dt);
            Invalidate();
            return more || selPos != selected;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (hover.Set(IndexAt(e.Location))) Anim.Start(this);
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hover.Set(-1)) Anim.Start(this);
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i = IndexAt(e.Location);
            if (e.Button == MouseButtons.Left && i >= 0 && i != selected)
            {
                Selected = i;
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            for (int i = 0; i < Items.Count; i++)
            {
                float hv = i == selected ? 0 : hover.Of(i);
                if (hv <= 0) continue;
                RectangleF r = new RectangleF(3 * s, i * (ItemH + Gap) + 3 * s, Width - 6 * s - 1, ItemH - 6 * s);
                using (GraphicsPath path = Theme.Round(r, 10 * s))
                using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(55 * hv), Theme.Selection)))
                    g.FillPath(b, path);
            }
            // the selected item's highlight slides between items
            RectangleF sr = new RectangleF(3 * s, selPos * (ItemH + Gap) + 3 * s, Width - 6 * s - 1, ItemH - 6 * s);
            using (GraphicsPath path = Theme.Round(sr, 10 * s))
            {
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(sr.X - 1, sr.Y, sr.Width + 2, sr.Height),
                    Color.FromArgb(200, Theme.PrimaryTop), Color.FromArgb(120, Theme.PrimaryBottom), 0f))
                    g.FillPath(b, path);
                Theme.GlowBorder(g, path, Theme.AccentBright, true);
            }
            for (int i = 0; i < Items.Count; i++)
            {
                RectangleF r = new RectangleF(3 * s, i * (ItemH + Gap) + 3 * s, Width - 6 * s - 1, ItemH - 6 * s);
                float on = Math.Max(0, 1 - Math.Abs(selPos - i));   // how much the highlight is over this item right now
                float hv = hover.Of(i);
                float gs = 24 * s;
                Theme.DrawGlyph(g, Items[i].Glyph, new RectangleF(r.X + 14 * s, r.Y + (r.Height - gs) / 2, gs, gs), Theme.Lerp(Theme.AccentBright, Color.White, on));
                Color text = Theme.Lerp(Theme.Lerp(Theme.TextDim, Theme.Text, hv), Color.White, on);
                Theme.DrawText(g, Items[i].Text, Theme.Nav, text, new RectangleF(r.X + 52 * s, r.Y, r.Width - 56 * s, r.Height), StringAlignment.Near, true);
            }
        }
    }

    // Horizontal tabs. The selection moves to the selected tab.
    class TabStrip : Skinned, IAnimated
    {
        public readonly List<NavItem> Items = new List<NavItem>();
        int selected;
        readonly HoverFade hover = new HoverFade();
        readonly List<RectangleF> rects = new List<RectangleF>();
        float pillX = -1, pillW;
        public event EventHandler SelectedChanged;

        public TabStrip()
        {
            SetStyle(ControlStyles.Selectable, false);
            Cursor = Cursors.Hand;
        }

        public int Selected
        {
            get { return selected; }
            set { selected = value; Anim.Start(this); Invalidate(); }
        }

        public void Add(Glyph glyph, string text)
        {
            NavItem i = new NavItem();
            i.Glyph = glyph;
            i.Text = text;
            Items.Add(i);
            Invalidate();
        }

        public void SetText(int index, string text)
        {
            if (Items[index].Text == text) return;
            Items[index].Text = text;
            Invalidate();
        }

        int IndexAt(Point p)
        {
            for (int i = 0; i < rects.Count; i++) if (rects[i].Contains(p)) return i;
            return -1;
        }

        public bool Step(float dt)
        {
            bool more = hover.Step(dt);
            if (selected < rects.Count && pillX >= 0)
            {
                RectangleF t = rects[selected];
                pillX = Anim.Follow(pillX, t.X, dt, 18f);
                pillW = Anim.Follow(pillW, t.Width, dt, 18f);
                more |= pillX != t.X || pillW != t.Width;
            }
            Invalidate();
            return more;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (hover.Set(IndexAt(e.Location))) Anim.Start(this);
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { if (hover.Set(-1)) Anim.Start(this); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i = IndexAt(e.Location);
            if (e.Button == MouseButtons.Left && i >= 0 && i != selected)
            {
                Selected = i;
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale, x = 0;
            rects.Clear();
            for (int i = 0; i < Items.Count; i++)
            {
                float w = Theme.Measure(g, Items[i].Text, Theme.Ui).Width + 54 * s;
                rects.Add(new RectangleF(x, 2 * s, w, Height - 4 * s - 1));
                x += w + 8 * s;
            }
            if (selected < rects.Count && (pillX < 0 || !Anim.Enabled)) { pillX = rects[selected].X; pillW = rects[selected].Width; }
            for (int i = 0; i < rects.Count; i++)
            {
                float hv = i == selected ? 0 : hover.Of(i);
                if (hv <= 0) continue;
                using (GraphicsPath path = Theme.Round(rects[i], 8 * s))
                using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(50 * hv), Theme.Selection)))
                    g.FillPath(b, path);
            }
            if (selected < rects.Count)
            {
                RectangleF pr = new RectangleF(pillX, rects[selected].Y, pillW, rects[selected].Height);
                using (GraphicsPath path = Theme.Round(pr, 8 * s))
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(200, Theme.Field))) g.FillPath(b, path);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(40, Theme.Accent))) g.FillPath(b, path);
                    Theme.GlowBorder(g, path, Theme.AccentBright, false);
                }
            }
            for (int i = 0; i < rects.Count; i++)
            {
                RectangleF r = rects[i];
                bool sel = i == selected;
                float gs = 17 * s;
                Theme.DrawGlyph(g, Items[i].Glyph, new RectangleF(r.X + 14 * s, r.Y + (r.Height - gs) / 2, gs, gs), sel ? Theme.AccentBright : Theme.Lerp(Theme.Muted, Theme.AccentBright, hover.Of(i)));
                Theme.DrawText(g, Items[i].Text, Theme.Ui, sel ? Theme.Text : Theme.Lerp(Theme.TextDim, Theme.Text, hover.Of(i)),
                    new RectangleF(r.X + 40 * s, r.Y, r.Width - 44 * s, r.Height), StringAlignment.Near, false);
            }
        }
    }

    // Stat tile: glyph, caption, large value, optional bar.
    class StatTile : Skinned
    {
        public Glyph Glyph;
        public string Label = "", Value = "—";
        public Color ValueColor = Color.Empty;   // Empty — the theme's normal text colour
        public float Fraction = -1;

        public StatTile(Glyph glyph, string label)
        {
            Glyph = glyph;
            Label = label;
            SetStyle(ControlStyles.Selectable, false);
        }

        public void Set(string value, Color color)
        {
            if (Value == value && ValueColor == color) return;
            Value = value;
            ValueColor = color;
            Invalidate();
        }

        public void SetFraction(float f)
        {
            if (Math.Abs(f - Fraction) < 0.003f) return;
            Fraction = f;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            RectangleF r = new RectangleF(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = Theme.Round(r, 9 * s))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(175, Theme.Field))) g.FillPath(b, path);
                Theme.GlowBorder(g, path, Color.FromArgb(170, Theme.FieldBorder), false);
            }
            float tx, tw;
            Color vc = ValueColor.IsEmpty ? Theme.Text : ValueColor;
            if (Width < 160 * s)
            {
                // narrow tile: small glyph and caption on top, value across the full width below
                float gs = 16 * s;
                Theme.DrawGlyph(g, Glyph, new RectangleF(10 * s, Height * 0.16f, gs, gs), Theme.AccentBright);
                tx = 10 * s;
                tw = Width - 18 * s;
                Theme.DrawText(g, Label, Theme.Small, Theme.TextDim, new RectangleF(tx + gs + 7 * s, Height * 0.10f, tw - gs - 7 * s, Height * 0.34f), StringAlignment.Near, true);
                Theme.DrawText(g, Value, Theme.H2, vc, new RectangleF(tx, Height * 0.44f, tw, Height * 0.42f), StringAlignment.Near, true);
            }
            else
            {
                float gs = Math.Min(30 * s, Height - 20 * s);
                Theme.DrawGlyph(g, Glyph, new RectangleF(12 * s, (Height - gs) / 2, gs, gs), Theme.AccentBright);
                tx = 12 * s + gs + 12 * s;
                tw = Width - tx - 8 * s;
                Theme.DrawText(g, Label, Theme.Small, Theme.TextDim, new RectangleF(tx, Height * 0.14f, tw, Height * 0.32f), StringAlignment.Near, true);
                Theme.DrawText(g, Value, Theme.Value, vc, new RectangleF(tx, Height * 0.42f, tw, Height * 0.42f), StringAlignment.Near, true);
            }
            if (Fraction >= 0)
            {
                RectangleF bar = new RectangleF(tx, Height - 9 * s, tw - 4 * s, 4 * s);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(120, Theme.FieldBorder))) g.FillRectangle(b, bar);
                using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, bar.X, bar.Y, bar.Width * Math.Min(1, Fraction), bar.Height);
            }
        }
    }

    // TPS chart: 10/15/20 grid, filled line, label with the latest value.
    class TpsChart : Skinned
    {
        List<double> data;
        public string EmptyText = "";

        public TpsChart() { SetStyle(ControlStyles.Selectable, false); }

        public void SetData(List<double> d)
        {
            data = d;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            RectangleF box = new RectangleF(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = Theme.Round(box, 9 * s))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(130, Theme.Field))) g.FillPath(b, path);
                Theme.GlowBorder(g, path, Color.FromArgb(150, Theme.FieldBorder), false);
            }
            float left = 46 * s, right = Width - 14 * s, top = 12 * s, bottom = Height - 12 * s;
            double lo = 7, hi = 21.5;
            using (Pen grid = new Pen(Color.FromArgb(60, Theme.FieldBorder), 1))
                foreach (int v in bottom - top < 70 * s ? new int[] { 20, 10 } : new int[] { 20, 15, 10 })
                {
                    float y = bottom - (float)((v - lo) / (hi - lo)) * (bottom - top);
                    grid.DashStyle = DashStyle.Dash;
                    g.DrawLine(grid, left, y, right, y);
                    Theme.DrawText(g, v.ToString("0.0"), Theme.Small, Theme.TextDim, new RectangleF(8 * s, y - 9 * s, left - 12 * s, 18 * s), StringAlignment.Near, false);
                }
            if (data == null || data.Count < 2)
            {
                Theme.DrawText(g, EmptyText, Theme.Small, Theme.Muted, new RectangleF(left, top, right - left, bottom - top), StringAlignment.Center, true);
                return;
            }
            int n = data.Count;
            PointF[] pts = new PointF[n];
            for (int i = 0; i < n; i++)
            {
                double v = Math.Max(lo, Math.Min(hi, data[i]));
                pts[i] = new PointF(left + (right - left) * i / (n - 1), bottom - (float)((v - lo) / (hi - lo)) * (bottom - top));
            }
            using (GraphicsPath area = new GraphicsPath())
            {
                area.AddLines(pts);
                area.AddLine(pts[n - 1].X, pts[n - 1].Y, right, bottom);
                area.AddLine(right, bottom, left, bottom);
                area.CloseFigure();
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(left, top - 1, right - left, bottom - top + 2),
                    Color.FromArgb(90, Theme.Accent), Color.FromArgb(0, Theme.Accent), 90f))
                    g.FillPath(b, area);
            }
            using (Pen p = new Pen(Theme.AccentBright, 2f * s))
            {
                p.LineJoin = LineJoin.Round;
                g.DrawLines(p, pts);
            }
            PointF last = pts[n - 1];
            using (SolidBrush b = new SolidBrush(Theme.AccentBright)) g.FillEllipse(b, last.X - 4 * s, last.Y - 4 * s, 8 * s, 8 * s);
            string label = data[n - 1].ToString("0.0#") + " TPS";
            float lw = Theme.Measure(g, label, Theme.Small).Width + 16 * s;
            RectangleF badge = new RectangleF(Math.Max(left, last.X - lw - 10 * s), Math.Max(2 * s, last.Y - 26 * s), lw, 22 * s);
            using (GraphicsPath bp = Theme.Round(badge, 6 * s))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(230, Theme.Field))) g.FillPath(b, bp);
                Theme.GlowBorder(g, bp, Theme.FieldBorder, false);
            }
            Theme.DrawText(g, label, Theme.Small, Theme.Text, badge, StringAlignment.Center, false);
        }
    }

    class ServerCard
    {
        public string Name = "", Version = "", Loader = "", Players = "", Status = "", TpsText;
        public Color StatusColor;
        public Bitmap Thumb;
        public List<double> Tps;
        public object Tag;
    }

    // List of server cards.
    class ServerCardList : Skinned, IAnimated
    {
        readonly List<ServerCard> items = new List<ServerCard>();
        int selected = -1, scroll;
        readonly HoverFade hover = new HoverFade();
        public event Action<int> CardClicked, EditClicked;
        public event Action<int, Point> MenuClicked;

        public ServerCardList()
        {
            SetStyle(ControlStyles.Selectable, false);
        }

        public int Selected { get { return selected; } set { selected = value; Invalidate(); } }

        public void SetItems(List<ServerCard> list, int sel)
        {
            items.Clear();
            items.AddRange(list);
            selected = sel;
            scroll = Math.Min(scroll, MaxScroll);
            Invalidate();
        }

        int CardH { get { return Theme.S(112); } }
        int Gap { get { return Theme.S(12); } }
        int MaxScroll { get { return Math.Max(0, items.Count * (CardH + Gap) - Gap - Height); } }

        RectangleF CardRect(int i)
        {
            float bar = MaxScroll > 0 ? Theme.S(12) : 0;
            return new RectangleF(Theme.S(3), i * (CardH + Gap) - scroll + Theme.S(3), Width - Theme.S(6) - bar - 1, CardH - Theme.S(6));
        }

        RectangleF MenuRect(RectangleF c) { return new RectangleF(c.Right - Theme.S(34), c.Y + Theme.S(10), Theme.S(24), Theme.S(24)); }
        RectangleF ThumbRect(RectangleF c) { float h = c.Height - Theme.S(24); return new RectangleF(c.X + Theme.S(12), c.Y + Theme.S(12), h * 1.55f, h); }

        RectangleF EditRect(Graphics g, RectangleF c, ServerCard it)
        {
            RectangleF t = ThumbRect(c);
            float nx = t.Right + Theme.S(18), nw = Theme.Measure(g, it.Name, Theme.H2).Width;
            return new RectangleF(nx + nw + Theme.S(8), c.Y + Theme.S(40), Theme.S(20), Theme.S(20));
        }

        int IndexAt(Point p)
        {
            for (int i = 0; i < items.Count; i++) if (CardRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = IndexAt(e.Location);
            if (hover.Set(i)) Anim.Start(this);
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { if (hover.Set(-1)) Anim.Start(this); base.OnMouseLeave(e); }

        public bool Step(float dt) { bool more = hover.Step(dt); Invalidate(); return more; }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            scroll = Math.Max(0, Math.Min(MaxScroll, scroll - e.Delta / 120 * Theme.S(40)));
            Invalidate();
            base.OnMouseWheel(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int i = IndexAt(e.Location);
            if (i < 0) return;
            RectangleF c = CardRect(i);
            if (MenuRect(c).Contains(e.Location) || e.Button == MouseButtons.Right)
            {
                if (MenuClicked != null) MenuClicked(i, PointToScreen(e.Location));
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            using (Graphics g = CreateGraphics())
                if (EditRect(g, c, items[i]).Contains(e.Location))
                {
                    if (EditClicked != null) EditClicked(i);
                    return;
                }
            if (CardClicked != null) CardClicked(i);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            for (int i = 0; i < items.Count; i++)
            {
                RectangleF c = CardRect(i);
                if (c.Bottom < 0 || c.Y > Height) continue;
                ServerCard it = items[i];
                Ui2.Card(g, c, i == selected, hover.Of(i));
                RectangleF t = ThumbRect(c);
                Ui2.Picture(g, it.Thumb, t, 8 * s, true);
                using (GraphicsPath tp = Theme.Round(t, 8 * s)) Theme.GlowBorder(g, tp, Color.FromArgb(120, Theme.FieldBorder), false);

                float x = t.Right + 18 * s, right = c.Right - 14 * s;
                bool hasTps = it.Tps != null && it.Tps.Count > 1 && it.TpsText != null;
                float textRight = hasTps ? right - 130 * s : right - 40 * s;
                using (SolidBrush b = new SolidBrush(it.StatusColor)) g.FillEllipse(b, x, c.Y + 18 * s, 10 * s, 10 * s);
                Theme.DrawText(g, it.Status, Theme.Ui, it.StatusColor, new RectangleF(x + 16 * s, c.Y + 12 * s, textRight - x, 22 * s), StringAlignment.Near, true);
                Theme.DrawText(g, it.Name, Theme.H2, Theme.Text, new RectangleF(x, c.Y + 34 * s, textRight - x - 26 * s, 30 * s), StringAlignment.Near, true);
                RectangleF er = EditRect(g, c, it);
                if (er.Right < textRight) Theme.DrawGlyph(g, Glyph.Edit, er, Theme.AccentBright);

                float cx = x, cy = c.Bottom - 40 * s, ch = 28 * s;
                Glyph[] gl = { Glyph.Cube, Glyph.Gear, Glyph.Players };
                string[] tx = { it.Version, it.Loader, it.Players };
                for (int k = 0; k < 3; k++)
                {
                    if (string.IsNullOrEmpty(tx[k])) continue;
                    float cw = Ui2.ChipWidth(g, gl[k], tx[k], Theme.Small);
                    if (cx + cw > textRight + 100 * s) break;
                    Ui2.Chip(g, new RectangleF(cx, cy, cw, ch), gl[k], tx[k], Theme.Small);
                    cx += cw + 10 * s;
                }

                Theme.DrawGlyph(g, Glyph.Dots, MenuRect(c), Theme.Muted);
                if (hasTps)
                {
                    Ui2.Sparkline(g, it.Tps, new RectangleF(right - 150 * s, c.Y + 16 * s, 110 * s, 30 * s), Color.FromArgb(80, 230, 130));
                    Theme.DrawText(g, "TPS", Theme.Small, Theme.TextDim, new RectangleF(right - 120 * s, c.Y + 50 * s, 120 * s, 18 * s), StringAlignment.Far, false);
                    Theme.DrawText(g, it.TpsText, Theme.Value, Theme.Text, new RectangleF(right - 120 * s, c.Y + 66 * s, 120 * s, 28 * s), StringAlignment.Far, false);
                }
            }
            if (MaxScroll > 0)
            {
                float bw = 6 * s, th = Math.Max(30 * s, Height * Height / (float)(Height + MaxScroll));
                float ty = (Height - th) * scroll / MaxScroll;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(200, Theme.Accent)))
                using (GraphicsPath p = Theme.Round(new RectangleF(Width - bw - 2 * s, ty, bw, th), bw / 2))
                    g.FillPath(b, p);
            }
        }
    }

    class CardItem
    {
        public Image Icon;
        public Glyph IconGlyph = Glyph.Puzzle;
        public string Title = "", Desc = "";
        public readonly List<KeyValuePair<Glyph, string>> Meta = new List<KeyValuePair<Glyph, string>>();
        public string[] Buttons = new string[0];
        public Glyph[] ButtonGlyphs = new Glyph[0];
        public int PrimaryButton = -1, DangerButton = -1;
        public bool Busy;
        public object Tag;
    }

    // List of cards with an icon, description, stats row and buttons (plugins, mods, backups).
    class CardListView : Skinned, IAnimated
    {
        readonly List<CardItem> items = new List<CardItem>();
        int selected = -1, hover = -1, hoverBtn = -1, scroll;
        readonly HoverFade cardFade = new HoverFade(), btnFade = new HoverFade();
        public string EmptyText = "";
        public bool Compact;
        public event Action<CardItem, int> ButtonClicked;
        public event EventHandler SelectionChanged;

        public CardListView() { SetStyle(ControlStyles.Selectable, false); }

        public List<CardItem> Items { get { return items; } }
        public CardItem SelectedItem { get { return selected >= 0 && selected < items.Count ? items[selected] : null; } }

        public void SetItems(List<CardItem> list, bool keepSelection)
        {
            object tag = keepSelection && SelectedItem != null ? SelectedItem.Tag : null;
            items.Clear();
            items.AddRange(list);
            selected = -1;
            if (tag != null) for (int i = 0; i < items.Count; i++) if (Equals(items[i].Tag, tag)) selected = i;
            if (!keepSelection) scroll = 0;
            scroll = Math.Min(scroll, MaxScroll);
            hover = hoverBtn = -1;
            Invalidate();
        }

        public void Select(int i)
        {
            selected = i;
            Invalidate();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        int ItemH { get { return Theme.S(Compact ? 74 : 108); } }
        int Gap { get { return Theme.S(10); } }
        int MaxScroll { get { return Math.Max(0, items.Count * (ItemH + Gap) - Gap - Height); } }

        RectangleF ItemRect(int i)
        {
            float bar = MaxScroll > 0 ? Theme.S(12) : 0;
            return new RectangleF(Theme.S(3), i * (ItemH + Gap) - scroll + Theme.S(3), Width - Theme.S(6) - bar - 1, ItemH - Theme.S(6));
        }

        RectangleF ButtonRect(RectangleF r, int k, int count)
        {
            float bw = Theme.S(Compact ? 130 : 150), bh = Theme.S(40), gap = Theme.S(8);
            float x = r.Right - Theme.S(14) - (count - k) * bw - (count - k - 1) * gap;
            return new RectangleF(x, r.Y + (r.Height - bh) / 2, bw, bh);
        }

        void HitTest(Point p, out int item, out int button)
        {
            item = button = -1;
            for (int i = 0; i < items.Count; i++)
            {
                RectangleF r = ItemRect(i);
                if (!r.Contains(p)) continue;
                item = i;
                for (int k = 0; k < items[i].Buttons.Length; k++)
                    if (ButtonRect(r, k, items[i].Buttons.Length).Contains(p)) button = k;
                return;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i, b;
            HitTest(e.Location, out i, out b);
            if (i != hover || b != hoverBtn)
            {
                hover = i;
                hoverBtn = b;
                bool c1 = cardFade.Set(i), c2 = btnFade.Set(b >= 0 ? i * 8 + b : -1);
                if (c1 || c2) Anim.Start(this);
            }
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = hoverBtn = -1;
            bool c1 = cardFade.Set(-1), c2 = btnFade.Set(-1);
            if (c1 || c2) Anim.Start(this);
            base.OnMouseLeave(e);
        }

        public bool Step(float dt)
        {
            bool a = cardFade.Step(dt), b = btnFade.Step(dt);
            Invalidate();
            return a || b;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            scroll = Math.Max(0, Math.Min(MaxScroll, scroll - e.Delta / 120 * Theme.S(50)));
            OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, e.X, e.Y, 0));
            Invalidate();
            base.OnMouseWheel(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int i, b;
            HitTest(e.Location, out i, out b);
            if (i < 0) return;
            if (i != selected) Select(i);
            if (b >= 0 && !items[i].Busy && ButtonClicked != null) ButtonClicked(items[i], b);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            if (items.Count == 0)
            {
                Ui2.Wrap(g, EmptyText, Theme.Ui, Theme.TextDim, new RectangleF(Width * 0.1f, Height * 0.3f, Width * 0.8f, Height * 0.5f));
                return;
            }
            for (int i = 0; i < items.Count; i++)
            {
                RectangleF r = ItemRect(i);
                if (r.Bottom < 0 || r.Y > Height) continue;
                CardItem it = items[i];
                Ui2.Card(g, r, i == selected, cardFade.Of(i));
                float isz = r.Height - 22 * s;
                RectangleF ib = new RectangleF(r.X + 12 * s, r.Y + 11 * s, isz, isz);
                using (GraphicsPath ip = Theme.Round(ib, 9 * s))
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(200, Theme.Field))) g.FillPath(b, ip);
                    Theme.GlowBorder(g, ip, Color.FromArgb(120, Theme.FieldBorder), false);
                }
                if (it.Icon != null) Ui2.Picture(g, it.Icon, RectangleF.Inflate(ib, -3 * s, -3 * s), 7 * s, it.Icon.Width <= 64);
                else
                {
                    float gs = isz * 0.5f;
                    Theme.DrawGlyph(g, it.IconGlyph, new RectangleF(ib.X + (isz - gs) / 2, ib.Y + (isz - gs) / 2, gs, gs), Theme.AccentBright);
                }

                int nb = it.Buttons.Length;
                float tx = ib.Right + 16 * s, tr = nb > 0 ? ButtonRect(r, 0, nb).X - 12 * s : r.Right - 14 * s;
                Theme.DrawText(g, it.Title, Theme.CardTitle, Theme.Text, new RectangleF(tx, r.Y + 8 * s, tr - tx, 26 * s), StringAlignment.Near, true);
                float metaY = r.Bottom - 26 * s;
                Ui2.Wrap(g, it.Desc, Theme.Ui, Theme.TextDim, new RectangleF(tx, r.Y + 34 * s, tr - tx, Math.Max(0, metaY - r.Y - 36 * s)));
                float mx = tx;
                foreach (KeyValuePair<Glyph, string> m in it.Meta)
                {
                    float gs = 14 * s;
                    if (m.Key != Glyph.None)
                    {
                        Theme.DrawGlyph(g, m.Key, new RectangleF(mx, metaY + 3 * s, gs, gs), Theme.Muted);
                        mx += gs + 5 * s;
                    }
                    float w = Theme.Measure(g, m.Value, Theme.Small).Width;
                    if (mx + w > tr) break;
                    Theme.DrawText(g, m.Value, Theme.Small, Theme.TextDim, new RectangleF(mx, metaY, w + 4 * s, 20 * s), StringAlignment.Near, false);
                    mx += w + 18 * s;
                }
                for (int k = 0; k < nb; k++)
                {
                    Glyph bg = k < it.ButtonGlyphs.Length ? it.ButtonGlyphs[k] : Glyph.None;
                    Ui2.Button(g, ButtonRect(r, k, nb), it.Buttons[k], bg, k == it.PrimaryButton, k == it.DangerButton,
                        btnFade.Of(i * 8 + k), !it.Busy);
                }
            }
            if (MaxScroll > 0)
            {
                float bw = 6 * s, th = Math.Max(30 * s, Height * Height / (float)(Height + MaxScroll));
                float ty = (Height - th) * scroll / MaxScroll;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(200, Theme.Accent)))
                using (GraphicsPath p = Theme.Round(new RectangleF(Width - bw - 2 * s, ty, bw, th), bw / 2))
                    g.FillPath(b, p);
            }
        }
    }

    // Pager: ‹ 1 2 3 … N ›
    class Pager : Skinned, IAnimated
    {
        int page = 1, count = 1;
        readonly HoverFade hover = new HoverFade();
        readonly List<KeyValuePair<RectangleF, int>> hits = new List<KeyValuePair<RectangleF, int>>();
        public event Action<int> PageChanged;

        public Pager() { SetStyle(ControlStyles.Selectable, false); Cursor = Cursors.Hand; }

        public void Set(int current, int total)
        {
            page = Math.Max(1, current);
            count = Math.Max(1, total);
            Invalidate();
        }

        List<int> Slots()
        {
            List<int> l = new List<int>();
            if (count <= 7) { for (int i = 1; i <= count; i++) l.Add(i); return l; }
            l.Add(1);
            int a = Math.Max(2, page - 1), b = Math.Min(count - 1, page + 1);
            if (page <= 3) { a = 2; b = 4; }
            if (page >= count - 2) { a = count - 3; b = count - 1; }
            if (a > 2) l.Add(0);
            for (int i = a; i <= b; i++) l.Add(i);
            if (b < count - 1) l.Add(0);
            l.Add(count);
            return l;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            for (int i = 0; i < hits.Count; i++) if (hits[i].Key.Contains(e.Location)) h = i;
            if (hover.Set(h)) Anim.Start(this);
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { if (hover.Set(-1)) Anim.Start(this); base.OnMouseLeave(e); }

        public bool Step(float dt) { bool more = hover.Step(dt); Invalidate(); return more; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            foreach (KeyValuePair<RectangleF, int> h in hits)
                if (h.Key.Contains(e.Location) && h.Value >= 1 && h.Value <= count && h.Value != page)
                {
                    page = h.Value;
                    Invalidate();
                    if (PageChanged != null) PageChanged(page);
                    return;
                }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale, sz = Math.Min(Height - 4 * s, 36 * s), gap = 8 * s;
            List<int> slots = Slots();
            float total = (slots.Count + 2) * (sz + gap) - gap, x = (Width - total) / 2, y = (Height - sz) / 2;
            hits.Clear();
            for (int i = -1; i <= slots.Count; i++)
            {
                RectangleF r = new RectangleF(x, y, sz, sz);
                int target = i < 0 ? page - 1 : i == slots.Count ? page + 1 : slots[i];
                bool cur = i >= 0 && i < slots.Count && slots[i] == page;
                float hov = hover.Of(hits.Count);
                hits.Add(new KeyValuePair<RectangleF, int>(r, i >= 0 && i < slots.Count && slots[i] == 0 ? -1 : target));
                if (i >= 0 && i < slots.Count && slots[i] == 0)
                    Theme.DrawText(g, "…", Theme.Ui, Theme.TextDim, r, StringAlignment.Center, false);
                else
                {
                    bool enabled = target >= 1 && target <= count;
                    Ui2.Button(g, r, i < 0 || i == slots.Count ? "" : slots[i].ToString(),
                        i < 0 ? Glyph.Left : i == slots.Count ? Glyph.Right : Glyph.None, cur, false, hov, enabled || cur);
                }
                x += sz + gap;
            }
        }
    }

    class ChipItem
    {
        public string Text;
        public Glyph Glyph;
        public bool More;   // with a ▾ arrow: the owner shows a menu
    }

    // Row of category chips.
    class ChipBar : Skinned, IAnimated
    {
        public readonly List<ChipItem> Items = new List<ChipItem>();
        int selected;
        readonly HoverFade hover = new HoverFade();
        readonly List<RectangleF> rects = new List<RectangleF>();
        public event Action<int, Rectangle> ItemClicked;

        public ChipBar() { SetStyle(ControlStyles.Selectable, false); Cursor = Cursors.Hand; }

        public int Selected { get { return selected; } set { selected = value; Invalidate(); } }

        public void Add(string text, Glyph glyph, bool more)
        {
            ChipItem c = new ChipItem();
            c.Text = text;
            c.Glyph = glyph;
            c.More = more;
            Items.Add(c);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            for (int i = 0; i < rects.Count; i++) if (rects[i].Contains(e.Location)) h = i;
            if (hover.Set(h)) Anim.Start(this);
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { if (hover.Set(-1)) Anim.Start(this); base.OnMouseLeave(e); }

        public bool Step(float dt) { bool more = hover.Step(dt); Invalidate(); return more; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            for (int i = 0; i < rects.Count; i++)
                if (rects[i].Contains(e.Location) && ItemClicked != null)
                {
                    RectangleF r = rects[i];
                    ItemClicked(i, RectangleToScreen(Rectangle.Round(r)));
                    return;
                }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale, x = 0;
            float[] widths = new float[Items.Count];
            float total = 0;
            for (int i = 0; i < Items.Count; i++)
            {
                ChipItem c = Items[i];
                widths[i] = Theme.Measure(g, c.Text, Theme.Ui).Width + 28 * s + (c.Glyph != Glyph.None ? 24 * s : 0) + (c.More ? 16 * s : 0);
                total += widths[i] + 6 * s;
            }
            // doesn't fit — hide the middle categories (except the selected one), "More" and the last chip stay
            bool[] hidden = new bool[Items.Count];
            int more = Items.FindIndex(delegate(ChipItem c) { return c.More; });
            for (int i = (more > 0 ? more : Items.Count - 1) - 1; i >= 2 && total > Width; i--)
            {
                if (i == selected) continue;
                hidden[i] = true;
                total -= widths[i] + 6 * s;
            }
            rects.Clear();
            for (int i = 0; i < Items.Count; i++)
            {
                ChipItem c = Items[i];
                float w = widths[i];
                if (hidden[i]) { rects.Add(RectangleF.Empty); continue; }
                RectangleF r = new RectangleF(x, 2 * s, w, Height - 4 * s - 1);
                rects.Add(r);
                Ui2.Button(g, r, "", Glyph.None, i == selected, false, hover.Of(i), true);
                float tx = r.X + 14 * s;
                if (c.Glyph != Glyph.None)
                {
                    float gs = 18 * s;
                    Theme.DrawGlyph(g, c.Glyph, new RectangleF(tx, r.Y + (r.Height - gs) / 2, gs, gs), i == selected ? Color.White : Theme.AccentBright);
                    tx += gs + 8 * s;
                }
                Theme.DrawText(g, c.Text, Theme.Ui, i == selected ? Color.White : Theme.Text, new RectangleF(tx, r.Y, r.Right - tx, r.Height), StringAlignment.Near, false);
                if (c.More)
                {
                    float gs = 12 * s;
                    Theme.DrawGlyph(g, Glyph.Chevron, new RectangleF(r.Right - 22 * s, r.Y + (r.Height - gs) / 2, gs, gs), i == selected ? Color.White : Theme.Text);
                }
                x += w + 6 * s;
            }
        }
    }

    // Details of the selected plugin or mod.
    class DetailView : Skinned
    {
        public Image Icon, Gallery;
        public Glyph IconGlyph = Glyph.Puzzle;
        public string Title = "", Badge = "", Summary = "", DescTitle = "", EmptyText = "";
        public readonly List<KeyValuePair<Glyph, string>> Rows = new List<KeyValuePair<Glyph, string>>();
        public bool HasItem;

        public DetailView() { SetStyle(ControlStyles.Selectable, false); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintBackdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale;
            if (!HasItem)
            {
                Ui2.Wrap(g, EmptyText, Theme.Ui, Theme.TextDim, new RectangleF(0, Height * 0.35f, Width, Height * 0.3f));
                return;
            }
            float isz = 80 * s;
            RectangleF ib = new RectangleF(0, 0, isz, isz);
            using (GraphicsPath ip = Theme.Round(ib, 10 * s))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(200, Theme.Field))) g.FillPath(b, ip);
                Theme.GlowBorder(g, ip, Color.FromArgb(120, Theme.FieldBorder), false);
            }
            if (Icon != null) Ui2.Picture(g, Icon, RectangleF.Inflate(ib, -3 * s, -3 * s), 8 * s, Icon.Width <= 64);
            else Theme.DrawGlyph(g, IconGlyph, RectangleF.Inflate(ib, -isz / 4, -isz / 4), Theme.AccentBright);

            float tx = isz + 16 * s;
            Theme.DrawText(g, Title, Theme.H2, Theme.Text, new RectangleF(tx, 0, Width - tx, 30 * s), StringAlignment.Near, true);
            float y = 32 * s;
            if (!string.IsNullOrEmpty(Badge))
            {
                float bw = Theme.Measure(g, Badge, Theme.Small).Width + 18 * s;
                RectangleF br = new RectangleF(tx, y, bw, 22 * s);
                using (GraphicsPath bp = Theme.Round(br, 6 * s))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(200, Theme.PrimaryBottom)))
                    g.FillPath(b, bp);
                Theme.DrawText(g, Badge, Theme.Small, Color.White, br, StringAlignment.Center, false);
            }

            y = isz + 12 * s;
            if (!string.IsNullOrEmpty(Summary))
            {
                SizeF sz;
                using (StringFormat f = new StringFormat()) sz = g.MeasureString(Summary, Theme.Ui, (int)Width, f);
                float sh = Math.Min(sz.Height + 2 * s, Theme.Ui.GetHeight(g) * 3 + 4 * s);
                Ui2.Wrap(g, Summary, Theme.Ui, Theme.TextDim, new RectangleF(0, y, Width, sh));
                y += sh + 12 * s;
            }
            if (Gallery != null)
            {
                float gh = Math.Min(130 * s, Width * 0.36f);
                RectangleF gr = new RectangleF(0, y, Width, gh);
                Ui2.Picture(g, Gallery, gr, 9 * s, false);
                using (GraphicsPath gp = Theme.Round(gr, 9 * s)) Theme.GlowBorder(g, gp, Color.FromArgb(120, Theme.FieldBorder), false);
                y += gh + 14 * s;
            }
            foreach (KeyValuePair<Glyph, string> row in Rows)
            {
                if (y + 24 * s > Height) break;
                float gs = 16 * s;
                Theme.DrawGlyph(g, row.Key, new RectangleF(0, y + 3 * s, gs, gs), Theme.AccentBright);
                Theme.DrawText(g, row.Value, Theme.Ui, Theme.Text, new RectangleF(26 * s, y, Width - 26 * s, 22 * s), StringAlignment.Near, true);
                y += 26 * s;
            }
            if (!string.IsNullOrEmpty(DescTitle) && y + 50 * s < Height)
            {
                y += 6 * s;
                Theme.DrawText(g, DescTitle, Theme.CardTitle, Theme.Text, new RectangleF(0, y, Width, 24 * s), StringAlignment.Near, false);
                y += 28 * s;
            }
        }
    }
}
