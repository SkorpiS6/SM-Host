// Program shortcut icon in the theme colour. The exe's own icon is compiled in and can't change, but a shortcut's (.lnk)
// icon is a link to a file: the program saves an .ico for each theme and points its own shortcuts
// on the desktop and in the Start menu at it (only the ones that lead to this exe).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace McPanel
{
    static class ShortcutIcons
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern void SHChangeNotify(int eventId, uint flags, string item1, IntPtr item2);

        static string IconFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"McServerPanel\icons"); }
        }

        public static string[] DefaultFolders()
        {
            return new string[] {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms) };
        }

        // In the background: changing the icon must not hold up the window.
        public static void UpdateAsync(ThemeKind kind)
        {
            string exe = System.Windows.Forms.Application.ExecutablePath;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Update(kind, exe, DefaultFolders()); } catch { }
            });
        }

        // Returns the number of shortcuts switched.
        public static int Update(ThemeKind kind, string exe, string[] folders)
        {
            string icon = kind == ThemeKind.Night ? exe + ",0" : EnsureIco(kind) + ",0";
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return 0;
            object shell = Activator.CreateInstance(shellType);
            int changed = 0;
            try
            {
                foreach (string folder in folders)
                {
                    if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                    string[] links;
                    try { links = Directory.GetFiles(folder, "*.lnk", SearchOption.AllDirectories); }
                    catch { continue; }
                    foreach (string lnkPath in links)
                    {
                        object lnk = null;
                        try
                        {
                            lnk = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                            Type t = lnk.GetType();
                            string target = (string)t.InvokeMember("TargetPath", BindingFlags.GetProperty, null, lnk, null);
                            if (string.IsNullOrEmpty(target) || !SamePath(target, exe)) continue;
                            string current = (string)t.InvokeMember("IconLocation", BindingFlags.GetProperty, null, lnk, null);
                            if (string.Equals(current, icon, StringComparison.OrdinalIgnoreCase)) continue;
                            t.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { icon });
                            t.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
                            SHChangeNotify(0x00002000, 0x0005, lnkPath, IntPtr.Zero);   // SHCNE_UPDATEITEM, SHCNF_PATHW
                            changed++;
                        }
                        catch { }   // the common desktop without admin rights etc. — skip
                        finally { if (lnk != null) Marshal.ReleaseComObject(lnk); }
                    }
                }
            }
            finally { Marshal.ReleaseComObject(shell); }
            if (changed > 0) SHChangeNotify(0x08000000, 0, null, IntPtr.Zero);   // SHCNE_ASSOCCHANGED: refresh icons
            return changed;
        }

        static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        // Theme .ico: 256 px as PNG, 48/32/16 px as classic bitmaps (every part of Windows reads them).
        // Each theme has its own name so the Explorer icon cache doesn't mix them up.
        public static string EnsureIco(ThemeKind kind)
        {
            string path = Path.Combine(IconFolder, "theme-" + kind.ToString().ToLowerInvariant() + "-v4.ico");
            if (File.Exists(path)) return path;
            Directory.CreateDirectory(IconFolder);
            using (Bitmap logo = Logo.Create(kind))
            {
                if (logo == null) throw new InvalidOperationException("logo");
                int[] sizes = { 256, 48, 32, 16 };
                List<byte[]> images = new List<byte[]>();
                foreach (int s in sizes)
                    using (Bitmap b = new Bitmap(s, s, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics g = Graphics.FromImage(b))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(logo, 0, 0, s, s);
                        }
                        if (s >= 256)
                            using (MemoryStream ms = new MemoryStream())
                            {
                                b.Save(ms, ImageFormat.Png);
                                images.Add(ms.ToArray());
                            }
                        else images.Add(Dib(b));
                    }
                string tmp = path + ".tmp";
                using (FileStream f = File.Create(tmp))
                using (BinaryWriter w = new BinaryWriter(f))
                {
                    w.Write((short)0);
                    w.Write((short)1);
                    w.Write((short)sizes.Length);
                    int offset = 6 + 16 * sizes.Length;
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                        w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                        w.Write((byte)0);
                        w.Write((byte)0);
                        w.Write((short)1);
                        w.Write((short)32);
                        w.Write(images[i].Length);
                        w.Write(offset);
                        offset += images[i].Length;
                    }
                    foreach (byte[] img in images) w.Write(img);
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            return path;
        }

        // Icon image in ICO-DIB format: BITMAPINFOHEADER (height ×2), BGRA pixels bottom-up, empty AND mask.
        static byte[] Dib(Bitmap b)
        {
            int w = b.Width, h = b.Height, maskRow = ((w + 31) / 32) * 4;
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter wr = new BinaryWriter(ms))
            {
                wr.Write(40); wr.Write(w); wr.Write(h * 2);
                wr.Write((short)1); wr.Write((short)32);
                wr.Write(0); wr.Write(w * h * 4 + maskRow * h);
                wr.Write(0); wr.Write(0); wr.Write(0); wr.Write(0);
                BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                byte[] px = new byte[d.Stride * h];
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                b.UnlockBits(d);
                for (int y = h - 1; y >= 0; y--) wr.Write(px, y * d.Stride, w * 4);
                wr.Write(new byte[maskRow * h]);
                return ms.ToArray();
            }
        }
    }
}
