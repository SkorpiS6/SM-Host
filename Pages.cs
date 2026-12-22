// Main window pages: sidebar, layout and static background of each page, server cards,
// "My servers" tabs, stat tiles and the TPS chart, backups, server and program settings.
// Starting, stopping, console and schedules of servers are in Runs.cs; plugins and mods are in Projects.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

namespace McPanel
{
    enum Page { Home, Servers, Plugins, Mods, Backups, Settings, Credits }

    partial class MainForm
    {
        Page page = Page.Home;
        readonly Dictionary<Page, List<Control>> pageControls = new Dictionary<Page, List<Control>>();
        readonly List<Control>[] tabControls = { new List<Control>(), new List<Control>(), new List<Control>(), new List<Control>() };
        readonly List<Control> allPageControls = new List<Control>();
        readonly Dictionary<string, Bitmap> thumbs = new Dictionary<string, Bitmap>();

        SideNav nav;
        GlowLabel statusLabel, uptimeLabel;
        ConsoleView console;
        NeonTextBox commandBox, addressBox;
        NeonButton sendButton;
        PlayersView players, playersMini;
        NeonButton homeStart, homeStop, homeRestart, copyButton, playitButton;
        StatTile[] homeTiles, srvTiles;
        NeonButton createButton, srvPrimary, srvStop, srvSettings, srvDelete;
        ServerCardList cards;
        TabStrip tabs;
        TpsChart tpsChart;
        NeonButton[] fileButtons;
        CardListView backupList;
        NeonButton backupButton, backupsFolderButton, backupScheduleButton, scheduleButton;
        Stepper memoryBox;
        NeonCheck passwordCheck, pvpCheck, whitelistCheck;
        NeonTextBox motdBox, maxPlayersBox, portBox;
        NeonCombo difficultyCombo, gamemodeCombo, themeCombo, langCombo;
        NeonButton savePropsButton, openPropsButton, recreateWorldButton, folderButton;
        ProjectPage pluginsPage, modsPage;

        Rectangle sideRect, homeCardRect, homeEventsRect, homeConnRect, homePlayersRect;
        Rectangle srvTabsRect, srvDetailRect, srvPlayersRect, setServerRect, setWorldRect, setAppRect, backupsRect;
        RectangleF homeThumbRect, srvThumbRect;
        Point lanPos, addrCaptionPos;
        readonly List<KeyValuePair<Point, string>> settingLabels = new List<KeyValuePair<Point, string>>();
        string lanText = "";
        int playersShown = -1;

        static readonly string[] Difficulties = { "peaceful", "easy", "normal", "hard" };
        static readonly string[] GameModes = { "survival", "creative", "adventure", "spectator" };

        int SideW { get { return S(232); } }

        internal ServerInfo Current { get { return current; } }
        internal void Note(string text) { Log(text, ConsolePanel); }
        internal void NoteTo(ServerInfo s, string text) { LogTo(s, text, ConsolePanel); }
        internal bool IsRunning(ServerInfo s) { return RunOf(s) != null; }

        // ---------- building the controls ----------

