using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using FormsTimer = System.Windows.Forms.Timer;

namespace Tembr
{
    /// <summary>Серце програми: звук, голоси, саундборд, гарячі клавіші, значок біля годинника, оновлення.</summary>
    class App : ApplicationContext
    {
        public readonly Settings S;
        public readonly AudioHost Host = new AudioHost();
        public readonly List<Voice> Voices = new List<Voice>();
        public readonly List<Sound> Sounds;
        public Voice Selected;
        public event Action VoiceChanged, StateChanged, UpdateChanged;

        readonly NotifyIcon tray;
        readonly HotkeyWindow hotkey;
        readonly Control invoker;
        readonly FormsTimer timer;
        MainForm form;
        ToolStripMenuItem miOn, miMute;
        bool hiddenHint;

        public App(bool trayOnly, bool updated, bool installed, EventWaitHandle showSignal)
        {
            S = Settings.Load();
            License.Load(S.LicenseKey);
            License.PreviewFree = S.PreviewFree && License.IsDev;
            Voices.AddRange(Voice.Ordered());
            if (License.IsDev) Voices.AddRange(Voice.Experimental());
            Log.W("Запуск Тембр " + Updater.VersionText + (License.Current != null ? ", ключ: " + License.Current.RoleText : ""));
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.W("ЗБІЙ: " + e.ExceptionObject);
            Application.ThreadException += (s, e) => Log.W("ПОМИЛКА: " + e.Exception);
            Voices.AddRange(Settings.LoadVoices());
            Sounds = MergeSounds(Settings.LoadSounds());
            foreach (var v in Voices) if (!v.Builtin) v.Cat = "Мої";
            Selected = Voices.Find(v => v.Name == S.VoiceName) ?? Voices[0];
            if (Locked(Selected)) Selected = Voices[0];
            Host.E.V = Selected.Clone();
            ApplyAudio();
            Host.Start(S);
            try { deviceSig = DeviceSignature(); } catch { }
            // після сну Windows звукові пристрої часто «відвалюються» — перезапускаємо самі
            Microsoft.Win32.SystemEvents.PowerModeChanged += (s, e) =>
            {
                if (e.Mode == Microsoft.Win32.PowerModes.Resume) RestartSoon(2500, "комп'ютер прокинувся після сну");
            };

            invoker = new Control();
            IntPtr ih = invoker.Handle;

            if (!Store.IsPackaged) TrayPin.Start();     // значок біля годинника не ховається під «^» після оновлення
            tray = new NotifyIcon { Visible = true, ContextMenuStrip = BuildMenu() };
            try { tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { tray.Icon = SystemIcons.Application; }
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };
            UpdateTray();

            hotkey = new HotkeyWindow { Pressed = OnHotkey };
            RegisterHotkeys();

            timer = new FormsTimer { Interval = 20 };
            timer.Tick += Tick;
            timer.Start();

            if (showSignal != null)
                ThreadPool.RegisterWaitForSingleObject(showSignal, (st, to) =>
                {
                    try { invoker.BeginInvoke(new Action(ShowWindow)); } catch { }
                }, null, -1, false);

            Updater.Cleanup();
            UpdateState = Updater.Available ? "Ще не перевірено." : "Оновлення недоступні для цієї збірки.";
            bool first = S.FirstRun;
            if (first) { S.FirstRun = false; S.Save(); }
            if (updated) tray.ShowBalloonTip(5000, "Тембр оновлено", "Встановлено версію " + Updater.VersionText + ".", ToolTipIcon.Info);
            if (installed || (!trayOnly && !updated && (S.ShowOnStart || first))) ShowWindow();
            if (installed) tray.ShowBalloonTip(5000, "Тембр встановлено", "Ярлики з'явилися на робочому столі й у меню «Пуск».", ToolTipIcon.Info);
        }

        // ---------- звук ----------
        public void ApplyAudio()
        {
            var e = Host.E;
            e.Enabled = S.On;
            e.InGain = S.InGain / 100f;
            e.OutGain = S.OutGain / 100f;
            e.GateDb = S.GateDb;
            e.Denoise = S.Denoise / 100f;
            e.Limiter = S.Limiter;
            e.LowLatency = S.LowLatency;
            e.Version++;
            Host.PttEnabled = S.PushToTalk && S.PttKey != 0;
            RaiseState();
        }

