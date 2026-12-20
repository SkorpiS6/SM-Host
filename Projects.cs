// "Plugins" and "Mods" pages: Modrinth search with categories and paging, details of the selected project,
// installing and removing files in the plugins or mods folder of the selected server. Icons are cached on disk.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

namespace McPanel
{
    class ProjectPage
    {
        const int PerPage = 20;
        static int S(float v) { return Theme.S(v); }

        readonly MainForm form;
        public readonly bool Plugins;
        public readonly List<Control> Controls = new List<Control>();
        readonly NeonTextBox search;
        readonly ChipBar chips;
        readonly CardListView list;
        readonly Pager pager;
        readonly DetailView detail;
        readonly NeonButton installButton, moreButton, importButton, folderButton;
        readonly GlowLabel status;
        Rectangle detailRect;

        readonly string[] mainIds, moreIds, moreTitles;
        int chip;
        string moreId;
        int pageNo = 1;
        bool loaded, demo;
        int request;
        ServerInfo server;

        public ProjectPage(MainForm form, bool plugins)
        {
            this.form = form;
            Plugins = plugins;

            search = new NeonTextBox();
            search.Name = plugins ? "pluginSearch" : "modSearch";
            search.Placeholder = plugins ? L.T("Поиск плагинов...", "Search plugins...") : L.T("Поиск модов...", "Search mods...");
            search.KeyDown += delegate(object o, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                if (chip == chips.Items.Count - 1) { chip = 1; chips.Selected = 1; }
                pageNo = 1;
                Refresh();
            };

            chips = new ChipBar();
            chips.Add(L.T("Популярные", "Popular"), Glyph.Heart, false);
            chips.Add(L.T("Все", "All"), Glyph.None, false);
            if (plugins)
            {
                chips.Add(L.T("Экономика", "Economy"), Glyph.None, false);
                chips.Add(L.T("Утилиты", "Utility"), Glyph.None, false);
                mainIds = new string[] { null, null, "economy", "utility" };
                moreIds = new string[] { "minigame", "management", "social", "adventure", "game-mechanics", "optimization", "worldgen", "transportation", "equipment", "library" };
                moreTitles = new string[] { L.T("Мини-игры", "Minigames"), L.T("Управление", "Management"), L.T("Общение", "Social"), L.T("Приключения", "Adventure"), L.T("Механики", "Game mechanics"),
                    L.T("Оптимизация", "Optimization"), L.T("Генерация мира", "World generation"), L.T("Транспорт", "Transportation"), L.T("Снаряжение", "Equipment"), L.T("Библиотеки", "Libraries") };
            }
            else
            {
                chips.Add(L.T("Техно", "Tech"), Glyph.None, false);
                chips.Add(L.T("Механики", "Mechanics"), Glyph.None, false);
                mainIds = new string[] { null, null, "technology", "game-mechanics" };
                moreIds = new string[] { "adventure", "optimization", "utility", "storage", "magic", "worldgen", "mobs", "food", "equipment", "decoration", "transportation", "library" };
                moreTitles = new string[] { L.T("Приключения", "Adventure"), L.T("Оптимизация", "Optimization"), L.T("Утилиты", "Utility"), L.T("Хранение", "Storage"), L.T("Магия", "Magic"),
                    L.T("Генерация мира", "World generation"), L.T("Мобы", "Mobs"), L.T("Еда", "Food"), L.T("Снаряжение", "Equipment"), L.T("Декор", "Decoration"),
                    L.T("Транспорт", "Transportation"), L.T("Библиотеки", "Libraries") };
            }
            chips.Add(L.T("Ещё", "More"), Glyph.None, true);
            chips.Add(L.T("Установленные", "Installed"), Glyph.None, false);
            chips.ItemClicked += OnChip;

            list = new CardListView();
            list.ButtonClicked += OnListButton;
            list.SelectionChanged += delegate { ShowDetail(); };
            pager = new Pager();
            pager.PageChanged += delegate(int p) { pageNo = p; Refresh(); };
            status = new GlowLabel();
            status.ForeColor = Theme.TextDim;

            detail = new DetailView();
            installButton = new NeonButton(L.T("Установить", "Install"), Glyph.Download);
            installButton.Primary = true;
            installButton.Click += delegate
            {
                CardItem it = list.SelectedItem;
                if (it != null && !it.Busy) OnListButton(it, 0);
            };
            moreButton = new NeonButton(L.T("Подробнее", "Details"), Glyph.External);
            moreButton.Click += delegate
            {
                ProjectHit h = list.SelectedItem == null ? null : list.SelectedItem.Tag as ProjectHit;
                if (h != null) Open("https://modrinth.com/" + (Plugins ? "plugin/" : "mod/") + h.Slug);
            };
            folderButton = new NeonButton(L.T("Папка", "Folder"), Glyph.Folder);
            folderButton.Click += delegate
            {
                if (server == null) return;
                Directory.CreateDirectory(TargetDir);
                Open(TargetDir);
            };
            Controls.AddRange(new Control[] { search, chips, list, pager, status, detail, installButton, moreButton, folderButton });
            if (!plugins)
            {
                importButton = new NeonButton(L.T("Импорт сборки CurseForge", "Import CurseForge pack"), Glyph.Puzzle);
                importButton.Click += delegate
                {
                    if (server == null || !Available) return;
                    if (form.IsRunning(server))
                    {
                        MessageBox.Show(form, L.T("Сначала остановите сервер: сборка перезапишет его моды и настройки.", "Stop the server first: the pack overwrites its mods and settings."),
                            MainForm.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    using (ImportPackDialog dlg = new ImportPackDialog(server)) dlg.ShowDialog(form);
                    if (chip == chips.Items.Count - 1) Refresh();
                };
                Controls.Add(importButton);
            }
        }

        string TargetDir { get { return Path.Combine(server.Dir, Plugins ? "plugins" : "mods"); } }

        string[] Loaders
        {
            get
            {
                if (Plugins) return new string[] { "paper", "spigot", "bukkit" };
                switch (server.Loader)
                {
                    case Loader.Forge: return new string[] { "forge" };
                    case Loader.NeoForge: return new string[] { "neoforge" };
                    default: return new string[] { "fabric" };
                }
            }
        }

        bool Available
        {
            get
            {
                if (demo) return true;
                if (server == null) return false;
                if (Plugins) return server.Loader == Loader.Paper;
                return server.Loader == Loader.Fabric || server.Loader == Loader.Forge || server.Loader == Loader.NeoForge;
            }
        }

        string UnavailableText
        {
            get
            {
                if (server == null) return L.T("Сначала создайте сервер на странице «Мои серверы».", "Create a server on the My servers page first.");
                if (Plugins)
                    return L.T("Плагины работают на серверах Paper. Создайте сервер с ядром Paper на странице «Мои серверы» — и здесь появится каталог плагинов.",
                        "Plugins run on Paper servers. Create a server with the Paper loader on the My servers page and the plugin catalog appears here.");
                if (server.Loader == Loader.Paper)
                    return L.T("Это сервер Paper: на нём работают плагины, а не моды. Откройте страницу «Плагины».", "This is a Paper server: it runs plugins, not mods. Open the Plugins page.");
                if (server.Loader == Loader.OptiFine)
                    return L.T("OptiFine ставят сами игроки в свою игру (версия ", "Players install OptiFine into their own game (version ") + server.McVersion +
                        L.T("), на сервер он не нужен. Страница загрузки: optifine.net/downloads", "); the server doesn't need it. Download page: optifine.net/downloads");
                return L.T("Vanilla не загружает моды. Для модов создайте сервер Fabric, Forge или NeoForge.", "Vanilla doesn't load mods. For mods, create a Fabric, Forge or NeoForge server.");
            }
        }

        void Open(string path)
        {
            try { Process.Start(path); } catch { }
        }

        // ---------- layout and background ----------

        public void Layout(int x0, int top, int right, int bottom, int leftW, int rightW, int rx, int gap)
        {
            search.Bounds = new Rectangle(right - S(330), S(79), S(330), S(40));
            int bx = search.Left - S(12);
            if (importButton != null)
            {
                importButton.Bounds = new Rectangle(bx - S(260) + S(3), S(76), S(260), S(46));
                bx = importButton.Left - S(8);
            }
            folderButton.Bounds = new Rectangle(bx - S(130) + S(3), S(76), S(130), S(46));
            chips.Bounds = new Rectangle(x0 - S(2), top, leftW + S(4), S(44));
            list.Bounds = new Rectangle(x0 - S(3), top + S(56), leftW + S(6), bottom - top - S(56) - S(62));
            status.Bounds = new Rectangle(x0, bottom - S(44), leftW / 3, S(36));
            pager.Bounds = new Rectangle(x0 + leftW / 3, bottom - S(50), leftW * 2 / 3, S(48));
            detailRect = new Rectangle(rx, top, rightW, bottom - top);
            detail.Bounds = new Rectangle(rx + S(18), top + S(18), rightW - S(36), bottom - top - S(18) - S(136));
            installButton.Bounds = new Rectangle(rx + S(15), bottom - S(124), rightW - S(30), S(52));
            moreButton.Bounds = new Rectangle(rx + S(15), bottom - S(64), rightW - S(30), S(48));
        }

        public void DrawBackdrop(Graphics g)
        {
            Theme.Panel(g, detailRect, 140);
        }

        // ---------- data ----------

        public void Shown()
        {
            if (server != form.Current && !demo) { server = form.Current; loaded = false; }
            if (!loaded) Refresh();
        }

        public void ServerChanged()
        {
            if (demo) return;
            server = form.Current;
            loaded = false;
            pageNo = 1;
            if (search.Visible) Refresh();
        }

        void OnChip(int index, Rectangle at)
        {
            ChipItem c = chips.Items[index];
            if (c.More)
            {
                ContextMenuStrip menu = new ContextMenuStrip();
                for (int i = 0; i < moreIds.Length; i++)
                {
                    int k = i;
                    ToolStripMenuItem mi = new ToolStripMenuItem(moreTitles[i], null, delegate
                    {
                        moreId = moreIds[k];
                        chips.Items[index].Text = moreTitles[k];
                        chip = index;
                        chips.Selected = index;
                        pageNo = 1;
                        Refresh();
                    });
                    mi.Checked = moreId == moreIds[i] && chip == index;
                    menu.Items.Add(mi);
                }
                menu.Show(new Point(at.Left, at.Bottom));
                return;
            }
            chip = index;
            chips.Selected = index;
            pageNo = 1;
            Refresh();
        }

        void Refresh()
        {
            loaded = true;
            if (demo) return;
            bool ok = Available;
            foreach (Control c in new Control[] { search, chips, pager, folderButton }) c.Enabled = ok;
            if (importButton != null) importButton.Enabled = ok;
            if (!ok)
            {
                list.EmptyText = UnavailableText;
                list.SetItems(new List<CardItem>(), false);
                pager.Set(1, 1);
                status.Text = "";
                ShowDetail();
                return;
            }
            if (chip == chips.Items.Count - 1) { ShowInstalled(); return; }

            string category = chip < mainIds.Length ? mainIds[chip] : moreId;
            string index = chip == 1 || search.Text.Trim().Length > 0 ? "relevance" : "downloads";
            string query = search.Text.Trim(), mc = server.McVersion;
            string[] loaders = Loaders;
            int offset = (pageNo - 1) * PerPage, id = ++request;
            list.EmptyText = L.T("Загрузка...", "Loading...");
            list.SetItems(new List<CardItem>(), false);
            status.Text = "";
            ShowDetail();
            ThreadPool.QueueUserWorkItem(delegate
            {
                ProjectSearch result = null;
                string error = null;
                try { result = Installer.SearchProjects(query, Plugins, loaders, mc, category, index, offset, PerPage); }
                catch (Exception ex) { error = ex.Message; }
                form.Ui(delegate
                {
                    if (id != request) return;
                    if (error != null)
                    {
                        list.EmptyText = L.T("Ошибка: ", "Error: ") + error;
                        list.Invalidate();
                        return;
                    }
                    ShowHits(result);
                });
            });
        }

        void ShowHits(ProjectSearch result)
        {
            List<CardItem> items = new List<CardItem>();
            foreach (ProjectHit h in result.Hits) items.Add(HitItem(h));
            list.EmptyText = L.T("Ничего не найдено для ", "Nothing found for ") + Catalog.Title(server.Loader) + " " + server.McVersion;
            list.SetItems(items, false);
            int pages = Math.Max(1, Math.Min(500, (result.Total + PerPage - 1) / PerPage));
            pager.Set(pageNo, pages);
            status.Text = L.T("Найдено: ", "Found: ") + Ui2.Count(result.Total);
            if (items.Count > 0) list.Select(0);
            else ShowDetail();
        }

        CardItem HitItem(ProjectHit h)
        {
            CardItem it = new CardItem();
            it.IconGlyph = Plugins ? Glyph.Puzzle : Glyph.Cube;
            it.Title = h.Title;
            it.Desc = h.Description;
            it.Meta.Add(new KeyValuePair<Glyph, string>(Glyph.Download, Ui2.Count(h.Downloads)));
            it.Meta.Add(new KeyValuePair<Glyph, string>(Glyph.Heart, Ui2.Count(h.Follows)));
            if (h.Author != null) it.Meta.Add(new KeyValuePair<Glyph, string>(Glyph.Players, h.Author));
            bool inst = IsInstalled(h.Slug);
            it.Buttons = new string[] { inst ? L.T("Установлен", "Installed") : L.T("Установить", "Install") };
            it.ButtonGlyphs = new Glyph[] { inst ? Glyph.None : Glyph.Download };
            it.Busy = inst;
            it.Tag = h;
            CardItem target = it;
            it.Icon = ImageCache.Get(h.IconUrl, form, delegate(Image img) { target.Icon = img; list.Invalidate(); if (list.SelectedItem == target) ShowDetail(); });
            return it;
        }

        bool IsInstalled(string slug)
        {
            if (demo || server == null || !Directory.Exists(TargetDir)) return false;
            string s = slug.ToLowerInvariant();
            foreach (string f in Directory.GetFiles(TargetDir, "*.jar"))
                if (Path.GetFileName(f).ToLowerInvariant().StartsWith(s)) return true;
            return false;
        }

        void ShowInstalled()
        {
            List<CardItem> items = new List<CardItem>();
            if (Directory.Exists(TargetDir))
                foreach (string f in Directory.GetFiles(TargetDir, "*.jar"))
                {
                    FileInfo fi = new FileInfo(f);
                    CardItem it = new CardItem();
                    it.IconGlyph = Plugins ? Glyph.Puzzle : Glyph.Cube;
                    it.Title = Path.GetFileNameWithoutExtension(f);
                    it.Desc = fi.Name;
                    it.Meta.Add(new KeyValuePair<Glyph, string>(Glyph.File, (fi.Length / 1048576.0).ToString("0.0") + L.T(" МБ", " MB")));
                    it.Meta.Add(new KeyValuePair<Glyph, string>(Glyph.Backup, fi.LastWriteTime.ToString("dd.MM.yyyy")));
                    it.Buttons = new string[] { L.T("Удалить", "Delete") };
                    it.ButtonGlyphs = new Glyph[] { Glyph.Trash };
                    it.DangerButton = 0;
                    it.Tag = f;
                    items.Add(it);
                }
            list.EmptyText = Plugins ? L.T("Плагинов пока нет.", "No plugins yet.") : L.T("Модов пока нет.", "No mods yet.");
            list.SetItems(items, false);
            pager.Set(1, 1);
            status.Text = L.T("Установлено: ", "Installed: ") + items.Count;
            if (items.Count > 0) list.Select(0);
            else ShowDetail();
        }

        // ---------- details ----------

        void ShowDetail()
        {
            CardItem it = list.SelectedItem;
            detail.Rows.Clear();
            detail.Gallery = null;
            detail.HasItem = it != null;
            detail.EmptyText = Available ? L.T("Выберите проект в списке", "Pick a project in the list") : "";
            installButton.Visible = moreButton.Visible = it != null && search.Visible;
            if (it == null) { detail.Invalidate(); return; }
            detail.Icon = it.Icon;
            detail.IconGlyph = it.IconGlyph;
            detail.Title = it.Title;
            ProjectHit h = it.Tag as ProjectHit;
            if (h != null)
            {
                detail.Badge = h.Categories.Count > 0 ? h.Categories[0] : "";
                detail.Summary = h.Description;
                detail.Gallery = ImageCache.Get(h.GalleryUrl, form, delegate(Image img) { if (list.SelectedItem == it) { detail.Gallery = img; detail.Invalidate(); } });
                if (h.Author != null) detail.Rows.Add(new KeyValuePair<Glyph, string>(Glyph.Players, L.T("Автор: ", "Author: ") + h.Author));
                detail.Rows.Add(new KeyValuePair<Glyph, string>(Glyph.Download, L.T("Загрузок: ", "Downloads: ") + Ui2.Count(h.Downloads)));
                detail.Rows.Add(new KeyValuePair<Glyph, string>(Glyph.Heart, L.T("Подписчиков: ", "Followers: ") + Ui2.Count(h.Follows)));
                DateTime upd;
                if (h.Updated != null && DateTime.TryParse(h.Updated, out upd))
                    detail.Rows.Add(new KeyValuePair<Glyph, string>(Glyph.Restart, L.T("Обновлён: ", "Updated: ") + upd.ToString("dd.MM.yyyy")));
                int versionRow = detail.Rows.Count;
                detail.Rows.Add(new KeyValuePair<Glyph, string>(Glyph.Cube, L.T("Версия: …", "Version: …")));
                if (!demo && server != null)
                {
                    string slug = h.Slug, mc = server.McVersion;
                    string[] loaders = Loaders;
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        string v = null;
                        try { v = Installer.LatestVersionName(slug, loaders, mc); } catch { }
                        form.Ui(delegate
                        {
                            if (list.SelectedItem != it || detail.Rows.Count <= versionRow) return;
                            detail.Rows[versionRow] = new KeyValuePair<Glyph, string>(Glyph.Cube,
                                v != null ? L.T("Версия: ", "Version: ") + v : L.T("Нет сборки для ", "No build for ") + mc);
                            detail.Invalidate();
                        });
                    });
                }
                installButton.Text = it.Busy ? it.Buttons[0] : L.T("Установить", "Install");
                installButton.Glyph = Glyph.Download;
                installButton.Enabled = !it.Busy;
                moreButton.Visible = true;
            }
            else
            {
                string path = it.Tag as string;
                detail.Badge = Plugins ? L.T("Плагин", "Plugin") : L.T("Мод", "Mod");
                detail.Summary = it.Desc;
                foreach (KeyValuePair<Glyph, string> m in it.Meta) detail.Rows.Add(m);
                detail.Rows.Add(new KeyValuePair<Glyph, string>(Glyph.Folder, path));
                installButton.Text = L.T("Удалить", "Delete");
                installButton.Glyph = Glyph.Trash;
                installButton.Enabled = true;
                moreButton.Visible = false;
            }
            detail.Invalidate();
        }

