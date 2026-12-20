// Catalog: which Minecraft versions exist and which loaders support them.
// Data comes from official sources: Mojang, Fabric, Forge, NeoForge, PaperMC, Modrinth.
using System;
using System.Collections.Generic;

namespace McPanel
{
    enum Loader { Vanilla, Fabric, Forge, NeoForge, OptiFine, Paper }

    static class Catalog
    {
        public const string MinVersion = "1.7.10";
        public static readonly Loader[] Loaders = { Loader.Vanilla, Loader.Paper, Loader.Fabric, Loader.Forge, Loader.NeoForge, Loader.OptiFine };
        static readonly HashSet<string> paper = new HashSet<string>();

        public static bool Loaded;
        static readonly List<string> releases = new List<string>();                         // newest first
        static readonly Dictionary<string, string> versionUrl = new Dictionary<string, string>();
        static readonly HashSet<string> fabric = new HashSet<string>();
        static readonly Dictionary<string, string> forge = new Dictionary<string, string>();     // game version -> build
        static readonly Dictionary<string, string> neoforge = new Dictionary<string, string>();  // game version -> "artifact:version"
        static readonly HashSet<string> easyAuth = new HashSet<string>();
        static readonly HashSet<string> loginMod = new HashSet<string>();
        static readonly HashSet<string> loginModLoaders = new HashSet<string>();

        public static string Title(Loader l)
        {
            switch (l)
            {
                case Loader.Fabric: return "Fabric";
                case Loader.Forge: return "Forge";
                case Loader.NeoForge: return "NeoForge";
                case Loader.OptiFine: return "OptiFine";
                case Loader.Paper: return "Paper";
                default: return "Vanilla";
            }
        }

        public static Loader ParseLoader(string s)
        {
            foreach (Loader l in Loaders)
                if (string.Equals(Title(l), s, StringComparison.OrdinalIgnoreCase)) return l;
            return Loader.Vanilla;
        }

        public static string Describe(Loader l)
        {
            switch (l)
            {
                case Loader.Fabric: return L.T("Fabric: лёгкое ядро для модов. Без модов игра остаётся обычной, игрокам ничего ставить не нужно.", "Fabric: a lightweight mod loader. Without mods the game stays vanilla, players don't need to install anything.");
                case Loader.Forge: return L.T("Forge: классическое ядро для модов. Игрокам нужен Forge той же версии и те же моды.", "Forge: the classic mod loader. Players need the same Forge version and the same mods.");
                case Loader.NeoForge: return L.T("NeoForge: преемник Forge для новых версий. Игрокам нужен NeoForge и те же моды.", "NeoForge: Forge's successor for new versions. Players need NeoForge and the same mods.");
                case Loader.Paper: return L.T("Paper: быстрый сервер с плагинами (Bukkit/Spigot/Paper). Игрокам ничего ставить не нужно, плагины — на странице «Плагины».",
                    "Paper: a fast server with plugins (Bukkit/Spigot/Paper). Players don't need anything; plugins are on the Plugins page.");
                case Loader.OptiFine: return L.T("OptiFine работает только в игре, на сервер он не ставится. Будет создан обычный сервер Vanilla, ", "OptiFine only works in the game, it can't be installed on a server. A regular Vanilla server will be created, ") +
                    L.T("а в программе появится кнопка со ссылкой на OptiFine для игроков.", "and the program will show a button with an OptiFine link for players.");
                default: return L.T("Vanilla: оригинальный сервер Mojang без модов.", "Vanilla: the original Mojang server without mods.");
            }
        }

        // Game version as a number: "1.20.1" -> 1.20.1, "26.3" -> 26.3.0
        public static Version V(string id)
        {
            int[] n = { 0, 0, 0 };
            string[] parts = (id ?? "").Split('.');
            for (int i = 0; i < 3 && i < parts.Length; i++) int.TryParse(parts[i], out n[i]);
            return new Version(n[0], n[1], n[2]);
        }

        static object[] Arr(object o) { return (object[])o; }
        static Dictionary<string, object> Dict(object o) { return (Dictionary<string, object>)o; }

        // --preview dialog=create: a small made-up version list instead of the network.
        public static void LoadDemo()
        {
            releases.Clear();
            releases.AddRange(new string[] { "1.21.11", "1.21.1", "1.20.1" });
            foreach (string v in releases) { versionUrl[v] = ""; fabric.Add(v); paper.Add(v); forge[v] = "0"; neoforge[v] = "0"; easyAuth.Add(v); }
            Loaded = true;
        }

