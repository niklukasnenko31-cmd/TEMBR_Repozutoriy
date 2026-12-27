using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Tembr
{
    /// <summary>
    /// Версія з Microsoft Store (пакет MSIX). Там програму підписує й оновлює сам магазин,
    /// тому власні оновлення, встановлення й автозапуск через реєстр вимикаються.
    /// </summary>
    static class Store
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetCurrentPackageFullName(ref int length, StringBuilder name);

        static int state;       // 0 — ще не перевіряли, 1 — з магазину, 2 — звичайний exe

        /// <summary>Програму запущено як пакет із Microsoft Store.</summary>
        public static bool IsPackaged
        {
            get
            {
                if (state == 0)
                {
                    try
                    {
                        int len = 0;
                        int r = GetCurrentPackageFullName(ref len, null);
                        state = r == 122 || r == 0 ? 1 : 2;      // 122 — «замалий буфер»: пакет є; 15700 — пакета немає
                    }
                    catch { state = 2; }                          // старі Windows без цієї функції
                }
                return state == 1;
            }
        }

        /// <summary>
        /// Схоже, що Windows запустила нас при вході в систему (автозапуск магазину не передає параметрів):
        /// провідник цього користувача стартував менше двох хвилин тому.
        /// </summary>
        public static bool StartedAtLogon()
        {
            try
            {
                int sid = Process.GetCurrentProcess().SessionId;
                DateTime first = DateTime.MaxValue;
                foreach (var p in Process.GetProcessesByName("explorer"))
                    using (p)
                    {
                        try { if (p.SessionId == sid && p.StartTime < first) first = p.StartTime; } catch { }
                    }
                return first != DateTime.MaxValue && (DateTime.Now - first).TotalSeconds < 120;
            }
            catch { return false; }
        }

        /// <summary>Параметри Windows → Програми → Автозавантаження.</summary>
        public static void OpenStartupSettings()
        {
            try { Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true }); } catch { }
        }
    }
}
