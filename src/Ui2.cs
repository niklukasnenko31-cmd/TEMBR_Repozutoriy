using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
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
        };

        public static void Draw(Graphics g, Voice v, RectangleF r, bool glow)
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
            if (glow) using (var p = new Pen(Color.White, Math.Max(2f, r.Width / 34f))) g.DrawEllipse(p, r);
            var a = RectangleF.Inflate(r, -r.Width * 0.22f, -r.Height * 0.22f);
            Glyph(g, v, a);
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
        public bool Selected, Favorite;
        public string Badge = "";
        bool hover;
        public AvatarTile() { BackColor = Theme.Bg; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float d = Width * 0.7f;
            var r = new RectangleF((Width - d) / 2, Width * 0.1f, d, d);
            if (hover && !Selected) r.Inflate(2, 2);
            Avatars.Draw(g, V, r, Selected);
            if (Favorite)
                using (var b = new SolidBrush(Theme.Accent2))
                {
                    float sz = Width * 0.17f;
                    g.FillEllipse(b, r.Right - sz * 0.8f, r.Top, sz, sz);
                    using (var f = new Font("Segoe UI Symbol", sz * 0.5f, GraphicsUnit.Pixel))
                        TextRenderer.DrawText(g, "♥", f, Rectangle.Round(new RectangleF(r.Right - sz * 0.8f, r.Top, sz, sz)), Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            var tr = new Rectangle(0, (int)(r.Bottom + Width * 0.06f), Width, (int)(Font.Height * 1.3f));
            TextRenderer.DrawText(g, V.Name, Font, tr, Selected ? Color.White : hover ? Theme.Ink : Color.FromArgb(200, 205, 220),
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
        int hot = -1;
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

            Small(g, fx, Ico.Power, FxOn(), hot == 0);
            Small(g, hear, Ico.Headphones, Hearing(), hot == 2);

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
