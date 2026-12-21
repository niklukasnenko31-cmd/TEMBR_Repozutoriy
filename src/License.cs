using System;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace Tembr
{
    /// <summary>
    /// Ключі доступу. Кожен ключ — це дані (ім'я, роль, термін) і цифровий підпис ключем власника.
    /// Програма знає лише відкриту частину ключа власника, тому підробити ключ без файлу власника не можна.
    /// </summary>
    static class License
    {
        /// <summary>
        /// Відкритий ключ власника. Вставте сюди рядок, який покаже вікно «Ключ власника» (Ctrl + Shift + Alt + K).
        /// </summary>
        public const string PublicKey = "";

        public class Info
        {
            public string Name, Role, Id;
            public DateTime? Expires;
            public bool Owner;

            public string RoleText =>
                Owner ? "Власник" : Role == "dev" ? "Розробник" : Role == "test" ? "Тестер" : Role == "pro" ? "Pro" : Role;
        }

        public static Info Current { get; private set; }
        public static string Error = "";

        /// <summary>Лише розробник (і власник): інструменти для роботи над програмою.</summary>
        public static bool IsDeveloper => Current != null && (Current.Owner || Current.Role == "dev");
        /// <summary>Розробник або тестер: вкладка «Розробка», бета-версії, експериментальні голоси.</summary>
        public static bool IsDev => Current != null && (Current.Owner || Current.Role == "dev" || Current.Role == "test");
        /// <summary>Для власника й розробників: показати програму так, як її бачить людина без Pro (з замочками).</summary>
        public static bool PreviewFree;
        public static bool IsPro => Current != null && !PreviewFree;

        public static string OwnerKeyPath => Path.Combine(Settings.FolderPath, "owner-private.key");
        public static bool HasOwnerKey => File.Exists(OwnerKeyPath);

        /// <summary>Перевіряє збережений ключ під час запуску.</summary>
        public static void Load(string key)
        {
            Current = null;
            Error = "";
            if (HasOwnerKey && OwnerMatches())
            {
                Current = new Info { Name = Environment.UserName, Role = "dev", Owner = true };
                return;
            }
            if (string.IsNullOrWhiteSpace(key)) return;
            string err;
            Current = Verify(key, out err);
            Error = err ?? "";
        }

        static bool OwnerMatches()
        {
            if (PublicKey.Length == 0) return true;      // відкритий ключ ще не вписано в програму
            try
            {
                var test = Encoding.UTF8.GetBytes("owner-check");
                byte[] sig;
                using (var k = CngKey.Import(File.ReadAllBytes(OwnerKeyPath), CngKeyBlobFormat.EccPrivateBlob))
                using (var ec = new ECDsaCng(k)) sig = ec.SignData(test, HashAlgorithmName.SHA256);
                using (var k = CngKey.Import(Convert.FromBase64String(PublicKey), CngKeyBlobFormat.EccPublicBlob))
                using (var ec = new ECDsaCng(k)) return ec.VerifyData(test, sig, HashAlgorithmName.SHA256);
            }
            catch { return false; }
        }

        static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        static byte[] UnB64(string s)
        {
            s = s.Replace('-', '+').Replace('_', '/');
            while (s.Length % 4 != 0) s += "=";
            return Convert.FromBase64String(s);
        }

        public static Info Verify(string key, out string error)
        {
            error = null;
            try
            {
                key = key.Trim();
                if (!key.StartsWith("TMBR-")) { error = "це не ключ «Тембру»"; return null; }
                var parts = key.Substring(5).Split('.');
                if (parts.Length != 2) { error = "ключ пошкоджено"; return null; }
                var payload = UnB64(parts[0]);
                var sig = UnB64(parts[1]);
                if (PublicKey.Length == 0) { error = "у цій версії ще немає ключа власника"; return null; }
                using (var k = CngKey.Import(Convert.FromBase64String(PublicKey), CngKeyBlobFormat.EccPublicBlob))
                using (var ec = new ECDsaCng(k))
                    if (!ec.VerifyData(payload, sig, HashAlgorithmName.SHA256)) { error = "ключ недійсний"; return null; }
                var f = Encoding.UTF8.GetString(payload).Split('|');
                var info = new Info { Name = f[0], Role = f.Length > 1 ? f[1] : "test", Id = f.Length > 3 ? f[3] : "" };
                if (f.Length > 2 && f[2] != "0")
                {
                    info.Expires = DateTime.ParseExact(f[2], "yyyyMMdd", null);
                    if (DateTime.Today > info.Expires.Value) { error = "термін дії ключа минув " + info.Expires.Value.ToString("dd.MM.yyyy"); return null; }
                }
                return info;
            }
            catch { error = "ключ пошкоджено"; return null; }
        }

        /// <summary>Створює ключ власника. Повертає відкриту частину, яку треба вписати в програму.</summary>
        public static string CreateOwnerKey()
        {
            Directory.CreateDirectory(Settings.FolderPath);
            using (var k = CngKey.Create(CngAlgorithm.ECDsaP256, null,
                       new CngKeyCreationParameters { ExportPolicy = CngExportPolicies.AllowPlaintextExport }))
            {
                File.WriteAllBytes(OwnerKeyPath, k.Export(CngKeyBlobFormat.EccPrivateBlob));
                return Convert.ToBase64String(k.Export(CngKeyBlobFormat.EccPublicBlob));
            }
        }

        public static string OwnerPublicKey()
        {
            using (var k = CngKey.Import(File.ReadAllBytes(OwnerKeyPath), CngKeyBlobFormat.EccPrivateBlob))
                return Convert.ToBase64String(k.Export(CngKeyBlobFormat.EccPublicBlob));
        }

        /// <summary>Видає ключ людині. days = 0 — безстроково.</summary>
        public static string Generate(string name, string role, int days)
        {
            string exp = days > 0 ? DateTime.Today.AddDays(days).ToString("yyyyMMdd") : "0";
            string id = Guid.NewGuid().ToString("N").Substring(0, 8);
            var payload = Encoding.UTF8.GetBytes(name.Replace("|", "/") + "|" + role + "|" + exp + "|" + id);
            byte[] sig;
            using (var k = CngKey.Import(File.ReadAllBytes(OwnerKeyPath), CngKeyBlobFormat.EccPrivateBlob))
            using (var ec = new ECDsaCng(k)) sig = ec.SignData(payload, HashAlgorithmName.SHA256);
            return "TMBR-" + B64(payload) + "." + B64(sig);
        }
    }

    /// <summary>Вікно власника: створення ключа власника й видача ключів розробникам і тестерам.</summary>
    class OwnerDialog : Form
    {
        readonly float k;
        int Px(float v) => (int)Math.Round(v * k);

        public OwnerDialog(Font font, float scale)
        {
            k = scale;
            Text = "Ключі доступу — для власника";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Side; ForeColor = Theme.Ink; Font = font;
            ClientSize = new Size(Px(620), Px(470));
            Build();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int on = 1; Native.DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }
        }

        Label L(string text, int x, int y, int w, int h, Color c, Font f = null)
        {
            var l = new Label { Text = text, Location = new Point(Px(x), Px(y)), Size = new Size(Px(w), Px(h)), ForeColor = c, BackColor = Theme.Side };
            if (f != null) l.Font = f;
            Controls.Add(l);
            return l;
        }

        TextBox Box(int x, int y, int w, int h, bool multi = false)
        {
            var t = new TextBox
            {
                Location = new Point(Px(x), Px(y)), Size = new Size(Px(w), Px(h)), BackColor = Theme.Bg, ForeColor = Theme.Ink,
                BorderStyle = BorderStyle.FixedSingle, Multiline = multi, ReadOnly = multi, ScrollBars = multi ? ScrollBars.Vertical : ScrollBars.None
            };
            Controls.Add(t);
            return t;
        }

        DarkButton Btn(string text, int x, int y, int w, bool primary, Action click)
        {
            var b = new DarkButton { Text = text, Primary = primary, Bounds = new Rectangle(Px(x), Px(y), Px(w), Px(38)), BackColor = Theme.Side };
            b.Click += (o, e) => click();
            Controls.Add(b);
            return b;
        }

        void Build()
        {
            Controls.Clear();
            var big = new Font("Segoe UI Semibold", 13f);
            if (!License.HasOwnerKey)
            {
                L("Ключ власника", 22, 18, 560, 30, Theme.Ink, big);
                L("Ключ власника — це секретний файл, яким підписуються всі ключі доступу. Він зберігається лише на цьому комп'ютері " +
                  "(у папці %AppData%\\Tembr). Нікому його не надсилайте й не завантажуйте на GitHub. Зробіть резервну копію: без нього " +
                  "нових ключів видати не вийде.", 22, 56, 576, 110, Theme.Mute);
                Btn("Створити ключ власника", 22, 176, 230, true, () =>
                {
                    try { License.CreateOwnerKey(); Build(); }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, "Тембр"); }
                });
                return;
            }

            string pub = "";
            try { pub = License.OwnerPublicKey(); } catch { }
            bool inApp = License.PublicKey == pub;
            L("1. Відкритий ключ для програми", 22, 14, 560, 26, Theme.Ink, big);
            L(inApp ? "Уже вписаний у цю версію програми. Ключі, які ви видасте, працюватимуть." :
                      "Скопіюйте цей рядок і вставте його на GitHub у файл src/License.cs між лапками в рядку PublicKey = \"\". " +
                      "Після збірки нової версії видані ключі почнуть працювати.", 22, 44, 576, 54, inApp ? Color.FromArgb(94, 234, 212) : Theme.Gold);
            var pubBox = Box(22, 100, 440, 26);
            pubBox.Text = pub; pubBox.ReadOnly = true;
            Btn("Копіювати", 472, 94, 126, false, () => { try { Clipboard.SetText(pub); } catch { } });

            L("2. Видати ключ", 22, 150, 560, 26, Theme.Ink, big);
            L("Ім'я", 22, 186, 120, 22, Theme.Mute);
            var name = Box(22, 208, 250, 26);
            L("Роль", 286, 186, 120, 22, Theme.Mute);
            var role = new DarkCombo { Location = new Point(Px(286), Px(208)), Width = Px(150) };
            role.Items.AddRange(new object[] { "Розробник", "Тестер", "Pro" });
            role.SelectedIndex = 0;
            Controls.Add(role);
            L("Днів (0 — назавжди)", 450, 186, 160, 22, Theme.Mute);
            var days = Box(450, 208, 148, 26);
            days.Text = "90";
            var result = Box(22, 290, 576, 80, true);
            Btn("Створити ключ", 22, 244, 180, true, () =>
            {
                int d; int.TryParse(days.Text, out d);
                string n = name.Text.Trim();
                if (n.Length == 0) { MessageBox.Show(this, "Вкажіть ім'я людини, якій видаєте ключ.", "Тембр"); return; }
                string r = role.SelectedIndex == 0 ? "dev" : role.SelectedIndex == 1 ? "test" : "pro";
                try
                {
                    result.Text = License.Generate(n, r, Math.Max(0, d));
                    try { File.AppendAllText(Path.Combine(Settings.FolderPath, "issued-keys.txt"),
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  " + n + "  " + r + "  " + (d > 0 ? d + " дн." : "назавжди") + Environment.NewLine + result.Text + Environment.NewLine + Environment.NewLine); } catch { }
                }
                catch (Exception ex) { result.Text = "Помилка: " + ex.Message; }
            });
            Btn("Копіювати ключ", 212, 244, 160, false, () => { if (result.Text.StartsWith("TMBR-")) try { Clipboard.SetText(result.Text); } catch { } });
            L("Список виданих ключів зберігається у файлі issued-keys.txt у папці налаштувань.", 22, 380, 576, 22, Theme.Mute);
            Btn("Закрити", 478, 414, 120, false, Close);
        }
    }
}
