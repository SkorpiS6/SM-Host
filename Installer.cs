// Server installation: Java of the right version, the core (Vanilla, Paper, Fabric, Forge, NeoForge), the password mod, settings.
// Everything runs on a background thread; progress is reported through Note and Progress.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace McPanel
{
    class InstallJob
    {
        public string Dir, Name, McVersion;
        public Loader Loader;
        public bool AllowPirates, Password;
    }

    static class Installer
    {
        const string UserAgent = "minecraft-server-panel/1.0";

        // Official Mojang files that close the Log4Shell hole on old versions. The object name is its SHA-1.
        const string Log4jNew = "log4j2_112-116.xml", Log4jNewHash = "02937d122c86ce73319ef9975b58896fc1b491d1";
        const string Log4jOld = "log4j2_17-111.xml", Log4jOldHash = "4bb89a97a66f350bc9f73b3ca8509632682aea2e";

        public static Action<string> Note = delegate { };       // a line for the program console
        public static Action<string> Progress = delegate { };   // short status (percent)

        // ---------- installation ----------

        public static ServerInfo Install(InstallJob job)
        {
            string dir = job.Dir, mc = job.McVersion;
            Directory.CreateDirectory(dir);
            string url = Catalog.VersionUrl(mc);
            if (url == null) throw new Exception(L.T("версия ", "version ") + mc + L.T(" не найдена в списке Mojang.", " is not in the Mojang version list."));
            Dictionary<string, object> meta = Dict(Json(GetString(url)));

            ServerInfo s = new ServerInfo();
            s.Dir = dir;
            s.Name = job.Name;
            s.Loader = job.Loader;
            s.McVersion = mc;
            s.JavaMajor = JavaMajorFor(meta);

            Note(L.T("Шаг 1 из 4. Java ", "Step 1 of 4. Java ") + s.JavaMajor + "...");
            string java = EnsureJava(dir, s.JavaMajor);

            Note(L.T("Шаг 2 из 4. Ядро ", "Step 2 of 4. Loader ") + Catalog.Title(job.Loader) + L.T(" для Minecraft ", " for Minecraft ") + mc + "...");
            switch (job.Loader)
            {
                case Loader.Fabric:
                    string loader = PickStable((object[])Json(GetString("https://meta.fabricmc.net/v2/versions/loader/" + mc)), "loader");
                    string installer = PickStable((object[])Json(GetString("https://meta.fabricmc.net/v2/versions/installer")), null);
                    if (loader == null || installer == null) throw new Exception(L.T("Fabric не поддерживает Minecraft ", "Fabric doesn't support Minecraft ") + mc + ".");
                    Download("https://meta.fabricmc.net/v2/versions/loader/" + mc + "/" + loader + "/" + installer + "/server/jar",
                        Path.Combine(dir, ServerInfo.LegacyJar), "Fabric");
                    s.Launch = "-jar " + ServerInfo.LegacyJar;
                    break;

                case Loader.Forge:
                    string build = Catalog.ForgeBuild(mc);
                    if (build == null) throw new Exception(string.Format(L.T("для Minecraft {0} нет Forge.", "there is no Forge for Minecraft {0}."), mc));
                    // Old builds (1.7.10, 1.8.9) repeat the game version at the end of the name.
                    string[] names = { mc + "-" + build, mc + "-" + build + "-" + mc };
                    string forgeInstaller = Path.Combine(dir, "forge-installer.jar");
                    Exception last = null;
                    foreach (string n in names)
                    {
                        try
                        {
                            Download("https://maven.minecraftforge.net/net/minecraftforge/forge/" + n + "/forge-" + n + "-installer.jar", forgeInstaller, "Forge");
                            last = null;
                            break;
                        }
                        catch (Exception ex) { last = ex; }
                    }
                    if (last != null) throw last;
                    if (Catalog.V(mc) < new Version(1, 13, 0))
                        DownloadServerJar(meta, Path.Combine(dir, "minecraft_server." + mc + ".jar"));   // the old installer downloads it from a dead URL
                    RunInstaller(java, dir, forgeInstaller);
                    s.Launch = DetectLaunch(dir);
                    break;

                case Loader.NeoForge:
                    string coords = Catalog.NeoForgeBuild(mc);
                    if (coords == null) throw new Exception(string.Format(L.T("для Minecraft {0} нет NeoForge.", "there is no NeoForge for Minecraft {0}."), mc));
                    string artifact = coords.Substring(0, coords.IndexOf(':')), version = coords.Substring(coords.IndexOf(':') + 1);
                    string neoInstaller = Path.Combine(dir, "neoforge-installer.jar");
                    Download("https://maven.neoforged.net/releases/net/neoforged/" + artifact + "/" + version + "/" + artifact + "-" + version + "-installer.jar",
                        neoInstaller, "NeoForge");
                    RunInstaller(java, dir, neoInstaller);
                    s.Launch = DetectLaunch(dir);
                    break;

                case Loader.Paper:
                    DownloadPaper(mc, Path.Combine(dir, "paper.jar"));
                    s.Launch = "-jar paper.jar";
                    break;

                default:   // Vanilla and OptiFine (the same Mojang server)
                    DownloadServerJar(meta, Path.Combine(dir, "server.jar"));
                    s.Launch = "-jar server.jar";
                    break;
            }

            Note(L.T("Шаг 3 из 4. Моды...", "Step 3 of 4. Mods..."));
            bool moddable = job.Loader == Loader.Fabric || job.Loader == Loader.Forge || job.Loader == Loader.NeoForge;
            if (moddable) Directory.CreateDirectory(Path.Combine(dir, "mods"));
            if (job.Loader == Loader.Paper)
            {
                Directory.CreateDirectory(Path.Combine(dir, "plugins"));
                if (job.AllowPirates)
                    Note(L.T("Пароли на Paper ставятся плагином авторизации со страницы «Плагины».", "On Paper, passwords come from an auth plugin on the Plugins page."));
            }
            if (job.Password && job.AllowPirates && moddable)
            {
                string file = InstallPasswordMod(s);
                if (file != null)
                {
                    s.Password = true;
                    s.PasswordMod = file;
                }
                else Note(L.T("ВНИМАНИЕ: для ", "WARNING: no password mod for ") + Catalog.Title(job.Loader) + " " + mc + L.T(" нет мода с паролями. Ники игроков не защищены.", ". Player names are not protected."));
            }
            else if (job.AllowPirates && job.Loader != Loader.Paper)
                Note(L.T("Пароли выключены: при разрешённых пиратских аккаунтах любой может зайти под чужим ником.", "Passwords are off: with cracked accounts allowed, anyone can join under someone else's name."));

            Note(L.T("Шаг 4 из 4. Настройки...", "Step 4 of 4. Settings..."));
            Version v = Catalog.V(mc);
            bool vanilla = job.Loader == Loader.Vanilla || job.Loader == Loader.OptiFine;
            if (v < new Version(1, 12, 0)) DownloadLog4j(dir, Log4jOld, Log4jOldHash);
            else if (v < new Version(1, 17, 0) && vanilla) DownloadLog4j(dir, Log4jNew, Log4jNewHash);

            File.WriteAllText(Path.Combine(dir, "eula.txt"), "eula=true\r\n", Encoding.ASCII);
            string props = Path.Combine(dir, "server.properties");
            if (!File.Exists(props))
                File.WriteAllText(props,
                    "server-port=25565\r\n" +
                    "max-players=15\r\n" +
                    "online-mode=" + (job.AllowPirates ? "false" : "true") + "\r\n" +
                    "enforce-secure-profile=" + (job.AllowPirates ? "false" : "true") + "\r\n" +
                    "view-distance=10\r\n" +
                    "simulation-distance=8\r\n" +
                    "difficulty=" + s.PropValue("difficulty", "normal") + "\r\n" +
                    "gamemode=" + s.PropValue("gamemode", "survival") + "\r\n" +
                    "white-list=false\r\n" +
                    "motd=" + Ascii(job.Name) + "\r\n", Encoding.ASCII);
            s.Save();
            return s;
        }

        static string Ascii(string text)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in text) sb.Append(c < 128 ? c : '?');
            return sb.ToString();
        }

        static int JavaMajorFor(Dictionary<string, object> meta)
        {
            int major = 8;
            object jv;
            if (meta.TryGetValue("javaVersion", out jv) && jv != null)
            {
                object m;
                if (Dict(jv).TryGetValue("majorVersion", out m)) major = Convert.ToInt32(m);
            }
            return major == 16 ? 17 : major;   // Java 16 builds are no longer published, 1.17 runs on 17
        }

        static void DownloadServerJar(Dictionary<string, object> meta, string target)
        {
            if (File.Exists(target)) return;
            object server;
            Dictionary<string, object> downloads = Dict(meta["downloads"]);
            if (!downloads.TryGetValue("server", out server)) throw new Exception(L.T("для этой версии Mojang не публикует сервер.", "Mojang doesn't publish a server for this version."));
            Dictionary<string, object> d = Dict(server);
            Download((string)d["url"], target, L.T("сервер Minecraft", "the Minecraft server"));
            if (!string.Equals(FileHash(target, SHA1.Create()), (string)d["sha1"], StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(target);
                throw new Exception(L.T("скачанный сервер повреждён (не совпала контрольная сумма).", "the downloaded server is corrupted (checksum mismatch)."));
            }
        }

        // Latest stable Paper build: Fill v3 API, old v2 as a fallback. The file is checked against SHA-256.
        static void DownloadPaper(string mc, string target)
        {
            string url = null, sha256 = null;
            try
            {
                object[] builds = (object[])Json(GetString("https://fill.papermc.io/v3/projects/paper/versions/" + mc + "/builds"));
                Dictionary<string, object> pick = null;
                foreach (object b in builds)
                {
                    Dictionary<string, object> d = Dict(b);
                    if (pick == null) pick = d;
                    if (Str(d, "channel") == "STABLE") { pick = d; break; }
                }
                if (pick != null)
                {
                    Dictionary<string, object> file = Dict(Dict(pick["downloads"])["server:default"]);
                    url = (string)file["url"];
                    sha256 = (string)Dict(file["checksums"])["sha256"];
                }
            }
            catch { }
            if (url == null)
            {
                object[] builds = (object[])Dict(Json(GetString("https://api.papermc.io/v2/projects/paper/versions/" + mc + "/builds")))["builds"];
                if (builds.Length == 0) throw new Exception(string.Format(L.T("для Minecraft {0} нет сборок Paper.", "there are no Paper builds for Minecraft {0}."), mc));
                Dictionary<string, object> pick = Dict(builds[builds.Length - 1]);
                for (int i = builds.Length - 1; i >= 0; i--)
                    if (Str(Dict(builds[i]), "channel") == "default") { pick = Dict(builds[i]); break; }
                Dictionary<string, object> app = Dict(Dict(pick["downloads"])["application"]);
                url = "https://api.papermc.io/v2/projects/paper/versions/" + mc + "/builds/" + Convert.ToString(pick["build"]) + "/downloads/" + (string)app["name"];
                sha256 = (string)app["sha256"];
            }
            Download(url, target, "Paper");
            if (!string.Equals(FileHash(target, SHA256.Create()), sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(target);
                throw new Exception(L.T("скачанный Paper повреждён (не совпала контрольная сумма).", "the downloaded Paper is corrupted (checksum mismatch)."));
            }
        }

        static void DownloadLog4j(string dir, string name, string sha1)
        {
            string target = Path.Combine(dir, name);
            if (File.Exists(target)) return;
            Download("https://launcher.mojang.com/v1/objects/" + sha1 + "/" + name, target, L.T("защита журнала", "log protection"));
            if (!string.Equals(FileHash(target, SHA1.Create()), sha1, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(target);
                throw new Exception(L.T("файл защиты от Log4Shell повреждён.", "the Log4Shell protection file is corrupted."));
            }
        }

        // Extra JVM flags that close Log4Shell on old versions.
        public static string JvmExtra(ServerInfo s)
        {
            if (File.Exists(Path.Combine(s.Dir, Log4jNew))) return "-Dlog4j.configurationFile=" + Log4jNew;
            if (File.Exists(Path.Combine(s.Dir, Log4jOld))) return "-Dlog4j.configurationFile=" + Log4jOld;
            Version v = Catalog.V(s.McVersion);
            if (v >= new Version(1, 17, 0) && v < new Version(1, 18, 1)) return "-Dlog4j2.formatMsgNoLookups=true";
            return "";
        }

        // ---------- Forge and NeoForge ----------

        static void RunInstaller(string java, string dir, string installerJar)
        {
            Note(L.T("Запускаю установщик ядра. Он скачивает библиотеки, это может занять несколько минут...", "Running the loader installer. It downloads libraries, this can take a few minutes..."));
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = java;
            psi.Arguments = "-jar \"" + Path.GetFileName(installerJar) + "\" --installServer";
            psi.WorkingDirectory = dir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            int lines = 0;
            string lastLine = "";
            using (Process p = new Process())
            {
                p.StartInfo = psi;
                DataReceivedEventHandler onLine = delegate(object s, DataReceivedEventArgs e)
                {
                    if (string.IsNullOrWhiteSpace(e.Data)) return;
                    lastLine = e.Data.Trim();
                    lines++;
                    Progress(L.T("ядро, шаг ", "loader, step ") + lines);
                    // Only the essentials go to the console, otherwise it gets thousands of lines about libraries.
                    if (lastLine.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        lastLine.IndexOf("fail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        lastLine.IndexOf("success", StringComparison.OrdinalIgnoreCase) >= 0)
                        Note("  " + lastLine);
                };
                p.OutputDataReceived += onLine;
                p.ErrorDataReceived += onLine;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(25 * 60 * 1000))
                {
                    try { p.Kill(); } catch { }
                    throw new Exception(L.T("установщик ядра не завершился за 25 минут.", "the loader installer didn't finish in 25 minutes."));
                }
                p.WaitForExit();
                if (p.ExitCode != 0)
                    throw new Exception(L.T("установщик ядра завершился с ошибкой (код ", "the loader installer failed (code ") + p.ExitCode + L.T("). Последнее сообщение: ", "). Last message: ") + lastLine);
            }
            try { File.Delete(installerJar); } catch { }
            try { foreach (string f in Directory.GetFiles(dir, "*installer*.log")) File.Delete(f); } catch { }
        }

        // Works out how to launch the installed core.
        static string DetectLaunch(string dir)
        {
            // New Forge and NeoForge create run.bat with a ready command.
            string bat = Path.Combine(dir, "run.bat");
            if (File.Exists(bat))
                foreach (string raw in File.ReadAllLines(bat))
                {
                    string line = raw.Trim();
                    if (!line.StartsWith("java ", StringComparison.OrdinalIgnoreCase)) continue;
                    string args = line.Substring(5).Replace("@user_jvm_args.txt", "").Replace("%*", "").Trim();
                    if (args.Contains("@") || args.Contains("-jar")) return args;
                }

            string libs = Path.Combine(dir, "libraries");
            if (Directory.Exists(libs))
            {
                string[] found = Directory.GetFiles(libs, "win_args.txt", SearchOption.AllDirectories);
                if (found.Length > 0) return "@" + found[0].Substring(dir.Length + 1).Replace('\\', '/');
            }

            // Old Forge (before 1.17): the runnable jar sits in the folder root.
            string best = null;
            int bestRank = -1;
            foreach (string f in Directory.GetFiles(dir, "*.jar"))
            {
                string name = Path.GetFileName(f).ToLowerInvariant();
                if (name.Contains("installer") || !(name.StartsWith("forge") || name.StartsWith("neoforge"))) continue;
                int rank = name.Contains("shim") ? 3 : (name.Contains("universal") ? 2 : 1);
                if (rank > bestRank) { bestRank = rank; best = Path.GetFileName(f); }
            }
            if (best != null) return "-jar \"" + best + "\"";
            throw new Exception(L.T("установщик отработал, но запускаемый файл ядра не найден.", "the installer finished, but the loader's launch file was not found."));
        }

        // ---------- password mod ----------

        // Installs the password mod for the server's loader. Returns the mod file name, or null if there is no mod for this version.
        public static string InstallPasswordMod(ServerInfo s)
        {
            string slug, loader;
            if (s.Loader == Loader.Fabric) { slug = "easyauth"; loader = "fabric"; }
            else if (s.Loader == Loader.Forge) { slug = "loginmod"; loader = "forge"; }
            else if (s.Loader == Loader.NeoForge) { slug = "loginmod"; loader = "neoforge"; }
            else return null;
            string mods = Path.Combine(s.Dir, "mods");
            Directory.CreateDirectory(mods);
            return InstallMod(mods, slug, loader, s.McVersion, 0);
        }

        // Downloads a mod from Modrinth with its required dependencies. null - no build for this version and loader.
        static string InstallMod(string modsDir, string project, string loader, string mc, int depth)
        {
            string url = "https://api.modrinth.com/v2/project/" + project + "/version?game_versions=" +
                Uri.EscapeDataString("[\"" + mc + "\"]") + "&loaders=" + Uri.EscapeDataString("[\"" + loader + "\"]");
            object[] versions = (object[])Json(GetString(url));
            if (versions.Length == 0) return null;
            Dictionary<string, object> version = Dict(versions[0]);
            foreach (object v in versions)
                if ((string)Dict(v)["version_type"] == "release") { version = Dict(v); break; }
            object[] files = (object[])version["files"];
            if (files.Length == 0) return null;
            Dictionary<string, object> file = Dict(files[0]);
            foreach (object f in files)
            {
                object primary;
                if (Dict(f).TryGetValue("primary", out primary) && primary is bool && (bool)primary) { file = Dict(f); break; }
            }
            string name = Path.GetFileName((string)file["filename"]);
            string target = Path.Combine(modsDir, name);
            if (!File.Exists(target))
            {
                Download((string)file["url"], target, name);
                string sha1 = (string)Dict(file["hashes"])["sha1"];
                if (!string.Equals(FileHash(target, SHA1.Create()), sha1, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(target);
                    throw new Exception(L.T("скачанный мод ", "the downloaded mod ") + name + L.T(" повреждён (не совпала контрольная сумма).", " is corrupted (checksum mismatch)."));
                }
            }
            object deps;
            if (depth < 2 && version.TryGetValue("dependencies", out deps) && deps != null)
                foreach (object d in (object[])deps)
                {
                    Dictionary<string, object> dep = Dict(d);
                    object id, type;
                    if (!dep.TryGetValue("dependency_type", out type) || (string)type != "required") continue;
                    if (!dep.TryGetValue("project_id", out id) || id == null) continue;
                    if (InstallMod(modsDir, (string)id, loader, mc, depth + 1) == null)
                        Note(L.T("Не найдена зависимость мода ", "Could not find a dependency of mod ") + name + L.T(" для ", " for ") + mc + L.T(": мод может не запуститься.", ": the mod may fail to load."));
                }
            return name;
        }

        static string PickStable(object[] items, string innerKey)
        {
            string first = null;
            foreach (object o in items)
            {
                Dictionary<string, object> d = innerKey == null ? Dict(o) : Dict(Dict(o)[innerKey]);
                string version = (string)d["version"];
                if (first == null) first = version;
                object stable;
                if (d.TryGetValue("stable", out stable) && stable is bool && (bool)stable) return version;
            }
            return first;
        }

        // ---------- Java ----------

        // Looks for Java of the right version: in the server folder (old layout), in the shared runtimes folder next to the server, in the system.
        public static string FindJava(string serverDir, int major)
        {
            string own = FindJavaExe(Path.Combine(serverDir, "runtime"));
            if (own != null) return own;
            string shared = FindJavaExe(SharedRuntime(serverDir, major));
            if (shared != null) return shared;
            try
            {
                string root = @"C:\Program Files\Eclipse Adoptium";
                if (Directory.Exists(root))
                {
                    string[] dirs = Directory.GetDirectories(root, "jdk-" + major + ".*");
                    Array.Sort(dirs);
                    for (int i = dirs.Length - 1; i >= 0; i--)
                    {
                        string exe = Path.Combine(dirs[i], @"bin\java.exe");
                        if (File.Exists(exe)) return exe;
                    }
                }
            }
            catch { }
            return null;
        }

        static string SharedRuntime(string serverDir, int major)
        {
            string parent = Path.GetDirectoryName(serverDir.TrimEnd('\\')) ?? serverDir;
            return Path.Combine(parent, "runtimes", "jre-" + major);
        }

        static string FindJavaExe(string root)
        {
            try
            {
                if (!Directory.Exists(root)) return null;
                foreach (string exe in Directory.GetFiles(root, "java.exe", SearchOption.AllDirectories))
                    if (string.Equals(Path.GetFileName(Path.GetDirectoryName(exe)), "bin", StringComparison.OrdinalIgnoreCase)) return exe;
            }
            catch { }
            return null;
        }

        // Returns the path to java.exe; downloads a portable Java into the shared runtimes folder if needed.
        public static string EnsureJava(string serverDir, int major)
        {
            string java = FindJava(serverDir, major);
            if (java != null) return java;

            Note(L.T("Скачиваю Java ", "Downloading Java ") + major + L.T(" (около 50 МБ)...", " (about 50 MB)..."));
            object[] assets = (object[])Json(GetString(
                "https://api.adoptium.net/v3/assets/latest/" + major +
                "/hotspot?architecture=x64&image_type=jre&os=windows&vendor=eclipse"));
            if (assets.Length == 0) throw new Exception(L.T("сервис Adoptium не вернул сборку Java ", "Adoptium returned no build of Java ") + major + ".");
            Dictionary<string, object> pkg = Dict(Dict(Dict(assets[0])["binary"])["package"]);
            string runtime = SharedRuntime(serverDir, major);
            if (Directory.Exists(runtime)) Directory.Delete(runtime, true);
            Directory.CreateDirectory(runtime);
            string zip = Path.Combine(runtime, Path.GetFileName((string)pkg["name"]));
            Download((string)pkg["link"], zip, "Java " + major);
            if (!string.Equals(FileHash(zip, SHA256.Create()), (string)pkg["checksum"], StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(zip);
                throw new Exception(L.T("скачанный архив Java повреждён (не совпала контрольная сумма).", "the downloaded Java archive is corrupted (checksum mismatch)."));
            }
            Progress(L.T("распаковка Java", "unpacking Java"));
            ZipFile.ExtractToDirectory(zip, runtime);
            File.Delete(zip);
            java = FindJavaExe(runtime);
            if (java == null) throw new Exception(L.T("после распаковки не найден java.exe.", "java.exe not found after unpacking."));
            return java;
        }

        // ---------- network and files ----------

        public static object Json(string text)
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            return js.DeserializeObject(text);
        }

        static Dictionary<string, object> Dict(object o)
        {
            return (Dictionary<string, object>)o;
        }

        static HttpWebRequest Request(string url)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = UserAgent;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 60000;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            return req;
        }

        public static string GetString(string url)
        {
            try
            {
                using (WebResponse resp = Request(url).GetResponse())
                using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    return r.ReadToEnd();
            }
            catch (WebException ex)
            {
                throw new Exception(L.T("нет ответа от ", "no response from ") + new Uri(url).Host + " (" + ex.Message + ")");
            }
        }

        static string GetStringCf(string url, string cfApiKey)
        {
            try
            {
                HttpWebRequest req = Request(url);
                req.Headers.Add("x-api-key", cfApiKey);
                using (WebResponse resp = req.GetResponse())
                using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    return r.ReadToEnd();
            }
            catch (WebException ex)
            {
                int code = ex.Response != null ? (int)((HttpWebResponse)ex.Response).StatusCode : 0;
                if (code == 403) throw new Exception(L.T("Неверный CurseForge API ключ", "Invalid CurseForge API key"));
                if (code == 404) throw new Exception(L.T("Ссылка недействительна или устарела", "The link is invalid or expired"));
                throw new Exception(L.T("нет ответа от api.curseforge.com (", "no response from api.curseforge.com (") + ex.Message + ")");
            }
        }

        static void Download(string url, string path, string what)
        {
            string tmp = path + ".part";
            try
            {
                using (WebResponse resp = Request(url).GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (FileStream f = File.Create(tmp))
                {
                    long total = resp.ContentLength, done = 0;
                    byte[] buf = new byte[81920];
                    int n, last = -1;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        f.Write(buf, 0, n);
                        done += n;
                        if (total <= 0) continue;
                        int pct = (int)(done * 100 / total);
                        if (pct != last)
                        {
                            last = pct;
                            Progress(what + " " + pct + "%");
                        }
                    }
                }
            }
            catch (WebException ex)
            {
                try { File.Delete(tmp); } catch { }
                throw new Exception(L.T("не удалось скачать ", "could not download ") + what + L.T(" с ", " from ") + new Uri(url).Host + " (" + ex.Message + ")");
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        static string FileHash(string path, HashAlgorithm algorithm)
        {
            using (algorithm)
            using (FileStream f = File.OpenRead(path))
                return BitConverter.ToString(algorithm.ComputeHash(f)).Replace("-", "");
        }

        // ---------- CurseForge pack import ----------

        // Full path of an archive entry inside root; null if the name leads outside it ("../", a drive letter) or is invalid.
        static string PathInside(string root, string rel)
        {
            try
            {
                string prefix = Path.GetFullPath(root).TrimEnd('\\') + "\\";
                string full = Path.GetFullPath(Path.Combine(prefix, rel.Replace('/', Path.DirectorySeparatorChar)));
                return full.Length > prefix.Length && full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? full : null;
            }
            catch { return null; }
        }

        // Reads manifest.json and modlist.html from the zip, extracts overrides/ into serverDir.
        public static CfPackMeta ParseCfPack(string zipPath, string serverDir)
        {
            CfPackMeta meta = new CfPackMeta();
            using (ZipArchive zip = ZipFile.OpenRead(zipPath))
            {
                ZipArchiveEntry me = zip.GetEntry("manifest.json");
                if (me == null) throw new Exception(L.T("не найден manifest.json в архиве.", "manifest.json not found in the archive."));
                string json;
                using (StreamReader r = new StreamReader(me.Open(), Encoding.UTF8)) json = r.ReadToEnd();
                Dictionary<string, object> manifest = Dict(Json(json));

                Dictionary<string, object> mc = Dict(manifest["minecraft"]);
                meta.McVersion = (string)mc["version"];
                object[] loaderArr;
                try { loaderArr = (object[])mc["modLoaders"]; } catch { loaderArr = new object[0]; }
                string lid = loaderArr.Length > 0 ? ((string)Dict(loaderArr[0])["id"]).ToLowerInvariant() : "forge";
                meta.Loader = lid.StartsWith("fabric") ? "fabric" : lid.StartsWith("neoforge") ? "neoforge" : "forge";

                foreach (object f in (object[])manifest["files"])
                {
                    Dictionary<string, object> fd = Dict(f);
                    object req;
                    if (fd.TryGetValue("required", out req) && req is bool && !(bool)req) continue;
                    meta.Mods.Add(new[] { Convert.ToInt32(fd["projectID"]), Convert.ToInt32(fd["fileID"]) });
                }

                ZipArchiveEntry ml = zip.GetEntry("modlist.html");
                if (ml != null)
                {
                    string html;
                    using (StreamReader r = new StreamReader(ml.Open(), Encoding.UTF8)) html = r.ReadToEnd();
                    foreach (Match m in Regex.Matches(html, @"mc-mods/([A-Za-z0-9][A-Za-z0-9\-]+)[^A-Za-z0-9\-]"))
                    {
                        string s = m.Groups[1].Value;
                        if (!meta.Slugs.Contains(s)) meta.Slugs.Add(s);
                    }
                }

                // Extract overrides/ into the server folder, normalising folder names (Shaders→shaderpacks etc.)
                string prefix = "overrides/";
                object ov;
                if (manifest.TryGetValue("overrides", out ov) && ov != null)
                    prefix = ((string)ov).TrimEnd('/') + "/";
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    if (entry.FullName.Length <= prefix.Length) continue;
                    if (!entry.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                    if (entry.FullName.EndsWith("/")) continue;
                    string rel = entry.FullName.Substring(prefix.Length);
                    int slash = rel.IndexOf('/');
                    if (slash > 0)
                    {
                        string top = rel.Substring(0, slash);
                        string norm = NormalizeCfFolder(top);
                        if (!string.Equals(top, norm, StringComparison.Ordinal)) rel = norm + rel.Substring(slash);
                    }
                    // a .zip inside mods/ is a shader pack, not a mod; remove the old copy from mods/
                    if (rel.StartsWith("mods/", StringComparison.OrdinalIgnoreCase) &&
                        rel.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        string oldPath = PathInside(serverDir, rel);
                        if (oldPath == null) { meta.BadPaths++; continue; }
                        try { if (File.Exists(oldPath)) File.Delete(oldPath); } catch { }
                        rel = "shaderpacks/" + rel.Substring(5);
                    }
                    string dest = PathInside(serverDir, rel);
                    if (dest == null) { meta.BadPaths++; continue; }
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        using (Stream s = entry.Open())
                        using (FileStream fs = new FileStream(dest, FileMode.Create)) s.CopyTo(fs);
                    }
                    catch { }
                }
            }
            // Move every .zip from mods/ to shaderpacks/ (in case they got stuck there from an older import)
            string modsPath = Path.Combine(serverDir, "mods");
            if (Directory.Exists(modsPath))
            {
                foreach (string f in Directory.GetFiles(modsPath, "*.zip"))
                {
                    try
                    {
                        string shaders = Path.Combine(serverDir, "shaderpacks");
                        Directory.CreateDirectory(shaders);
                        string dst = Path.Combine(shaders, Path.GetFileName(f));
                        if (File.Exists(dst)) File.Delete(dst);
                        File.Move(f, dst);
                    }
                    catch { }
                }
            }

            return meta;
        }

        // Downloads every mod of the pack. onMod is called for each mod: (name, success, details); onNote — for messages that are not about a mod.
        // empty cfApiKey → Modrinth mode using the slugs from modlist.html.
        public static void ImportCfMods(CfPackMeta meta, string modsDir, string cfApiKey,
            Action<string, bool, string> onMod, Action<string> onNote)
        {
            Directory.CreateDirectory(modsDir);

            if (cfApiKey.Length > 0)
            {
                // Batch request to the CF API: get the file info (URL, name)
                List<int> allFids = new List<int>();
                foreach (int[] pair in meta.Mods) allFids.Add(pair[1]);
                Dictionary<int, Dictionary<string, object>> fileData = new Dictionary<int, Dictionary<string, object>>();

                for (int start = 0; start < allFids.Count; start += 50)
                {
                    List<int> chunk = allFids.GetRange(start, Math.Min(50, allFids.Count - start));
                    string body = "{\"fileIds\":[" + string.Join(",", chunk) + "]}";
                    try
                    {
                        HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://api.curseforge.com/v1/mods/files");
                        req.Method = "POST";
                        req.ContentType = "application/json";
                        req.Headers.Add("x-api-key", cfApiKey);
                        req.UserAgent = UserAgent;
                        req.Timeout = 20000;
                        req.ReadWriteTimeout = 30000;
                        byte[] bytes = Encoding.UTF8.GetBytes(body);
                        req.ContentLength = bytes.Length;
                        using (Stream s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
                        string json;
                        using (WebResponse resp = req.GetResponse())
                        using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                            json = r.ReadToEnd();
                        foreach (object item in (object[])Dict(Json(json))["data"])
                        {
                            Dictionary<string, object> d = Dict(item);
                            fileData[Convert.ToInt32(d["id"])] = d;
                        }
                    }
                    catch (WebException ex)
                    {
                        int httpCode = ex.Response != null ? (int)((HttpWebResponse)ex.Response).StatusCode : 0;
                        string status = httpCode > 0 ? " (HTTP " + httpCode + ")" : "";
                        string hint = httpCode == 403 ? L.T(" — API ключ неверный или просроченный", " — the API key is invalid or expired") :
                                      httpCode == 401 ? L.T(" — требуется авторизация", " — authorization required") : "";
                        onNote("CF API" + status + hint + ". " + L.T("Переключаюсь на Modrinth...", "Switching to Modrinth..."));
                        // Automatic fallback to Modrinth
                        goto modrinthFallback;
                    }
                }

                foreach (int[] pair in meta.Mods)
                {
                    int projectId = pair[0], fileId = pair[1];
                    Dictionary<string, object> d;
                    if (!fileData.TryGetValue(fileId, out d)) { onMod(L.T("Мод ", "mod ") + projectId, false, L.T("файл не найден", "file not found")); continue; }
                    object dn, fn, dlUrl;
                    string name = d.TryGetValue("displayName", out dn) && dn != null ? (string)dn : L.T("Мод ", "mod ") + projectId;
                    string fileName = d.TryGetValue("fileName", out fn) && fn != null ? (string)fn : null;
                    if (d.TryGetValue("downloadUrl", out dlUrl) && dlUrl != null && ((string)dlUrl).Length > 0)
                    {
                        try
                        {
                            string dest = Path.Combine(modsDir, fileName ?? Path.GetFileName((string)dlUrl));
                            if (!File.Exists(dest)) Download((string)dlUrl, dest, name);
                            onMod(name, true, Path.GetFileName(dest));
                        }
                        catch (Exception ex) { onMod(name, false, ex.Message); }
                    }
                    else
                    {
                        // downloadUrl=null: the mod forbids direct downloads, look it up on Modrinth by name
                        bool done = false;
                        try
                        {
                            ProjectSearch found = SearchProjects(name, false, new string[] { meta.Loader }, meta.McVersion, null, "relevance", 0, 1);
                            if (found.Hits.Count > 0)
                            {
                                string file = InstallMod(modsDir, found.Hits[0].Slug, meta.Loader, meta.McVersion, 0);
                                if (file != null) { onMod(name, true, file + " (Modrinth)"); done = true; }
                            }
                        }
                        catch { }
                        if (!done) onMod(name, false, L.T("скачивание запрещено издателем; скачайте вручную", "download disabled by the author; download it manually"));
                    }
                }
                return;
            }

            modrinthFallback:
            // Step 1: CurseForge web API (public, no key) — by projectId+fileId from the manifest
            if (meta.Mods.Count > 0)
            {
                foreach (int[] pair in meta.Mods)
                {
                    int projectId = pair[0], fileId = pair[1];
                    string fileName, dlUrl;
                    GetCfWebFileInfo(projectId, fileId, out fileName, out dlUrl);
                    string displayName = fileName ?? (L.T("мод ", "mod ") + projectId);

                    if (dlUrl != null && dlUrl.Length > 0)
                    {
                        try
                        {
                            string dest = Path.Combine(modsDir, fileName);
                            if (!File.Exists(dest)) Download(dlUrl, dest, displayName);
                            onMod(displayName, true, Path.GetFileName(dest));
                        }
                        catch (Exception ex) { onMod(displayName, false, ex.Message); }
                    }
                    else if (fileName != null)
                    {
                        // downloadUrl=null: build the CDN URL from fileId
                        int hi = fileId / 1000, lo = fileId % 1000;
                        string cdnUrl = "https://edge.forgecdn.net/files/" + hi + "/" + lo + "/" + Uri.EscapeDataString(fileName);
                        try
                        {
                            string dest = Path.Combine(modsDir, fileName);
                            if (!File.Exists(dest)) Download(cdnUrl, dest, displayName);
                            onMod(displayName, true, Path.GetFileName(dest));
                        }
                        catch { onMod(displayName, false, L.T("скачивание недоступно; скачайте вручную", "download unavailable; download it manually")); }
                    }
                    else
                    {
                        onMod(L.T("мод ", "mod ") + projectId, false, L.T("нет данных; скачайте вручную", "no data; download it manually"));
                    }
                }
            }

            // Step 2: Modrinth by the slugs from modlist.html (covers mods without a projectId in the manifest)
            if (meta.Slugs.Count > 0 && meta.Mods.Count == 0)
            {
                foreach (string slug in meta.Slugs)
                {
                    try
                    {
                        string file = InstallMod(modsDir, slug, meta.Loader, meta.McVersion, 0);
                        if (file != null) onMod(slug, true, file + " (Modrinth)");
                        else onMod(slug, false, L.T("нет версии для ", "no version for ") + meta.Loader + " " + meta.McVersion);
                    }
                    catch (Exception ex) { onMod(slug, false, ex.Message); }
                }
            }
        }

        public static string BadPathsNote(CfPackMeta meta)
        {
            return string.Format(L.T("Пропущено файлов с недопустимым путём в архиве: {0}", "Files with an unsafe path in the archive skipped: {0}"), meta.BadPaths);
        }

        // Normalises a folder name from overrides/ to the standard server folder name.
        static string NormalizeCfFolder(string folder)
        {
            switch (folder.ToLowerInvariant())
            {
                case "resourcepack":
                case "resource":
                case "resources":        return "resourcepacks";
                case "resourcepacks":    return "resourcepacks";
                case "mods":             return "mods";
                case "config":           return "config";
                case "scripts":          return "scripts";
                case "kubejs":           return "kubejs";
                case "defaultconfigs":   return "defaultconfigs";
                case "saves":            return "saves";
                default:                 return folder;
            }
        }

        // Gets the mod file info through the public CurseForge web API (no key).
        static void GetCfWebFileInfo(int projectId, int fileId, out string fileName, out string downloadUrl)
        {
            fileName = null;
            downloadUrl = null;
            try
            {
                string url = "https://www.curseforge.com/api/v1/mods/" + projectId + "/files/" + fileId;
                string json = GetString(url);
                Dictionary<string, object> data = Dict(Dict(Json(json))["data"]);
                object fnObj, dlObj;
                if (data.TryGetValue("fileName", out fnObj) && fnObj != null)
                    fileName = (string)fnObj;
                if (data.TryGetValue("downloadUrl", out dlObj) && dlObj != null && ((string)dlObj).Length > 0)
                    downloadUrl = (string)dlObj;
            }
            catch { }
        }

        // Imports a pack or a mod from a CurseForge share link. Requires an API key.
        // onStatus: a short message about the current step (for statusLabel).
        // onMod: (name, success, details) — for every file being installed; onNote — for messages that are not about a file.
        public static void ImportFromShareLink(string shareUrl, string modsDir, string serverDir,
            string cfApiKey, string serverMcVersion, string serverLoader,
            Action<string> onStatus, Action<string, bool, string> onMod, Action<string> onNote)
        {
            if (cfApiKey.Length == 0)
                throw new Exception(L.T("Для импорта по ссылке CurseForge требуется API ключ.\nПолучить бесплатно: console.curseforge.com", "Importing by a CurseForge link requires an API key.\nGet one for free at console.curseforge.com"));

            int shareIdx = shareUrl.IndexOf("/share/");
            if (shareIdx < 0)
                throw new Exception(L.T("Не удалось разобрать ссылку. Ожидается:\nhttps://www.curseforge.com/minecraft/share/КОД", "Could not parse the link. Expected:\nhttps://www.curseforge.com/minecraft/share/CODE"));
            string code = shareUrl.Substring(shareIdx + 7).TrimEnd('/').Trim();
            if (code.Length == 0)
                throw new Exception(L.T("Пустой код ссылки.", "The link code is empty."));

            onStatus(L.T("Получаю данные о проекте...", "Fetching project data..."));
            string json = GetStringCf(
                "https://api.curseforge.com/v1/mods/share?code=" + Uri.EscapeDataString(code) + "&gameId=432",
                cfApiKey);
            Dictionary<string, object> resp = Dict(Json(json));
            Dictionary<string, object> projectData = Dict(resp["data"]);

            int classId = Convert.ToInt32(projectData["classId"]);
            int modId = Convert.ToInt32(projectData["id"]);
            object nameObj;
            string projectName = projectData.TryGetValue("name", out nameObj) && nameObj != null ? (string)nameObj : L.T("Проект ", "Project ") + modId;
            object slugObj;
            string slug = projectData.TryGetValue("slug", out slugObj) && slugObj != null ? (string)slugObj : "";

            if (classId == 4471) // Modpack
            {
                onStatus(L.T("Получаю файлы сборки ", "Fetching pack files for ") + projectName + "...");
                string filesJson = GetStringCf(
                    "https://api.curseforge.com/v1/mods/" + modId + "/files?gameVersion=" +
                    Uri.EscapeDataString(serverMcVersion) + "&pageSize=5",
                    cfApiKey);
                object[] files;
                try { files = (object[])Dict(Json(filesJson))["data"]; }
                catch { files = new object[0]; }

                if (files.Length == 0)
                {
                    filesJson = GetStringCf(
                        "https://api.curseforge.com/v1/mods/" + modId + "/files?pageSize=5",
                        cfApiKey);
                    try { files = (object[])Dict(Json(filesJson))["data"]; }
                    catch { files = new object[0]; }
                }
                if (files.Length == 0)
                    throw new Exception(L.T("Не найдены файлы для сборки «", "No files found for pack “") + projectName + L.T("»", "”"));

                Dictionary<string, object> latestFile = Dict(files[0]);
                object dlUrlObj, fileNameObj;
                string dlUrl = latestFile.TryGetValue("downloadUrl", out dlUrlObj) && dlUrlObj != null ? (string)dlUrlObj : null;
                string fileName = latestFile.TryGetValue("fileName", out fileNameObj) && fileNameObj != null ? (string)fileNameObj : "modpack.zip";

                if (dlUrl == null || dlUrl.Length == 0)
                    throw new Exception(L.T("Файл сборки «", "Pack file “") + projectName + L.T("» недоступен (downloadUrl=null); скачайте вручную", "” is unavailable (downloadUrl=null); download it manually"));

                string tmpDir = Path.Combine(Path.GetTempPath(), "mcpanel_share_" + code);
                Directory.CreateDirectory(tmpDir);
                string tmpZip = Path.Combine(tmpDir, fileName);
                onStatus(L.T("Скачиваю ", "Downloading ") + fileName + "...");
                Download(dlUrl, tmpZip, fileName);

                onStatus(L.T("Читаю архив...", "Reading the archive..."));
                CfPackMeta meta = ParseCfPack(tmpZip, serverDir);
                if (meta.BadPaths > 0) onNote(BadPathsNote(meta));
                int total = cfApiKey.Length > 0 ? meta.Mods.Count : meta.Slugs.Count;
                onStatus(L.T("Устанавливаю моды (", "Installing mods (") + total + ")...");
                ImportCfMods(meta, modsDir, cfApiKey, onMod, onNote);

                try { File.Delete(tmpZip); Directory.Delete(tmpDir); } catch { }
            }
            else // Single mod (classId 6 and others)
            {
                onStatus(L.T("Устанавливаю мод ", "Installing mod ") + projectName + "...");
                string file = null;
                if (slug.Length > 0)
                {
                    try { file = InstallMod(modsDir, slug, serverLoader, serverMcVersion, 0); }
                    catch { }
                }
                if (file != null)
                {
                    onMod(projectName, true, file + " (Modrinth)");
                }
                else
                {
                    try
                    {
                        string filesJson = GetStringCf(
                            "https://api.curseforge.com/v1/mods/" + modId + "/files?gameVersion=" +
                            Uri.EscapeDataString(serverMcVersion) + "&pageSize=5",
                            cfApiKey);
                        object[] cfFiles;
                        try { cfFiles = (object[])Dict(Json(filesJson))["data"]; }
                        catch { cfFiles = new object[0]; }

                        if (cfFiles.Length > 0)
                        {
                            Dictionary<string, object> cf = Dict(cfFiles[0]);
                            object dlObj, fnObj;
                            string dlUrl = cf.TryGetValue("downloadUrl", out dlObj) && dlObj != null ? (string)dlObj : null;
                            string fn = cf.TryGetValue("fileName", out fnObj) && fnObj != null ? (string)fnObj : slug + ".jar";
                            if (dlUrl != null && dlUrl.Length > 0)
                            {
                                string dest = Path.Combine(modsDir, fn);
                                if (!File.Exists(dest)) Download(dlUrl, dest, projectName);
                                onMod(projectName, true, fn);
                            }
                            else onMod(projectName, false, L.T("downloadUrl=null; скачайте вручную", "downloadUrl=null; download it manually"));
                        }
                        else onMod(projectName, false, L.T("нет версии для MC ", "no version for MC ") + serverMcVersion);
                    }
                    catch (Exception ex) { onMod(projectName, false, ex.Message); }
                }
            }
        }

        // Downloads a Modrinth project (mod or plugin) by slug/id for one of the loaders, with its required dependencies.
        public static string InstallMod(string modsDir, string slug, string loader, string mc)
        {
            return InstallMod(modsDir, slug, loader, mc, 0);
        }

        public static string InstallProject(string dir, string slug, string[] loaders, string mc)
        {
            foreach (string l in loaders)
            {
                string file = InstallMod(dir, slug, l, mc, 0);
                if (file != null) return file;
            }
            return null;
        }

        // The matching project version number to show in the details; null if there is no build.
        public static string LatestVersionName(string slug, string[] loaders, string mc)
        {
            StringBuilder ls = new StringBuilder("[");
            for (int i = 0; i < loaders.Length; i++) ls.Append(i > 0 ? "," : "").Append("\"").Append(loaders[i]).Append("\"");
            ls.Append("]");
            string url = "https://api.modrinth.com/v2/project/" + slug + "/version?game_versions=" +
                Uri.EscapeDataString("[\"" + mc + "\"]") + "&loaders=" + Uri.EscapeDataString(ls.ToString());
            object[] versions = (object[])Json(GetString(url));
            if (versions.Length == 0) return null;
            return (string)Dict(versions[0])["version_number"];
        }

        // Mod or plugin search on Modrinth: category, sort order, page.
        public static ProjectSearch SearchProjects(string query, bool plugins, string[] loaders, string mc, string category, string index, int offset, int limit)
        {
            StringBuilder f = new StringBuilder("[[\"project_type:" + (plugins ? "plugin" : "mod") + "\"],[\"versions:" + mc + "\"],[");
            for (int i = 0; i < loaders.Length; i++) f.Append(i > 0 ? "," : "").Append("\"categories:").Append(loaders[i]).Append("\"");
            f.Append("]");
            if (!string.IsNullOrEmpty(category)) f.Append(",[\"categories:" + category + "\"]");
            if (!plugins) f.Append(",[\"server_side:required\",\"server_side:optional\"]");
            f.Append("]");
            string url = "https://api.modrinth.com/v2/search?query=" + Uri.EscapeDataString(query ?? "") + "&facets=" + Uri.EscapeDataString(f.ToString()) +
                "&index=" + index + "&offset=" + offset + "&limit=" + limit;
            Dictionary<string, object> resp = Dict(Json(GetString(url)));
            ProjectSearch result = new ProjectSearch();
            object total;
            if (resp.TryGetValue("total_hits", out total)) result.Total = Convert.ToInt32(total);
            foreach (object h in (object[])resp["hits"])
            {
                Dictionary<string, object> d = Dict(h);
                ProjectHit p = new ProjectHit();
                p.Id = Str(d, "project_id");
                p.Slug = Str(d, "slug");
                p.Title = Str(d, "title");
                p.Description = Str(d, "description");
                p.Author = Str(d, "author");
                p.IconUrl = Str(d, "icon_url");
                p.GalleryUrl = Str(d, "featured_gallery");
                if (p.GalleryUrl == null)
                {
                    object g;
                    if (d.TryGetValue("gallery", out g) && g is object[] && ((object[])g).Length > 0) p.GalleryUrl = (string)((object[])g)[0];
                }
                p.Updated = Str(d, "date_modified");
                object n;
                if (d.TryGetValue("downloads", out n) && n != null) p.Downloads = Convert.ToInt64(n);
                if (d.TryGetValue("follows", out n) && n != null) p.Follows = Convert.ToInt64(n);
                object cats;
                if (d.TryGetValue("display_categories", out cats) && cats is object[])
                    foreach (object c in (object[])cats) p.Categories.Add((string)c);
                result.Hits.Add(p);
            }
            return result;
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) && v != null ? Convert.ToString(v) : null;
        }

        // A whole file into memory (project icons and images).
        public static byte[] GetBytes(string url)
        {
            using (WebResponse resp = Request(url).GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (MemoryStream m = new MemoryStream())
            {
                s.CopyTo(m);
                return m.ToArray();
            }
        }
    }

    // CurseForge pack metadata: the mod list from manifest.json and the slug list from modlist.html.
    class CfPackMeta
    {
        public string McVersion, Loader;
        public List<int[]> Mods = new List<int[]>();  // {projectId, fileId}
        public List<string> Slugs = new List<string>(); // from modlist.html
        public int BadPaths;   // archive files not extracted because their path leads outside the server folder
    }

    class ProjectHit
    {
        public string Id, Slug, Title, Description, Author, IconUrl, GalleryUrl, Updated;
        public long Downloads, Follows;
        public readonly List<string> Categories = new List<string>();
    }

    class ProjectSearch
    {
        public int Total;
        public readonly List<ProjectHit> Hits = new List<ProjectHit>();
    }
}
