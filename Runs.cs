// Running servers. Each has its own process, output queue, console, players, TPS and schedule (ServerRun),
// so several can run at once; the window shows the selected one (current), the others run in the background.
// Also world backups (including on a running server: save-off → save-all → zip → save-on) and the schedule:
// auto backups, daily restart with warnings, timed command, restart after a crash, autostart.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace McPanel
{
    struct LogEntry
    {
        public string Text;
        public Color Color;
    }

    class ServerRun
    {
        public readonly ServerInfo Server;
        public Process Proc;
        public State State = State.Starting;
        public readonly ConcurrentQueue<string> Lines = new ConcurrentQueue<string>();
        public readonly List<string> Players = new List<string>();
        public readonly List<double> Tps = new List<double>();
        public DateTime StartTime = DateTime.Now;
        public int MemGb, InfoTicks;
        public double MemUsed = -1, Cpu = -1;
        public TimeSpan LastCpu;
        public DateTime LastCpuAt = DateTime.MinValue;
        public bool BomPending, RestartPending;
        public DateTime TpsQuietUntil = DateTime.MinValue;
        public double TickTarget = 20;

        // schedule
        public DateTime NextBackup = DateTime.MaxValue, NextCommand = DateTime.MaxValue, NextRestart = DateTime.MaxValue;
        public int RestartWarned;
        public bool RestartWaits;   // the daily restart is due but waits for a backup to finish
        public bool SavingForBackup, BackupAuto;
        public bool Ready;         // the "Done" line was seen: from now on the server obeys commands
        public bool StopPending;   // "stop" is sent when the backup is finished or the server is ready; State is already Stopping
        public bool Leaving;       // the server itself said it is stopping (e.g. /stop from a player)
        public bool RedoBackup;    // the copy was made while the server was stopping: make it again after the exit
        public DateTime SaveDeadline, RedoDeadline;
        public DateTime StopDeadline = DateTime.MaxValue;   // set only when "stop" waits for "Done", not when it waits for a backup

        public ServerRun(ServerInfo s) { Server = s; }
    }

    // World backups: the main folder and the separate Paper/Bukkit dimensions (world_nether, world_the_end).
    static class WorldBackup
    {
        public static volatile bool Cancel;   // the program is closing: stop copying and delete the unfinished zip
        public static List<string> Folders(ServerInfo s)
        {
            string level = s.ReadProp("level-name", "world");
            List<string> list = new List<string>();
            foreach (string n in new string[] { level, level + "_nether", level + "_the_end" })
                if (Directory.Exists(Path.Combine(s.Dir, n))) list.Add(n);
            return list;
        }

        // Packs the folders into a finished zip; returns how many busy files were skipped.
        public static int Zip(string root, List<string> folders, string zip)
        {
            string part = zip + PartEnd;
            int skipped = Pack(root, folders, part);
            try { Publish(part, zip); }
            catch { Discard(part); throw; }
            return skipped;
        }

        public const string PartEnd = ".part";   // <name>.zip.part: not finished, or not known yet whether the copy is good

        // Gives a packed file its final name.
        public static void Publish(string part, string zip)
        {
            if (File.Exists(zip)) File.Delete(zip);
            File.Move(part, zip);
        }

        public static void Discard(string part)
        {
            try { if (File.Exists(part)) File.Delete(part); } catch { }
        }

        // Deletes .part files left by a crash. Only for a server with no other backup being made.
        public static void DeleteLeftParts(string backupsDir)
        {
            try
            {
                foreach (string f in Directory.GetFiles(backupsDir, "*.zip" + PartEnd))
                {
                    string n = Path.GetFileName(f);
                    if (n.StartsWith("auto-") || n.StartsWith("world-") || n.Contains("-before-restore-")) Discard(f);
                }
            }
            catch { }
        }

        // Packs the folders into the file part (entries like world/...). Files a running server keeps locked
        // (session.lock etc.) are skipped; returns how many were skipped. On an error the file is deleted.
        public static int Pack(string root, List<string> folders, string part)
        {
            int skipped = 0;
            Directory.CreateDirectory(Path.GetDirectoryName(part));
            try
            {
                using (FileStream fs = new FileStream(part, FileMode.Create))
                using (ZipArchive za = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    foreach (string folder in folders)
                    {
                        string dir = Path.Combine(root, folder);
                        foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                        {
                            if (Cancel) throw new OperationCanceledException();
                            if (string.Equals(Path.GetFileName(f), "session.lock", StringComparison.OrdinalIgnoreCase)) continue;
                            string entry = folder + "/" + f.Substring(dir.Length + 1).Replace('\\', '/');
                            try
                            {
                                using (FileStream src = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                                {
                                    ZipArchiveEntry e = za.CreateEntry(entry, CompressionLevel.Fastest);
                                    try { e.LastWriteTime = File.GetLastWriteTime(f); } catch { }
                                    using (Stream dst = e.Open()) src.CopyTo(dst);
                                }
                            }
                            catch (IOException) { skipped++; }
                            catch (UnauthorizedAccessException) { skipped++; }
                        }
                    }
                }
            }
            catch
            {
                Discard(part);
                throw;
            }
            return skipped;
        }

        public const string PartialEnd = "-partial.zip";   // <name>-partial.zip: some files were busy, or the server did not confirm the save
        const int KeepPartial = 2;

        // Keeps the keep newest complete auto backups (auto-*.zip) and, counted separately, the newest incomplete ones,
        // so incomplete copies never push out complete ones. Manual backups are left alone.
        public static void Prune(string backupsDir, int keep)
        {
            if (!Directory.Exists(backupsDir)) return;
            List<FileInfo> full = new List<FileInfo>(), partial = new List<FileInfo>();
            foreach (string f in Directory.GetFiles(backupsDir, "auto-*.zip"))
                (f.EndsWith(PartialEnd, StringComparison.OrdinalIgnoreCase) ? partial : full).Add(new FileInfo(f));
            DeleteOld(full, Math.Max(1, keep));
            DeleteOld(partial, KeepPartial);
        }

        static void DeleteOld(List<FileInfo> files, int keep)
        {
            files.Sort(delegate(FileInfo a, FileInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); });
            for (int i = keep; i < files.Count; i++)
            {
                try { files[i].Delete(); } catch { }
            }
        }
    }

    partial class MainForm
    {
        readonly Dictionary<ServerInfo, ServerRun> runs = new Dictionary<ServerInfo, ServerRun>();
        readonly Dictionary<ServerInfo, List<LogEntry>> logs = new Dictionary<ServerInfo, List<LogEntry>>();
        readonly List<LogEntry> generalLog = new List<LogEntry>();   // messages while there are no servers yet
        readonly Dictionary<ServerInfo, List<DateTime>> crashes = new Dictionary<ServerInfo, List<DateTime>>();
        readonly HashSet<ServerInfo> backingUp = new HashSet<ServerInfo>();
        readonly HashSet<ServerInfo> startAfterBackup = new HashSet<ServerInfo>();   // restarts that wait for the backup to finish
        readonly HashSet<ServerInfo> worldBusy = new HashSet<ServerInfo>();          // the world is being restored or deleted — the server must not start
        static readonly List<double> NoTps = new List<double>();
        static readonly object JavaLock = new object();

        static readonly Regex JoinRx = new Regex(@"\]: ([A-Za-z0-9_\.]+) joined the game$");
        static readonly Regex LeftRx = new Regex(@"\]: ([A-Za-z0-9_\.]+) left the game$");
        static readonly Regex ForgeTpsRx = new Regex(@"Overall\s*:.*?Mean TPS:\s*([\d.,]+)");
        static readonly Regex NeoTpsRx = new Regex(@"Overall\s*:\s*([\d.,]+)\s*TPS");
        static readonly Regex TickTargetRx = new Regex(@"Target tick rate:\s*([\d.,]+)");
        static readonly Regex TickAvgRx = new Regex(@"Average time per tick:\s*([\d.,]+)\s*ms");
        static readonly Regex PaperTpsRx = new Regex(@"TPS from last 1m, 5m, 15m:\s*\D*?(\d+(?:[.,]\d+)?)");
        // only the server's own line: the [time] [thread/level] [logger] prefixes and the text right after them, not chat with the same words
        static readonly Regex LeavingRx = new Regex(@"^(\[[^\]]*\]\s*)+: Stopping server$");
        static readonly Regex SavedRx = new Regex(@"Saved the (game|world)|All dimensions are saved");
        // replies to the quiet TPS request that should not be shown in the console
        static readonly Regex QuietRx = new Regex(
            @"Overall\s*:|Mean tick time|ms/tick|Target tick rate|Average time per tick|Percentiles:|The game is (running normally|sprinting|frozen|stepping)|TPS from last");

        ServerRun RunOf(ServerInfo s)
        {
            ServerRun r;
            return s != null && runs.TryGetValue(s, out r) ? r : null;
        }

        ServerRun CurRun { get { return RunOf(current); } }
        Process proc { get { ServerRun r = CurRun; return r == null ? null : r.Proc; } }
        List<double> tpsHistory { get { ServerRun r = CurRun; return r == null ? NoTps : r.Tps; } }

        State StateOf(ServerInfo s)
        {
            ServerRun r = RunOf(s);
            return r != null ? r.State : s == null ? State.NoServer : State.Stopped;
        }

        // ---------- per-server console ----------

        List<LogEntry> LogOf(ServerInfo s)
        {
            if (s == null) return generalLog;
            List<LogEntry> l;
            if (!logs.TryGetValue(s, out l)) { l = new List<LogEntry>(); logs[s] = l; }
            return l;
        }

        // A line in server s's console (shown right away if it is selected).
        void Append(ServerInfo s, string text, Color color)
        {
            List<LogEntry> l = LogOf(s);
            if (l.Count > 5000) l.RemoveRange(0, 1500);
            LogEntry e;
            e.Text = text;
            e.Color = color;
            l.Add(e);
            if (s == current) console.AppendLine(text, color);
        }

        void Log(string text, Color color) { LogTo(current, text, color); }

        // A message from the program itself (not server output): also goes to a file, useful to debug a failed install.
        void LogTo(ServerInfo s, string text, Color color)
        {
            Append(s, text, color);
            if (previewMode) return;
            try
            {
                string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"McServerPanel\panel.log");
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                if (File.Exists(file) && new FileInfo(file).Length > 300000) File.Delete(file);
                string prefix = s != null && s != current ? "[" + s.Name + "] " : "";
                File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + prefix + text + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        void RecolorLogs(Color from, Color to)
        {
            List<List<LogEntry>> all = new List<List<LogEntry>>(logs.Values);
            all.Add(generalLog);
            foreach (List<LogEntry> l in all)
                for (int i = 0; i < l.Count; i++)
                    if (l[i].Color.ToArgb() == from.ToArgb())
                    {
                        LogEntry e = l[i];
                        e.Color = to;
                        l[i] = e;
                    }
        }

        // Shows the selected server's console, players and stats in the window.
        void ShowRunView()
        {
            console.Clear();
            foreach (LogEntry e in LogOf(current)) console.AppendLine(e.Text, e.Color);
            ServerRun r = CurRun;
            ClearPlayers();
            if (r != null) foreach (string n in r.Players) { players.Add(n); playersMini.Add(n); }
            tpsChart.SetData(tpsHistory);
            ResetStatus();
            if (r != null && r.Tps.Count > 0) ShowTpsTile(r.Tps[r.Tps.Count - 1]);
            ShowStats();
        }

        // ---------- start and stop ----------

        void StartServer() { StartServer(current, false, false); }

        void StartServer(ServerInfo s, bool quiet) { StartServer(s, quiet, false); }

        // The program is closing: a server started now would be left without a window.
        bool ShuttingDown { get { return closeAfterExit || fadingClose; } }

        // quiet: start without questions (autostart, restart) — on a problem only a console message.
        void StartServer(ServerInfo s, bool quiet, bool javaTried)
        {
            if (s == null || RunOf(s) != null || ShuttingDown) return;   // also after the Java download below
            if (worldBusy.Contains(s))
            {
                if (quiet) LogTo(s, L.T("Автозапуск отменён: файлы сервера сейчас меняются. Запустите его вручную, когда всё закончится.", "Automatic start cancelled: the server's files are being changed right now. Start it manually when that is done."), ConsoleWarn);
                else Warn(L.T("С файлами этого сервера уже идёт операция — дождитесь её окончания.", "This server's files are already being changed — wait for that to finish."));
                return;
            }
            if (backingUp.Contains(s))
            {
                if (!quiet) Warn(L.T("Сейчас делается резервная копия мира — дождитесь её окончания.", "A world backup is in progress — wait for it to finish."));
                else if (startAfterBackup.Add(s)) LogTo(s, L.T("Сервер запустится, когда закончится резервное копирование мира.", "The server will start when the world backup is finished."), ConsolePanel);
                return;
            }
            if (s == current) SaveConfig();

            string java = Installer.FindJava(s.Dir, s.JavaMajor);
            if (java == null)
            {
                if (javaTried) { LogTo(s, L.T("Java не нашлась и после загрузки — сервер не запущен.", "Java is still missing after the download — the server was not started."), ConsoleError); return; }
                // The server folder was moved to a computer without the right Java: download it and start.
                LogTo(s, "Java " + s.JavaMajor + L.T(" не найдена, докачиваю.", " not found, downloading it."), ConsolePanel);
                Background(L.T("Загрузка Java...", "Downloading Java..."),
                    delegate { lock (JavaLock) return Installer.EnsureJava(s.Dir, s.JavaMajor); },   // two servers don't download the same Java into the same folder
                    delegate { StartServer(s, quiet, true); },
                    null);
                return;
            }
            if (!quiet)
            {
                List<DateTime> c;
                if (crashes.TryGetValue(s, out c)) c.Clear();
            }

            int port = s.Port;
            ServerRun clash = null;
            foreach (ServerRun o in runs.Values) if (o.Server.Port == port) clash = o;
            if (clash != null || BusyPorts().Contains(port))
            {
                string why = clash != null
                    ? L.T("Порт ", "Port ") + port + L.T(" уже занят сервером «", " is already used by server “") + clash.Server.Name + L.T("».", "”.")
                    : L.T("Порт ", "Port ") + port + L.T(" уже занят — скорее всего, сервер запущен в другой программе или окне.", " is already in use — most likely a server is running in another program or window.");
                if (quiet)
                {
                    LogTo(s, why + L.T(" Сервер не запущен.", " The server was not started."), ConsoleError);
                    return;
                }
                int free = FreePort(port + 1);
                DialogResult q = MessageBox.Show(this,
                    why + "\n\n" + L.T("Поменять порт сервера «", "Change the port of “") + s.Name + L.T("» на ", "” to ") + free + L.T(" и запустить его?\nДрузьям тогда понадобится адрес с этим портом.", " and start it?\nFriends will then need the address with this port."),
                    AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (q != DialogResult.Yes || ShuttingDown) return;
                try
                {
                    Dictionary<string, string> v = new Dictionary<string, string>();
                    v["server-port"] = free.ToString();
                    s.WriteProps(v);
                }
                catch (Exception ex)
                {
                    Warn(L.T("Не удалось поменять порт: ", "Could not change the port: ") + ex.Message);
                    return;
                }
                LogTo(s, L.T("Порт сервера изменён на ", "The server port is now ") + free + ".", ConsoleWarn);
                if (s == current)
                {
                    if (page == Page.Settings) LoadProps();
                    UpdateLanLabel();
                }
            }

            int mem = s.MemoryGb > 0 ? s.MemoryGb : defaultMemory;
            int used = 0;
            foreach (ServerRun o in runs.Values) used += o.MemGb;
            int total = TotalRamGb();
            if (used > 0 && used + mem > total - 2)
                LogTo(s, string.Format(L.T("Запущенным серверам выделено {0} ГБ из {1} ГБ памяти компьютера — он может начать тормозить. Память сервера меняется в «Настройках».",
                    "Running servers are given {0} GB of the computer's {1} GB of memory — it may slow down. Server memory is set on the Settings page."), used + mem, total), ConsoleWarn);

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = java;
            psi.Arguments = string.Format(
                "-Xms{0}G -Xmx{1}G -Dfile.encoding=UTF-8 -Dstdout.encoding=UTF-8 -Dstderr.encoding=UTF-8 {2} {3} {4} nogui",
                Math.Min(2, mem), mem, GcFlags, Installer.JvmExtra(s), s.Launch);
            psi.WorkingDirectory = s.Dir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardInput = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            ServerRun r = new ServerRun(s);
            r.MemGb = mem;
            Process p = new Process();
            p.StartInfo = psi;
            p.EnableRaisingEvents = true;
            p.OutputDataReceived += delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) r.Lines.Enqueue(e.Data); };
            p.ErrorDataReceived += delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) r.Lines.Enqueue(e.Data); };
            p.Exited += delegate
            {
                // Exited can fire before the output has been read, and the last lines usually hold the crash reason.
                // WaitForExit() without an argument waits for the output to end; capped at 3 s in case another process holds the pipe.
                Thread w = new Thread(delegate() { try { p.WaitForExit(); } catch { } });
                w.IsBackground = true;
                w.Start();
                w.Join(3000);
                try { BeginInvoke(new Action<ServerRun>(OnServerExited), r); } catch { }
            };
            try
            {
                p.Start();
            }
            catch (Exception ex)
            {
                string msg = L.T("Не удалось запустить сервер: ", "Could not start the server: ") + ex.Message;
                if (quiet) LogTo(s, msg, ConsoleError);
                else Warn(msg);
                return;
            }
            r.Proc = p;
            runs[s] = r;
            // If the stdin encoding has a BOM, .NET has already sent it to the server as the first line;
            // then the first command starts with a line break so the BOM doesn't stick to it.
            r.BomPending = p.StandardInput.Encoding.GetPreamble().Length > 0;
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();

            r.StartTime = DateTime.Now;
            if (s == current) ClearPlayers();
            LogTo(s, L.T("Запуск сервера «", "Starting server “") + s.Name + L.T("» (память до ", "” (memory up to ") + mem + L.T(" ГБ)...", " GB)..."), ConsolePanel);
            SetRunState(r, State.Starting);
        }

        // Changes a running server's state; the window is redrawn only if it is the selected server.
        void SetRunState(ServerRun r, State st)
        {
            r.State = st;
            if (st == State.Running)
            {
                PlayBell();
                PollTps(r);
                ResetSchedule(r);
            }
            if (r.Server == current)
            {
                if (st == State.Starting)
                {
                    tpsChart.SetData(r.Tps);
                    ResetStatus();
                }
                if (state != State.Installing) SetState(st);
                else RefreshCards();
            }
            else
            {
                RefreshCards();
                RebuildBackdrop();
            }
        }

        void StopClicked()
        {
            ServerRun r = CurRun;
            if (r == null) return;
            if (r.State == State.Stopping)
            {
                DialogResult q = MessageBox.Show(this,
                    L.T("Сервер уже останавливается. Завершить его принудительно?\nНесохранённые изменения мира за последние минуты могут пропасть.", "The server is already stopping. Kill it?\nUnsaved world changes from the last few minutes may be lost."),
                    AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (q == DialogResult.Yes)
                {
                    try { r.Proc.Kill(); } catch { }
                }
                return;
            }
            r.RestartPending = false;
            StopRun(r);
        }

        void StopServer()
        {
            ServerRun r = CurRun;
            if (r != null) StopRun(r);
        }

        void RestartCurrent()
        {
            ServerRun r = CurRun;
            if (r == null) return;
            r.RestartPending = true;
            StopRun(r);
        }

        void StopRun(ServerRun r)
        {
            if (r.State == State.Stopping) return;
            if (backingUp.Contains(r.Server) && !r.RedoBackup)   // with RedoBackup nothing is being copied, the exit is what we wait for
            {
                // the server saves the world when it stops, which must not happen while the world is being copied; ZipBackup sends "stop" afterwards
                r.StopPending = true;
                LogTo(r.Server, L.T("Идёт резервное копирование мира — сервер остановится, как только оно закончится.", "A world backup is in progress — the server will stop as soon as it is finished."), ConsolePanel);
                SetRunState(r, State.Stopping);
                return;
            }
            if (!r.Ready)
            {
                // new versions (seen on 1.21.11) lose a "stop" sent before "Done" and keep running; Inspect sends it afterwards
                r.StopPending = true;
                r.StopDeadline = DateTime.Now.AddMinutes(1);
                LogTo(r.Server, L.T("Сервер ещё запускается — он остановится, как только запустится.", "The server is still starting — it will stop as soon as it is up."), ConsolePanel);
                SetRunState(r, State.Stopping);
                return;
            }
            LogTo(r.Server, L.T("Остановка сервера...", "Stopping the server..."), ConsolePanel);
            SetRunState(r, State.Stopping);
            SendTo(r, "stop");
        }

        void OnServerExited(ServerRun r)
        {
            ServerInfo s = r.Server;
            if (RunOf(s) != r) return;
            for (int i = 0; i < 50 && !r.Lines.IsEmpty; i++) DrainRun(r);
            int code = 0;
            try { code = r.Proc.ExitCode; } catch { }
            try { r.Proc.Dispose(); } catch { }
            bool crashed = r.State != State.Stopping && code != 0;
            runs.Remove(s);
            if (s == current) ClearPlayers();
            if (code == 0) LogTo(s, L.T("Сервер остановлен.", "Server stopped."), ConsolePanel);
            else LogTo(s, L.T("Сервер завершился с ошибкой (код ", "The server exited with an error (code ") + code + L.T("). Причина обычно видна в строках выше.", "). The reason is usually in the lines above."), ConsoleError);
            if (r.SavingForBackup || r.RedoBackup)
            {
                // it stopped before the save was confirmed, or while the copy was being made: the world is on disk now, copy it
                r.SavingForBackup = r.RedoBackup = false;
                ZipBackup(s, null, r.BackupAuto, true);
            }
            if (s == current && state != State.Installing) SetState(State.Stopped);
            else
            {
                RefreshCards();
                RebuildBackdrop();
            }

            if (closeAfterExit)
            {
                CloseWhenIdle();
                return;
            }
            if (r.RestartPending)
            {
                StartServer(s, true);
                return;
            }
            if (crashed && s.CrashRestart)
            {
                List<DateTime> list;
                if (!crashes.TryGetValue(s, out list)) { list = new List<DateTime>(); crashes[s] = list; }
                list.RemoveAll(delegate(DateTime when) { return (DateTime.Now - when).TotalMinutes > 10; });
                if (list.Count >= 3)
                {
                    LogTo(s, L.T("Сервер падает слишком часто (3 раза за 10 минут) — автоперезапуск отключён до ручного запуска.", "The server crashes too often (3 times in 10 minutes) — auto-restart is paused until you start it manually."), ConsoleWarn);
                    return;
                }
                list.Add(DateTime.Now);
                LogTo(s, L.T("Сервер упал — перезапускаю через 5 секунд...", "The server crashed — restarting in 5 seconds..."), ConsoleWarn);
                System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
                t.Interval = 5000;
                t.Tick += delegate
                {
                    t.Stop();
                    t.Dispose();
                    if (!closeAfterExit && RunOf(s) == null && Registry.Servers.Contains(s)) StartServer(s, true);
                };
                t.Start();
            }
        }

        // Starts the servers ticked "Start together with the program".
        void StartAutoServers()
        {
            foreach (ServerInfo s in new List<ServerInfo>(Registry.Servers))
                if (s.AutoStart && RunOf(s) == null) StartServer(s, true);
        }

        void SendCommand(string command)
        {
            ServerRun r = CurRun;
            if (r != null) SendTo(r, command);
        }

        void SendTo(ServerRun r, string command)
        {
            if (r.Proc == null) return;
            try
            {
                string text = command + "\n";
                if (r.BomPending)
                {
                    text = "\n" + text;
                    r.BomPending = false;
                }
                byte[] bytes = new UTF8Encoding(false).GetBytes(text);
                Stream stdin = r.Proc.StandardInput.BaseStream;
                stdin.Write(bytes, 0, bytes.Length);
                stdin.Flush();
            }
            catch (Exception ex)
            {
                LogTo(r.Server, L.T("Не удалось отправить команду: ", "Could not send the command: ") + ex.Message, ConsoleError);
            }
        }

        static HashSet<int> BusyPorts()
        {
            HashSet<int> set = new HashSet<int>();
            try
            {
                foreach (IPEndPoint ep in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()) set.Add(ep.Port);
            }
            catch { }
            return set;
        }

        int FreePort(int from)
        {
            HashSet<int> busy = BusyPorts();
            foreach (ServerRun r in runs.Values) busy.Add(r.Server.Port);
            for (int p = Math.Max(1024, from); p < 65535; p++)
                if (!busy.Contains(p)) return p;
            return from;
        }

        // ---------- server output ----------

        void DrainLines()
        {
            foreach (ServerRun r in new List<ServerRun>(runs.Values)) DrainRun(r);
        }

        void DrainRun(ServerRun r)
        {
            string line;
            int n = 0;
            while (n < 400 && r.Lines.TryDequeue(out line))
            {
                n++;
                Color c = ConsoleText;
                if (line.Contains("/ERROR]") || line.Contains("/FATAL]") || line.Contains("Exception")) c = ConsoleError;
                else if (line.Contains("/WARN]")) c = ConsoleWarn;
                bool quiet = DateTime.Now < r.TpsQuietUntil && QuietRx.IsMatch(line);
                if (!quiet) Append(r.Server, line, c);
                Inspect(r, line);
                if (RunOf(r.Server) != r) return;
            }
        }

        void Inspect(ServerRun r, string line)
        {
            if (!r.Ready && line.Contains("Done (") && line.Contains("For help"))
            {
                r.Ready = true;
                if (r.State == State.Starting) SetRunState(r, State.Running);
                else SendPendingStop(r);
                return;
            }
            if (r.SavingForBackup && SavedRx.IsMatch(line))
            {
                r.SavingForBackup = false;
                ZipBackup(r.Server, r, r.BackupAuto, true);
                return;
            }
            if (LeavingRx.IsMatch(line)) { r.Leaving = true; return; }
            Match m = JoinRx.Match(line);
            if (m.Success)
            {
                AddPlayer(r, m.Groups[1].Value);
                return;
            }
            m = LeftRx.Match(line);
            if (m.Success) { RemovePlayer(r, m.Groups[1].Value); return; }

            double v;
            m = ForgeTpsRx.Match(line);
            if (!m.Success) m = NeoTpsRx.Match(line);
            if (!m.Success) m = PaperTpsRx.Match(line);
            if (m.Success && ParseNum(m.Groups[1].Value, out v)) { ShowTps(r, v); return; }
            m = TickTargetRx.Match(line);
            if (m.Success && ParseNum(m.Groups[1].Value, out v) && v > 0) { r.TickTarget = v; return; }
            m = TickAvgRx.Match(line);
            if (m.Success && ParseNum(m.Groups[1].Value, out v))
                ShowTps(r, v > 0 ? Math.Min(r.TickTarget, 1000.0 / v) : r.TickTarget);
        }

        void AddPlayer(ServerRun r, string name)
        {
            if (r.Players.Contains(name)) return;
            r.Players.Add(name);
            if (r.Server == current) { players.Add(name); playersMini.Add(name); }
            RefreshCards();
        }

        void RemovePlayer(ServerRun r, string name)
        {
            r.Players.Remove(name);
            if (r.Server == current) { players.Remove(name); playersMini.Remove(name); }
            RefreshCards();
        }

        // ---------- stats ----------

        // The command the core reports TPS with; null — this version has no such command.
        static string TpsCommand(ServerInfo s)
        {
            if (s == null) return null;
            switch (s.Loader)
            {
                case Loader.Forge: return "forge tps";
                case Loader.NeoForge: return s.McVersion == "1.20.1" ? "forge tps" : "neoforge tps";
                case Loader.Paper: return "tps";
                default: return Catalog.V(s.McVersion) >= new Version(1, 20, 3) ? "tick query" : null;
            }
        }

        void PollTps(ServerRun r)
        {
            string cmd = TpsCommand(r.Server);
            if (cmd == null) return;
            r.TpsQuietUntil = DateTime.Now.AddSeconds(3);
            SendTo(r, cmd);
        }

        void ShowTps(ServerRun r, double tps)
        {
            r.Tps.Add(tps);
            if (r.Tps.Count > 60) r.Tps.RemoveAt(0);
            if (r.Server == current)
            {
                ShowTpsTile(tps);
                tpsChart.Invalidate();
            }
            RefreshCards();
        }

        void ShowTpsTile(double tps)
        {
            Color c = tps >= 18 ? Color.FromArgb(80, 230, 130) : tps >= 12 ? Color.FromArgb(255, 190, 80) : ConsoleError;
            SetTile(0, tps.ToString("0.0#"), c);
        }

        void ResetStatus()
        {
            tpsChart.Invalidate();
            SetTile(0, CurRun != null && TpsCommand(current) != null ? "…" : "—", Color.Empty);
            SetTile(1, "—", Color.Empty);
            SetMemFraction(0);
            SetTile(3, "—", Color.Empty);
        }

        // Memory and CPU tiles and uptime of the selected server.
        void ShowStats()
        {
            ServerRun r = CurRun;
            if (r == null)
            {
                uptimeLabel.Text = "";
                return;
            }
            if (r.MemUsed >= 0)
            {
                int max = Math.Max(1, r.MemGb);
                SetTile(1, r.MemUsed.ToString("0.0") + " / " + max + L.T(" ГБ", " GB"), Color.Empty);
                SetMemFraction((float)(r.MemUsed / max));
            }
            if (r.Cpu >= 0) SetTile(3, r.Cpu.ToString("0") + "%", r.Cpu >= 85 ? Color.FromArgb(255, 190, 80) : Color.Empty);
            TimeSpan up = DateTime.Now - r.StartTime;
            uptimeLabel.Text = L.T("Запущен: ", "Up: ") + (up.TotalHours >= 1
                ? string.Format(L.T("{0} ч {1} мин", "{0} h {1} min"), (int)up.TotalHours, up.Minutes)
                : string.Format(L.T("{0} мин {1} с", "{0} min {1} s"), up.Minutes, up.Seconds));
        }

        // Once a second: memory and CPU of every server, TPS polling, schedule.
        void UpdateInfo()
        {
            foreach (ServerRun r in new List<ServerRun>(runs.Values))
            {
                r.InfoTicks++;
                try
                {
                    r.Proc.Refresh();
                    r.MemUsed = r.Proc.WorkingSet64 / 1073741824.0;
                    TimeSpan cpu = r.Proc.TotalProcessorTime;
                    DateTime now = DateTime.Now;
                    if (r.LastCpuAt != DateTime.MinValue)
                    {
                        double wall = (now - r.LastCpuAt).TotalMilliseconds;
                        if (wall > 0) r.Cpu = Math.Max(0, Math.Min(100, (cpu - r.LastCpu).TotalMilliseconds / (wall * Environment.ProcessorCount) * 100));
                    }
                    r.LastCpu = cpu;
                    r.LastCpuAt = now;
                }
                catch { }
                if (r.State == State.Running && r.InfoTicks % 10 == 0) PollTps(r);
                if (r.SavingForBackup && DateTime.Now > r.SaveDeadline)
                {
                    r.SavingForBackup = false;
                    LogTo(r.Server, L.T("Сервер не подтвердил сохранение мира — копирую как есть.", "The server did not confirm the save — copying the world as is."), ConsoleWarn);
                    ZipBackup(r.Server, r, r.BackupAuto, false);
                }
                if (r.StopPending && !r.Ready && DateTime.Now > r.StopDeadline)
                {
                    // a long start or a core that never prints "Done"; StopPending stays: if "Done" comes later, "stop" is sent again
                    r.StopDeadline = DateTime.MaxValue;
                    LogTo(r.Server, L.T("Сервер за минуту не сообщил, что запустился, — отправляю команду остановки сейчас.", "The server did not report that it is up within a minute — sending the stop command now."), ConsoleWarn);
                    SendTo(r, "stop");
                }
                if (r.RedoBackup && DateTime.Now > r.RedoDeadline)
                {
                    // it hangs or was not stopping at all: give up the copy so that the server is not left blocked
                    r.RedoBackup = r.Leaving = false;
                    LogTo(r.Server, L.T("Резервная копия не сделана: сервер не завершился за минуту.", "The backup was not made: the server did not exit within a minute."), ConsoleError);
                    BackupEnded(r.Server);
                }
                ScheduleTick(r);
            }
            UpdatePlayersHeader();
            ShowStats();
            CloseWhenIdle();
        }

        // ---------- backups ----------

        // Shows why the files of server s can't be changed right now; false — they can.
        bool WarnIfBusy(ServerInfo s, string running)
        {
            string why = RunOf(s) != null ? running
                : backingUp.Contains(s) ? L.T("Сейчас делается резервная копия мира — дождитесь её окончания.", "A world backup is in progress — wait for it to finish.")
                : worldBusy.Contains(s) ? L.T("С файлами этого сервера уже идёт операция — дождитесь её окончания.", "This server's files are already being changed — wait for that to finish.")
                : null;
            if (why == null) return false;
            Warn(why);
            return true;
        }

        void BackupWorld() { StartBackup(current, false); }

        // World backup. On a running server autosave is turned off first and the world is flushed to disk.
        void StartBackup(ServerInfo s, bool auto)
        {
            if (s == null || backingUp.Contains(s) || worldBusy.Contains(s)) return;
            ServerRun r = RunOf(s);
            if (r != null && r.State != State.Running)
            {
                if (!auto) Warn(L.T("Сервер сейчас запускается или останавливается — подождите немного.", "The server is starting or stopping right now — wait a moment."));
                return;
            }
            if (WorldBackup.Folders(s).Count == 0)
            {
                if (!auto) Warn(L.T("Мира ещё нет: он появится после первого запуска сервера.", "There's no world yet: it appears after the first server start."));
                return;
            }
            backingUp.Add(s);
            if (s == current) backupButton.Enabled = false;
            LogTo(s, auto ? L.T("Автобэкап: копирую мир...", "Auto backup: copying the world...") : L.T("Создаю резервную копию мира...", "Backing up the world..."), ConsolePanel);
            if (r != null)
            {
                r.SavingForBackup = true;
                r.BackupAuto = auto;
                r.SaveDeadline = DateTime.Now.AddSeconds(45);
                SendTo(r, "save-off");
                SendTo(r, "save-all flush");
            }
            else ZipBackup(s, null, auto, true);
        }

        // Did the server stop (or start stopping) while its world was being copied?
        bool LeftDuringBackup(ServerRun r)
        {
            if (r == null) return false;
            if (RunOf(r.Server) == r) DrainRun(r);
            return RunOf(r.Server) != r || r.Leaving || HasExited(r);
        }

        static bool HasExited(ServerRun r)
        {
            try { return r.Proc.HasExited; } catch { return true; }
        }

        // The backup of s is over, successful or not: the server may start and the window may close.
        void BackupEnded(ServerInfo s)
        {
            backingUp.Remove(s);
            if (s == current)
            {
                backupButton.Enabled = state == State.Stopped || state == State.Running;
                RefreshBackups();
            }
            if (startAfterBackup.Remove(s) && !closeAfterExit && Registry.Servers.Contains(s)) StartServer(s, true);
            CloseWhenIdle();
        }

        // A stop that was put off until the end of the copying.
        void SendPendingStop(ServerRun r)
        {
            if (!r.StopPending) return;
            r.StopPending = false;
            LogTo(r.Server, L.T("Остановка сервера...", "Stopping the server..."), ConsolePanel);
            SendTo(r, "stop");
        }

        // r — the running server, null if it is stopped. saved: the world on disk is complete (the server confirmed the save or has exited).
        // The archive stays a .part file until it is known what it is: complete, partial or useless.
        void ZipBackup(ServerInfo s, ServerRun r, bool auto, bool saved)
        {
            List<string> folders = WorldBackup.Folders(s);
            string backups = Path.Combine(s.Dir, "backups");
            string zip = Path.Combine(backups, (auto ? "auto-" : "world-") + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".zip"), part = zip + WorldBackup.PartEnd;
            int keep = s.BackupKeep;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error = null;
                int skipped = 0;
                try
                {
                    WorldBackup.DeleteLeftParts(backups);
                    skipped = WorldBackup.Pack(s.Dir, folders, part);
                }
                catch (Exception ex) { error = ex.Message; }
                Ui(delegate
                {
                    bool left = LeftDuringBackup(r);
                    if (left) WorldBackup.Discard(part);
                    if (left && !WorldBackup.Cancel)
                    {
                        // the world was changing while it was copied: throw the copy away and make it from the stopped server
                        // (s stays in backingUp, so a restart waits for the new copy)
                        LogTo(s, L.T("Сервер остановился во время резервного копирования — копия удалена, делаю её заново.", "The server stopped during the backup — the copy was deleted, making it again."), ConsoleWarn);
                        if (RunOf(s) != r) { ZipBackup(s, null, auto, true); return; }
                        // still exiting: OnServerExited makes the copy; if it doesn't exit in time, UpdateInfo gives up
                        r.RedoBackup = true;
                        r.RedoDeadline = DateTime.Now.AddSeconds(60);
                        if (!HasExited(r))
                        {
                            SendTo(r, "save-on");
                            SendPendingStop(r);
                        }
                        return;
                    }
                    if (left && error == null) error = new OperationCanceledException().Message;
                    if (error == null)
                    {
                        if (!saved || (auto && skipped > 0)) zip = zip.Substring(0, zip.Length - 4) + WorldBackup.PartialEnd;
                        try { WorldBackup.Publish(part, zip); }
                        catch (Exception ex) { error = ex.Message; WorldBackup.Discard(part); }
                    }
                    if (auto && error == null) { try { WorldBackup.Prune(backups, keep); } catch { } }
                    bool alive = r != null && RunOf(s) == r;
                    if (alive && (r.State == State.Running || r.StopPending)) SendTo(r, "save-on");
                    if (error == null)
                        LogTo(s, (saved ? L.T("Резервная копия готова: ", "Backup ready: ")
                                        : L.T("Копия сделана, но сервер не подтвердил сохранение мира, она может быть неполной: ", "The backup was made, but the server did not confirm the save, so it may be incomplete: ")) + zip +
                            (skipped > 0 ? L.T(" (пропущено занятых файлов: ", " (busy files skipped: ") + skipped + ")" : ""), saved ? ConsolePanel : ConsoleWarn);
                    else LogTo(s, L.T("Резервная копия не создана: ", "Backup failed: ") + error, ConsoleError);
                    if (alive) SendPendingStop(r);
                    BackupEnded(s);
                });
            });
        }

        // ---------- schedule ----------

        static readonly int[] WarnAt = { 300, 60, 10 };

        static bool ParseTime(string text, out TimeSpan t)
        {
            t = TimeSpan.Zero;
            string[] p = (text ?? "").Trim().Replace('.', ':').Split(':');
            int h, m;
            if (p.Length != 2 || !int.TryParse(p[0], out h) || !int.TryParse(p[1], out m) || h < 0 || h > 23 || m < 0 || m > 59) return false;
            t = new TimeSpan(h, m, 0);
            return true;
        }

        // Time of the newest auto backup on disk, complete or not; MinValue if there are none yet.
        static DateTime LastAutoBackup(ServerInfo s)
        {
            DateTime last = DateTime.MinValue;
            try
            {
                string dir = Path.Combine(s.Dir, "backups");
                if (Directory.Exists(dir))
                    foreach (string f in Directory.GetFiles(dir, "auto-*.zip"))
                    {
                        DateTime t = File.GetLastWriteTime(f);
                        if (t > last) last = t;
                    }
            }
            catch { }
            return last;
        }

        // Task times are set when the server has started (and after the schedule changes).
        // Auto backup counts from the newest auto backup, not from the start: otherwise a daily restart would reset it every time.
        void ResetSchedule(ServerRun r)
        {
            ServerInfo s = r.Server;
            DateTime now = DateTime.Now;
            r.NextBackup = DateTime.MaxValue;
            if (s.AutoBackup)
            {
                DateTime last = LastAutoBackup(s);
                DateTime next = last == DateTime.MinValue ? now.AddMinutes(10) : last.AddHours(Math.Max(1, s.BackupHours));
                if (next < now.AddMinutes(2)) next = now.AddMinutes(2);   // give the server time to load after starting
                r.NextBackup = next;
            }
            r.NextCommand = s.TimedCommand && s.CommandText.Trim().Length > 0 ? now.AddMinutes(Math.Max(1, s.CommandMinutes)) : DateTime.MaxValue;
            r.NextRestart = DateTime.MaxValue;
            r.RestartWarned = 0;
            TimeSpan at;
            if (s.DailyRestart && ParseTime(s.RestartAt, out at))
            {
                DateTime t = now.Date + at;
                if (t <= now.AddMinutes(10)) t = t.AddDays(1);   // just started — no restart today
                r.NextRestart = t;
            }
        }

        void ScheduleTick(ServerRun r)
        {
            if (r.State != State.Running) return;
            ServerInfo s = r.Server;
            DateTime now = DateTime.Now;
            if (now >= r.NextBackup)
            {
                r.NextBackup = now.AddHours(Math.Max(1, s.BackupHours));
                StartBackup(s, true);
            }
            if (now >= r.NextCommand)
            {
                r.NextCommand = now.AddMinutes(Math.Max(1, s.CommandMinutes));
                string cmd = s.CommandText.Trim();
                if (cmd.StartsWith("/")) cmd = cmd.Substring(1);
                if (cmd.Length > 0)
                {
                    Append(s, "> " + cmd, ConsoleEcho);
                    if (cmd == "stop") StopRun(r);
                    else SendTo(r, cmd);
                }
            }
            if (r.NextRestart == DateTime.MaxValue) return;
            double left = (r.NextRestart - now).TotalSeconds;
            for (int i = r.RestartWarned; i < WarnAt.Length && left <= WarnAt[i]; i++)
            {
                r.RestartWarned = i + 1;
                if (left < WarnAt[i] - 5) continue;   // the computer was asleep and the time has passed — don't spam
                int sec = WarnAt[i];
                SendTo(r, "say " + (sec >= 60
                    ? string.Format(L.T("Перезапуск сервера через {0} мин.", "Server restart in {0} min."), sec / 60)
                    : string.Format(L.T("Перезапуск сервера через {0} с.", "Server restart in {0} s."), sec)));
            }
            if (left > 0) return;
            if (backingUp.Contains(s))
            {
                // the restart stays due and happens on the first tick after the backup
                if (!r.RestartWaits) LogTo(s, L.T("Плановый перезапуск ждёт, пока закончится резервное копирование мира.", "The scheduled restart is waiting for the world backup to finish."), ConsolePanel);
                r.RestartWaits = true;
                return;
            }
            r.RestartWaits = false;
            r.NextRestart = DateTime.MaxValue;
            LogTo(s, L.T("Плановый перезапуск сервера по расписанию.", "Scheduled server restart."), ConsolePanel);
            r.RestartPending = true;
            StopRun(r);
        }

        void OpenSchedule()
        {
            if (current == null) return;
            ServerInfo s = current;
            using (ScheduleDialog dlg = new ScheduleDialog(s))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }
            s.Save();
            ServerRun r = RunOf(s);
            if (r != null && r.State == State.Running) ResetSchedule(r);
            LogTo(s, L.T("Расписание сохранено: ", "Schedule saved: ") + ScheduleSummary(s), ConsolePanel);
            RebuildBackdrop();
        }

        static string ScheduleSummary(ServerInfo s)
        {
            List<string> parts = new List<string>();
            if (s.AutoStart) parts.Add(L.T("автозапуск", "auto start"));
            if (s.CrashRestart) parts.Add(L.T("перезапуск после падения", "restart after a crash"));
            if (s.AutoBackup) parts.Add(string.Format(L.T("бэкап каждые {0} ч (хранить {1})", "backup every {0} h (keep {1})"), s.BackupHours, s.BackupKeep));
            if (s.DailyRestart) parts.Add(L.T("перезапуск в ", "restart at ") + s.RestartAt);
            if (s.TimedCommand && s.CommandText.Trim().Length > 0) parts.Add(string.Format(L.T("команда каждые {0} мин", "command every {0} min"), s.CommandMinutes));
            return parts.Count == 0 ? L.T("всё выключено", "everything is off") : string.Join(", ", parts.ToArray());
        }
    }
}
