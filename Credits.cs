// Credits page: SM Host authors, version, the projects and services the program is built on (with links to their sites),
// and the required notice that the program is not affiliated with Mojang or Microsoft.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;

namespace McPanel
{
    partial class MainForm
    {
        static readonly string[] Authors = { "SkorpiS", "MAKASIN", "Kernaz", "Kot_Tvoego_Druga" };

        CardListView creditsList;
        Rectangle creditsThanksRect, creditsAboutRect;

        void BuildCredits()
        {
            creditsList = new CardListView();
            List<CardItem> items = new List<CardItem>();
            Credit(items, Glyph.Cube, "Minecraft",
                L.T("Mojang Studios: сама игра и её сервер (Vanilla), список версий, защита от Log4Shell.", "Mojang Studios: the game and its server (Vanilla), the version list, Log4Shell protection."),
                "https://www.minecraft.net");
            Credit(items, Glyph.Puzzle, "PaperMC",
                L.T("Быстрое ядро Paper для серверов с плагинами.", "The fast Paper server software for plugin servers."), "https://papermc.io");
            Credit(items, Glyph.Gear, "Fabric",
                L.T("Лёгкое ядро для модов.", "A lightweight mod loader."), "https://fabricmc.net");
            Credit(items, Glyph.Gear, "Minecraft Forge",
                L.T("Классическое ядро для модов и больших сборок.", "The classic mod loader for mods and big modpacks."), "https://files.minecraftforge.net");
            Credit(items, Glyph.Gear, "NeoForge",
                L.T("Современное ядро для модов, наследник Forge.", "A modern mod loader, the successor of Forge."), "https://neoforged.net");
            Credit(items, Glyph.Download, "Modrinth",
                L.T("Каталог модов и плагинов: поиск, иконки и загрузка прямо из программы.", "The mod and plugin catalog: search, icons and downloads right in the program."), "https://modrinth.com");
            Credit(items, Glyph.Backup, "CurseForge",
                L.T("Сборки модов, которые можно импортировать на сервер.", "Modpacks you can import onto a server."), "https://www.curseforge.com/minecraft");
            Credit(items, Glyph.Chip, "Eclipse Adoptium",
                L.T("Java (Temurin), которую программа сама скачивает для серверов.", "Java (Temurin) that the program downloads for servers by itself."), "https://adoptium.net");
            Credit(items, Glyph.Wifi, "Playit.gg",
                L.T("Туннель, через который друзья заходят на сервер из интернета.", "The tunnel your friends use to join the server over the internet."), "https://playit.gg");
            Credit(items, Glyph.Wifi, "Radmin VPN",
                L.T("Виртуальная локальная сеть для игры с друзьями.", "A virtual LAN for playing with friends."), "https://www.radmin-vpn.com");
            Credit(items, Glyph.Players, "EasyAuth · LoginMod",
                L.T("Моды с паролем для входа на сервер.", "Mods that add a login password to the server."), "https://modrinth.com/mod/easyauth");
            creditsList.SetItems(items, false);
            creditsList.ButtonClicked += delegate(CardItem it, int b) { OpenPath((string)it.Tag); };
        }

        static void Credit(List<CardItem> items, Glyph glyph, string title, string desc, string url)
        {
            CardItem it = new CardItem();
            it.IconGlyph = glyph;
            it.Title = title;
            it.Desc = desc;
            it.Meta.Add(new KeyValuePair<Glyph, string>(Glyph.External, url.Replace("https://", "")));
            it.Buttons = new string[] { L.T("Сайт", "Website") };
            it.ButtonGlyphs = new Glyph[] { Glyph.External };
            it.Tag = url;
            items.Add(it);
        }

        void LayoutCredits(int x0, int top, int bottom, int leftW, int rightW, int rx)
        {
            creditsThanksRect = new Rectangle(x0, top, leftW, bottom - top);
            creditsList.Bounds = new Rectangle(x0 + S(10), top + S(48), leftW - S(20), bottom - top - S(58));
            creditsAboutRect = new Rectangle(rx, top, rightW, bottom - top);
        }

        static readonly Dictionary<string, Bitmap> faces = new Dictionary<string, Bitmap>();

