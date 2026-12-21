using System;
using System.Collections.Generic;
using System.IO;

namespace Tembr
{
    /// <summary>Журнал подій для тестерів: %AppData%\Tembr\log.txt (старий — log.old.txt).</summary>
    static class Log
    {
        static readonly object gate = new object();
        public static string FilePath => Path.Combine(Settings.FolderPath, "log.txt");

        public static void W(string text)
        {
            try
            {
                lock (gate)
                {
                    Directory.CreateDirectory(Settings.FolderPath);
                    var fi = new FileInfo(FilePath);
                    if (fi.Exists && fi.Length > 512 * 1024)
                    {
                        string old = Path.Combine(Settings.FolderPath, "log.old.txt");
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(FilePath, old);
                    }
                    File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + text + Environment.NewLine);
                }
            }
            catch { }
        }

        /// <summary>Останні рядки журналу.</summary>
        public static string Tail(int lines)
        {
            try
            {
                lock (gate)
                {
                    if (!File.Exists(FilePath)) return "(журнал порожній)";
                    var all = File.ReadAllLines(FilePath);
                    var list = new List<string>();
                    for (int i = Math.Max(0, all.Length - lines); i < all.Length; i++) list.Add(all[i]);
                    return string.Join(Environment.NewLine, list);
                }
            }
            catch (Exception ex) { return "(не вдалося прочитати журнал: " + ex.Message + ")"; }
        }
    }
}
