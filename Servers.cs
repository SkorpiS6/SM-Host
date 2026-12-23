// One server's description (panel.ini in its folder) and the list of all the user's servers.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace McPanel
{
    class ServerInfo
    {
        public const string LegacyJar = "fabric-server-launch.jar";

        public string Dir;
        public string Name = "";
        public Loader Loader = Loader.Vanilla;
        public string McVersion = "";
        public int JavaMajor = 21;
        public string Launch = "";          // launch arguments after the JVM flags: "-jar server.jar" or "@libraries/.../win_args.txt"
        public bool Password;
        public string PasswordMod = "";     // file name of the password mod in the mods folder
        public int MemoryGb;                // 0 = not set yet
        public string Address = "";

        // schedule and automation ("Schedule" window, logic in Runs.cs)
        public bool AutoStart;              // start together with the program
        public bool CrashRestart;           // restart after a crash
        public bool AutoBackup;
        public int BackupHours = 6, BackupKeep = 10;
        public bool DailyRestart;
        public string RestartAt = "04:00";
        public bool TimedCommand;
        public int CommandMinutes = 30;
        public string CommandText = "";

        string IniPath { get { return Path.Combine(Dir, "panel.ini"); } }

        // Returns null if the folder has no server created by the program.
        public static ServerInfo Load(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
                ServerInfo s = new ServerInfo();
                s.Dir = dir.TrimEnd('\\');
                bool hasLoader = false;
                if (File.Exists(s.IniPath))
                {
                    foreach (string line in File.ReadAllLines(s.IniPath, Encoding.UTF8))
                    {
                        int i = line.IndexOf('=');
                        if (i <= 0) continue;
                        string key = line.Substring(0, i).Trim(), value = line.Substring(i + 1).Trim();
                        int n;
                        switch (key)
                        {
                            case "name": s.Name = value; break;
                            case "loader": s.Loader = Catalog.ParseLoader(value); hasLoader = true; break;
                            case "mcVersion": s.McVersion = value; break;
                            case "javaMajor": if (int.TryParse(value, out n)) s.JavaMajor = n; break;
                            case "launch": s.Launch = value; break;
                            case "password": s.Password = value == "1"; break;
                            case "passwordMod": s.PasswordMod = value; break;
                            case "memoryGb": if (int.TryParse(value, out n)) s.MemoryGb = n; break;
                            case "address": s.Address = value; break;
                            case "autoStart": s.AutoStart = value == "1"; break;
                            case "crashRestart": s.CrashRestart = value == "1"; break;
                            case "autoBackup": s.AutoBackup = value == "1"; break;
                            case "backupHours": if (int.TryParse(value, out n) && n > 0) s.BackupHours = n; break;
                            case "backupKeep": if (int.TryParse(value, out n) && n > 0) s.BackupKeep = n; break;
                            case "dailyRestart": s.DailyRestart = value == "1"; break;
                            case "restartAt": s.RestartAt = value; break;
                            case "timedCommand": s.TimedCommand = value == "1"; break;
                            case "commandMinutes": if (int.TryParse(value, out n) && n > 0) s.CommandMinutes = n; break;
                            case "commandText": s.CommandText = value; break;
                        }
                    }
                }
                if (hasLoader && s.Launch.Length > 0) return s;

                // A server created by the first version of the program: Fabric 1.21.11 without a loader entry.
                if (!File.Exists(Path.Combine(s.Dir, LegacyJar))) return null;
                s.Loader = Loader.Fabric;
                s.McVersion = "1.21.11";
                s.JavaMajor = 21;
                s.Launch = "-jar " + LegacyJar;
                s.Name = "Fabric 1.21.11";
                string mods = Path.Combine(s.Dir, "mods");
                if (Directory.Exists(mods))
                    foreach (string f in Directory.GetFiles(mods, "easyauth*.jar"))
                    {
                        s.PasswordMod = Path.GetFileName(f);
                        s.Password = true;
                        break;
                    }
                return s;
            }
            catch { return null; }
        }

        public void Save()
        {
            try
            {
                File.WriteAllLines(IniPath, new string[]
                {
                    "name=" + Name,
                    "loader=" + Catalog.Title(Loader),
                    "mcVersion=" + McVersion,
                    "javaMajor=" + JavaMajor,
                    "launch=" + Launch,
                    "password=" + (Password ? "1" : "0"),
                    "passwordMod=" + PasswordMod,
                    "memoryGb=" + MemoryGb,
                    "address=" + Address,
                    "autoStart=" + (AutoStart ? "1" : "0"),
                    "crashRestart=" + (CrashRestart ? "1" : "0"),
                    "autoBackup=" + (AutoBackup ? "1" : "0"),
                    "backupHours=" + BackupHours,
                    "backupKeep=" + BackupKeep,
                    "dailyRestart=" + (DailyRestart ? "1" : "0"),
                    "restartAt=" + RestartAt,
                    "timedCommand=" + (TimedCommand ? "1" : "0"),
                    "commandMinutes=" + CommandMinutes,
                    "commandText=" + CommandText.Replace("\r", " ").Replace("\n", " ")
                }, new UTF8Encoding(false));
            }
            catch { }
        }

        // Reads a file the running server may write to at any moment. File.ReadAllLines would lock it against writing, and old servers
        // (seen on 1.12.2) that can't save server.properties retry in a recursion, each time printing a longer stack trace.
        static List<string> ReadShared(string file)
        {
            List<string> lines = new List<string>();
            using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader r = new StreamReader(fs))
            {
                string line;
                while ((line = r.ReadLine()) != null) lines.Add(line);
            }
            return lines;
        }

        // Every server.properties key in file order; an empty list if the file doesn't exist yet.
        public List<KeyValuePair<string, string>> ReadAllProps()
        {
            List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
            string f = Path.Combine(Dir, "server.properties");
            if (!File.Exists(f)) return list;
            foreach (string line in ReadShared(f))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0 || line.TrimStart().StartsWith("#")) continue;
                list.Add(new KeyValuePair<string, string>(line.Substring(0, eq).Trim(), Unescape(line.Substring(eq + 1).Trim())));
            }
            return list;
        }

        public static readonly string[] Difficulties = { "peaceful", "easy", "normal", "hard" };
        public static readonly string[] GameModes = { "survival", "creative", "adventure", "spectator" };

        // The value in the form this server's version reads: before 1.14 difficulty and gamemode are numbers,
        // a word there is replaced with the default at startup.
        public string PropValue(string key, string value)
        {
            string[] names = key == "difficulty" ? Difficulties : key == "gamemode" ? GameModes : null;
            if (names == null) return value;
            Version v = Catalog.V(McVersion);
            if (v.Major == 0 || v >= new Version(1, 14, 0)) return value;   // Major 0: the version is unknown
            int i = Array.IndexOf(names, value.Trim().ToLowerInvariant());
            return i >= 0 ? i.ToString() : value;
        }

        // Changes or adds server.properties keys; other lines and comments stay as they were.
        public void WriteProps(Dictionary<string, string> values)
        {
            string f = Path.Combine(Dir, "server.properties");
            List<string> lines = File.Exists(f) ? new List<string>(File.ReadAllLines(f)) : new List<string>();
            HashSet<string> done = new HashSet<string>();
            for (int i = 0; i < lines.Count; i++)
            {
                int eq = lines[i].IndexOf('=');
                if (eq <= 0 || lines[i].TrimStart().StartsWith("#")) continue;
                string key = lines[i].Substring(0, eq).Trim();
                string v;
                if (values.TryGetValue(key, out v)) { lines[i] = key + "=" + Escape(PropValue(key, v)); done.Add(key); }
            }
            foreach (KeyValuePair<string, string> kv in values)
                if (!done.Contains(kv.Key)) lines.Add(kv.Key + "=" + Escape(PropValue(kv.Key, kv.Value)));
            File.WriteAllLines(f, lines.ToArray(), new UTF8Encoding(false));
        }

        static string Unescape(string v)
        {
            if (v.IndexOf('\\') < 0) return v;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < v.Length; i++)
            {
                if (v[i] == '\\' && i + 5 < v.Length && v[i + 1] == 'u')
                {
                    int code;
                    if (int.TryParse(v.Substring(i + 2, 4), System.Globalization.NumberStyles.HexNumber, null, out code))
                    {
                        sb.Append((char)code);
                        i += 5;
                        continue;
                    }
                }
                if (v[i] == '\\' && i + 1 < v.Length)
                {
                    char n = v[++i];
                    sb.Append(n == 'n' ? '\n' : n == 'r' ? '\r' : n == 't' ? '\t' : n == 'f' ? '\f' : n);
                    continue;
                }
                sb.Append(v[i]);
            }
            return sb.ToString();
        }

        // Non-ASCII characters in .properties are written as \uXXXX, otherwise the server reads them as garbage.
        static string Escape(string v)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in v)
            {
                if (c > 127) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else if (c == '\\') sb.Append("\\\\");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c == '\f') sb.Append("\\f");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        // The MOTD can have two lines but is edited in a one-line field, where the line break is shown as \n.
        // A real backslash is doubled only where it would otherwise be read as part of such a pair.
        public static string MotdToField(string v)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < v.Length; i++)
            {
                char next = i + 1 < v.Length ? v[i + 1] : ' ';
                if (v[i] == '\n') sb.Append("\\n");
                else if (v[i] == '\\' && (next == 'n' || next == '\\' || next == '\n')) sb.Append("\\\\");
                else sb.Append(v[i]);
            }
            return sb.ToString();
        }

        public static string MotdFromField(string v)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < v.Length; i++)
            {
                char next = v[i] == '\\' && i + 1 < v.Length ? v[i + 1] : ' ';
                if (next == 'n') { sb.Append('\n'); i++; }
                else if (next == '\\') { sb.Append('\\'); i++; }
                else sb.Append(v[i]);
            }
            return sb.ToString();
        }

        public int Port
        {
            get { int p; return int.TryParse(ReadProp("server-port", "25565"), out p) ? p : 25565; }
        }

        public string ReadProp(string key, string fallback)
        {
            try
            {
                string f = Path.Combine(Dir, "server.properties");
                if (!File.Exists(f)) return fallback;
                foreach (string line in ReadShared(f))
                    if (line.StartsWith(key + "="))
                    {
                        string v = line.Substring(key.Length + 1).Trim();
                        return v.Length > 0 ? Unescape(v) : fallback;
                    }
            }
            catch { }
            return fallback;
        }
    }

    // The server list is stored in the user profile, so the program finds it from any of its copies.
    static class Registry
    {
        public static readonly List<ServerInfo> Servers = new List<ServerInfo>();
        public static string ActiveDir;
        // Servers from servers.ini on a drive that is not connected now: not shown, but kept in the file.
        static readonly List<string> offline = new List<string>();

        static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "McServerPanel"); }
        }

        static string FilePath { get { return Path.Combine(Folder, "servers.ini"); } }

        public static void Load(string exeDir)
        {
            Servers.Clear();
            offline.Clear();
            ActiveDir = null;
            List<string> dirs = new List<string>(), listed = new List<string>();
            dirs.Add(exeDir);   // the program sits right in a server folder
            try
            {
                if (File.Exists(FilePath))
                    foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                    {
                        if (line.StartsWith("server=")) { dirs.Add(line.Substring(7).Trim()); listed.Add(line.Substring(7).Trim()); }
                        else if (line.StartsWith("active=")) ActiveDir = line.Substring(7).Trim();
                    }
                string old = Path.Combine(Folder, "location.txt");   // format of the previous version
                if (File.Exists(old)) dirs.Add(File.ReadAllText(old, Encoding.UTF8).Trim());
            }
            catch { }
            foreach (string d in dirs)
            {
                if (Find(d) != null) continue;
                ServerInfo s = ServerInfo.Load(d);
                if (s != null) Servers.Add(s);
                else if (listed.Contains(d) && !offline.Contains(d) && DriveMissing(d)) offline.Add(d);
            }
            if (Find(ActiveDir) == null) ActiveDir = Servers.Count > 0 ? Servers[0].Dir : null;
        }

        // The whole drive or network share is unavailable. If the drive is there but the folder is not, the user deleted the server.
        static bool DriveMissing(string dir)
        {
            try
            {
                string root = Path.GetPathRoot(dir);
                return !string.IsNullOrEmpty(root) && !Directory.Exists(root);
            }
            catch { return false; }
        }

        public static ServerInfo Find(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return null;
            string key = dir.TrimEnd('\\');
            foreach (ServerInfo s in Servers)
                if (string.Equals(s.Dir, key, StringComparison.OrdinalIgnoreCase)) return s;
            return null;
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                // the drive was connected again and a server was created in the same folder: it is an ordinary server now
                offline.RemoveAll(delegate(string d) { return Find(d) != null; });
                List<string> lines = new List<string>();
                foreach (ServerInfo s in Servers) lines.Add("server=" + s.Dir);
                foreach (string d in offline) lines.Add("server=" + d);
                if (ActiveDir != null) lines.Add("active=" + ActiveDir);
                File.WriteAllLines(FilePath, lines.ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