        // Author's face from their skin (8×8, including the hat layer), embedded at build time from heads\<nick>.png; null if there is no file.
        static Bitmap AuthorFace(string name)
        {
            Bitmap b;
            if (faces.TryGetValue(name, out b)) return b;
            try
            {
                using (System.IO.Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("head-" + name + ".png"))
                    if (s != null) b = new Bitmap(s);
            }
            catch { b = null; }
            faces[name] = b;
            return b;
        }

        static string VersionText
        {
            get
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }

        void DrawCredits(Graphics g)
        {
            Theme.Panel(g, creditsThanksRect, 120);
            Header(g, creditsThanksRect, Glyph.Heart, L.T("Спасибо проектам, на которых держится SM Host", "Thanks to the projects SM Host is built on"));

            Rectangle a = creditsAboutRect;
            Theme.Panel(g, a, 140);
            int x = a.X + S(22), w = a.Width - S(44);
            float y = a.Y + S(22);

            RectangleF logoRect = new RectangleF(x, y, S(88), S(88));
            Bitmap logo = Logo.For(Theme.Kind);
            if (logo != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(logo, logoRect);
            }
            else Theme.DrawGlyph(g, Glyph.Cube, logoRect, Theme.AccentBright);
            float tx = logoRect.Right + S(18);
            Theme.DrawText(g, "SM Host", Theme.Title, Theme.Text, new RectangleF(tx, y + S(10), a.Right - S(22) - tx, S(42)), StringAlignment.Near, true);
            Theme.DrawText(g, L.T("Версия ", "Version ") + VersionText, Theme.Ui, Theme.TextDim, new RectangleF(tx, y + S(54), a.Right - S(22) - tx, S(26)), StringAlignment.Near, true);
            y += S(88) + S(18);

            Ui2.Wrap(g, L.T("Панель для своих серверов Minecraft: создаёт, запускает и присматривает за ними. Один exe, без установки.",
                "A panel for your own Minecraft servers: creates, runs and looks after them. One exe, nothing to install."),
                Theme.Ui, Theme.TextDim, new RectangleF(x, y, w, S(66)));
            y += S(78);

            Theme.DrawGlyph(g, Glyph.Players, new RectangleF(x, y + S(4), S(22), S(22)), Theme.AccentBright);
            Theme.DrawText(g, L.T("Авторы", "Authors"), Theme.UiBold, Theme.Text, new RectangleF(x + S(32), y, w - S(32), S(30)), StringAlignment.Near, true);
            y += S(40);

            // the trademark notice sits at the bottom; the authors take the space above it
            string legal = L.T("SM Host — неофициальная программа. Это не официальный продукт Minecraft: он не одобрен Mojang или Microsoft и не связан с ними. Minecraft — товарный знак Mojang AB.",
                "SM Host is an unofficial program. NOT AN OFFICIAL MINECRAFT PRODUCT. NOT APPROVED BY OR ASSOCIATED WITH MOJANG OR MICROSOFT. Minecraft is a trademark of Mojang AB.");
            float legalH = S(84);
            float legalY = a.Bottom - S(18) - legalH;

            float rowH = S(54);
            foreach (string name in Authors)
            {
                if (y + rowH > legalY - S(8)) break;
                RectangleF row = new RectangleF(x, y, w, rowH - S(8));
                using (GraphicsPath p = Theme.Round(row, 9 * Theme.Scale))
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(150, Theme.Field))) g.FillPath(b, p);
                    Theme.GlowBorder(g, p, Color.FromArgb(110, Theme.FieldBorder), false);
                }
                float hs = row.Height - S(14);
                RectangleF hr = new RectangleF(row.X + S(10), row.Y + S(7), hs, hs);
                Bitmap face = AuthorFace(name);
                if (face != null) Ui2.Picture(g, face, hr, 4 * Theme.Scale, true);
                else Heads.Draw(g, hr, name);
                Theme.DrawText(g, name, Theme.CardTitle, Theme.Text, new RectangleF(row.X + S(22) + hs, row.Y, row.Width - hs - S(32), row.Height), StringAlignment.Near, true);
                y += rowH;
            }

            using (Pen line = new Pen(Color.FromArgb(90, Theme.FieldBorder), Math.Max(1f, Theme.Scale)))
                g.DrawLine(line, x, legalY - S(6), x + w, legalY - S(6));
            Ui2.Wrap(g, legal, Theme.Small, Theme.Muted, new RectangleF(x, legalY + S(4), w, legalH));
        }
    }
}
