using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Tembr
{
    /// <summary>Випадний список у темному стилі.</summary>
    class DarkCombo : ComboBox
    {
        public DarkCombo()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.Bg;
            ForeColor = Theme.Ink;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { Native.SetWindowTheme(Handle, "DarkMode_CFD", null); } catch { }
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(sel ? Theme.Accent : Theme.Bg)) e.Graphics.FillRectangle(b, e.Bounds);
            if (e.Index >= 0)
                TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, e.Bounds, sel ? Color.White : Theme.Ink,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Плитка голосу на головній сторінці.</summary>
    class VoiceTile : DarkControl
    {
        public Voice V;
        public bool Selected;
        bool hover;
        public VoiceTile() { BackColor = Theme.Bg; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var r = new RectangleF(1, 1, Width - 2, Height - 2);
            using (var p = Theme.Round(r, 12))
            {
                using (var b = new SolidBrush(Selected ? Color.FromArgb(46, 38, 110) : hover ? Theme.CardHover : Theme.Card)) g.FillPath(b, p);
                if (Selected) using (var pen = new Pen(Theme.Accent, 2)) g.DrawPath(pen, p);
            }
            float s = Height * 0.36f;
            Icons.Draw(g, V.Builtin ? Ico.Voice : Ico.Sliders, new RectangleF(Height * 0.24f, (Height - s) / 2, s, s), Selected ? Theme.Gold : Theme.Accent, Math.Max(1.4f, Height / 30f));
            var tr = new Rectangle((int)(Height * 0.24f + s + Height * 0.2f), 0, Width - (int)(Height * 0.24f + s + Height * 0.3f), Height);
            TextRenderer.DrawText(g, V.Name, Font, tr, Theme.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>Поле для однієї клавіші або кнопки миші («натисни й говори»).</summary>
    class KeyBox : DarkControl
    {
        int key;
        bool capturing;
        readonly Timer poll = new Timer { Interval = 30 };
        public event EventHandler KeyChanged, CaptureChanged;
        public bool Capturing => capturing;

        public int Key { get { return key; } set { key = value; Invalidate(); } }

        public KeyBox()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            poll.Tick += (o, e) =>
            {
                // бокові кнопки миші та середня кнопка
                foreach (int vk in new[] { 0x04, 0x05, 0x06 })
                    if ((Native.GetAsyncKeyState(vk) & 0x8000) != 0) { Set(vk); return; }
            };
        }

        public static string KeyText(int vk)
        {
            if (vk == 0) return "не призначено";
            if (vk == 0x04) return "Середня кнопка миші";
            if (vk == 0x05) return "Бокова кнопка миші 1";
            if (vk == 0x06) return "Бокова кнопка миші 2";
            return Hotkeys.KeyName((Keys)vk);
        }

        void SetCapture(bool on)
        {
            if (capturing == on) return;
            capturing = on;
            if (on) poll.Start(); else poll.Stop();
            Invalidate();
            var h = CaptureChanged; if (h != null) h(this, EventArgs.Empty);
        }

        void Set(int vk)
        {
            key = vk;
            SetCapture(false);
            var h = KeyChanged; if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnClick(EventArgs e) { Focus(); SetCapture(!capturing); base.OnClick(e); }
        protected override void OnLostFocus(EventArgs e) { SetCapture(false); base.OnLostFocus(e); }
        protected override bool IsInputKey(Keys keyData) => true;

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (capturing) { OnKey(keyData & Keys.KeyCode); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (capturing) { OnKey(e.KeyCode); e.Handled = true; e.SuppressKeyPress = true; }
            base.OnKeyDown(e);
        }

        void OnKey(Keys k)
        {
            if (k == Keys.Escape) { SetCapture(false); return; }
            if (k == Keys.Back || k == Keys.Delete) { Set(0); return; }
            if (k == Keys.Menu) k = Keys.LMenu;
            if (k == Keys.ControlKey) k = Keys.LControlKey;
            if (k == Keys.ShiftKey) k = Keys.LShiftKey;
            Set((int)k);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 8))
            {
                using (var b = new SolidBrush(Theme.Bg)) g.FillPath(b, p);
                using (var pen = new Pen(capturing ? Theme.Accent : Theme.Line, capturing ? 2f : 1f)) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, capturing ? "Натисніть клавішу або кнопку миші…" : KeyText(key), Font, ClientRectangle,
                capturing ? Theme.Accent : key == 0 ? Theme.Mute : Theme.Ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        protected override void Dispose(bool disposing) { if (disposing) poll.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Головна панель: велика кнопка, назва голосу й живі індикатори рівня.</summary>
    class Hero : DarkControl
    {
        public Func<bool> IsOn = () => true, IsMuted = () => false;
        public Func<string> Title = () => "", Sub = () => "";
        public Func<float> InLevel = () => 0, OutLevel = () => 0;
        public Action PowerClick;
        PointF pc; float pr;
        readonly float[] histIn = new float[64], histOut = new float[64];
        int hi;

        public Hero() { Cursor = Cursors.Default; }

        public void Tick()
        {
            histIn[hi] = InLevel(); histOut[hi] = OutLevel();
            hi = (hi + 1) % histIn.Length;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            pr = Height * 0.27f;
            pc = new PointF(Width - pr - Height * 0.18f, Height / 2f);
        }

        bool InPower(Point p) { float dx = p.X - pc.X, dy = p.Y - pc.Y; return dx * dx + dy * dy <= pr * pr; }
        protected override void OnMouseMove(MouseEventArgs e) { Cursor = InPower(e.Location) ? Cursors.Hand : Cursors.Default; }
        protected override void OnMouseClick(MouseEventArgs e) { if (InPower(e.Location) && PowerClick != null) PowerClick(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);
            var rr = new RectangleF(0, 0, Width - 1, Height - 1);
            bool on = IsOn(), muted = IsMuted();
            using (var clip = Theme.Round(rr, 18))
            {
                using (var bg = new LinearGradientBrush(rr, Color.FromArgb(24, 18, 64), Color.FromArgb(12, 18, 44), 0f)) g.FillPath(bg, clip);
                g.SetClip(clip);
                // хвиля голосу на фоні

                DrawWave(g, histIn, Color.FromArgb(70, 120, 140, 200), Height * 0.72f, Height * 0.28f);
                DrawWave(g, histOut, Color.FromArgb(150, Theme.Accent), Height * 0.72f, Height * 0.38f);
                g.ResetClip();
            }
            using (var ft = new Font("Segoe UI Semibold", Height / 260f * 24f))
                TextRenderer.DrawText(g, Title(), ft, new Point((int)(Height * 0.12f), (int)(Height * 0.14f)), Color.White, Color.Transparent);
            using (var fs = new Font("Segoe UI", Height / 260f * 10.5f))
                TextRenderer.DrawText(g, Sub(), fs, new Rectangle((int)(Height * 0.13f), (int)(Height * 0.36f), (int)(pc.X - pr - Height * 0.3f), (int)(Height * 0.3f)),
                    Theme.Mute, TextFormatFlags.WordBreak);
            // рівні
            DrawBar(g, "Мікрофон", InLevel(), Height * 0.13f, Height * 0.70f);
            DrawBar(g, "Вихід", OutLevel(), Height * 0.13f, Height * 0.83f);

            if (on && !muted)
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(pc.X - pr * 1.5f, pc.Y - pr * 1.5f, pr * 3, pr * 3);
                    using (var gl = new PathGradientBrush(path))
                    {
                        gl.CenterColor = Color.FromArgb(120, Theme.Accent);
                        gl.SurroundColors = new[] { Color.FromArgb(0, Theme.Accent) };
                        g.FillPath(gl, path);
                    }
                }
            Color btn = muted ? Color.FromArgb(150, 50, 50) : on ? Theme.Accent : Color.FromArgb(40, 48, 80);
            using (var pb = new SolidBrush(btn)) g.FillEllipse(pb, pc.X - pr, pc.Y - pr, pr * 2, pr * 2);
            using (var pp = new Pen(Color.FromArgb(90, 255, 255, 255), 1.5f)) g.DrawEllipse(pp, pc.X - pr, pc.Y - pr, pr * 2, pr * 2);
            float isz = pr * 0.9f;
            Icons.Draw(g, muted ? Ico.Mic : Ico.Power, new RectangleF(pc.X - isz / 2, pc.Y - isz / 2, isz, isz), Color.White, Math.Max(2.5f, pr / 12f));
            using (var fs = new Font("Segoe UI Semibold", Height / 260f * 10f))
            {
                string st = muted ? "Мікрофон вимкнено" : on ? "Ефекти увімкнено" : "Без ефектів";
                var sz = TextRenderer.MeasureText(st, fs);
                TextRenderer.DrawText(g, st, fs, new Point((int)(pc.X - sz.Width / 2f), (int)(pc.Y + pr + Height * 0.04f)), Color.White, Color.Transparent);
            }
        }

        void DrawWave(Graphics g, float[] h, Color c, float cy, float amp)
        {
            int n = h.Length;
            var pts = new PointF[n];
            float w = Width * 0.62f, x0 = Width * 0.0f;
            for (int i = 0; i < n; i++)
            {
                float v = h[(hi + i) % n];
                float sign = i % 2 == 0 ? -1 : 1;
                pts[i] = new PointF(x0 + w * i / (n - 1), cy + sign * Math.Min(1, v * 2.5f) * amp * 0.5f);
            }
            using (var p = new Pen(c, Math.Max(1.5f, Height / 140f))) g.DrawCurve(p, pts, 0.5f);
        }

        void DrawBar(Graphics g, string label, float v, float x, float y)
        {
            float h = Height * 0.035f, w = Width * 0.32f, lx = x + Height * 0.42f;
            using (var f = new Font("Segoe UI", Height / 260f * 9f))
                TextRenderer.DrawText(g, label, f, new Point((int)x, (int)(y - h * 0.9f)), Theme.Mute, Color.Transparent);
            using (var p = Theme.Round(new RectangleF(lx, y - h / 2, w, h), h / 2))
            using (var b = new SolidBrush(Color.FromArgb(40, 255, 255, 255))) g.FillPath(b, p);
            float db = v > 1e-5f ? (float)(20 * Math.Log10(v)) : -60;
            float u = Math.Max(0, Math.Min(1, (db + 60) / 60));
            if (u > 0.01f)
            {
                Color c = u > 0.93f ? Color.FromArgb(255, 90, 90) : u > 0.8f ? Theme.Gold : Color.FromArgb(94, 243, 140);
                using (var p = Theme.Round(new RectangleF(lx, y - h / 2, w * u, h), h / 2))
                using (var b = new SolidBrush(c)) g.FillPath(b, p);
            }
        }
    }
}
