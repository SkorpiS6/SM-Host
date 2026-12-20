// "Schedule and automation" window of one server: autostart, restart after a crash, auto backups,
// daily restart, timed command. Values are written to ServerInfo; all of it runs in Runs.cs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace McPanel
{
    class ScheduleDialog : Form, IBackdropHost
    {
        static int S(float v) { return Theme.S(v); }

        readonly ServerInfo server;
        readonly List<Rectangle> cards = new List<Rectangle>();
        Bitmap backdrop;
        readonly NeonCheck autoStart, crashRestart, autoBackup, dailyRestart, timedCommand;
        readonly NeonSlider backupHours, backupKeep, commandMinutes;
        readonly NeonTextBox restartAt, commandText;

        public ScheduleDialog(ServerInfo s)
        {
            server = s;
            AutoScaleMode = AutoScaleMode.None;
            Text = L.T("Расписание — ", "Schedule — ") + s.Name;
            Font = Theme.Ui;
            BackColor = Theme.DialogBack;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.CenterParent;
            int w = S(720);

            GlowLabel note = new GlowLabel();
            note.Wrap = true;
            note.ForeColor = Theme.TextDim;
            note.Text = L.T("Задачи выполняются, пока открыта программа. Несколько серверов могут работать одновременно — у каждого своё расписание.",
                "Tasks run while the program is open. Several servers can run at once — each has its own schedule.");
            note.Bounds = new Rectangle(S(20), S(12), w - S(40), S(44));
            Controls.Add(note);

            int y = S(62);
            autoStart = Check(L.T("Запускать вместе с программой", "Start together with the program"), s.AutoStart, y);
            Hint(L.T("Сервер включится сам, как только вы откроете SM Host.", "The server starts by itself as soon as you open SM Host."), y);
            y = Card(y, S(66));

            crashRestart = Check(L.T("Перезапускать после падения", "Restart after a crash"), s.CrashRestart, y);
            Hint(L.T("Через 5 секунд. Если упал 3 раза за 10 минут — больше не пытается и ждёт вас.", "After 5 seconds. If it crashes 3 times in 10 minutes, it stops trying and waits for you."), y);
            y = Card(y, S(66));

            autoBackup = Check(L.T("Автобэкап мира", "Auto backup of the world"), s.AutoBackup, y);
            Hint(L.T("Копия делается на ходу, игроков не выкидывает. Старые автокопии удаляются сами.", "Made on the fly without kicking players. Old auto backups are deleted automatically."), y);
            Label(L.T("Каждые", "Every"), S(36), y + S(70));
            backupHours = Slider(1, 24, s.BackupHours, L.T(" ч", " h"), S(120), y + S(66), S(230));
            Label(L.T("Хранить", "Keep"), S(380), y + S(70));
            backupKeep = Slider(1, 50, s.BackupKeep, L.T(" шт.", ""), S(460), y + S(66), S(230));
            y = Card(y, S(110));

            dailyRestart = Check(L.T("Перезапуск каждый день в", "Restart every day at"), s.DailyRestart, y);
            restartAt = new NeonTextBox();
            restartAt.Text = s.RestartAt;
            restartAt.Placeholder = "04:00";
            restartAt.Bounds = new Rectangle(S(330), y + S(8), S(96), S(34));
            Controls.Add(restartAt);
            Hint(L.T("Игроков предупредят в чате за 5 минут, за минуту и за 10 секунд.", "Players are warned in chat 5 minutes, 1 minute and 10 seconds before."), y);
            y = Card(y, S(66));

            timedCommand = Check(L.T("Команда по таймеру", "Timed command"), s.TimedCommand, y);
            Hint(L.T("Например, напоминание в чат: say Заходите в наш Discord!", "For example, a chat reminder: say Join our Discord!"), y);
            Label(L.T("Каждые", "Every"), S(36), y + S(70));
            commandMinutes = Slider(1, 180, s.CommandMinutes, L.T(" мин", " min"), S(120), y + S(66), S(230));
            commandText = new NeonTextBox();
            commandText.Font = Theme.Mono;
            commandText.Text = s.CommandText;
            commandText.Placeholder = "say ...";
            commandText.Bounds = new Rectangle(S(380), y + S(68), w - S(380) - S(34), S(34));
            Controls.Add(commandText);
            y = Card(y, S(110));

            ClientSize = new Size(w, y + S(66));
            NeonButton save = new NeonButton(L.T("Сохранить", "Save"), Glyph.None);
            save.Primary = true;
            save.Bounds = new Rectangle(w - S(15) - S(170), y + S(8), S(170), S(44));
            save.Click += delegate { Save(); };
            NeonButton cancel = new NeonButton(L.T("Отмена", "Cancel"), Glyph.None);
            cancel.Bounds = new Rectangle(save.Left - S(8) - S(130), y + S(8), S(130), S(44));
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(save);
            Controls.Add(cancel);
            KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
        }

        NeonCheck Check(string text, bool on, int y)
        {
            NeonCheck c = new NeonCheck(text);
            c.Font = Theme.UiBold;
            c.Checked = on;
            c.Bounds = new Rectangle(S(32), y + S(10), S(290), S(30));
            Controls.Add(c);
            return c;
        }

        void Hint(string text, int y)
        {
            GlowLabel h = new GlowLabel();
            h.Font = Theme.Small;
            h.ForeColor = Theme.Muted;
            h.Text = text;
            h.Bounds = new Rectangle(S(66), y + S(40), S(720) - S(66) - S(30), S(20));
            Controls.Add(h);
        }

        void Label(string text, int x, int y)
        {
            GlowLabel l = new GlowLabel();
            l.Text = text;
            l.Bounds = new Rectangle(x + S(30), y, S(80), S(26));
            Controls.Add(l);
        }

        NeonSlider Slider(int min, int max, int value, string suffix, int x, int y, int width)
        {
            NeonSlider sl = new NeonSlider(min, max, value);
            sl.Suffix = suffix;
            sl.Bounds = new Rectangle(x + S(30), y, width - S(30), S(36));
            Controls.Add(sl);
            return sl;
        }

        int Card(int y, int h)
        {
            cards.Add(new Rectangle(S(16), y, S(720) - S(32), h));
            return y + h + S(10);
        }

        public Bitmap Backdrop
        {
            get
            {
                if (backdrop == null || backdrop.Size != ClientSize) Rebuild();
                return backdrop;
            }
        }

        void Rebuild()
        {
            Bitmap b = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height), System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(BackColor);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                foreach (Rectangle r in cards)
                    using (GraphicsPath p = Theme.Round(r, 10 * Theme.Scale))
                    {
                        using (SolidBrush fill = new SolidBrush(Color.FromArgb(170, Theme.Field))) g.FillPath(fill, p);
                        Theme.GlowBorder(g, p, Color.FromArgb(110, Theme.FieldBorder), false);
                    }
            }
            Bitmap old = backdrop;
            backdrop = b;
            if (old != null) old.Dispose();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.DrawImageUnscaled(Backdrop, 0, 0); }

        void Save()
        {
            TimeSpan t;
            string at = restartAt.Text.Trim();
            if (dailyRestart.Checked && !TryTime(at, out t))
            {
                MessageBox.Show(this, L.T("Время перезапуска — в виде ЧЧ:ММ, например 04:00.", "Restart time must look like HH:MM, for example 04:00."), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                restartAt.Focus();
                return;
            }
            if (timedCommand.Checked && commandText.Text.Trim().Length == 0)
            {
                MessageBox.Show(this, L.T("Впишите команду, которую нужно отправлять.", "Enter the command to send."), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                commandText.Focus();
                return;
            }
            server.AutoStart = autoStart.Checked;
            server.CrashRestart = crashRestart.Checked;
            server.AutoBackup = autoBackup.Checked;
            server.BackupHours = backupHours.Value;
            server.BackupKeep = backupKeep.Value;
            server.DailyRestart = dailyRestart.Checked;
            if (TryTime(at, out t)) server.RestartAt = string.Format("{0:00}:{1:00}", t.Hours, t.Minutes);
            server.TimedCommand = timedCommand.Checked;
            server.CommandMinutes = commandMinutes.Value;
            server.CommandText = commandText.Text.Trim();
            DialogResult = DialogResult.OK;
        }

        static bool TryTime(string text, out TimeSpan t)
        {
            t = TimeSpan.Zero;
            string[] p = (text ?? "").Trim().Replace('.', ':').Split(':');
            int h, m;
            if (p.Length != 2 || !int.TryParse(p[0], out h) || !int.TryParse(p[1], out m) || h < 0 || h > 23 || m < 0 || m > 59) return false;
            t = new TimeSpan(h, m, 0);
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && backdrop != null) backdrop.Dispose();
            base.Dispose(disposing);
        }
    }
}