        // Network call, runs on a background thread. Throws if Mojang can't be reached.
        public static void Load()
        {
            releases.Clear(); versionUrl.Clear(); fabric.Clear(); forge.Clear(); neoforge.Clear(); paper.Clear();
            easyAuth.Clear(); loginMod.Clear(); loginModLoaders.Clear();

            object manifest = Installer.Json(Installer.GetString("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json"));
            foreach (object o in Arr(Dict(manifest)["versions"]))
            {
                Dictionary<string, object> v = Dict(o);
                if ((string)v["type"] != "release") continue;
                string id = (string)v["id"];
                releases.Add(id);
                versionUrl[id] = (string)v["url"];
                if (id == MinVersion) break;
            }
            if (releases.Count == 0) throw new Exception(L.T("Mojang вернул пустой список версий.", "Mojang returned an empty version list."));

            // The other sources are optional: if one is down, its loader simply doesn't appear in the list.
            try
            {
                foreach (object o in Arr(Installer.Json(Installer.GetString("https://meta.fabricmc.net/v2/versions/game"))))
                    fabric.Add((string)Dict(o)["version"]);
            }
            catch { }

            try
            {
                Dictionary<string, object> promos = Dict(Dict(Installer.Json(Installer.GetString(
                    "https://files.minecraftforge.net/net/minecraftforge/forge/promotions_slim.json")))["promos"]);
                foreach (string id in releases)
                {
                    object build;
                    if (promos.TryGetValue(id + "-recommended", out build) || promos.TryGetValue(id + "-latest", out build))
                        forge[id] = (string)build;
                }
            }
            catch { }

            try { LoadNeoForge(); } catch { }
            try { LoadPaper(); } catch { }

            try
            {
                foreach (object o in Arr(Dict(Installer.Json(Installer.GetString("https://api.modrinth.com/v2/project/easyauth")))["game_versions"]))
                    easyAuth.Add((string)o);
            }
            catch { }
            try
            {
                Dictionary<string, object> p = Dict(Installer.Json(Installer.GetString("https://api.modrinth.com/v2/project/loginmod")));
                foreach (object o in Arr(p["game_versions"])) loginMod.Add((string)o);
                foreach (object o in Arr(p["loaders"])) loginModLoaders.Add((string)o);
            }
            catch { }

            Loaded = true;
        }

        static void LoadNeoForge()
        {
            Dictionary<string, int[]> best = new Dictionary<string, int[]>();
            Dictionary<string, bool> bestStable = new Dictionary<string, bool>();

            // New scheme: 21.11.x -> 1.21.11, 20.4.x -> 1.20.4, 21.0.x -> 1.21, 26.3.0.x -> 26.3, 26.1.2.x -> 26.1.2
            object list = Dict(Installer.Json(Installer.GetString(
                "https://maven.neoforged.net/api/maven/versions/releases/net/neoforged/neoforge")))["versions"];
            foreach (object o in Arr(list))
            {
                string full = (string)o;
                int dash = full.IndexOf('-');
                bool stable = dash < 0;
                string[] p = (stable ? full : full.Substring(0, dash)).Split('.');
                int a;
                if (p.Length < 3 || !int.TryParse(p[0], out a) || a < 20) continue;
                string mc;
                if (a >= 25)
                {
                    if (p.Length < 4) continue;
                    mc = p[0] + "." + p[1] + (p[2] == "0" ? "" : "." + p[2]);
                }
                else mc = "1." + p[0] + (p[1] == "0" ? "" : "." + p[1]);
                if (!versionUrl.ContainsKey(mc)) continue;

                int[] num = new int[p.Length];
                for (int i = 0; i < p.Length; i++) int.TryParse(p[i], out num[i]);
                bool wasStable;
                if (best.ContainsKey(mc))
                {
                    wasStable = bestStable[mc];
                    if (wasStable && !stable) continue;
                    if (wasStable == stable && Compare(num, best[mc]) <= 0) continue;
                }
                best[mc] = num;
                bestStable[mc] = stable;
                neoforge[mc] = "neoforge:" + full;
            }

            // For 1.20.1 NeoForge was published under the old name: net.neoforged:forge 1.20.1-47.1.x
            try
            {
                object legacy = Dict(Installer.Json(Installer.GetString(
                    "https://maven.neoforged.net/api/maven/versions/releases/net/neoforged/forge")))["versions"];
                int[] top = null;
                foreach (object o in Arr(legacy))
                {
                    string full = (string)o;
                    int dash = full.IndexOf('-');
                    if (dash <= 0) continue;
                    string mc = full.Substring(0, dash);
                    if (!versionUrl.ContainsKey(mc) || neoforge.ContainsKey(mc) && !neoforge[mc].StartsWith("forge:")) continue;
                    string[] p = full.Substring(dash + 1).Split('.');
                    int[] num = new int[p.Length];
                    for (int i = 0; i < p.Length; i++) int.TryParse(p[i], out num[i]);
                    if (top != null && Compare(num, top) <= 0) continue;
                    top = num;
                    neoforge[mc] = "forge:" + full;
                }
            }
            catch { }
        }

