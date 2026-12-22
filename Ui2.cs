using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Tembr
{
    /// <summary>Аватарки голосів: кольоровий круг категорії й простий білий малюнок.</summary>
    static class Avatars
    {
        static readonly Dictionary<string, Color[]> Colors = new Dictionary<string, Color[]>
        {
            { "Люди", new[] { Color.FromArgb(56, 132, 255), Color.FromArgb(34, 211, 238) } },
            { "Глибокі", new[] { Color.FromArgb(67, 56, 202), Color.FromArgb(30, 27, 75) } },
            { "Високі", new[] { Color.FromArgb(244, 114, 182), Color.FromArgb(251, 146, 60) } },
            { "Роботи", new[] { Color.FromArgb(20, 184, 166), Color.FromArgb(21, 94, 117) } },
            { "Жахи", new[] { Color.FromArgb(220, 38, 38), Color.FromArgb(40, 10, 20) } },
            { "Техніка", new[] { Color.FromArgb(245, 158, 11), Color.FromArgb(120, 53, 15) } },
            { "Простір", new[] { Color.FromArgb(14, 165, 233), Color.FromArgb(30, 58, 138) } },
            { "Мої", new[] { Color.FromArgb(139, 92, 246), Color.FromArgb(236, 72, 153) } },
            { "Експерименти", new[] { Color.FromArgb(132, 204, 22), Color.FromArgb(21, 94, 63) } },
            { "Музика", new[] { Color.FromArgb(217, 70, 239), Color.FromArgb(76, 29, 149) } },
            { "Фан", new[] { Color.FromArgb(250, 204, 21), Color.FromArgb(234, 88, 12) } },
        };

        static readonly Dictionary<string, Image> pictures = new Dictionary<string, Image>();
        static System.IO.Compression.ZipArchive pack;
        static bool packTried;

        /// <summary>Картинка голосу з архіву art.zip, вшитого в програму, або null.</summary>
        public static Image Picture(string art)
        {
            if (string.IsNullOrEmpty(art)) return null;
            Image img;
            if (pictures.TryGetValue(art, out img)) return img;
            try
            {
                if (!packTried)
                {
                    packTried = true;
                    var s = typeof(Avatars).Assembly.GetManifestResourceStream("art.zip");
                    if (s != null) pack = new System.IO.Compression.ZipArchive(s, System.IO.Compression.ZipArchiveMode.Read);
                }
                var entry = pack?.GetEntry(art + ".jpg");
                if (entry != null)
                    using (var es = entry.Open())
                    using (var ms = new System.IO.MemoryStream())
                    {
                        es.CopyTo(ms);
                        ms.Position = 0;
                        using (var b = new Bitmap(ms)) img = new Bitmap(b);
                    }
            }
            catch { img = null; }
            pictures[art] = img;
            return img;
        }

        public static void Draw(Graphics g, Voice v, RectangleF r, bool glow, bool locked = false)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color[] c;
            if (!Colors.TryGetValue(v.Cat ?? "Мої", out c)) c = Colors["Мої"];
            if (glow)
                using (var path = new GraphicsPath())
                {
                    var gr = RectangleF.Inflate(r, r.Width * 0.14f, r.Height * 0.14f);
                    path.AddEllipse(gr);
                    using (var b = new PathGradientBrush(path))
                    {
                        b.CenterColor = Color.FromArgb(170, Theme.Accent2);
                        b.SurroundColors = new[] { Color.FromArgb(0, Theme.Accent2) };
                        b.FocusScales = new PointF(0.7f, 0.7f);
                        g.FillPath(b, path);
                    }
                }
            // темна рамка навколо кульки
            using (var b = new SolidBrush(Color.FromArgb(24, 25, 32))) g.FillEllipse(b, r);
            var outer = r;
            r = RectangleF.Inflate(r, -r.Width * 0.06f, -r.Height * 0.06f);
            var pic = Picture(v.Art);
            if (pic != null)
            {
                // намальована картинка голосу в колі
                var state = g.Save();
                using (var clip = new GraphicsPath()) { clip.AddEllipse(r); g.SetClip(clip); }
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(pic, r);
                g.Restore(state);
                if (glow) using (var p = new Pen(Color.White, Math.Max(2f, outer.Width / 34f))) g.DrawEllipse(p, outer);
                if (locked) DrawLock(g, outer);
                return;
            }
            using (var b = new LinearGradientBrush(r, c[0], c[1], 45f)) g.FillEllipse(b, r);
            // світлий відблиск зверху
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(r.X + r.Width * 0.12f, r.Y + r.Height * 0.04f, r.Width * 0.76f, r.Height * 0.5f);
                using (var b = new PathGradientBrush(path))
                {
                    b.CenterColor = Color.FromArgb(55, 255, 255, 255);
                    b.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) };
                    g.FillPath(b, path);
                }
            }
            if (glow) using (var p = new Pen(Color.White, Math.Max(2f, outer.Width / 34f))) g.DrawEllipse(p, outer);
            if (GlyphData.Has(v.Art))
            {
                float gs = r.Width * 0.62f;
                GlyphData.Draw(g, v.Art, new RectangleF(r.X + (r.Width - gs) / 2, r.Y + (r.Height - gs) / 2, gs, gs), Color.FromArgb(200, 20, 20, 40));
            }
            else Glyph(g, v, RectangleF.Inflate(r, -r.Width * 0.18f, -r.Height * 0.18f));
            if (locked) DrawLock(g, outer);
        }

        /// <summary>Затемнення і замочок для Pro-голосу без Pro.</summary>
        static void DrawLock(Graphics g, RectangleF r)
        {
            using (var b = new SolidBrush(Color.FromArgb(120, 8, 9, 12))) g.FillEllipse(b, r);
            float lr = r.Width * 0.13f, lx = r.X + r.Width * 0.83f, ly = r.Y + r.Height * 0.83f;
            using (var b = new SolidBrush(Color.FromArgb(30, 31, 40))) g.FillEllipse(b, lx - lr, ly - lr, lr * 2, lr * 2);
            using (var p = new Pen(Color.White, Math.Max(1f, r.Width * 0.012f))) g.DrawEllipse(p, lx - lr, ly - lr, lr * 2, lr * 2);
            float bw = lr * 0.95f, bh = lr * 0.7f;
            using (var path = Theme.Round(new RectangleF(lx - bw / 2, ly - bh * 0.15f, bw, bh), lr * 0.12f))
            using (var b = new SolidBrush(Color.White)) g.FillPath(b, path);
            using (var p = new Pen(Color.White, Math.Max(1.2f, r.Width * 0.018f)))
                g.DrawArc(p, lx - bw * 0.32f, ly - bh * 0.95f, bw * 0.64f, bh * 1.15f, 180, 180);
        }

        static void Glyph(Graphics g, Voice v, RectangleF r)
        {
            float x = r.X, y = r.Y, s = r.Width, w = Math.Max(1.6f, s / 14f);
            Func<float, float, PointF> P = (u, t) => new PointF(x + s * u, y + s * t);
            Func<float, float, float, float, RectangleF> R = (u, t, ww, hh) => new RectangleF(x + s * u, y + s * t, s * ww, s * hh);
            using (var p = new Pen(Color.White, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var f = new SolidBrush(Color.White))
            using (var dark = new SolidBrush(Color.FromArgb(200, 20, 20, 40)))
            {
                switch (v.Art)
                {
                    case "mic":
                    case "announcer":
                        using (var path = Theme.Round(R(.36f, .05f, .28f, .52f), s * .14f)) g.FillPath(f, path);
                        g.DrawArc(p, R(.22f, .3f, .56f, .45f), 0, 180);
                        g.DrawLine(p, P(.5f, .75f), P(.5f, .92f));
                        if (v.Art == "announcer") { g.DrawArc(p, R(.7f, .15f, .2f, .35f), -60, 120); g.DrawArc(p, R(.1f, .15f, .2f, .35f), 120, 120); }
                        break;
                    case "deep":
                    case "down":
                        g.DrawLines(p, new[] { P(.2f, .3f), P(.5f, .6f), P(.8f, .3f) });
                        if (v.Art == "deep") g.DrawLines(p, new[] { P(.2f, .52f), P(.5f, .82f), P(.8f, .52f) });
                        break;
                    case "up":
                        g.DrawLines(p, new[] { P(.2f, .65f), P(.5f, .35f), P(.8f, .65f) });
                        break;
                    case "old":
                        g.DrawEllipse(p, R(.08f, .28f, .34f, .3f)); g.DrawEllipse(p, R(.58f, .28f, .34f, .3f));
                        g.DrawLine(p, P(.42f, .4f), P(.58f, .4f));
                        g.DrawArc(p, R(.25f, .62f, .25f, .2f), 200, 140); g.DrawArc(p, R(.5f, .62f, .25f, .2f), 200, 140);
                        break;
                    case "baby":
                        g.DrawEllipse(p, R(.12f, .1f, .76f, .8f));
                        g.FillEllipse(f, R(.32f, .38f, .1f, .12f)); g.FillEllipse(f, R(.58f, .38f, .1f, .12f));
                        g.FillEllipse(f, R(.43f, .6f, .14f, .14f));
                        break;
                    case "chipmunk":
                        g.FillEllipse(f, R(.08f, .05f, .26f, .26f)); g.FillEllipse(f, R(.66f, .05f, .26f, .26f));
                        g.DrawEllipse(p, R(.15f, .18f, .7f, .7f));
                        g.FillRectangle(f, R(.41f, .6f, .08f, .2f)); g.FillRectangle(f, R(.51f, .6f, .08f, .2f));
                        break;
                    case "elf":
                        g.DrawEllipse(p, R(.25f, .15f, .5f, .7f));
                        g.FillPolygon(f, new[] { P(.27f, .4f), P(.0f, .15f), P(.25f, .55f) });
                        g.FillPolygon(f, new[] { P(.73f, .4f), P(1f, .15f), P(.75f, .55f) });
                        break;
                    case "giant":
                        g.FillPolygon(f, new[] { P(0f, .9f), P(.35f, .25f), P(.5f, .5f), P(.65f, .1f), P(1f, .9f) });
                        break;
                    case "troll":
                        g.DrawEllipse(p, R(.12f, .12f, .76f, .76f));
                        g.FillEllipse(f, R(.3f, .35f, .12f, .12f)); g.FillEllipse(f, R(.58f, .35f, .12f, .12f));
                        g.DrawLine(p, P(.3f, .65f), P(.7f, .65f));
                        g.FillPolygon(f, new[] { P(.32f, .65f), P(.37f, .5f), P(.42f, .65f) });
                        g.FillPolygon(f, new[] { P(.58f, .65f), P(.63f, .5f), P(.68f, .65f) });
                        break;
                    case "robot":
                    case "cyborg":
                        using (var path = Theme.Round(R(.15f, .25f, .7f, .6f), s * .1f)) g.DrawPath(p, path);
                        g.DrawLine(p, P(.5f, .25f), P(.5f, .08f)); g.FillEllipse(f, R(.44f, .02f, .12f, .12f));
                        g.FillRectangle(f, R(.3f, .42f, .14f, .12f));
                        if (v.Art == "cyborg")
                            using (var red = new SolidBrush(Color.FromArgb(255, 80, 80))) g.FillEllipse(red, R(.55f, .4f, .16f, .16f));
                        else g.FillRectangle(f, R(.56f, .42f, .14f, .12f));
                        g.DrawLine(p, P(.33f, .7f), P(.67f, .7f));
                        break;
                    case "android":
                        using (var path = Theme.Round(R(.15f, .15f, .7f, .7f), s * .3f)) g.DrawPath(p, path);
                        using (var path = Theme.Round(R(.25f, .38f, .5f, .16f), s * .08f)) g.FillPath(f, path);
                        break;
                    case "alien":
                        g.DrawPolygon(p, new[] { P(.5f, .92f), P(.15f, .4f), P(.3f, .1f), P(.7f, .1f), P(.85f, .4f) });
                        g.FillEllipse(f, R(.24f, .38f, .2f, .12f)); g.FillEllipse(f, R(.56f, .38f, .2f, .12f));
                        break;
                    case "demon":
                        g.FillPolygon(f, new[] { P(.2f, .35f), P(.08f, .02f), P(.35f, .25f) });
                        g.FillPolygon(f, new[] { P(.8f, .35f), P(.92f, .02f), P(.65f, .25f) });
                        g.DrawEllipse(p, R(.18f, .22f, .64f, .68f));
                        g.FillPolygon(f, new[] { P(.3f, .45f), P(.45f, .5f), P(.3f, .55f) });
                        g.FillPolygon(f, new[] { P(.7f, .45f), P(.55f, .5f), P(.7f, .55f) });
                        break;
                    case "monster":
                        g.DrawEllipse(p, R(.1f, .1f, .8f, .8f));
                        g.DrawLines(p, new[] { P(.25f, .55f), P(.33f, .7f), P(.42f, .55f), P(.5f, .7f), P(.58f, .55f), P(.67f, .7f), P(.75f, .55f) });
                        g.FillEllipse(f, R(.3f, .28f, .14f, .14f)); g.FillEllipse(f, R(.56f, .28f, .14f, .14f));
                        break;
                    case "ghost":
                        using (var path = new GraphicsPath())
                        {
                            path.AddArc(R(.2f, .08f, .6f, .6f), 180, 180);
                            path.AddLines(new[] { P(.8f, .38f), P(.8f, .9f), P(.7f, .8f), P(.6f, .9f), P(.5f, .8f), P(.4f, .9f), P(.3f, .8f), P(.2f, .9f), P(.2f, .38f) });
                            path.CloseFigure();
                            g.FillPath(f, path);
                        }
                        g.FillEllipse(dark, R(.35f, .35f, .1f, .14f)); g.FillEllipse(dark, R(.55f, .35f, .1f, .14f));
                        break;
                    case "zombie":
                        g.DrawEllipse(p, R(.12f, .12f, .76f, .76f));
                        g.DrawLine(p, P(.3f, .38f), P(.42f, .46f)); g.DrawLine(p, P(.42f, .38f), P(.3f, .46f));
                        g.FillEllipse(f, R(.58f, .36f, .12f, .12f));
                        g.DrawLine(p, P(.3f, .66f), P(.7f, .66f));
                        for (int i = 0; i < 3; i++) g.DrawLine(p, P(.36f + i * .14f, .6f), P(.36f + i * .14f, .72f));
                        break;
                    case "whisper":
                        g.FillEllipse(f, R(.2f, .45f, .12f, .12f)); g.FillEllipse(f, R(.44f, .45f, .12f, .12f)); g.FillEllipse(f, R(.68f, .45f, .12f, .12f));
                        break;
                    case "radio":
                    case "pilot":
                        if (v.Art == "radio")
                        {
                            using (var path = Theme.Round(R(.28f, .25f, .44f, .7f), s * .08f)) g.DrawPath(p, path);
                            g.DrawLine(p, P(.38f, .25f), P(.38f, .02f));
                            for (int i = 0; i < 3; i++) g.DrawLine(p, P(.38f, .45f + i * .1f), P(.62f, .45f + i * .1f));
                        }
                        else
                        {
                            g.DrawArc(p, R(.15f, .12f, .7f, .7f), 180, 180);
                            g.FillRectangle(f, R(.1f, .45f, .16f, .3f)); g.FillRectangle(f, R(.74f, .45f, .16f, .3f));
                            g.DrawBezier(p, P(.18f, .75f), P(.2f, .92f), P(.4f, .92f), P(.5f, .88f));
                        }
                        break;
                    case "phone":
                        using (var path = Theme.Round(R(.3f, .08f, .4f, .84f), s * .08f)) g.DrawPath(p, path);
                        g.FillEllipse(f, R(.46f, .76f, .08f, .08f));
                        break;
                    case "megaphone":
                        g.DrawPolygon(p, new[] { P(.15f, .4f), P(.35f, .4f), P(.8f, .15f), P(.8f, .85f), P(.35f, .6f), P(.15f, .6f) });
                        g.DrawLine(p, P(.3f, .6f), P(.35f, .8f));
                        break;
                    case "astronaut":
                        g.DrawEllipse(p, R(.1f, .1f, .8f, .8f));
                        using (var path = Theme.Round(R(.22f, .3f, .56f, .34f), s * .17f)) g.FillPath(f, path);
                        break;
                    case "cave":
                        g.DrawArc(p, R(.12f, .2f, .76f, .9f), 180, 180);
                        g.DrawLine(p, P(.12f, .65f), P(.12f, .9f)); g.DrawLine(p, P(.88f, .65f), P(.88f, .9f));
                        g.FillPolygon(f, new[] { P(.35f, .3f), P(.4f, .5f), P(.45f, .28f) });
                        g.FillPolygon(f, new[] { P(.55f, .27f), P(.6f, .45f), P(.65f, .3f) });
                        break;
                    case "water":
                        for (int i = 0; i < 3; i++)
                            g.DrawBezier(p, P(.1f, .35f + i * .2f), P(.3f, .25f + i * .2f), P(.5f, .45f + i * .2f), P(.9f, .3f + i * .2f));
                        break;
                    case "stadium":
                        g.DrawEllipse(p, R(.05f, .25f, .9f, .5f));
                        g.DrawEllipse(p, R(.25f, .38f, .5f, .24f));
                        break;
                    case "hall":
                        g.DrawLine(p, P(.1f, .2f), P(.9f, .2f)); g.DrawLine(p, P(.1f, .85f), P(.9f, .85f));
                        for (int i = 0; i < 4; i++) g.DrawLine(p, P(.2f + i * .2f, .28f), P(.2f + i * .2f, .78f));
                        break;
                    case "lab":      // колба
                        g.DrawLine(p, P(.4f, .12f), P(.6f, .12f));
                        g.DrawLines(p, new[] { P(.44f, .12f), P(.44f, .42f), P(.2f, .84f), P(.8f, .84f), P(.56f, .42f), P(.56f, .12f) });
                        g.DrawLine(p, P(.31f, .64f), P(.69f, .64f));
                        break;
                    case "wall":
                        for (int row = 0; row < 3; row++)
                            for (int i = 0; i < 3; i++)
                                g.DrawRectangle(p, x + s * ((row % 2) * .14f + i * .3f), y + s * (.15f + row * .25f), s * .28f, s * .22f);
                        break;
                    default:
                        string ch = string.IsNullOrEmpty(v.Name) ? "?" : v.Name.Substring(0, 1).ToUpper();
                        using (var font = new Font("Segoe UI Semibold", Math.Max(6f, s * 0.42f), GraphicsUnit.Pixel))
                        {
                            var sz = g.MeasureString(ch, font);
                            g.DrawString(ch, font, f, x + (s - sz.Width) / 2, y + (s - sz.Height) / 2);
                        }
                        break;
                }
            }
        }
    }

    /// <summary>Плитка голосу: кругла аватарка й назва під нею.</summary>
    class AvatarTile : DarkControl
    {
        public Voice V;
        public bool Selected, Favorite, Locked, Popular;
        public string Badge = "";
        bool hover;
        float grow;           // 0…1: наскільки аватарка збільшена під курсором
        Timer anim;
        public AvatarTile() { BackColor = Theme.Bg; }

        Bitmap cache;
        string cacheKey;

        /// <summary>Аватарка, намальована один раз (перемальовується лише коли щось змінилось).</summary>
        Bitmap AvatarImage(int d)
        {
            string key = d + "|" + V.Art + "|" + V.Cat + "|" + Selected + "|" + Locked;
            if (cache != null && cacheKey == key) return cache;
            cache?.Dispose();
            int m = (int)(d * 0.18f);
            cache = new Bitmap(d + m * 2, d + m * 2, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(cache))
            {
                g.Clear(Color.Transparent);
                Avatars.Draw(g, V, new RectangleF(m, m, d, d), Selected, Locked);
            }
            cacheKey = key;
            return cache;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { cache?.Dispose(); cache = null; anim?.Stop(); }
            base.Dispose(disposing);
        }

        void AnimateTo(float to)
        {
            float from = grow;
            anim?.Stop();
            anim = Anim.Run(140, k => { grow = from + (to - from) * k; Invalidate(); });
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; AnimateTo(1); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; AnimateTo(0); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { grow = -0.6f; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { AnimateTo(hover ? 1 : 0); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int di = (int)(Width * 0.7f);
            float d = di;
            var r = new RectangleF((Width - di) / 2, (int)(Width * 0.1f), d, d);
            float inf = Width * 0.03f * grow;
            r.Inflate(inf, inf);
            // готова картинка з кешу: під час гортання нічого не перемальовується заново
            var bmp = AvatarImage(di);
            float m = (bmp.Width - di) / 2f;
            if (inf == 0) g.DrawImageUnscaled(bmp, (int)(r.X - m), (int)(r.Y - m));
            else
            {
                float s = r.Width / d;
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.DrawImage(bmp, r.X - m * s, r.Y - m * s, bmp.Width * s, bmp.Height * s);
            }
            if (Favorite)
                using (var b = new SolidBrush(Theme.Accent2))
                {
                    float sz = Width * 0.17f;
                    g.FillEllipse(b, r.Right - sz * 0.8f, r.Top, sz, sz);
                    using (var f = new Font("Segoe UI Symbol", sz * 0.5f, GraphicsUnit.Pixel))
                        TextRenderer.DrawText(g, "♥", f, Rectangle.Round(new RectangleF(r.Right - sz * 0.8f, r.Top, sz, sz)), Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            if (Popular)
            {
                // маленький вогник у лівому верхньому куті: «популярне», не заважає
                float sz = Width * 0.15f, bx = r.Left + sz * 0.05f, by = r.Top + sz * 0.05f;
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
            var tr = new Rectangle(0, (int)(r.Bottom + Width * 0.06f), Width, (int)(Font.Height * 1.3f));
            TextRenderer.DrawText(g, V.Name, Font, tr, Selected ? Color.White : hover ? Theme.Ink : Locked ? Color.FromArgb(125, 130, 148) : Color.FromArgb(200, 205, 220),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            if (Badge.Length > 0)
            {
                var br = new Rectangle(0, tr.Bottom, Width, (int)(Font.Height * 1.1f));
                using (var sf = new Font(Font.FontFamily, Font.Size * 0.82f))
                    TextRenderer.DrawText(g, Badge, sf, br, Theme.Mute, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
    }

    /// <summary>Кнопка вузької бічної смуги: лише значок і підказка.</summary>
    class RailButton : DarkControl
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
            var r = new RectangleF(Width * 0.14f, Height * 0.08f, Width * 0.72f, Height * 0.84f);
            if (Selected || hover)
                using (var p = Theme.Round(r, Width * 0.18f))
                {
                    if (Selected)
                        using (var b = new LinearGradientBrush(r, Theme.Accent, Theme.Accent2, 45f)) g.FillPath(b, p);
                    else using (var b = new SolidBrush(Theme.CardHover)) g.FillPath(b, p);
                }
            float s = Width * 0.36f;
            Icons.Draw(g, Icon, new RectangleF((Width - s) / 2, (Height - s) / 2, s, s), Selected ? Color.White : Theme.Mute, Math.Max(1.5f, Width / 30f));
        }
    }

    /// <summary>Кнопка-категорія над сіткою голосів.</summary>
    class Chip : DarkControl
    {
        public bool Selected;
        bool hover;
        public Chip() { BackColor = Theme.Bg; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var p = Theme.Round(r, 8))
            {
                if (Selected) using (var b = new LinearGradientBrush(r, Theme.Accent, Theme.Accent2, 0f)) g.FillPath(b, p);
                else using (var b = new SolidBrush(hover ? Theme.CardHover : Theme.Card)) g.FillPath(b, p);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Selected ? Color.White : Theme.Ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>Плаваюча панель унизу: ефект, мікрофон (велика кнопка), чути себе.</summary>
    class DockBar : DarkControl
    {
        public Func<bool> FxOn = () => true, MicMuted = () => false, Hearing = () => false;
        public Func<float> Level = () => 0;
        public Action FxClick, MicClick, HearClick;
        RectangleF fx, mic, hear;
        int hot = -1, pressed = -1;
        readonly ToolTip tip = new ToolTip();

        public DockBar() { Cursor = Cursors.Default; }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            float h = Height, small = h * 0.56f, big = h * 0.92f;
            float cx = Width / 2f;
            mic = new RectangleF(cx - big / 2, (h - big) / 2, big, big);
            fx = new RectangleF(mic.Left - small - h * 0.28f, (h - small) / 2, small, small);
            hear = new RectangleF(mic.Right + h * 0.28f, (h - small) / 2, small, small);
            using (var p = Theme.Round(new RectangleF(0, 0, Width, Height), h * 0.32f)) Region = new Region(p);
        }

        int Hit(Point p)
        {
            if (In(mic, p)) return 1;
            if (In(fx, p)) return 0;
            if (In(hear, p)) return 2;
            return -1;
        }

        static bool In(RectangleF r, Point p)
        {
            float dx = p.X - (r.X + r.Width / 2), dy = p.Y - (r.Y + r.Height / 2);
            return dx * dx + dy * dy <= r.Width * r.Width / 4;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = Hit(e.Location);
            if (h != hot)
            {
                hot = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                tip.SetToolTip(this, h == 0 ? "Ефект голосу: увімкнути чи вимкнути" : h == 1 ? "Мікрофон: увімкнути чи вимкнути" : h == 2 ? "Чути себе в навушниках" : "");
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e) { pressed = Hit(e.Location); Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = -1; Invalidate(); base.OnMouseUp(e); }

        static RectangleF Press(RectangleF r, bool on) => on ? RectangleF.Inflate(r, -r.Width * 0.05f, -r.Height * 0.05f) : r;

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int h = Hit(e.Location);
            if (h == 0) FxClick?.Invoke();
            else if (h == 1) MicClick?.Invoke();
            else if (h == 2) HearClick?.Invoke();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(28, 30, 40));
            using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255), 1.5f))
            using (var p = Theme.Round(new RectangleF(0.75f, 0.75f, Width - 1.5f, Height - 1.5f), Height * 0.32f))
                g.DrawPath(pen, p);

            Small(g, Press(fx, pressed == 0), Ico.Power, FxOn(), hot == 0);
            Small(g, Press(hear, pressed == 2), Ico.Headphones, Hearing(), hot == 2);
            var mic = Press(this.mic, pressed == 1);

            bool muted = MicMuted();
            float lv = Math.Min(1, Level() * 3f);
            if (!muted)
                using (var path = new GraphicsPath())
                {
                    var gr = RectangleF.Inflate(mic, mic.Width * (0.12f + lv * 0.18f), mic.Height * (0.12f + lv * 0.18f));
                    path.AddEllipse(gr);
                    using (var b = new PathGradientBrush(path))
                    {
                        b.CenterColor = Color.FromArgb(200, Theme.Accent2);
                        b.SurroundColors = new[] { Color.FromArgb(0, Theme.Accent2) };
                        b.FocusScales = new PointF(0.75f, 0.75f);
                        g.FillPath(b, path);
                    }
                }
            if (muted) using (var b = new SolidBrush(Color.FromArgb(70, 74, 90))) g.FillEllipse(b, mic);
            else using (var b = new LinearGradientBrush(mic, Theme.Accent, Theme.Accent2, 45f)) g.FillEllipse(b, mic);
            float s = mic.Width * 0.46f;
            var ir = new RectangleF(mic.X + (mic.Width - s) / 2, mic.Y + (mic.Height - s) / 2, s, s);
            Icons.Draw(g, Ico.Mic, ir, Color.White, Math.Max(2.5f, mic.Width / 18f));
            if (muted) using (var p = new Pen(Color.FromArgb(255, 110, 110), Math.Max(2.5f, mic.Width / 18f))) g.DrawLine(p, ir.Left, ir.Bottom, ir.Right, ir.Top);
        }

        void Small(Graphics g, RectangleF r, Ico ico, bool on, bool hover)
        {
            Color fill = on ? Color.FromArgb(70, 60, 140) : hover ? Color.FromArgb(55, 58, 72) : Color.FromArgb(44, 46, 58);
            using (var b = new SolidBrush(fill)) g.FillEllipse(b, r);
            if (on) using (var p = new Pen(Theme.Accent, 2f)) g.DrawEllipse(p, r);
            float s = r.Width * 0.5f;
            Icons.Draw(g, ico, new RectangleF(r.X + (r.Width - s) / 2, r.Y + (r.Height - s) / 2, s, s), on ? Color.White : Theme.Mute, Math.Max(1.8f, r.Width / 18f));
        }

        protected override void Dispose(bool disposing) { if (disposing) tip.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Тонкий індикатор рівня звуку.</summary>
    class Meter : DarkControl
    {
        public Func<float> Level = () => 0;
        public string Label = "";
        float shown;
        public Meter() { Cursor = Cursors.Default; }
        public void Tick() { float v = Level(); shown = Math.Max(v, shown * 0.85f); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            TextRenderer.DrawText(g, Label, Font, new Point(0, 0), Theme.Mute);
            float y = Font.Height + 4, h = Math.Max(4, Height - y - 2);
            var r = new RectangleF(0, y, Width - 1, h);
            using (var p = Theme.Round(r, h / 2)) using (var b = new SolidBrush(Theme.Line)) g.FillPath(b, p);
            float db = shown > 1e-5f ? (float)(20 * Math.Log10(shown)) : -60;
            float u = Math.Max(0, Math.Min(1, (db + 60) / 60));
            if (u > 0.01f)
            {
                var fr = new RectangleF(0, y, (Width - 1) * u, h);
                using (var p = Theme.Round(fr, h / 2))
                using (var b = new LinearGradientBrush(new RectangleF(0, y, Width, h), Color.FromArgb(94, 234, 212), u > 0.9f ? Color.FromArgb(255, 90, 90) : Theme.Accent2, 0f))
                    g.FillPath(b, p);
            }
        }
    }
}

namespace Tembr
{
    /// <summary>
    /// Мінімалістичний повзунок-смужка: назва всередині, значення праворуч у квадратику.
    /// Тягніть мишкою вліво-вправо, крутіть коліщатко, подвійний клік повертає початкове значення.
    /// </summary>
    class SliderBar : DarkControl
    {
        public string Label = "";
        public Ico? Icon;
        public float Min, Max = 100, Step = 1, Default;
        public Func<float, string> Format = v => ((int)Math.Round(v)).ToString();
        public event EventHandler ValueChanged;
        float val;
        bool drag, hover;
        int downX;
        float downVal;

        public float Value
        {
            get { return val; }
            set
            {
                float v = Math.Max(Min, Math.Min(Max, (float)(Math.Round(value / Step) * Step)));
                if (Math.Abs(v - val) < 1e-6f) return;
                val = v;
                Invalidate();
                var h = ValueChanged; if (h != null) h(this, EventArgs.Empty);
            }
        }

        public SliderBar() { BackColor = Theme.Side; Cursor = Cursors.SizeWE; }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks >= 2) { Value = Default; return; }
            drag = true; downX = e.X; downVal = val; Capture = true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!drag) return;
            float w = Math.Max(1, Width - Height * 1.3f);
            Value = downVal + (e.X - downX) / w * (Max - Min);
        }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; Capture = false; }
        protected override void OnMouseWheel(MouseEventArgs e) { Value += Math.Sign(e.Delta) * Step; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float vw = Height * 1.3f;                              // квадратик зі значенням
            var bar = new RectangleF(0.5f, 0.5f, Width - vw - 4, Height - 1);
            var box = new RectangleF(Width - vw, 0.5f, vw - 0.5f, Height - 1);
            using (var p = Theme.Round(bar, 6)) using (var b = new SolidBrush(Color.FromArgb(26, 28, 38))) g.FillPath(b, p);
            float u = (val - Min) / Math.Max(1e-6f, Max - Min);
            if (u > 0.002f)
            {
                var fr = new RectangleF(bar.X, bar.Y, bar.Width * u, bar.Height);
                using (var p = Theme.Round(fr, 6))
                using (var b = new LinearGradientBrush(new RectangleF(bar.X, bar.Y, bar.Width, bar.Height),
                           Color.FromArgb(hover || drag ? 70 : 52, 139, 92, 246), Color.FromArgb(hover || drag ? 90 : 66, 236, 72, 153), 0f))
                    g.FillPath(b, p);
                // тонка смужка-позначка на межі заповнення
                using (var pen = new Pen(Color.FromArgb(200, 255, 255, 255), 2f)) g.DrawLine(pen, fr.Right - 1, fr.Top + 6, fr.Right - 1, fr.Bottom - 6);
            }
            using (var p = new Pen(hover || drag ? Theme.Line : Color.FromArgb(36, 39, 52))) using (var path = Theme.Round(bar, 6)) g.DrawPath(p, path);
            float tx = 12;
            if (Icon.HasValue)
            {
                float s = Height * 0.46f;
                Icons.Draw(g, Icon.Value, new RectangleF(10, (Height - s) / 2, s, s), Theme.Ink, 1.6f);
                tx = 14 + s;
            }
            TextRenderer.DrawText(g, Label, Font, new Rectangle((int)tx, 0, (int)(bar.Width - tx - 6), Height), Theme.Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            using (var p = Theme.Round(box, 6)) using (var b = new SolidBrush(Color.FromArgb(20, 21, 29))) g.FillPath(b, p);
            using (var p = new Pen(Color.FromArgb(36, 39, 52))) using (var path = Theme.Round(box, 6)) g.DrawPath(p, path);
            TextRenderer.DrawText(g, Format(val), Font, Rectangle.Round(box), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>
    /// Шапка правої панелі: банер у кольорах голосу, велика аватарка з кнопкою «скинути»,
    /// назва й підпис, а справа вгорі — перемикачі «Налаштування голосу» і «Запис».
    /// </summary>
    class VoiceCard : DarkControl
    {
        public Func<Voice> V = () => null;
        public Func<string> Title = () => "", Sub = () => "";
        public Func<bool> Glow = () => true, Recording = () => false;
        public Action ResetClick, RecordClick;
        RectangleF reset, rec, sliders;
        int hot = -1;
        float t, pop = 1;
        readonly Timer anim = new Timer { Interval = 50 };

        /// <summary>Аватарка «вистрибує», коли обрано інший голос.</summary>
        public void Pop()
        {
            Anim.Run(320, k => { pop = 0.8f + 0.2f * k; Invalidate(); }, null, true);
        }
        readonly ToolTip tip = new ToolTip();

        public VoiceCard()
        {
            BackColor = Theme.Side;
            Cursor = Cursors.Default;
            anim.Tick += (o, e) => { t += 0.05f; if (Recording()) Invalidate(); };
            anim.Start();
        }

        int Hit(Point p)
        {
            if (reset.Contains(p)) return 0;
            if (rec.Contains(p)) return 1;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = Hit(e.Location);
            if (h != hot)
            {
                hot = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                tip.SetToolTip(this, h == 0 ? "Скинути зміни голосу" : h == 1 ? (Recording() ? "Зупинити запис" : "Записати свій голос") : "");
                Invalidate();
            }
        }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            int h = Hit(e.Location);
            if (h == 0) ResetClick?.Invoke();
            else if (h == 1) RecordClick?.Invoke();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var v = V();
            if (v == null) return;
            float W = Width, bannerH = Height * 0.52f;
            var banner = new RectangleF(0, 0, W, bannerH);
            // банер: розмиті кольорові хвилі в барвах голосу
            using (var clip = Theme.Round(new RectangleF(0, 0, W, bannerH + 20), 14))
            {
                g.SetClip(clip);
                g.SetClip(banner, CombineMode.Intersect);
                using (var b = new LinearGradientBrush(banner, Color.FromArgb(32, 22, 70), Color.FromArgb(14, 15, 22), 90f)) g.FillRectangle(b, banner);
                for (int i = 0; i < 4; i++)
                {
                    float cx = W * (0.25f + i * 0.22f), cy = bannerH * (0.35f + 0.25f * (i % 2)), r = bannerH * (0.65f + 0.15f * i);
                    using (var path = new GraphicsPath())
                    {
                        path.AddEllipse(cx - r, cy - r, r * 2, r * 2);
                        Color c = i % 2 == 0 ? Theme.Accent : Theme.Accent2;
                        using (var pb = new PathGradientBrush(path))
                        {
                            pb.CenterColor = Color.FromArgb(90, c);
                            pb.SurroundColors = new[] { Color.FromArgb(0, c) };
                            g.FillPath(pb, path);
                        }
                    }
                }
                using (var pen = new Pen(Color.FromArgb(40, 255, 255, 255), 1.4f))
                    for (int k = 0; k < 5; k++)
                    {
                        var pts = new PointF[24];
                        for (int i = 0; i < pts.Length; i++)
                        {
                            float x = W * i / (pts.Length - 1);
                            pts[i] = new PointF(x, bannerH * 0.55f + (float)Math.Sin(i * 0.55 + k * 0.9) * bannerH * (0.1f + k * 0.04f));
                        }
                        g.DrawCurve(pen, pts);
                    }
                g.ResetClip();
            }
            // перемикачі справа вгорі: налаштування (активне) і запис
            float bs = Height * 0.16f, by = 12;
            rec = new RectangleF(W - bs - 12, by, bs, bs);
            sliders = new RectangleF(rec.Left - bs - 6, by, bs, bs);
            using (var p = Theme.Round(sliders, 8)) using (var b = new SolidBrush(Color.FromArgb(70, 72, 90))) g.FillPath(b, p);
            Icons.Draw(g, Ico.Sliders, RectangleF.Inflate(sliders, -bs * 0.24f, -bs * 0.24f), Color.White, 1.8f);
            bool recOn = Recording();
            using (var p = Theme.Round(rec, 8))
            using (var b = new SolidBrush(recOn ? Color.FromArgb(200, 40, 50) : hot == 1 ? Color.FromArgb(70, 72, 90) : Color.FromArgb(40, 42, 56)))
                g.FillPath(b, p);
            float rr = bs * (recOn ? 0.22f + 0.04f * (float)Math.Sin(t * 6) : 0.26f);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, rec.X + bs / 2 - rr, rec.Y + bs / 2 - rr, rr * 2, rr * 2);
            if (!recOn) using (var pen = new Pen(Color.White, 1.8f)) g.DrawEllipse(pen, rec.X + bs * 0.2f, rec.Y + bs * 0.2f, bs * 0.6f, bs * 0.6f);

            // аватарка, що заходить на банер
            float d = Height * 0.42f;
            var av = new RectangleF(16, bannerH - d * 0.55f, d, d);
            if (Math.Abs(pop - 1) > 0.001f) { float dd = d * (pop - 1) / 2; av.Inflate(dd, dd); }
            using (var b = new SolidBrush(BackColor)) g.FillEllipse(b, RectangleF.Inflate(av, 5, 5));
            Avatars.Draw(g, v, av, Glow());
            // кнопка «скинути» на аватарці
            float rs = d * 0.3f;
            reset = new RectangleF(av.Right - rs * 0.85f, av.Bottom - rs * 0.85f, rs, rs);
            using (var p = Theme.Round(reset, 6)) using (var b = new SolidBrush(hot == 0 ? Theme.Accent : Color.FromArgb(46, 48, 62))) g.FillPath(b, p);
            Icons.Draw(g, Ico.Update, RectangleF.Inflate(reset, -rs * 0.2f, -rs * 0.2f), Color.White, 1.6f);

            // назва й підпис
            using (var f = new Font("Segoe UI Semibold", Math.Max(9f, Height * 0.07f), GraphicsUnit.Pixel))
            {
                var tr = new Rectangle(16, (int)(av.Bottom + 8), (int)W - 32, (int)(f.Height * 1.3f));
                TextRenderer.DrawText(g, Title(), f, tr, Color.White, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                using (var fs = new Font("Segoe UI", Math.Max(8f, Height * 0.05f), FontStyle.Italic, GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g, Sub(), fs, new Point(16, tr.Bottom), Theme.Mute);
            }
        }

        protected override void Dispose(bool disposing) { if (disposing) { anim.Dispose(); tip.Dispose(); } base.Dispose(disposing); }
    }
}

namespace Tembr
{
    /// <summary>Рекламна смужка RNP над голосами: логотип ‹RNP›, підпис і дві кнопки.</summary>
    class PromoBanner : DarkControl
    {
        public string SiteUrl = "", TelegramUrl = "";
        public Action<string> Open;
        public Action Closed;
        RectangleF bTg, bSite, bX;
        int hot = -1;     // 0 — Telegram, 1 — сайт, 2 — закрити

        static readonly Color G1 = Color.FromArgb(110, 231, 183), G2 = Color.FromArgb(56, 189, 248);

        public PromoBanner() { BackColor = Theme.Bg; Cursor = Cursors.Default; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = bTg.Contains(e.Location) ? 0 : bSite.Contains(e.Location) ? 1 : bX.Contains(e.Location) ? 2 : -1;
            if (h != hot) { hot = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (hot == 0) Open?.Invoke(TelegramUrl);
                else if (hot == 1) Open?.Invoke(SiteUrl);
                else if (hot == 2) Closed?.Invoke();
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            float W = Width, H = Height, s = H / 120f;
            var box = new RectangleF(0.5f, 0.5f, W - 1, H - 1);
            using (var path = Theme.Round(box, 14 * s))
            {
                using (var b = new SolidBrush(Color.FromArgb(4, 5, 8))) g.FillPath(b, path);
                // ледь помітна сітка, як на сайті
                var old = g.Clip; g.SetClip(path);
                using (var p = new Pen(Color.FromArgb(16, 255, 255, 255), 1))
                {
                    float step = 34 * s;
                    for (float x = step / 2; x < W; x += step) g.DrawLine(p, x, 0, x, H);
                    for (float y = step / 2; y < H; y += step) g.DrawLine(p, 0, y, W, y);
                }
                // м'яке світіння за логотипом
                using (var gp = new GraphicsPath())
                {
                    gp.AddEllipse(-40 * s, -50 * s, 300 * s, 220 * s);
                    using (var pb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(38, G2), SurroundColors = new[] { Color.FromArgb(0, G2) } })
                        g.FillPath(pb, gp);
                }
                g.Clip = old;
                using (var p = new Pen(Color.FromArgb(34, 255, 255, 255), 1)) g.DrawPath(p, path);
            }

            // ‹RNP›
            float cy = H / 2, lx = 26 * s, ch = 26 * s, cw = 16 * s;
            using (var f = new Font("Segoe UI Black", 34 * s, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                var tsz = g.MeasureString("RNP", f, PointF.Empty, StringFormat.GenericTypographic);
                float tx = lx + cw + 12 * s;
                using (var pen = new Pen(new LinearGradientBrush(new PointF(lx, cy - ch), new PointF(lx + cw, cy + ch), G1, G2), 6.5f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    g.DrawLines(pen, new[] { new PointF(lx + cw, cy - ch), new PointF(lx, cy), new PointF(lx + cw, cy + ch) });
                    float rx = tx + tsz.Width + 12 * s;
                    g.DrawLines(pen, new[] { new PointF(rx, cy - ch), new PointF(rx + cw, cy), new PointF(rx, cy + ch) });
                    lx = rx + cw;     // кінець логотипа
                }
                using (var b = new SolidBrush(Color.FromArgb(244, 244, 245)))
                    g.DrawString("RNP", f, b, tx, cy - tsz.Height / 2, StringFormat.GenericTypographic);
            }

            // кнопки праворуч
            using (var bf = new Font("Segoe UI Semibold", 12.5f * s, GraphicsUnit.Pixel))
            {
                float bh = 36 * s, gap = 10 * s, right = W - 44 * s;
                float wSite = TextRenderer.MeasureText("Сайт RNP", bf).Width + 30 * s;
                float wTg = TextRenderer.MeasureText("Telegram-канал", bf).Width + 46 * s;
                bSite = new RectangleF(right - wSite, cy - bh / 2, wSite, bh);
                bTg = new RectangleF(bSite.Left - gap - wTg, cy - bh / 2, wTg, bh);

                using (var p = Theme.Round(bTg, bh / 2))
                using (var b = new SolidBrush(hot == 0 ? Color.White : Color.FromArgb(240, 240, 242))) g.FillPath(b, p);
                // значок паперового літачка
                float px = bTg.Left + 16 * s, py = cy;
                using (var b = new SolidBrush(Color.FromArgb(10, 10, 12)))
                    g.FillPolygon(b, new[] { new PointF(px, py - 1 * s), new PointF(px + 13 * s, py - 6 * s), new PointF(px + 10 * s, py + 6 * s), new PointF(px + 6 * s, py + 2 * s) });
                TextRenderer.DrawText(g, "Telegram-канал", bf, Rectangle.Round(new RectangleF(bTg.Left + 24 * s, bTg.Top, bTg.Width - 26 * s, bTg.Height)), Color.FromArgb(10, 10, 12),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

                using (var p = Theme.Round(bSite, bh / 2))
                {
                    if (hot == 1) using (var b = new SolidBrush(Color.FromArgb(24, 255, 255, 255))) g.FillPath(b, p);
                    using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255), 1)) g.DrawPath(pen, p);
                }
                TextRenderer.DrawText(g, "Сайт RNP", bf, Rectangle.Round(bSite), Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

                // текст посередині, якщо є місце
                float mx = lx + 28 * s, mw = bTg.Left - 20 * s - mx;
                if (mw > 160 * s)
                {
                    using (var tf = new Font("Segoe UI Semibold", 15 * s, GraphicsUnit.Pixel))
                    using (var sf = new Font("Segoe UI", 12 * s, GraphicsUnit.Pixel))
                    {
                        bool two = mw > 260 * s;
                        float th = tf.Height + (two ? sf.Height + 2 * s : 0), ty = cy - th / 2;
                        TextRenderer.DrawText(g, "Розробник некомерційних проєктів", tf, Rectangle.Round(new RectangleF(mx, ty, mw, tf.Height + 2)), Color.White,
                            TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                        if (two)
                            TextRenderer.DrawText(g, "Корисні проєкти без реклами й продажу — просто речі, які мають існувати", sf,
                                Rectangle.Round(new RectangleF(mx, ty + tf.Height + 2 * s, mw, sf.Height + 2)), Color.FromArgb(150, 155, 170),
                                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                        // градієнтна риска під заголовком, як на сайті
                        using (var lb = new LinearGradientBrush(new PointF(mx, 0), new PointF(mx + 60 * s, 0), G1, G2))
                        using (var lp = new Pen(lb, 3 * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            g.DrawLine(lp, mx + 1, ty - 7 * s, mx + 60 * s, ty - 7 * s);
                    }
                }

                // × у куті
                bX = new RectangleF(W - 30 * s, 8 * s, 22 * s, 22 * s);
                using (var pen = new Pen(hot == 2 ? Color.White : Color.FromArgb(110, 115, 130), 1.6f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float c = 5 * s, x0 = bX.Left + bX.Width / 2, y0 = bX.Top + bX.Height / 2;
                    g.DrawLine(pen, x0 - c, y0 - c, x0 + c, y0 + c);
                    g.DrawLine(pen, x0 + c, y0 - c, x0 - c, y0 + c);
                }
            }
        }
    }

    /// <summary>Коротке повідомлення внизу, яке саме зникає.</summary>
    class Toast : DarkControl
    {
        readonly Timer hide = new Timer { Interval = 3200 };
        public Toast()
        {
            BackColor = Theme.Bg; Visible = false;
            hide.Tick += (o, e) => { hide.Stop(); Visible = false; };
        }

        public void Show(string text)
        {
            Text = text;
            Visible = true;
            BringToFront();
            Invalidate();
            hide.Stop(); hide.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var p = Theme.Round(r, Height / 2f))
            {
                using (var b = new SolidBrush(Color.FromArgb(34, 36, 48))) g.FillPath(b, p);
                using (var pen = new Pen(Theme.Accent, 1.5f)) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        protected override void Dispose(bool disposing) { if (disposing) hide.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Сітка голосів із плавним гортанням коліщатком миші.</summary>
    class SmoothFlow : FlowLayoutPanel
    {
        readonly Timer t = new Timer { Interval = 15 };
        float pos, target;
        public int Step = 100;

        public SmoothFlow()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            t.Tick += (o, e) =>
            {
                int max = Math.Max(0, DisplayRectangle.Height - ClientSize.Height);
                target = Math.Max(0, Math.Min(max, target));
                pos += (target - pos) * 0.3f;
                if (Math.Abs(target - pos) < 0.6f) { pos = target; t.Stop(); }
                AutoScrollPosition = new Point(0, (int)Math.Round(pos));
            };
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_MOUSEWHEEL = 0x020A;
            if (m.Msg == WM_MOUSEWHEEL && VerticalScroll.Visible)
            {
                int delta = (short)(((long)m.WParam >> 16) & 0xFFFF);
                if (!t.Enabled) pos = target = -AutoScrollPosition.Y;
                target -= delta / 120f * Step;
                t.Start();
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            if (!t.Enabled) pos = target = -AutoScrollPosition.Y;
            base.OnScroll(se);
        }

        protected override void Dispose(bool disposing) { if (disposing) t.Dispose(); base.Dispose(disposing); }
    }
}
