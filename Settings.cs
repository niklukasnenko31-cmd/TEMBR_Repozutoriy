using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace Tembr
{
    /// <summary>Налаштування програми. Зберігаються лише в папці %AppData%\Tembr.</summary>
    class Settings
    {
        public bool On = true;                 // ефекти голосу
        public string VoiceName = "Чистий мікрофон";
        public string Favorites = "";          // назви через «|»
        public string VoiceKeys = "";          // «назва=клавіша» через «|»
        // Пристрої (порожньо — за замовчуванням)
        public string InputDevice = "";
        public string OutputDevice = "";       // віртуальний кабель
        public string MonitorDevice = "";
        public bool Monitor = false;
        public bool CableAsked = false;
        public string LicenseKey = "";       // ключ доступу (розробник, тестер, Pro)        // уже пропонували встановити VB-Cable           // чути себе в навушниках
        // Чистий звук
        public int InGain = 100, OutGain = 100;
        public int GateDb = -60;               // −60 — вимкнено
        public int Denoise = 0;
        public bool Limiter = true;
        public bool LowLatency = false;
        public bool PreviewFree = false;       // розробнику: дивитися як без Pro
        public int SoundClick = 0;             // повторний клік по звуку, що грає: 0 — зупиняє, 1 — заново, 2 — накладає
        public bool SoundSolo = false;         // новий звук зупиняє попередні
        public int OutBufferMs = 80;           // запас звуку на виході: більше — без хрипіння, менше — менша затримка
        // Натисни й говори
        public bool PushToTalk = false;
        public int PttKey = 0;                 // код клавіші
        // Гарячі клавіші: (модифікатори << 16) | клавіша. Alt = 1, Ctrl = 2, Shift = 4, Win = 8
        public bool Hotkey = true;
        public int HkToggle = (3 << 16) | 0x56;   // Ctrl + Alt + V
        public int HkNext = (3 << 16) | 0x27;     // Ctrl + Alt + →
        public int HkPrev = (3 << 16) | 0x25;     // Ctrl + Alt + ←
        public int HkMute = (3 << 16) | 0x4D;     // Ctrl + Alt + M
        public int HkWindow = (3 << 16) | 0x48;   // Ctrl + Alt + H
        public int HkRecord = (3 << 16) | 0x52;   // Ctrl + Alt + R
        public int HkStopSounds = (3 << 16) | 0x08; // Ctrl + Alt + Backspace
        public bool HkVoiceNumbers = true;        // Ctrl + Alt + 1…9 — голоси за номером
        // Інше
        public int SoundVolume = 80;
        public bool Beta = true;              // розробники й тестери отримують бета-версії
        public bool AutoUpdate = true, AutoInstall = true, ShowOnStart = true, FirstRun = true;

        public event Action Changed;
        public void Notify() { var c = Changed; if (c != null) c(); }

        public static string FolderPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tembr");
        static string FilePath => Path.Combine(FolderPath, "settings.ini");
        static string VoicesPath => Path.Combine(FolderPath, "voices.txt");
        static string SoundsPath => Path.Combine(FolderPath, "sounds.txt");
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        static FieldInfo[] Fields => typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance);

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1);
                }
                foreach (var f in Fields)
                {
                    string v;
                    if (!d.TryGetValue(f.Name, out v)) continue;
                    if (f.FieldType == typeof(bool)) { bool b; if (bool.TryParse(v.Trim(), out b)) f.SetValue(s, b); }
                    else if (f.FieldType == typeof(int)) { int n; if (int.TryParse(v.Trim(), out n)) f.SetValue(s, n); }
                    else if (f.FieldType == typeof(string)) f.SetValue(s, v);
                }
                s.FirstRun = false;
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(FolderPath);
                var lines = new List<string>();
                foreach (var f in Fields)
                    if (f.Name != "FirstRun") lines.Add(f.Name + "=" + Convert.ToString(f.GetValue(this), System.Globalization.CultureInfo.InvariantCulture));
                File.WriteAllLines(FilePath, lines);
            }
            catch { }
        }

        // ---- власні голоси ----
        public static List<Voice> LoadVoices()
        {
            var list = new List<Voice>();
            try { if (File.Exists(VoicesPath)) foreach (var l in File.ReadAllLines(VoicesPath)) if (l.Trim().Length > 0) list.Add(Voice.Parse(l)); }
            catch { }
            return list;
        }

        public static void SaveVoices(IEnumerable<Voice> voices)
        {
            try
            {
                Directory.CreateDirectory(FolderPath);
                var lines = new List<string>();
                foreach (var v in voices) if (!v.Builtin) lines.Add(v.Serialize());
                File.WriteAllLines(VoicesPath, lines);
            }
            catch { }
        }

        // ---- саундборд ----
        public static List<Sound> LoadSounds()
        {
            var list = new List<Sound>();
            try
            {
                if (File.Exists(SoundsPath))
                    foreach (var l in File.ReadAllLines(SoundsPath))
                    {
                        var p = l.Split('|');
                        if (p.Length < 2) continue;
                        int hk = 0, vol = 100;
                        if (p.Length > 2) int.TryParse(p[2], out hk);
                        if (p.Length > 3) int.TryParse(p[3], out vol);
                        list.Add(new Sound
                        {
                            Name = p[0], Path = p[1], Hotkey = hk, Volume = vol,
                            Loop = p.Length > 4 && p[4] == "1", Favorite = p.Length > 5 && p[5] == "1", Image = p.Length > 6 ? p[6] : "",
                            Cat = p.Length > 7 && p[7].Length > 0 ? p[7] : "Мої"
                        });
                    }
            }
            catch { }
            return list;
        }

        public static void SaveSounds(IEnumerable<Sound> sounds)
        {
            try
            {
                Directory.CreateDirectory(FolderPath);
                var lines = new List<string>();
                foreach (var s in sounds)
                    lines.Add(s.Name.Replace("|", "/") + "|" + s.Path + "|" + s.Hotkey + "|" + s.Volume + "|" + (s.Loop ? 1 : 0) + "|" + (s.Favorite ? 1 : 0) + "|" + (s.Image ?? "") + "|" + (s.Cat ?? "Мої").Replace("|", "/"));
                File.WriteAllLines(SoundsPath, lines);
            }
            catch { }
        }

        public static void SetAutostartPath(string exe)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                    if (k != null) k.SetValue("Tembr", "\"" + exe + "\" --tray");
            }
            catch { }
        }

        public static bool Autostart
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Tembr") != null; }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                    {
                        if (k == null) return;
                        if (value) k.SetValue("Tembr", "\"" + System.Windows.Forms.Application.ExecutablePath + "\" --tray");
                        else k.DeleteValue("Tembr", false);
                    }
                }
                catch { }
            }
        }
    }

    class Sound
    {
        public string Name, Path;
        public int Hotkey, Volume = 100;
        public bool Loop, Favorite;
        public string Image = "";    // своя картинка (шлях до файлу); порожньо — автоматична
        public string Builtin;       // id вбудованого звуку, null — ваш файл
        public string Cat = "Мої";
        public bool Pro;
        public float[] Data;         // завантажується за потреби
        public bool IsMine => Builtin == null;
    }
}
