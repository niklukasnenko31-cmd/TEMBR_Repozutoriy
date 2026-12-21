using System;
using System.IO;

namespace Tembr
{
    /// <summary>Мікрофон → обробка → віртуальний мікрофон (і навушники, і запис).</summary>
    class AudioHost : IDisposable
    {
        public readonly Engine E = new Engine();
        WaveIn input;
        WaveOut cable, monitor;
        SmoothOut cableS, monitorS;
        WavWriter rec;
        short[] outBuf = new short[0];
        readonly object gate = new object();
        public string Error = "", InputName = "", OutputName = "", MonitorName = "";
        public bool Running, CableFound;
        public volatile bool PttDown;
        public bool PttEnabled;
        public float MonitorVol = 1;
        public string RecordingPath => rec?.Path;
        public bool Recording => rec != null;

        public int LatencyMs { get { var c = cableS; return c == null ? 0 : c.LevelMs; } }
        public int Underruns { get { var c = cableS; return c == null ? 0 : c.Underruns; } }

        public string OutStats { get { var c = cableS; return c == null ? "—" : c.Stats; } }

        public const int Block = 480;    // 10 мс при 48 кГц

        bool timerRes;

        public void Start(Settings S)
        {
            Stop();
            Error = "";
            if (!timerRes) { Native.timeBeginPeriod(1); timerRes = true; }    // точніший таймер Windows для рівного звуку
            try
            {
                var ins = Devices.Inputs();
                var outs = Devices.Outputs();
                int inDev = Devices.Find(ins, S.InputDevice);
                if (inDev < 0)
                {
                    // за замовчуванням — перший справжній мікрофон, не віртуальний кабель
                    for (int i = 0; i < ins.Count; i++) if (!Devices.IsCable(ins[i])) { inDev = i; break; }
                }
                InputName = inDev >= 0 ? ins[inDev] : "мікрофон за замовчуванням";

                int outDev = Devices.Find(outs, S.OutputDevice);
                if (outDev < 0) outDev = Devices.CableOutput();
                CableFound = outDev >= 0 && Devices.IsCable(outs[outDev]);
                OutputName = outDev >= 0 ? outs[outDev] : "";

                int q = Math.Max(3, Math.Min(15, S.OutBufferMs / 10));     // скільки шматків по 10 мс тримати в черзі виходу
                lock (gate)
                {
                    if (outDev >= 0) { cable = new WaveOut(outDev, Engine.SR, Block, 32, q + 8, q); cableS = new SmoothOut(cable, q); }
                    if (S.Monitor)
                    {
                        int mon = Devices.Find(outs, S.MonitorDevice);
                        if (mon < 0) for (int i = 0; i < outs.Count; i++) if (!Devices.IsCable(outs[i])) { mon = i; break; }
                        MonitorName = mon >= 0 ? outs[mon] : "";
                        monitor = new WaveOut(mon, Engine.SR, Block, 32, q + 8, q);
                        monitorS = new SmoothOut(monitor, q);
                    }
                }
                input = new WaveIn(inDev, Engine.SR, Block, 8);
                input.Data = OnData;
                Running = true;
                StartedAt = LastData = LastSound = Environment.TickCount;
                Log.W("Звук запущено: мікрофон «" + InputName + "», вихід «" + OutputName + "», запас " + q * 10 + " мс");
                if (!CableFound) Error = "Віртуальний кабель VB-Audio не знайдено. Голос чутно лише в навушниках (якщо ввімкнено прослуховування).";
            }
            catch (Exception ex)
            {
                Error = "Помилка звуку: " + ex.Message;
                Log.W(Error);
                Stop();
            }
        }

        public volatile int LastData;          // Environment.TickCount останнього шматка з мікрофона
        public int StartedAt, Restarts;

        public volatile int LastSound;         // коли з мікрофона востаннє прийшов не нульовий звук

        /// <summary>Вихід у віртуальний мікрофон «завис».</summary>
        public bool OutputStalled { get { var c = cable; return c != null && c.Stalled; } }

        void OnData(short[] inp)
        {
            LastData = Environment.TickCount;
            for (int i = 0; i < inp.Length; i += 8) if (inp[i] != 0) { LastSound = LastData; break; }
            if (outBuf.Length != inp.Length) outBuf = new short[inp.Length];
            E.Process(inp, outBuf, !PttEnabled || PttDown);
            lock (gate)
            {
                cableS?.Push(outBuf);
                if (monitorS != null) { monitorS.Volume = MonitorVol; monitorS.Push(outBuf); }
                rec?.Write(outBuf);
            }
        }

        public string StartRecording()
        {
            lock (gate)
            {
                if (rec != null) return rec.Path;
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Тембр — записи");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".wav");
                rec = new WavWriter(path, Engine.SR);
                return path;
            }
        }

        public string StopRecording()
        {
            lock (gate)
            {
                if (rec == null) return null;
                string p = rec.Path;
                rec.Dispose();
                rec = null;
                return p;
            }
        }

        public void Stop()
        {
            Running = false;
            input?.Dispose(); input = null;
            lock (gate)
            {
                cableS?.Dispose(); cableS = null;
                monitorS?.Dispose(); monitorS = null;
                cable?.Dispose(); cable = null;
                monitor?.Dispose(); monitor = null;
            }
        }

        public void Dispose()
        {
            StopRecording();
            Stop();
            if (timerRes) { Native.timeEndPeriod(1); timerRes = false; }
        }
    }
}