        // ---------- install and remove ----------

        void OnListButton(CardItem it, int button)
        {
            ProjectHit h = it.Tag as ProjectHit;
            if (h != null) { Install(it, h); return; }
            string path = it.Tag as string;
            if (path == null) return;
            DialogResult r = MessageBox.Show(form, L.T("Удалить ", "Delete ") + Path.GetFileName(path) + L.T("? Файл уйдёт в Корзину.", "? The file goes to the Recycle Bin."),
                MainForm.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;
            try
            {
                FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                status.Text = L.T("Удалено. Перезапустите сервер.", "Deleted. Restart the server.");
            }
            catch (Exception ex) { status.Text = L.T("Ошибка удаления: ", "Delete failed: ") + ex.Message; }
            ShowInstalled();
        }

        void Install(CardItem it, ProjectHit h)
        {
            if (demo || server == null) return;
            it.Busy = true;
            it.Buttons = new string[] { L.T("Скачивание...", "Downloading...") };
            list.Invalidate();
            ShowDetail();
            string dir = TargetDir, slug = h.Slug, mc = server.McVersion;
            ServerInfo target = server;   // while it downloads, the user may select another server
            string[] loaders = Loaders;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string file = null, error = null;
                try
                {
                    Directory.CreateDirectory(dir);
                    file = Installer.InstallProject(dir, slug, loaders, mc);
                }
                catch (Exception ex) { error = ex.Message; }
                form.Ui(delegate
                {
                    if (file == null)
                    {
                        it.Busy = false;
                        it.Buttons = new string[] { L.T("Установить", "Install") };
                        status.Text = error != null ? L.T("Ошибка: ", "Error: ") + error
                            : L.T("Нет сборки для ", "No build for ") + Catalog.Title(target.Loader) + " " + mc;
                    }
                    else
                    {
                        it.Buttons = new string[] { L.T("Установлен", "Installed") };
                        it.ButtonGlyphs = new Glyph[] { Glyph.None };
                        status.Text = L.T("Установлен: ", "Installed: ") + file;
                        form.NoteTo(target, L.T("Установлен ", "Installed ") + file + L.T(" — перезапустите сервер, чтобы он загрузился.", " — restart the server to load it."));
                    }
                    list.Invalidate();
                    ShowDetail();
                });
            });
        }

