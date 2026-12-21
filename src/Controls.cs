using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Tembr
{
    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(12, 13, 18);
        public static readonly Color Side = Color.FromArgb(17, 18, 25);
        public static readonly Color Card = Color.FromArgb(24, 26, 35);
        public static readonly Color CardHover = Color.FromArgb(34, 37, 48);
        public static readonly Color Line = Color.FromArgb(46, 50, 64);
        public static readonly Color Ink = Color.FromArgb(236, 238, 245);
        public static readonly Color Mute = Color.FromArgb(142, 149, 169);
        public static readonly Color Accent = Color.FromArgb(139, 92, 246);
        public static readonly Color Accent2 = Color.FromArgb(236, 72, 153);
        public static readonly Color Gold = Color.FromArgb(244, 114, 182);

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    abstract class DarkControl : Control
    {
        protected DarkControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            BackColor = Theme.Card;
            ForeColor = Theme.Ink;
            Cursor = Cursors.Hand;
        }
    }

    /// <summary>Перемикач «увімкнено/вимкнено».</summary>
    class Toggle : DarkControl
    {
        bool on;
        float pos;            // 0 — вимкнено, 1 — увімкнено; рухається плавно
        Timer anim;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                float from = pos, to = on ? 1 : 0;
                anim?.Stop();
                if (!IsHandleCreated || !Visible) { pos = to; Invalidate(); }
                else anim = Anim.Run(160, k => { pos = from + (to - from) * k; Invalidate(); });
                var h = CheckedChanged; if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

        static Color Mix(Color a, Color b, float t) =>
            Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            if (anim == null || !anim.Enabled) pos = on ? 1 : 0;
            float h = Height - 2, w = Width - 2;
            using (var p = Theme.Round(new RectangleF(1, 1, w, h), h / 2))
            using (var b = new SolidBrush(Mix(Theme.Line, Theme.Accent, pos)))
                g.FillPath(b, p);
            float d = h - 6, x = 4 + (w - d - 6) * pos;
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, x, 4, d, d);
        }
    }

    /// <summary>Повзунок зі значенням праворуч.</summary>
    class Slider : DarkControl
    {
        public int Min = 0, Max = 100, Step = 5;
        public Func<int, string> Format = v => v + "%";
        public event EventHandler ValueChanged;
        int val;
        bool drag;

        public int Value
        {
            get { return val; }
            set
            {
                int v = Math.Max(Min, Math.Min(Max, value));
                if (v == val) return;
                val = v;
                Invalidate();
                var h = ValueChanged; if (h != null) h(this, EventArgs.Empty);
            }
        }

        int ValueW => TextRenderer.MeasureText("0000 хв", Font).Width + 6;
        float X0 => Height / 2f;
        float X1 => Width - ValueW - Height / 2f;

        void SetFromX(int x)
        {
            float u = (x - X0) / Math.Max(1, X1 - X0);
            u = Math.Max(0, Math.Min(1, u));
            Value = (int)Math.Round(Min + u * (Max - Min));
        }

        protected override void OnMouseDown(MouseEventArgs e) { drag = true; Capture = true; SetFromX(e.X); }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) SetFromX(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; Capture = false; }
        protected override void OnMouseWheel(MouseEventArgs e) { Value += Math.Sign(e.Delta) * Step; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float cy = Height / 2f, th = Math.Max(4, Height / 8f);
            float u = (val - Min) / (float)Math.Max(1, Max - Min), tx = X0 + (X1 - X0) * u;
            using (var p = Theme.Round(new RectangleF(X0, cy - th / 2, X1 - X0, th), th / 2))
            using (var b = new SolidBrush(Theme.Line)) g.FillPath(b, p);
            if (tx - X0 > 1)
                using (var p = Theme.Round(new RectangleF(X0, cy - th / 2, tx - X0, th), th / 2))
                using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
            float r = Height * 0.3f;
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, tx - r, cy - r, r * 2, r * 2);
            var rect = new Rectangle((int)(Width - ValueW), 0, ValueW, Height);
            TextRenderer.DrawText(g, Format(val), Font, rect, Theme.Ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>Вибір одного з кількох варіантів.</summary>
    class Segmented : DarkControl
    {
        readonly string[] items;
        int sel;
        public event EventHandler SelectedChanged;

        public Segmented(string[] items) { this.items = items; }

        public int Selected
        {
            get { return sel; }
            set
            {
                int v = Math.Max(0, Math.Min(items.Length - 1, value));
                if (v == sel) return;
                sel = v;
                Invalidate();
                var h = SelectedChanged; if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Selected = Math.Min(items.Length - 1, e.X * items.Length / Math.Max(1, Width));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 8))
            using (var b = new SolidBrush(Theme.Bg)) g.FillPath(b, p);
            float w = (Width - 4) / (float)items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                var r = new RectangleF(2 + i * w, 2, w, Height - 4);
                if (i == sel)
                    using (var p = Theme.Round(r, 7))
                    using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
                TextRenderer.DrawText(g, items[i], Font, Rectangle.Round(r), i == sel ? Color.White : Theme.Mute,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis);
            }
        }
    }

    /// <summary>Пласка кнопка в темному стилі.</summary>
    class DarkButton : DarkControl
    {
        bool hover;
        public bool Primary;

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Color fill = Primary ? (hover ? Color.FromArgb(146, 132, 255) : Theme.Accent) : (hover ? Theme.CardHover : Theme.Bg);
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 8))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if (!Primary) using (var pen = new Pen(Theme.Line)) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Primary ? Color.White : Theme.Ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Невидиме вікно, що приймає глобальні гарячі клавіші.</summary>
    class HotkeyWindow : NativeWindow, IDisposable
    {
        public Action<int> Pressed;
        readonly HashSet<int> ids = new HashSet<int>();

        public HotkeyWindow()
        {
            var cp = new CreateParams { Parent = new IntPtr(-3) };   // HWND_MESSAGE
            CreateHandle(cp);
        }

        public void Clear()
        {
            foreach (int id in ids) Native.UnregisterHotKey(Handle, id);
            ids.Clear();
        }

        /// <summary>Реєструє клавішу. false — якщо її вже зайняла інша програма.</summary>
        public bool Add(int id, int combo)
        {
            if (combo == 0) return true;
            uint mods = (uint)(combo >> 16) | 0x4000;   // MOD_NOREPEAT
            uint vk = (uint)(combo & 0xFFFF);
            bool ok = Native.RegisterHotKey(Handle, id, mods, vk);
            if (ok) ids.Add(id);
            return ok;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && Pressed != null) Pressed(m.WParam.ToInt32());
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            Clear();
            DestroyHandle();
        }
    }

    static class Hotkeys
    {
        public static string Text(int combo)
        {
            if (combo == 0) return "не призначено";
            int m = combo >> 16;
            var k = (Keys)(combo & 0xFFFF);
            string s = "";
            if ((m & 2) != 0) s += "Ctrl + ";
            if ((m & 1) != 0) s += "Alt + ";
            if ((m & 4) != 0) s += "Shift + ";
            if ((m & 8) != 0) s += "Win + ";
            return s + KeyName(k);
        }

        public static string KeyName(Keys k)
        {
            switch (k)
            {
                case Keys.Up: return "↑";
                case Keys.Down: return "↓";
                case Keys.Left: return "←";
                case Keys.Right: return "→";
                case Keys.Space: return "Пробіл";
                case Keys.Return: return "Enter";
                case Keys.PageUp: return "PgUp";
                case Keys.PageDown: return "PgDn";
                case Keys.Oemplus: return "=";
                case Keys.OemMinus: return "-";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.Add: return "Num +";
                case Keys.Subtract: return "Num -";
            }
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Num " + (int)(k - Keys.NumPad0);
            return k.ToString();
        }
    }

    /// <summary>Поле для запису гарячої клавіші: клацніть і натисніть комбінацію.</summary>
    class HotkeyBox : DarkControl
    {
        int combo;
        bool capturing;
        public bool Busy;
        public string EmptyText = "";
        public event EventHandler ComboChanged;
        public event EventHandler CaptureChanged;
        public bool Capturing => capturing;

        public int Combo
        {
            get { return combo; }
            set { if (combo == value) return; combo = value; Invalidate(); }
        }

        public HotkeyBox() { SetStyle(ControlStyles.Selectable, true); TabStop = true; }

        void SetCapture(bool on)
        {
            if (capturing == on) return;
            capturing = on;
            Invalidate();
            var h = CaptureChanged; if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnClick(EventArgs e) { Focus(); SetCapture(!capturing); base.OnClick(e); }
        protected override void OnLostFocus(EventArgs e) { SetCapture(false); base.OnLostFocus(e); }
        protected override bool IsInputKey(Keys keyData) => true;

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (capturing) { Capture2(keyData); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (capturing) { Capture2(e.KeyData); e.Handled = true; e.SuppressKeyPress = true; }
            base.OnKeyDown(e);
        }

        void Capture2(Keys data)
        {
            var key = data & Keys.KeyCode;
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin) return;
            if (key == Keys.Escape) { SetCapture(false); return; }
            if (key == Keys.Back || key == Keys.Delete) { Set(0); return; }
            int m = 0;
            if ((data & Keys.Alt) != 0) m |= 1;
            if ((data & Keys.Control) != 0) m |= 2;
            if ((data & Keys.Shift) != 0) m |= 4;
            if ((Native.GetKeyState(0x5B) & 0x8000) != 0 || (Native.GetKeyState(0x5C) & 0x8000) != 0) m |= 8;
            bool fkey = key >= Keys.F1 && key <= Keys.F24;
            if (m == 0 && !fkey) return;     // без Ctrl, Alt, Shift чи Win підходять лише F1–F24
            Set((m << 16) | (int)key);
        }

        void Set(int c)
        {
            combo = c;
            SetCapture(false);
            Invalidate();
            var h = ComboChanged; if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Color border = capturing ? Theme.Accent : Busy ? Color.FromArgb(230, 90, 90) : Theme.Line;
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 8))
            {
                using (var b = new SolidBrush(Theme.Bg)) g.FillPath(b, p);
                using (var pen = new Pen(border, capturing ? 2f : 1f)) g.DrawPath(pen, p);
            }
            string text = capturing ? "Натисніть комбінацію…" : Busy ? Hotkeys.Text(combo) + "  (зайнято)"
                : combo == 0 && EmptyText.Length > 0 ? EmptyText : Hotkeys.Text(combo);
            TextRenderer.DrawText(g, text, Font, ClientRectangle,
                capturing ? Theme.Accent : combo == 0 ? Theme.Mute : Busy ? Color.FromArgb(255, 140, 140) : Theme.Ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    enum Ico { Home, Snow, Wind, Drift, Mouse, Decor, System, Update, Info, Power, Close, Minimize, Keyboard, Maximize, Restore, Mic, Voice, Sliders, Speaker, Record, Headphones, Clean, Code }

    /// <summary>Прості векторні значки, намальовані лініями.</summary>
    static class Icons
    {
        public static void Draw(Graphics g, Ico ico, RectangleF r, Color c, float w = 1.8f)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float x = r.X, y = r.Y, s = Math.Min(r.Width, r.Height), cx = x + s / 2, cy = y + s / 2;
            using (var p = new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(c))
            {
                switch (ico)
                {
                    case Ico.Home:
                        g.DrawLines(p, new[] { new PointF(x + s * .15f, cy), new PointF(cx, y + s * .15f), new PointF(x + s * .85f, cy) });
                        g.DrawLines(p, new[] { new PointF(x + s * .27f, y + s * .42f), new PointF(x + s * .27f, y + s * .85f),
                            new PointF(x + s * .73f, y + s * .85f), new PointF(x + s * .73f, y + s * .42f) });
                        break;
                    case Ico.Snow:
                        for (int i = 0; i < 3; i++)
                        {
                            double a = i * Math.PI / 3 + Math.PI / 2;
                            float dx = (float)Math.Cos(a) * s * .4f, dy = (float)Math.Sin(a) * s * .4f;
                            g.DrawLine(p, cx - dx, cy - dy, cx + dx, cy + dy);
                        }
                        break;
                    case Ico.Wind:
                        g.DrawBezier(p, x + s * .1f, y + s * .35f, x + s * .5f, y + s * .35f, x + s * .8f, y + s * .3f, x + s * .75f, y + s * .18f);
                        g.DrawLine(p, x + s * .1f, cy, x + s * .85f, cy);
                        g.DrawBezier(p, x + s * .1f, y + s * .65f, x + s * .45f, y + s * .65f, x + s * .7f, y + s * .7f, x + s * .65f, y + s * .82f);
                        break;
                    case Ico.Drift:
                        g.DrawArc(p, x + s * .1f, y + s * .35f, s * .8f, s * .7f, 200, 140);
                        g.DrawLine(p, x + s * .08f, y + s * .78f, x + s * .92f, y + s * .78f);
                        g.DrawRectangle(p, x + s * .18f, y + s * .78f, s * .64f, s * .12f);
                        break;
                    case Ico.Mouse:
                        using (var path = Theme.Round(new RectangleF(x + s * .28f, y + s * .12f, s * .44f, s * .76f), s * .2f)) g.DrawPath(p, path);
                        g.DrawLine(p, cx, y + s * .22f, cx, y + s * .38f);
                        break;
                    case Ico.Decor:
                        g.DrawArc(p, x + s * .05f, y - s * .2f, s * .9f, s * .7f, 20, 140);
                        foreach (float f in new[] { .25f, .5f, .75f })
                        {
                            float bx = x + s * f, by = y + s * (f == .5f ? .55f : .45f);
                            g.FillEllipse(b, bx - s * .08f, by - s * .02f, s * .16f, s * .22f);
                        }
                        break;
                    case Ico.System:
                        g.DrawEllipse(p, cx - s * .17f, cy - s * .17f, s * .34f, s * .34f);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = i * Math.PI / 4;
                            g.DrawLine(p, cx + (float)Math.Cos(a) * s * .27f, cy + (float)Math.Sin(a) * s * .27f,
                                cx + (float)Math.Cos(a) * s * .4f, cy + (float)Math.Sin(a) * s * .4f);
                        }
                        break;
                    case Ico.Update:
                        g.DrawArc(p, x + s * .15f, y + s * .15f, s * .7f, s * .7f, -60, 290);
                        g.DrawLines(p, new[] { new PointF(x + s * .62f, y + s * .12f), new PointF(x + s * .76f, y + s * .2f), new PointF(x + s * .66f, y + s * .34f) });
                        break;
                    case Ico.Info:
                        g.DrawEllipse(p, x + s * .12f, y + s * .12f, s * .76f, s * .76f);
                        g.DrawLine(p, cx, y + s * .45f, cx, y + s * .68f);
                        g.FillEllipse(b, cx - w * .8f, y + s * .3f - w * .8f, w * 1.6f, w * 1.6f);
                        break;
                    case Ico.Power:
                        g.DrawArc(p, x + s * .15f, y + s * .18f, s * .7f, s * .7f, -50, 280);
                        g.DrawLine(p, cx, y + s * .08f, cx, y + s * .45f);
                        break;
                    case Ico.Close:
                        g.DrawLine(p, x + s * .25f, y + s * .25f, x + s * .75f, y + s * .75f);
                        g.DrawLine(p, x + s * .75f, y + s * .25f, x + s * .25f, y + s * .75f);
                        break;
                    case Ico.Keyboard:
                        using (var path = Theme.Round(new RectangleF(x + s * .08f, y + s * .25f, s * .84f, s * .5f), s * .08f)) g.DrawPath(p, path);
                        for (int i = 0; i < 4; i++) g.FillEllipse(b, x + s * (.2f + i * .18f) - w * .5f, y + s * .4f - w * .5f, w, w);
                        g.DrawLine(p, x + s * .3f, y + s * .6f, x + s * .7f, y + s * .6f);
                        break;
                    case Ico.Maximize:
                        g.DrawRectangle(p, x + s * .25f, y + s * .25f, s * .5f, s * .5f);
                        break;
                    case Ico.Restore:
                        g.DrawRectangle(p, x + s * .22f, y + s * .34f, s * .44f, s * .44f);
                        g.DrawLines(p, new[] { new PointF(x + s * .34f, y + s * .34f), new PointF(x + s * .34f, y + s * .22f),
                            new PointF(x + s * .78f, y + s * .22f), new PointF(x + s * .78f, y + s * .66f), new PointF(x + s * .66f, y + s * .66f) });
                        break;
                    case Ico.Mic:
                        using (var path = Theme.Round(new RectangleF(x + s * .36f, y + s * .08f, s * .28f, s * .5f), s * .14f)) g.DrawPath(p, path);
                        g.DrawArc(p, x + s * .22f, y + s * .3f, s * .56f, s * .44f, 0, 180);
                        g.DrawLine(p, cx, y + s * .74f, cx, y + s * .9f);
                        break;
                    case Ico.Voice:
                        float[] hs = { .25f, .55f, .8f, .45f, .65f, .3f };
                        for (int i = 0; i < hs.Length; i++)
                        {
                            float bx = x + s * (.15f + i * .14f), bh = s * hs[i];
                            g.DrawLine(p, bx, cy - bh / 2, bx, cy + bh / 2);
                        }
                        break;
                    case Ico.Sliders:
                        for (int i = 0; i < 3; i++)
                        {
                            float yy = y + s * (.22f + i * .28f), kx = x + s * (i == 1 ? .65f : i == 0 ? .35f : .5f);
                            g.DrawLine(p, x + s * .12f, yy, x + s * .88f, yy);
                            g.FillEllipse(b, kx - s * .08f, yy - s * .08f, s * .16f, s * .16f);
                        }
                        break;
                    case Ico.Speaker:
                        g.DrawPolygon(p, new[] { new PointF(x + s * .12f, y + s * .38f), new PointF(x + s * .3f, y + s * .38f), new PointF(x + s * .52f, y + s * .18f),
                            new PointF(x + s * .52f, y + s * .82f), new PointF(x + s * .3f, y + s * .62f), new PointF(x + s * .12f, y + s * .62f) });
                        g.DrawArc(p, x + s * .5f, y + s * .3f, s * .2f, s * .4f, -60, 120);
                        g.DrawArc(p, x + s * .5f, y + s * .16f, s * .38f, s * .68f, -60, 120);
                        break;
                    case Ico.Record:
                        g.DrawEllipse(p, x + s * .12f, y + s * .12f, s * .76f, s * .76f);
                        g.FillEllipse(b, x + s * .32f, y + s * .32f, s * .36f, s * .36f);
                        break;
                    case Ico.Headphones:
                        g.DrawArc(p, x + s * .15f, y + s * .15f, s * .7f, s * .7f, 180, 180);
                        g.FillRectangle(b, x + s * .12f, y + s * .5f, s * .16f, s * .3f);
                        g.FillRectangle(b, x + s * .72f, y + s * .5f, s * .16f, s * .3f);
                        break;
                    case Ico.Clean:
                        g.DrawLine(p, x + s * .2f, y + s * .8f, x + s * .62f, y + s * .2f);
                        g.DrawLines(p, new[] { new PointF(x + s * .5f, y + s * .5f), new PointF(x + s * .85f, y + s * .62f), new PointF(x + s * .7f, y + s * .9f), new PointF(x + s * .3f, y + s * .78f) });
                        break;
                    case Ico.Code:
                        g.DrawLines(p, new[] { new PointF(x + s * .32f, y + s * .25f), new PointF(x + s * .1f, cy), new PointF(x + s * .32f, y + s * .75f) });
                        g.DrawLines(p, new[] { new PointF(x + s * .68f, y + s * .25f), new PointF(x + s * .9f, cy), new PointF(x + s * .68f, y + s * .75f) });
                        g.DrawLine(p, x + s * .58f, y + s * .18f, x + s * .42f, y + s * .82f);
                        break;
                    case Ico.Minimize:
                        g.DrawLine(p, x + s * .25f, cy, x + s * .75f, cy);
                        break;
                }
            }
            g.SmoothingMode = old;
        }
    }

    /// <summary>Пункт бічного меню зі значком.</summary>
    class NavButton : DarkControl
    {
        public Ico Icon;
        public bool Selected;
        bool hover;

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            if (Selected || hover)
                using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 10))
                using (var b = new SolidBrush(Selected ? Theme.Card : Color.FromArgb(18, 25, 50))) g.FillPath(b, p);
            if (Selected)
                using (var p = Theme.Round(new RectangleF(0, Height * 0.25f, 4, Height * 0.5f), 2))
                using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
            float s = Height * 0.44f;
            Icons.Draw(g, Icon, new RectangleF(Height * 0.36f, (Height - s) / 2, s, s), Selected ? Theme.Accent : Theme.Mute, Math.Max(1.4f, Height / 24f));
            var tr = new Rectangle((int)(Height * 1.15f), 0, Width - (int)(Height * 1.2f), Height);
            TextRenderer.DrawText(g, Text, Font, tr, Selected ? Theme.Ink : Theme.Mute,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Кнопка заголовка вікна: згорнути чи закрити.</summary>
    class TitleButton : DarkControl
    {
        public Ico Icon;
        bool hover;
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(hover ? (Icon == Ico.Close || Icon == Ico.Power ? Color.FromArgb(196, 43, 28) : Theme.Card) : BackColor);
            float s = Height * 0.42f;
            Icons.Draw(g, Icon, new RectangleF((Width - s) / 2, (Height - s) / 2, s, s), Theme.Ink, 1.3f);
        }
    }

    /// <summary>Картка з великим числом.</summary>
    class StatCard : DarkControl
    {
        public string Title = "", Value = "", Sub = "";
        public Ico Icon;
        public StatCard() { Cursor = Cursors.Default; BackColor = Theme.Bg; }
        public void Set(string value, string sub) { if (value == Value && sub == Sub) return; Value = value; Sub = sub; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 14))
            using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
            float pad = Height * 0.18f, s = Height * 0.24f;
            Icons.Draw(g, Icon, new RectangleF(pad, pad, s, s), Theme.Accent, Math.Max(1.4f, Height / 50f));
            TextRenderer.DrawText(g, Title, Font, new Point((int)(pad + s + pad * 0.6f), (int)(pad + s / 2 - Font.Height / 2f)), Theme.Mute);
            using (var big = new Font(Font.FontFamily, Font.Size * 2.0f, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, Value, big, new Point((int)pad, (int)(Height * 0.42f)), Theme.Ink);
                if (Sub.Length > 0)
                {
                    var sz = TextRenderer.MeasureText(Value, big);
                    TextRenderer.DrawText(g, Sub, Font, new Point((int)(pad + sz.Width), (int)(Height * 0.42f + sz.Height - Font.Height * 1.25f)), Theme.Mute);
                }
            }
        }
    }

}
