// SM Host: a Minecraft server panel, one portable exe.
// Creates servers of different versions and loaders (see Catalog.cs, Installer.cs), keeps their list
// (Servers.cs), runs servers as child processes (several at once, see Runs.cs), reads the console and sends commands.
// The look (themes, controls, background) lives in Skin.cs.
// Built with the C# 5 compiler from .NET Framework 4 (see build.ps1).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Media;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("SM Host")]
[assembly: System.Reflection.AssemblyProduct("SM Host")]
[assembly: System.Reflection.AssemblyDescription("SM Host - a Minecraft server in one click")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 SkorpiS, MAKASIN, Kernaz, Kot_Tvoego_Druga. MIT License.")]
[assembly: System.Reflection.AssemblyVersion("1.3.1.0")]

namespace McPanel
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            L.Load();
            Theme.Apply(Theme.ParseKind(L.Get("theme")));
            // Hidden mode for checking the look: --preview <theme> <ru
            if (args.Length >= 4 && args[0] == "--preview")
            {
                Preview(args);
                return;
            }
            string id = Application.ExecutablePath.ToLowerInvariant().GetHashCode().ToString("X");
            // --wait-mutex: the program restarts itself (language change) while the old copy is still closing
            bool wait = Array.IndexOf(args, "--wait-mutex") >= 0;
            using (Mutex m = new Mutex(false, "McPanel_" + id))
            {
                bool owned;
                try { owned = m.WaitOne(wait ? 15000 : 0); }
                catch (AbandonedMutexException) { owned = true; }
                if (!owned)
                {
                    MessageBox.Show(L.T("Программа уже запущена.", "The program is already running."), MainForm.AppName);
                    return;
                }
                // GitHub, Modrinth and Fabric require TLS 1.2 (3072) or 1.3 (12288).
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 12288); }
                catch { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }
                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Scale = g.DpiX / 96f;
                Splash.Show();   // splash on its own thread while the main window is being built
                Application.Run(new MainForm());
                m.ReleaseMutex();
            }
        }

        static void Preview(string[] args)
        {
            // "night>deep": open in one theme and switch to another on the fly
            string[] themes = args[1].Split('>');
            Theme.Apply(Theme.ParseKind(themes[0]));
            L.SetLanguage(args[2]);
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            int w = 1320, h = 880;
            Page page = Page.Home;
            List<string> rest = new List<string>();
            string dialog = null, overflowFile = null, loaderArg = null;
            int scroll = 0;
            for (int i = 4; i < args.Length; i++)
            {
                if (args[i].StartsWith("dialog=")) dialog = args[i].Substring(7);
                else if (args[i].StartsWith("scroll=")) int.TryParse(args[i].Substring(7), out scroll);
                else if (args[i].StartsWith("loader=")) loaderArg = args[i].Substring(7);
                else if (args[i].StartsWith("overflow=")) overflowFile = args[i].Substring(9);
                else if (args[i].StartsWith("langcheck="))
                {
                    // appends English strings that have no translation in the current language to this file
                    string missingFile = args[i].Substring(10);
                    L.Missing = delegate(string en) { try { File.AppendAllText(missingFile, en.Replace("\n", "\\n") + "\r\n", Encoding.UTF8); } catch { } };
                }
                else if (args[i].StartsWith("page=")) page = (Page)Enum.Parse(typeof(Page), args[i].Substring(5), true);
                else rest.Add(args[i]);
            }
            if (rest.Count >= 2) { int.TryParse(rest[0], out w); int.TryParse(rest[1], out h); }
            MainForm f = new MainForm(true);
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-30000, -30000);
            f.ShowInTaskbar = false;
            f.Show();
            f.Size = new Size(Theme.S(w), Theme.S(h));
            Application.DoEvents();
            f.PreparePreview(page);
            if (themes.Length > 1) f.ApplyTheme(Theme.ParseKind(themes[1]), false);
            Application.DoEvents();
            if (dialog != null)
            {
                ServerInfo demo = f.Current;
                if (demo == null) { demo = new ServerInfo(); demo.Name = "Demo"; }
                Form d;
                if (dialog == "create")
                {
                    Catalog.LoadDemo();
                    CreateDialog c = new CreateDialog(@"X:\SM Host demo", "https://aka.ms/MinecraftEULA");
                    if (loaderArg != null) c.PreviewSelect(Catalog.ParseLoader(loaderArg));
                    d = c;
                }
                else if (dialog == "props")
                {
                    // a temporary server.properties with every known key, so that every row is shown
                    ServerInfo s = new ServerInfo();
                    s.Name = demo.Name;
                    s.Dir = Path.Combine(Path.GetTempPath(), "smhost-preview-props");
                    Directory.CreateDirectory(s.Dir);
                    File.WriteAllText(Path.Combine(s.Dir, "server.properties"), PropsDialog.SampleFile());
                    d = new PropsDialog(s, true);
                }
                else d = new ScheduleDialog(demo);
                using (d)
                {
                    d.StartPosition = FormStartPosition.Manual;
                    d.Location = new Point(-30000, -30000);
                    d.Show();
                    Application.DoEvents();
                    if (d is PropsDialog && scroll > 0) { ((PropsDialog)d).PreviewScroll(Theme.S(scroll)); Application.DoEvents(); }
                    using (Bitmap b = new Bitmap(d.ClientSize.Width, d.ClientSize.Height))
                    {
                        d.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size));
                        b.Save(args[3], ImageFormat.Png);
                    }
                    if (overflowFile != null) CheckOverflow(d, overflowFile, "dialog=" + dialog);
                }
                return;
            }
            f.SavePreview(args[3]);
            if (overflowFile != null) CheckOverflow(f, overflowFile, "page=" + page);
        }

        // --preview overflow=<file>: appends controls whose text is wider (or taller) than the control.
        static void CheckOverflow(Control root, string file, string where)
        {
            StringBuilder report = new StringBuilder();
            float s = Theme.Scale;
            using (Graphics g = root.CreateGraphics())
            {
                Stack<Control> todo = new Stack<Control>();
                todo.Push(root);
                while (todo.Count > 0)
                {
                    Control c = todo.Pop();
                    foreach (Control child in c.Controls) todo.Push(child);
                    if (c == root || !c.Visible || string.IsNullOrEmpty(c.Text)) continue;
                    float tw = Theme.Measure(g, c.Text, c.Font).Width, need = 0;
                    NeonButton b = c as NeonButton;
                    GlowLabel l = c as GlowLabel;
                    if (b != null)
                    {
                        float icon = b.Glyph == Glyph.None ? 0 : Math.Min(20 * s, c.Height - 12 * s);
                        need = tw + icon + (icon > 0 ? 10 * s : 0) + 12 * s;
                    }
                    else if (c is NeonCheck) need = tw + 30 * s;
                    else if (c is NeonCombo) need = tw + 40 * s;
                    else if (l != null && l.Wrap)
                    {
                        float h = g.MeasureString(c.Text, c.Font, c.Width).Height;
                        if (h > c.Height + 1) report.AppendLine(string.Format("{0}\tGlowLabel(wrap)\th {1:0}>{2}\t{3}", where, h, c.Height, c.Text.Replace("\n", " ")));
                        continue;
                    }
                    else if (l != null) need = tw;
                    else continue;
                    if (need > c.Width) report.AppendLine(string.Format("{0}\t{1}\tw {2:0}>{3}\t{4}", where, c.GetType().Name, need, c.Width, c.Text.Replace("\n", " ")));
                }
            }
            if (report.Length > 0) File.AppendAllText(file, report.ToString(), Encoding.UTF8);
        }
    }

    enum State { NoServer, Installing, Stopped, Starting, Running, Stopping }

    partial class MainForm : Form, IBackdropHost, IAnimated
    {
        public const string AppName = "SM Host";
        const string EulaUrl = "https://aka.ms/MinecraftEULA";
        const string OptiFineUrl = "https://optifine.net/downloads";
        const string GcFlags =
            "-XX:+UseG1GC -XX:+ParallelRefProcEnabled -XX:MaxGCPauseMillis=200 " +
            "-XX:+UnlockExperimentalVMOptions -XX:+DisableExplicitGC -XX:+AlwaysPreTouch " +
            "-XX:G1NewSizePercent=30 -XX:G1MaxNewSizePercent=40 -XX:G1HeapRegionSize=8M " +
            "-XX:G1ReservePercent=20 -XX:G1HeapWastePercent=5 -XX:G1MixedGCCountTarget=4 " +
            "-XX:InitiatingHeapOccupancyPercent=15 -XX:G1MixedGCLiveThresholdPercent=90 " +
            "-XX:G1RSetUpdatingPauseTimePercent=5 -XX:SurvivorRatio=32 " +
            "-XX:+PerfDisableSharedMem -XX:MaxTenuringThreshold=1";

        static Color ConsoleText { get { return Theme.ConsoleText; } }
        static readonly Color ConsoleWarn = Color.FromArgb(255, 205, 100);
        static readonly Color ConsoleError = Color.FromArgb(255, 120, 130);
        static readonly Color ConsoleEcho = Color.FromArgb(110, 220, 255);
        static readonly Color ConsolePanel = Color.FromArgb(90, 255, 140);

        readonly string exeDir;
        ServerInfo current;         // selected server; null while there are none
        readonly List<string> history = new List<string>();
        int historyIndex;
        bool loading;               // fields are being filled by code, no need to save
        int defaultMemory = 4;

        State state = State.NoServer;   // what the window shows: the selected server's state or "installing"
        bool closeAfterExit;

        // TAB completion
        string tabPrefix;
        List<string> tabCandidates;
        int tabIndex = -1;

        // animations
        bool fadingClose;
        bool wasMinimized;
        System.Windows.Forms.Timer fadeTimer;

        // look
        Bitmap art;
        Bitmap backdrop;
        Rectangle minRect, maxRect, closeRect;
        int hoverCap = -1, downCap = -1;
        System.Windows.Forms.Timer drainTimer, infoTimer;

        public Bitmap Backdrop { get { return backdrop; } }

        static int S(float v) { return Theme.S(v); }
        int TitleHeight { get { return S(40); } }
        string serverDir { get { return current == null ? null : current.Dir; } }

        readonly bool previewMode;

        public MainForm() : this(false) { }

        public MainForm(bool preview)
        {
            previewMode = preview;
            exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            if (preview) DemoRegistry();   // screenshots must not show real servers, addresses or paths
            else Registry.Load(exeDir);
            current = Registry.Find(Registry.ActiveDir);
            if (Registry.Servers.Count > 0 && !preview) Registry.Save();   // so that other copies of the program also see the server in the program folder

            using (Graphics g = CreateGraphics()) Theme.Scale = g.DpiX / 96f;
            art = Art.Render(Theme.Kind);

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            DoubleBuffered = true;
            BackColor = Theme.WindowBack;
            Text = AppName;
            Font = Theme.Ui;
            Opacity = 0;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            MinimumSize = new Size(Math.Min(S(1120), wa.Width), Math.Min(S(800), wa.Height));
            Size = new Size(Math.Min(S(1320), wa.Width), Math.Min(S(880), wa.Height));
            StartPosition = FormStartPosition.CenterScreen;
            SetThemeIcon();

            loading = true;   // until RefreshServerUi: filling the fields must not overwrite the selected server's memory and address
            BuildControls();

            int totalGb = TotalRamGb();
            memoryBox.Maximum = Math.Max(2, Math.Min(32, totalGb - 2));
            defaultMemory = Math.Max(2, Math.Min(Math.Min(6, memoryBox.Maximum), totalGb / 2));
            memoryBox.Value = defaultMemory;

            Installer.Note = delegate(string text) { Ui(delegate { Log(text, ConsoleText); }); };
            Installer.Progress = delegate(string text)
            {
                Ui(delegate { if (state == State.Installing) statusLabel.Text = L.T("Установка: ", "Installing: ") + text; });
            };

            RefreshServerUi();
            SetState(current == null ? State.NoServer : State.Stopped);
            ShowPage(Page.Home);

            drainTimer = new System.Windows.Forms.Timer();
            drainTimer.Interval = 100;
            drainTimer.Tick += delegate { DrainLines(); };
            drainTimer.Start();

            infoTimer = new System.Windows.Forms.Timer();
            infoTimer.Interval = 1000;
            infoTimer.Tick += delegate { UpdateInfo(); };
            infoTimer.Start();

            FormClosing += OnFormClosing;
            if (!previewMode) ShortcutIcons.UpdateAsync(Theme.Kind);   // shortcut icon in the theme colour
            Load += delegate
            {
                if (!Splash.Active) { StartFadeIn(); return; }
                Splash.Finish(this, delegate { StartFadeIn(); Activate(); });
            };
            if (!previewMode) Shown += delegate { BeginInvoke(new Action(StartAutoServers)); };

            if (current == null)
                Log(L.T("Серверов пока нет. Нажмите «Создать сервер»: выберите версию и ядро, остальное программа скачает сама.", "No servers yet. Click “Create server”: pick a version and a loader, the program downloads everything else."), ConsolePanel);
            else
            {
                Log(L.T("Сервер: ", "Server: ") + current.Name + "  (" + current.Dir + ")", ConsoleEcho);
                Log(L.T("Нажмите «Запустить», чтобы включить его.", "Click “Start” to run it."), ConsolePanel);
            }
        }

        // ---------- borderless window ----------

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= 0x00020000 | 0x00010000 | 0x00080000;   // minimize, maximize, system menu
                cp.ClassStyle |= 0x00020000;                        // shadow
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int round = 2;   // rounded corners on Windows 11
                DwmSetWindowAttribute(Handle, 33, ref round, 4);
            }
            catch { }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            UpdateMaximizedBounds();
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (WindowState == FormWindowState.Normal) UpdateMaximizedBounds();
        }

        // Without the system frame a maximized window would cover the taskbar.
        void UpdateMaximizedBounds()
        {
            try
            {
                Screen sc = Screen.FromControl(this);
                Rectangle wa = sc.WorkingArea;
                MaximizedBounds = new Rectangle(wa.X - sc.Bounds.X, wa.Y - sc.Bounds.Y, wa.Width, wa.Height);
            }
            catch { }
        }

        bool suppressMinAnim;

        void AnimatedMinimize()
        {
            if (suppressMinAnim) { WindowState = FormWindowState.Minimized; return; }
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 16;
            t.Tick += delegate
            {
                double next = Opacity - 0.12;
                if (next <= 0)
                {
                    t.Stop(); t.Dispose();
                    suppressMinAnim = true;
                    WindowState = FormWindowState.Minimized;
                    suppressMinAnim = false;
                    Opacity = 1;
                }
                else Opacity = next;
            };
            t.Start();
        }

        bool resizing;   // maximize/restore animation in progress

        // Maximize and restore: a snapshot of the window smoothly stretches to the new size, then the real window shows up.
        void AnimateResize(bool toMax)
        {
            if (resizing) return;
            FormWindowState targetState = toMax ? FormWindowState.Maximized : FormWindowState.Normal;
            if (!Anim.Enabled || !Visible || WindowState == FormWindowState.Minimized || previewMode)
            {
                WindowState = targetState;
                return;
            }
            Rectangle from = Bounds;
            Rectangle to = toMax ? Screen.FromControl(this).WorkingArea : RestoreBounds;
            if (to.Width <= 0 || to.Height <= 0) { WindowState = targetState; return; }
            Bitmap shot = new Bitmap(Math.Max(1, Width), Math.Max(1, Height));
            try { DrawToBitmap(shot, new Rectangle(0, 0, shot.Width, shot.Height)); }
            catch { shot.Dispose(); WindowState = targetState; return; }

            resizing = true;
            Rectangle area = Rectangle.Union(from, to);
            try
            {
                using (ResizeGhost ghost = new ResizeGhost(shot, area))
                {
                    ghost.Show(this);
                    ghost.Probe(Local(to.Width * to.Height > from.Width * from.Height ? to : from, area));
                    ghost.DrawFrame(Local(from, area));   // the first frame matches the window
                    ResizeGhost.WaitFrame();
                    Opacity = 0;

                    // frames follow the screen refresh, position follows real time (ease-out)
                    const double grow = 0.14, fade = 0.09;
                    Stopwatch sw = Stopwatch.StartNew();
                    while (true)
                    {
                        double t = Math.Min(1.0, sw.Elapsed.TotalSeconds / grow);
                        float k = Anim.EaseOut((float)t);
                        Rectangle r = new Rectangle(
                            (int)Math.Round(from.X + (to.X - from.X) * k), (int)Math.Round(from.Y + (to.Y - from.Y) * k),
                            (int)Math.Round(from.Width + (to.Width - from.Width) * k), (int)Math.Round(from.Height + (to.Height - from.Height) * k));
                        double ms = ghost.DrawFrame(Local(r, area));
                        if (ms > 10 && ghost.Smooth) ghost.Smooth = false;   // safety net: if a frame is too slow, drop the smoothing but keep the pace
                        ResizeGhost.WaitFrame();
                        if (t >= 1) break;
                    }

                    WindowState = targetState;   // the real window is laid out under the snapshot
                    Opacity = 1;
                    ResizeGhost.RedrawNow(Handle);
                    sw.Restart();
                    while (true)
                    {
                        double t = sw.Elapsed.TotalSeconds / fade;
                        if (t >= 1) break;
                        ghost.Opacity = 1 - Anim.EaseOut((float)t);
                        ResizeGhost.WaitFrame();
                    }
                    ghost.Close();
                }
            }
            catch
            {
                Opacity = 1;
                if (WindowState != targetState) WindowState = targetState;
            }
            finally { resizing = false; }
        }

        static Rectangle Local(Rectangle r, Rectangle area)
        {
            return new Rectangle(r.X - area.X, r.Y - area.Y, r.Width, r.Height);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0112 && !suppressMinAnim)   // WM_SYSCOMMAND
            {
                int sc = m.WParam.ToInt32() & 0xFFF0;
                if (sc == 0xF020)   // SC_MINIMIZE (taskbar button / Win+D)
                {
                    AnimatedMinimize();
                    return;
                }
                // SC_MAXIMIZE / SC_RESTORE: double click on the top bar, Win+↑/↓, window menu
                if (sc == 0xF030 && WindowState == FormWindowState.Normal) { AnimateResize(true); return; }
                if (sc == 0xF120 && WindowState == FormWindowState.Maximized) { AnimateResize(false); return; }
            }
            if (m.Msg == 0x0084)   // WM_NCHITTEST: drag by the header and resize by the edges
            {
                int lp = unchecked((int)(long)m.LParam);
                Point p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                int hit = HitTest(p);
                if (hit != 0)
                {
                    m.Result = (IntPtr)hit;
                    return;
                }
            }
            base.WndProc(ref m);
        }

        int HitTest(Point p)
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            if (WindowState != FormWindowState.Maximized)
            {
                int b = S(6);
                bool l = p.X < b, r = p.X >= w - b, t = p.Y < b, bt = p.Y >= h - b;
                if (t && l) return 13;
                if (t && r) return 14;
                if (bt && l) return 16;
                if (bt && r) return 17;
                if (l) return 10;
                if (r) return 11;
                if (t) return 12;
                if (bt) return 15;
            }
            if (p.Y < S(58) && p.X < minRect.X) return 2;              // top bar
            if (p.X < SideW && p.Y < S(104)) return 2;                 // logo in the sidebar
            return 0;
        }

        int CapAt(Point p)
        {
            if (minRect.Contains(p)) return 0;
            if (maxRect.Contains(p)) return 1;
            if (closeRect.Contains(p)) return 2;
            return -1;
        }

        void InvalidateCaption()
        {
            Invalidate(new Rectangle(0, 0, ClientSize.Width, TitleHeight));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int c = CapAt(e.Location);
            if (c != hoverCap) { hoverCap = c; Anim.Start(this); InvalidateCaption(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hoverCap != -1) { hoverCap = -1; Anim.Start(this); InvalidateCaption(); }
            base.OnMouseLeave(e);
        }

        // Smooth highlight of the caption buttons.
        readonly float[] capT = new float[3];

        public bool Step(float dt)
        {
            bool more = false;
            for (int i = 0; i < 3; i++)
            {
                float target = i == hoverCap ? 1 : 0;
                capT[i] = Anim.Approach(capT[i], target, dt, i == hoverCap ? 0.1f : 0.2f);
                more |= capT[i] != target;
            }
            InvalidateCaption();
            return more;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            downCap = e.Button == MouseButtons.Left ? CapAt(e.Location) : -1;
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            int c = CapAt(e.Location);
            if (e.Button == MouseButtons.Left && c >= 0 && c == downCap)
            {
                if (c == 0) AnimatedMinimize();
                else if (c == 1) AnimateResize(WindowState != FormWindowState.Maximized);
                else Close();
            }
            downCap = -1;
            base.OnMouseUp(e);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            InvalidateCaption();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized)
            {
                wasMinimized = true;
                return;
            }
            if (wasMinimized && WindowState == FormWindowState.Normal)
            {
                wasMinimized = false;
                StartFadeIn();
            }
            if (console != null) DoLayout();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            if (backdrop != null) g.DrawImageUnscaled(backdrop, 0, 0);
            else g.Clear(BackColor);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle[] caps = { minRect, maxRect, closeRect };
            for (int i = 0; i < 3; i++)
            {
                Rectangle r = caps[i];
                float ct = Anim.EaseOut(capT[i]);
                if (ct > 0)
                    using (SolidBrush b = new SolidBrush(i == 2 ? Color.FromArgb((int)(215 * ct), 200, 55, 80) : Color.FromArgb((int)(70 * ct), Theme.CapHover)))
                        g.FillRectangle(b, r);
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, k = 5.5f * Theme.Scale;
                using (Pen p = new Pen(Theme.AccentBright, 1.5f * Theme.Scale))
                {
                    if (i == 0) g.DrawLine(p, cx - k, cy + k * 0.6f, cx + k, cy + k * 0.6f);
                    else if (i == 1)
                    {
                        if (WindowState == FormWindowState.Maximized)
                        {
                            g.DrawRectangle(p, cx - k, cy - k + 3 * Theme.Scale, k * 2 - 3 * Theme.Scale, k * 2 - 3 * Theme.Scale);
                            g.DrawLines(p, new PointF[] {
                                new PointF(cx - k + 3 * Theme.Scale, cy - k), new PointF(cx + k, cy - k), new PointF(cx + k, cy + k - 3 * Theme.Scale) });
                        }
                        else g.DrawRectangle(p, cx - k, cy - k, k * 2, k * 2);
                    }
                    else
                    {
                        g.DrawLine(p, cx - k, cy - k, cx + k, cy + k);
                        g.DrawLine(p, cx + k, cy - k, cx - k, cy + k);
                    }
                }
            }
        }

        // ---------- background jobs ----------

        internal void Ui(Action action)
        {
            try { BeginInvoke(action); } catch { }
        }

        // Runs long work in the background; meanwhile the window is in the "installing" state.
        int backgroundJobs;   // there can be several background jobs (e.g. two autostarts downloading Java)

        void Background(string status, Func<object> work, Action<object> done, Action failed)
        {
            backgroundJobs++;
            SetState(State.Installing);
            statusLabel.Text = status;
            Thread t = new Thread(delegate()
            {
                object result = null;
                string error = null;
                try { result = work(); }
                catch (Exception ex) { error = ex.Message; }
                Ui(delegate
                {
                    backgroundJobs--;
                    if (backgroundJobs <= 0) { backgroundJobs = 0; SetState(StateOf(current)); }
                    if (error != null)
                    {
                        Log(L.T("Не получилось: ", "Failed: ") + error, ConsoleError);
                        if (failed != null) failed();
                        return;
                    }
                    done(result);
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        // ---------- servers: creating and switching ----------

        // Where new servers go by default.
        string BaseDir()
        {
            if (ServerInfo.Load(exeDir) != null)   // the program sits in a server folder: put new servers next to it
                return Path.Combine(Path.GetDirectoryName(exeDir) ?? exeDir, "SM Host Servers");
            return Path.Combine(exeDir, "Servers");
        }

        void CreateServerClicked()
        {
            if (state == State.Installing) return;
            if (!Environment.Is64BitOperatingSystem)
            {
                Warn(L.T("Нужна 64-разрядная Windows: современные серверы Minecraft на 32-разрядной системе не работают.", "64-bit Windows is required: modern Minecraft servers don't run on a 32-bit system."));
                return;
            }
            if (Catalog.Loaded)
            {
                ShowCreateDialog();
                return;
            }
            Log(L.T("Загружаю список версий и ядер...", "Loading the list of versions and loaders..."), ConsoleText);
            Background(L.T("Загрузка списка версий...", "Loading versions..."),
                delegate { Catalog.Load(); return null; },
                delegate { ShowCreateDialog(); },
                delegate { Log(L.T("Проверьте подключение к интернету и попробуйте ещё раз.", "Check your internet connection and try again."), ConsoleError); });
        }

        void ShowCreateDialog()
        {
            InstallJob job;
            using (CreateDialog dlg = new CreateDialog(BaseDir(), EulaUrl))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                job = dlg.Job;
            }
            try
            {
                job.Dir = Path.GetFullPath(job.Dir).TrimEnd('\\');
                Directory.CreateDirectory(job.Dir);
            }
            catch (Exception ex)
            {
                Warn(L.T("Не удалось создать папку: ", "Could not create the folder: ") + ex.Message);
                return;
            }
            Log(L.T("Создаю сервер «", "Creating server “") + job.Name + L.T("» в папке ", "” in folder ") + job.Dir, ConsolePanel);
            Background(L.T("Установка...", "Installing..."),
                delegate { return Installer.Install(job); },
                delegate(object result)
                {
                    ServerInfo s = (ServerInfo)result;
                    if (Registry.Find(s.Dir) == null) Registry.Servers.Add(s);
                    Activate(s);
                    Log(L.T("Сервер «", "Server “") + s.Name + L.T("» готов. Нажмите «Запустить».", "” is ready. Click “Start”."), ConsolePanel);
                    if (s.Loader == Loader.OptiFine)
                        Log(L.T("OptiFine игроки ставят себе сами: кнопка «OptiFine для игроков» справа открывает официальную страницу загрузки.", "Players install OptiFine themselves: the “OptiFine for players” button on the right opens the official download page."), ConsolePanel);
                    Log(L.T("Чтобы друзья могли зайти через интернет: установите Playit.gg (кнопка справа), создайте на сайте туннель ", "To let friends join over the internet: install Playit.gg (button on the right), create a tunnel on the site for ") +
                        L.T("Minecraft Java на 127.0.0.1, порт ", "Minecraft Java to 127.0.0.1, port ") + ServerPort() + L.T(", и вставьте его адрес в поле «Адрес для друзей».", ", and paste its address into “Address for friends”."), ConsolePanel);
                },
                delegate { Log(L.T("Проверьте интернет и создайте сервер ещё раз. Недокачанную папку ", "Check your internet and create the server again. The incomplete folder ") + job.Dir + L.T(" можно удалить.", " can be deleted."), ConsoleError); });
        }

        // Makes a server the selected one and shows its settings.
        void Activate(ServerInfo s)
        {
            ServerInfo prev = current;
            current = s;
            Registry.ActiveDir = s.Dir;
            Registry.Save();
            if (s.MemoryGb <= 0)
            {
                s.MemoryGb = defaultMemory;
                s.Save();
            }
            if (prev == null && generalLog.Count > 0)
            {
                // messages written before the first server existed move to its console
                LogOf(s).InsertRange(0, generalLog);
                generalLog.Clear();
            }
            ShowRunView();
            RefreshServerUi();
            SetState(StateOf(s));
        }

        void RefreshServerUi()
        {
            loading = true;
            bool opti = current != null && current.Loader == Loader.OptiFine;
            bool vanilla = current != null && (current.Loader == Loader.Vanilla || opti);
            bool paper = current != null && current.Loader == Loader.Paper;
            passwordCheck.Text = vanilla ? L.T("Пароль для входа (нет на Vanilla)", "Login password (not on Vanilla)")
                : paper ? L.T("Пароль для входа (на Paper — плагином со страницы «Плагины»)", "Login password (on Paper — use a plugin from the Plugins page)")
                : L.T("Пароль для входа", "Login password");
            if (current != null)
            {
                memoryBox.Value = current.MemoryGb > 0 ? current.MemoryGb : defaultMemory;
                addressBox.Text = current.Address;
                addressBox.CaretToEnd();
                passwordCheck.Checked = current.Password;
            }
            else passwordCheck.Checked = false;
            Text = current == null ? AppName : AppName + " — " + current.Name;
            loading = false;
            RefreshCards();
            pluginsPage.ServerChanged();
            modsPage.ServerChanged();
            if (page == Page.Settings) LoadProps();
            if (page == Page.Backups || (page == Page.Servers && tabs.Selected == 3)) RefreshBackups();
            UpdateLanLabel();
            RebuildBackdrop();
        }

        void SwitchTo(ServerInfo target)
        {
            SaveConfig();
            Activate(target);
            if (LogOf(target).Count == 0)
            {
                Log(L.T("Сервер: ", "Server: ") + target.Name + "  (" + target.Dir + ")", ConsoleEcho);
                Log(L.T("Нажмите «Запустить», чтобы включить его.", "Click “Start” to run it."), ConsolePanel);
            }
        }

        // Turns the password mod of the selected server on or off.
        void TogglePassword(bool on)
        {
            if (current == null) return;
            ServerInfo s = current;
            string file = s.PasswordMod.Length > 0 ? Path.Combine(s.Dir, "mods", s.PasswordMod) : null;
            try
            {
                if (!on)
                {
                    if (file != null && File.Exists(file))
                    {
                        if (File.Exists(file + ".disabled")) File.Delete(file + ".disabled");
                        File.Move(file, file + ".disabled");
                    }
                    s.Password = false;
                    s.Save();
                    Log(L.T("Пароль выключен. Изменение вступит в силу при следующем запуске сервера.", "Password turned off. Takes effect on the next server start."), ConsolePanel);
                    if (s.ReadProp("online-mode", "true") == "false")
                        Log(L.T("Внимание: пиратские аккаунты разрешены, поэтому теперь любой может зайти под чужим ником.", "Warning: cracked accounts are allowed, so now anyone can join under someone else's name."), ConsoleWarn);
                    return;
                }
                if (file != null && File.Exists(file + ".disabled") && !File.Exists(file)) File.Move(file + ".disabled", file);
                if (file != null && File.Exists(file))
                {
                    s.Password = true;
                    s.Save();
                    Log(L.T("Пароль включён. Игроки вводят /register пароль пароль при первом входе и /login пароль при следующих.", "Password turned on. Players type /register password password on first join and /login password after that."), ConsolePanel);
                    return;
                }
            }
            catch (Exception ex)
            {
                Warn(L.T("Не удалось изменить мод с паролями: ", "Could not change the password mod: ") + ex.Message);
                passwordCheck.Checked = s.Password;
                return;
            }

            Log(L.T("Скачиваю мод с паролями для ", "Downloading the password mod for ") + s.Name + "...", ConsoleText);
            Background(L.T("Установка мода...", "Installing the mod..."),
                delegate { return Installer.InstallPasswordMod(s); },
                delegate(object result)
                {
                    string name = (string)result;
                    if (name == null)
                    {
                        if (current == s) passwordCheck.Checked = false;
                        Log(L.T("Для ", "No server-side password mod for ") + Catalog.Title(s.Loader) + " " + s.McVersion + L.T(" нет серверного мода с паролями.", "."), ConsoleWarn);
                        return;
                    }
                    s.PasswordMod = name;
                    s.Password = true;
                    s.Save();
                    if (current == s) passwordCheck.Checked = true;
                    Log(L.T("Пароль включён (мод ", "Password turned on (mod ") + name + L.T("). Вступит в силу при следующем запуске сервера.", "). Takes effect on the next server start."), ConsolePanel);
                },
                delegate { if (current == s) passwordCheck.Checked = false; });
        }

        // ---------- start and stop ----------

        void SubmitCommand()
        {
            string cmd = commandBox.Text.Trim();
            if (cmd.Length == 0) return;
            if (proc == null)
            {
                Log(L.T("Сервер не запущен: команду некому отправить.", "The server isn't running: there's nobody to send the command to."), ConsoleWarn);
                return;
            }
            if (cmd.StartsWith("/")) cmd = cmd.Substring(1);
            history.Add(cmd);
            historyIndex = history.Count;
            commandBox.Clear();
            Log("> " + cmd, ConsoleEcho);
            if (cmd == "stop")
            {
                CurRun.RestartPending = false;
                StopServer();
            }
            else SendCommand(cmd);
        }

        static readonly string[] KnownCmds = {
            "ban", "ban-ip", "banlist", "bossbar", "clear", "clone", "data", "datapack",
            "debug", "deop", "difficulty", "effect", "enchant", "execute", "fill",
            "forceload", "function", "gamemode", "gamerule", "give", "help", "kick",
            "kill", "list", "locate", "loot", "me", "msg", "op", "pardon", "pardon-ip",
            "perf", "place", "playsound", "publish", "recipe", "reload", "save-all",
            "save-off", "save-on", "say", "schedule", "scoreboard", "seed", "setblock",
            "setworldspawn", "spawnpoint", "spectate", "spreadplayers", "stop",
            "stopsound", "summon", "tag", "team", "teleport", "tell", "tellraw",
            "time", "title", "tp", "trigger", "weather", "whitelist", "worldborder"
        };

        void OnCommandKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                tabPrefix = null; tabCandidates = null; tabIndex = -1;
                SubmitCommand();
            }
            else if (e.KeyCode == Keys.Tab)
            {
                e.SuppressKeyPress = true;
                DoTabComplete();
            }
            else if (e.KeyCode == Keys.Up && history.Count > 0)
            {
                e.SuppressKeyPress = true;
                tabPrefix = null; tabCandidates = null; tabIndex = -1;
                if (historyIndex > 0) historyIndex--;
                commandBox.Text = history[historyIndex];
                commandBox.CaretToEnd();
            }
            else if (e.KeyCode == Keys.Down && history.Count > 0)
            {
                e.SuppressKeyPress = true;
                tabPrefix = null; tabCandidates = null; tabIndex = -1;
                if (historyIndex < history.Count - 1)
                {
                    historyIndex++;
                    commandBox.Text = history[historyIndex];
                }
                else
                {
                    historyIndex = history.Count;
                    commandBox.Clear();
                }
                commandBox.CaretToEnd();
            }
            else
            {
                tabPrefix = null; tabCandidates = null; tabIndex = -1;
            }
        }

        void DoTabComplete()
        {
            string raw = commandBox.Text;
            bool hasSlash = raw.StartsWith("/");
            string text = hasSlash ? raw.Substring(1) : raw;
            if (tabCandidates == null)
            {
                tabPrefix = text;
                tabCandidates = new List<string>();
                string lower = tabPrefix.ToLowerInvariant();
                foreach (string cmd in KnownCmds)
                    if (cmd.StartsWith(lower)) tabCandidates.Add(cmd);
                foreach (string p in players.Names)
                    if (p.ToLowerInvariant().StartsWith(lower)) tabCandidates.Add(p);
                tabIndex = -1;
            }
            if (tabCandidates.Count == 0) return;
            tabIndex = (tabIndex + 1) % tabCandidates.Count;
            commandBox.Text = (hasSlash ? "/" : "") + tabCandidates[tabIndex];
            commandBox.CaretToEnd();
        }

        void PlayerCommand(string format, string name)
        {
            if (name == null || proc == null) return;
            string cmd = string.Format(format, name);
            Log("> " + cmd, ConsoleEcho);
            SendCommand(cmd);
        }

        bool IsOp(string dir, string playerName)
        {
            try
            {
                string opsFile = Path.Combine(dir, "ops.json");
                if (!File.Exists(opsFile)) return false;
                string json = File.ReadAllText(opsFile, Encoding.UTF8);
                // look for the name without parsing JSON, to avoid extra dependencies
                return json.IndexOf("\"" + playerName + "\"", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }

        void ToggleOp(string name)
        {
            if (name == null || proc == null || current == null) return;
            bool isOp = IsOp(current.Dir, name);
            string cmd = (isOp ? "deop " : "op ") + name;
            Log("> " + cmd, ConsoleEcho);
            SendCommand(cmd);
        }

        void MessagePlayer(string name)
        {
            if (name == null || proc == null) return;
            using (MsgDialog dlg = new MsgDialog(name))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string msg = dlg.Message;
                if (msg.Length == 0) return;
                string cmd = "msg " + name + " " + msg;
                Log("> " + cmd, ConsoleEcho);
                SendCommand(cmd);
            }
        }

        void RecreateWorld()
        {
            if (proc != null || current == null) return;
            ServerInfo s = current;
            string stopFirst = L.T("Сначала остановите сервер.", "Stop the server first.");
            if (WarnIfBusy(s, stopFirst)) return;
            string levelName = s.ReadProp("level-name", "world");
            // on Paper the Nether and the End are separate folders — they must be recreated too, or they stay from the old world
            List<string> folders = WorldBackup.Folders(s);
            if (folders.Count == 0)
            {
                Warn(L.T("Мир ещё не создавался (папка «", "The world hasn't been created yet (folder “") + levelName + L.T("» не найдена).", "” not found)."));
                return;
            }
            DialogResult r = MessageBox.Show(this,
                L.T("Удалить мир (", "Delete the world (") + string.Join(", ", folders.ToArray()) + L.T(") и создать новый при следующем запуске?\n\nПапки уйдут в Корзину — оттуда их можно восстановить, пока Корзину не очистили.", ") and generate a new one on the next start?\n\nThe folders go to the Recycle Bin and can be restored from there until it is emptied."),
                AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;
            // while the question was open, a restart after a crash could have started the server
            if (WarnIfBusy(s, stopFirst)) return;
            worldBusy.Add(s);   // deleting shows system windows, and timers keep running meanwhile
            try
            {
                foreach (string f in folders)
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(Path.Combine(s.Dir, f),
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                Log(L.T("Мир «", "World “") + levelName + L.T("» удалён (в Корзину). При следующем запуске сервер сгенерирует новый.", "” deleted (to the Recycle Bin). The server will generate a new one on the next start."), ConsolePanel);
            }
            catch (Exception ex) { Warn(L.T("Не удалось удалить папку мира: ", "Could not delete the world folder: ") + ex.Message); }
            finally { worldBusy.Remove(s); }
        }

        void PlayBell()
        {
            try { SystemSounds.Asterisk.Play(); } catch { }
        }

        // The theme changes on the fly: palette, background, control colours and old console lines; the choice is remembered.
        void ApplyTheme(ThemeKind kind) { ApplyTheme(kind, true); }

        internal void ApplyTheme(ThemeKind kind, bool remember)
        {
            if (kind == Theme.Kind) return;
            Color oldConsole = Theme.ConsoleText, oldText = Theme.Text, oldDim = Theme.TextDim;
            Theme.Apply(kind);
            if (remember)
            {
                L.Set("theme", kind.ToString());
                ShortcutIcons.UpdateAsync(kind);
            }
            Bitmap oldArt = art;
            art = Art.Render(kind);
            if (oldArt != null) oldArt.Dispose();
            ClearThumbs();
            SetThemeIcon();
            BackColor = Theme.WindowBack;
            console.ReplaceColor(oldConsole, Theme.ConsoleText);
            RecolorLogs(oldConsole, Theme.ConsoleText);
            foreach (Control c in Controls)
            {
                if (!(c is GlowLabel || c is NeonTextBox || c is NeonCheck || c is NeonCombo)) continue;
                if (c.ForeColor.ToArgb() == oldText.ToArgb()) c.ForeColor = Theme.Text;
                else if (c.ForeColor.ToArgb() == oldDim.ToArgb()) c.ForeColor = Theme.TextDim;
            }
            if (state == State.Stopped) statusLabel.DotColor = Theme.Accent;
            else if (state == State.NoServer) statusLabel.DotColor = Theme.Muted;
            if (themeCombo.SelectedIndex != (int)kind)
            {
                loading = true;
                themeCombo.SetItems(themeCombo.Items.ToArray(), (int)kind);
                loading = false;
            }
            RefreshCards();
            RebuildBackdrop();
        }

        // Window and taskbar icon: the logo in the current theme's colour.
        // Only our own previous icon is freed: the default WinForms icon is shared by every window of the program.
        Icon themeIcon;

        void SetThemeIcon()
        {
            try
            {
                Icon fresh = Logo.WindowIcon(Theme.Kind);
                if (fresh == null) return;
                Icon old = themeIcon;
                themeIcon = fresh;
                Icon = fresh;
                if (old != null) old.Dispose();
            }
            catch { }
        }

        // The language is saved in the settings and applied by restarting: strings are read when the window is created.
        void ChangeLanguage(string code)
        {
            L.Set("lang", code);
            if (runs.Count == 0 && state != State.Installing && backingUp.Count == 0)
            {
                try { Process.Start(Application.ExecutablePath, "--wait-mutex"); }
                catch (Exception ex)
                {
                    Warn(L.T("Не удалось перезапустить программу: ", "Could not restart the program: ") + ex.Message);
                    return;
                }
                Close();
            }
            else
            {
                // said in the new language, since that is the one the user picked
                string[] next = {
                    "Язык сменится на русский при следующем запуске программы.",
                    "The language will switch to English the next time the program starts.",
                    "Мова зміниться на українську під час наступного запуску програми.",
                    "El idioma cambiará a español la próxima vez que se inicie el programa.",
                    "O idioma mudará para português na próxima vez que o programa for aberto." };
                Log(next[Math.Max(0, Array.IndexOf(L.Codes, code))], ConsolePanel);
            }
        }

        // Demo "server running" state for screenshots of the look (--preview switch).
        // Made-up servers for --preview; their folders are on a non-existent drive, so nothing is read from disk.
        static void DemoRegistry()
        {
            Registry.Servers.Clear();
            string[][] demo = {
                new string[] { L.T("Выживание", "Survival"), "survival" },
                new string[] { L.T("Творческий", "Creative"), "creative" } };
            Loader[] loaders = { Loader.Fabric, Loader.Paper };
            for (int i = 0; i < demo.Length; i++)
            {
                ServerInfo s = new ServerInfo();
                s.Name = demo[i][0];
                s.Dir = @"X:\SM Host demo\" + demo[i][1];
                s.Loader = loaders[i];
                s.McVersion = "1.21.11";
                s.MemoryGb = 6;
                Registry.Servers.Add(s);
            }
            Registry.ActiveDir = Registry.Servers[0].Dir;
        }

        public void PreparePreview(Page p)
        {
            infoTimer.Stop();
            drainTimer.Stop();
            state = State.Running;
            Color green = Color.FromArgb(80, 230, 130);
            statusLabel.Text = L.T("Работает", "Running");
            statusLabel.DotColor = green;
            uptimeLabel.Text = L.T("Запущен: 2 ч 14 мин", "Up: 2 h 14 min");
            homeStart.Enabled = false;
            homeStop.Enabled = homeRestart.Enabled = sendButton.Enabled = srvStop.Enabled = true;
            srvPrimary.Text = L.T("Перезапустить сервер", "Restart server");
            srvPrimary.Glyph = Glyph.Restart;
            srvDelete.Enabled = memoryBox.Enabled = recreateWorldButton.Enabled = false;
            backupButton.Enabled = true;

            console.Clear();
            Log(L.T("Запуск сервера «Выживание» (память до 6 ГБ)...", "Starting server “Survival” (memory up to 6 GB)..."), ConsolePanel);
            string[] demo = {
                "[12:04:01] [main/INFO]: Loading Minecraft 1.21.11 with Fabric Loader 0.17.2",
                "[12:04:03] [Server thread/INFO]: Starting minecraft server version 1.21.11",
                "[12:04:03] [Server thread/INFO]: Loading properties",
                "[12:04:04] [Server thread/INFO]: Starting Minecraft server on *:25565",
                "[12:04:05] [Server thread/WARN]: **** SERVER IS RUNNING IN OFFLINE/INSECURE MODE!",
                "[12:04:07] [Server thread/INFO]: Preparing level \"world\"",
                "[12:04:11] [Server thread/INFO]: Done (6.912s)! For help, type \"help\"",
                "[12:06:42] [Server thread/INFO]: SkorpiS joined the game",
                "[12:07:15] [Server thread/INFO]: MAKASIN joined the game",
                L.T("[12:09:30] [Server thread/INFO]: <SkorpiS> всем привет!", "[12:09:30] [Server thread/INFO]: <SkorpiS> hi everyone!"),
                "[12:10:48] [Server thread/INFO]: Kernaz joined the game",
                "[12:11:02] [Server thread/INFO]: Kot_Tvoego_Druga joined the game" };
            foreach (string d in demo) console.AppendLine(d, d.Contains("/WARN]") ? ConsoleWarn : ConsoleText);
            Log("> say Hello", ConsoleEcho);
            ClearPlayers();
            // demo "servers" are the program itself: the selected one and, if there is one, another in the background
            Random rnd = new Random(5);
            for (int k = 0; k < Math.Min(2, Registry.Servers.Count); k++)
            {
                ServerInfo s = k == 0 ? current : (Registry.Servers[0] == current ? Registry.Servers[1] : Registry.Servers[0]);
                if (s == null) continue;
                ServerRun r = new ServerRun(s);
                r.Proc = Process.GetCurrentProcess();
                r.State = State.Running;
                runs[s] = r;
                for (int i = 0; i < 40; i++) r.Tps.Add(Math.Min(20, 18.6 + i * 0.03 + rnd.NextDouble() * 0.5));
                if (k == 0)
                {
                    tpsChart.SetData(r.Tps);
                    foreach (string n in new string[] { "SkorpiS", "MAKASIN", "Kernaz", "Kot_Tvoego_Druga" }) AddPlayer(r, n);
                    ShowTps(r, 19.98);
                }
                else foreach (string n in new string[] { "Kate", "Max" }) r.Players.Add(n);
            }
            SetTile(1, "2.1 / 4" + L.T(" ГБ", " GB"), Color.Empty);
            SetMemFraction(2.1f / 4f);
            SetTile(3, "14%", Color.Empty);
            UpdatePlayersHeader();
            RefreshCards();
            pluginsPage.Demo();
            modsPage.Demo();
            ShowPage(p);
            nav.Snap();
        }

        public void SavePreview(string path)
        {
            using (Bitmap b = new Bitmap(ClientSize.Width, ClientSize.Height))
            {
                DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
                b.Save(path, ImageFormat.Png);
            }
            runs.Clear();
        }

        static bool ParseNum(string s, out double v)
        {
            return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        void StartFadeIn()
        {
            Opacity = 0;
            fadeTimer = new System.Windows.Forms.Timer();
            fadeTimer.Interval = 16;
            fadeTimer.Tick += delegate
            {
                double next = Opacity + 0.07;
                if (next >= 1.0) { Opacity = 1; fadeTimer.Stop(); fadeTimer.Dispose(); fadeTimer = null; }
                else Opacity = next;
            };
            fadeTimer.Start();
        }

        // Stops every server; the window closes when the last one has stopped and world backups are finished (CloseWhenIdle).
        void StopAllAndClose()
        {
            closeAfterExit = true;
            foreach (ServerRun run in new List<ServerRun>(runs.Values))
            {
                run.RestartPending = false;
                StopRun(run);
            }
            if (backingUp.Count > 0) Log(L.T("Программа закроется, когда будет готова копия мира.", "The program will close when the world backup is finished."), ConsolePanel);
        }

        // Closes the window once nothing holds it any more. While a dialog is open the window is disabled:
        // then it closes on a later tick of infoTimer.
        void CloseWhenIdle()
        {
            if (closeAfterExit && !fadingClose && runs.Count == 0 && backingUp.Count == 0 && CanFocus) Close();
        }

        void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (fadingClose) return;   // the animation is done — allow closing
            if (e.CloseReason != CloseReason.WindowsShutDown)
                foreach (Form f in OwnedForms)
                {
                    ImportPackDialog import = f as ImportPackDialog;
                    if (import != null && import.Importing) { e.Cancel = true; import.RefuseClose(); return; }
                }
            SaveConfig();
            if (state == State.Installing && e.CloseReason != CloseReason.WindowsShutDown)
            {
                if (!closeAfterExit)
                {
                    // an installation can run while other servers are running: they must not be left without a window
                    string ask = runs.Count > 0
                        ? L.T("Идёт установка, и работают серверы: ", "Installation is in progress and servers are running: ") + runs.Count +
                          L.T(". Прервать установку, остановить серверы и закрыть программу?", ". Abort the installation, stop the servers and close the program?")
                        : L.T("Идёт установка. Прервать её и закрыть программу?", "Installation is in progress. Abort it and close the program?");
                    DialogResult q = MessageBox.Show(this, ask, AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                    if (q != DialogResult.Yes) { e.Cancel = true; return; }
                    if (runs.Count == 0 && backingUp.Count == 0) return;
                    StopAllAndClose();
                    e.Cancel = runs.Count > 0 || backingUp.Count > 0;
                    return;
                }
                if (runs.Count > 0) { e.Cancel = true; return; }
                if (backingUp.Count == 0) return;
            }

            if (runs.Count > 0 && e.CloseReason != CloseReason.WindowsShutDown)
            {
                e.Cancel = true;
                if (closeAfterExit)
                {
                    // closing again while the servers are stopping: one of them hangs
                    DialogResult k = MessageBox.Show(this,
                        L.T("Серверы ещё останавливаются. Завершить их принудительно?\nНесохранённые изменения миров за последние минуты могут пропасть.", "The servers are still stopping. Kill them?\nUnsaved world changes from the last few minutes may be lost."),
                        AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                    if (k == DialogResult.Yes)
                        foreach (ServerRun run in runs.Values) { try { run.Proc.Kill(); } catch { } }
                    return;
                }
                string text;
                if (runs.Count == 1)
                {
                    ServerInfo only = null;
                    foreach (ServerInfo s in runs.Keys) only = s;
                    text = L.T("Сервер «", "Server “") + only.Name + L.T("» сейчас работает. Остановить его и закрыть программу?", "” is running. Stop it and close the program?");
                }
                else text = L.T("Сейчас работают серверы: ", "Servers running right now: ") + runs.Count + L.T(". Остановить все и закрыть программу?", ". Stop them all and close the program?");
                DialogResult r = MessageBox.Show(this, text, AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;
                StopAllAndClose();
                return;
            }

            if (backingUp.Count > 0 && e.CloseReason != CloseReason.WindowsShutDown)
            {
                if (!closeAfterExit)
                {
                    DialogResult q = MessageBox.Show(this,
                        L.T("Сейчас копируется мир. Закрыть программу, когда копия будет готова?", "A world backup is in progress. Close the program when it is finished?"),
                        AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (q != DialogResult.Yes) { e.Cancel = true; return; }
                    // while the question was open the backup could have finished and started a server that waited for it
                    if (runs.Count > 0 || backingUp.Count > 0)
                    {
                        StopAllAndClose();
                        e.Cancel = true;
                        return;
                    }
                }
                else
                {
                    // closing again while the backup is still being made
                    DialogResult q = MessageBox.Show(this,
                        L.T("Копия мира ещё не готова. Прервать копирование и закрыть программу?\nНезаконченная копия не сохранится.", "The world backup is not finished yet. Abort it and close the program?\nThe unfinished copy will not be kept."),
                        AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                    if (q != DialogResult.Yes) { e.Cancel = true; return; }
                    if (runs.Count > 0) { StopAllAndClose(); e.Cancel = true; return; }
                    WorldBackup.Cancel = true;
                }
            }

            if (e.CloseReason == CloseReason.WindowsShutDown)
            {
                foreach (ServerRun run in runs.Values)
                    if (run.State != State.Stopping || run.StopPending) SendTo(run, "stop");
                DateTime until = DateTime.Now.AddSeconds(20);
                foreach (ServerRun run in runs.Values)
                {
                    try { run.Proc.WaitForExit((int)Math.Max(0, (until - DateTime.Now).TotalMilliseconds)); } catch { }
                }
                return;
            }

            // smooth close
            e.Cancel = true;
            fadingClose = true;
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 16;
            t.Tick += delegate
            {
                double next = Opacity - 0.08;
                if (next <= 0) { t.Stop(); t.Dispose(); Close(); }
                else Opacity = next;
            };
            t.Start();
        }

        // ---------- console and state ----------

        void SetState(State s)
        {
            state = s;
            Color gray = Theme.Muted, amber = Color.FromArgb(255, 190, 80);
            switch (s)
            {
                case State.NoServer:
                    statusLabel.Text = L.T("Сервер не создан", "No server yet");
                    statusLabel.DotColor = gray;
                    break;
                case State.Installing:
                    statusLabel.Text = L.T("Установка...", "Installing...");
                    statusLabel.DotColor = amber;
                    break;
                case State.Stopped:
                    statusLabel.Text = L.T("Остановлен", "Stopped");
                    statusLabel.DotColor = Theme.Accent;
                    break;
                case State.Starting:
                    statusLabel.Text = L.T("Запускается...", "Starting...");
                    statusLabel.DotColor = amber;
                    break;
                case State.Running:
                    statusLabel.Text = L.T("Работает", "Running");
                    statusLabel.DotColor = Color.FromArgb(80, 230, 130);
                    break;
                case State.Stopping:
                    statusLabel.Text = L.T("Останавливается...", "Stopping...");
                    statusLabel.DotColor = amber;
                    break;
            }
            statusLabel.Invalidate();
            bool created = current != null && s != State.Installing;
            bool modded = current != null && (current.Loader == Loader.Fabric || current.Loader == Loader.Forge || current.Loader == Loader.NeoForge);
            bool idle = s == State.Stopped || s == State.NoServer;
            homeStart.Text = current == null ? L.T("Создать сервер", "Create server") : L.T("Запустить", "Start");
            homeStart.Glyph = current == null ? Glyph.Plus : Glyph.Play;
            homeStart.Enabled = idle;
            homeStop.Enabled = srvStop.Enabled = s == State.Starting || s == State.Running || s == State.Stopping;
            homeRestart.Enabled = s == State.Running;
            srvPrimary.Text = s == State.Running ? L.T("Перезапустить сервер", "Restart server") : (current == null ? L.T("Создать сервер", "Create server") : L.T("Запустить сервер", "Start server"));
            srvPrimary.Glyph = s == State.Running ? Glyph.Restart : Glyph.Play;
            srvPrimary.Enabled = idle || s == State.Running;
            srvSettings.Enabled = created;
            srvDelete.Enabled = s == State.Stopped && current != null;
            sendButton.Enabled = s == State.Starting || s == State.Running;
            createButton.Enabled = s != State.Installing;
            memoryBox.Enabled = s == State.Stopped;
            passwordCheck.Enabled = s == State.Stopped && modded;
            backupButton.Enabled = (s == State.Stopped || s == State.Running) && !backingUp.Contains(current);
            recreateWorldButton.Enabled = s == State.Stopped && current != null;
            foreach (NeonButton b in fileButtons) b.Enabled = created;
            copyButton.Enabled = created;
            scheduleButton.Enabled = backupScheduleButton.Enabled = created;
            UpdatePlayersHeader();
            ShowStats();
            RefreshCards();
            RebuildBackdrop();
        }

        void Warn(string text)
        {
            MessageBox.Show(this, text, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // ---------- side panel buttons ----------

        void CopyAddress()
        {
            string a = addressBox.Text.Trim();
            if (a.Length == 0)
            {
                Warn(L.T("Сначала вставьте сюда адрес туннеля, который выдал сайт playit.gg.", "First paste the tunnel address that playit.gg gave you."));
                return;
            }
            try
            {
                Clipboard.SetText(a);
                Log(L.T("Адрес скопирован: ", "Address copied: ") + a, ConsolePanel);
            }
            catch (Exception ex)
            {
                Warn(L.T("Не удалось скопировать: ", "Could not copy: ") + ex.Message);
            }
        }

        void OpenPlayit()
        {
            string[] candidates =
            {
                @"C:\Program Files\playit_gg\bin\playit-gui.exe",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), @"Programs\Playit.gg.lnk")
            };
            foreach (string c in candidates)
            {
                if (!File.Exists(c)) continue;
                OpenPath(c);
                return;
            }
            DialogResult r = MessageBox.Show(this,
                L.T("Программа Playit.gg на этом компьютере не установлена. Она нужна, чтобы друзья могли зайти через интернет.\n\n", "Playit.gg isn't installed on this computer. It lets friends join over the internet.\n\n") +
                L.T("Открыть страницу загрузки playit.gg?", "Open the playit.gg download page?"),
                AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r == DialogResult.Yes) OpenPath("https://playit.gg/download");
        }

        void OpenProperties()
        {
            string f = Path.Combine(serverDir, "server.properties");
            if (!File.Exists(f))
            {
                Warn(L.T("Файл server.properties появится после первого запуска сервера.", "server.properties appears after the first server start."));
                return;
            }
            try { Process.Start("notepad.exe", "\"" + f + "\""); }
            catch (Exception ex) { Warn(ex.Message); }
            Log(L.T("Изменения в server.properties вступают в силу после перезапуска сервера.", "Changes to server.properties take effect after a server restart."), ConsolePanel);
        }

        void OpenPath(string path)
        {
            try { Process.Start(path); }
            catch (Exception ex) { Warn(L.T("Не удалось открыть ", "Could not open ") + path + ": " + ex.Message); }
        }

        // ---------- helpers ----------

        string ReadProp(string key, string fallback)
        {
            return current == null ? fallback : current.ReadProp(key, fallback);
        }

        int ServerPort()
        {
            int port;
            return int.TryParse(ReadProp("server-port", "25565"), out port) ? port : 25565;
        }

        static bool PortBusy(int port)
        {
            try
            {
                foreach (IPEndPoint ep in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())
                    if (ep.Port == port) return true;
            }
            catch { }
            return false;
        }

        [StructLayout(LayoutKind.Sequential)]
        class MemoryStatus
        {
            public uint Length = 64;
            public uint MemoryLoad;
            public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
        }

        [DllImport("kernel32.dll")]
        static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus status);

        static int TotalRamGb()
        {
            try
            {
                MemoryStatus m = new MemoryStatus();
                if (GlobalMemoryStatusEx(m)) return (int)Math.Round(m.TotalPhys / 1073741824.0);
            }
            catch { }
            return 8;
        }

        void UpdateLanLabel()
        {
            // Home network: private ranges only; 26.x.x.x addresses are given out by Radmin VPN.
            string lan = null, radmin = null;
            if (previewMode)
            {
                lan = "192.168.1.25";      // made-up addresses for screenshots
                radmin = "26.12.34.56";
            }
            else try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation a in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        byte[] b = a.Address.GetAddressBytes();
                        bool isPrivate = b[0] == 10 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31);
                        if (isPrivate && lan == null && ni.GetIPProperties().GatewayAddresses.Count > 0) lan = a.Address.ToString();
                        else if (b[0] == 26 && radmin == null) radmin = a.Address.ToString();
                    }
                }
            }
            catch { }
            int port = ServerPort();
            string suffix = port == 25565 ? "" : ":" + port;
            string text = L.T("С этого ПК: localhost", "From this PC: localhost") + suffix +
                (lan != null ? L.T("\nИз домашней сети: ", "\nFrom home network: ") + lan + suffix : "") +
                (radmin != null ? L.T("\nЧерез Radmin VPN: ", "\nVia Radmin VPN: ") + radmin + suffix : "");
            if (text == lanText) return;
            lanText = text;
            if (backdrop != null) RebuildBackdrop();
        }

        void SaveConfig()
        {
            if (current == null || loading || addressBox == null || memoryBox == null) return;
            current.MemoryGb = memoryBox.Value;
            current.Address = addressBox.Text.Trim();
            current.Save();
        }
    }

    // CurseForge pack import window: zip file choice, API key, mod download progress.
    class ImportPackDialog : Form
    {
        static int S(float v) { return Theme.S(v); }

        readonly ServerInfo server;
        readonly NeonTextBox pathBox, keyBox;
        readonly NeonButton browseButton, importButton, closeButton;
        readonly ConsoleView log;
        readonly GlowLabel statusLabel;
        bool importing, closeRefused;
        public bool Importing { get { return importing; } }

        static readonly Color LogOk = Color.FromArgb(100, 220, 130);
        static readonly Color LogErr = Color.FromArgb(255, 120, 130);
        static Color LogInfo { get { return Theme.LogInfo; } }

        public ImportPackDialog(ServerInfo server)
        {
            this.server = server;
            AutoScaleMode = AutoScaleMode.None;
            Text = L.T("Импорт сборки CurseForge", "Import CurseForge pack");
            Font = Theme.Ui;
            BackColor = Theme.DialogBack;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(S(640), S(560));

            int x = S(18), bw = S(604);

            Controls.Add(CaptionLbl(L.T("Файл (.zip) или ссылка CurseForge share:", "File (.zip) or CurseForge share link:"), x, S(16)));
            pathBox = new NeonTextBox();
            pathBox.Name = "packPath";
            pathBox.Bounds = new Rectangle(x, S(40), bw - S(132), S(36));
            browseButton = new NeonButton(L.T("Выбрать...", "Browse..."), Glyph.Folder);
            browseButton.Bounds = new Rectangle(pathBox.Right + S(8), S(37), S(122), S(42));
            browseButton.Click += delegate
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Title = L.T("Выберите архив CurseForge сборки", "Choose a CurseForge pack archive");
                    d.Filter = L.T("CurseForge Pack (*.zip)|*.zip|Все файлы (*.*)|*.*", "CurseForge Pack (*.zip)|*.zip|All files (*.*)|*.*");
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        pathBox.Text = d.FileName;
                        pathBox.CaretToEnd();
                    }
                }
            };

            Controls.Add(CaptionLbl(L.T("CurseForge API ключ (необязательно):", "CurseForge API key (optional):"), x, S(88)));
            keyBox = new NeonTextBox();
            keyBox.Name = "cfKey";
            keyBox.Bounds = new Rectangle(x, S(112), bw, S(36));

            GlowLabel hint = new GlowLabel();
            hint.Wrap = true;
            hint.ForeColor = Theme.TextDim;
            hint.Bounds = new Rectangle(x, S(154), bw, S(42));
            hint.Text = L.T("Без ключа: zip-сборки через Modrinth (по modlist.html). Для share-ссылок ключ обязателен.\n", "Without a key: zip packs via Modrinth (from modlist.html). Share links require a key.\n") +
                        L.T("С ключом: точные версии с CurseForge, поддержка share-ссылок. Получить: console.curseforge.com", "With a key: exact versions from CurseForge, share links work. Get one at console.curseforge.com");

            importButton = new NeonButton(L.T("Импортировать", "Import"), Glyph.Play);
            importButton.Primary = true;
            importButton.Bounds = new Rectangle(x, S(202), S(200), S(42));
            importButton.Click += delegate { DoImport(); };

            statusLabel = new GlowLabel();
            statusLabel.ForeColor = Theme.TextDim;
            statusLabel.Bounds = new Rectangle(x + S(210), S(210), bw - S(210), S(26));

            Controls.Add(CaptionLbl(L.T("Лог:", "Log:"), x, S(254)));

            log = new ConsoleView();
            log.Bounds = new Rectangle(x, S(276), bw, S(224));

            closeButton = new NeonButton(L.T("Закрыть", "Close"), Glyph.None);
            closeButton.Bounds = new Rectangle(x + bw - S(130), S(508), S(133), S(42));
            closeButton.Click += delegate { Close(); };

            Controls.AddRange(new Control[] { pathBox, browseButton, keyBox, hint, importButton, statusLabel, log, closeButton });

            KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Escape && !importing) Close(); };
        }

        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(BackColor); }

        // The import writes into the server folder, so the window stays open until it is finished.
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (importing && (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.None))
            {
                e.Cancel = true;
                RefuseClose();
            }
            base.OnFormClosing(e);
        }

        // Closing was asked for during the import, here or in the main window: shows this window and says why it stays open.
        public void RefuseClose()
        {
            System.Media.SystemSounds.Beep.Play();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            if (closeRefused) return;   // one line per import is enough
            closeRefused = true;
            log.AppendLine(L.T("Импорт ещё идёт — закрыть окно и программу можно будет, когда он закончится.", "The import is still running — this window and the program can be closed when it is finished."), LogInfo);
        }

        // From the import thread to the window; if the window is gone, there is nothing to update.
        void Post(Action action)
        {
            try { BeginInvoke(action); } catch (InvalidOperationException) { }
        }

        void ImportEnded(string status)
        {
            importing = false;
            importButton.Enabled = true;
            browseButton.Enabled = true;
            closeButton.Enabled = true;
            statusLabel.Text = status;
        }

        static GlowLabel CaptionLbl(string text, int x, int y)
        {
            GlowLabel l = new GlowLabel();
            l.ForeColor = Theme.TextDim;
            l.Text = text;
            l.Bounds = new Rectangle(x, y, S(400), S(22));
            return l;
        }

        void DoImport()
        {
            if (importing) return;
            string input = pathBox.Text.Trim();
            bool isUrl = input.StartsWith("http://") || input.StartsWith("https://");
            if (!isUrl && (input.Length == 0 || !File.Exists(input)))
            {
                MessageBox.Show(this, L.T("Укажите путь к zip-архиву сборки или ссылку CurseForge share.", "Enter the path to a pack zip or a CurseForge share link."), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            importing = true;
            closeRefused = false;
            importButton.Enabled = false;
            browseButton.Enabled = false;
            closeButton.Enabled = false;
            log.Clear();

            string modsDir = Path.Combine(server.Dir, "mods");
            string serverDir = server.Dir;
            string cfKey = keyBox.Text.Trim();
            Action<string, Color> append = delegate(string text, Color color)
            {
                Post(delegate { log.AppendLine(text, color); });
            };
            Action<string> note = delegate(string text) { append(text, LogErr); };

            Thread t = new Thread(delegate()
            {
                // an exception that leaves the thread would end the whole program
                try { Import(input, isUrl, modsDir, serverDir, cfKey, append, note); }
                catch (Exception ex)
                {
                    append(L.T("Ошибка: ", "Error: ") + ex.Message, LogErr);
                    Post(delegate { ImportEnded(""); });
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        // Runs in the import thread.
        void Import(string input, bool isUrl, string modsDir, string serverDir, string cfKey, Action<string, Color> append, Action<string> note)
        {
            int ok = 0, fail = 0;
            if (isUrl)
            {
                Installer.ImportFromShareLink(input, modsDir, serverDir, cfKey,
                    server.McVersion, server.Loader.ToString().ToLowerInvariant(),
                    delegate(string msg) { Post(delegate { statusLabel.Text = msg; }); },
                    delegate(string name, bool success, string detail)
                    {
                        if (success) ok++; else fail++;
                        append((success ? "✓ " : "✗ ") + name + (detail.Length > 0 ? " — " + detail : ""), success ? LogOk : LogErr);
                        int done = ok + fail;
                        Post(delegate { statusLabel.Text = L.T("Загружено: ", "Downloaded: ") + done + "..."; });
                    }, note);
            }
            else
            {
                CfPackMeta meta;
                Post(delegate { statusLabel.Text = L.T("Читаю архив...", "Reading the archive..."); });
                try { meta = Installer.ParseCfPack(input, serverDir); }
                catch (Exception ex)
                {
                    append(L.T("Ошибка чтения архива: ", "Could not read the archive: ") + ex.Message, LogErr);
                    Post(delegate { ImportEnded(""); });
                    return;
                }
                append(L.T("Сборка: MC ", "Pack: MC ") + meta.McVersion + L.T(", ядро: ", ", loader: ") + meta.Loader +
                    L.T(", модов в manifest: ", ", mods in manifest: ") + meta.Mods.Count +
                    (meta.Slugs.Count > 0 ? L.T(", в modlist.html: ", ", in modlist.html: ") + meta.Slugs.Count : ""), LogInfo);
                if (meta.Loader != server.Loader.ToString().ToLowerInvariant())
                    append(L.T("Внимание: ядро сборки (", "Warning: the pack's loader (") + meta.Loader + L.T(") отличается от ядра сервера (", ") differs from the server's loader (") + server.Loader + ")", LogErr);
                if (meta.McVersion != server.McVersion)
                    append(L.T("Внимание: версия MC в сборке (", "Warning: the pack's MC version (") + meta.McVersion + L.T(") отличается от версии сервера (", ") differs from the server's version (") + server.McVersion + ")", LogErr);
                if (meta.BadPaths > 0) note(Installer.BadPathsNote(meta));

                // without a key ImportCfMods goes over the manifest too, and over modlist.html only if the manifest has no mods
                int total = cfKey.Length > 0 || meta.Mods.Count > 0 ? meta.Mods.Count : meta.Slugs.Count;
                Post(delegate { statusLabel.Text = L.T("Загружаю 0 из ", "Downloading 0 of ") + total + "..."; });

                Installer.ImportCfMods(meta, modsDir, cfKey, delegate(string name, bool success, string detail)
                {
                    if (success) ok++; else fail++;
                    int done = ok + fail;
                    append((success ? "✓ " : "✗ ") + name + (detail.Length > 0 ? " — " + detail : ""), success ? LogOk : LogErr);
                    Post(delegate { statusLabel.Text = L.T("Загружаю ", "Downloading ") + done + L.T(" из ", " of ") + total + "..."; });
                }, note);
            }
            Post(delegate
            {
                ImportEnded(L.T("Готово: ", "Done: ") + ok + L.T(" установлено, ", " installed, ") + fail + L.T(" пропущено", " skipped"));
                if (ok > 0) log.AppendLine(L.T("Перезапустите сервер, чтобы моды загрузились.", "Restart the server to load the mods."), LogInfo);
            });
        }
    }

    // "New server" window: loader, version, name, folder, passwords and agreeing to the Minecraft EULA.
    class CreateDialog : Form
    {
        readonly string baseDir;
        readonly List<Loader> loaders = new List<Loader>();
        readonly NeonCombo loaderCombo, versionCombo;
        readonly NeonTextBox nameBox, folderBox;
        readonly NeonCheck piratesCheck, passwordCheck, eulaCheck;
        readonly NeonButton okButton;
        readonly GlowLabel hint;
        bool updating, nameAuto = true, folderAuto = true, passwordTouched;

        public InstallJob Job;

        static int S(float v) { return Theme.S(v); }

        Loader SelectedLoader { get { return loaders[Math.Max(0, loaderCombo.SelectedIndex)]; } }

        public CreateDialog(string baseDir, string eulaUrl)
        {
            this.baseDir = baseDir;
            AutoScaleMode = AutoScaleMode.None;
            Text = L.T("Новый сервер", "New server");
            Font = Theme.Ui;
            BackColor = Theme.DialogBack;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;   // the background is drawn through a buffer, otherwise on some systems it comes out lighter than the controls
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(S(640), S(558));

            int x = S(18), w = S(604), half = S(294), x2 = x + half + S(16);

            Controls.Add(Caption(L.T("Ядро", "Loader"), x, S(16)));
            Controls.Add(Caption(L.T("Версия Minecraft", "Minecraft version"), x2, S(16)));
            loaderCombo = new NeonCombo();
            loaderCombo.Name = "loaderCombo";
            loaderCombo.Bounds = new Rectangle(x, S(40), half, S(36));
            versionCombo = new NeonCombo();
            versionCombo.Name = "versionCombo";
            versionCombo.Bounds = new Rectangle(x2, S(40), half, S(36));

            hint = new GlowLabel();
            hint.Wrap = true;
            hint.ForeColor = Theme.TextDim;
            hint.Bounds = new Rectangle(x, S(84), w, S(80));   // up to four lines: the loader description and the password rule

            Controls.Add(Caption(L.T("Название", "Name"), x, S(170)));
            nameBox = new NeonTextBox();
            nameBox.Name = "nameBox";
            nameBox.Bounds = new Rectangle(x, S(194), w, S(36));

            Controls.Add(Caption(L.T("Папка сервера", "Server folder"), x, S(240)));
            folderBox = new NeonTextBox();
            folderBox.Name = "folderBox";
            folderBox.Bounds = new Rectangle(x, S(264), w - S(136), S(36));
            NeonButton browse = new NeonButton(L.T("Обзор...", "Browse..."), Glyph.Folder);
            browse.Bounds = new Rectangle(x + w - S(128), S(261), S(131), S(42));
            browse.Click += delegate
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog())
                {
                    d.Description = L.T("Выберите пустую папку, в которой будет лежать сервер", "Choose an empty folder for the server");
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    folderAuto = false;
                    updating = true;
                    folderBox.Text = d.SelectedPath;
                    folderBox.CaretToEnd();
                    updating = false;
                }
            };

            piratesCheck = new NeonCheck(L.T("Разрешить пиратские аккаунты (вход без лицензии)", "Allow cracked accounts (no license needed)"));
            piratesCheck.Bounds = new Rectangle(x, S(318), w, S(28));
            piratesCheck.Checked = true;
            passwordCheck = new NeonCheck(L.T("Пароль для входа (защищает ники игроков)", "Login password (protects player names)"));
            passwordCheck.Bounds = new Rectangle(x, S(350), w, S(28));

            eulaCheck = new NeonCheck(L.T("Я принимаю лицензионное соглашение Minecraft (EULA)", "I accept the Minecraft license agreement (EULA)"));
            eulaCheck.Bounds = new Rectangle(x, S(400), w, S(28));
            GlowLabel link = new GlowLabel();
            link.Bounds = new Rectangle(x + S(28), S(428), w - S(28), S(24));
            link.Text = L.T("Прочитать соглашение: ", "Read the agreement: ") + eulaUrl;
            link.Font = new Font(Theme.Ui, FontStyle.Underline);
            link.ForeColor = Theme.AccentBright;
            link.Cursor = Cursors.Hand;
            link.Click += delegate
            {
                try { Process.Start(eulaUrl); } catch { }
            };

            NeonButton cancel = new NeonButton(L.T("Отмена", "Cancel"), Glyph.None);
            cancel.Bounds = new Rectangle(x + w - S(117), S(494), S(120), S(46));
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            okButton = new NeonButton(L.T("Создать", "Create"), Glyph.Play);
            okButton.Primary = true;
            okButton.Bounds = new Rectangle(cancel.Left - S(8) - S(150), S(494), S(150), S(46));
            okButton.Enabled = false;
            okButton.Click += delegate { Accept(); };

            Controls.AddRange(new Control[] {
                loaderCombo, versionCombo, hint, nameBox, folderBox, browse, piratesCheck, passwordCheck, eulaCheck, link, okButton, cancel });

            // loaders that have at least one version
            List<string> titles = new List<string>();
            int fabricIndex = 0;
            foreach (Loader l in Catalog.Loaders)
            {
                if (Catalog.VersionsFor(l).Count == 0) continue;
                if (l == Loader.Fabric) fabricIndex = loaders.Count;
                loaders.Add(l);
                titles.Add(l == Loader.OptiFine ? L.T("OptiFine (сервер Vanilla)", "OptiFine (Vanilla server)") : Catalog.Title(l));
            }
            loaderCombo.SetItems(titles, fabricIndex);
            FillVersions(null);

            loaderCombo.SelectedIndexChanged += delegate { FillVersions(versionCombo.SelectedItem); };
            versionCombo.SelectedIndexChanged += delegate { Refresh(false); };
            piratesCheck.CheckedChanged += delegate { Refresh(false); };
            passwordCheck.CheckedChanged += delegate { passwordTouched = true; };
            eulaCheck.CheckedChanged += delegate { okButton.Enabled = eulaCheck.Checked; };
            nameBox.TextChanged += delegate
            {
                if (updating) return;
                nameAuto = false;
                Refresh(true);
            };
            folderBox.TextChanged += delegate { if (!updating) folderAuto = false; };

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
            };
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
        }

        // --preview dialog=create loader=<name>: shows the dialog with this loader selected.
        internal void PreviewSelect(Loader l)
        {
            int i = loaders.IndexOf(l);
            if (i < 0) return;
            List<string> titles = new List<string>();
            foreach (Loader x in loaders) titles.Add(x == Loader.OptiFine ? L.T("OptiFine (сервер Vanilla)", "OptiFine (Vanilla server)") : Catalog.Title(x));
            loaderCombo.SetItems(titles, i);
            FillVersions(null);
        }

        static GlowLabel Caption(string text, int x, int y)
        {
            GlowLabel l = new GlowLabel();
            l.ForeColor = Theme.TextDim;
            l.Text = text;
            l.Bounds = new Rectangle(x, y, S(290), S(22));
            return l;
        }

        // The version list depends on the loader; the previous version is kept if the new loader has it too.
        void FillVersions(string keep)
        {
            List<string> versions = Catalog.VersionsFor(SelectedLoader);
            int index = keep == null ? 0 : Math.Max(0, versions.IndexOf(keep));
            versionCombo.SetItems(versions, index);
            Refresh(false);
        }

        // Updates the hint, password availability, name and folder.
        void Refresh(bool nameOnly)
        {
            Loader l = SelectedLoader;
            string mc = versionCombo.SelectedItem;
            updating = true;
            if (nameAuto && !nameOnly) nameBox.Text = Catalog.Title(l) + " " + mc;
            if (folderAuto)
            {
                folderBox.Text = Path.Combine(baseDir, SafeName(nameBox.Text));
                folderBox.CaretToEnd();
            }
            updating = false;
            if (nameOnly) return;

            bool available = piratesCheck.Checked && Catalog.PasswordAvailable(l, mc);
            passwordCheck.Enabled = available;
            if (!available) passwordCheck.Checked = false;
            else if (!passwordTouched) passwordCheck.Checked = true;
            hint.Text = Catalog.Describe(l) + "\n" + Catalog.PasswordHint(l, mc, piratesCheck.Checked);
        }

        static string SafeName(string name)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in name.Trim())
                sb.Append(Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0 ? '_' : c);
            string s = sb.ToString().Trim().TrimEnd('.');
            return s.Length == 0 ? "Server" : s;
        }

        void Accept()
        {
            string mc = versionCombo.SelectedItem, name = nameBox.Text.Trim(), folder = folderBox.Text.Trim();
            if (mc == null || name.Length == 0 || folder.Length == 0)
            {
                MessageBox.Show(this, L.T("Укажите версию, название и папку сервера.", "Specify the server's version, name and folder."), Text);
                return;
            }
            try
            {
                string full = Path.GetFullPath(folder);
                if (Directory.Exists(full) && Directory.GetFileSystemEntries(full).Length > 0)
                {
                    MessageBox.Show(this, L.T("Папка уже занята:\n", "The folder is not empty:\n") + full + L.T("\n\nВыберите пустую папку или измените название.", "\n\nChoose an empty folder or change the name."), Text);
                    return;
                }
                folder = full;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, L.T("Неверный путь к папке: ", "Invalid folder path: ") + ex.Message, Text);
                return;
            }
            Job = new InstallJob();
            Job.Name = name;
            Job.Dir = folder;
            Job.Loader = SelectedLoader;
            Job.McVersion = mc;
            Job.AllowPirates = piratesCheck.Checked;
            Job.Password = passwordCheck.Checked;
            DialogResult = DialogResult.OK;
        }
    }

    // Small dialog for typing a message to a player.
    class MsgDialog : Form
    {
        static int S(float v) { return Theme.S(v); }
        readonly NeonTextBox msgBox;
        public string Message { get { return msgBox.Text.Trim(); } }

        public MsgDialog(string playerName)
        {
            AutoScaleMode = AutoScaleMode.None;
            Text = L.T("Написать игроку ", "Message to ") + playerName;
            Font = Theme.Ui;
            BackColor = Theme.DialogBack;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(S(480), S(130));

            int x = S(16), w = S(448);
            GlowLabel lbl = new GlowLabel();
            lbl.Text = L.T("Сообщение для ", "Message for ") + playerName + ":";
            lbl.ForeColor = Theme.TextDim;
            lbl.Bounds = new Rectangle(x, S(14), w, S(20));
            msgBox = new NeonTextBox();
            msgBox.Name = "msgBox";
            msgBox.Bounds = new Rectangle(x, S(38), w, S(36));
            msgBox.KeyDown += delegate(object o, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DialogResult = DialogResult.OK; }
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; DialogResult = DialogResult.Cancel; }
            };
            NeonButton ok = new NeonButton(L.T("Отправить", "Send"), Glyph.Send);
            ok.Primary = true;
            ok.Bounds = new Rectangle(x + w - S(145), S(84), S(148), S(38));
            ok.Click += delegate { DialogResult = DialogResult.OK; };
            NeonButton cancel = new NeonButton(L.T("Отмена", "Cancel"), Glyph.None);
            cancel.Bounds = new Rectangle(ok.Left - S(8) - S(110), S(84), S(113), S(38));
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.AddRange(new Control[] { lbl, msgBox, ok, cancel });
            ActiveControl = msgBox;
        }

        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(BackColor); }
    }
}
