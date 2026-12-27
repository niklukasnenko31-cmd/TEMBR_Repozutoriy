using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Tembr
{
    /// <summary>
    /// Оновлення з релізів GitHub того репозиторію, з якого зібрано програму.
    /// Завантажує лише Tembr.exe з github.com і перевіряє його SHA-256 перед заміною.
    /// </summary>
    static class Updater
    {
        public class Info
        {
            public int Build;
            public bool Beta;
            public string Tag, Url, Sha, Notes;
            public string Version => "0.1." + Build + (Beta ? " бета" : "");
        }

        public static string Repo
        {
            get
            {
                foreach (AssemblyMetadataAttribute a in Assembly.GetExecutingAssembly()
                             .GetCustomAttributes(typeof(AssemblyMetadataAttribute), false))
                    if (a.Key == "Repo" && !string.IsNullOrEmpty(a.Value) && a.Value.Contains("/")) return a.Value;
                return "";
            }
        }

        public static int Build => Assembly.GetExecutingAssembly().GetName().Version.Build;
        public static string VersionText
        {
            get { var v = Assembly.GetExecutingAssembly().GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; }
        }
        public static bool Available => Repo.Length > 0 && !Store.IsPackaged;     // версію з магазину оновлює магазин

        static void Tls()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
        }

        static string Get(string url)
        {
            using (var wc = new WebClient())
            {
                wc.Encoding = Encoding.UTF8;
                wc.Headers[HttpRequestHeader.UserAgent] = "Tembr-Updater";
                wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                return wc.DownloadString(url);
            }
        }

        /// <summary>
        /// Блокує потік: викликати не з вікна, а у фоні.
        /// beta = true — шукає найновішу збірку серед усіх, разом із бета-версіями (для розробників і тестерів).
        /// </summary>
        public static Info Check(bool beta = false)
        {
            if (!Available) return null;
            Tls();
            var js = new JavaScriptSerializer();
            if (!beta)
                return Parse(js.DeserializeObject(Get("https://api.github.com/repos/" + Repo + "/releases/latest")) as Dictionary<string, object>);
            Info best = null;
            var list = js.DeserializeObject(Get("https://api.github.com/repos/" + Repo + "/releases?per_page=20")) as object[];
            if (list != null)
                foreach (var o in list)
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null || (d.ContainsKey("draft") && d["draft"] is bool dr && dr)) continue;
                    var i = Parse(d);
                    if (i != null && (best == null || i.Build > best.Build)) best = i;
                }
            return best;
        }

        static Info Parse(Dictionary<string, object> d)
        {
            if (d == null) return null;
            var info = new Info
            {
                Tag = d.ContainsKey("tag_name") ? d["tag_name"] as string : "",
                Notes = d.ContainsKey("body") ? d["body"] as string : "",
                Beta = d.ContainsKey("prerelease") && d["prerelease"] is bool pr && pr
            };
            info.Build = ParseBuild(info.Tag);
            var assets = d.ContainsKey("assets") ? d["assets"] as object[] : null;
            if (assets != null)
                foreach (var a0 in assets)
                {
                    var a = a0 as Dictionary<string, object>;
                    if (a == null || (a["name"] as string) != "Tembr.exe") continue;
                    info.Url = a["browser_download_url"] as string;
                    object dg;
                    if (a.TryGetValue("digest", out dg) && dg is string ds && ds.StartsWith("sha256:")) info.Sha = ds.Substring(7);
                }
            if (info.Sha == null && info.Notes != null)
            {
                var m = Regex.Match(info.Notes, "SHA-256:\\s*([0-9A-Fa-f]{64})");
                if (m.Success) info.Sha = m.Groups[1].Value;
            }
            if (info.Url == null || !info.Url.StartsWith("https://github.com/")) return null;
            return info;
        }

        static int ParseBuild(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return 0;
            var m = Regex.Match(tag, "(\\d+)\\s*$");
            int n;
            return m.Success && int.TryParse(m.Groups[1].Value, out n) ? n : 0;
        }

        /// <summary>Завантажує нову версію поруч із програмою й перевіряє контрольну суму.</summary>
        public static string Download(Info info, Action<int> progress)
        {
            if (string.IsNullOrEmpty(info.Sha)) throw new Exception("у релізі немає контрольної суми SHA-256");
            Tls();
            string tmp = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "Tembr.update.tmp");
            var req = (HttpWebRequest)WebRequest.Create(info.Url);
            req.UserAgent = "Tembr-Updater";
            req.AllowAutoRedirect = true;
            using (var resp = req.GetResponse())
            using (var s = resp.GetResponseStream())
            using (var f = File.Create(tmp))
            {
                long total = resp.ContentLength, got = 0;
                var buf = new byte[81920];
                int n, lastP = -1;
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    f.Write(buf, 0, n);
                    got += n;
                    if (total > 0)
                    {
                        int p = (int)(got * 100 / total);
                        if (p != lastP) { lastP = p; progress(p); }
                    }
                }
            }
            string hash;
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(tmp))
                hash = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "");
            if (!string.Equals(hash, info.Sha, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(tmp); } catch { }
                throw new Exception("контрольна сума не збігається, файл відхилено");
            }
            return tmp;
        }

        /// <summary>Підміняє файл програми новим і запускає його. Старий процес після цього треба закрити.</summary>
        public static void Apply(string tmp)
        {
            string exe = Application.ExecutablePath, old = exe + ".old";
            try { if (File.Exists(old)) File.Delete(old); } catch { }
            File.Move(exe, old);                     // запущений файл можна перейменувати
            try
            {
                File.Copy(tmp, exe, true);
                File.Delete(tmp);
            }
            catch
            {
                try { File.Move(old, exe); } catch { }
                throw;
            }
            Process.Start(exe, "--handover --updated");
        }

        /// <summary>Прибирає старий файл після оновлення.</summary>
        public static void Cleanup()
        {
            string old = Application.ExecutablePath + ".old";
            string tmp = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "Tembr.update.tmp");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                for (int i = 0; i < 10; i++)
                {
                    try
                    {
                        if (File.Exists(tmp)) File.Delete(tmp);
                        if (!File.Exists(old)) return;
                        File.Delete(old);
                        return;
                    }
                    catch { Thread.Sleep(1000); }
                }
            });
        }
    }

    /// <summary>Встановлення в папку користувача з ярликами. Без прав адміністратора.</summary>
    static class Installer
    {
        public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Tembr");
        public static string Exe => Path.Combine(Dir, "Tembr.exe");
        static string DesktopLnk => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Тембр.lnk");
        static string StartLnk => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Тембр.lnk");

        public static bool IsInstalled =>
            string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(Exe), StringComparison.OrdinalIgnoreCase);

        public static bool InstalledElsewhere => !IsInstalled && File.Exists(Exe);

        public static void Install()
        {
            Directory.CreateDirectory(Dir);
            File.Copy(Application.ExecutablePath, Exe, true);
            Shortcut(DesktopLnk, Exe);
            Shortcut(StartLnk, Exe);
            if (Settings.Autostart) Settings.SetAutostartPath(Exe);
            Process.Start(Exe, "--handover --installed");
        }

        public static void Uninstall()
        {
            try { if (File.Exists(DesktopLnk)) File.Delete(DesktopLnk); } catch { }
            try { if (File.Exists(StartLnk)) File.Delete(StartLnk); } catch { }
            Settings.Autostart = false;
            // налаштування прибираємо, але ключ власника й список виданих ключів лишаємо: їх не відновити
            try
            {
                if (Directory.Exists(Settings.FolderPath))
                    foreach (var f in Directory.GetFiles(Settings.FolderPath))
                    {
                        string n = Path.GetFileName(f);
                        if (n == "owner-private.key" || n == "issued-keys.txt") continue;
                        File.Delete(f);
                    }
            }
            catch { }
            // Запущений файл сам себе видалити не може. Раніше це робив прихований командний рядок,
            // але антивіруси вважають такий прийом ознакою вірусу. Тому просто показуємо папку — її можна видалити вручну.
            if (IsInstalled)
            {
                try { foreach (var f in Directory.GetFiles(Dir)) if (!string.Equals(f, Exe, StringComparison.OrdinalIgnoreCase)) File.Delete(f); } catch { }
                try { Process.Start("explorer.exe", "/select,\"" + Dir + "\""); } catch { }
            }
        }

        public static void DesktopShortcut() => Shortcut(DesktopLnk, Application.ExecutablePath);

        // Ярлик — через стандартний системний ShellLink (як у звичайних інсталяторах), а не через WScript.Shell,
        // який антивіруси пов'язують зі шкідливими скриптами.
        static void Shortcut(string lnkPath, string target)
        {
            var link = (IShellLinkW)new CShellLink();
            link.SetPath(target);
            link.SetWorkingDirectory(Path.GetDirectoryName(target));
            link.SetIconLocation(target, 0);
            link.SetDescription("Змінювач голосу для ігор і програм");
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Save(lnkPath, false);
            Marshal.ReleaseComObject(link);
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class CShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
            void Resolve(IntPtr hwnd, uint fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }
    }
}
