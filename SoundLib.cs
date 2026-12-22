using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Tembr
{
    /// <summary>Вбудовані звуки Тембру (власні, синтезовані): архів sounds.zip усередині програми.</summary>
    static class SoundLib
    {
        static ZipArchive pack;
        static bool tried;
        static readonly Dictionary<string, Image> pictures = new Dictionary<string, Image>();
        static readonly object gate = new object();

        static ZipArchive Pack()
        {
            lock (gate)
            {
                if (!tried)
                {
                    tried = true;
                    try
                    {
                        var s = typeof(SoundLib).Assembly.GetManifestResourceStream("sounds.zip");
                        if (s != null) pack = new ZipArchive(s, ZipArchiveMode.Read);
                    }
                    catch { pack = null; }
                }
                return pack;
            }
        }

        static byte[] Read(string name)
        {
            lock (gate)
            {
                var e = Pack()?.GetEntry(name);
                if (e == null) return null;
                using (var es = e.Open())
                using (var ms = new MemoryStream())
                {
                    es.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }

        /// <summary>Список вбудованих звуків: id|назва|категорія|pro.</summary>
        public static List<Sound> List()
        {
            var list = new List<Sound>();
            var idx = Read("index.txt");
            if (idx == null) return list;
            foreach (var line in Encoding.UTF8.GetString(idx).Split('\n'))
            {
                var p = line.Trim().TrimStart('\uFEFF').Split('|');
                if (p.Length < 4) continue;
                list.Add(new Sound { Name = p[1], Path = "builtin:" + p[0], Builtin = p[0], Cat = p[2], Pro = p[3] == "1" });
            }
            return list;
        }

        public static float[] Data(string id)
        {
            var b = Read(id + ".wav");
            if (b == null) throw new Exception("вбудований звук не знайдено");
            return Wav.Load(new MemoryStream(b), Engine.SR);
        }

        public static Image Picture(string id)
        {
            lock (gate)
            {
                Image img;
                if (pictures.TryGetValue(id, out img)) return img;
            }
            Image res = null;
            try
            {
                var b = Read(id + ".jpg");
                if (b != null) using (var ms = new MemoryStream(b)) using (var bmp = new Bitmap(ms)) res = new Bitmap(bmp);
            }
            catch { res = null; }
            lock (gate) pictures[id] = res;
            return res;
        }
    }
}