        int watchT, restartAt, lastSilenceFix, lastProblems;
        string pendingWhy, deviceSig;

        /// <summary>Перезапустити звук трохи згодом (після сну, зміни пристроїв).</summary>
        public void RestartSoon(int ms, string why)
        {
            restartAt = Environment.TickCount + ms; if (restartAt == 0) restartAt = 1;
            pendingWhy = why;
        }

        static string DeviceSignature() => string.Join("|", Devices.Inputs()) + "||" + string.Join("|", Devices.Outputs());

        /// <summary>Windows повідомила, що підключили чи відключили якийсь пристрій.</summary>
        public void DevicesChanged()
        {
            string sig = DeviceSignature();
            if (sig == deviceSig) return;          // змінилась не звукова техніка (миша, флешка)
            deviceSig = sig;
            RestartSoon(1500, "змінився список звукових пристроїв");
        }
        /// <summary>
        /// Сторож звуку: якщо мікрофон не відкрився (Windows ще не підготувала пристрої)
        /// або перестав давати звук, перезапускаємо його самі, не чекаючи, поки людина щось натисне.
        /// </summary>
        void WatchAudio()
        {
            if (++watchT < 50) return;      // раз на секунду
            watchT = 0;
            int now = Environment.TickCount;
            string why = null;
            int probs = Host.E.Resets + Host.E.Errors;
            if (probs != lastProblems)
            {
                Log.W("Обробка звуку збилася й сама відновилася (" + Host.E.Resets + " скидань, " + Host.E.Errors + " помилок): " + Host.E.LastProblem);
                lastProblems = probs;
            }
            if (restartAt != 0 && unchecked(now - restartAt) >= 0) { restartAt = 0; why = pendingWhy; }
            else if (unchecked(now - Host.StartedAt) < 3000) return;
            else if (!Host.Running || unchecked(now - Host.LastData) > 1500) why = "мікрофон мовчить";
            else if (Host.OutputStalled) why = "вихід у віртуальний мікрофон завис";
            else if (!Host.E.Muted && unchecked(now - Host.LastSound) > 5000 && unchecked(now - lastSilenceFix) > 20000)
            {
                // ідеальна цифрова тиша кілька секунд: справжній мікрофон так не мовчить, імовірно «завис» драйвер
                lastSilenceFix = now; why = "з мікрофона йде лише цифрова тиша";
            }
            if (why == null) return;
            Host.Restarts++;
            Log.W("Сторож: " + why + ", перезапускаю звук (спроба " + Host.Restarts + ")");
            Host.E.RequestReset();
            Host.Start(S);
            if (!Host.Running) Host.StartedAt = Environment.TickCount;   // наступна спроба — через 3 с
            RaiseState();
        }

        public void RestartAudio()
        {
            Host.E.RequestReset();
            Host.Start(S);
            RaiseState();
        }

        public void Changed()
        {
            S.Save();
            ApplyAudio();
            UpdateTray();
            if (HotkeyKey() != lastHotkeys && !hotkeysSuspended) RegisterHotkeys();
        }

        public void RaiseState() { var h = StateChanged; if (h != null) h(); }

        // ---------- голоси ----------
        public Voice Working => Host.E.V;
        public void WorkingChanged() { Host.E.Version++; }

        // ---------- Pro ----------
        /// <summary>Pro-голос, а Pro немає: доступна лише проба.</summary>
        public bool Locked(Voice v) => v != null && v.Pro && !License.IsPro;
        Voice trialBack;            // до якого голосу повернутися після проби
        int trialEnd;               // коли закінчиться проба (Environment.TickCount), 0 — проби немає
        public const int TrialSeconds = 15;
        public int TrialLeft => trialEnd == 0 ? 0 : Math.Max(0, (trialEnd - Environment.TickCount + 999) / 1000);
        /// <summary>Коротке повідомлення для вікна (проба, обмеження Pro).</summary>
        public event Action<string> Notice;
        void Say(string text)
        {
            var h = Notice; if (h != null) h(text);
            if (form == null || !form.Visible) tray.ShowBalloonTip(2500, "Тембр", text, ToolTipIcon.None);
        }

        void TrialTick()
        {
            if (trialEnd == 0 || unchecked(Environment.TickCount - trialEnd) < 0) return;
            trialEnd = 0;
            SelectVoice(trialBack != null && Voices.Contains(trialBack) ? trialBack : Voices[0]);
            Say("Проба закінчилась. Pro-голоси відкриваються з Pro-версією.");
        }

