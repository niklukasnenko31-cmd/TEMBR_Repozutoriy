using System;
using System.IO;
using System.Threading;
using Microsoft.Win32;

namespace Tembr
{
    /// <summary>
    /// Windows 11 вважає кожну нову збірку (інший файл без цифрового підпису) новою програмою
    /// і ховає її значок під стрілку «^» біля годинника. Тут ми запам'ятовуємо, що значок був на виду,
    /// і після оновлення повертаємо його на те саме місце.
    /// </summary>
    static class TrayPin
    {
        const string Root = @"Control Panel\NotifyIconSettings";

        static string Expand(string p)
        {
            if (string.IsNullOrEmpty(p) || p[0] != '{') return p ?? "";
            int end = p.IndexOf('}');
            if (end < 0) return p;
            string guid = p.Substring(1, end - 1).ToUpperInvariant(), rest = p.Substring(end + 1).TrimStart('\\');
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), dir = null;
            switch (guid)
            {
                case "F1B32785-6FBA-4FCF-9D55-7B8E7F157091": dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); break;
                case "374DE290-123F-4565-9164-39C4925E467B": dir = Path.Combine(home, "Downloads"); break;
                case "B4BFCC3A-DB2C-424C-B029-7FE99A87C641": dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); break;
                case "FDD39AD0-238F-46AF-ADB4-6C85480369C7": dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); break;
                case "905E63B6-C1BF-494E-B29C-65B732D3D21A": dir = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); break;
                case "7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E": dir = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86); break;
            }
            return dir == null ? rest : Path.Combine(dir, rest);
        }

        static bool IsOurs(string value, string exe)
        {
            string v = Expand(value);
            if (v.Length == 0) return false;
            if (string.Equals(v, exe, StringComparison.OrdinalIgnoreCase)) return true;
            // невідома папка: порівнюємо хоча б хвіст шляху
            return !Path.IsPathRooted(v) && exe.EndsWith("\\" + v, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Чи треба тримати значок на виду: так, якщо він уже був на виду або програма запущена вперше.</summary>
        static bool ShouldPin(string exe)
        {
            using (var root = Registry.CurrentUser.OpenSubKey(Root))
            {
                if (root == null) return false;           // не Windows 11 — нічого не чіпаємо
                bool any = false;
                foreach (var n in root.GetSubKeyNames())
                    using (var k = root.OpenSubKey(n))
                    {
                        if (k == null || !IsOurs(k.GetValue("ExecutablePath") as string, exe)) continue;
                        any = true;
                        if (k.GetValue("IsPromoted") is int p && p == 1) return true;
                    }
                return !any;
            }
        }

        static void Promote(string exe)
        {
            using (var root = Registry.CurrentUser.OpenSubKey(Root))
            {
                if (root == null) return;
                foreach (var n in root.GetSubKeyNames())
                {
                    using (var r = root.OpenSubKey(n))
                        if (r == null || !IsOurs(r.GetValue("ExecutablePath") as string, exe) || (r.GetValue("IsPromoted") is int p && p == 1)) continue;
                    using (var w = Registry.CurrentUser.OpenSubKey(Root + "\\" + n, true))
                        w?.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                }
            }
        }

        /// <summary>Викликати до появи значка біля годинника.</summary>
        public static void Start()
        {
            try
            {
                string exe = Path.GetFullPath(System.Windows.Forms.Application.ExecutablePath);
                if (!ShouldPin(exe)) return;
                // Windows записує новий значок у реєстр не одразу, тож кілька разів перевіряємо протягом пів хвилини
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    for (int i = 0; i < 15; i++)
                    {
                        Thread.Sleep(2000);
                        try { Promote(exe); } catch { }
                    }
                });
            }
            catch { }
        }
    }
}
