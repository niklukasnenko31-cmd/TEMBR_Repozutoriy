using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Tembr
{
    /// <summary>Живий графік для тестерів: затримка звуку, навантаження на процесор і провали звуку за останню хвилину.</summary>
    class LiveChart : DarkControl
    {
        const int N = 240;                       // 240 точок по 250 мс = 1 хвилина
        readonly float[] lat = new float[N], cpu = new float[N];
        readonly bool[] drop = new bool[N];
        int head, lastUnder = -1;
        TimeSpan lastCpu; DateTime lastT;
        readonly Timer t = new Timer { Interval = 250 };
        public Func<int> Latency, Underruns;
        string now = "";

        public LiveChart()
        {
            BackColor = Theme.Card;
            t.Tick += (o, e) => Sample();
            VisibleChanged += (o, e) => { if (Visible) t.Start(); else t.Stop(); };
        }

        void Sample()
        {
            if (Latency == null) return;
            TimeSpan c;
            using (var p = Process.GetCurrentProcess()) c = p.TotalProcessorTime;
            var tm = DateTime.UtcNow;
            float cpuPct = 0;
            if (lastT != default(DateTime))
                cpuPct = (float)((c - lastCpu).TotalMilliseconds / Math.Max(1, (tm - lastT).TotalMilliseconds) / Environment.ProcessorCount * 100);
            lastCpu = c; lastT = tm;
            int u = Underruns();
            bool d = lastUnder >= 0 && u > lastUnder;
            lastUnder = u;
            int l = Latency();
            lat[head] = l; cpu[head] = cpuPct; drop[head] = d;
            head = (head + 1) % N;
            now = "затримка " + l + " мс   ·   процесор " + cpuPct.ToString("0.0") + " %   ·   провалів звуку " + u;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float pad = Height * 0.08f, top = Height * 0.2f, w = Width - pad * 2, h = Height - top - pad;
            using (var gp = new Pen(Color.FromArgb(40, 255, 255, 255)))
                for (int i = 0; i <= 4; i++) g.DrawLine(gp, pad, top + h * i / 4, pad + w, top + h * i / 4);
            TextRenderer.DrawText(g, now, Font, new Point((int)pad, (int)(Height * 0.04f)), Theme.Ink);
            using (var lp = new Pen(Theme.Accent, 2f)) DrawLine(g, lat, 200, lp, pad, top, w, h);
            using (var cp = new Pen(Color.FromArgb(56, 189, 248), 1.5f)) DrawLine(g, cpu, 100, cp, pad, top, w, h);
            using (var rb = new SolidBrush(Color.FromArgb(239, 68, 68)))
                for (int i = 0; i < N; i++)
                    if (drop[(head + i) % N]) g.FillRectangle(rb, pad + w * i / (N - 1) - 1.5f, top, 3, h);
            using (var sf = new Font(Font.FontFamily, Font.Size * 0.85f))
            {
                TextRenderer.DrawText(g, "фіолетова — затримка (до 200 мс), блакитна — процесор (до 100 %), червоні риски — провали звуку", sf,
                    new Rectangle((int)pad, Height - (int)(pad * 1.1f) - sf.Height / 2, (int)w, sf.Height + 4), Theme.Mute, TextFormatFlags.Left);
            }
        }

        void DrawLine(Graphics g, float[] a, float max, Pen p, float x0, float y0, float w, float h)
        {
            var pts = new PointF[N];
            for (int i = 0; i < N; i++)
            {
                float v = Math.Min(max, a[(head + i) % N]);
                pts[i] = new PointF(x0 + w * i / (N - 1), y0 + h - h * v / max);
            }
            g.DrawLines(p, pts);
        }

        protected override void Dispose(bool disposing) { if (disposing) t.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Вікно «Повідомити про баг»: опис + діагностика + журнал. Відкриває задачу на GitHub або зберігає файл.</summary>
    class BugReportDialog : Form
    {
        readonly TextBox text;
        readonly Func<string> diagnostics;

        public BugReportDialog(Func<string> diagnostics, Font font, float k)
        {
            this.diagnostics = diagnostics;
            Text = "Повідомити про баг";
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg; ForeColor = Theme.Ink; Font = font;
            ClientSize = new Size((int)(560 * k), (int)(360 * k));
            var l = new Label { Text = "Що сталося і що ви робили перед цим? Діагностику й журнал програма додасть сама.", AutoSize = false,
                Bounds = new Rectangle((int)(16 * k), (int)(14 * k), (int)(528 * k), (int)(40 * k)) };
            text = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, BackColor = Theme.Card, ForeColor = Theme.Ink, BorderStyle = BorderStyle.FixedSingle,
                Bounds = new Rectangle((int)(16 * k), (int)(58 * k), (int)(528 * k), (int)(230 * k)) };
            var bGit = new DarkButton { Text = "Відкрити на GitHub", Primary = true, Font = font, BackColor = Theme.Bg,
                Bounds = new Rectangle((int)(16 * k), (int)(304 * k), (int)(200 * k), (int)(38 * k)) };
            var bFile = new DarkButton { Text = "Зберегти файл", Font = font, BackColor = Theme.Bg,
                Bounds = new Rectangle((int)(228 * k), (int)(304 * k), (int)(170 * k), (int)(38 * k)) };
            bGit.Click += (o, e) => OpenGitHub();
            bFile.Click += (o, e) => SaveFile();
            Controls.AddRange(new Control[] { l, text, bGit, bFile });
        }

        string Report(int logLines)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## Що сталося");
            sb.AppendLine(text.Text.Trim().Length > 0 ? text.Text.Trim() : "(без опису)");
            sb.AppendLine();
            sb.AppendLine("## Діагностика");
            sb.AppendLine("```");
            sb.AppendLine(diagnostics());
            sb.AppendLine("```");
            sb.AppendLine("## Журнал");
            sb.AppendLine("```");
            sb.AppendLine(Log.Tail(logLines));
            sb.AppendLine("```");
            return sb.ToString();
        }

        void OpenGitHub()
        {
            string body = Report(40);
            try { Clipboard.SetText(Report(300)); } catch { }
            if (body.Length > 6000) body = body.Substring(0, 6000) + "\n…(повний звіт скопійовано: вставте його сюди)";
            string title = text.Text.Trim();
            int nl = title.IndexOfAny(new[] { '\r', '\n' });
            if (nl >= 0) title = title.Substring(0, nl);
            if (title.Length > 80) title = title.Substring(0, 80);
            if (title.Length == 0) title = "Баг у Тембр " + Updater.VersionText;
            if (Updater.Repo.Length == 0) { SaveFile(); return; }
            string url = "https://github.com/" + Updater.Repo + "/issues/new?title=" + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(body);
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
            Log.W("Тестер відкрив звіт про баг на GitHub");
            Close();
        }

        void SaveFile()
        {
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "Тембр звіт " + DateTime.Now.ToString("yyyy-MM-dd HH-mm") + ".txt");
                File.WriteAllText(path, Report(300), Encoding.UTF8);
                Process.Start("explorer.exe", "/select,\"" + path + "\"");
                Log.W("Звіт про баг збережено: " + path);
                Close();
            }
            catch (Exception ex) { MessageBox.Show(this, "Не вдалося зберегти: " + ex.Message, "Тембр"); }
        }
    }
}