        // Paper versions: new Fill v3 API, old v2 as a fallback. Only releases that Mojang also lists are taken.
        static void LoadPaper()
        {
            try
            {
                Dictionary<string, object> groups = Dict(Dict(Installer.Json(Installer.GetString("https://fill.papermc.io/v3/projects/paper")))["versions"]);
                foreach (object g in groups.Values)
                    foreach (object v in Arr(g))
                        if (versionUrl.ContainsKey((string)v)) paper.Add((string)v);
            }
            catch
            {
                foreach (object v in Arr(Dict(Installer.Json(Installer.GetString("https://api.papermc.io/v2/projects/paper")))["versions"]))
                    if (versionUrl.ContainsKey((string)v)) paper.Add((string)v);
            }
        }

        static int Compare(int[] a, int[] b)
        {
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
                if (x != y) return x.CompareTo(y);
            }
            return 0;
        }

        public static List<string> VersionsFor(Loader l)
        {
            List<string> result = new List<string>();
            foreach (string id in releases)
            {
                bool ok = l == Loader.Vanilla || l == Loader.OptiFine ||
                          (l == Loader.Fabric && fabric.Contains(id)) ||
                          (l == Loader.Forge && forge.ContainsKey(id)) ||
                          (l == Loader.NeoForge && neoforge.ContainsKey(id)) ||
                          (l == Loader.Paper && paper.Contains(id));
                if (ok) result.Add(id);
            }
            return result;
        }

        public static string VersionUrl(string mc)
        {
            string url;
            return versionUrl.TryGetValue(mc, out url) ? url : null;
        }

        public static string ForgeBuild(string mc)
        {
            string b;
            return forge.TryGetValue(mc, out b) ? b : null;
        }

        public static string NeoForgeBuild(string mc)
        {
            string b;
            return neoforge.TryGetValue(mc, out b) ? b : null;
        }

        // Whether a server-side password mod exists for this loader and version.
        public static bool PasswordAvailable(Loader l, string mc)
        {
            if (mc == null) return false;
            if (l == Loader.Fabric) return easyAuth.Contains(mc);
            if (l == Loader.Forge) return loginMod.Contains(mc) && loginModLoaders.Contains("forge");
            if (l == Loader.NeoForge) return loginMod.Contains(mc) && loginModLoaders.Contains("neoforge");
            return false;
        }

        public static string PasswordHint(Loader l, string mc, bool allowPirates)
        {
            if (!allowPirates) return L.T("Пароль не нужен: сервер пускает только лицензионные аккаунты, их проверяет Mojang.", "No password needed: the server only lets in licensed accounts, Mojang verifies them.");
            if (l == Loader.Paper)
                return L.T("На Paper пароли ставятся плагином авторизации со страницы «Плагины» после создания сервера.",
                    "On Paper, passwords come from an auth plugin on the Plugins page after the server is created.");
            if (l == Loader.Vanilla || l == Loader.OptiFine)
                return L.T("Пароль здесь невозможен: Vanilla не загружает моды. Нужны пароли без модов у игроков — выберите Fabric.", "A password isn't possible here: Vanilla doesn't load mods. For passwords without mods on the players' side, choose Fabric.");
            if (!PasswordAvailable(l, mc))
                return L.T("Для ", "No server-side password mod for ") + Title(l) + " " + mc + L.T(" нет серверного мода с паролями: ники игроков не будут защищены.", ": player names won't be protected.");
            return L.T("Игроки вводят /register пароль пароль при первом входе и /login пароль при следующих.", "Players type /register password password on first join and /login password after that.");
        }
    }
}