        public void SelectVoice(Voice v)
        {
            if (Locked(v))
            {
                if (trialEnd == 0) trialBack = Locked(Selected) ? Voices[0] : Selected;
                trialEnd = Environment.TickCount + TrialSeconds * 1000;
                Say("Проба Pro-голосу «" + v.Name + "»: " + TrialSeconds + " секунд");
            }
            else trialEnd = 0;
            Selected = v;
            Host.E.V = v.Clone();
            Host.E.Version++;
            if (!Locked(v)) S.VoiceName = v.Name;      // на старті Pro-голос без Pro не вмикається
            S.Save();
            var h = VoiceChanged; if (h != null) h();
            UpdateTray();
        }

        public void StepVoice(int d)
        {
            int i = Voices.IndexOf(Selected);
            for (int k = 0; k < Voices.Count; k++)
            {
                i = (i + d + Voices.Count) % Voices.Count;
                if (!Locked(Voices[i])) break;           // гарячі клавіші перемикають лише доступні голоси
            }
            SelectVoice(Voices[i]);
            if (form == null || !form.Visible) tray.ShowBalloonTip(1500, "Тембр", Selected.Name, ToolTipIcon.None);
        }

        public string UniqueName(string baseName)
        {
            string n = baseName; int k = 2;
            while (Voices.Exists(v => v.Name == n)) n = baseName + " " + k++;
            return n;
        }

        public Voice SaveWorkingAsNew(string name)
        {
            if (Locked(Selected)) { Say("Pro-голос можна зберегти як свій лише з Pro-версією."); return null; }
            var v = Working.Clone();
            v.Name = UniqueName(name);
            v.Cat = "Мої";
            Voices.Add(v);
            Settings.SaveVoices(Voices);
            SelectVoice(v);
            RegisterHotkeys();
            return v;
        }

        public void SaveWorking()
        {
            if (Selected.Builtin) return;
            string name = Selected.Name;
            int i = Voices.IndexOf(Selected);
            var v = Working.Clone();
            v.Name = name;
            Voices[i] = v;
            Selected = v;
            Settings.SaveVoices(Voices);
            var h = VoiceChanged; if (h != null) h();
        }

        public void RenameSelected(string name)
        {
            if (Selected.Builtin || string.IsNullOrWhiteSpace(name)) return;
            Selected.Name = UniqueName(name.Trim());
            Working.Name = Selected.Name;
            S.VoiceName = Selected.Name; S.Save();
            Settings.SaveVoices(Voices);
            var h = VoiceChanged; if (h != null) h();
        }

        public void DeleteSelected()
        {
            if (Selected.Builtin) return;
            SetVoiceKey(Selected, 0);
            Voices.Remove(Selected);
            Settings.SaveVoices(Voices);
            SelectVoice(Voices[0]);
            RegisterHotkeys();
        }

        public void ResetWorking() { SelectVoice(Selected); }

        // ---------- улюблені й клавіші голосів ----------
        public bool IsFavorite(Voice v) => Array.IndexOf(S.Favorites.Split('|'), v.Name) >= 0;

