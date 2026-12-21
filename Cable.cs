using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace Tembr
{
    /// <summary>
    /// Встановлення безкоштовного віртуального кабелю VB-Audio.
    /// Файл береться з «Завантажень» або з офіційного сайту vb-audio.com — у програму він не вбудований.
    /// </summary>
    static class CableInstaller
    {
        const string Page = "https://vb-audio.com/Cable/";

        public static string Downloads =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

        /// <summary>Уже завантажений архів VB-Cable у папці «Завантаження».</summary>
        public static string FindLocalZip()
        {
            try
            {
                if (!Directory.Exists(Downloads)) return null;
                return Directory.GetFiles(Downloads, "VBCABLE_Driver_Pack*.zip")
                    .OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
            }
            catch { return null; }
        }

        /// <summary>Знаходить на офіційній сторінці посилання на свіжий архів і завантажує його.</summary>
        public static string Download(Action<string> status)
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
            status("Шукаю свіжу версію на vb-audio.com…");
            string html;
            using (var wc = new WebClient())
            {
                wc.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 Tembr";
                html = wc.DownloadString(Page);
            }
            var m = Regex.Match(html, "href=\"([^\"]*VBCABLE_Driver_Pack\\d+\\.zip)\"", RegexOptions.IgnoreCase);
            if (!m.Success) throw new Exception("не знайшов файл на сайті vb-audio.com");
            var uri = new Uri(new Uri(Page), m.Groups[1].Value);
            if (uri.Scheme != "https" || !(uri.Host == "vb-audio.com" || uri.Host.EndsWith(".vb-audio.com")))
                throw new Exception("посилання веде не на vb-audio.com");
            string path = Path.Combine(Path.GetTempPath(), Path.GetFileName(uri.LocalPath));
            status("Завантажую VB-Cable…");
            using (var wc = new WebClient())
            {
                wc.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 Tembr";
                wc.DownloadFile(uri, path);
            }
            return path;
        }

        /// <summary>Розпаковує архів і запускає встановлювач від імені адміністратора.</summary>
        public static void Install(string zip, bool silent, Action<string> status)
        {
            status("Розпаковую…");
            string dir = Path.Combine(Path.GetTempPath(), "TembrCable_" + DateTime.Now.Ticks);
            Directory.CreateDirectory(dir);
            ZipFile.ExtractToDirectory(zip, dir);
            string exe = Environment.Is64BitOperatingSystem ? "VBCABLE_Setup_x64.exe" : "VBCABLE_Setup.exe";
            string setup = Directory.GetFiles(dir, exe, SearchOption.AllDirectories).FirstOrDefault()
                           ?? Directory.GetFiles(dir, "VBCABLE_Setup*.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (setup == null) throw new Exception("в архіві немає встановлювача VB-Cable");
            status(silent ? "Встановлюю драйвер… Windows попросить дозволу — натисніть «Так»." :
                            "Відкрилося вікно VB-Cable: натисніть у ньому «Install Driver».");
            var psi = new ProcessStartInfo(setup)
            {
                Verb = "runas", UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(setup),
                Arguments = silent ? "-i -h" : ""
            };
            try
            {
                using (var p = Process.Start(psi))
                    p?.WaitForExit(silent ? 120000 : 600000);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                throw new Exception("встановлення скасовано у вікні дозволу Windows");
            }
        }

        /// <summary>Чекає, доки Windows покаже новий пристрій.</summary>
        public static bool WaitForCable(int seconds)
        {
            for (int i = 0; i < seconds * 2; i++)
            {
                if (Devices.CableOutput() >= 0) return true;
                Thread.Sleep(500);
            }
            return false;
        }
    }

    /// <summary>Вікно «Встановити віртуальний мікрофон».</summary>
    class CableDialog : Form
    {
        readonly App app;
        readonly Label text, status;
        readonly DarkButton ok, later;
        bool busy, done;

        public CableDialog(App a, Font font, float k)
        {
            app = a;
            Func<float, int> Px = v => (int)Math.Round(v * k);
            Text = "Віртуальний мікрофон";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Side; ForeColor = Theme.Ink; Font = font;
            ClientSize = new Size(Px(520), Px(260));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var title = new Label { Text = "Встановити віртуальний мікрофон?", Font = new Font("Segoe UI Semibold", 13f), AutoSize = true, Location = new Point(Px(22), Px(18)), BackColor = Theme.Side };
            text = new Label
            {
                Text = "Щоб змінений голос чули в іграх, Discord і Telegram, потрібен безкоштовний віртуальний кабель VB-Audio. " +
                       "Програма візьме його з «Завантажень» або завантажить з vb-audio.com і встановить. " +
                       "Windows попросить дозволу — натисніть «Так».",
                AutoSize = false, Location = new Point(Px(22), Px(56)), Size = new Size(Px(476), Px(90)), BackColor = Theme.Side, ForeColor = Theme.Mute
            };
            status = new Label { AutoSize = false, Location = new Point(Px(22), Px(150)), Size = new Size(Px(476), Px(40)), BackColor = Theme.Side, ForeColor = Theme.Gold };
            ok = new DarkButton { Text = "Встановити", Primary = true, BackColor = Theme.Side, Bounds = new Rectangle(Px(258), Px(200), Px(130), Px(40)) };
            later = new DarkButton { Text = "Пізніше", BackColor = Theme.Side, Bounds = new Rectangle(Px(398), Px(200), Px(100), Px(40)) };
            Controls.AddRange(new Control[] { title, text, status, ok, later });
            ok.Click += (o, e) => Start();
            later.Click += (o, e) => { if (!busy) Close(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int on = 1; Native.DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (busy) e.Cancel = true;
            base.OnFormClosing(e);
        }

        void Say(string s)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => Say(s))); } catch { } return; }
            status.Text = s;
        }

        void Start()
        {
            if (done) { Close(); return; }
            if (busy) return;
            busy = true;
            ok.Enabled = false; later.Enabled = false;
            app.S.CableAsked = true; app.S.Save();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string result;
                bool success = false;
                try
                {
                    string zip = CableInstaller.FindLocalZip();
                    if (zip != null) Say("Знайшов " + Path.GetFileName(zip) + " у «Завантаженнях».");
                    else zip = CableInstaller.Download(Say);
                    CableInstaller.Install(zip, true, Say);
                    Say("Чекаю, поки Windows увімкне пристрій…");
                    success = CableInstaller.WaitForCable(15);
                    if (!success)
                    {
                        // тихе встановлення не спрацювало — відкриваємо звичайне вікно VB-Cable
                        CableInstaller.Install(zip, false, Say);
                        Say("Чекаю, поки Windows увімкне пристрій…");
                        success = CableInstaller.WaitForCable(30);
                    }
                    result = success
                        ? "Готово! Віртуальний мікрофон працює. У грі чи Discord оберіть мікрофоном «CABLE Output»."
                        : "Драйвер встановлено, але Windows ще не показала пристрій. Перезавантажте комп'ютер — після цього все запрацює.";
                }
                catch (Exception ex)
                {
                    result = "Не вдалося: " + ex.Message + ". Можна встановити вручну: розпакуйте архів з vb-audio.com/Cable і запустіть VBCABLE_Setup_x64.exe від імені адміністратора.";
                }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        busy = false;
                        status.Text = result;
                        if (success) { app.S.OutputDevice = ""; app.S.Save(); app.RestartAudio(); }
                        done = true;
                        ok.Text = "Готово"; ok.Enabled = true; ok.Invalidate();
                        later.Visible = false;
                    }));
                }
                catch { }
            });
        }
    }
}
