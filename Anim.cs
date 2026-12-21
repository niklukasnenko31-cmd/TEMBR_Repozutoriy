using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace Tembr
{
    /// <summary>Невеликі плавні анімації: значення від 0 до 1 за вказаний час із м'яким сповільненням.</summary>
    static class Anim
    {
        public static float EaseOut(float u) => 1 - (float)Math.Pow(1 - u, 3);
        public static float EaseOutBack(float u) { const float c = 1.7f; float x = u - 1; return 1 + (c + 1) * x * x * x + c * x * x; }

        public static Timer Run(int ms, Action<float> step, Action done = null, bool back = false)
        {
            var sw = Stopwatch.StartNew();
            var t = new Timer { Interval = 15 };
            t.Tick += (o, e) =>
            {
                float u = Math.Min(1f, sw.ElapsedMilliseconds / (float)ms);
                try { step(back ? EaseOutBack(u) : EaseOut(u)); } catch { }
                if (u >= 1f)
                {
                    t.Stop(); t.Dispose();
                    try { done?.Invoke(); } catch { }
                }
            };
            try { step(0); } catch { }
            t.Start();
            return t;
        }
    }
}
