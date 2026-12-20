// UI language and general program settings (%AppData%\McServerPanel\settings.ini).
// Strings are written in place as L.T("русский", "English"). Russian and English come straight from the code;
// the other languages are looked up by the English string in an embedded table (lang-<code>.txt, see build.ps1),
// falling back to English when a string has no translation. The language changes only after a restart.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace McPanel
{
    static class L
    {
        // UI languages: settings code, name in its own language, culture for numbers and dates.
        public static readonly string[] Codes = { "ru", "en", "uk", "es", "pt" };
        public static readonly string[] Names = { "Русский", "English", "Українська", "Español", "Português (Brasil)" };
        static readonly string[] Cultures = { "ru-RU", "en-US", "uk-UA", "es-ES", "pt-BR" };

        // Current language code; En is true for every language whose strings are based on the English text.
        public static string Code = "ru";
        public static bool En { get { return Code != "ru"; } }
        public static int Index { get { return Math.Max(0, Array.IndexOf(Codes, Code)); } }

        static Dictionary<string, string> table;

        public static string T(string ru, string en)
        {
            if (Code == "ru") return ru;
            if (table == null) return en;
            string v;
            // a line can be tied to its Russian text when the same English word means different things
            if (table.TryGetValue(en + "\u0001" + ru, out v)) return v;
            if (table.TryGetValue(en, out v)) return v;
            if (Missing != null) Missing(en);
            return en;
        }

        // Set by --preview with langcheck: reports English strings that have no translation.
        public static Action<string> Missing;

        public static void SetLanguage(string code)
        {
            Code = Array.IndexOf(Codes, code) >= 0 ? code : "en";
            table = null;
            if (Code != "ru" && Code != "en") table = LoadTable(Code);
            ApplyCulture();
        }

        // lang-<code>.txt: "English<TAB>translation" or "English<TAB>Russian<TAB>translation";
        // \n, \t and \\ are escapes, lines starting with # are comments.
        static Dictionary<string, string> LoadTable(string code)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("lang-" + code + ".txt"))
                {
                    if (s == null) return null;
                    using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                    {
                        string line;
                        while ((line = r.ReadLine()) != null)
                        {
                            if (line.Length == 0 || line[0] == '#') continue;
                            string[] p = line.Split('\t');
                            if (p.Length == 2) d[Unescape(p[0])] = Unescape(p[1]);
                            else if (p.Length == 3) d[Unescape(p[0]) + "\u0001" + Unescape(p[1])] = Unescape(p[2]);
                        }
                    }
                }
            }
            catch { return null; }
            return d;
        }

        static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            StringBuilder b = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    b.Append(n == 'n' ? '\n' : n == 't' ? '\t' : n == 'r' ? '\r' : n);
                }
                else b.Append(c);
            }
            return b.ToString();
        }

        static string FilePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"McServerPanel\settings.ini"); }
        }

        static readonly Dictionary<string, string> values = new Dictionary<string, string>();

        public static void Load()
        {
            values.Clear();
            try
            {
                if (File.Exists(FilePath))
                    foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                    {
                        int i = line.IndexOf('=');
                        if (i > 0) values[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                    }
            }
            catch { }
            string lang = Get("lang");
            if (lang == null)
            {
                string sys = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                lang = sys == "ru" || sys == "be" || sys == "kk" ? "ru" : Array.IndexOf(Codes, sys) >= 0 ? sys : "en";
            }
            SetLanguage(lang);
        }

        // Numbers in the UI: 19.8 in English, 19,8 in the other languages (uses the UI thread culture).
        public static void ApplyCulture()
        {
            try { System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo(Cultures[Index]); }
            catch { }
        }

        public static string Get(string key)
        {
            string v;
            return values.TryGetValue(key, out v) ? v : null;
        }

        public static void Set(string key, string value)
        {
            values[key] = value;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, string> kv in values) lines.Add(kv.Key + "=" + kv.Value);
                File.WriteAllLines(FilePath, lines.ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