        // Sample data for screenshots of the look (--preview switch), no network access.
        public void Demo()
        {
            demo = true;
            loaded = true;
            string[][] data = Plugins
                ? new string[][] {
                    new string[] { "EssentialsX", "Базовые команды и функции для сервера: /spawn, /home, /warp.", "Essential commands and features: /spawn, /home, /warp.", "1800000", "4600" },
                    new string[] { "LuckPerms", "Продвинутое управление правами игроков.", "Advanced permission management.", "1500000", "7100" },
                    new string[] { "PlaceholderAPI", "Плейсхолдеры для других плагинов.", "Placeholders for other plugins.", "1200000", "2900" },
                    new string[] { "WorldEdit", "Мощный инструмент для редактирования мира.", "A powerful in-game world editor.", "1100000", "8800" },
                    new string[] { "ViaVersion", "Пускает на сервер игроков с новыми версиями Minecraft.", "Lets newer Minecraft clients join.", "900000", "3100" } }
                : new string[][] {
                    new string[] { "Sodium", "Современная оптимизация отрисовки и производительности.", "Modern rendering and performance optimization.", "52000000", "21000" },
                    new string[] { "Lithium", "Оптимизация серверной логики без изменения игры.", "Server logic optimization without gameplay changes.", "31000000", "9800" },
                    new string[] { "Create", "Механизмы, конвейеры и автоматизация.", "Contraptions, belts and automation.", "12000000", "15000" },
                    new string[] { "Farmer's Delight", "Кулинария и фермерство в стиле ванилы.", "Vanilla-style cooking and farming.", "9800000", "7400" },
                    new string[] { "Waystones", "Камни телепортации между точками мира.", "Teleport stones across the world.", "7400000", "5200" } };
            List<CardItem> items = new List<CardItem>();
            foreach (string[] d in data)
            {
                ProjectHit h = new ProjectHit();
                h.Title = d[0];
                h.Slug = d[0].ToLowerInvariant();
                h.Description = L.T(d[1], d[2]);
                h.Downloads = long.Parse(d[3]);
                h.Follows = long.Parse(d[4]);
                h.Author = d[0] + " Team";
                h.Updated = "2026-10-01";
                h.Categories.Add(Plugins ? "utility" : "optimization");
                items.Add(HitItem(h));
            }
            list.SetItems(items, false);
            pager.Set(1, 12);
            status.Text = L.T("Найдено: ", "Found: ") + "240";
            list.Select(0);
        }
    }

    // Project icons and images: memory + disk (%AppData%\McServerPanel\icons), loaded in the background.
    static class ImageCache
    {
        static readonly Dictionary<string, Image> mem = new Dictionary<string, Image>();
        static readonly Dictionary<string, List<Action<Image>>> waiting = new Dictionary<string, List<Action<Image>>>();
        static readonly HashSet<string> failed = new HashSet<string>();

        static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"McServerPanel\icons"); }
        }

        // Returns the image right away if it is already there; otherwise null, and calls loaded on the UI thread once it has loaded.
        public static Image Get(string url, MainForm owner, Action<Image> loaded)
        {
            if (string.IsNullOrEmpty(url)) return null;
            Image img;
            if (mem.TryGetValue(url, out img)) return img;
            if (failed.Contains(url)) return null;
            List<Action<Image>> list;
            if (waiting.TryGetValue(url, out list)) { list.Add(loaded); return null; }
            waiting[url] = new List<Action<Image>> { loaded };
            ThreadPool.QueueUserWorkItem(delegate
            {
                Image result = null;
                try { result = Load(url); } catch { }
                owner.Ui(delegate
                {
                    List<Action<Image>> cbs = waiting[url];
                    waiting.Remove(url);
                    if (result == null) { failed.Add(url); return; }
                    mem[url] = result;
                    foreach (Action<Image> cb in cbs) cb(result);
                });
            });
            return null;
        }

        static Image Load(string url)
        {
            string file = Path.Combine(Folder, Hash(url) + ".img");
            byte[] bytes;
            if (File.Exists(file)) bytes = File.ReadAllBytes(file);
            else
            {
                bytes = Installer.GetBytes(url);
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(file, bytes);
            }
            Image src;
            try { src = Image.FromStream(new MemoryStream(bytes)); }
            catch { src = DecodeWic(bytes); }   // GDI+ can't read WebP — try the Windows codecs
            if (src == null) return null;
            int max = 360;
            if (src.Width <= max && src.Height <= max) return src;
            float k = Math.Min(max / (float)src.Width, max / (float)src.Height);
            Bitmap b = new Bitmap(Math.Max(1, (int)(src.Width * k)), Math.Max(1, (int)(src.Height * k)));
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(src, 0, 0, b.Width, b.Height);
            }
            src.Dispose();
            return b;
        }

        // Decodes an image through WIC (Windows codecs). Many Modrinth icons are WebP: they are read by the system
        // "WebP Image Extensions" codec, installed by default on Windows 10/11. No codec — null.
        static Image DecodeWic(byte[] bytes)
        {
            try
            {
                System.Windows.Media.Imaging.BitmapDecoder dec = System.Windows.Media.Imaging.BitmapDecoder.Create(
                    new MemoryStream(bytes), System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                    System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                if (dec.Frames.Count == 0) return null;
                System.Windows.Media.Imaging.BitmapSource frame = new System.Windows.Media.Imaging.FormatConvertedBitmap(
                    dec.Frames[0], System.Windows.Media.PixelFormats.Bgra32, null, 0);
                int w = frame.PixelWidth, h = frame.PixelHeight;
                if (w <= 0 || h <= 0 || w > 4096 || h > 4096) return null;
                byte[] px = new byte[w * h * 4];
                frame.CopyPixels(px, w * 4, 0);
                Bitmap b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);   // same memory layout as Bgra32
                System.Drawing.Imaging.BitmapData data = b.LockBits(new Rectangle(0, 0, w, h),
                    System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                try
                {
                    for (int y = 0; y < h; y++)
                        System.Runtime.InteropServices.Marshal.Copy(px, y * w * 4, new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), w * 4);
                }
                finally { b.UnlockBits(data); }
                return b;
            }
            catch { return null; }
        }

        static string Hash(string s)
        {
            using (MD5 md5 = MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant();
        }
    }
}
