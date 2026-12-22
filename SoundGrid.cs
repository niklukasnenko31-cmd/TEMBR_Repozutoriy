using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace Tembr
{
    /// <summary>
    /// Сітка звуків саундборду: квадратні плитки з картинкою, назвою й підписом.
    /// Клік — відтворити, правий клік — меню, під час відтворення — рамка і смужка прогресу.
    /// </summary>
    class SoundGrid : DarkControl, IMessageFilter
    {
        public class Item
        {
            public Sound S;
            public bool Locked, IsAdd;
            public string Sub = "";
        }

        public int TileW = 116, TileH = 150, Gap = 10, GapY = 6, BottomPad = 150, BarW = 10, Step = 120;
        public string EmptyText = "";
        public Func<Sound, float> Progress = s => -1;
        public event Action<Sound> SoundClick;
        public event Action<Sound, Point> SoundMenu;
        public event Action AddClick;

        List<Item> items = new List<Item>();
        float scroll, target;
        int hover = -1, pressed = -1;
        bool dragBar; int dragY; float dragScroll;
        readonly Timer timer = new Timer { Interval = 15 };
        readonly Timer playTimer = new Timer { Interval = 40 };
        readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        readonly Dictionary<string, Image> custom = new Dictionary<string, Image>();

        public SoundGrid()
        {
            BackColor = Theme.Bg;
            Cursor = Cursors.Default;
            AllowDrop = true;
            timer.Tick += (o, e) => Tick();
            playTimer.Tick += (o, e) => { if (AnyPlaying()) Invalidate(); else { playTimer.Stop(); Invalidate(); } };
        }

        public bool PreFilterMessage(ref Message m)
        {
            const int WM_MOUSEWHEEL = 0x020A;
            if (m.Msg != WM_MOUSEWHEEL || !IsHandleCreated || !Visible || m.HWnd == Handle) return false;
            var pos = Cursor.Position;
            if (Native.WindowFromPoint(new Native.POINT { X = pos.X, Y = pos.Y }) != Handle) return false;
            Native.SendMessage(Handle, m.Msg, m.WParam, m.LParam);
            return true;
        }
        protected override void OnHandleCreated(EventArgs e) { Application.AddMessageFilter(this); base.OnHandleCreated(e); }
        protected override void OnHandleDestroyed(EventArgs e) { Application.RemoveMessageFilter(this); base.OnHandleDestroyed(e); }

        int Cols => Math.Max(1, (Width - BarW + Gap) / (TileW + Gap));
        int ContentH => (items.Count + Cols - 1) / Cols * (TileH + GapY) + BottomPad;
        int MaxScroll => Math.Max(0, ContentH - Height);
        float Clamp(float v) => Math.Max(0, Math.Min(MaxScroll, v));

        public void SetItems(List<Item> list, bool resetScroll)
        {
            items = list;
            hover = pressed = -1;
            if (resetScroll) scroll = target = 0;
            scroll = Clamp(scroll); target = Clamp(target);
            Invalidate();
        }

        /// <summary>Скинути збережену картинку звуку (після зміни картинки чи даних).</summary>
        public void Forget(Sound s)
        {
            var keys = new List<string>();
            foreach (var k in cache.Keys) if (k.StartsWith(s.Path + "|")) keys.Add(k);
            foreach (var k in keys) { cache[k].Dispose(); cache.Remove(k); }
            Image img;
            if (custom.TryGetValue(s.Path, out img)) { img?.Dispose(); custom.Remove(s.Path); }
            Invalidate();
        }

        /// <summary>Почати оновлювати прогрес, бо щось заграло.</summary>
        public void Playing() { playTimer.Start(); Invalidate(); }

        bool AnyPlaying()
        {
            foreach (var it in items) if (!it.IsAdd && Progress(it.S) >= 0) return true;
            return false;
        }

        Rectangle TileRect(int i)
        {
            int c = Cols;
            return new Rectangle(i % c * (TileW + Gap), i / c * (TileH + GapY) - (int)Math.Round(scroll), TileW, TileH);
        }

        int HitTest(Point p)
        {
            if (p.X >= Width - BarW) return -1;
            int c = Cols, col = p.X / (TileW + Gap), row = (int)((p.Y + scroll) / (TileH + GapY));
            if (col >= c || p.X % (TileW + Gap) >= TileW) return -1;
            int i = row * c + col;
            return i >= 0 && i < items.Count && TileRect(i).Contains(p) ? i : -1;
        }

        void Tick()
        {
            float ns = scroll + (target - scroll) * 0.3f;
            if (Math.Abs(target - ns) < 0.5f) { ns = target; timer.Stop(); }
            if (ns != scroll) { scroll = ns; Invalidate(); }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            target = Clamp(target - e.Delta / 120f * Step);
            timer.Start();
            base.OnMouseWheel(e);
        }

        Rectangle Thumb()
        {
            if (MaxScroll <= 0) return Rectangle.Empty;
            int h = Math.Max(40, Height * Height / ContentH);
            int y = (int)((Height - h) * (scroll / MaxScroll));
            return new Rectangle(Width - BarW + 2, y, BarW - 4, h);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.X >= Width - BarW && MaxScroll > 0 && e.Button == MouseButtons.Left)
            {
                var th = Thumb();
                if (!th.Contains(e.Location)) { target = scroll = Clamp((e.Y - th.Height / 2f) / Math.Max(1, Height - th.Height) * MaxScroll); Invalidate(); }
                dragBar = true; dragY = e.Y; dragScroll = scroll;
                return;
            }
            pressed = HitTest(e.Location);
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragBar)
            {
                var th = Thumb();
                target = scroll = Clamp(dragScroll + (e.Y - dragY) * MaxScroll / (float)Math.Max(1, Height - th.Height));
                Invalidate();
                return;
            }
            int h = HitTest(e.Location);
            if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragBar) { dragBar = false; Invalidate(); return; }
            int p = pressed; pressed = -1;
            Invalidate();
            if (p >= 0 && p == HitTest(e.Location))
            {
                var it = items[p];
                if (it.IsAdd) AddClick?.Invoke();
                else if (e.Button == MouseButtons.Right) SoundMenu?.Invoke(it.S, PointToScreen(e.Location));
                else if (e.Button == MouseButtons.Left) { SoundClick?.Invoke(it.S); Playing(); }
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnResize(EventArgs e) { scroll = Clamp(scroll); target = Clamp(target); base.OnResize(e); }

        static readonly Color[][] Grads =
        {
            new[] { Color.FromArgb(139, 92, 246), Color.FromArgb(236, 72, 153) },
            new[] { Color.FromArgb(14, 165, 233), Color.FromArgb(30, 58, 138) },
            new[] { Color.FromArgb(34, 197, 94), Color.FromArgb(21, 94, 117) },
            new[] { Color.FromArgb(249, 115, 22), Color.FromArgb(190, 18, 60) },
            new[] { Color.FromArgb(234, 179, 8), Color.FromArgb(194, 65, 12) },
            new[] { Color.FromArgb(20, 184, 166), Color.FromArgb(76, 29, 149) },
        };

        /// <summary>Картинка плитки: вбудована, ваша власна або автоматична (градієнт і хвиля звуку).</summary>
        Bitmap Picture(Sound s, int size)
        {
            string key = s.Path + "|" + size + "|" + (s.Data != null) + "|" + s.Image;
            Bitmap bmp;
            if (cache.TryGetValue(key, out bmp)) return bmp;
            bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                var r = new Rectangle(0, 0, size, size);
                Image src = s.Builtin != null ? SoundLib.Picture(s.Builtin) : CustomImage(s);
                if (src != null)
                {
                    // обрізаємо до квадрата по центру
                    int m = Math.Min(src.Width, src.Height);
                    g.DrawImage(src, r, new Rectangle((src.Width - m) / 2, (src.Height - m) / 2, m, m), GraphicsUnit.Pixel);
                }
                else
                {
                    var c = Grads[(s.Name.GetHashCode() & 0x7fffffff) % Grads.Length];
                    using (var b = new LinearGradientBrush(r, c[0], c[1], 45f)) g.FillRectangle(b, r);
                    if (s.Data != null && s.Data.Length > 0)
                    {
                        // хвиля самого звуку
                        int bars = 24; float bw = size * 0.72f / bars, x0 = size * 0.14f, mid = size * 0.5f;
                        int per = Math.Max(1, s.Data.Length / bars);
                        using (var b = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
                            for (int i = 0; i < bars; i++)
                            {
                                float peak = 0;
                                for (int j = i * per; j < Math.Min(s.Data.Length, (i + 1) * per); j += 16) peak = Math.Max(peak, Math.Abs(s.Data[j]));
                                float h = Math.Max(size * 0.03f, Math.Min(1, peak * 1.2f) * size * 0.5f);
                                using (var p = Theme.Round(new RectangleF(x0 + i * bw + bw * 0.18f, mid - h / 2, bw * 0.64f, h), bw * 0.3f)) g.FillPath(b, p);
                            }
                    }
                    else
                        using (var f = new Font("Segoe UI Symbol", size * 0.36f, GraphicsUnit.Pixel))
                            TextRenderer.DrawText(g, "♫", f, r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
            cache[key] = bmp;
            return bmp;
        }

        Image CustomImage(Sound s)
        {
            if (string.IsNullOrEmpty(s.Image)) return null;
            Image img;
            if (custom.TryGetValue(s.Path, out img)) return img;
            try { using (var b = new Bitmap(s.Image)) img = new Bitmap(b); } catch { img = null; }
            custom[s.Path] = img;
            return img;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (items.Count == 0 && EmptyText.Length > 0)
            {
                TextRenderer.DrawText(g, EmptyText, Font, new Rectangle(0, Font.Height, Width - BarW, Font.Height * 4), Theme.Mute, TextFormatFlags.WordBreak);
                return;
            }
            int c = Cols, rowH = TileH + GapY;
            int first = Math.Max(0, (int)(scroll / rowH)) * c;
            int last = Math.Min(items.Count - 1, ((int)((scroll + Height) / rowH) + 1) * c - 1);
            for (int i = first; i <= last; i++)
            {
                var r = TileRect(i);
                if (e.ClipRectangle.IntersectsWith(r)) PaintTile(g, r, items[i], i == hover, i == pressed);
            }
            var th = Thumb();
            if (!th.IsEmpty)
                using (var p = Theme.Round(th, th.Width / 2f))
                using (var b = new SolidBrush(dragBar ? Color.FromArgb(120, 125, 145) : Color.FromArgb(60, 64, 80)))
                    g.FillPath(b, p);
        }

        void PaintTile(Graphics g, Rectangle box, Item it, bool isHover, bool isPressed)
        {
            int pad = (int)(box.Width * 0.06f), size = box.Width - pad * 2;
            var img = new Rectangle(box.X + pad, box.Y + pad, size, size);
            if (isPressed) img.Inflate(-2, -2);
            float rad = size * 0.16f;
            if (it.IsAdd)
            {
                using (var p = Theme.Round(img, rad))
                {
                    using (var b = new SolidBrush(isHover ? Color.FromArgb(40, 42, 56) : Theme.Card)) g.FillPath(b, p);
                    using (var pen = new Pen(Theme.Accent, Math.Max(1.5f, size / 50f)) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, p);
                }
                using (var f = new Font(Font.FontFamily, size * 0.34f, GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g, "+", f, img, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, "Додати звуки", Font, new Rectangle(box.X, img.Bottom + pad, box.Width, Font.Height + 4), Theme.Ink,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
                using (var sf = new Font(Font.FontFamily, Font.Size * 0.85f))
                    TextRenderer.DrawText(g, "MP3, WAV, M4A…", sf, new Rectangle(box.X, img.Bottom + pad + Font.Height + 2, box.Width, sf.Height + 4), Theme.Mute,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
                return;
            }
            var s = it.S;
            float prog = Progress(s);
            bool playing = prog >= 0;
            var bmp = Picture(s, size);
            using (var path = Theme.Round(img, rad))
            {
                var st = g.Save();
                g.SetClip(path);
                g.DrawImageUnscaled(bmp, img.X, img.Y);
                if (it.Locked) using (var b = new SolidBrush(Color.FromArgb(110, 8, 9, 12))) g.FillRectangle(b, img);
                if (isHover || playing)
                {
                    using (var b = new SolidBrush(Color.FromArgb(isHover ? 110 : 60, 0, 0, 0))) g.FillRectangle(b, img);
                    // кнопка ▶ / ■ посередині
                    float cr = size * 0.17f, cx = img.X + size / 2f, cy = img.Y + size / 2f;
                    using (var b = new SolidBrush(Color.FromArgb(235, 255, 255, 255))) g.FillEllipse(b, cx - cr, cy - cr, cr * 2, cr * 2);
                    using (var b = new SolidBrush(Color.FromArgb(20, 20, 28)))
                    {
                        if (playing && (isHover || true)) g.FillRectangle(b, cx - cr * 0.36f, cy - cr * 0.36f, cr * 0.72f, cr * 0.72f);
                        else g.FillPolygon(b, new[] { new PointF(cx - cr * 0.3f, cy - cr * 0.45f), new PointF(cx + cr * 0.5f, cy), new PointF(cx - cr * 0.3f, cy + cr * 0.45f) });
                    }
                }
                if (playing)
                {
                    float h = Math.Max(3, size * 0.045f);
                    using (var b = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) g.FillRectangle(b, img.X, img.Bottom - h, size, h);
                    using (var b = new LinearGradientBrush(new RectangleF(img.X, img.Bottom - h, size, h), Theme.Accent, Theme.Accent2, 0f))
                        g.FillRectangle(b, img.X, img.Bottom - h, size * Math.Min(1, prog), h);
                }
                g.Restore(st);
                if (playing) using (var pen = new Pen(Theme.Accent2, Math.Max(2f, size / 40f))) g.DrawPath(pen, path);
                else using (var pen = new Pen(Color.FromArgb(40, 255, 255, 255), 1f)) g.DrawPath(pen, path);
            }
            // значки в кутах
            float bs = size * 0.2f;
            if (s.Favorite) Badge(g, img.X + 4, img.Y + 4, bs, Theme.Accent2, "♥");
            if (s.Loop) Badge(g, img.Right - bs - 4, img.Y + 4, bs, Color.FromArgb(30, 31, 40), "↻");
            if (it.Locked) LockBadge(g, img.Right - bs - 4, img.Bottom - bs - 4, bs);
            // назва і підпис
            var tr = new Rectangle(box.X, img.Bottom + pad / 2 + 2, box.Width, Font.Height + 4);
            using (var bf = new Font(Font, FontStyle.Bold))
                TextRenderer.DrawText(g, s.Name, bf, tr, it.Locked ? Color.FromArgb(150, 155, 170) : Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            using (var sf = new Font(Font.FontFamily, Font.Size * 0.85f))
                TextRenderer.DrawText(g, it.Sub, sf, new Rectangle(box.X, tr.Bottom, box.Width, sf.Height + 4), Theme.Mute,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        void LockBadge(Graphics g, float x, float y, float sz)
        {
            using (var b = new SolidBrush(Color.FromArgb(30, 31, 40))) g.FillEllipse(b, x, y, sz, sz);
            using (var p = new Pen(Color.White, Math.Max(1f, sz * 0.06f))) g.DrawEllipse(p, x, y, sz, sz);
            float cx = x + sz / 2, cy = y + sz / 2, bw = sz * 0.42f, bh = sz * 0.32f;
            using (var path = Theme.Round(new RectangleF(cx - bw / 2, cy - bh * 0.2f, bw, bh), sz * 0.05f))
            using (var b = new SolidBrush(Color.White)) g.FillPath(b, path);
            using (var p = new Pen(Color.White, Math.Max(1.2f, sz * 0.08f)))
                g.DrawArc(p, cx - bw * 0.3f, cy - bh * 0.95f, bw * 0.6f, bh * 1.2f, 180, 180);
        }

        void Badge(Graphics g, float x, float y, float sz, Color bg, string text)
        {
            using (var b = new SolidBrush(bg)) g.FillEllipse(b, x, y, sz, sz);
            using (var f = new Font("Segoe UI Symbol", sz * 0.5f, GraphicsUnit.Pixel))
                TextRenderer.DrawText(g, text, f, Rectangle.Round(new RectangleF(x, y, sz, sz)), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose(); playTimer.Dispose();
                foreach (var b in cache.Values) b.Dispose();
                foreach (var i in custom.Values) i?.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>Темне оформлення контекстного меню.</summary>
    class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        class Colors : ProfessionalColorTable
        {
            static readonly Color Bg = Color.FromArgb(28, 30, 40), Hi = Color.FromArgb(60, 50, 100), Line = Color.FromArgb(55, 58, 72);
            public override Color ToolStripDropDownBackground => Bg;
            public override Color ImageMarginGradientBegin => Bg;
            public override Color ImageMarginGradientMiddle => Bg;
            public override Color ImageMarginGradientEnd => Bg;
            public override Color MenuBorder => Line;
            public override Color MenuItemBorder => Hi;
            public override Color MenuItemSelected => Hi;
            public override Color MenuItemSelectedGradientBegin => Hi;
            public override Color MenuItemSelectedGradientEnd => Hi;
            public override Color MenuItemPressedGradientBegin => Hi;
            public override Color MenuItemPressedGradientEnd => Hi;
            public override Color SeparatorDark => Line;
            public override Color SeparatorLight => Bg;
            public override Color CheckBackground => Color.FromArgb(90, 70, 160);
            public override Color CheckSelectedBackground => Color.FromArgb(110, 90, 190);
            public override Color CheckPressedBackground => Color.FromArgb(110, 90, 190);
        }

        public DarkMenuRenderer() : base(new Colors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Color.White : Color.FromArgb(120, 125, 140);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Color.White;
            base.OnRenderArrow(e);
        }
    }
}
