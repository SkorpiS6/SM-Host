// "Advanced settings" window: every server.properties key by section — checkboxes, sliders, lists, fields.
// On save only the lines of changed keys are rewritten (ServerInfo.WriteProps), everything else stays as it was.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace McPanel
{
    class PropsDialog : Form
    {
        static int S(float v) { return Theme.S(v); }

        // Description of one known key. Kind: b — checkbox, i — slider, n — number field, s — text, e — list.
        class Def
        {
            public string Key, Ru, En, Suffix;
            public char Kind;
            public int Min, Max, Section;
            public string[] Values, TitlesRu, TitlesEn;
        }

        static readonly List<Def> Defs = new List<Def>();
        static readonly string[] SectionsRu = { "Основное", "Мир", "Игроки и доступ", "Сеть", "Прочее" };
        static readonly string[] SectionsEn = { "General", "World", "Players and access", "Network", "Other" };
        static readonly string[] Core = { "motd", "max-players", "gamemode", "difficulty", "pvp", "spawn-protection", "view-distance", "white-list", "online-mode", "server-port" };
        static readonly string[] LevelTypesNew = { "minecraft:normal", "minecraft:flat", "minecraft:large_biomes", "minecraft:amplified", "minecraft:single_biome_surface" };
        static readonly string[] LevelTypesOld = { "DEFAULT", "FLAT", "LARGEBIOMES", "AMPLIFIED" };

        static void Add(int sec, string key, char kind, string ru, string en) { Add(sec, key, kind, ru, en, 0, 0, null); }

        static void Add(int sec, string key, char kind, string ru, string en, int min, int max, string suffix)
        {
            Def d = new Def();
            d.Section = sec; d.Key = key; d.Kind = kind; d.Ru = ru; d.En = en; d.Min = min; d.Max = max; d.Suffix = suffix ?? "";
            Defs.Add(d);
        }

        static void AddEnum(int sec, string key, string ru, string en, string[] values, string[] titlesRu, string[] titlesEn)
        {
            Add(sec, key, 'e', ru, en);
            Def d = Defs[Defs.Count - 1];
            d.Values = values; d.TitlesRu = titlesRu; d.TitlesEn = titlesEn;
        }

        static PropsDialog()
        {
            Add(0, "motd", 's', "Описание сервера (MOTD)", "Server description (MOTD)");
            Add(0, "max-players", 'i', "Максимум игроков", "Max players", 1, 200, null);
            AddEnum(0, "gamemode", "Режим игры", "Game mode", new string[] { "survival", "creative", "adventure", "spectator" },
                new string[] { "Выживание", "Творчество", "Приключение", "Наблюдатель" }, new string[] { "Survival", "Creative", "Adventure", "Spectator" });
            AddEnum(0, "difficulty", "Сложность", "Difficulty", new string[] { "peaceful", "easy", "normal", "hard" },
                new string[] { "Мирная", "Лёгкая", "Нормальная", "Сложная" }, new string[] { "Peaceful", "Easy", "Normal", "Hard" });
            Add(0, "hardcore", 'b', "Хардкор (одна жизнь)", "Hardcore (one life)");
            Add(0, "pvp", 'b', "PvP — игроки атакуют друг друга", "PvP — players can hurt each other");
            Add(0, "force-gamemode", 'b', "Режим игры принудительно при входе", "Force game mode on join");
            Add(0, "allow-flight", 'b', "Разрешить полёт (нужно некоторым модам)", "Allow flight (needed by some mods)");
            Add(0, "enable-command-block", 'b', "Командные блоки", "Command blocks");
            Add(0, "spawn-protection", 'i', "Защита спавна", "Spawn protection", 0, 64, " бл.");

            Add(1, "level-name", 's', "Папка мира", "World folder");
            Add(1, "level-seed", 's', "Сид мира (для нового мира)", "World seed (for a new world)");
            AddEnum(1, "level-type", "Тип мира (для нового мира)", "World type (for a new world)", LevelTypesNew,
                new string[] { "Обычный", "Плоский", "Большие биомы", "Расширенный", "Один биом" },
                new string[] { "Normal", "Flat", "Large biomes", "Amplified", "Single biome" });
            Add(1, "generate-structures", 'b', "Генерировать постройки", "Generate structures");
            Add(1, "allow-nether", 'b', "Разрешить Незер", "Allow the Nether");
            Add(1, "spawn-monsters", 'b', "Монстры", "Monsters");
            Add(1, "spawn-animals", 'b', "Животные", "Animals");
            Add(1, "spawn-npcs", 'b', "Жители", "Villagers");
            Add(1, "view-distance", 'i', "Дальность прорисовки", "View distance", 2, 32, " ч.");
            Add(1, "simulation-distance", 'i', "Дальность симуляции", "Simulation distance", 2, 32, " ч.");
            Add(1, "entity-broadcast-range-percentage", 'i', "Дальность видимости сущностей", "Entity visibility range", 10, 500, "%");
            Add(1, "max-world-size", 'n', "Радиус мира, блоков", "World radius, blocks");
            Add(1, "sync-chunk-writes", 'b', "Синхронная запись чанков (надёжнее, медленнее)", "Synchronous chunk writes (safer, slower)");
            Add(1, "max-tick-time", 'n', "Сторожевой таймер тика, мс (-1 — выкл.)", "Tick watchdog, ms (-1 = off)");

            Add(2, "online-mode", 'b', "Только лицензионные аккаунты", "Licensed accounts only");
            Add(2, "white-list", 'b', "Белый список", "Whitelist");
            Add(2, "enforce-whitelist", 'b', "Выгонять тех, кого нет в белом списке", "Kick players not on the whitelist");
            Add(2, "enforce-secure-profile", 'b', "Требовать подписанный чат", "Require signed chat");
            Add(2, "op-permission-level", 'i', "Уровень прав операторов", "Operator permission level", 1, 4, null);
            Add(2, "function-permission-level", 'i', "Уровень прав функций", "Function permission level", 1, 4, null);
            Add(2, "player-idle-timeout", 'i', "Кик за бездействие (0 — выкл.)", "Idle kick (0 = off)", 0, 120, " мин");
            Add(2, "hide-online-players", 'b', "Скрывать игроков в списке серверов", "Hide players in the server list");
            Add(2, "prevent-proxy-connections", 'b', "Запретить вход через прокси и VPN", "Block proxy and VPN connections");
            Add(2, "broadcast-console-to-ops", 'b', "Показывать операторам команды консоли", "Show console commands to operators");
            Add(2, "log-ips", 'b', "Записывать IP игроков в журнал", "Log player IPs");

            Add(3, "server-port", 'n', "Порт", "Port");
            Add(3, "server-ip", 's', "IP для привязки (пусто — все)", "Bind IP (empty = all)");
            Add(3, "enable-status", 'b', "Отвечать на запросы списка серверов", "Respond to server list pings");
            Add(3, "enable-query", 'b', "Протокол Query", "Query protocol");
            Add(3, "query.port", 'n', "Порт Query", "Query port");
            Add(3, "enable-rcon", 'b', "Удалённая консоль RCON", "RCON remote console");
            Add(3, "rcon.port", 'n', "Порт RCON", "RCON port");
            Add(3, "rcon.password", 's', "Пароль RCON", "RCON password");
            Add(3, "resource-pack", 's', "Ссылка на ресурс-пак", "Resource pack URL");
            Add(3, "require-resource-pack", 'b', "Обязательный ресурс-пак", "Require the resource pack");
            Add(3, "resource-pack-prompt", 's', "Текст запроса ресурс-пака", "Resource pack prompt");
            Add(3, "network-compression-threshold", 'n', "Порог сжатия сети, байт", "Network compression threshold, bytes");
            Add(3, "rate-limit", 'n', "Лимит пакетов (0 — выкл.)", "Packet rate limit (0 = off)");
        }

        readonly ServerInfo server;
        readonly Dictionary<string, string> original = new Dictionary<string, string>();
        readonly Dictionary<string, Control> editors = new Dictionary<string, Control>();
        readonly Dictionary<string, string[]> enumValues = new Dictionary<string, string[]>();
        readonly ScrollPanel body;
        public int Changed;

        // Scrolling panel. Paints its own background with GDI+ (the stock GDI fill leaves the window transparent)
        // and gives the controls a background picture with rounded row cards — like the main window (IBackdropHost).
        class ScrollPanel : Panel, IBackdropHost
        {
            public readonly List<KeyValuePair<int, int>> Cards = new List<KeyValuePair<int, int>>();   // Y and height in content coordinates
            Bitmap backdrop;
            Point builtAt = new Point(int.MinValue, 0);
            Size builtSize;

            public ScrollPanel()
            {
                SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
                AutoScroll = true;
            }

            public Bitmap Backdrop
            {
                get
                {
                    if (backdrop == null || builtAt != AutoScrollPosition || builtSize != ClientSize) Rebuild();
                    return backdrop;
                }
            }

            void Rebuild()
            {
                int w = Math.Max(1, ClientSize.Width), h = Math.Max(1, ClientSize.Height);
                Bitmap b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.Clear(BackColor);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    Point o = AutoScrollPosition;
                    foreach (KeyValuePair<int, int> c in Cards)
                    {
                        RectangleF r = new RectangleF(S(12), c.Key + o.Y, w - S(24), c.Value);
                        if (r.Bottom < 0 || r.Y > h) continue;
                        using (System.Drawing.Drawing2D.GraphicsPath p = Theme.Round(r, 10 * Theme.Scale))
                        {
                            using (SolidBrush fill = new SolidBrush(Color.FromArgb(170, Theme.Field))) g.FillPath(fill, p);
                            Theme.GlowBorder(g, p, Color.FromArgb(110, Theme.FieldBorder), false);
                        }
                    }
                }
                Bitmap old = backdrop;
                backdrop = b;
                builtAt = AutoScrollPosition;
                builtSize = ClientSize;
                if (old != null) old.Dispose();
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.DrawImageUnscaled(Backdrop, 0, 0);
            }

            protected override void OnScroll(ScrollEventArgs se)
            {
                base.OnScroll(se);
                Invalidate(true);
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                Invalidate(true);
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                Invalidate(true);
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                if (!ContainsFocus) Focus();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && backdrop != null) backdrop.Dispose();
                base.Dispose(disposing);
            }
        }

        // --preview dialog=props: a server.properties with every known key, so all rows are shown.
        internal static string SampleFile()
        {
            StringBuilder b = new StringBuilder();
            foreach (Def d in Defs)
            {
                string v = d.Kind == 'b' ? "true" : d.Kind == 'i' ? d.Min.ToString() : d.Kind == 'n' ? "25565" : d.Kind == 'e' ? d.Values[0] : "";
                b.Append(d.Key).Append('=').Append(v).Append('\n');
            }
            return b.ToString();
        }

        // --preview dialog=props scroll=N: scrolls the rows down by N pixels.
        internal void PreviewScroll(int y)
        {
            body.AutoScrollPosition = new Point(0, y);
            body.Invalidate(true);
        }

        public PropsDialog(ServerInfo server, bool running)
        {
            this.server = server;
            AutoScaleMode = AutoScaleMode.None;
            Text = L.T("Расширенные настройки — ", "Advanced settings — ") + server.Name;
            Font = Theme.Ui;
            BackColor = Theme.DialogBack;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(S(780), S(680));
            MinimumSize = new Size(S(700), S(480));

            GlowLabel note = new GlowLabel();
            note.Wrap = true;
            note.ForeColor = Theme.TextDim;
            note.Text = (running ? L.T("Сервер работает: изменения применятся после перезапуска. ", "The server is running: changes apply after a restart. ")
                                 : L.T("Изменения применятся при следующем запуске сервера. ", "Changes apply on the next server start. ")) +
                        L.T("В файле перезаписываются только изменённые строки, остальное остаётся как было.", "Only the changed lines are rewritten in the file; everything else stays as it was.");
            note.Bounds = new Rectangle(S(18), S(12), ClientSize.Width - S(36), S(44));
            note.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            body = new ScrollPanel();
            body.BackColor = Theme.DialogBack;
            body.Bounds = new Rectangle(0, S(60), ClientSize.Width, ClientSize.Height - S(60) - S(70));
            body.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            NeonButton notepad = new NeonButton(L.T("Открыть в Блокноте", "Open in Notepad"), Glyph.File);
            notepad.Bounds = new Rectangle(S(15), ClientSize.Height - S(58), S(230), S(44));
            notepad.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            notepad.Click += delegate
            {
                string f = Path.Combine(server.Dir, "server.properties");
                if (!File.Exists(f)) return;
                try { Process.Start("notepad.exe", "\"" + f + "\""); } catch { }
            };
            NeonButton save = new NeonButton(L.T("Сохранить", "Save"), Glyph.None);
            save.Primary = true;
            save.Bounds = new Rectangle(ClientSize.Width - S(15) - S(170), ClientSize.Height - S(58), S(170), S(44));
            save.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            save.Click += delegate { Save(); };
            NeonButton cancel = new NeonButton(L.T("Отмена", "Cancel"), Glyph.None);
            cancel.Bounds = new Rectangle(save.Left - S(8) - S(130), ClientSize.Height - S(58), S(130), S(44));
            cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };

            Controls.AddRange(new Control[] { note, body, notepad, cancel, save });
            BuildRows();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(BackColor); }

        void BuildRows()
        {
            List<KeyValuePair<string, string>> props = server.ReadAllProps();
            foreach (KeyValuePair<string, string> kv in props) original[kv.Key] = kv.Value;
            bool noFile = props.Count == 0;
            HashSet<string> known = new HashSet<string>();
            foreach (Def d in Defs) known.Add(d.Key);

            int y = S(6);
            body.SuspendLayout();
            if (noFile)
            {
                GlowLabel warn = new GlowLabel();
                warn.Wrap = true;
                warn.ForeColor = Color.FromArgb(255, 190, 80);
                warn.Text = L.T("Файл server.properties появится после первого запуска сервера — пока доступны только основные параметры.",
                    "server.properties appears after the first server start — only the main settings are available for now.");
                warn.Bounds = new Rectangle(S(20), y, S(700), S(44));
                body.Controls.Add(warn);
                y += S(52);
            }
            for (int sec = 0; sec < 4; sec++)
            {
                List<Def> rows = new List<Def>();
                foreach (Def d in Defs)
                    if (d.Section == sec && (original.ContainsKey(d.Key) || (noFile && Array.IndexOf(Core, d.Key) >= 0))) rows.Add(d);
                if (rows.Count == 0) continue;
                y = SectionHeader(L.T(SectionsRu[sec], SectionsEn[sec]), y);
                foreach (Def d in rows) y = Row(d, y);
            }
            List<string> other = new List<string>();
            foreach (KeyValuePair<string, string> kv in props) if (!known.Contains(kv.Key)) other.Add(kv.Key);
            if (other.Count > 0)
            {
                y = SectionHeader(L.T(SectionsRu[4], SectionsEn[4]), y);
                foreach (string key in other)
                {
                    Def d = new Def();
                    d.Key = key; d.Kind = 's'; d.Ru = key; d.En = key; d.Suffix = "";
                    y = Row(d, y);
                }
            }
            Panel spacer = new Panel();
            spacer.Bounds = new Rectangle(0, y, 1, S(10));
            body.Controls.Add(spacer);
            body.ResumeLayout();
        }

        int SectionHeader(string title, int y)
        {
            GlowLabel h = new GlowLabel();
            h.Font = Theme.H2;
            h.ForeColor = Theme.AccentBright;
            h.Text = title;
            h.Bounds = new Rectangle(S(20), y + S(8), S(500), S(30));
            body.Controls.Add(h);
            return y + S(44);
        }

        string Value(Def d)
        {
            string v;
            if (original.TryGetValue(d.Key, out v)) return v;
            return server.ReadProp(d.Key, d.Key == "server-port" ? "25565" : d.Key == "max-players" ? "20" : d.Key == "view-distance" ? "10" :
                d.Key == "spawn-protection" ? "16" : d.Key == "difficulty" ? "easy" : d.Key == "gamemode" ? "survival" :
                d.Key == "pvp" || d.Key == "online-mode" ? "true" : d.Key == "white-list" ? "false" : "");
        }

        int Row(Def d, int y)
        {
            int lx = S(28), cx = S(380), cw = Math.Max(S(260), body.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - cx - S(30));
            body.Cards.Add(new KeyValuePair<int, int>(y - S(3), S(47)));
            GlowLabel label = new GlowLabel();
            label.Text = L.T(d.Ru, d.En);
            label.Bounds = new Rectangle(lx, y + S(2), cx - lx - S(12), S(22));
            GlowLabel key = new GlowLabel();
            key.Font = Theme.Small;
            key.ForeColor = Theme.Muted;
            key.Text = d.Key;
            key.Bounds = new Rectangle(lx, y + S(24), cx - lx - S(12), S(18));
            body.Controls.Add(label);
            body.Controls.Add(key);

            string v = Value(d);
            Control editor;
            switch (d.Kind)
            {
                case 'b':
                    NeonCheck check = new NeonCheck(L.T("Включено", "On"));
                    check.Checked = v.Trim().ToLowerInvariant() == "true";
                    check.Bounds = new Rectangle(cx, y + S(6), S(200), S(30));
                    editor = check;
                    break;
                case 'i':
                    int n;
                    if (!int.TryParse(v, out n)) n = d.Min;
                    NeonSlider slider = new NeonSlider(Math.Min(d.Min, n), Math.Max(d.Max, n), n);
                    slider.Suffix = d.Suffix == " бл." ? L.T(" бл.", " bl.") : d.Suffix == " ч." ? L.T(" ч.", " ch.") : d.Suffix == " мин" ? L.T(" мин", " min") : d.Suffix;
                    slider.Bounds = new Rectangle(cx, y + S(3), Math.Min(cw, S(360)), S(36));
                    editor = slider;
                    break;
                case 'e':
                    string[] values = d.Values, titles = new string[d.Values.Length];
                    for (int i = 0; i < titles.Length; i++) titles[i] = L.T(d.TitlesRu[i], d.TitlesEn[i]);
                    if (d.Key == "level-type" && v.IndexOf(':') < 0 && v.Length > 0)
                    {
                        values = LevelTypesOld;   // the old names are the first four of the new list
                        titles = new string[] { titles[0], titles[1], titles[2], titles[3] };
                    }
                    int sel = -1, num;
                    for (int i = 0; i < values.Length; i++) if (string.Equals(values[i], v, StringComparison.OrdinalIgnoreCase)) sel = i;
                    if (sel < 0 && int.TryParse(v, out num) && num >= 0 && num < values.Length) sel = num;   // old versions store numbers
                    List<string> vl = new List<string>(values), tl = new List<string>(titles);
                    if (sel < 0 && v.Length > 0) { vl.Add(v); tl.Add(v); sel = vl.Count - 1; }
                    NeonCombo combo = new NeonCombo();
                    combo.SetItems(tl, Math.Max(0, sel));
                    combo.Bounds = new Rectangle(cx, y + S(3), Math.Min(cw, S(300)), S(36));
                    enumValues[d.Key] = vl.ToArray();
                    editor = combo;
                    break;
                default:
                    NeonTextBox box = new NeonTextBox();
                    box.Text = d.Key == "motd" ? ServerInfo.MotdToField(v) : v;
                    box.Bounds = new Rectangle(cx, y + S(3), d.Kind == 'n' ? S(160) : cw, S(36));
                    editor = box;
                    break;
            }
            editor.Tag = d;
            editors[d.Key] = editor;
            body.Controls.Add(editor);
            return y + S(52);
        }

        string Current(string key, Control c)
        {
            if (c is NeonCheck) return ((NeonCheck)c).Checked ? "true" : "false";
            if (c is NeonSlider) return ((NeonSlider)c).Value.ToString();
            if (c is NeonCombo) return enumValues[key][Math.Max(0, ((NeonCombo)c).SelectedIndex)];
            return key == "motd" ? ServerInfo.MotdFromField(c.Text.Trim()) : c.Text.Trim();
        }

        void Save()
        {
            Dictionary<string, string> changed = new Dictionary<string, string>();
            foreach (KeyValuePair<string, Control> kv in editors)
            {
                Def d = (Def)kv.Value.Tag;
                string now = server.PropValue(kv.Key, Current(kv.Key, kv.Value));
                long num;
                if (d.Kind == 'n' && now.Length > 0 && !long.TryParse(now, out num))
                {
                    MessageBox.Show(this, L.T("Здесь нужно целое число: ", "This needs a whole number: ") + L.T(d.Ru, d.En), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    body.ScrollControlIntoView(kv.Value);
                    kv.Value.Focus();
                    return;
                }
                string was;
                bool had = original.TryGetValue(kv.Key, out was);
                if (!had || was != now) changed[kv.Key] = now;
            }
            if (changed.Count > 0)
            {
                try { server.WriteProps(changed); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, L.T("Не удалось сохранить: ", "Could not save: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            Changed = changed.Count;
            DialogResult = DialogResult.OK;
        }
    }
}