        void BuildControls()
        {
            foreach (Page p in Enum.GetValues(typeof(Page))) pageControls[p] = new List<Control>();

            nav = new SideNav();
            nav.Add(Glyph.Home, L.T("Главная", "Home"));
            nav.Add(Glyph.Servers, L.T("Мои серверы", "My servers"));
            nav.Add(Glyph.Puzzle, L.T("Плагины", "Plugins"));
            nav.Add(Glyph.Cube, L.T("Моды", "Mods"));
            nav.Add(Glyph.Backup, L.T("Резервные копии", "Backups"));
            nav.Add(Glyph.Gear, L.T("Настройки", "Settings"));
            nav.Add(Glyph.Heart, "Credits");
            nav.SelectedChanged += delegate { ShowPage((Page)nav.Selected); };
            Controls.Add(nav);

            statusLabel = new GlowLabel();
            statusLabel.Dot = true;
            statusLabel.Font = Theme.UiBold;
            uptimeLabel = new GlowLabel();
            uptimeLabel.ForeColor = Theme.TextDim;

            console = new ConsoleView();
            commandBox = new NeonTextBox();
            commandBox.Name = "commandBox";
            commandBox.Font = Theme.Mono;
            commandBox.KeyDown += OnCommandKeyDown;
            sendButton = new NeonButton("", Glyph.Send);
            sendButton.Click += delegate { SubmitCommand(); };

            players = new PlayersView();
            players.ContextMenuStrip = PlayerMenu(players);
            playersMini = new PlayersView();
            playersMini.ContextMenuStrip = PlayerMenu(playersMini);

            homeStart = new NeonButton(L.T("Запустить", "Start"), Glyph.Play);
            homeStart.Primary = true;
            homeStart.Click += delegate { StartClicked(); };
            homeStop = new NeonButton(L.T("Остановить", "Stop"), Glyph.Stop);
            homeStop.Click += delegate { StopClicked(); };
            homeRestart = new NeonButton(L.T("Перезапустить", "Restart"), Glyph.Restart);
            homeRestart.Click += delegate { RestartCurrent(); };

            homeTiles = new StatTile[] {
                new StatTile(Glyph.Bars, "TPS"), new StatTile(Glyph.Chip, L.T("Память", "Memory")),
                new StatTile(Glyph.Pulse, "CPU"), new StatTile(Glyph.Players, L.T("Игроки", "Players")) };
            srvTiles = new StatTile[] {
                new StatTile(Glyph.Bars, "TPS"), new StatTile(Glyph.Chip, L.T("Память", "Memory")), new StatTile(Glyph.Players, L.T("Игроки", "Players")) };

            addressBox = new NeonTextBox();
            addressBox.Name = "addressBox";
            addressBox.Leave += delegate { SaveConfig(); };
            copyButton = new NeonButton(L.T("Копировать", "Copy"), Glyph.Copy);
            copyButton.Click += delegate { CopyAddress(); };
            playitButton = new NeonButton("Playit.gg", Glyph.External);
            playitButton.Click += delegate { OpenPlayit(); };

            createButton = new NeonButton(L.T("Создать сервер", "Create server"), Glyph.Plus);
            createButton.Primary = true;
            createButton.Click += delegate { CreateServerClicked(); };
            cards = new ServerCardList();
            cards.CardClicked += delegate(int i) { if (i < Registry.Servers.Count) SelectServer(Registry.Servers[i]); };
            cards.EditClicked += delegate(int i) { if (i < Registry.Servers.Count) RenameServer(Registry.Servers[i]); };
            cards.MenuClicked += delegate(int i, Point at) { if (i < Registry.Servers.Count) ServerMenu(Registry.Servers[i], at); };

            tabs = new TabStrip();
            tabs.Add(Glyph.Console, L.T("Консоль", "Console"));
            tabs.Add(Glyph.Players, L.T("Игроки", "Players"));
            tabs.Add(Glyph.File, L.T("Файлы", "Files"));
            tabs.Add(Glyph.Backup, L.T("Бэкапы", "Backups"));
            tabs.SelectedChanged += delegate { UpdateVisibility(); DoLayout(); };

            tpsChart = new TpsChart();
            tpsChart.EmptyText = L.T("График появится, когда сервер заработает", "The chart appears once the server is running");
            tpsChart.SetData(tpsHistory);
            srvPrimary = new NeonButton(L.T("Запустить", "Start"), Glyph.Play);
            srvPrimary.Primary = true;
            srvPrimary.Click += delegate
            {
                if (state == State.Running) RestartCurrent();
                else StartClicked();
            };
            srvStop = new NeonButton(L.T("Остановить сервер", "Stop server"), Glyph.Stop);
            srvStop.Click += delegate { StopClicked(); };
            srvSettings = new NeonButton(L.T("Настройки", "Settings"), Glyph.Gear);
            srvSettings.Click += delegate { ShowPage(Page.Settings); };
            srvDelete = new NeonButton(L.T("Удалить сервер", "Delete server"), Glyph.Trash);
            srvDelete.Click += delegate { if (current != null) DeleteServer(current); };

            string[] fileTitles = { L.T("Папка сервера", "Server folder"), L.T("Моды / плагины", "Mods / plugins"), L.T("Настройки модов (config)", "Mod configs"),
                L.T("Журналы (logs)", "Logs"), L.T("Папка мира", "World folder"), "server.properties" };
            Glyph[] fileGlyphs = { Glyph.Folder, Glyph.Puzzle, Glyph.Gear, Glyph.File, Glyph.Cube, Glyph.File };
            fileButtons = new NeonButton[fileTitles.Length];
            for (int i = 0; i < fileTitles.Length; i++)
            {
                int k = i;
                fileButtons[i] = new NeonButton(fileTitles[i], fileGlyphs[i]);
                fileButtons[i].Click += delegate { OpenServerFile(k); };
            }

            backupList = new CardListView();
            backupList.ButtonClicked += OnBackupButton;
            backupButton = new NeonButton(L.T("Создать бэкап", "Create backup"), Glyph.Backup);
            backupButton.Primary = true;
            backupButton.Click += delegate { BackupWorld(); };
            backupsFolderButton = new NeonButton(L.T("Открыть папку", "Open folder"), Glyph.Folder);
            backupsFolderButton.Click += delegate
            {
                if (current == null) return;
                string dir = Path.Combine(current.Dir, "backups");
                Directory.CreateDirectory(dir);
                OpenPath(dir);
            };
            backupScheduleButton = new NeonButton(L.T("Автобэкапы", "Auto backups"), Glyph.Clock);
            backupScheduleButton.Click += delegate { OpenSchedule(); };
            scheduleButton = new NeonButton(L.T("Расписание и автоматизация", "Schedule and automation"), Glyph.Clock);
            scheduleButton.Click += delegate { OpenSchedule(); };

            memoryBox = new Stepper();
            memoryBox.ValueChanged += delegate { SaveConfig(); };
            passwordCheck = new NeonCheck(L.T("Пароль для входа", "Login password"));
            passwordCheck.CheckedChanged += delegate { TogglePassword(passwordCheck.Checked); };
            motdBox = new NeonTextBox();
            maxPlayersBox = new NeonTextBox();
            portBox = new NeonTextBox();
            difficultyCombo = new NeonCombo();
            difficultyCombo.SetItems(new string[] { L.T("Мирная", "Peaceful"), L.T("Лёгкая", "Easy"), L.T("Нормальная", "Normal"), L.T("Сложная", "Hard") }, 2);
            gamemodeCombo = new NeonCombo();
            gamemodeCombo.SetItems(new string[] { L.T("Выживание", "Survival"), L.T("Творчество", "Creative"), L.T("Приключение", "Adventure"), L.T("Наблюдатель", "Spectator") }, 0);
            pvpCheck = new NeonCheck(L.T("PvP (игроки могут атаковать друг друга)", "PvP (players can hurt each other)"));
            whitelistCheck = new NeonCheck(L.T("Белый список (только разрешённые игроки)", "Whitelist (allowed players only)"));
            savePropsButton = new NeonButton(L.T("Сохранить", "Save"), Glyph.None);
            savePropsButton.Primary = true;
            savePropsButton.Click += delegate { SaveProps(); };
            openPropsButton = new NeonButton(L.T("Расширенные настройки", "Advanced settings"), Glyph.Gear);
            openPropsButton.Click += delegate { OpenAdvancedProps(); };
            recreateWorldButton = new NeonButton(L.T("Пересоздать мир", "Recreate world"), Glyph.Restart);
            recreateWorldButton.Click += delegate { RecreateWorld(); };
            folderButton = new NeonButton(L.T("Папка сервера", "Server folder"), Glyph.Folder);
            folderButton.Click += delegate { OpenPath(serverDir); };
            themeCombo = new NeonCombo();
            List<string> themeNames = new List<string>();
            foreach (ThemeKind k in new ThemeKind[] { ThemeKind.Night, ThemeKind.Nether, ThemeKind.Overworld, ThemeKind.Deep }) themeNames.Add(Theme.TitleOf(k));
            themeCombo.SetItems(themeNames, (int)Theme.Kind);
            themeCombo.SelectedIndexChanged += delegate { ApplyTheme((ThemeKind)themeCombo.SelectedIndex); };
            langCombo = new NeonCombo();
            langCombo.SetItems(L.Names, L.Index);
            langCombo.SelectedIndexChanged += delegate { if (langCombo.SelectedIndex != L.Index) ChangeLanguage(L.Codes[langCombo.SelectedIndex]); };

            BuildCredits();
            pluginsPage = new ProjectPage(this, true);
            modsPage = new ProjectPage(this, false);

            AddTo(Page.Home, statusLabel, uptimeLabel, homeStart, homeStop, homeRestart, console, addressBox, copyButton, playitButton, playersMini);
            AddTo(Page.Home, homeTiles);
            AddTo(Page.Servers, createButton, cards, tabs, statusLabel, uptimeLabel, tpsChart, srvPrimary, srvStop, srvSettings, srvDelete, playersMini);
            AddTo(Page.Servers, srvTiles);
            AddTo(Page.Plugins, pluginsPage.Controls.ToArray());
            AddTo(Page.Mods, modsPage.Controls.ToArray());
            AddTo(Page.Backups, backupButton, backupsFolderButton, backupScheduleButton, backupList);
            AddTo(Page.Settings, memoryBox, passwordCheck, motdBox, maxPlayersBox, difficultyCombo, gamemodeCombo, pvpCheck, whitelistCheck, portBox,
                savePropsButton, openPropsButton, scheduleButton, recreateWorldButton, folderButton, themeCombo, langCombo);
            AddTo(Page.Credits, creditsList);
            Tab(0, console, commandBox, sendButton);
            Tab(1, players);
            Tab(2, fileButtons);
            Tab(3, backupButton, backupsFolderButton, backupScheduleButton, backupList);
        }

        void AddTo(Page p, params Control[] list)
        {
            foreach (Control c in list)
            {
                pageControls[p].Add(c);
                Track(c);
            }
        }

        void Tab(int t, params Control[] list)
        {
            foreach (Control c in list)
            {
                tabControls[t].Add(c);
                Track(c);
            }
        }

        void Track(Control c)
        {
            if (allPageControls.Contains(c)) return;
            allPageControls.Add(c);
            c.Visible = false;
            Controls.Add(c);
        }

