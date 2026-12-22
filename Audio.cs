using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Tembr
{
    /// <summary>Звукові пристрої Windows (через winmm).</summary>
    static class Devices
    {
        public static List<string> Inputs()
        {
            var list = new List<string>();
            int n = Native.waveInGetNumDevs();
            for (int i = 0; i < n; i++)
            {
                var c = new Native.WAVEINCAPS();
                if (Native.waveInGetDevCaps((IntPtr)i, ref c, Marshal.SizeOf(typeof(Native.WAVEINCAPS))) == 0) list.Add(c.szPname);
                else list.Add("Пристрій " + (i + 1));
            }
            return list;
        }

        public static List<string> Outputs()
        {
            var list = new List<string>();
            int n = Native.waveOutGetNumDevs();
            for (int i = 0; i < n; i++)
            {
                var c = new Native.WAVEOUTCAPS();
                if (Native.waveOutGetDevCaps((IntPtr)i, ref c, Marshal.SizeOf(typeof(Native.WAVEOUTCAPS))) == 0) list.Add(c.szPname);
                else list.Add("Пристрій " + (i + 1));
            }
            return list;
        }

        public static bool IsCable(string name) =>
            name.IndexOf("CABLE", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("VB-Audio", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Номер виходу віртуального кабелю (CABLE Input) або -1.</summary>
        public static int CableOutput()
        {
            var o = Outputs();
            for (int i = 0; i < o.Count; i++) if (o[i].IndexOf("CABLE Input", StringComparison.OrdinalIgnoreCase) >= 0) return i;
            for (int i = 0; i < o.Count; i++) if (IsCable(o[i])) return i;
            return -1;
        }

        public static int Find(List<string> names, string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            for (int i = 0; i < names.Count; i++) if (names[i] == name) return i;
            return -1;
        }
    }

    static class Hdr
    {
        public static readonly int Size = Marshal.SizeOf(typeof(Native.WAVEHDR));
        static readonly int offFlags = (int)Marshal.OffsetOf(typeof(Native.WAVEHDR), "dwFlags");
        static readonly int offRec = (int)Marshal.OffsetOf(typeof(Native.WAVEHDR), "dwBytesRecorded");

        public static IntPtr Alloc(int bytes, out IntPtr data)
        {
            data = Marshal.AllocHGlobal(bytes);
            var h = Marshal.AllocHGlobal(Size);
            var w = new Native.WAVEHDR { lpData = data, dwBufferLength = (uint)bytes };
            Marshal.StructureToPtr(w, h, false);
            return h;
        }

        public static uint Flags(IntPtr h) => (uint)Marshal.ReadInt32(h, offFlags);
        public static void SetFlags(IntPtr h, uint f) => Marshal.WriteInt32(h, offFlags, (int)f);
        public static int Recorded(IntPtr h) => Marshal.ReadInt32(h, offRec);
    }

    static class Fmt
    {
        public static Native.WAVEFORMATEX Mono16(int sr) => new Native.WAVEFORMATEX
        {
            wFormatTag = 1, nChannels = 1, nSamplesPerSec = (uint)sr, nAvgBytesPerSec = (uint)(sr * 2),
            nBlockAlign = 2, wBitsPerSample = 16, cbSize = 0
        };
    }

    /// <summary>Запис з мікрофона. Дані приходять в окремому потоці блоками фіксованого розміру.</summary>
    class WaveIn : IDisposable
    {
        IntPtr h;
        IntPtr[] hdrs, datas;
        AutoResetEvent ev;
        Thread th;
        volatile bool run;
        readonly int block;
        public Action<short[]> Data;

        public WaveIn(int device, int sr, int block, int buffers)
        {
            this.block = block;
            var fmt = Fmt.Mono16(sr);
            ev = new AutoResetEvent(false);
            int r = Native.waveInOpen(out h, (IntPtr)device, ref fmt, ev.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, Native.CALLBACK_EVENT);
            if (r != 0) throw new Exception("не вдалося відкрити мікрофон (код " + r + ")");
            hdrs = new IntPtr[buffers]; datas = new IntPtr[buffers];
            for (int i = 0; i < buffers; i++)
            {
                hdrs[i] = Hdr.Alloc(block * 2, out datas[i]);
                Native.waveInPrepareHeader(h, hdrs[i], Hdr.Size);
                Native.waveInAddBuffer(h, hdrs[i], Hdr.Size);
            }
            run = true;
            th = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Tembr audio" };
            th.Start();
            Native.waveInStart(h);
        }

        void Loop()
        {
            var buf = new short[block];
            int next = 0;
            while (run)
            {
                ev.WaitOne(50);
                while (run && (Hdr.Flags(hdrs[next]) & Native.WHDR_DONE) != 0)
                {
                    var hd = hdrs[next];
                    int n = Math.Min(block, Hdr.Recorded(hd) / 2);
                    if (n == block)
                    {
                        Marshal.Copy(datas[next], buf, 0, n);
                        try { Data?.Invoke(buf); } catch { }
                    }
                    Hdr.SetFlags(hd, Native.WHDR_PREPARED);
                    Native.waveInAddBuffer(h, hd, Hdr.Size);
                    next = (next + 1) % hdrs.Length;
                }
            }
        }

        public void Dispose()
        {
            if (h == IntPtr.Zero) return;
            run = false;
            th?.Join(500);
            Native.waveInReset(h);
            for (int i = 0; i < hdrs.Length; i++)
            {
                Native.waveInUnprepareHeader(h, hdrs[i], Hdr.Size);
                Marshal.FreeHGlobal(hdrs[i]); Marshal.FreeHGlobal(datas[i]);
            }
            Native.waveInClose(h);
            h = IntPtr.Zero;
            ev.Dispose();
        }
    }

    /// <summary>Відтворення на пристрій (віртуальний кабель або навушники).</summary>
    class WaveOut : IDisposable
    {
        IntPtr h;
        readonly IntPtr[] hdrs, datas;
        readonly bool[] used;
        readonly int block, maxQueue;
        readonly object gate = new object();
        readonly AutoResetEvent ev = new AutoResetEvent(false);

        /// <summary>Сигнал від Windows: черговий шматок звуку дограно.</summary>
        public WaitHandle Done => ev;

        public WaveOut(int device, int sr, int block, int buffers, int maxQueue, int prime)
        {
            this.block = block; this.maxQueue = maxQueue;
            var fmt = Fmt.Mono16(sr);
            int r = Native.waveOutOpen(out h, (IntPtr)device, ref fmt, ev.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, Native.CALLBACK_EVENT);
            if (r != 0) throw new Exception("не вдалося відкрити пристрій виводу (код " + r + ")");
            hdrs = new IntPtr[buffers]; datas = new IntPtr[buffers]; used = new bool[buffers];
            for (int i = 0; i < buffers; i++)
            {
                hdrs[i] = Hdr.Alloc(block * 2, out datas[i]);
                Native.waveOutPrepareHeader(h, hdrs[i], Hdr.Size);
            }
            var silence = new short[block];
            for (int i = 0; i < prime; i++) Write(silence);   // невеликий запас, щоб звук не переривався
        }

        public int Pending()
        {
            lock (gate) return PendingLocked();
        }

        int PendingLocked()
        {
            int n = 0;
            for (int i = 0; i < hdrs.Length; i++)
            {
                if (used[i] && (Hdr.Flags(hdrs[i]) & Native.WHDR_DONE) != 0) { used[i] = false; LastDone = Environment.TickCount; }
                if (used[i]) n++;
            }
            return n;
        }

        public int Block => block;

        /// <summary>Коли Windows востаннє дограла шматок звуку.</summary>
        public volatile int LastDone = Environment.TickCount;
        /// <summary>Windows відмовилась приймати звук (пристрій зник чи «завис»).</summary>
        public volatile bool Failed;

        /// <summary>Звук стоїть у черзі, але Windows його не грає вже понад 1,5 с.</summary>
        public bool Stalled
        {
            get { lock (gate) { int p = PendingLocked(); return Failed || (p > 0 && unchecked(Environment.TickCount - LastDone) > 1500); } }
        }

        public void Write(short[] data)
        {
            lock (gate)
            {
                if (h == IntPtr.Zero) return;
                if (PendingLocked() >= maxQueue) return;      // крайній випадок: черга переповнена
                for (int i = 0; i < hdrs.Length; i++)
                {
                    if (used[i]) continue;
                    Marshal.Copy(data, 0, datas[i], block);
                    Hdr.SetFlags(hdrs[i], Native.WHDR_PREPARED);
                    if (Native.waveOutWrite(h, hdrs[i], Hdr.Size) != 0) { Failed = true; return; }
                    if (!used.Any(u => u)) LastDone = Environment.TickCount;     // черга була порожня — відлік з цього моменту
                    used[i] = true;
                    return;
                }
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (h == IntPtr.Zero) return;
                Native.waveOutReset(h);
                for (int i = 0; i < hdrs.Length; i++)
                {
                    Native.waveOutUnprepareHeader(h, hdrs[i], Hdr.Size);
                    Marshal.FreeHGlobal(hdrs[i]); Marshal.FreeHGlobal(datas[i]);
                }
                Native.waveOutClose(h);
                h = IntPtr.Zero;
            }
            ev.Dispose();
        }
    }

    /// <summary>
    /// Вирівнювач між мікрофоном і виходом. Їхні годинники трохи розходяться, тож замість того, щоб
    /// викидати чи пропускати шматки звуку (це чути як клацання), він непомітно змінює швидкість
    /// на частки відсотка й тримає чергу рівною.
    /// </summary>
    class SmoothOut : IDisposable
    {
        readonly WaveOut o;
        readonly int block, target;
        readonly float[] ring = new float[48000];
        readonly short[] outBuf;
        readonly object gate = new object();
        readonly Thread th;
        volatile bool run = true;
        int tail, count;
        double frac;
        public volatile float Volume = 1;
        public int Underruns, Resets;

        // у кільці тримаємо ~2 шматки; швидкість підлаштовується максимум на 1 % (на слух непомітно)
        const double Fill = 2.0, Gain = 0.006, MaxSkew = 0.01;

        public SmoothOut(WaveOut output, int queueTarget)
        {
            o = output; block = output.Block; target = queueTarget;
            outBuf = new short[block];
            th = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Tembr output" };
            th.Start();
        }

        public int LevelMs { get { int c; lock (gate) c = count; return (c + o.Pending() * block) * 1000 / 48000; } }

        public string Stats
        {
            get { lock (gate) return "черга " + target * 10 + " мс, у запасі " + count * 1000 / 48000 + " мс, провалів " + Underruns + ", скидань " + Resets; }
        }

        public void Push(short[] s)
        {
            lock (gate)
            {
                int n = ring.Length;
                // якщо назбиралося забагато (вихід десь затнувся), одним махом повертаємо нормальну затримку
                if (count + s.Length > block * (Fill + 8))
                {
                    int keep = (int)(block * Fill);
                    tail = (tail + count - keep) % n; count = keep; Resets++;
                }
                for (int i = 0; i < s.Length; i++) ring[(tail + count + i) % n] = s[i];
                count += s.Length;
            }
        }

        void Loop()
        {
            while (run)
            {
                o.Done.WaitOne(5);          // прокидаємось, щойно Windows дограла шматок
                try { Pump(); } catch { }
            }
        }

        void Pump()
        {
            int n = ring.Length;
            int p = o.Pending();
            if (p == 0) Underruns++;
            while (run && p < target)
            {
                lock (gate)
                {
                    if (count < block * (1 + MaxSkew) + 2) return;
                    // рівняємо весь запас (кільце + те, що вже в черзі Windows), інакше при «повільному» мікрофоні черга тихо вичерпується
                    double level = count + (double)p * block, want = (Fill + target - 0.5) * block;
                    double ratio = 1 + Math.Max(-MaxSkew, Math.Min(MaxSkew, (level - want) / block * Gain));
                    float vol = Volume;
                    for (int i = 0; i < block; i++)
                    {
                        double pos = frac + i * ratio;
                        int idx = (int)pos;
                        float t = (float)(pos - idx);
                        float a = ring[(tail + idx) % n], b = ring[(tail + idx + 1) % n];
                        float v = (a + (b - a) * t) * vol;
                        outBuf[i] = (short)(v > 32767 ? 32767 : v < -32768 ? -32768 : v);
                    }
                    double adv = frac + block * ratio;
                    int used = Math.Min(count, (int)adv);
                    frac = adv - (int)adv;
                    tail = (tail + used) % n;
                    count -= used;
                }
                o.Write(outBuf);
                p++;
            }
        }

        public void Dispose()
        {
            run = false;
            th.Join(200);
        }
    }

    /// <summary>Читання WAV у моно 48 кГц і запис WAV.</summary>
    static class Wav
    {
        public static float[] Load(string path, int targetSr)
        {
            using (var fs = File.OpenRead(path)) return Load(fs, targetSr);
        }

        /// <summary>Перетворює частоту дискретизації (лінійна інтерполяція).</summary>
        public static float[] Resample(float[] mono, int sr, int targetSr)
        {
            if (sr == targetSr || sr <= 0) return mono;
            int frames = mono.Length;
            int n = (int)((long)frames * targetSr / sr);
            var res = new float[n];
            double step = sr / (double)targetSr;
            for (int i = 0; i < n; i++)
            {
                double p = i * step; int a = (int)p; float t = (float)(p - a);
                float x0 = mono[Math.Min(a, frames - 1)], x1 = mono[Math.Min(a + 1, frames - 1)];
                res[i] = x0 + (x1 - x0) * t;
            }
            return res;
        }

        public static float[] Load(Stream stream, int targetSr)
        {
            using (var br = new BinaryReader(stream))
            {
                if (new string(br.ReadChars(4)) != "RIFF") throw new Exception("це не WAV-файл");
                br.ReadInt32();
                if (new string(br.ReadChars(4)) != "WAVE") throw new Exception("це не WAV-файл");
                int fmtTag = 0, ch = 1, sr = 44100, bits = 16;
                byte[] data = null;
                while (br.BaseStream.Position + 8 <= br.BaseStream.Length)
                {
                    string id = new string(br.ReadChars(4));
                    int size = br.ReadInt32();
                    if (id == "fmt ")
                    {
                        fmtTag = br.ReadInt16(); ch = br.ReadInt16(); sr = br.ReadInt32();
                        br.ReadInt32(); br.ReadInt16(); bits = br.ReadInt16();
                        if (size > 16) br.ReadBytes(size - 16);
                        if (fmtTag == unchecked((short)0xFFFE) || fmtTag == -2) fmtTag = bits == 32 ? 3 : 1;
                    }
                    else if (id == "data") { data = br.ReadBytes(size); break; }
                    else br.ReadBytes(size + (size & 1));
                }
                if (data == null) throw new Exception("у файлі немає звуку");
                int bps = bits / 8, frames = data.Length / (bps * ch);
                var mono = new float[frames];
                for (int f = 0; f < frames; f++)
                {
                    float sum = 0;
                    for (int c = 0; c < ch; c++)
                    {
                        int o = (f * ch + c) * bps;
                        float v;
                        if (fmtTag == 3 && bits == 32) v = BitConverter.ToSingle(data, o);
                        else if (bits == 16) v = BitConverter.ToInt16(data, o) / 32768f;
                        else if (bits == 24) v = ((data[o] << 8 | data[o + 1] << 16 | data[o + 2] << 24) >> 8) / 8388608f;
                        else if (bits == 32) v = BitConverter.ToInt32(data, o) / 2147483648f;
                        else if (bits == 8) v = (data[o] - 128) / 128f;
                        else v = 0;
                        sum += v;
                    }
                    mono[f] = sum / ch;
                }
                return Resample(mono, sr, targetSr);
            }
        }
    }

    class WavWriter : IDisposable
    {
        readonly BinaryWriter w;
        int samples;
        public readonly string Path;

        public WavWriter(string path, int sr)
        {
            Path = path;
            w = new BinaryWriter(File.Create(path));
            w.Write("RIFF".ToCharArray()); w.Write(0); w.Write("WAVE".ToCharArray());
            w.Write("fmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(sr); w.Write(sr * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(0);
        }

        public void Write(short[] s)
        {
            lock (w) { foreach (var v in s) w.Write(v); samples += s.Length; }
        }

        public void Dispose()
        {
            lock (w)
            {
                w.Seek(4, SeekOrigin.Begin); w.Write(36 + samples * 2);
                w.Seek(40, SeekOrigin.Begin); w.Write(samples * 2);
                w.Close();
            }
        }
    }
}
