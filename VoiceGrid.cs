using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Tembr
{
    /// <summary>
    /// Сітка голосів одним елементом: усі плитки малюються самі, без сотні окремих вікон.
    /// Тому гортання плавне й без «смуг», а готові аватарки беруться з кешу.
    /// </summary>
    class VoiceGrid : DarkControl, IMessageFilter
    {
        /// <summary>Коліщатко миші гортає сітку, щойно курсор над нею, навіть якщо фокус у полі пошуку.</summary>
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

        public class Item
        {
            public Voice V;
            public bool Selected, Favorite, Locked, Popular, IsAdd;
            public string Badge = "";
        }

        public int TileW = 110, TileH = 132, Gap = 8, GapY = 4, BottomPad = 150, BarW = 10, Step = 110;
        public string EmptyText = "";
        public event Action<Voice> VoiceClick;
        public event Action AddClick;

        List<Item> items = new List<Item>();
        float[] grow = new float[0];
        float scroll, target;
        int hover = -1, pressed = -1;
        bool dragBar; int dragY; float dragScroll;
        readonly Timer timer = new Timer { Interval = 15 };
        readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();

        public VoiceGrid()
        {
            BackColor = Theme.Bg;
            Cursor = Cursors.Default;
            timer.Tick += (o, e) => Tick();
        }

        int Cols => Math.Max(1, (Width - BarW + Gap) / (TileW + Gap));
        int ContentH => (items.Count + Cols - 1) / Cols * (TileH + GapY) + BottomPad;
        int MaxScroll => Math.Max(0, ContentH - Height);

        public void SetItems(List<Item> list, bool resetScroll)
        {
            items = list;
            grow = new float[list.Count];
            hover = pressed = -1;
            if (resetScroll) scroll = target = 0;
            scroll = Clamp(scroll); target = Clamp(target);
            Invalidate();
        }

        float Clamp(float v) => Math.Max(0, Math.Min(MaxScroll, v));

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
            bool busy = false;
            float ns = scroll + (target - scroll) * 0.3f;
            if (Math.Abs(target - ns) < 0.5f) ns = target; else busy = true;
            bool moved = ns != scroll;
            scroll = ns;
            for (int i = 0; i < grow.Length; i++)
            {
                float want = i == hover ? 1 : 0;
                if (i == pressed) continue;
                if (grow[i] != want)
                {
                    grow[i] += (want - grow[i]) * 0.25f;
                    if (Math.Abs(want - grow[i]) < 0.02f) grow[i] = want; else busy = true;
                    moved = true;
                }
            }
            if (moved) Invalidate();
            if (!busy) timer.Stop();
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
            if (e.Button != MouseButtons.Left) return;
            if (e.X >= Width - BarW && MaxScroll > 0)
            {
                var th = Thumb();
                if (!th.Contains(e.Location))
                {
                    // клік по смузі — перескок туди
                    target = scroll = Clamp((e.Y - th.Height / 2f) / Math.Max(1, Height - th.Height) * MaxScroll);
                    Invalidate();
                }
                dragBar = true; dragY = e.Y; dragScroll = scroll;
                return;
            }
            pressed = HitTest(e.Location);
            if (pressed >= 0) { grow[pressed] = -0.6f; Invalidate(); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragBar)
            {
                var th = Thumb();
                float k = MaxScroll / (float)Math.Max(1, Height - th.Height);
                target = scroll = Clamp(dragScroll + (e.Y - dragY) * k);
                Invalidate();
                return;
            }
            int h = HitTest(e.Location);
            if (h != hover)
            {
                hover = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                timer.Start();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragBar) { dragBar = false; return; }
            int p = pressed; pressed = -1;
            timer.Start();
            if (p >= 0 && p == HitTest(e.Location))
            {
                if (items[p].IsAdd) AddClick?.Invoke();
                else VoiceClick?.Invoke(items[p].V);
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hover = -1; timer.Start(); base.OnMouseLeave(e); }

        protected override void OnResize(EventArgs e)
        {
            scroll = Clamp(scroll); target = Clamp(target);
            base.OnResize(e);
        }

        Bitmap AvatarImage(Item it, int d)
        {
            string key = d + "|" + it.V.Art + "|" + it.V.Cat + "|" + it.Selected + "|" + it.Locked;
            Bitmap bmp;
            if (cache.TryGetValue(key, out bmp)) return bmp;
            if (cache.Count > 400) { foreach (var b in cache.Values) b.Dispose(); cache.Clear(); }
            int m = (int)(d * 0.18f);
            bmp = new Bitmap(d + m * 2, d + m * 2, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Avatars.Draw(g, it.V, new RectangleF(m, m, d, d), it.Selected, it.Locked);
            }
            cache[key] = bmp;
            return bmp;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (items.Count == 0 && EmptyText.Length > 0)
            {
                TextRenderer.DrawText(g, EmptyText, Font, new Point(0, (int)(Font.Height * 1.2f)), Theme.Mute);
                return;
            }
            int c = Cols, rowH = TileH + GapY;
            int first = Math.Max(0, (int)(scroll / rowH)) * c;
            int last = Math.Min(items.Count - 1, ((int)((scroll + Height) / rowH) + 1) * c - 1);
            for (int i = first; i <= last; i++)
            {
                var r = TileRect(i);
                if (!e.ClipRectangle.IntersectsWith(r)) continue;
                PaintTile(g, r, items[i], i < grow.Length ? grow[i] : 0, i == hover);
            }
            var th = Thumb();
            if (!th.IsEmpty)
                using (var p = Theme.Round(th, th.Width / 2f))
                using (var b = new SolidBrush(dragBar ? Color.FromArgb(120, 125, 145) : Color.FromArgb(60, 64, 80)))
                    g.FillPath(b, p);
        }

        void PaintTile(Graphics g, Rectangle box, Item it, float gr, bool isHover)
        {
            int di = (int)(box.Width * 0.7f);
            var r = new RectangleF(box.X + (box.Width - di) / 2, box.Y + (int)(box.Width * 0.1f), di, di);
            if (it.IsAdd)
            {
                float inf0 = box.Width * 0.03f * gr;
                r.Inflate(inf0, inf0);
                using (var b = new SolidBrush(isHover ? Color.FromArgb(40, 42, 56) : Theme.Card)) g.FillEllipse(b, r);
                using (var p = new Pen(Theme.Accent, Math.Max(1.5f, di / 40f)) { DashStyle = DashStyle.Dash }) g.DrawEllipse(p, r);
                using (var f = new Font(Font.FontFamily, di * 0.32f, FontStyle.Regular, GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g, "+", f, Rectangle.Round(r), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, "Свій голос", Font, new Rectangle(box.X, (int)(r.Bottom + box.Width * 0.06f), box.Width, (int)(Font.Height * 1.3f)),
                    Theme.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.SingleLine);
                return;
            }
            float inf = box.Width * 0.03f * gr;
            var bmp = AvatarImage(it, di);
            float m = (bmp.Width - di) / 2f;
            if (inf == 0) g.DrawImageUnscaled(bmp, (int)(r.X - m), (int)(r.Y - m));
            else
            {
                r.Inflate(inf, inf);
                float s = r.Width / di;
                var old = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.DrawImage(bmp, r.X - m * s, r.Y - m * s, bmp.Width * s, bmp.Height * s);
                g.InterpolationMode = old;
            }
            if (it.Favorite)
                using (var b = new SolidBrush(Theme.Accent2))
                {
                    float sz = box.Width * 0.17f;
                    g.FillEllipse(b, r.Right - sz * 0.8f, r.Top, sz, sz);
                    using (var f = new Font("Segoe UI Symbol", sz * 0.5f, GraphicsUnit.Pixel))
                        TextRenderer.DrawText(g, "♥", f, Rectangle.Round(new RectangleF(r.Right - sz * 0.8f, r.Top, sz, sz)), Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            if (it.Popular)
            {
                // маленький вогник у лівому верхньому куті: «популярне»
                float sz = box.Width * 0.15f, bx = r.Left + sz * 0.05f, by = r.Top + sz * 0.05f;
                using (var b = new SolidBrush(Color.FromArgb(30, 31, 40))) g.FillEllipse(b, bx, by, sz, sz);
                using (var p = new Pen(Color.FromArgb(255, 140, 60), Math.Max(1f, sz * 0.08f))) g.DrawEllipse(p, bx, by, sz, sz);
                using (var path = new GraphicsPath())
                {
                    float cx = bx + sz / 2, cy = by + sz * 0.56f, h = sz * 0.34f;
                    path.AddBezier(cx, cy - h, cx + h * 0.9f, cy - h * 0.1f, cx + h * 0.8f, cy + h * 0.8f, cx, cy + h * 0.8f);
                    path.AddBezier(cx, cy + h * 0.8f, cx - h * 0.8f, cy + h * 0.8f, cx - h * 0.9f, cy - h * 0.1f, cx, cy - h);
                    using (var b = new LinearGradientBrush(new RectangleF(cx - h, cy - h, h * 2, h * 2), Color.FromArgb(255, 220, 80), Color.FromArgb(255, 90, 40), 90f))
                        g.FillPath(b, path);
                }
            }
            var tr = new Rectangle(box.X, box.Y + (int)(box.Width * 0.1f + di + box.Width * 0.06f), box.Width, (int)(Font.Height * 1.3f));
            TextRenderer.DrawText(g, it.V.Name, Font, tr,
                it.Selected ? Color.White : isHover ? Theme.Ink : it.Locked ? Color.FromArgb(125, 130, 148) : Color.FromArgb(200, 205, 220),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            if (it.Badge.Length > 0)
            {
                var br = new Rectangle(box.X, tr.Bottom, box.Width, (int)(Font.Height * 1.1f));
                using (var sf = new Font(Font.FontFamily, Font.Size * 0.82f))
                    TextRenderer.DrawText(g, it.Badge, sf, br, Theme.Mute, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                foreach (var b in cache.Values) b.Dispose();
                cache.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