        ContextMenuStrip PlayerMenu(PlayersView view)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripItem opItem = menu.Items.Add("op", null, delegate { ToggleOp(view.SelectedName); });
            menu.Items.Add(L.T("Выгнать с сервера (kick)", "Kick from the server (kick)"), null, delegate { PlayerCommand("kick {0}", view.SelectedName); });
            menu.Items.Add(L.T("Забанить (ban)", "Ban (ban)"), null, delegate { PlayerCommand("ban {0}", view.SelectedName); });
            menu.Items.Add(L.T("Написать...", "Message..."), null, delegate { MessagePlayer(view.SelectedName); });
            menu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                if (view.SelectedName == null) { e.Cancel = true; return; }
                bool isOp = current != null && IsOp(current.Dir, view.SelectedName);
                opItem.Text = isOp ? L.T("Забрать права оператора (deop)", "Take operator rights (deop)") : L.T("Выдать права оператора (op)", "Give operator rights (op)");
            };
            return menu;
        }

        void StartClicked()
        {
            if (current == null) CreateServerClicked();
            else StartServer();
        }

        // ---------- pages ----------

        void ShowPage(Page p)
        {
            page = p;
            nav.Selected = (int)p;
            if (p == Page.Plugins) pluginsPage.Shown();
            if (p == Page.Mods) modsPage.Shown();
            if (p == Page.Backups) RefreshBackups();
            if (p == Page.Settings) LoadProps();
            backupList.Compact = p == Page.Servers;
            UpdateVisibility();
            DoLayout();
        }

        void UpdateVisibility()
        {
            HashSet<Control> vis = new HashSet<Control>(pageControls[page]);
            if (page == Page.Servers)
            {
                foreach (Control c in tabControls[tabs.Selected]) vis.Add(c);
                if (tabs.Selected == 3) RefreshBackups();
            }
            foreach (Control c in allPageControls) c.Visible = vis.Contains(c);
        }

        // ---------- layout ----------

        void DoLayout()
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w <= 0 || h <= 0 || nav == null) return;
            int capW = S(46), titleH = TitleHeight;
            closeRect = new Rectangle(w - capW, 0, capW, titleH);
            maxRect = new Rectangle(w - capW * 2, 0, capW, titleH);
            minRect = new Rectangle(w - capW * 3, 0, capW, titleH);

            sideRect = new Rectangle(0, 0, SideW, h);
            nav.Bounds = new Rectangle(S(14), S(118), SideW - S(28), nav.Items.Count * S(58));

            int x0 = SideW + S(22), right = w - S(20), top = S(150), bottom = h - S(20), gap = S(16);
            int contentW = right - x0;
            int rightW = Math.Min(S(430), Math.Max(S(340), contentW * 36 / 100));
            int leftW = contentW - rightW - gap, rx = x0 + leftW + gap;

            switch (page)
            {
                case Page.Home: LayoutHome(x0, top, right, bottom, leftW, rightW, rx, gap); break;
                case Page.Servers: LayoutServers(x0, top, right, bottom, leftW, rightW, rx, gap); break;
                case Page.Plugins: pluginsPage.Layout(x0, top, right, bottom, leftW, rightW, rx, gap); break;
                case Page.Mods: modsPage.Layout(x0, top, right, bottom, leftW, rightW, rx, gap); break;
                case Page.Backups:
                    backupButton.Bounds = new Rectangle(right - S(230) + S(3), S(74), S(230), S(48));
                    backupsFolderButton.Bounds = new Rectangle(backupButton.Left - S(8) - S(190), S(74), S(190), S(48));
                    backupScheduleButton.Bounds = new Rectangle(backupsFolderButton.Left - S(8) - S(190), S(74), S(190), S(48));
                    backupsRect = new Rectangle(x0, top, contentW, bottom - top);
                    backupList.Bounds = Rectangle.Inflate(backupsRect, -S(14), -S(14));
                    break;
                case Page.Settings: LayoutSettings(x0, top, right, bottom, leftW, rightW, rx, gap); break;
                case Page.Credits: LayoutCredits(x0, top, bottom, leftW, rightW, rx); break;
            }
            RebuildBackdrop();
        }

        void LayoutHome(int x0, int top, int right, int bottom, int leftW, int rightW, int rx, int gap)
        {
            homeCardRect = new Rectangle(x0, top, leftW, S(214));
            float th = homeCardRect.Height - S(36);
            homeThumbRect = new RectangleF(x0 + S(18), top + S(18), Math.Min(th * 1.55f, leftW * 0.32f), th);
            int tx = (int)homeThumbRect.Right + S(22);
            statusLabel.Bounds = new Rectangle(tx, top + S(18), S(190), S(30));
            uptimeLabel.Bounds = new Rectangle(statusLabel.Right + S(8), top + S(18), Math.Max(0, homeCardRect.Right - statusLabel.Right - S(26)), S(30));
            int by = homeCardRect.Bottom - S(66), bw = Math.Min(S(190), (homeCardRect.Right - S(18) - tx - S(16)) / 3);
            homeStart.Bounds = new Rectangle(tx - S(3), by, bw, S(48));
            homeStop.Bounds = new Rectangle(homeStart.Right + S(8), by, bw, S(48));
            homeRestart.Bounds = new Rectangle(homeStop.Right + S(8), by, bw, S(48));

            int ty = homeCardRect.Bottom + gap, tw = (leftW - 3 * S(12)) / 4;
            for (int i = 0; i < homeTiles.Length; i++) homeTiles[i].Bounds = new Rectangle(x0 + i * (tw + S(12)), ty, tw, S(78));
            homeEventsRect = new Rectangle(x0, ty + S(78) + gap, leftW, Math.Max(S(120), bottom - ty - S(78) - gap));
            console.Bounds = new Rectangle(homeEventsRect.X + S(10), homeEventsRect.Y + S(44), homeEventsRect.Width - S(20), homeEventsRect.Height - S(54));

            homeConnRect = new Rectangle(rx, top, rightW, S(236));
            int ix = rx + S(16), iw = rightW - S(32);
            lanPos = new Point(ix, top + S(46));
            addrCaptionPos = new Point(ix, top + S(112));
            addressBox.Bounds = new Rectangle(ix, top + S(136), iw, S(32));
            int hw = (iw + S(6) - S(8)) / 2;
            copyButton.Bounds = new Rectangle(ix - S(3), top + S(178), hw, S(42));
            playitButton.Bounds = new Rectangle(copyButton.Right + S(8), top + S(178), hw, S(42));
            homePlayersRect = new Rectangle(rx, homeConnRect.Bottom + gap, rightW, Math.Max(S(100), bottom - homeConnRect.Bottom - gap));
            playersMini.Bounds = new Rectangle(rx + S(10), homePlayersRect.Y + S(44), rightW - S(20), Math.Max(0, homePlayersRect.Height - S(54)));
        }

        void LayoutServers(int x0, int top, int right, int bottom, int leftW, int rightW, int rx, int gap)
        {
            createButton.Bounds = new Rectangle(right - S(214) + S(3), S(72), S(214), S(50));
            int avail = bottom - top, tabsH = Math.Max(S(300), avail * 56 / 100);
            cards.Bounds = new Rectangle(x0 - S(3), top - S(3), leftW + S(6), avail - tabsH - gap + S(3));
            srvTabsRect = new Rectangle(x0, bottom - tabsH, leftW, tabsH);
            tabs.Bounds = new Rectangle(x0 + S(12), srvTabsRect.Y + S(12), leftW - S(24), S(42));
            Rectangle ca = new Rectangle(x0 + S(12), srvTabsRect.Y + S(64), leftW - S(24), tabsH - S(76));
            console.Bounds = new Rectangle(ca.X, ca.Y, ca.Width, ca.Height - S(60));
            sendButton.Bounds = new Rectangle(ca.Right - S(130) + S(3), ca.Bottom - S(50), S(130), S(50));
            commandBox.Bounds = new Rectangle(ca.X, ca.Bottom - S(46), sendButton.Left - S(8) - ca.X, S(42));
            players.Bounds = ca;
            int fw = (ca.Width - 2 * S(10)) / 3;
            for (int i = 0; i < fileButtons.Length; i++)
                fileButtons[i].Bounds = new Rectangle(ca.X + (i % 3) * (fw + S(10)), ca.Y + (i / 3) * S(58), fw, S(48));
            if (tabs.Selected == 3)
            {
                int bw = Math.Min(S(200), (ca.Width + S(6) - 2 * S(8)) / 3);
                backupButton.Bounds = new Rectangle(ca.X - S(3), ca.Y, bw, S(44));
                backupsFolderButton.Bounds = new Rectangle(backupButton.Right + S(8), ca.Y, bw, S(44));
                backupScheduleButton.Bounds = new Rectangle(backupsFolderButton.Right + S(8), ca.Y, bw, S(44));
                backupList.Bounds = new Rectangle(ca.X, ca.Y + S(54), ca.Width, ca.Height - S(54));
            }

            int fixedH = S(128) + S(70) + S(12) + S(14) + 4 * S(50) + S(10);
            int chartH = Math.Max(S(70), Math.Min(S(130), avail - S(150) - gap - fixedH));
            srvDetailRect = new Rectangle(rx, top, rightW, fixedH + chartH);
            srvThumbRect = new RectangleF(rx + S(16), top + S(16), S(150), S(96));
            int tx = (int)srvThumbRect.Right + S(16);
            statusLabel.Bounds = new Rectangle(tx, top + S(52), rx + rightW - S(16) - tx, S(28));
            uptimeLabel.Bounds = new Rectangle(tx, top + S(82), rx + rightW - S(16) - tx, S(24));
            int ix = rx + S(16), iw = rightW - S(32), tw = (iw - 2 * S(10)) / 3, y = top + S(128);
            for (int i = 0; i < srvTiles.Length; i++) srvTiles[i].Bounds = new Rectangle(ix + i * (tw + S(10)), y, tw, S(70));
            y += S(70) + S(12);
            tpsChart.Bounds = new Rectangle(ix, y, iw, chartH);
            y += chartH + S(14);
            NeonButton[] stack = { srvPrimary, srvStop, srvSettings, srvDelete };
            foreach (NeonButton b in stack)
            {
                b.Bounds = new Rectangle(ix - S(3), y, iw + S(6), S(46));
                y += S(50);
            }
            srvPlayersRect = new Rectangle(rx, srvDetailRect.Bottom + gap, rightW, Math.Max(S(80), bottom - srvDetailRect.Bottom - gap));
            playersMini.Bounds = new Rectangle(rx + S(10), srvPlayersRect.Y + S(44), rightW - S(20), Math.Max(0, srvPlayersRect.Height - S(54)));
        }

        void LayoutSettings(int x0, int top, int right, int bottom, int leftW, int rightW, int rx, int gap)
        {
            settingLabels.Clear();
            setServerRect = new Rectangle(x0, top, leftW, bottom - top);
            int lx = x0 + S(20), cx = x0 + Math.Max(S(230), leftW * 38 / 100), cw = setServerRect.Right - S(20) - cx, y = top + S(58), row = S(50);
            Row(memoryBox, L.T("Память серверу, ГБ", "Server memory, GB"), lx, cx, y, S(110)); y += row;
            passwordCheck.Bounds = new Rectangle(lx, y, setServerRect.Width - S(40), S(30)); y += row;
            Row(motdBox, L.T("Описание (MOTD)", "Description (MOTD)"), lx, cx, y, cw); y += row;
            Row(maxPlayersBox, L.T("Максимум игроков", "Max players"), lx, cx, y, S(110)); y += row;
            Row(difficultyCombo, L.T("Сложность", "Difficulty"), lx, cx, y, Math.Min(cw, S(260))); y += row;
            Row(gamemodeCombo, L.T("Режим игры", "Game mode"), lx, cx, y, Math.Min(cw, S(260))); y += row;
            Row(portBox, L.T("Порт", "Port"), lx, cx, y, S(110)); y += row;
            pvpCheck.Bounds = new Rectangle(lx, y, setServerRect.Width - S(40), S(30)); y += S(42);
            whitelistCheck.Bounds = new Rectangle(lx, y, setServerRect.Width - S(40), S(30)); y += S(52);
            savePropsButton.Bounds = new Rectangle(lx - S(3), Math.Min(y, setServerRect.Bottom - S(66)), S(170), S(46));
            openPropsButton.Bounds = new Rectangle(savePropsButton.Right + S(8), savePropsButton.Top, S(250), S(46));

            setWorldRect = new Rectangle(rx, top, rightW, S(238));
            scheduleButton.Bounds = new Rectangle(rx + S(13), top + S(60), rightW - S(26), S(46));
            recreateWorldButton.Bounds = new Rectangle(rx + S(13), top + S(114), rightW - S(26), S(46));
            folderButton.Bounds = new Rectangle(rx + S(13), top + S(168), rightW - S(26), S(46));
            setAppRect = new Rectangle(rx, setWorldRect.Bottom + gap, rightW, S(170));
            int acx = rx + S(110);
            Row(themeCombo, L.T("Тема", "Theme"), rx + S(18), acx, setAppRect.Y + S(60), rx + rightW - S(18) - acx);
            Row(langCombo, L.T("Язык", "Language"), rx + S(18), acx, setAppRect.Y + S(110), rx + rightW - S(18) - acx);
        }

        void Row(Control c, string label, int lx, int cx, int y, int cw)
        {
            settingLabels.Add(new KeyValuePair<Point, string>(new Point(lx, y + S(6)), label));
            c.Bounds = new Rectangle(cx, y, cw, S(36));
        }

        // ---------- window background ----------

        void RebuildBackdrop()
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w <= 0 || h <= 0 || nav == null) return;
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                float sc = Math.Max(w / (float)Art.W, h / (float)Art.H);
                float dw = Art.W * sc, dh = Art.H * sc;
                g.DrawImage(art, (w - dw) / 2f, (h - dh) / 2f, dw, dh);
                g.PixelOffsetMode = PixelOffsetMode.Default;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;

                DrawSidebar(g);
                DrawTopBar(g);
                DrawHeader(g);
                switch (page)
                {
                    case Page.Home: DrawHome(g); break;
                    case Page.Servers: DrawServers(g); break;
                    case Page.Plugins: pluginsPage.DrawBackdrop(g); break;
                    case Page.Mods: modsPage.DrawBackdrop(g); break;
                    case Page.Settings: DrawSettings(g); break;
                    case Page.Backups: Theme.Panel(g, backupsRect, 120); break;
                    case Page.Credits: DrawCredits(g); break;
                }
                using (Pen border = new Pen(Theme.WindowBorder)) g.DrawRectangle(border, 0, 0, w - 1, h - 1);
            }
            Bitmap old = backdrop;
            backdrop = b;
            if (old != null) old.Dispose();
            Invalidate(true);
        }

        void DrawSidebar(Graphics g)
        {
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(Math.Min(255, 175 + Theme.PanelAlphaAdd), Theme.PanelFill)))
                g.FillRectangle(fill, sideRect);
            using (Pen line = new Pen(Color.FromArgb(150, Theme.WindowBorder), Math.Max(1f, Theme.Scale)))
                g.DrawLine(line, sideRect.Right - 1, 0, sideRect.Right - 1, sideRect.Bottom);
            RectangleF logoRect = new RectangleF(S(24), S(26), S(56), S(56));
            Bitmap logo = Logo.For(Theme.Kind);
            if (logo != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(logo, logoRect);
            }
            else Theme.DrawGlyph(g, Glyph.Cube, logoRect, Theme.AccentBright);
            Theme.DrawText(g, "SM", Theme.Brand, Theme.Text, new RectangleF(S(90), S(24), SideW - S(96), S(32)), StringAlignment.Near, false);
            Theme.DrawText(g, "Host", Theme.Brand, Theme.Text, new RectangleF(S(90), S(52), SideW - S(96), S(32)), StringAlignment.Near, false);
            using (LinearGradientBrush lb = new LinearGradientBrush(new RectangleF(S(14), S(100), SideW - S(28), 2),
                Color.FromArgb(0, Theme.Accent), Color.FromArgb(0, Theme.Accent), 0f))
            {
                ColorBlend cb = new ColorBlend();
                cb.Colors = new Color[] { Color.FromArgb(0, Theme.Accent), Color.FromArgb(200, Theme.Accent), Color.FromArgb(0, Theme.Accent) };
                cb.Positions = new float[] { 0f, 0.5f, 1f };
                lb.InterpolationColors = cb;
                g.FillRectangle(lb, S(14), S(100), SideW - S(28), Math.Max(1, S(1.5f)));
            }
        }

        void DrawTopBar(Graphics g)
        {
            int running = runs.Count;
            string text = L.T("Серверов: ", "Servers: ") + running + " / " + Registry.Servers.Count;
            float tw = Theme.Measure(g, text, Theme.Ui).Width;
            RectangleF r = new RectangleF(SideW + S(22), S(12), tw + S(52), S(38));
            using (GraphicsPath p = Theme.Round(r, 9 * Theme.Scale))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Math.Min(255, 160 + Theme.PanelAlphaAdd), Theme.PanelFill))) g.FillPath(b, p);
                Theme.GlowBorder(g, p, Color.FromArgb(150, Theme.FieldBorder), false);
            }
            using (SolidBrush dot = new SolidBrush(running > 0 ? Color.FromArgb(80, 230, 130) : Theme.Muted))
                g.FillEllipse(dot, r.X + S(16), r.Y + (r.Height - S(11)) / 2, S(11), S(11));
            Theme.DrawText(g, text, Theme.Ui, Theme.Text, new RectangleF(r.X + S(36), r.Y, tw + S(10), r.Height), StringAlignment.Near, false);
        }

        void DrawHeader(Graphics g)
        {
            Glyph[] glyphs = { Glyph.Home, Glyph.Servers, Glyph.Puzzle, Glyph.Cube, Glyph.Backup, Glyph.Gear, Glyph.Heart };
            string[] titles = { L.T("Главная", "Home"), L.T("Мои серверы", "My servers"), L.T("Плагины", "Plugins"),
                L.T("Моды", "Mods"), L.T("Резервные копии", "Backups"), L.T("Настройки", "Settings"), "Credits" };
            string[] subs = {
                L.T("Сводка по выбранному серверу", "Overview of the selected server"),
                L.T("Управляйте своими серверами Minecraft", "Manage your Minecraft servers"),
                L.T("Плагины Paper с Modrinth для вашего сервера", "Paper plugins from Modrinth for your server"),
                L.T("Моды с Modrinth для вашего сервера", "Mods from Modrinth for your server"),
                L.T("Копии мира выбранного сервера", "World copies of the selected server"),
                L.T("Параметры сервера и программы", "Server and program settings"),
                L.T("Кто сделал SM Host и на чём он держится", "Who made SM Host and what it is built on") };
            int i = (int)page, x0 = SideW + S(22);
            Theme.DrawGlyph(g, glyphs[i], new RectangleF(x0, S(72), S(54), S(54)), Theme.AccentBright);
            Theme.DrawText(g, titles[i], Theme.Title, Theme.Text, new RectangleF(x0 + S(72), S(64), S(700), S(42)), StringAlignment.Near, true);
            string sub = subs[i];
            if (current != null && page != Page.Servers && page != Page.Home && page != Page.Credits) sub += "  ·  " + current.Name;
            Theme.DrawText(g, sub, Theme.Ui, Theme.TextDim, new RectangleF(x0 + S(74), S(106), S(700), S(24)), StringAlignment.Near, true);
        }

        static void Header(Graphics g, Rectangle panel, Glyph glyph, string title)
        {
            Theme.DrawGlyph(g, glyph, new RectangleF(panel.X + S(16), panel.Y + S(12), S(22), S(22)), Theme.AccentBright);
            Theme.DrawText(g, title, Theme.UiBold, Theme.Text, new RectangleF(panel.X + S(48), panel.Y + S(8), panel.Width - S(110), S(30)), StringAlignment.Near, true);
        }

        static void Badge(Graphics g, Rectangle panel, string text)
        {
            float w = Theme.Measure(g, text, Theme.Small).Width + S(18);
            RectangleF r = new RectangleF(panel.Right - S(16) - w, panel.Y + S(12), w, S(24));
            using (GraphicsPath p = Theme.Round(r, 7 * Theme.Scale))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(190, Theme.Field)))
            {
                g.FillPath(b, p);
                Theme.GlowBorder(g, p, Theme.FieldBorder, false);
            }
            Theme.DrawText(g, text, Theme.Small, Theme.Text, r, StringAlignment.Center, false);
        }

        void DrawServerChips(Graphics g, float x, float y, float maxRight)
        {
            if (current == null) return;
            string[] tx = { current.McVersion, Catalog.Title(current.Loader), ReadProp("max-players", "20") + L.T(" мест", " slots") };
            Glyph[] gl = { Glyph.Cube, Glyph.Gear, Glyph.Players };
            for (int k = 0; k < tx.Length; k++)
            {
                float cw = Ui2.ChipWidth(g, gl[k], tx[k], Theme.Ui);
                if (x + cw > maxRight) break;
                Ui2.Chip(g, new RectangleF(x, y, cw, S(32)), gl[k], tx[k], Theme.Ui);
                x += cw + S(10);
            }
        }

        void DrawHome(Graphics g)
        {
            Theme.Panel(g, homeCardRect, 140);
            float tx = homeThumbRect.Right + S(22);
            if (current != null)
            {
                Ui2.Picture(g, ThumbFor(current), homeThumbRect, 10 * Theme.Scale, true);
                using (GraphicsPath tp = Theme.Round(homeThumbRect, 10 * Theme.Scale)) Theme.GlowBorder(g, tp, Color.FromArgb(140, Theme.FieldBorder), false);
                Theme.DrawText(g, current.Name, Theme.Title, Theme.Text, new RectangleF(tx, homeCardRect.Y + S(52), homeCardRect.Right - tx - S(18), S(44)), StringAlignment.Near, true);
                DrawServerChips(g, tx, homeCardRect.Y + S(100), homeCardRect.Right - S(18));
            }
            else
            {
                Theme.DrawGlyph(g, Glyph.Servers, new RectangleF(homeThumbRect.X + homeThumbRect.Width / 2 - S(32), homeThumbRect.Y + homeThumbRect.Height / 2 - S(32), S(64), S(64)), Theme.Muted);
                Theme.DrawText(g, L.T("Серверов пока нет", "No servers yet"), Theme.Title, Theme.Text, new RectangleF(tx, homeCardRect.Y + S(52), homeCardRect.Right - tx - S(18), S(44)), StringAlignment.Near, true);
                Theme.DrawText(g, L.T("Выберите версию и ядро — остальное программа скачает сама", "Pick a version and a loader — the program downloads the rest"),
                    Theme.Ui, Theme.TextDim, new RectangleF(tx, homeCardRect.Y + S(100), homeCardRect.Right - tx - S(18), S(28)), StringAlignment.Near, true);
            }
            Theme.Panel(g, homeEventsRect, 120);
            Header(g, homeEventsRect, Glyph.Console, L.T("Последние события", "Recent events"));
            Theme.Panel(g, homeConnRect, 140);
            Header(g, homeConnRect, Glyph.Wifi, L.T("Подключение", "Connection"));
            using (SolidBrush text = new SolidBrush(Theme.Text))
            {
                g.DrawString(lanText, Theme.Ui, text, lanPos);
                g.DrawString(L.T("Адрес для друзей (из playit.gg):", "Address for friends (from playit.gg):"), Theme.Ui, text, addrCaptionPos);
            }
            Theme.Panel(g, homePlayersRect, 140);
            Header(g, homePlayersRect, Glyph.Players, L.T("Игроки онлайн", "Players online"));
            Badge(g, homePlayersRect, players.Count.ToString());
        }

        void DrawServers(Graphics g)
        {
            if (Registry.Servers.Count == 0)
                Ui2.Wrap(g, L.T("Серверов пока нет. Нажмите «Создать сервер»: выберите версию и ядро, остальное программа скачает сама.",
                    "No servers yet. Click “Create server”: pick a version and a loader, the program downloads everything else."),
                    Theme.Ui, Theme.TextDim, new RectangleF(cards.Left + S(20), cards.Top + S(30), cards.Width - S(40), S(60)));
            Theme.Panel(g, srvTabsRect, 130);
            Theme.Panel(g, srvDetailRect, 140);
            if (current != null)
            {
                Ui2.Picture(g, ThumbFor(current), srvThumbRect, 9 * Theme.Scale, true);
                using (GraphicsPath tp = Theme.Round(srvThumbRect, 9 * Theme.Scale)) Theme.GlowBorder(g, tp, Color.FromArgb(140, Theme.FieldBorder), false);
                float tx = srvThumbRect.Right + S(16);
                Theme.DrawText(g, current.Name, Theme.H2, Theme.Text, new RectangleF(tx, srvDetailRect.Y + S(16), srvDetailRect.Right - tx - S(16), S(32)), StringAlignment.Near, true);
            }
            Theme.Panel(g, srvPlayersRect, 140);
            Header(g, srvPlayersRect, Glyph.Players, L.T("Игроки онлайн", "Players online"));
            Badge(g, srvPlayersRect, players.Count.ToString());
        }

        void DrawSettings(Graphics g)
        {
            Theme.Panel(g, setServerRect, 140);
            Header(g, setServerRect, Glyph.Servers, current == null ? L.T("Сервер", "Server") : current.Name);
            Theme.Panel(g, setWorldRect, 140);
            Header(g, setWorldRect, Glyph.Cube, L.T("Мир, файлы, расписание", "World, files, schedule"));
            Theme.Panel(g, setAppRect, 140);
            Header(g, setAppRect, Glyph.Gear, L.T("Программа", "Program"));
            using (SolidBrush text = new SolidBrush(Theme.Text))
                foreach (KeyValuePair<Point, string> l in settingLabels) g.DrawString(l.Value, Theme.Ui, text, l.Key);
        }

        // Server thumbnail: a piece of the current theme's pixel background, different for every server.
        Bitmap ThumbFor(ServerInfo s)
        {
            Bitmap bmp;
            if (thumbs.TryGetValue(s.Dir, out bmp)) return bmp;
            int idx = Math.Max(0, Registry.Servers.IndexOf(s));
            int tw = 160, th = 103;
            int x = 20 + (idx * 113) % (Art.W - tw - 40), y = Art.H - th - (idx * 29) % 60;
            bmp = new Bitmap(tw, th, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(bmp))
                g.DrawImage(art, new Rectangle(0, 0, tw, th), new Rectangle(x, y, tw, th), GraphicsUnit.Pixel);
            thumbs[s.Dir] = bmp;
            return bmp;
        }

        void ClearThumbs()
        {
            foreach (Bitmap b in thumbs.Values) b.Dispose();
            thumbs.Clear();
        }

        // ---------- server cards and stats ----------

        void RefreshCards()
        {
            List<ServerCard> list = new List<ServerCard>();
            foreach (ServerInfo s in Registry.Servers)
            {
                ServerCard c = new ServerCard();
                c.Name = s.Name;
                c.Version = s.McVersion;
                c.Loader = Catalog.Title(s.Loader);
                c.Thumb = ThumbFor(s);
                c.Tag = s;
                ServerRun r = RunOf(s);
                c.Players = (r != null ? r.Players.Count.ToString() : "0") + " / " + s.ReadProp("max-players", "20");
                if (r != null && r.State == State.Running)
                {
                    c.Status = "Online";
                    c.StatusColor = Color.FromArgb(80, 230, 130);
                    c.Tps = r.Tps;
                    c.TpsText = r.Tps.Count > 0 ? r.Tps[r.Tps.Count - 1].ToString("0.0#") : null;
                }
                else if (r != null)
                {
                    c.Status = r.State == State.Stopping ? L.T("Останавливается...", "Stopping...") : L.T("Запускается...", "Starting...");
                    c.StatusColor = Color.FromArgb(255, 190, 80);
                }
                else
                {
                    c.Status = "Offline";
                    c.StatusColor = Theme.Muted;
                }
                list.Add(c);
            }
            cards.SetItems(list, current == null ? -1 : Registry.Servers.IndexOf(current));
        }

        void SetTile(int kind, string value, Color color)
        {
            // kind: 0 TPS, 1 memory, 2 players, 3 CPU
            if (kind == 0) { homeTiles[0].Set(value, color); srvTiles[0].Set(value, color); }
            else if (kind == 1) { homeTiles[1].Set(value, color); srvTiles[1].Set(value, color); }
            else if (kind == 2) { homeTiles[3].Set(value, color); srvTiles[2].Set(value, color); }
            else homeTiles[2].Set(value, color);
        }

        void SetMemFraction(float f)
        {
            homeTiles[1].SetFraction(f);
            srvTiles[1].SetFraction(f);
        }

        void ClearPlayers() { players.Clear(); playersMini.Clear(); }

        void UpdatePlayersHeader()
        {
            tabs.SetText(1, L.T("Игроки", "Players") + " (" + players.Count + ")");
            SetTile(2, players.Count + " / " + ReadProp("max-players", "20"), Color.Empty);
            if (players.Count == playersShown) return;
            playersShown = players.Count;
            if (backdrop != null) RebuildBackdrop();
        }

        // ---------- servers: select, rename, delete ----------

        void SelectServer(ServerInfo target)
        {
            if (target == current || state == State.Installing) return;
            SwitchTo(target);   // a running server keeps running in the background
        }

        void ServerMenu(ServerInfo s, Point at)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(L.T("Открыть папку", "Open folder"), null, delegate { OpenPath(s.Dir); });
            menu.Items.Add(L.T("Переименовать...", "Rename..."), null, delegate { RenameServer(s); });
            menu.Items.Add(L.T("Удалить сервер...", "Delete server..."), null, delegate { DeleteServer(s); });
            menu.Show(at);
        }

        void RenameServer(ServerInfo s)
        {
            using (InputDialog dlg = new InputDialog(L.T("Переименовать сервер", "Rename server"), L.T("Новое название:", "New name:"), s.Name, L.T("Сохранить", "Save")))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK || dlg.Value.Length == 0) return;
                s.Name = dlg.Value;
                s.Save();
            }
            RefreshServerUi();
        }

        void DeleteServer(ServerInfo s)
        {
            string stopFirst = L.T("Сначала остановите сервер «", "Stop server “") + s.Name + L.T("».", "” first.");
            if (state == State.Installing && RunOf(s) == null) return;
            if (WarnIfBusy(s, stopFirst)) return;
            if (string.Equals(s.Dir.TrimEnd('\\'), exeDir, StringComparison.OrdinalIgnoreCase))
            {
                Warn(L.T("Этот сервер лежит в папке самой программы, поэтому удалить его отсюда нельзя. Закройте программу и удалите папку вручную.",
                    "This server lives in the program's own folder, so it can't be deleted from here. Close the program and delete the folder manually."));
                return;
            }
            DialogResult r = MessageBox.Show(this,
                L.T("Удалить сервер «", "Delete server “") + s.Name + L.T("»?\n\nПапка ", "”?\n\nThe folder ") + s.Dir +
                L.T(" будет перемещена в Корзину — оттуда её можно восстановить.", " will be moved to the Recycle Bin, where it can be restored."),
                AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;
            // while the question was open, a restart after a crash could have started the server
            if (WarnIfBusy(s, stopFirst) || state == State.Installing) return;
            worldBusy.Add(s);
            string dir = s.Dir;
            Background(L.T("Удаление сервера...", "Deleting the server..."),
                delegate
                {
                    if (Directory.Exists(dir)) FileSystem.DeleteDirectory(dir, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                    return null;
                },
                delegate
                {
                    worldBusy.Remove(s);
                    Registry.Servers.Remove(s);
                    logs.Remove(s);
                    crashes.Remove(s);
                    ClearThumbs();
                    if (current == s)
                    {
                        current = null;
                        if (Registry.Servers.Count > 0) Activate(Registry.Servers[0]);
                        else
                        {
                            Registry.ActiveDir = null;
                            Registry.Save();
                            ShowRunView();
                            RefreshServerUi();
                            SetState(State.NoServer);
                        }
                    }
                    else
                    {
                        Registry.Save();
                        RefreshServerUi();
                    }
                    Log(L.T("Сервер «", "Server “") + s.Name + L.T("» удалён (папка в Корзине).", "” deleted (folder is in the Recycle Bin)."), ConsolePanel);
                },
                delegate { worldBusy.Remove(s); });
        }

        void OpenServerFile(int k)
        {
            if (current == null) return;
            string level = ReadProp("level-name", "world");
            string[] paths = { current.Dir, Path.Combine(current.Dir, current.Loader == Loader.Paper ? "plugins" : "mods"), Path.Combine(current.Dir, "config"),
                Path.Combine(current.Dir, "logs"), Path.Combine(current.Dir, level), null };
            if (k == 5) { OpenProperties(); return; }
            if (!Directory.Exists(paths[k]))
            {
                Warn(L.T("Папки пока нет: ", "The folder doesn't exist yet: ") + paths[k]);
                return;
            }
            OpenPath(paths[k]);
        }

        // ---------- backups ----------

        void RefreshBackups()
        {
            List<CardItem> list = new List<CardItem>();
            backupList.EmptyText = current == null ? L.T("Сервер не выбран.", "No server selected.")
                : L.T("Копий пока нет. Нажмите «Создать бэкап» (можно и на работающем сервере) или включите «Автобэкапы».", "No backups yet. Click “Create backup” (works on a running server too) or turn on “Auto backups”.");
            if (current != null)
            {
                string dir = Path.Combine(current.Dir, "backups");
                if (Directory.Exists(dir))
                {
                    List<FileInfo> files = new List<FileInfo>();
                    foreach (string f in Directory.GetFiles(dir, "*.zip")) files.Add(new FileInfo(f));
                    files.Sort(delegate(FileInfo a, FileInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); });
                    foreach (FileInfo f in files)
                    {
                        CardItem it = new CardItem();
                        it.IconGlyph = Glyph.Backup;
                        it.Title = f.LastWriteTime.ToString("dd.MM.yyyy  HH:mm");
                        it.Desc = f.Name;
                        it.Meta.Add(new KeyValuePair<Glyph, string>(Glyph.File, (f.Length / 1048576.0).ToString("0.0") + L.T(" МБ", " MB")));
                        it.Buttons = new string[] { L.T("Восстановить", "Restore"), L.T("Удалить", "Delete") };
                        it.ButtonGlyphs = new Glyph[] { Glyph.Restart, Glyph.Trash };
                        it.DangerButton = 1;
                        it.Tag = f.FullName;
                        list.Add(it);
                    }
                }
            }
            backupList.SetItems(list, true);
        }

        void OnBackupButton(CardItem item, int button)
        {
            string path = item.Tag as string;
            if (path == null || current == null) return;
            if (button == 1)
            {
                DialogResult r = MessageBox.Show(this, L.T("Удалить копию ", "Delete backup ") + Path.GetFileName(path) + L.T("? Файл уйдёт в Корзину.", "? The file goes to the Recycle Bin."),
                    AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (r != DialogResult.Yes) return;
                try { FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin); }
                catch (Exception ex) { Warn(ex.Message); }
                RefreshBackups();
                return;
            }
            RestoreBackup(path);
        }

        void RestoreBackup(string zip)
        {
            ServerInfo s = current;
            string stopFirst = L.T("Сначала остановите сервер.", "Stop the server first.");
            if (WarnIfBusy(s, stopFirst)) return;
            string level = s.ReadProp("level-name", "world"), worldDir = Path.Combine(s.Dir, level);
            DialogResult r = MessageBox.Show(this,
                L.T("Восстановить мир из копии ", "Restore the world from ") + Path.GetFileName(zip) + "?\n\n" +
                L.T("Текущий мир перед заменой сам сохранится отдельной копией.", "The current world is saved as a separate backup before it is replaced."),
                AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;
            // while the question was open, a restart after a crash could have started the server
            if (WarnIfBusy(s, stopFirst)) return;
            worldBusy.Add(s);
            Background(L.T("Восстановление мира...", "Restoring the world..."),
                delegate
                {
                    string backups = Path.Combine(s.Dir, "backups");
                    List<string> existing = WorldBackup.Folders(s);
                    if (existing.Count > 0)
                    {
                        string safety = Path.Combine(backups, level + "-before-restore-" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".zip");
                        int skipped = WorldBackup.Zip(s.Dir, existing, safety);
                        if (skipped > 0)
                        {
                            // the current world can't be saved completely, so it must not be replaced; the partial copy is useless
                            try { File.Delete(safety); } catch { }
                            throw new Exception(string.Format(L.T("мир не восстановлен, текущий мир не тронут: не удалось сохранить его копию, занятых файлов: {0}. Закройте программы, которые их используют, и попробуйте ещё раз.",
                                "the world was not restored and the current one is untouched: it could not be backed up, busy files: {0}. Close the programs that use them and try again."), skipped));
                        }
                    }
                    string tmp = Path.Combine(s.Dir, ".restore-tmp");
                    if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                    ZipFile.ExtractToDirectory(zip, tmp);
                    string[] dirs = Directory.GetDirectories(tmp);
                    if (dirs.Length <= 1 || Directory.GetFiles(tmp).Length > 0)
                    {
                        // a single world folder (or the world files right in the archive root)
                        string src = dirs.Length == 1 && Directory.GetFiles(tmp).Length == 0 ? dirs[0] : tmp;
                        if (Directory.Exists(worldDir)) Directory.Delete(worldDir, true);
                        Directory.Move(src, worldDir);
                    }
                    else
                    {
                        // the world and separate dimensions (Paper: world, world_nether, world_the_end)
                        string baseName = null;
                        foreach (string d in dirs)
                        {
                            string n = Path.GetFileName(d);
                            if (baseName == null || n.Length < baseName.Length) baseName = n;
                        }
                        foreach (string d in dirs)
                        {
                            string n = Path.GetFileName(d);
                            string target = n == baseName ? level : n.StartsWith(baseName + "_") ? level + n.Substring(baseName.Length) : n;
                            string dst = Path.Combine(s.Dir, target);
                            if (Directory.Exists(dst)) Directory.Delete(dst, true);
                            Directory.Move(d, dst);
                        }
                    }
                    if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                    return null;
                },
                delegate
                {
                    worldBusy.Remove(s);
                    Log(L.T("Мир восстановлен из копии ", "World restored from ") + Path.GetFileName(zip), ConsolePanel);
                    RefreshBackups();
                },
                delegate { worldBusy.Remove(s); });
        }

        // ---------- server settings ----------

        void LoadProps()
        {
            loading = true;
            bool has = current != null;
            motdBox.Text = has ? ServerInfo.MotdToField(ReadProp("motd", "")) : "";
            maxPlayersBox.Text = has ? ReadProp("max-players", "20") : "";
            portBox.Text = has ? ReadProp("server-port", "25565") : "";
            difficultyCombo.SetItems(difficultyCombo.Items.ToArray(), PropIndex(ReadProp("difficulty", "normal"), Difficulties, 2));
            gamemodeCombo.SetItems(gamemodeCombo.Items.ToArray(), PropIndex(ReadProp("gamemode", "survival"), GameModes, 0));
            pvpCheck.Checked = ReadProp("pvp", "true") == "true";
            whitelistCheck.Checked = ReadProp("white-list", "false") == "true";
            foreach (Control c in new Control[] { motdBox, maxPlayersBox, portBox, difficultyCombo, gamemodeCombo, pvpCheck, whitelistCheck, savePropsButton, openPropsButton, folderButton })
                c.Enabled = has;
            loading = false;
        }

        void OpenAdvancedProps()
        {
            if (current == null) return;
            using (PropsDialog dlg = new PropsDialog(current, proc != null))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (dlg.Changed == 0) return;
                Log(L.T("Расширенные настройки сохранены (изменено параметров: ", "Advanced settings saved (parameters changed: ") + dlg.Changed +
                    L.T("). Они применятся после перезапуска сервера.", "). They take effect after a server restart."), ConsolePanel);
            }
            LoadProps();
            UpdateLanLabel();
            RebuildBackdrop();
        }

        static int PropIndex(string value, string[] names, int fallback)
        {
            int n;
            if (int.TryParse(value, out n) && n >= 0 && n < names.Length) return n;
            int i = Array.IndexOf(names, value.ToLowerInvariant());
            return i >= 0 ? i : fallback;
        }

        void SaveProps()
        {
            if (current == null) return;
            int maxPlayers, port;
            if (!int.TryParse(maxPlayersBox.Text.Trim(), out maxPlayers) || maxPlayers < 1 || maxPlayers > 1000)
            {
                Warn(L.T("Максимум игроков — число от 1 до 1000.", "Max players must be a number from 1 to 1000."));
                return;
            }
            if (!int.TryParse(portBox.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                Warn(L.T("Порт — число от 1 до 65535.", "Port must be a number from 1 to 65535."));
                return;
            }
            Dictionary<string, string> v = new Dictionary<string, string>();
            v["motd"] = ServerInfo.MotdFromField(motdBox.Text.Trim());
            v["max-players"] = maxPlayers.ToString();
            v["server-port"] = port.ToString();
            v["difficulty"] = Difficulties[Math.Max(0, difficultyCombo.SelectedIndex)];
            v["gamemode"] = GameModes[Math.Max(0, gamemodeCombo.SelectedIndex)];
            v["pvp"] = pvpCheck.Checked ? "true" : "false";
            v["white-list"] = whitelistCheck.Checked ? "true" : "false";
            try
            {
                current.WriteProps(v);
                Log(L.T("Настройки сохранены. Они применятся после перезапуска сервера.", "Settings saved. They take effect after a server restart."), ConsolePanel);
                UpdateLanLabel();
                RebuildBackdrop();
            }
            catch (Exception ex) { Warn(L.T("Не удалось сохранить настройки: ", "Could not save the settings: ") + ex.Message); }
        }
    }

    // Small window for entering one line (renaming a server, a message to a player).
    class InputDialog : Form
    {
        static int S(float v) { return Theme.S(v); }
        readonly NeonTextBox box;
        public string Value { get { return box.Text.Trim(); } }

        public InputDialog(string title, string label, string initial, string okText)
        {
            AutoScaleMode = AutoScaleMode.None;
            Text = title;
            Font = Theme.Ui;
            BackColor = Theme.DialogBack;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(S(480), S(130));

            int x = S(16), w = S(448);
            GlowLabel lbl = new GlowLabel();
            lbl.Text = label;
            lbl.ForeColor = Theme.TextDim;
            lbl.Bounds = new Rectangle(x, S(14), w, S(20));
            box = new NeonTextBox();
            box.Name = "inputBox";
            box.Bounds = new Rectangle(x, S(38), w, S(36));
            box.Text = initial ?? "";
            box.CaretToEnd();
            box.KeyDown += delegate(object o, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DialogResult = DialogResult.OK; }
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; DialogResult = DialogResult.Cancel; }
            };
            NeonButton ok = new NeonButton(okText, Glyph.None);
            ok.Primary = true;
            ok.Bounds = new Rectangle(x + w - S(145), S(84), S(148), S(38));
            ok.Click += delegate { DialogResult = DialogResult.OK; };
            NeonButton cancel = new NeonButton(L.T("Отмена", "Cancel"), Glyph.None);
            cancel.Bounds = new Rectangle(ok.Left - S(8) - S(110), S(84), S(113), S(38));
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.AddRange(new Control[] { lbl, box, ok, cancel });
            ActiveControl = box;
        }

        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(BackColor); }
    }
}