        public void ToggleFavorite(Voice v)
        {
            var list = new List<string>(S.Favorites.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
            if (list.Contains(v.Name)) list.Remove(v.Name); else list.Add(v.Name);
            S.Favorites = string.Join("|", list);
            S.Save();
            var h = VoiceChanged; if (h != null) h();
        }

        Dictionary<string, int> VoiceKeyMap()
        {
            var d = new Dictionary<string, int>();
            foreach (var part in S.VoiceKeys.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int e = part.LastIndexOf('=');
                int c;
                if (e > 0 && int.TryParse(part.Substring(e + 1), out c)) d[part.Substring(0, e)] = c;
            }
            return d;
        }

        public int VoiceKey(Voice v) { int c; return VoiceKeyMap().TryGetValue(v.Name, out c) ? c : 0; }

        public void SetVoiceKey(Voice v, int combo)
        {
            var d = VoiceKeyMap();
            // одна комбінація — один голос
            foreach (var k in new List<string>(d.Keys)) if (d[k] == combo && combo != 0) d.Remove(k);
            if (combo == 0) d.Remove(v.Name); else d[v.Name] = combo;
            var parts = new List<string>();
            foreach (var kv in d) parts.Add(kv.Key.Replace("|", "/") + "=" + kv.Value);
            S.VoiceKeys = string.Join("|", parts);
            S.Save();
            RegisterHotkeys();
        }

        public void ToggleMonitor()
        {
            S.Monitor = !S.Monitor;
            S.Save();
            RestartAudio();
        }

        // ---------- саундборд ----------
        /// <summary>Ваші звуки спершу, далі вбудовані (з вашими налаштуваннями: клавіша, гучність, улюблене).</summary>
        static List<Sound> MergeSounds(List<Sound> saved)
        {
            var list = new List<Sound>();
            foreach (var s in saved) if (!s.Path.StartsWith("builtin:")) list.Add(s);
            foreach (var b in SoundLib.List())
            {
                var s = saved.Find(x => x.Path == b.Path);
                if (s != null) { b.Hotkey = s.Hotkey; b.Volume = s.Volume; b.Loop = s.Loop; b.Favorite = s.Favorite; }
                list.Add(b);
            }
            return list;
        }

        public bool Locked(Sound s) => s != null && s.Pro && !License.IsPro;
        readonly Dictionary<Sound, int> proPlays = new Dictionary<Sound, int>();

        public bool IsPlaying(Sound s) => Host.E.Progress(s) >= 0;

        public string PlaySound(Sound s)
        {
            try
            {
                if (IsPlaying(s))
                {
                    if (S.SoundClick == 0) { Host.E.Stop(s); return null; }   // повторний клік зупиняє
                    if (S.SoundClick == 1) Host.E.Stop(s);                    // починає заново
                }
                if (Locked(s))
                {
                    int n;
                    proPlays.TryGetValue(s, out n);
                    if (n >= 3) { Say("«" + s.Name + "» — Pro-звук. Пробні відтворення закінчились."); return null; }
                    proPlays[s] = n + 1;
                    Say("Pro-звук «" + s.Name + "»: пробне відтворення " + (n + 1) + " з 3");
                }
                if (S.SoundSolo) Host.E.StopSounds();
                if (s.Data == null) s.Data = s.Builtin != null ? SoundLib.Data(s.Builtin) : AudioFile.Load(s.Path, Engine.SR);
                Host.E.Play(s.Data, s.Volume / 100f * S.SoundVolume / 100f, s, s.Loop);
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        public void SaveSounds()
        {
            Settings.SaveSounds(Sounds);
            RegisterHotkeys();
        }

        // ---------- запис ----------
        public void ToggleRecording()
        {
            if (Host.Recording)
            {
                string p = Host.StopRecording();
                tray.ShowBalloonTip(3000, "Запис збережено", p, ToolTipIcon.Info);
            }
            else
            {
                Host.StartRecording();
                if (form == null || !form.Visible) tray.ShowBalloonTip(2000, "Запис", "Запис голосу почався.", ToolTipIcon.None);
            }
            RaiseState();
        }

        // ---------- гарячі клавіші ----------
        public static readonly string[] HotkeyNames =
        {
            "Увімкнути або вимкнути ефекти", "Наступний голос", "Попередній голос", "Вимкнути або увімкнути мікрофон",
            "Показати або сховати вікно", "Почати або зупинити запис", "Зупинити всі звуки"
        };
        public static readonly string[] HotkeyFields = { "HkToggle", "HkNext", "HkPrev", "HkMute", "HkWindow", "HkRecord", "HkStopSounds" };
        public readonly HashSet<int> BusyHotkeys = new HashSet<int>();
        string lastHotkeys = "";
        bool hotkeysSuspended;

        public int GetHotkey(int i) => (int)typeof(Settings).GetField(HotkeyFields[i]).GetValue(S);
        public void SetHotkey(int i, int c) => typeof(Settings).GetField(HotkeyFields[i]).SetValue(S, c);

        string HotkeyKey()
        {
            string k = S.Hotkey + "|" + S.HkVoiceNumbers;
            for (int i = 0; i < HotkeyFields.Length; i++) k += "|" + GetHotkey(i);
            foreach (var s in Sounds) k += "|s" + s.Hotkey;
            k += "|v" + S.VoiceKeys;
            return k;
        }

        public void RegisterHotkeys()
        {
            hotkey.Clear();
            BusyHotkeys.Clear();
            lastHotkeys = HotkeyKey();
            if (!S.Hotkey) return;
            for (int i = 0; i < HotkeyFields.Length; i++)
                if (!hotkey.Add(i + 1, GetHotkey(i))) BusyHotkeys.Add(i);
            if (S.HkVoiceNumbers)
                for (int i = 0; i < 9; i++) hotkey.Add(100 + i, (3 << 16) | (0x31 + i));     // Ctrl + Alt + 1…9
            for (int i = 0; i < Sounds.Count; i++)
                if (Sounds[i].Hotkey != 0 && !hotkey.Add(200 + i, Sounds[i].Hotkey)) BusyHotkeys.Add(200 + i);
            var vk = VoiceKeyMap();
            for (int i = 0; i < Voices.Count; i++)
            {
                int c;
                if (vk.TryGetValue(Voices[i].Name, out c) && c != 0 && !hotkey.Add(1000 + i, c)) BusyHotkeys.Add(1000 + i);
            }
        }

        public void SuspendHotkeys(bool on)
        {
            hotkeysSuspended = on;
            if (on) hotkey.Clear(); else RegisterHotkeys();
        }

        void OnHotkey(int id)
        {
            if (id >= 1000) { int i = id - 1000; if (i < Voices.Count) { SelectVoice(Voices[i]); if (form == null || !form.Visible) tray.ShowBalloonTip(1200, "Тембр", Voices[i].Name, ToolTipIcon.None); } return; }
            if (id >= 200) { int i = id - 200; if (i < Sounds.Count) PlaySound(Sounds[i]); return; }
            if (id >= 100) { int i = id - 100; if (i < Voices.Count) SelectVoice(Voices[i]); return; }
            switch (id - 1)
            {
                case 0:
                    S.On = !S.On; Changed();
                    if (form == null || !form.Visible) tray.ShowBalloonTip(1200, "Тембр", S.On ? "Ефекти увімкнено" : "Ефекти вимкнено", ToolTipIcon.None);
                    break;
                case 1: StepVoice(1); break;
                case 2: StepVoice(-1); break;
                case 3: Host.E.Muted = !Host.E.Muted; RaiseState(); UpdateTray(); break;
                case 4:
                    if (form != null && form.Visible && Form.ActiveForm == form) form.Hide(); else ShowWindow();
                    break;
                case 5: ToggleRecording(); break;
                case 6: Host.E.StopSounds(); break;
            }
        }

        // ---------- цикл ----------
        float updateT = 10;
        void Tick(object sender, EventArgs e)
        {
            // «Натисни й говори»: стан клавіші чи кнопки миші
            if (Host.PttEnabled && !hotkeysSuspended)
                Host.PttDown = (Native.GetAsyncKeyState(S.PttKey) & 0x8000) != 0;
            WatchAudio();
            TrialTick();
            if (S.AutoUpdate && Updater.Available)
            {
                updateT -= 0.02f;
                if (updateT <= 0) { updateT = 10 * 60; CheckUpdates(false); }      // кожні 10 хвилин
            }
        }

        // ---------- вікно й значок ----------
        public void ShowWindow()
        {
            if (form == null || form.IsDisposed) form = new MainForm(this);
            if (!form.Visible) form.Show();
            // відкрили вікно — заодно глянемо, чи не вийшла нова версія (не частіше ніж раз на хвилину)
            if (S.AutoUpdate && Updater.Available && updateT < 10 * 60 - 60) updateT = 1;
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Activate();
        }

        public void OnWindowHidden()
        {
            if (hiddenHint) return;
            hiddenHint = true;
            tray.ShowBalloonTip(5000, "Тембр працює далі", "Вікно закрито, але голос і далі змінюється. Значок біля годинника відкриє програму.", ToolTipIcon.Info);
        }

        ContextMenuStrip BuildMenu()
        {
            var m = new ContextMenuStrip();
            var open = new ToolStripMenuItem("Відкрити «Тембр»") { Font = new Font(SystemFonts.MenuFont, FontStyle.Bold) };
            open.Click += (s, e) => ShowWindow();
            m.Items.Add(open);
            miOn = new ToolStripMenuItem("Ефекти голосу") { CheckOnClick = true, Checked = S.On };
            miOn.CheckedChanged += (s, e) => { if (S.On != miOn.Checked) { S.On = miOn.Checked; Changed(); } };
            m.Items.Add(miOn);
            miMute = new ToolStripMenuItem("Мікрофон вимкнено") { CheckOnClick = true };
            miMute.CheckedChanged += (s, e) => { Host.E.Muted = miMute.Checked; RaiseState(); };
            m.Items.Add(miMute);
            var voices = new ToolStripMenuItem("Голос");
            voices.DropDownOpening += (s, e) =>
            {
                voices.DropDownItems.Clear();
                foreach (var v in Voices)
                {
                    var vv = v;
                    var it = new ToolStripMenuItem(v.Name) { Checked = v == Selected };
                    it.Click += (o, a) => SelectVoice(vv);
                    voices.DropDownItems.Add(it);
                }
            };
            voices.DropDownItems.Add("…");
            m.Items.Add(voices);
            m.Items.Add(new ToolStripSeparator());
            var exit = new ToolStripMenuItem("Вийти");
            exit.Click += (s, e) => Exit();
            m.Items.Add(exit);
            return m;
        }

        public void UpdateTray()
        {
            string t = "Тембр — " + (Host.E.Muted ? "мікрофон вимкнено" : S.On ? Selected.Name : "без ефектів");
            tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
            if (miOn != null && miOn.Checked != S.On) miOn.Checked = S.On;
            if (miMute != null && miMute.Checked != Host.E.Muted) miMute.Checked = Host.E.Muted;
        }

        // ---------- оновлення ----------
        public string UpdateState { get; private set; } = "";
        public bool UpdateReady => pending != null;
        public bool UpdateBusy { get; private set; }
        Updater.Info pending;
        bool checking;
        void RaiseUpdate() { var h = UpdateChanged; if (h != null) h(); }

        public void CheckUpdates(bool manual)
        {
            if (checking || UpdateBusy || !Updater.Available) return;
            checking = true;
            if (manual) { UpdateState = "Перевіряю…"; RaiseUpdate(); }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Updater.Info info = null; string err = null;
                try { info = Updater.Check(License.IsDev && S.Beta); } catch (Exception ex) { err = ex.Message; }
                try
                {
                    invoker.BeginInvoke(new Action(() =>
                    {
                        checking = false;
                        if (err != null) Log.W("Перевірка оновлень: " + err);
                        if (err != null) { if (manual) UpdateState = "Не вдалося перевірити: немає зв'язку з GitHub."; }
                        else if (info != null && info.Build > Updater.Build)
                        {
                            pending = info;
                            Log.W("Знайдено оновлення " + info.Version);
                            UpdateState = "Доступна нова версія " + info.Version + ".";
                            if (S.AutoInstall && !manual) { RaiseUpdate(); InstallUpdate(); return; }
                            if (!manual) tray.ShowBalloonTip(6000, "Доступне оновлення", "Тембр " + info.Version + ". Відкрийте програму, щоб оновити.", ToolTipIcon.Info);
                        }
                        else UpdateState = "У вас остання версія.";
                        RaiseUpdate();
                    }));
                }
                catch { checking = false; }
            });
        }

        public void InstallUpdate()
        {
            if (pending == null || UpdateBusy) return;
            UpdateBusy = true;
            UpdateState = "Завантажую оновлення…";
            RaiseUpdate();
            var info = pending;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string path = null, err = null;
                try
                {
                    path = Updater.Download(info, pct =>
                    {
                        try { invoker.BeginInvoke(new Action(() => { UpdateState = "Завантажую оновлення… " + pct + "%"; RaiseUpdate(); })); } catch { }
                    });
                }
                catch (Exception ex) { err = ex.Message; }
                try
                {
                    invoker.BeginInvoke(new Action(() =>
                    {
                        if (err == null)
                        {
                            try { Host.Dispose(); Updater.Apply(path); Exit(); return; }
                            catch (Exception ex) { err = ex.Message; Host.Start(S); }
                        }
                        UpdateBusy = false;
                        UpdateState = "Не вдалося оновити: " + err;
                        Log.W(UpdateState);
                        RaiseUpdate();
                    }));
                }
                catch { }
            });
        }

        public void Exit() { ExitThread(); }

        /// <summary>Вийти після того, як вікно закриється.</summary>
        public void ExitLater() { try { invoker.BeginInvoke(new Action(Exit)); } catch { Exit(); } }

        protected override void ExitThreadCore()
        {
            timer.Stop();
            hotkey.Dispose();
            Host.Dispose();
            tray.Visible = false;
            tray.Dispose();
            if (form != null && !form.IsDisposed) { form.Hide(); form.Dispose(); }
            base.ExitThreadCore();
        }
    }
}
