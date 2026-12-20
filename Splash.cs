// Helper windows for effects: the startup splash (on its own thread so the animation doesn't freeze while the main
// window is being built) and the "ghost" for smooth maximize/restore of the main window.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace McPanel
{
    static class Splash
    {
        static SplashForm form;
        static readonly ManualResetEvent ready = new ManualResetEvent(false);

        public static bool Active { get { return form != null && !form.IsDisposed; } }

        public static void Show()
        {
            Thread t = new Thread(delegate()
            {
                try
                {
                    form = new SplashForm();
                    form.HandleCreated += delegate { ready.Set(); };
                    Application.Run(form);
                }
                catch { }
                finally { ready.Set(); }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
            ready.WaitOne(3000);
        }

        // The main window is ready: the splash waits out its minimum time, fades and calls reveal on the owner's thread.
        public static void Finish(Control owner, Action reveal)
        {
            SplashForm f = form;
            if (f == null || f.IsDisposed) { reveal(); return; }
            try
            {
                f.BeginInvoke(new Action(delegate
                {
                    f.RequestFinish(delegate
                    {
                        try { owner.BeginInvoke(reveal); } catch { }
                    });
                }));
            }
            catch { reveal(); }
        }
    }

    // Splash: pixel background of the current theme, pulsing logo, pixel progress bar and stages.
    class SplashForm : Form
    {
        const double MinSeconds = 1.5, FadeIn = 0.2, FadeOut = 0.28;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        static int S(float v) { return Theme.S(v); }

        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly DateTime start = DateTime.Now;
        readonly Bitmap bg, logo;
        readonly Font brand, sub, small;
        readonly Color accent, accentBright, text, textDim, field;
        readonly float[] px = new float[28], py = new float[28], pv = new float[28], ps = new float[28];
        Action onFinish;
        DateTime finishAt = DateTime.MaxValue;
        float progress;

        public SplashForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            Opacity = 0;
            Text = MainForm.AppName;
            Size = new Size(S(520), S(320));
            BackColor = Theme.WindowBack;
            accent = Theme.Accent; accentBright = Theme.AccentBright; text = Theme.Text; textDim = Theme.TextDim; field = Theme.Field;
            // own fonts and images: GDI+ objects are not shared between threads
            brand = new Font("Segoe UI Black", 24F);
            sub = new Font("Segoe UI", 10.5F);
            small = new Font("Segoe UI", 9F);
            bg = BuildBackground();
            logo = Logo.Create(Theme.Kind);   // own copy of the logo in the theme colour (splash thread)
            Random rnd = new Random(11);
            for (int i = 0; i < px.Length; i++)
            {
                px[i] = (float)rnd.NextDouble();
                py[i] = (float)rnd.NextDouble();
                pv[i] = 0.06f + (float)rnd.NextDouble() * 0.12f;
                ps[i] = rnd.Next(2) == 0 ? 2 : 3;
            }
            timer.Interval = 15;
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        Bitmap BuildBackground()
        {
            int w = Width, h = Height;
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (Bitmap art = Art.Render(Theme.Kind))
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                // a piece of the lower half of the landscape, where the structure and hills are
                Rectangle src = new Rectangle(10, 110, 300, 185);
                g.DrawImage(art, new Rectangle(0, 0, w, h), src, GraphicsUnit.Pixel);
                g.PixelOffsetMode = PixelOffsetMode.Default;
                using (LinearGradientBrush shade = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                    Color.FromArgb(150, Theme.PanelFill), Color.FromArgb(225, Theme.PanelFill), 90f))
                    g.FillRectangle(shade, 0, 0, w, h);
            }
            return b;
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

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
        }

        public void RequestFinish(Action done)
        {
            onFinish = done;
            DateTime earliest = start.AddSeconds(MinSeconds);
            finishAt = earliest > DateTime.Now ? earliest : DateTime.Now;
        }

        void Tick()
        {
            double el = (DateTime.Now - start).TotalSeconds;
            // bar: evenly to 90% over the minimum time, the last 10% when the main window is ready
            bool finishing = fading || (onFinish != null && el >= MinSeconds - 0.3);
            float target = finishing ? 1f : (float)Math.Min(0.9, el / MinSeconds * 0.9);
            progress += (target - progress) * 0.2f;

            if (DateTime.Now >= finishAt && onFinish != null)
            {
                Action a = onFinish;
                onFinish = null;
                a();   // the main window starts to appear while the splash fades out
                finishAt = DateTime.Now;
                fading = true;
            }
            if (fading)
            {
                double f = (DateTime.Now - finishAt).TotalSeconds / FadeOut;
                if (f >= 1) { timer.Stop(); Close(); return; }
                Opacity = 1 - f;
            }
            else Opacity = Math.Min(1, el / FadeIn);
            if (el > 20 && !fading) { timer.Stop(); Close(); return; }   // safety net: the main window never reported it was ready
            Invalidate();
        }

        bool fading;

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(bg, 0, 0);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale, w = Width, h = Height;
            double el = (DateTime.Now - start).TotalSeconds;

            // particles rise upwards
            for (int i = 0; i < px.Length; i++)
            {
                float y = (float)((py[i] - el * pv[i]) % 1.0);
                if (y < 0) y += 1;
                int a = (int)(140 * Math.Sin(y * Math.PI));
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Math.Max(0, a), accentBright)))
                    g.FillRectangle(b, px[i] * w, y * h, ps[i] * s, ps[i] * s);
            }

            // logo with a pulsing glow
            float ls = 92 * s, lx = (w - ls) / 2, ly = 34 * s;
            float pulse = (float)(0.5 + 0.5 * Math.Sin(el * 4.2));
            for (int k = 3; k >= 1; k--)
            {
                float r = ls / 2 + k * 9 * s * (0.7f + 0.3f * pulse);
                using (SolidBrush halo = new SolidBrush(Color.FromArgb((int)(18 + 16 * pulse), accent)))
                    g.FillEllipse(halo, w / 2 - r, ly + ls / 2 - r, r * 2, r * 2);
            }
            if (logo != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(logo, lx, ly, ls, ls);
            }
            else Theme.DrawGlyph(g, Glyph.Cube, new RectangleF(lx, ly, ls, ls), accentBright);

            Theme.DrawText(g, "SM Host", brand, text, new RectangleF(0, 136 * s, w, 46 * s), StringAlignment.Center, false);
            Theme.DrawText(g, L.T("Сервер Minecraft в один щелчок", "One-click Minecraft server"), sub, textDim,
                new RectangleF(0, 182 * s, w, 24 * s), StringAlignment.Center, false);

            // pixel progress bar: segments fill up, the current one flickers
            int segs = 26;
            float bx = 70 * s, bw = w - 140 * s, by = 228 * s, bh = 12 * s, gap = 3 * s;
            float sw = (bw - gap * (segs - 1)) / segs;
            int filled = (int)(progress * segs);
            for (int i = 0; i < segs; i++)
            {
                RectangleF r = new RectangleF(bx + i * (sw + gap), by, sw, bh);
                Color c = i < filled ? Theme.Lerp(accent, accentBright, i / (float)segs)
                        : i == filled ? Color.FromArgb((int)(90 + 120 * pulse), accentBright)
                        : Color.FromArgb(150, field);
                using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, r);
            }
            using (Pen p = new Pen(Color.FromArgb(120, accent), Math.Max(1f, s)))
                g.DrawRectangle(p, bx - 3 * s, by - 3 * s, bw + 6 * s, bh + 6 * s);
            string stage = progress < 0.35f ? L.T("Загрузка серверов…", "Loading servers…")
                         : progress < 0.8f ? L.T("Подготовка интерфейса…", "Preparing the interface…")
                         : L.T("Почти готово…", "Almost ready…");
            Theme.DrawText(g, stage, small, textDim, new RectangleF(0, 250 * s, w, 22 * s), StringAlignment.Center, false);

            using (GraphicsPath border = Theme.Round(new RectangleF(1, 1, w - 3, h - 3), 12 * s))
                Theme.GlowBorder(g, border, accentBright, false);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                bg.Dispose();
                if (logo != null) logo.Dispose();
                brand.Dispose(); sub.Dispose(); small.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // Snapshot of the main window for smooth maximize/restore. The ghost window covers the whole animation area once
    // (transparent around the snapshot), and each frame only the snapshot rectangle inside changes:
    // resizing the window itself every frame is slow and choppy. Frames are drawn with hardware StretchBlt.
    class ResizeGhost : Form
    {
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll")] static extern bool SetBrushOrgEx(IntPtr hdc, int x, int y, IntPtr old);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int sw, int sh, int rop);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr region, uint flags);

        static readonly Color Key = Color.FromArgb(255, 1, 254, 2);   // transparency key colour: the UI never uses it
        readonly Bitmap shot;
        IntPtr srcDc, hbmp, oldBmp;
        BufferedGraphics buffer;
        public bool Smooth = true;   // HALFTONE (smoothing); if a frame takes too long — plain stretching

        public ResizeGhost(Bitmap shot, Rectangle area)
        {
            this.shot = shot;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Key;
            TransparencyKey = Key;
            Bounds = area;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000;      // WS_EX_NOACTIVATE: doesn't take focus
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            srcDc = CreateCompatibleDC(IntPtr.Zero);
            hbmp = shot.GetHbitmap();
            oldBmp = SelectObject(srcDc, hbmp);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (buffer != null) buffer.Render(e.Graphics);
            else e.Graphics.Clear(Key);
        }

        // Draws the snapshot into rectangle r (coordinates inside the ghost). Returns the frame time in ms.
        public double DrawFrame(Rectangle r) { return DrawFrame(r, true); }

        // An invisible test frame at the largest size: if smoothing can't keep up with the screen, turn it off up front.
        public void Probe(Rectangle biggest)
        {
            double ms = DrawFrame(biggest, false);
            if (ms > 8) Smooth = false;
        }

        double DrawFrame(Rectangle r, bool show)
        {
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            using (Graphics wg = CreateGraphics())
            {
                if (buffer == null) buffer = BufferedGraphicsManager.Current.Allocate(wg, ClientRectangle);
                Graphics g = buffer.Graphics;
                g.Clear(Key);
                IntPtr hdc = g.GetHdc();
                try
                {
                    SetStretchBltMode(hdc, Smooth ? 4 : 3);   // HALFTONE : COLORONCOLOR
                    if (Smooth) SetBrushOrgEx(hdc, 0, 0, IntPtr.Zero);
                    StretchBlt(hdc, r.X, r.Y, r.Width, r.Height, srcDc, 0, 0, shot.Width, shot.Height, 0x00CC0020);
                }
                finally { g.ReleaseHdc(hdc); }
                if (show) buffer.Render(wg);
            }
            return sw.Elapsed.TotalMilliseconds;
        }

        // Waits for the next screen frame (DWM composition) — an even animation step without a timer.
        public static void WaitFrame()
        {
            try { if (DwmFlush() == 0) return; } catch { }
            System.Threading.Thread.Sleep(8);
        }

        // Repaints the window with all child controls right away (without waiting for the message queue).
        public static void RedrawNow(IntPtr hwnd)
        {
            RedrawWindow(hwnd, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0004 | 0x0080 | 0x0100);   // INVALIDATE | ERASE | ALLCHILDREN | UPDATENOW
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (buffer != null) buffer.Dispose();
                shot.Dispose();
            }
            if (srcDc != IntPtr.Zero)
            {
                SelectObject(srcDc, oldBmp);
                DeleteDC(srcDc);
                srcDc = IntPtr.Zero;
            }
            if (hbmp != IntPtr.Zero) { DeleteObject(hbmp); hbmp = IntPtr.Zero; }
            base.Dispose(disposing);
        }
    }
}
