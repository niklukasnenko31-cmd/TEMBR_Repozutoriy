using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Tembr
{
    /// <summary>
    /// Головне вікно: вузька смуга значків зліва, пошук і категорії зверху, сітка голосів по центру,
    /// панель вибраного голосу праворуч і плаваюча панель з кнопками внизу.
    /// </summary>
    class MainForm : Form
    {
        readonly App app;
        readonly Settings S;
        readonly float k;
        readonly Font fTitle, fHead, fRow, fSmall, fNav;
        readonly Panel rail, header, host, right, voicesPage, banner;
        readonly Dictionary<string, Control> pages = new Dictionary<string, Control>();
        readonly List<RailButton> rails = new List<RailButton>();
        readonly List<Action> refreshers = new List<Action>();
        readonly List<Action> voiceRefreshers = new List<Action>();
        readonly List<Chip> chips = new List<Chip>();
        readonly Timer uiTimer;
        readonly FlowLayoutPanel chipBar;
        readonly VoiceGrid grid;
        Panel chipHost;
        Chip chipL, chipR;
        int chipScroll, lastTrial;
        Toast toast;
        PromoBanner promo;
        bool promoHidden;
        readonly DockBar dock;
        readonly TextBox search;
        readonly Meter meterIn, meterOut;
        TitleButton bMax;
        RailButton devRail;
        Label licStatus, devInfo;
        TextBox licBox;
        Label updLabel; DarkButton updButton;
        Label recLabel; DarkButton recButton;
        Label voiceTitle, bannerText;
        Panel soundsPage;
        SoundGrid soundGrid;
        string soundCat = "Усі", soundView = "";
        readonly List<Chip> soundChips = new List<Chip>();
        // права панель
        Control bigAvatar;
        readonly List<Action> layouts = new List<Action>();
        DarkButton favButton;
        HotkeyBox voiceKey;
        bool loading;
        string currentPage = "", category = "Усі";

        int Px(float v) => (int)Math.Round(v * k);

        /// <summary>Розкладка, яка виконується і при зміні розміру, і одразу після відкриття вікна.</summary>
        void OnSize(Control c, Action a)
        {
            c.Resize += (o, e) => a();
            layouts.Add(a);
        }

        void RunLayouts() { foreach (var a in layouts) { try { a(); } catch { } } }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            RunLayouts();
            LayoutVoices();
        }

        // ---------- класичне вікно Windows ----------
        // Вікно має справжній заголовок Windows (його просто не видно), тому відкриття, згортання,
        // розгортання й закриття анімує сама система, як у звичайних програм, а ще працює прилипання до країв.
        bool closing;

        protected override void WndProc(ref Message m)
        {
            const int WM_NCCALCSIZE = 0x83, WM_DEVICECHANGE = 0x219, DBT_DEVNODES_CHANGED = 7;
            if (m.Msg == WM_DEVICECHANGE && (int)m.WParam == DBT_DEVNODES_CHANGED)
                try { BeginInvoke(new Action(() => app.DevicesChanged())); } catch { }
            if (m.Msg == WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
            {
                if (WindowState == FormWindowState.Maximized)
                {
                    // розгорнуте вікно займає рівно робочий стіл, не залазячи за краї й на панель завдань
                    var wa = Screen.FromHandle(Handle).WorkingArea;
                    var r = new Native.RECT { Left = wa.Left, Top = wa.Top, Right = wa.Right, Bottom = wa.Bottom };
                    System.Runtime.InteropServices.Marshal.StructureToPtr(r, m.LParam, false);
                }
                m.Result = IntPtr.Zero;                    // уся площа вікна — наша, без системної рамки
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (bMax != null)
            {
                bMax.Icon = WindowState == FormWindowState.Maximized ? Ico.Restore : Ico.Maximize;
                bMax.Invalidate();
            }
        }

        public MainForm(App a)
        {
            app = a; S = a.S;
            using (var gr = CreateGraphics()) k = gr.DpiX / 96f;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            Text = "Тембр";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            BackColor = Theme.Bg; ForeColor = Theme.Ink;
            fTitle = new Font("Segoe UI Semibold", 17f);
            fHead = new Font("Segoe UI Semibold", 12f);
            fRow = new Font("Segoe UI", 10.5f);
            fSmall = new Font("Segoe UI", 9f);
            fNav = new Font("Segoe UI Semibold", 10.5f);
            Font = fRow;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Px(1240), Px(780));

            host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            right = new Panel { Dock = DockStyle.Right, Width = Px(320), BackColor = Theme.Side };
            header = new Panel { Dock = DockStyle.Top, Height = Px(54), BackColor = Theme.Side };
            rail = new Panel { Dock = DockStyle.Left, Width = Px(72), BackColor = Theme.Side };
            Controls.Add(host); Controls.Add(right); Controls.Add(rail); Controls.Add(header);
            BuildFooter();

            search = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Card, ForeColor = Theme.Ink, Font = fRow };
            BuildHeader();
            BuildRail();

            // ---- сторінка голосів ----
            voicesPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
            host.Controls.Add(voicesPage);
            pages["Голоси"] = voicesPage;

            banner = new Panel { BackColor = Color.FromArgb(46, 26, 60) };
            bannerText = new Label { Font = fRow, ForeColor = Theme.Ink, BackColor = Color.FromArgb(46, 26, 60), AutoSize = false,
                Text = "Щоб вас чули в іграх і Discord, потрібен віртуальний мікрофон. " +
                       "Натисніть «Встановити»: програма сама завантажить і встановить безкоштовний VB-Cable." };
            var bDl = new DarkButton { Text = "Встановити", Primary = true, Font = fSmall, BackColor = Color.FromArgb(46, 26, 60) };
            var bRe = new DarkButton { Text = "Перевірити знову", Font = fSmall, BackColor = Color.FromArgb(46, 26, 60) };
            bDl.Click += (o, e) => InstallCable();
            bRe.Click += (o, e) => app.RestartAudio();
            banner.Controls.AddRange(new Control[] { bannerText, bDl, bRe });
            OnSize(banner, () =>
            {
                bDl.SetBounds(banner.Width - Px(196), Px(12), Px(180), Px(36));
                bRe.SetBounds(banner.Width - Px(196), Px(54), Px(180), Px(32));
                bannerText.SetBounds(Px(18), Px(10), banner.Width - Px(230), banner.Height - Px(20));
            });
            voicesPage.Controls.Add(banner);

            promo = new PromoBanner { SiteUrl = SiteUrl, TelegramUrl = TelegramUrl, Open = OpenUrl };
            promo.Closed = () => { promoHidden = true; promo.Visible = false; LayoutVoices(); };    // ховається до наступного запуску
            voicesPage.Controls.Add(promo);

            chipBar = new FlowLayoutPanel { BackColor = Theme.Bg, WrapContents = false, AutoScroll = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            var cats = new List<string>(Voice.Categories);
            if (License.IsDev) cats.Insert(cats.Count - 1, "Експерименти");    // сирі голоси для розробників і тестерів
            foreach (var c in cats)
            {
                var cc = c;
                var chip = new Chip { Text = c, Font = fSmall, Selected = c == category };
                chip.Size = new Size(TextRenderer.MeasureText(c, fSmall).Width + Px(28), Px(34));
                chip.Margin = new Padding(0, 0, Px(8), 0);
                chip.Click += (o, e) => { category = cc; foreach (var ch in chips) { ch.Selected = ch.Text == cc; ch.Invalidate(); } FillGrid(); };
                chips.Add(chip);
                chipBar.Controls.Add(chip);
            }
            // категорій багато: показуємо стрілки й прокручуємо рядок, як у Voicemod
            chipHost = new Panel { BackColor = Theme.Bg };
            chipHost.Controls.Add(chipBar);
            chipL = new Chip { Text = "‹", Font = fRow, Size = new Size(Px(34), Px(34)) };
            chipR = new Chip { Text = "›", Font = fRow, Size = new Size(Px(34), Px(34)) };
            chipL.Click += (o, e) => ScrollChips(-Px(240));
            chipR.Click += (o, e) => ScrollChips(Px(240));
            chipHost.Controls.Add(chipL); chipHost.Controls.Add(chipR);
            chipL.BringToFront(); chipR.BringToFront();
            voicesPage.Controls.Add(chipHost);

            toast = new Toast { Font = fRow };
            host.Controls.Add(toast);            // поверх будь-якої сторінки
            app.Notice += t => { PlaceToast(); toast.Show(t); };

            grid = new VoiceGrid
            {
                Font = fSmall, TileW = Px(110), TileH = Px(132), Gap = Px(8), GapY = Px(4), BottomPad = Px(150), BarW = Px(10), Step = Px(120)
            };
            grid.VoiceClick += v => app.SelectVoice(v);
            grid.AddClick += () => ShowPage("Конструктор");
            voicesPage.Controls.Add(grid);

            dock = new DockBar
            {
                FxOn = () => S.On, MicMuted = () => app.Host.E.Muted, Hearing = () => S.Monitor,
                Level = () => app.Host.E.OutLevel,
                FxClick = () => { S.On = !S.On; app.Changed(); },
                MicClick = () => { app.Host.E.Muted = !app.Host.E.Muted; app.UpdateTray(); app.RaiseState(); },
                HearClick = () => app.ToggleMonitor()
            };
            voicesPage.Controls.Add(dock);
            dock.BringToFront();
            OnSize(voicesPage, LayoutVoices);
            search.TextChanged += (o, e) =>
            {
                if (currentPage == "Саундборд") { FillSounds(); return; }      // на саундборді пошук шукає звуки
                if (currentPage != "Голоси") ShowPage("Голоси");
                FillGrid();
            };

            // ---- права панель ----
            BuildRight();
            meterIn = new Meter { Label = "Мікрофон", Font = fSmall, BackColor = Theme.Side, Level = () => app.Host.E.InLevel };
            meterOut = new Meter { Label = "Вихід", Font = fSmall, BackColor = Theme.Side, Level = () => app.Host.E.OutLevel };
            right.Controls.Add(meterIn); right.Controls.Add(meterOut);

            // ---- інші сторінки ----
            BuildSoundboard();
            BuildEditor();
            BuildClean();
            BuildDevices();
            BuildPtt();
            BuildHotkeys();
            BuildRecord();
            BuildUpdates();
            BuildSystem();
            BuildLicense();
            BuildDev();
            BuildAbout();

            FillGrid();
            ShowPage("Голоси");

            app.VoiceChanged += OnVoiceChanged;
            app.StateChanged += OnState;
            app.UpdateChanged += UpdateInfo;
            uiTimer = new Timer { Interval = 33 };
            uiTimer.Tick += (o, e) =>
            {
                if (!Visible || WindowState == FormWindowState.Minimized) return;
                meterIn.Tick(); meterOut.Tick();
                if (currentPage == "Голоси") dock.Invalidate();
                int tl = app.TrialLeft;
                if (tl != lastTrial) { lastTrial = tl; card.Invalidate(); }
            };
            uiTimer.Start();
            Refresh2();
            OnState();
            UpdateInfo();
        }

        // ---------- заголовок і смуга значків ----------
        void BuildHeader()
        {
            var appIcon = new PictureBox { Size = new Size(Px(26), Px(26)), Location = new Point(Px(22), Px(14)), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Side };
            try { appIcon.Image = (Icon ?? SystemIcons.Application).ToBitmap(); } catch { }
            var title = new Label { Text = "ТЕМБР", Font = fHead, ForeColor = Theme.Ink, AutoSize = true, Location = new Point(Px(56), Px(15)), BackColor = Theme.Side };
            var searchBox = new Panel { BackColor = Theme.Card, Location = new Point(Px(140), Px(10)), Size = new Size(Px(360), Px(34)) };
            var lens = new PictureBox { BackColor = Theme.Card, Location = new Point(Px(10), Px(8)), Size = new Size(Px(18), Px(18)) };
            lens.Paint += (o, e) => { e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; using (var p = new Pen(Theme.Mute, 1.6f)) { e.Graphics.DrawEllipse(p, 1, 1, lens.Width * 0.6f, lens.Width * 0.6f); e.Graphics.DrawLine(p, lens.Width * 0.55f, lens.Width * 0.55f, lens.Width - 2, lens.Width - 2); } };
            search.Location = new Point(Px(36), Px(7)); search.Width = Px(310);
            var ph = new Label { Text = "Пошук голосу", Font = fRow, ForeColor = Theme.Mute, BackColor = Theme.Card, AutoSize = true, Location = new Point(Px(34), Px(6)) };
            ph.Click += (o, e) => search.Focus();
            search.TextChanged += (o, e) => ph.Visible = search.Text.Length == 0;
            searchBox.Controls.AddRange(new Control[] { lens, search, ph });
            ph.BringToFront();
            searchBox.Paint += (o, e) => { };
            searchBox.Resize += (o, e) => { using (var p = Theme.Round(new RectangleF(0, 0, searchBox.Width, searchBox.Height), Px(8))) searchBox.Region = new Region(p); };

            var bClose = new TitleButton { Icon = Ico.Close, Size = new Size(Px(52), Px(54)), BackColor = Theme.Side };
            bMax = new TitleButton { Icon = Ico.Maximize, Size = new Size(Px(52), Px(54)), BackColor = Theme.Side };
            var bMin = new TitleButton { Icon = Ico.Minimize, Size = new Size(Px(52), Px(54)), BackColor = Theme.Side };
            var tips = new ToolTip();
            tips.SetToolTip(bMin, "Згорнути");
            tips.SetToolTip(bMax, "На весь екран / звичайне вікно");
            tips.SetToolTip(bClose, "Закрити програму: голос стане звичайним");
            bClose.Click += (o, e) => Close();
            bMax.Click += (o, e) => ToggleMax();
            bMin.Click += (o, e) => WindowState = FormWindowState.Minimized;
            header.Controls.AddRange(new Control[] { appIcon, title, searchBox, bMin, bMax, bClose });
            OnSize(header, () =>
            {
                bClose.Location = new Point(header.Width - bClose.Width, 0);
                bMax.Location = new Point(bClose.Left - bMax.Width, 0);
                bMin.Location = new Point(bMax.Left - bMin.Width, 0);
            });
            foreach (Control c in new Control[] { header, title, appIcon })
                c.MouseDown += (o, e) =>
                {
                    if (e.Button != MouseButtons.Left) return;
                    if (e.Clicks >= 2) { ToggleMax(); return; }
                    Native.ReleaseCapture();
                    Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
                };
        }

        public const string TelegramUrl = "https://t.me/Avtor_RNP";
        public const string SiteUrl = "https://dark-poetry-e483.nik-lukasnenko31.workers.dev/";   // сайт RNP

        /// <summary>Тонкий рядок унизу вікна: «© 2026 RNP», де RNP — посилання на сайт.</summary>
        void BuildFooter()
        {
            var footer = new Panel { Dock = DockStyle.Bottom, Height = Px(26), BackColor = Theme.Side };
            var copy = new Label { Text = "© 2026", Font = fSmall, ForeColor = Theme.Mute, BackColor = Theme.Side, AutoSize = true, Location = new Point(Px(16), Px(5)) };
            var link = new LinkLabel
            {
                Text = "RNP", Font = new Font("Segoe UI Semibold", 9f), AutoSize = true, BackColor = Theme.Side,
                LinkColor = Color.FromArgb(196, 181, 253), ActiveLinkColor = Theme.Accent2, VisitedLinkColor = Color.FromArgb(196, 181, 253),
                LinkBehavior = LinkBehavior.HoverUnderline, Location = new Point(Px(16) + TextRenderer.MeasureText("© 2026", fSmall).Width, Px(5))
            };
            link.LinkClicked += (o, e) => OpenUrl(SiteUrl);
            new ToolTip().SetToolTip(link, SiteUrl);
            var ver = new Label { Text = "Версія " + Updater.VersionText, Font = fSmall, ForeColor = Theme.Mute, BackColor = Theme.Side, AutoSize = true };
            footer.Controls.AddRange(new Control[] { copy, link, ver });
            OnSize(footer, () => ver.Location = new Point(footer.Width - ver.Width - Px(16), Px(5)));
            Controls.Add(footer);
        }

        void BuildRail()
        {
            var items = new[]
            {
                Tuple.Create("Голоси", Ico.Voice), Tuple.Create("Саундборд", Ico.Speaker), Tuple.Create("Конструктор", Ico.Sliders),
                Tuple.Create("Чистий звук", Ico.Clean), Tuple.Create("Пристрої", Ico.Headphones), Tuple.Create("Налаштування", Ico.System)
            };
            var tips = new ToolTip();
            int y = Px(14);
            foreach (var it in items)
            {
                string n = it.Item1;
                var b = new RailButton { Icon = it.Item2, Text = n, BackColor = Theme.Side, Bounds = new Rectangle(0, y, Px(72), Px(56)) };
                tips.SetToolTip(b, n);
                b.Click += (o, e) => ShowPage(n);
                rail.Controls.Add(b); rails.Add(b);
                y += Px(60);
            }
            devRail = new RailButton { Icon = Ico.Code, Text = "Розробка", BackColor = Theme.Side, Bounds = new Rectangle(0, y, Px(72), Px(56)), Visible = License.IsDev };
            tips.SetToolTip(devRail, "Розробка й діагностика");
            devRail.Click += (o, e) => ShowPage("Розробка");
            rail.Controls.Add(devRail); rails.Add(devRail);
            var about = new RailButton { Icon = Ico.Info, Text = "Про програму", BackColor = Theme.Side, Size = new Size(Px(72), Px(56)), Anchor = AnchorStyles.Left | AnchorStyles.Bottom };
            tips.SetToolTip(about, "Про програму");
            about.Click += (o, e) => ShowPage("Про програму");
            rail.Controls.Add(about); rails.Add(about);
            OnSize(rail, () => about.Location = new Point(0, rail.Height - Px(70)));
        }

        void ToggleMax()
        {
            WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                // WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX: системні анімації, тінь і клік по значку на панелі завдань
                cp.Style |= 0x00C00000 | 0x00080000 | 0x00020000 | 0x00010000;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int on = 1; Native.DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }
            try { int round = 2; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // хрестик чи Alt+F4 закривають програму повністю: голос стає звичайним
            if (e.CloseReason == CloseReason.UserClosing && !closing)
            {
                // хрестик чи Alt+F4: вікно закривається як звичайне, а за ним уся програма
                closing = true;
                app.ExitLater();
            }
            uiTimer.Stop();
            app.VoiceChanged -= OnVoiceChanged; app.StateChanged -= OnState; app.UpdateChanged -= UpdateInfo;
            base.OnFormClosing(e);
        }

        void ShowPage(string name)
        {
            foreach (var p in pages.Values) p.Visible = false;
            var pg = pages[name];
            pg.Visible = true; pg.BringToFront();
            if (toast != null && toast.Visible) toast.BringToFront();

            currentPage = name;
            if (name == "Саундборд") FillSounds();
            right.Visible = name == "Голоси";
            if (pg is FlowLayoutPanel f) FitRows(f);
            foreach (var b in rails) { b.Selected = b.Text == name; b.Invalidate(); }
        }

        // ---------- сітка голосів ----------
        void LayoutVoices()
        {
            int pad = Px(24), w = voicesPage.Width - pad * 2, y = Px(16);
            banner.Visible = !app.Host.CableFound;
            if (banner.Visible) { banner.SetBounds(pad, y, w, Px(98)); y += Px(112); }
            promo.Visible = !promoHidden;
            if (promo.Visible) { promo.SetBounds(pad, y, w, Px(104)); y += Px(118); }
            chipHost.SetBounds(pad, y, w, Px(38)); y += Px(52);
            LayoutChips();
            grid.SetBounds(pad, y, w + Px(8), Math.Max(Px(100), voicesPage.Height - y));
            int dw = Px(300), dh = Px(92);
            dock.SetBounds((voicesPage.Width - dw) / 2, voicesPage.Height - dh - Px(18), dw, dh);
            dock.BringToFront();
            PlaceToast();
        }

        void PlaceToast()
        {
            if (toast == null) return;
            int tw = Math.Min(host.Width - Px(48), Px(480));
            toast.SetBounds((host.Width - tw) / 2, host.Height - Px(92) - Px(18) - Px(56), tw, Px(40));
        }

        void ScrollChips(int d) { chipScroll += d; LayoutChips(); }

        void LayoutChips()
        {
            if (chipHost == null) return;
            int w = chipHost.Width, full = chipBar.PreferredSize.Width;
            bool over = full > w;
            int max = over ? full - w + Px(40) : 0;
            chipScroll = Math.Max(0, Math.Min(max, chipScroll));
            chipBar.Location = new Point(-chipScroll + (chipScroll > 0 ? Px(40) : 0), 0);
            chipL.Visible = chipScroll > 0;
            chipR.Visible = chipScroll < max;
            chipL.Location = new Point(0, 0);
            chipR.Location = new Point(w - chipR.Width, 0);
        }

        string gridView = "";

        void FillGrid()
        {
            string q = search.Text.Trim().ToLowerInvariant();
            // нова категорія чи пошук — на початок; зміна голосу — лишаємось на місці
            string view = category + "|" + q;
            bool reset = view != gridView;
            gridView = view;
            var list = new List<VoiceGrid.Item>();
            foreach (var v in app.Voices)
            {
                if (q.Length > 0 && v.Name.ToLowerInvariant().IndexOf(q) < 0) continue;
                if (q.Length == 0 && category != "Усі")
                {
                    if (category == "Улюблені" ? !app.IsFavorite(v) : category == "Pro" ? !v.Pro : category == "Популярні" ? !v.IsPopular : v.Cat != category) continue;
                }
                int key = app.VoiceKey(v);
                list.Add(new VoiceGrid.Item
                {
                    V = v, Selected = v == app.Selected, Favorite = app.IsFavorite(v), Locked = app.Locked(v), Popular = v.IsPopular,
                    Badge = key != 0 ? Hotkeys.Text(key) : ""
                });
            }
            if (q.Length == 0 && (category == "Усі" || category == "Мої")) list.Add(new VoiceGrid.Item { IsAdd = true });
            grid.EmptyText = category == "Улюблені" ? "Тут з'являться голоси, які ви позначите сердечком." : "Нічого не знайдено.";
            grid.SetItems(list, reset);
        }

        // ---------- права панель ----------
        // Параметри голосу, які можуть з'явитися в панелі: поле, назва, мінімум, максимум, крок, формат
        static readonly object[][] QuickParams =
        {
            new object[] { "Tone", "Тон", 0f, 100f, 1f, "num" },
            new object[] { "Pitch", "Тон", -12f, 12f, 1f, "semi" },
            new object[] { "Formant", "Тембр", -12f, 12f, 1f, "semi" },
            new object[] { "Ring", "Метал", 0f, 1000f, 10f, "hz" },
            new object[] { "Distort", "Перевантаження", 0f, 1f, 0.01f, "pct" },
            new object[] { "Chorus", "Хорус", 0f, 1f, 0.01f, "pct" },
            new object[] { "Flanger", "Флэнжер", 0f, 1f, 0.01f, "pct" },
            new object[] { "Tremolo", "Тремоло", 0f, 1f, 0.01f, "pct" },
            new object[] { "Hiss", "Шум рації", 0f, 1f, 0.01f, "pct" },
            new object[] { "Echo", "Луна", 0f, 1f, 0.01f, "pct" },
            new object[] { "Reverb", "Реверберація", 0f, 1f, 0.01f, "pct" },
            new object[] { "LowCut", "Зріз низів", 0f, 1500f, 10f, "hz" },
            new object[] { "HighCut", "Зріз верхів", 0f, 8000f, 50f, "hz" },
            new object[] { "Bass", "Баси", -12f, 12f, 1f, "db" },
            new object[] { "Treble", "Верхи", -12f, 12f, 1f, "db" },
            new object[] { "Target", "Висота, Гц", 60f, 420f, 5f, "hz" },
            new object[] { "Breath", "Подих", 0f, 1f, 0.01f, "pct" },
            new object[] { "Vibrato", "Вібрато", 0f, 2f, 0.05f, "pct" },
            new object[] { "Tune", "Автотюн", 0f, 1f, 0.01f, "pct" },
            new object[] { "Harmony", "Другий голос", -12f, 12f, 1f, "semi" },
            new object[] { "HarmMix", "Гучність другого голосу", 0f, 1f, 0.01f, "pct" },
            new object[] { "Crush", "8-біт", 0f, 1f, 0.01f, "pct" },
            new object[] { "Wah", "Вау", 0f, 1f, 0.01f, "pct" },
            new object[] { "Clip", "Перегруз", 0f, 1f, 0.01f, "pct" },
        };

        static Func<float, string> Fmt(string kind)
        {
            switch (kind)
            {
                case "semi": return v => ((int)Math.Round(v)).ToString();
                case "hz": return v => v < 1 ? "вимк" : ((int)v).ToString();
                case "db": return v => ((int)Math.Round(v)).ToString();
                case "num": return v => ((int)Math.Round(v)).ToString();
                default: return v => ((int)Math.Round(v * 100)).ToString();
            }
        }

        VoiceCard card;
        FlowLayoutPanel paramList;

        void BuildRight()
        {
            card = new VoiceCard
            {
                V = () => app.Working,
                Title = () => app.Selected.Name,
                Sub = () => app.TrialLeft > 0 ? "проба Pro · ще " + app.TrialLeft + " с" : app.Host.E.Muted ? "мікрофон вимкнено" : !S.On ? "ефекти вимкнено" : app.Selected.Builtin ? (app.Selected.Pro ? "Pro · від Тембр" : "від Тембр") : "ваш голос",
                Glow = () => S.On && !app.Host.E.Muted,
                Recording = () => app.Host.Recording,
                ResetClick = () => app.ResetWorking(),
                RecordClick = () => app.ToggleRecording()
            };
            right.Controls.Add(card);
            bigAvatar = card;

            favButton = new DarkButton { Font = fSmall, BackColor = Theme.Side };
            favButton.Click += (o, e) => { app.ToggleFavorite(app.Selected); FillGrid(); };
            right.Controls.Add(favButton);
            voiceKey = new HotkeyBox { Font = fSmall, BackColor = Theme.Side, EmptyText = "⌨  Додати сполучення клавіш" };
            voiceKey.CaptureChanged += (o, e) => app.SuspendHotkeys(voiceKey.Capturing);
            voiceKey.ComboChanged += (o, e) => { app.SetVoiceKey(app.Selected, voiceKey.Combo); FillGrid(); voiceKey.Busy = app.BusyHotkeys.Contains(1000 + app.Voices.IndexOf(app.Selected)); voiceKey.Invalidate(); };
            right.Controls.Add(voiceKey);

            paramList = new FlowLayoutPanel { BackColor = Theme.Side, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            paramList.HandleCreated += (o, e) => { try { Native.SetWindowTheme(paramList.Handle, "DarkMode_Explorer", null); } catch { } };
            right.Controls.Add(paramList);

            voiceRefreshers.Add(() =>
            {
                bool fav = app.IsFavorite(app.Selected);
                favButton.Text = fav ? "♥" : "♡";
                favButton.Primary = fav; favButton.Invalidate();
                voiceKey.Combo = app.VoiceKey(app.Selected);
                voiceKey.Busy = app.BusyHotkeys.Contains(1000 + app.Voices.IndexOf(app.Selected));
                voiceKey.Invalidate();
                card.Invalidate();
                BuildParams();
            });

            OnSize(right, () =>
            {
                int pad = Px(14), w = right.Width - pad * 2, y;
                card.SetBounds(pad, pad, w, Px(250)); y = card.Bottom + Px(8);
                favButton.SetBounds(pad, y, Px(40), Px(34));
                voiceKey.SetBounds(pad + Px(48), y, w - Px(48), Px(34)); y += Px(48);
                paramList.SetBounds(pad, y, w, Math.Max(Px(60), right.Height - y - Px(104)));
                foreach (Control c in paramList.Controls) c.Width = paramList.ClientSize.Width - Px(4);
                if (meterIn != null) meterIn.SetBounds(pad, right.Height - Px(96), w, Px(36));
                if (meterOut != null) meterOut.SetBounds(pad, right.Height - Px(54), w, Px(36));
            });
        }

        /// <summary>Повзунки саме для цього голосу: гучність, тон, тембр і ті ефекти, які в ньому є.</summary>
        void BuildParams()
        {
            if (paramList == null) return;
            paramList.SuspendLayout();
            foreach (Control c in paramList.Controls) c.Dispose();
            paramList.Controls.Clear();
            int w = paramList.ClientSize.Width - Px(4);

            var vol = new SliderBar { Label = "Гучність голосу", Icon = Ico.Speaker, Min = 10, Max = 300, Step = 1, Default = 100, Font = fRow, Size = new Size(w, Px(40)), Margin = new Padding(0, 0, 0, Px(8)) };
            vol.Value = S.OutGain;
            vol.ValueChanged += (o, e) => { S.OutGain = (int)vol.Value; app.Changed(); };
            paramList.Controls.Add(vol);

            var sel = app.Selected;
            // голос може сам сказати, які повзунки показати і як їх назвати (напр. «Глибина», «Хрип»)
            var shown = new List<object[]>();
            var names = new Dictionary<string, string>();
            if (!string.IsNullOrEmpty(sel.Knobs))
                foreach (var part in sel.Knobs.Split(';'))
                {
                    var kv = part.Split(':');
                    var q = Array.Find(QuickParams, x => (string)x[0] == kv[0].Trim());
                    if (q == null) continue;
                    shown.Add(q);
                    if (kv.Length > 1) names[kv[0].Trim()] = kv[1].Trim();
                }
            else
                foreach (var q in QuickParams)
                {
                    string f = (string)q[0];
                    if (f == "Tone") continue;      // «Тон» 0…100 показується лише там, де голос сам його просить
                    if (f == "Pitch" || f == "Formant" || Math.Abs(sel.Get(f)) >= 1e-4f) shown.Add(q);
                }
            foreach (var q in shown)
            {
                string field = (string)q[0];
                float baseVal = sel.Get(field);
                string label;
                if (!names.TryGetValue(field, out label)) label = (string)q[1];
                var sb = new SliderBar
                {
                    Label = label, Min = (float)q[2], Max = (float)q[3], Step = (float)q[4], Default = baseVal,
                    Format = Fmt((string)q[5]), Font = fRow, Size = new Size(w, Px(40)), Margin = new Padding(0, 0, 0, Px(8))
                };
                sb.Value = app.Working.Get(field);
                sb.ValueChanged += (o, e) => { app.Working.Set(field, sb.Value); app.WorkingChanged(); };
                paramList.Controls.Add(sb);
            }
            var more = new LinkLabel
            {
                Text = "Усі ефекти в конструкторі →", Font = fSmall, AutoSize = true, BackColor = Theme.Side,
                LinkColor = Color.FromArgb(196, 181, 253), ActiveLinkColor = Theme.Accent2, LinkBehavior = LinkBehavior.HoverUnderline,
                Margin = new Padding(Px(2), Px(4), 0, Px(4))
            };
            more.LinkClicked += (o, e) => ShowPage("Конструктор");
            paramList.Controls.Add(more);
            paramList.ResumeLayout();
        }

        void OnVoiceChanged()
        {
            card?.Pop();
            FillGrid();
            loading = true;
            foreach (var r in voiceRefreshers) r();
            loading = false;
        }

        void OnState()
        {
            bigAvatar.Invalidate();
            dock.Invalidate();
            if (banner.Visible != !app.Host.CableFound) LayoutVoices();
            if (recLabel != null)
            {
                recLabel.Text = app.Host.Recording ? "Йде запис: " + app.Host.RecordingPath : "Записи зберігаються в «Документи → Тембр — записи».";
                recButton.Text = app.Host.Recording ? "Зупинити запис" : "Почати запис";
                recButton.Invalidate();
            }
        }

        // ---------- ключі доступу ----------
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Shift | Keys.Alt | Keys.K))
            {
                using (var d = new OwnerDialog(fRow, k)) d.ShowDialog(this);
                License.Load(S.LicenseKey);
                UpdateLicenseUi();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void BuildLicense()
        {
            var p = Page("Налаштування");
            Section(p, "Ключ доступу");
            var row = new Panel { Height = Px(118), BackColor = Theme.Card, Margin = new Padding(Px(12), Px(3), Px(12), Px(3)) };
            var t = new Label { Text = "Ключ розробника, тестера або Pro", Font = fRow, ForeColor = Theme.Ink, BackColor = Theme.Card, AutoSize = false };
            licBox = new TextBox { BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Bg, ForeColor = Theme.Ink, Font = fSmall };
            var act = new DarkButton { Text = "Активувати", Primary = true, Font = fSmall, BackColor = Theme.Card };
            var del = new DarkButton { Text = "Прибрати", Font = fSmall, BackColor = Theme.Card };
            licStatus = new Label { Font = fSmall, ForeColor = Theme.Mute, BackColor = Theme.Card, AutoSize = false };
            row.Controls.AddRange(new Control[] { t, licBox, act, del, licStatus });
            row.Resize += (o, e) =>
            {
                t.SetBounds(Px(16), Px(12), row.Width - Px(32), Px(24));
                del.SetBounds(row.Width - Px(116), Px(42), Px(100), Px(32));
                act.SetBounds(del.Left - Px(130), Px(42), Px(122), Px(32));
                licBox.SetBounds(Px(16), Px(46), act.Left - Px(28), Px(26));
                licStatus.SetBounds(Px(16), Px(82), row.Width - Px(32), Px(26));
            };
            act.Click += (o, e) =>
            {
                string err;
                var info = License.Verify(licBox.Text, out err);
                if (info == null) { licStatus.ForeColor = Color.FromArgb(255, 130, 130); licStatus.Text = "Не вдалося: " + err + "."; return; }
                S.LicenseKey = licBox.Text.Trim(); S.Save();
                License.Load(S.LicenseKey);
                UpdateLicenseUi();
            };
            del.Click += (o, e) => { S.LicenseKey = ""; S.Save(); licBox.Text = ""; License.Load(""); UpdateLicenseUi(); };
            p.Controls.Add(row);
            UpdateLicenseUi();
        }

        void UpdateLicenseUi()
        {
            if (grid != null) FillGrid();       // замочки Pro-голосів залежать від ключа
            FillSounds();
            if (licStatus == null) return;
            var c = License.Current;
            licBox.Text = S.LicenseKey;
            if (c != null)
            {
                licStatus.ForeColor = Color.FromArgb(94, 234, 212);
                licStatus.Text = "Активовано: " + c.RoleText + " · " + c.Name + (c.Expires.HasValue ? " · до " + c.Expires.Value.ToString("dd.MM.yyyy") : "");
            }
            else
            {
                licStatus.ForeColor = License.Error.Length > 0 ? Color.FromArgb(255, 130, 130) : Theme.Mute;
                licStatus.Text = License.Error.Length > 0 ? "Ключ не діє: " + License.Error + "." : "Ключ не введено.";
            }
            if (devRail != null) devRail.Visible = License.IsDev;
            if (!License.IsDev && currentPage == "Розробка") ShowPage("Голоси");
        }

        // ---------- розробка ----------
        void BuildDev()
        {
            var p = Page("Розробка");
            Section(p, "Розробка й діагностика");
            devInfo = new Label
            {
                Font = new Font("Consolas", 9.5f), ForeColor = Theme.Ink, BackColor = Theme.Card, AutoSize = false,
                Padding = new Padding(Px(16), Px(12), Px(16), Px(12)), Margin = new Padding(Px(12), Px(3), Px(12), Px(3)), Height = Px(330)
            };
            p.Controls.Add(devInfo);
            ButtonRow(p, "Оновити діагностику", null, "Оновити", () => devInfo.Text = Diagnostics());
            ButtonRow(p, "Звіт для розробників", "Копіює діагностику, щоб надіслати в чат команди", "Копіювати", () =>
            {
                try { Clipboard.SetText(Diagnostics()); Msg("Звіт скопійовано. Вставте його в повідомлення розробникам."); } catch { }
            }, true);
            ButtonRow(p, "Повідомити про баг", "Опишіть, що сталося: діагностика й журнал додадуться самі", "Повідомити", () =>
            {
                using (var d = new BugReportDialog(Diagnostics, fRow, k)) d.ShowDialog(this);
            }, true);
            ButtonRow(p, "Перезапустити звук", null, "Перезапустити", () => { app.RestartAudio(); devInfo.Text = Diagnostics(); });
            Section(p, "Звук наживо");
            var chart = new LiveChart { Font = fSmall, Height = Px(190), Margin = new Padding(Px(12), Px(3), Px(12), Px(3)),
                Latency = () => app.Host.LatencyMs, Underruns = () => app.Host.Underruns };
            p.Controls.Add(chart);
            Section(p, "Перегляд");
            ToggleRow(p, "Показати як без Pro", "Бачити замочки й 15-секундну пробу так, як їх бачать звичайні люди", () => S.PreviewFree,
                v => { S.PreviewFree = v; S.Save(); License.PreviewFree = v; FillGrid(); FillSounds(); card?.Invalidate(); });
            Section(p, "Бета-версії");
            ToggleRow(p, "Отримувати бета-версії", "Нові збірки приходять вам одразу, ще до того, як їх отримають усі", () => S.Beta, v => { S.Beta = v; S.Save(); app.CheckUpdates(true); });
            if (License.IsDeveloper) BuildDevTools(p);
            Section(p, "Що дає ваш ключ");
            InfoText(p, "Тестер:\n" +
                        "• Бета-версії раніше за всіх (перемикач вище).\n" +
                        "• Усі Pro-функції безкоштовно, коли вони з'являться.\n" +
                        "• Категорія «Експерименти» з сирими голосами: перевіряйте й кажіть, що залишити.\n" +
                        "• Діагностика, графік звуку наживо, журнал подій і звіт про баг одним кліком.\n\n" +
                        "Розробник — усе те саме, плюс:\n" +
                        "• Код голосу: налаштуйте голос у Конструкторі й скопіюйте готовий рядок коду.\n" +
                        "• Обмін голосами між розробниками через буфер обміну.\n" +
                        "• Тестовий тон, щоб перевірити кабель без мікрофона, і швидкий доступ до журналу.");
            ButtonRow(p, "Папка налаштувань і логів", null, "Відкрити", () =>
            {
                try { Directory.CreateDirectory(Settings.FolderPath); Process.Start("explorer.exe", Settings.FolderPath); } catch { }
            });
            InfoText(p, "Розділ видно лише з ключем розробника чи тестера. Знайшли помилку — скопіюйте звіт, опишіть, що робили, і надішліть разом зі скриншотом.");
            p.VisibleChanged += (o, e) => { if (p.Visible) devInfo.Text = Diagnostics(); };
        }

        /// <summary>Інструменти лише для розробників.</summary>
        void BuildDevTools(FlowLayoutPanel p)
        {
            Section(p, "Для розробників");
            ButtonRow(p, "Код поточного голосу", "Налаштуйте голос у Конструкторі, а тут скопіюйте рядок коду, щоб додати його у вбудовані", "Копіювати код", () =>
            {
                var v = app.Working;
                try { Clipboard.SetText(v.ToCode() + Environment.NewLine + "// " + v.Serialize()); } catch { }
                Msg("Код голосу «" + v.Name + "» скопійовано.\nДругий рядок можна передати іншому розробнику: він вставить його кнопкою «Вставити голос».");
            }, true);
            ButtonRow(p, "Вставити голос", "Завантажує голос, скопійований іншим розробником, у Конструктор", "Вставити", () =>
            {
                string t = "";
                try { t = Clipboard.GetText(); } catch { }
                string line = null;
                foreach (var l in t.Split('\n'))
                {
                    string s = l.Trim();
                    if (s.StartsWith("//")) s = s.Substring(2).Trim();
                    if (s.Contains("|") && s.Contains("=")) { line = s; break; }
                }
                if (line == null) { Msg("У буфері обміну немає голосу. Скопіюйте його кнопкою «Копіювати код»."); return; }
                var nv = Voice.Parse(line);
                foreach (var k in Voice.ParamKeys) app.Working.Set(k, nv.Get(k));
                app.WorkingChanged();
                OnVoiceChanged();
                Log.W("Розробник вставив голос «" + nv.Name + "»");
                Msg("Голос «" + nv.Name + "» завантажено. Відкрийте Конструктор, щоб зберегти його чи підправити.");
            });
            ButtonRow(p, "Тестовий тон", "2 секунди сигналу 440 Гц у віртуальний мікрофон: перевірка кабелю без мікрофона", "Відтворити", () =>
            {
                var tone = new float[Engine.SR * 2];
                for (int i = 0; i < tone.Length; i++)
                {
                    float env = Math.Min(1f, Math.Min(i, tone.Length - i) / 2400f);    // плавний початок і кінець, без клацань
                    tone[i] = (float)Math.Sin(2 * Math.PI * 440 * i / Engine.SR) * 0.3f * env;
                }
                app.Host.E.Play(tone, 1);
            });
            ButtonRow(p, "Журнал подій", "Відкриває log.txt у Блокноті", "Відкрити", () =>
            {
                try { if (!File.Exists(Log.FilePath)) Log.W("Журнал створено"); Process.Start("notepad.exe", "\"" + Log.FilePath + "\""); } catch { }
            });
        }

        string Diagnostics()
        {
            var h = app.Host; var e = h.E; var v = app.Working;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Тембр " + Updater.VersionText + "   репозиторій: " + (Updater.Repo.Length > 0 ? Updater.Repo : "—"));
            sb.AppendLine("Windows: " + Environment.OSVersion.VersionString + (Environment.Is64BitOperatingSystem ? " x64" : " x86") + "   .NET " + Environment.Version);
            sb.AppendLine("Ключ: " + (License.Current != null ? License.Current.RoleText + " · " + License.Current.Name : "немає"));
            sb.AppendLine();
            sb.AppendLine("Звук: " + (h.Running ? "працює" : "зупинено") + (h.Error.Length > 0 ? "   помилка: " + h.Error : ""));
            sb.AppendLine("Мікрофон: " + h.InputName);
            sb.AppendLine("Вихід:    " + (h.OutputName.Length > 0 ? h.OutputName : "—") + (h.CableFound ? "   (віртуальний кабель)" : "   (кабель не знайдено)"));
            sb.AppendLine("Навушники: " + (S.Monitor ? h.MonitorName : "вимкнено"));
            sb.AppendLine("Вихід звуку: " + app.Host.OutStats);
            sb.AppendLine("Сторож звуку: перезапусків " + app.Host.Restarts + ", мікрофон мовчить " + unchecked(Environment.TickCount - app.Host.LastData) + " мс, працює " + (app.Host.Running ? "так" : "ні"));
            sb.AppendLine("Частота " + Engine.SR + " Гц, блок " + AudioHost.Block + " семплів, низька затримка: " + (S.LowLatency ? "так" : "ні"));
            sb.AppendLine("Рівень: вхід " + e.InLevel.ToString("0.000") + ", вихід " + e.OutLevel.ToString("0.000") + (e.Muted ? "   мікрофон вимкнено" : ""));
            sb.AppendLine();
            sb.AppendLine("Голос: " + app.Selected.Name + (S.On ? "" : "   (ефекти вимкнено)"));
            sb.AppendLine("  " + v.Serialize());
            sb.AppendLine("Голосів: " + app.Voices.Count + ", звуків: " + app.Sounds.Count + ", зайнятих клавіш: " + app.BusyHotkeys.Count);
            sb.AppendLine();
            sb.AppendLine("Усі мікрофони: " + string.Join("; ", Devices.Inputs()));
            sb.AppendLine("Усі виходи: " + string.Join("; ", Devices.Outputs()));
            return sb.ToString();
        }

        public void InstallCable()
        {
            using (var d = new CableDialog(app, fRow, k)) d.ShowDialog(this);
            LayoutVoices();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // перший запуск без віртуального мікрофона: одразу пропонуємо встановити
            if (!app.Host.CableFound && !S.CableAsked)
                BeginInvoke(new Action(InstallCable));
        }

        static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        // ---------- будівельні блоки ----------
        FlowLayoutPanel Page(string name)
        {
            Control existing;
            if (pages.TryGetValue(name, out existing) && existing is FlowLayoutPanel ef) return ef;
            var p = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
                BackColor = Theme.Bg, Padding = new Padding(Px(8), 0, Px(8), Px(24)), Visible = false
            };
            p.Resize += (o, e) => FitRows(p);
            p.HandleCreated += (o, e) => { try { Native.SetWindowTheme(p.Handle, "DarkMode_Explorer", null); } catch { } };
            host.Controls.Add(p);
            pages[name] = p;
            return p;
        }

        void FitRows(FlowLayoutPanel p)
        {
            int w = p.ClientSize.Width - p.Padding.Horizontal - Px(26);
            foreach (Control c in p.Controls) c.Width = Math.Max(Px(320), w);
        }

        void Section(FlowLayoutPanel p, string text)
        {
            p.Controls.Add(new Label
            {
                Text = text, Font = fHead, ForeColor = Theme.Gold, AutoSize = false, Height = Px(40),
                TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(Px(12), Px(8), Px(12), Px(4))
            });
        }

        Panel Row(FlowLayoutPanel page, string title, string desc, Control ctl, int ctlW, int ctlH)
        {
            var p = new Panel { Height = Px(desc == null ? 54 : 70), BackColor = Theme.Card, Margin = new Padding(Px(12), Px(3), Px(12), Px(3)) };
            var t = new Label { Text = title, Font = fRow, ForeColor = Theme.Ink, AutoSize = false, BackColor = Theme.Card };
            var d = desc == null ? null : new Label { Text = desc, Font = fSmall, ForeColor = Theme.Mute, AutoSize = false, BackColor = Theme.Card };
            ctl.Size = new Size(Px(ctlW), Px(ctlH));
            if (!(ctl is ComboBox)) ctl.BackColor = Theme.Card;
            p.Controls.Add(t);
            if (d != null) p.Controls.Add(d);
            p.Controls.Add(ctl);
            p.Resize += (o, e) =>
            {
                ctl.Location = new Point(p.Width - ctl.Width - Px(16), (p.Height - ctl.Height) / 2);
                int tw = Math.Max(Px(80), ctl.Left - Px(32));
                t.SetBounds(Px(16), desc == null ? (p.Height - Px(24)) / 2 : Px(12), tw, Px(24));
                if (d != null) d.SetBounds(Px(16), Px(38), tw, Px(22));
            };
            page.Controls.Add(p);
            return p;
        }

        void ToggleRow(FlowLayoutPanel page, string title, string desc, Func<bool> get, Action<bool> set, List<Action> refs = null)
        {
            var t = new Toggle();
            t.CheckedChanged += (o, e) => { if (loading) return; set(t.Checked); };
            (refs ?? refreshers).Add(() => t.Checked = get());
            Row(page, title, desc, t, 52, 28);
        }

        void SliderRow(FlowLayoutPanel page, string title, string desc, int min, int max, Func<int> get, Action<int> set,
            Func<int, string> fmt = null, int step = 5, List<Action> refs = null)
        {
            var s = new Slider { Min = min, Max = max, Step = step, Font = fRow };
            if (fmt != null) s.Format = fmt;
            s.ValueChanged += (o, e) => { if (loading) return; set(s.Value); };
            (refs ?? refreshers).Add(() => s.Value = get());
            Row(page, title, desc, s, 320, 32);
        }

        void ButtonRow(FlowLayoutPanel page, string title, string desc, string btn, Action click, bool primary = false)
        {
            var b = new DarkButton { Text = btn, Font = fRow, Primary = primary };
            b.Click += (o, e) => click();
            Row(page, title, desc, b, 220, 36);
        }

        void InfoText(FlowLayoutPanel page, string text)
        {
            var l = new Label
            {
                Text = text, Font = fRow, ForeColor = Theme.Ink, BackColor = Theme.Card, AutoSize = false,
                Padding = new Padding(Px(16), Px(12), Px(16), Px(12)), Margin = new Padding(Px(12), Px(3), Px(12), Px(3))
            };
            l.Resize += (o, e) =>
            {
                var sz = TextRenderer.MeasureText(l.Text, l.Font, new Size(l.Width - l.Padding.Horizontal, 0), TextFormatFlags.WordBreak);
                int h = sz.Height + l.Padding.Vertical + Px(4);
                if (l.Height != h) l.Height = h;
            };
            page.Controls.Add(l);
        }

        void Refresh2()
        {
            loading = true;
            foreach (var r in refreshers) r();
            foreach (var r in voiceRefreshers) r();
            loading = false;
        }

        // Повзунок параметра поточного голосу
        void VoiceSlider(FlowLayoutPanel p, string title, string desc, string field, float min, float max, float scale, Func<int, string> fmt)
        {
            SliderRow(p, title, desc, (int)(min * scale), (int)(max * scale),
                () => (int)Math.Round(app.Working.Get(field) * scale),
                v => { app.Working.Set(field, v / scale); app.WorkingChanged(); },
                fmt, 1, voiceRefreshers);
        }

        void VoiceToggle(FlowLayoutPanel p, string title, string desc, string field)
        {
            ToggleRow(p, title, desc, () => app.Working.Get(field) > 0.5f, v => { app.Working.Set(field, v ? 1 : 0); app.WorkingChanged(); }, voiceRefreshers);
        }

        static string Semi(int v) => v == 0 ? "0" : (v > 0 ? "+" : "") + v + " пт";
        static string Pct(int v) => v == 0 ? "вимк." : v + "%";
        static string Db(int v) => (v > 0 ? "+" : "") + v + " дБ";

        // ---------- конструктор ----------
        void BuildEditor()
        {
            var p = Page("Конструктор");
            var top = new Panel { Height = Px(118), BackColor = Theme.Card, Margin = new Padding(Px(12), Px(16), Px(12), Px(3)) };
            voiceTitle = new Label { Font = fTitle, ForeColor = Theme.Ink, BackColor = Theme.Card, AutoSize = false };
            var hint = new Label { Font = fSmall, ForeColor = Theme.Mute, BackColor = Theme.Card, AutoSize = false,
                Text = "Зміни звучать одразу. Щоб не загубити їх, збережіть голос." };
            var bSave = new DarkButton { Text = "Зберегти", Primary = true, Font = fSmall };
            var bNew = new DarkButton { Text = "Зберегти як новий", Font = fSmall };
            var bRen = new DarkButton { Text = "Перейменувати", Font = fSmall };
            var bDel = new DarkButton { Text = "Видалити", Font = fSmall };
            var bReset = new DarkButton { Text = "Скасувати зміни", Font = fSmall };
            var btns = new[] { bSave, bNew, bRen, bDel, bReset };
            foreach (var b in btns) { b.BackColor = Theme.Card; top.Controls.Add(b); }
            top.Controls.Add(voiceTitle); top.Controls.Add(hint);
            top.Resize += (o, e) =>
            {
                voiceTitle.SetBounds(Px(16), Px(10), top.Width - Px(32), Px(36));
                hint.SetBounds(Px(16), Px(46), top.Width - Px(32), Px(20));
                int x = Px(16);
                foreach (var b in btns)
                {
                    int w = TextRenderer.MeasureText(b.Text, b.Font).Width + Px(32);
                    b.SetBounds(x, Px(72), w, Px(34)); x += w + Px(8);
                }
            };
            bSave.Click += (o, e) =>
            {
                if (ProBlocked()) return;
                if (app.Selected.Builtin) { var n = Prompt("Назва нового голосу", app.Selected.Name + " (мій)"); if (n != null) app.SaveWorkingAsNew(n); }
                else app.SaveWorking();
            };
            bNew.Click += (o, e) => { if (ProBlocked()) return; var n = Prompt("Назва нового голосу", app.Selected.Name + " 2"); if (n != null) app.SaveWorkingAsNew(n); };
            bRen.Click += (o, e) =>
            {
                if (app.Selected.Builtin) { Msg("Вбудовані голоси не можна перейменувати. Збережіть копію як новий голос."); return; }
                var n = Prompt("Нова назва", app.Selected.Name); if (n != null) app.RenameSelected(n);
            };
            bDel.Click += (o, e) =>
            {
                if (app.Selected.Builtin) { Msg("Вбудовані голоси не можна видалити."); return; }
                if (MessageBox.Show(this, "Видалити голос «" + app.Selected.Name + "»?", "Тембр", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    app.DeleteSelected();
            };
            bReset.Click += (o, e) => app.ResetWorking();
            voiceRefreshers.Add(() => voiceTitle.Text = app.Selected.Name + (app.Selected.Builtin ? "  ·  вбудований" : ""));
            p.Controls.Add(top);

            Section(p, "Висота й тембр");
            VoiceSlider(p, "Висота голосу", "Вище чи нижче, у півтонах", "Pitch", -12, 12, 1, Semi);
            VoiceSlider(p, "Тембр (форманти)", "Вліво — більший, «дорослий» голос, вправо — менший, дитячий", "Formant", -12, 12, 1, Semi);
            VoiceSlider(p, "Тон (як у Voicemod)", "Один повзунок: 50 — ваш голос, вліво — нижче й «більше», вправо — вище", "Tone", 0, 100, 1, v => v.ToString());
            VoiceSlider(p, "Бажана висота", "Середня висота нового голосу: ~110 Гц чоловічий, ~210 Гц жіночий, ~290 Гц дитячий. Працює з будь-яким голосом", "Target", 0, 420, 1, v => v == 0 ? "вимк." : v + " Гц");
            VoiceSlider(p, "Подих", "Легкий видих у голосі: робить жіночі й літні голоси живішими", "Breath", 0, 1, 100, Pct);
            VoiceToggle(p, "Робот", "Монотонний металевий голос", "Robot");
            VoiceToggle(p, "Шепіт", "Голос без тону, як пошепки", "Whisper");
            Section(p, "Музика");
            VoiceSlider(p, "Автотюн", "Підтягує голос до нот: 100% — чітко, як у треках", "Tune", 0, 1, 100, Pct);
            VoiceSlider(p, "Вібрато", "Голос «пливе» вгору-вниз, у сотих півтону", "Vibrato", 0, 2, 100, v => v == 0 ? "вимк." : (v / 100f).ToString("0.00") + " пт");
            VoiceSlider(p, "Швидкість вібрато", null, "VibRate", 0.5f, 12, 10, v => (v / 10f).ToString("0.0") + " Гц");
            VoiceSlider(p, "Другий голос", "Ще один голос поруч: −12 — октава нижче, +7 — квінта вище", "Harmony", -12, 12, 1, v => v == 0 ? "вимк." : Semi(v));
            VoiceSlider(p, "Гучність другого голосу", null, "HarmMix", 0, 1, 100, Pct);
            Section(p, "Ефекти");
            VoiceSlider(p, "Металевий відтінок", "Кільцева модуляція, частота в герцах", "Ring", 0, 1000, 1, v => v == 0 ? "вимк." : v + " Гц");
            VoiceSlider(p, "Перевантаження", "Хрипкий, «розірваний» звук", "Distort", 0, 1, 100, Pct);
            VoiceSlider(p, "Хорус", "Наче говорить кілька людей", "Chorus", 0, 1, 100, Pct);
            VoiceSlider(p, "Флэнжер", "Космічне «свистіння»", "Flanger", 0, 1, 100, Pct);
            VoiceSlider(p, "Тремоло", "Голос тремтить", "Tremolo", 0, 1, 100, Pct);
            VoiceSlider(p, "Шум рації", null, "Hiss", 0, 1, 100, Pct);
            VoiceSlider(p, "8-біт", "Грубий цифровий звук старих ігор", "Crush", 0, 1, 100, Pct);
            VoiceSlider(p, "Вау-фільтр", "Звук «вау», що реагує на гучність", "Wah", 0, 1, 100, Pct);
            VoiceSlider(p, "Перегруз", "Жорстко «рве» голос, як гучномовець на максимумі", "Clip", 0, 1, 100, Pct);
            Section(p, "Простір");
            VoiceSlider(p, "Луна", null, "Echo", 0, 1, 100, Pct);
            VoiceSlider(p, "Затримка луни", null, "EchoMs", 50, 1000, 1, v => v + " мс");
            VoiceSlider(p, "Повтори луни", null, "EchoFb", 0, 0.9f, 100, v => v + "%");
            VoiceSlider(p, "Реверберація", "Відлуння приміщення", "Reverb", 0, 1, 100, Pct);
            VoiceSlider(p, "Розмір приміщення", null, "Room", 0, 1, 100, v => v + "%");
            Section(p, "Частоти");
            VoiceSlider(p, "Прибрати низи до", "Робить голос тоншим, як у рації", "LowCut", 0, 1500, 1, v => v == 0 ? "вимк." : v + " Гц");
            VoiceSlider(p, "Прибрати верхи від", "Робить голос глухим, як з-за стіни", "HighCut", 0, 8000, 1, v => v == 0 ? "вимк." : v + " Гц");
            VoiceSlider(p, "Баси", null, "Bass", -12, 12, 1, Db);
            VoiceSlider(p, "Верхи", null, "Treble", -12, 12, 1, Db);
        }

        // ---------- чистий звук ----------
        void BuildClean()
        {
            var p = Page("Чистий звук");
            Section(p, "Гучність");
            SliderRow(p, "Підсилення мікрофона", null, 10, 400, () => S.InGain, v => { S.InGain = v; app.Changed(); });
            SliderRow(p, "Гучність на виході", "Як голосно вас чують інші", 10, 300, () => S.OutGain, v => { S.OutGain = v; app.Changed(); });
            ToggleRow(p, "Обмежувач", "Не дає голосу «хрипіти» від перевантаження", () => S.Limiter, v => { S.Limiter = v; app.Changed(); });
            Section(p, "Шум");
            SliderRow(p, "Шумовий поріг", "Тихіші звуки (клавіатура, вентилятор) не передаються", -60, -20, () => S.GateDb, v => { S.GateDb = v; app.Changed(); },
                v => v <= -60 ? "вимк." : v + " дБ", 1);
            SliderRow(p, "Шумоподавлення", "Прибирає постійний шум: гул, шипіння, вентилятор", 0, 100, () => S.Denoise, v => { S.Denoise = v; app.Changed(); }, Pct);
            Section(p, "Затримка");
            ToggleRow(p, "Низька затримка", "Голос швидший, але зміна висоти звучить трохи грубіше", () => S.LowLatency, v => { S.LowLatency = v; app.Changed(); });
            var restart = new Timer { Interval = 500 };
            restart.Tick += (o, e) => { restart.Stop(); S.Save(); app.RestartAudio(); };
            SliderRow(p, "Запас від хрипіння", "Якщо голос хрипить чи клацає — збільште. Менше значення — менша затримка", 30, 150,
                () => S.OutBufferMs, v => { S.OutBufferMs = v; restart.Stop(); restart.Start(); }, v => v + " мс", 10);
        }

        // ---------- саундборд ----------
        static readonly string[] SoundCats = { "Усі", "Улюблені", "Мої", "Реакції", "Ефекти", "Ігри", "Різне", "Pro" };

        void BuildSoundboard()
        {
            soundsPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
            host.Controls.Add(soundsPage);
            pages["Саундборд"] = soundsPage;

            // верхня панель: додати, зупинити, гучність, як поводитись при повторному кліку
            var bAdd = new DarkButton { Text = "+ Додати звуки", Primary = true, Font = fRow, BackColor = Theme.Bg };
            var bStop = new DarkButton { Text = "■ Зупинити всі", Font = fRow, BackColor = Theme.Bg };
            var bMore = new DarkButton { Text = "Ще ▾", Font = fRow, BackColor = Theme.Bg };
            bMore.Click += (o, e) =>
            {
                var m = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), Font = fRow };
                m.Items.Add("📁  Додати цілу папку…", null, (a, b) => AddSoundFolder());
                m.Items.Add("📦  Імпорт набору звуків…", null, (a, b) => ImportSoundPack());
                m.Closed += (a, b) => BeginInvoke(new Action(() => m.Dispose()));
                m.Show(bMore, new Point(0, bMore.Height));
            };
            var volLabel = new Label { Text = "Гучність звуків", Font = fSmall, ForeColor = Theme.Mute, BackColor = Theme.Bg, AutoSize = true };
            var vol = new Slider { Min = 0, Max = 200, Step = 5, Font = fSmall, BackColor = Theme.Bg };
            vol.Value = S.SoundVolume;
            var solo = new Toggle { BackColor = Theme.Bg };
            solo.Checked = S.SoundSolo;
            var soloLabel = new Label { Text = "Один звук за раз", Font = fSmall, ForeColor = Theme.Ink, BackColor = Theme.Bg, AutoSize = true };
            var clickMode = new Segmented(new[] { "Клік зупиняє", "Заново", "Накладає" }) { Font = fSmall, BackColor = Theme.Bg };
            clickMode.Selected = Math.Max(0, Math.Min(2, S.SoundClick));
            bAdd.Click += (o, e) => AddSounds();
            bStop.Click += (o, e) => { app.Host.E.StopSounds(); soundGrid.Invalidate(); };
            vol.ValueChanged += (o, e) => { S.SoundVolume = vol.Value; S.Save(); };
            solo.CheckedChanged += (o, e) => { S.SoundSolo = solo.Checked; S.Save(); };
            clickMode.SelectedChanged += (o, e) => { S.SoundClick = clickMode.Selected; S.Save(); };
            soundsPage.Controls.AddRange(new Control[] { bAdd, bStop, bMore, volLabel, vol, solo, soloLabel, clickMode });

            soundChipsBar = new FlowLayoutPanel { BackColor = Theme.Bg, WrapContents = false, AutoSize = false };
            var chipsBar = soundChipsBar;
            RebuildSoundChips();
            soundsPage.Controls.Add(chipsBar);

            soundGrid = new SoundGrid
            {
                Font = fSmall, TileW = Px(122), TileH = Px(162), Gap = Px(10), GapY = Px(6), BottomPad = Px(150), BarW = Px(10), Step = Px(130),
                Progress = snd => app.Host.E.Progress(snd)
            };
            soundGrid.SoundClick += snd =>
            {
                var err = app.PlaySound(snd);
                if (err != null) Msg("Не вдалося відтворити «" + snd.Name + "»: " + err);
                soundGrid.Forget(snd);      // після першого відтворення зʼявляється хвиля звуку на картинці
                soundGrid.Playing();
            };
            soundGrid.SoundMenu += (snd, pt) => SoundMenu(snd, pt);
            soundGrid.AddClick += () => AddSounds();
            // перетягніть звукові файли прямо у вікно
            DragEventHandler enter = (o, e) =>
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                e.Effect = files != null && Array.Exists(files, AudioFile.Supported) ? DragDropEffects.Copy : DragDropEffects.None;
            };
            DragEventHandler drop = (o, e) =>
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null) AddSoundFiles(files);
            };
            soundGrid.DragEnter += enter; soundGrid.DragDrop += drop;
            soundsPage.AllowDrop = true; soundsPage.DragEnter += enter; soundsPage.DragDrop += drop;
            soundsPage.Controls.Add(soundGrid);

            OnSize(soundsPage, () =>
            {
                int pad = Px(20), w = soundsPage.ClientSize.Width - pad * 2, y = Px(16);
                bAdd.SetBounds(pad, y, Px(170), Px(40));
                bStop.SetBounds(bAdd.Right + Px(10), y, Px(160), Px(40));
                bMore.SetBounds(bStop.Right + Px(10), y, Px(84), Px(40));
                int x = bMore.Right + Px(24);
                volLabel.Location = new Point(x, y - Px(2));
                vol.SetBounds(x, y + Px(14), Px(170), Px(28));
                x = vol.Right + Px(24);
                solo.SetBounds(x, y + Px(8), Px(46), Px(24));
                soloLabel.Location = new Point(solo.Right + Px(8), y + Px(11));
                x = soloLabel.Right + Px(24);
                clickMode.SetBounds(x, y + Px(4), Math.Max(Px(240), Math.Min(Px(330), pad + w - x)), Px(34));
                clickMode.Visible = x + Px(240) <= pad + w;
                y += Px(56);
                chipsBar.SetBounds(pad, y, w, Px(38));
                y += Px(50);
                soundGrid.SetBounds(pad, y, w + Px(8), Math.Max(Px(100), soundsPage.ClientSize.Height - y));
            });
            FillSounds();
        }

        FlowLayoutPanel soundChipsBar;

        /// <summary>Категорії саундборду: стандартні + ті, що прийшли з ваших наборів (напр. «Меми»).</summary>
        void RebuildSoundChips()
        {
            var cats = new List<string>(SoundCats);
            foreach (var s in app.Sounds)
                if (s.IsMine && !string.IsNullOrEmpty(s.Cat) && !cats.Contains(s.Cat)) cats.Insert(3, s.Cat);
            if (!cats.Contains(soundCat)) soundCat = "Усі";
            soundChipsBar.SuspendLayout();
            foreach (Control c in soundChipsBar.Controls) c.Dispose();
            soundChipsBar.Controls.Clear();
            soundChips.Clear();
            foreach (var c in cats)
            {
                var cc = c;
                var chip = new Chip { Text = c, Font = fRow, Selected = c == soundCat, Margin = new Padding(0, 0, Px(8), 0) };
                chip.Size = new Size(TextRenderer.MeasureText(c, fRow).Width + Px(30), Px(34));
                chip.Click += (o, e) => { soundCat = cc; foreach (var ch in soundChips) { ch.Selected = ch.Text == cc; ch.Invalidate(); } FillSounds(); };
                soundChips.Add(chip);
                soundChipsBar.Controls.Add(chip);
            }
            soundChipsBar.ResumeLayout();
        }

        void FillSounds()
        {
            if (soundGrid == null) return;
            string q = currentPage == "Саундборд" ? search.Text.Trim().ToLowerInvariant() : "";
            string view = soundCat + "|" + q;
            bool reset = view != soundView;
            soundView = view;
            var list = new List<SoundGrid.Item>();
            foreach (var s in app.Sounds)
            {
                if (q.Length > 0 && s.Name.ToLowerInvariant().IndexOf(q) < 0) continue;
                if (q.Length == 0 && soundCat != "Усі")
                {
                    bool ok = soundCat == "Улюблені" ? s.Favorite : soundCat == "Мої" ? s.IsMine : soundCat == "Pro" ? s.Pro : s.Cat == soundCat;
                    if (!ok && soundCat == "Мої" && s.IsMine) ok = true;
                    if (!ok) continue;
                }
                list.Add(new SoundGrid.Item
                {
                    S = s, Locked = app.Locked(s),
                    Sub = s.Hotkey != 0 ? "⌨ " + Hotkeys.Text(s.Hotkey) : s.IsMine ? "ваш звук" : s.Pro ? "Pro · Тембр" : "Тембр"
                });
            }
            if (q.Length == 0 && (soundCat == "Усі" || soundCat == "Мої")) list.Insert(0, new SoundGrid.Item { IsAdd = true });
            soundGrid.EmptyText = soundCat == "Улюблені" ? "Тут зʼявляться звуки, які ви позначите сердечком (правий клік → В улюблені)." : "Нічого не знайдено.";
            soundGrid.SetItems(list, reset);
        }

        /// <summary>Меню звуку по правому кліку.</summary>
        void SoundMenu(Sound s, Point screen)
        {
            var m = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), Font = fRow, ShowImageMargin = true, BackColor = Color.FromArgb(28, 30, 40) };
            bool playing = app.IsPlaying(s);
            m.Items.Add(playing ? "■  Зупинити" : "▶  Відтворити", null, (o, e) =>
            {
                if (playing) app.Host.E.Stop(s);
                else { var err = app.PlaySound(s); if (err != null) Msg("Не вдалося відтворити: " + err); }
                soundGrid.Playing();
            });
            m.Items.Add("⌨  Гаряча клавіша…", null, (o, e) => SoundHotkey(s));
            var vol = new ToolStripMenuItem("🔊  Гучність: " + s.Volume + "%");
            foreach (int v in new[] { 25, 50, 75, 100, 125, 150, 200 })
            {
                int vv = v;
                var it = new ToolStripMenuItem(v + "%") { Checked = s.Volume == v };
                it.Click += (o, e) => { s.Volume = vv; app.SaveSounds(); };
                vol.DropDownItems.Add(it);
            }
            vol.DropDown.Renderer = new DarkMenuRenderer();
            m.Items.Add(vol);
            var loop = new ToolStripMenuItem("↻  Повторювати по колу") { Checked = s.Loop };
            loop.Click += (o, e) => { s.Loop = !s.Loop; app.SaveSounds(); FillSounds(); };
            m.Items.Add(loop);
            var fav = new ToolStripMenuItem("♥  В улюблені") { Checked = s.Favorite };
            fav.Click += (o, e) => { s.Favorite = !s.Favorite; app.SaveSounds(); FillSounds(); };
            m.Items.Add(fav);
            if (s.IsMine)
            {
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add("🖼  Змінити картинку…", null, (o, e) =>
                {
                    using (var dlg = new OpenFileDialog { Filter = "Картинки|*.png;*.jpg;*.jpeg;*.bmp;*.gif", Title = "Картинка для звуку" })
                        if (dlg.ShowDialog(this) == DialogResult.OK) { s.Image = dlg.FileName; app.SaveSounds(); soundGrid.Forget(s); }
                });
                if (!string.IsNullOrEmpty(s.Image))
                    m.Items.Add("Прибрати картинку", null, (o, e) => { s.Image = ""; app.SaveSounds(); soundGrid.Forget(s); });
                m.Items.Add("✎  Перейменувати…", null, (o, e) =>
                {
                    var n = Prompt("Нова назва звуку", s.Name);
                    if (!string.IsNullOrWhiteSpace(n)) { s.Name = n.Trim(); app.SaveSounds(); FillSounds(); }
                });
                m.Items.Add("📁  Показати файл", null, (o, e) => { try { Process.Start("explorer.exe", "/select,\"" + s.Path + "\""); } catch { } });
                m.Items.Add("🗑  Видалити", null, (o, e) =>
                {
                    app.Host.E.Stop(s);
                    app.Sounds.Remove(s); app.SaveSounds(); soundGrid.Forget(s); FillSounds();
                });
            }
            m.Closed += (o, e) => BeginInvoke(new Action(() => m.Dispose()));
            m.Show(screen);
        }

        /// <summary>Вікно призначення гарячої клавіші звуку.</summary>
        void SoundHotkey(Sound s)
        {
            using (var f = new Form
            {
                Text = "Гаряча клавіша — " + s.Name, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                StartPosition = FormStartPosition.CenterParent, BackColor = Theme.Bg, ForeColor = Theme.Ink, Font = fRow, ClientSize = new Size(Px(420), Px(170))
            })
            {
                var l = new Label { Text = "Натисніть поле й потім потрібне поєднання клавіш:", AutoSize = false, Bounds = new Rectangle(Px(16), Px(14), Px(388), Px(24)) };
                var hk = new HotkeyBox { Font = fRow, Combo = s.Hotkey, BackColor = Theme.Bg, Bounds = new Rectangle(Px(16), Px(46), Px(388), Px(40)) };
                hk.CaptureChanged += (o, e) => app.SuspendHotkeys(hk.Capturing);
                var ok = new DarkButton { Text = "Зберегти", Primary = true, Font = fRow, BackColor = Theme.Bg, Bounds = new Rectangle(Px(16), Px(108), Px(130), Px(40)) };
                var clear = new DarkButton { Text = "Прибрати", Font = fRow, BackColor = Theme.Bg, Bounds = new Rectangle(Px(156), Px(108), Px(120), Px(40)) };
                ok.Click += (o, e) => { s.Hotkey = hk.Combo; f.DialogResult = DialogResult.OK; };
                clear.Click += (o, e) => { s.Hotkey = 0; f.DialogResult = DialogResult.OK; };
                f.Controls.AddRange(new Control[] { l, hk, ok, clear });
                f.FormClosed += (o, e) => app.SuspendHotkeys(false);
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    app.SaveSounds();
                    if (s.Hotkey != 0 && app.BusyHotkeys.Contains(200 + app.Sounds.IndexOf(s)))
                        Msg("Це поєднання вже зайняте іншою програмою. Виберіть інше.");
                    FillSounds();
                }
            }
        }

        void AddSounds()
        {
            using (var dlg = new OpenFileDialog { Filter = AudioFile.Filter, Multiselect = true, Title = "Додати звуки" })
                if (dlg.ShowDialog(this) == DialogResult.OK) AddSoundFiles(dlg.FileNames);
        }

        void AddSoundFolder()
        {
            using (var dlg = new FolderBrowserDialog { Description = "Папка зі звуками (усі MP3, WAV, M4A, FLAC усередині, разом із підпапками)" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string[] files;
                try { files = Directory.GetFiles(dlg.SelectedPath, "*.*", SearchOption.AllDirectories); }
                catch (Exception ex) { Msg("Не вдалося прочитати папку: " + ex.Message); return; }
                files = Array.FindAll(files, AudioFile.Supported);
                if (files.Length == 0) { Msg("У цій папці немає звуків MP3, WAV, M4A чи FLAC."); return; }
                AddSoundFiles(files);
            }
        }

        /// <summary>
        /// Набір звуків — zip-файл: звуки, картинки і pack.txt з рядками «файл|назва|категорія|картинка».
        /// Розпаковується у %AppData%\Tembr\Набори і додається до «Моїх» звуків.
        /// </summary>
        void ImportSoundPack()
        {
            using (var dlg = new OpenFileDialog { Filter = "Набір звуків Тембру|*.zip", Title = "Імпорт набору звуків" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                Cursor = Cursors.WaitCursor;
                int added = 0;
                var errors = new List<string>();
                try
                {
                    string dir = Path.Combine(Settings.FolderPath, "Набори", Path.GetFileNameWithoutExtension(dlg.FileName));
                    Directory.CreateDirectory(dir);
                    using (var zip = System.IO.Compression.ZipFile.OpenRead(dlg.FileName))
                    {
                        foreach (var e in zip.Entries)
                        {
                            if (e.FullName.EndsWith("/") || e.FullName.Contains("..")) continue;
                            string target = Path.Combine(dir, e.FullName.Replace('/', Path.DirectorySeparatorChar));
                            Directory.CreateDirectory(Path.GetDirectoryName(target));
                            using (var src = e.Open()) using (var dst = File.Create(target)) src.CopyTo(dst);
                        }
                    }
                    var list = new List<string[]>();
                    string index = Path.Combine(dir, "pack.txt");
                    if (File.Exists(index))
                        foreach (var line in File.ReadAllLines(index, System.Text.Encoding.UTF8))
                        {
                            var p = line.TrimStart('\uFEFF').Split('|');
                            if (p.Length >= 1 && p[0].Trim().Length > 0) list.Add(p);
                        }
                    else
                        foreach (var f in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories))
                            if (AudioFile.Supported(f)) list.Add(new[] { f.Substring(dir.Length + 1) });
                    foreach (var p in list)
                    {
                        string file = Path.Combine(dir, p[0].Trim());
                        if (!File.Exists(file) || app.Sounds.Exists(x => string.Equals(x.Path, file, StringComparison.OrdinalIgnoreCase))) continue;
                        string img = p.Length > 3 && p[3].Trim().Length > 0 ? Path.Combine(dir, p[3].Trim()) : "";
                        app.Sounds.Insert(added, new Sound
                        {
                            Name = p.Length > 1 && p[1].Trim().Length > 0 ? p[1].Trim() : Path.GetFileNameWithoutExtension(file),
                            Path = file, Cat = p.Length > 2 && p[2].Trim().Length > 0 ? p[2].Trim() : "Мої",
                            Image = File.Exists(img) ? img : ""
                        });
                        added++;
                    }
                }
                catch (Exception ex) { errors.Add(ex.Message); }
                finally { Cursor = Cursors.Default; }
                if (added > 0) app.SaveSounds();
                RebuildSoundChips();
                FillSounds();
                Msg(errors.Count > 0 ? "Не вдалося імпортувати набір: " + string.Join("; ", errors) : "Додано звуків: " + added + ".");
            }
        }

        void AddSoundFiles(string[] files)
        {
            var errors = new List<string>();
            Cursor = Cursors.WaitCursor;
            int added = 0;
            try
            {
                foreach (var f in files)
                {
                    if (!AudioFile.Supported(f)) continue;
                    if (app.Sounds.Exists(x => string.Equals(x.Path, f, StringComparison.OrdinalIgnoreCase))) continue;
                    try
                    {
                        var data = AudioFile.Load(f, Engine.SR);
                        app.Sounds.Insert(added, new Sound { Name = Path.GetFileNameWithoutExtension(f), Path = f, Data = data });
                        added++;
                    }
                    catch (Exception ex) { errors.Add(Path.GetFileName(f) + ": " + ex.Message); }
                }
            }
            finally { Cursor = Cursors.Default; }
            if (added > 0) { app.SaveSounds(); soundCat = "Мої"; RebuildSoundChips(); }
            FillSounds();
            if (errors.Count > 0) Msg("Не вдалося додати:\n" + string.Join("\n", errors));
        }

        // ---------- пристрої ----------
        void BuildDevices()
        {
            var p = Page("Пристрої");
            Section(p, "Звідки й куди");
            ComboRow(p, "Ваш мікрофон", "Справжній мікрофон, з якого береться голос", () => Devices.Inputs(), () => S.InputDevice, v => S.InputDevice = v);
            ComboRow(p, "Віртуальний мікрофон", "Сюди йде змінений голос. Зазвичай це «CABLE Input»", () => Devices.Outputs(), () => S.OutputDevice, v => S.OutputDevice = v);
            Section(p, "Прослуховування");
            ToggleRow(p, "Чути себе в навушниках", "Щоб налаштовувати голос на слух", () => S.Monitor, v => { S.Monitor = v; S.Save(); app.RestartAudio(); });
            ComboRow(p, "Навушники", null, () => Devices.Outputs(), () => S.MonitorDevice, v => S.MonitorDevice = v);
            SliderRow(p, "Гучність у навушниках", null, 0, 100, () => (int)(app.Host.MonitorVol * 100), v => app.Host.MonitorVol = v / 100f);
            Section(p, "Як це працює");
            InfoText(p, "1. Встановіть віртуальний мікрофон кнопкою нижче (безкоштовний VB-Audio Cable).\n" +
                        "2. Тут оберіть свій мікрофон, а віртуальним мікрофоном — «CABLE Input».\n" +
                        "3. У Discord, Telegram, грі чи OBS оберіть мікрофоном «CABLE Output».\n" +
                        "Готово: усі чують змінений голос. Щоб говорити звичайно, вимкніть ефекти великою кнопкою або гарячою клавішею.");
            ButtonRow(p, "Встановити віртуальний мікрофон", "Програма сама завантажить і встановить безкоштовний VB-Cable", "Встановити", InstallCable, true);
            ButtonRow(p, "Сайт VB-Audio", "Якщо хочете встановити вручну", "Відкрити сайт", () => OpenUrl("https://vb-audio.com/Cable/"));
            ButtonRow(p, "Перезапустити звук", "Якщо підключили нові навушники чи мікрофон", "Перезапустити", () => app.RestartAudio(), true);
        }

        void ComboRow(FlowLayoutPanel p, string title, string desc, Func<List<string>> list, Func<string> get, Action<string> set)
        {
            var c = new DarkCombo { Font = fSmall };
            Action fill = () =>
            {
                var items = list();
                c.Items.Clear();
                c.Items.Add("За замовчуванням");
                foreach (var it in items) c.Items.Add(it);
                int idx = items.IndexOf(get());
                c.SelectedIndex = idx >= 0 ? idx + 1 : 0;
            };
            c.DropDown += (o, e) => { bool l = loading; loading = true; fill(); loading = l; };
            c.SelectedIndexChanged += (o, e) =>
            {
                if (loading) return;
                set(c.SelectedIndex <= 0 ? "" : c.SelectedItem.ToString());
                S.Save();
                app.RestartAudio();
            };
            refreshers.Add(fill);
            Row(p, title, desc, c, 340, 30);
        }

        // ---------- натисни й говори ----------
        void BuildPtt()
        {
            var p = Page("Налаштування");
            Section(p, "Натисни й говори");
            ToggleRow(p, "Увімкнути", "Вас чути, лише поки затиснута клавіша", () => S.PushToTalk, v => { S.PushToTalk = v; app.Changed(); });
            var kb = new KeyBox { Font = fRow };
            kb.CaptureChanged += (o, e) => app.SuspendHotkeys(kb.Capturing);
            kb.KeyChanged += (o, e) => { S.PttKey = kb.Key; app.Changed(); };
            refreshers.Add(() => kb.Key = S.PttKey);
            Row(p, "Клавіша", "Можна обрати й бокову кнопку миші", kb, 320, 36);
            InfoText(p, "Клацніть по полю й натисніть потрібну клавішу або кнопку миші. Backspace прибирає клавішу. " +
                        "Клавіша працює будь-де, навіть у грі на весь екран.");
        }

        // ---------- запис ----------
        void BuildRecord()
        {
            var p = Page("Налаштування");
            Section(p, "Запис голосу");
            var row = new Panel { Height = Px(96), BackColor = Theme.Card, Margin = new Padding(Px(12), Px(3), Px(12), Px(3)) };
            recLabel = new Label { Font = fRow, ForeColor = Theme.Ink, BackColor = Theme.Card, AutoSize = false };
            recButton = new DarkButton { Font = fRow, Primary = true, BackColor = Theme.Card };
            recButton.Click += (o, e) => app.ToggleRecording();
            row.Controls.AddRange(new Control[] { recLabel, recButton });
            row.Resize += (o, e) =>
            {
                recButton.SetBounds(row.Width - Px(216), (row.Height - Px(40)) / 2, Px(200), Px(40));
                recLabel.SetBounds(Px(16), Px(10), row.Width - Px(248), row.Height - Px(20));
            };
            p.Controls.Add(row);
            ButtonRow(p, "Папка із записами", null, "Відкрити", () =>
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Тембр — записи");
                try { Directory.CreateDirectory(dir); Process.Start("explorer.exe", dir); } catch { }
            });
            InfoText(p, "Записується те, що чують інші: змінений голос разом зі звуками саундборду. Так зручно перевірити, як ви звучите.");
        }

        // ---------- гарячі клавіші ----------
        void BuildHotkeys()
        {
            var p = Page("Налаштування");
            Section(p, "Гарячі клавіші");
            ToggleRow(p, "Увімкнути гарячі клавіші", "Працюють будь-де, навіть у грі", () => S.Hotkey, v => { S.Hotkey = v; app.Changed(); });
            ToggleRow(p, "Ctrl + Alt + 1…9 — голоси за номером", "Номер — порядок плитки на головній", () => S.HkVoiceNumbers, v => { S.HkVoiceNumbers = v; app.Changed(); });
            InfoText(p, "Клацніть по комбінації й натисніть нову, наприклад Ctrl + Shift + F5. Backspace прибирає клавішу, Esc скасовує. " +
                        "Червоним позначено комбінації, які вже зайняла інша програма.");
            for (int i = 0; i < App.HotkeyNames.Length; i++)
            {
                int idx = i;
                var box = new HotkeyBox { Font = fRow };
                box.CaptureChanged += (o, e) => app.SuspendHotkeys(box.Capturing);
                box.ComboChanged += (o, e) =>
                {
                    for (int j = 0; j < App.HotkeyNames.Length; j++)
                        if (j != idx && box.Combo != 0 && app.GetHotkey(j) == box.Combo) app.SetHotkey(j, 0);
                    app.SetHotkey(idx, box.Combo);
                    app.Changed();
                    Refresh2();
                };
                refreshers.Add(() => { box.Combo = app.GetHotkey(idx); box.Busy = app.BusyHotkeys.Contains(idx); box.Invalidate(); });
                Row(p, App.HotkeyNames[i], null, box, 320, 36);
            }
            ButtonRow(p, "Стандартні клавіші", null, "Скинути", () =>
            {
                var d = new Settings();
                for (int i = 0; i < App.HotkeyFields.Length; i++)
                    app.SetHotkey(i, (int)typeof(Settings).GetField(App.HotkeyFields[i]).GetValue(d));
                app.Changed();
                Refresh2();
            });
        }

        // ---------- оновлення й система ----------
        void BuildUpdates()
        {
            var p = Page("Налаштування");
            Section(p, "Оновлення");
            var row = new Panel { Height = Px(96), BackColor = Theme.Card, Margin = new Padding(Px(12), Px(3), Px(12), Px(3)) };
            updLabel = new Label { Font = fRow, ForeColor = Theme.Ink, AutoSize = false, BackColor = Theme.Card };
            updButton = new DarkButton { Font = fRow, Primary = true, BackColor = Theme.Card };
            updButton.Click += (o, e) => { if (app.UpdateReady) app.InstallUpdate(); else app.CheckUpdates(true); };
            row.Controls.AddRange(new Control[] { updLabel, updButton });
            row.Resize += (o, e) =>
            {
                updButton.SetBounds(row.Width - Px(200), (row.Height - Px(40)) / 2, Px(184), Px(40));
                updLabel.SetBounds(Px(16), Px(10), row.Width - Px(232), row.Height - Px(20));
            };
            p.Controls.Add(row);
            if (Store.IsPackaged) return;      // версію з Microsoft Store оновлює й видаляє Windows
            ToggleRow(p, "Перевіряти оновлення", "Кожні 10 хвилин і при відкритті вікна програма звертається до GitHub", () => S.AutoUpdate, v => { S.AutoUpdate = v; S.Save(); });
            ToggleRow(p, "Встановлювати самостійно", "Нова версія завантажиться й перезапуститься сама", () => S.AutoInstall, v => { S.AutoInstall = v; S.Save(); });
            Section(p, "Встановлення");
            ButtonRow(p, "Встановити на комп'ютер", "Ярлики на робочому столі й у «Пуску»", "Встановити", () =>
            {
                try
                {
                    if (Installer.IsInstalled) { Installer.DesktopShortcut(); Msg("Програму вже встановлено. Ярлик на робочому столі оновлено."); return; }
                    app.Host.Dispose();
                    Installer.Install();
                    app.Exit();
                }
                catch (Exception ex) { Msg("Не вдалося встановити: " + ex.Message); app.RestartAudio(); }
            }, true);
            ButtonRow(p, "Видалити програму", "Прибирає ярлики, автозапуск, налаштування й саму програму", "Видалити", () =>
            {
                if (MessageBox.Show(this, "Видалити «Тембр» з комп'ютера?", "Тембр", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                app.Host.Dispose();
                Installer.Uninstall();
                app.Exit();
            });
        }

        void UpdateInfo()
        {
            if (updLabel == null) return;
            updLabel.Text = Store.IsPackaged
                ? "Встановлена версія " + Updater.VersionText + ". Оновлення приходять автоматично через Microsoft Store."
                : "Встановлена версія " + Updater.VersionText + ". " + app.UpdateState;
            updButton.Text = app.UpdateReady ? "Оновити зараз" : "Перевірити";
            updButton.Enabled = !app.UpdateBusy && Updater.Available;
            updButton.Invalidate();
        }

        void BuildSystem()
        {
            var p = Page("Налаштування");
            Section(p, "Запуск");
            if (Store.IsPackaged)
                ButtonRow(p, "Запускати разом з Windows", "Вмикається в Параметрах Windows → Програми → Автозавантаження", "Відкрити", () => Store.OpenStartupSettings());
            else
                ToggleRow(p, "Запускати разом з Windows", "Голос змінюватиметься одразу після входу", () => Settings.Autostart, v => Settings.Autostart = v);
            ToggleRow(p, "Показувати вікно при запуску", null, () => S.ShowOnStart, v => { S.ShowOnStart = v; S.Save(); });
            if (!Store.IsPackaged)
                ButtonRow(p, "Ярлик на робочому столі", null, "Створити", () =>
                {
                    try { Installer.DesktopShortcut(); Msg("Ярлик «Тембр» з'явився на робочому столі."); } catch (Exception ex) { Msg(ex.Message); }
                });
            ButtonRow(p, "Папка налаштувань", null, "Відкрити", () =>
            {
                try { Directory.CreateDirectory(Settings.FolderPath); Process.Start("explorer.exe", Settings.FolderPath); } catch { }
            });
        }

        void BuildAbout()
        {
            var p = Page("Про програму");
            Section(p, "Тембр " + Updater.VersionText);
            InfoText(p,
                "Змінювач голосу для ігор і програм: висота й тембр, робот, шепіт, луна, реверберація, рація та інші ефекти, " +
                "власні голоси, саундборд, запис, «натисни й говори» й гарячі клавіші.\n\n" +
                "Безпека:\n" +
                "• звук обробляється лише на вашому комп'ютері й нікуди не надсилається;\n" +
                "• в інтернет програма звертається лише до github.com, щоб перевірити оновлення (можна вимкнути);\n" +
                "• права адміністратора не потрібні; налаштування лежать у папці %AppData%\\Tembr;\n" +
                "• відкритий код, файл зібрано автоматично на GitHub.\n\n" +
                "Будь ласка, не використовуйте зміну голосу, щоб видавати себе за інших людей чи когось обманювати.");
            ButtonRow(p, "Вийти з програми", "Голос стане звичайним", "Вийти", () => app.Exit());
        }

        // ---------- діалоги ----------
        bool ProBlocked()
        {
            if (!app.Locked(app.Selected)) return false;
            Msg("Це Pro-голос: зберегти його як свій можна лише з Pro-версією.");
            return true;
        }

        void Msg(string text) { MessageBox.Show(this, text, "Тембр", MessageBoxButtons.OK, MessageBoxIcon.Information); }

        string Prompt(string title, string value)
        {
            using (var f = new Form
            {
                Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, BackColor = Theme.Side, ForeColor = Theme.Ink,
                AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(Px(420), Px(150)), Font = fRow
            })
            {
                var l = new Label { Text = title, Location = new Point(Px(16), Px(14)), AutoSize = true, BackColor = Theme.Side };
                var tb = new TextBox { Text = value, Location = new Point(Px(16), Px(44)), Width = Px(388), BackColor = Theme.Bg, ForeColor = Theme.Ink, BorderStyle = BorderStyle.FixedSingle };
                var ok = new Button { Text = "Зберегти", DialogResult = DialogResult.OK, Location = new Point(Px(196), Px(96)), Size = new Size(Px(100), Px(36)), FlatStyle = FlatStyle.Flat, BackColor = Theme.Accent, ForeColor = Color.White };
                var cancel = new Button { Text = "Скасувати", DialogResult = DialogResult.Cancel, Location = new Point(Px(304), Px(96)), Size = new Size(Px(100), Px(36)), FlatStyle = FlatStyle.Flat, BackColor = Theme.Card, ForeColor = Theme.Ink };
                f.Controls.AddRange(new Control[] { l, tb, ok, cancel });
                f.AcceptButton = ok; f.CancelButton = cancel;
                try { int on = 1; Native.DwmSetWindowAttribute(f.Handle, 20, ref on, 4); } catch { }
                if (f.ShowDialog(this) != DialogResult.OK) return null;
                string s = tb.Text.Trim();
                return s.Length == 0 ? null : s;
            }
        }
    }
}
