using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PipetWarna
{
    // Dasar semua kontrol gambar-sendiri. Semua koordinat di dalam Draw adalah piksel "logis" (96 DPI).
    abstract class UiControl : Control
    {
        protected UiControl()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }

        public virtual float LogicalHeight { get { return 40; } }

        protected float S
        {
            get { float s = DeviceDpi / 96f; return s <= 0 ? 1f : s; }
        }

        protected abstract void Draw(Graphics g, float w, float h);

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float s = S;
            g.ScaleTransform(s, s);
            Draw(g, Width / s, Height / s);
        }

        protected PointF Lp(MouseEventArgs e)
        {
            float s = S;
            return new PointF(e.X / s, e.Y / s);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            HoverLeave();
        }

        protected virtual void HoverLeave()
        {
            Invalidate();
        }

        protected void SetHand(bool hand)
        {
            Cursor = hand ? Cursors.Hand : Cursors.Default;
        }
    }

    class Page : Panel
    {
        public readonly List<UiControl> Items = new List<UiControl>();
        bool busy;

        public Page()
        {
            AutoScroll = true;
            BackColor = Theme.Bg;
            HandleCreated += (s, e) => { if (Theme.Dark) Native.DarkScrollbars(Handle); };
        }

        public void AddItem(UiControl c)
        {
            Items.Add(c);
            Controls.Add(c);
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            Relayout();
        }

        public void Relayout()
        {
            if (busy) return;
            busy = true;
            try
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    float s = DeviceDpi / 96f;
                    int m = (int)Math.Round(16 * s), gap = (int)Math.Round(12 * s);
                    int w = Math.Max(10, ClientSize.Width - 2 * m);
                    int y = m;
                    int off = AutoScrollPosition.Y;
                    foreach (UiControl c in Items)
                    {
                        c.Left = m;
                        c.Width = w;
                        int hh = (int)Math.Ceiling(c.LogicalHeight * s);
                        c.SetBounds(m, y + off, w, hh);
                        y += hh + gap;
                    }
                    AutoScrollMinSize = new Size(0, y);
                    if (ClientSize.Width - 2 * m == w) break;
                }
            }
            finally { busy = false; }
        }
    }

    class TabBar : UiControl
    {
        public readonly string[] Names = { "Kode", "Tone", "Gambar", "Riwayat" };
        int index, badge, hot = -1;
        Color accent = Color.Gray;
        public event Action<int> Changed;

        public override float LogicalHeight { get { return 42; } }
        public int Index { get { return index; } set { index = value; Invalidate(); } }
        public int Badge { get { return badge; } set { badge = value; Invalidate(); } }
        public Color Accent { get { return accent; } set { accent = value; Invalidate(); } }

        protected override void Draw(Graphics g, float w, float h)
        {
            g.Clear(Theme.Panel);
            Gfx.Fill(g, Theme.Line, new RectangleF(0, h - 1, w, 1));
            float tw = w / Names.Length;
            Font f = Fonts.Semi(13);
            for (int i = 0; i < Names.Length; i++)
            {
                bool sel = i == index;
                Color col = sel || hot == i ? Theme.Fg : Theme.Muted;
                float x = i * tw;
                float textW = Gfx.Width(g, Names[i], f);
                bool hasBadge = i == 3 && badge > 0;
                string bt = badge > 99 ? "99+" : badge.ToString();
                float bw = hasBadge ? (bt.Length > 2 ? 28 : 20) : 0;
                float x0 = x + (tw - textW - (hasBadge ? bw + 6 : 0)) / 2f;
                Gfx.Text(g, Names[i], f, col, new RectangleF(x0, 0, textW + 4, h - 2),
                    StringAlignment.Near, StringAlignment.Center, false);
                if (hasBadge)
                {
                    var br = new RectangleF(x0 + textW + 6, h / 2f - 9, bw, 17);
                    Gfx.FillRound(g, sel ? accent : Theme.Panel2, br, 8.5f);
                    Gfx.Text(g, bt, Fonts.Semi(10), sel ? Util.InkOn(accent) : Theme.Muted, br,
                        StringAlignment.Center, StringAlignment.Center, false);
                }
                if (sel)
                    Gfx.FillRound(g, accent, new RectangleF(x + 14, h - 3, tw - 28, 3), 1.5f);
            }
        }

        int HitTab(PointF p)
        {
            int i = (int)(p.X / (Width / S / Names.Length));
            return i < 0 || i >= Names.Length ? -1 : i;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = HitTab(Lp(e));
            if (i != hot) { hot = i; SetHand(true); Invalidate(); }
        }

        protected override void HoverLeave()
        {
            hot = -1;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int i = HitTab(Lp(e));
            if (i >= 0 && Changed != null) Changed(i);
        }
    }

    class HeaderView : UiControl
    {
        Color cur = Color.Gray;
        bool pinned;
        int hot; // 0 none, 1 pin, 2 pill, 3 hex
        public event Action PickClicked, PinClicked, HexClicked;

        public override float LogicalHeight { get { return 176; } }
        public Color Cur { get { return cur; } set { cur = value; Invalidate(); } }
        public bool Pinned { get { return pinned; } set { pinned = value; Invalidate(); } }

        RectangleF PinRect() { return new RectangleF(Width / S - 46, 8, 32, 32); }
        RectangleF PillRect() { return new RectangleF(16, 128, Width / S - 32, 40); }
        RectangleF HexRect() { return new RectangleF(16, 40, Width / S - 32, 58); }

        protected override void Draw(Graphics g, float w, float h)
        {
            Color ink = Util.InkOn(cur);
            Color soft = Color.FromArgb(200, ink);
            g.Clear(cur);
            using (var lg = new LinearGradientBrush(new RectangleF(0, 0, w, h),
                Color.FromArgb(46, 255, 255, 255), Color.FromArgb(56, 0, 0, 0), 90f))
                g.FillRectangle(lg, 0, 0, w, h);
            Icons.Pipette(g, w - 34, 150, 3.4f, Color.FromArgb(26, ink), Color.FromArgb(0, ink), 0.01f);

            Icons.Pipette(g, 20, 32, 0.5f, ink, cur, 1f);
            Gfx.Text(g, "Pipet Warna", Fonts.Semi(13), soft, new RectangleF(34, 12, 160, 22));

            RectangleF pr = PinRect();
            if (hot == 1 || pinned)
                using (var b = new SolidBrush(Color.FromArgb(hot == 1 ? 50 : 32, ink)))
                    g.FillEllipse(b, pr);
            Icons.Pin(g, Util.Inset(pr, 7), ink, pinned);

            Gfx.Text(g, Util.Hex(cur), Fonts.Bold(46), ink, HexRect());
            Gfx.Text(g, "RGB " + cur.R + ", " + cur.G + ", " + cur.B, Fonts.Mono(14), soft,
                new RectangleF(16, 100, w - 32, 20));

            RectangleF pill = PillRect();
            using (var p = Util.Round(pill, 20))
            using (var b = new SolidBrush(Color.FromArgb(hot == 2 ? 255 : 235, ink)))
                g.FillPath(b, p);
            Font f = Fonts.Semi(14);
            float tw = Gfx.Width(g, "Pipet layar", f);
            float sx = pill.X + (pill.Width - (tw + 26)) / 2f;
            Icons.Pipette(g, sx + 1, pill.Y + 29, 0.52f, cur, ink, 0.9f);
            Gfx.Text(g, "Pipet layar", f, cur, new RectangleF(sx + 26, pill.Y, tw + 6, pill.Height),
                StringAlignment.Near, StringAlignment.Center, false);
        }

        int Hit(PointF p)
        {
            if (PinRect().Contains(p)) return 1;
            if (PillRect().Contains(p)) return 2;
            if (HexRect().Contains(p)) return 3;
            return 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = Hit(Lp(e));
            if (h != hot) { hot = h; SetHand(h != 0); Invalidate(); }
        }

        protected override void HoverLeave()
        {
            hot = 0;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            int h = Hit(Lp(e));
            if (h == 1 && PinClicked != null) PinClicked();
            else if (h == 2 && PickClicked != null) PickClicked();
            else if (h == 3 && HexClicked != null) HexClicked();
        }
    }

    class FormatList : UiControl
    {
        const float RowH = 40;
        List<KeyValuePair<string, string>> rows = Util.Formats(Color.Gray);
        Color cur = Color.Gray, accent = Color.Gray;
        int hot = -1, flash = -1;
        readonly Timer timer = new Timer { Interval = 900 };
        public event Action<string, string> Copied;

        public FormatList()
        {
            timer.Tick += (s, e) => { timer.Stop(); flash = -1; Invalidate(); };
        }

        public override float LogicalHeight { get { return rows.Count * RowH; } }
        public Color Accent { get { return accent; } set { accent = value; Invalidate(); } }
        public Color Cur
        {
            get { return cur; }
            set { cur = value; rows = Util.Formats(value); Invalidate(); }
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            Gfx.FillRound(g, Theme.Panel, new RectangleF(0, 0, w, h), 12);
            for (int i = 0; i < rows.Count; i++)
            {
                float y = i * RowH;
                if (hot == i)
                {
                    Gfx.FillRound(g, Theme.Panel2, new RectangleF(4, y + 3, w - 8, RowH - 6), 8);
                    Gfx.FillRound(g, accent, new RectangleF(4, y + 10, 3, RowH - 20), 1.5f);
                }
                if (i > 0)
                    Gfx.Fill(g, Theme.Line, new RectangleF(16, y, w - 32, 1));
                Gfx.Text(g, rows[i].Key, Fonts.Semi(12), Theme.Muted, new RectangleF(16, y, 90, RowH));
                bool fl = flash == i;
                Gfx.Text(g, fl ? "Disalin" : rows[i].Value, Fonts.Mono(13), fl ? accent : Theme.Fg,
                    new RectangleF(108, y, w - 124, RowH));
            }
            Gfx.StrokeRound(g, Theme.Line, new RectangleF(0.5f, 0.5f, w - 1, h - 1), 12);
        }

        int HitRow(PointF p)
        {
            int i = (int)(p.Y / RowH);
            return i < 0 || i >= rows.Count ? -1 : i;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = HitRow(Lp(e));
            if (i != hot) { hot = i; SetHand(i >= 0); Invalidate(); }
        }

        protected override void HoverLeave()
        {
            hot = -1;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int i = HitRow(Lp(e));
            if (i < 0) return;
            flash = i;
            timer.Stop();
            timer.Start();
            Invalidate();
            if (Copied != null) Copied(rows[i].Key, rows[i].Value);
        }
    }

    class ContrastStrip : UiControl
    {
        Color cur = Color.Gray;
        public override float LogicalHeight { get { return 62; } }
        public Color Cur { get { return cur; } set { cur = value; Invalidate(); } }

        protected override void Draw(Graphics g, float w, float h)
        {
            float bw = (w - 8) / 2f;
            DrawBox(g, new RectangleF(0, 0, bw, h), Color.White);
            DrawBox(g, new RectangleF(bw + 8, 0, bw, h), Color.Black);
        }

        void DrawBox(Graphics g, RectangleF r, Color bg)
        {
            Gfx.FillRound(g, bg, r, 12);
            Gfx.StrokeRound(g, Theme.Line, new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), 12);
            Gfx.Text(g, "Aa", Fonts.Bold(24), cur, new RectangleF(r.X + 14, r.Y, 52, r.Height));
            double ratio = Util.Contrast(cur, bg);
            Color ink = Util.InkOn(bg);
            Gfx.Text(g, ratio.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ":1",
                Fonts.Semi(13), ink, new RectangleF(r.X + 68, r.Y + 10, r.Width - 74, 20));
            Gfx.Text(g, Util.Grade(ratio), Fonts.Ui(11), Color.FromArgb(170, ink),
                new RectangleF(r.X + 68, r.Y + 30, r.Width - 74, 18));
        }
    }

    class RampView : UiControl
    {
        readonly string title;
        readonly string subtitle;
        readonly Color target;
        Color cur = Color.Gray;
        int hot = -1;
        public event Action<Color> ColorClicked;

        public RampView(string title, string subtitle, Color target)
        {
            this.title = title;
            this.subtitle = subtitle;
            this.target = target;
        }

        public override float LogicalHeight { get { return 100; } }
        public Color Cur { get { return cur; } set { cur = value; Invalidate(); } }

        Color At(int i) { return Util.Mix(cur, target, (i + 1) / 10.0); }

        RectangleF Cell(int i, float w)
        {
            float gap = 4;
            float cw = (w - gap * 8) / 9f;
            return new RectangleF(i * (cw + gap), 30, cw, 50);
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            Gfx.Text(g, title, Fonts.Semi(13), Theme.Fg, new RectangleF(2, 0, 90, 24));
            Gfx.Text(g, subtitle, Fonts.Ui(12), Theme.Muted, new RectangleF(70, 0, w - 70, 24));
            for (int i = 0; i < 9; i++)
            {
                RectangleF r = Cell(i, w);
                Color c = At(i);
                if (hot == i) r = new RectangleF(r.X - 1, r.Y - 4, r.Width + 2, r.Height + 4);
                Gfx.FillRound(g, c, r, 8);
                Gfx.StrokeRound(g, hot == i ? Theme.Focus : Theme.Line, r, 8, hot == i ? 2f : 1f);
                if (hot == i)
                    Gfx.Text(g, Util.Hex(c), Fonts.Mono(11, true), Theme.Fg,
                        new RectangleF(0, 82, w, 16), StringAlignment.Center, StringAlignment.Center, false);
                else
                    Gfx.Text(g, ((i + 1) * 10).ToString(), Fonts.Ui(10), Theme.Muted,
                        new RectangleF(r.X - 4, 82, r.Width + 8, 16), StringAlignment.Center, StringAlignment.Center, false);
            }
        }

        int HitCell(PointF p)
        {
            float w = Width / S;
            for (int i = 0; i < 9; i++)
                if (Cell(i, w).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = HitCell(Lp(e));
            if (i != hot) { hot = i; SetHand(i >= 0); Invalidate(); }
        }

        protected override void HoverLeave()
        {
            hot = -1;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int i = HitCell(Lp(e));
            if (i >= 0 && ColorClicked != null) ColorClicked(At(i));
        }
    }

    class ImageCanvas : UiControl
    {
        Bitmap img;
        Color hover = Color.Empty;
        public event Action<Color> ColorPicked;
        public event Action OpenRequested;

        public override float LogicalHeight { get { return 320; } }

        public void SetImage(Bitmap b)
        {
            if (img != null) img.Dispose();
            img = b;
            hover = Color.Empty;
            Cursor = img != null ? Cursors.Cross : Cursors.Hand;
            Invalidate();
        }

        public bool HasImage { get { return img != null; } }

        RectangleF Fit(float w, float h)
        {
            if (img == null) return RectangleF.Empty;
            float aw = w - 16, ah = h - 16;
            float sc = Math.Min(aw / img.Width, ah / img.Height);
            float iw = img.Width * sc, ih = img.Height * sc;
            return new RectangleF((w - iw) / 2f, (h - ih) / 2f, iw, ih);
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            Gfx.FillRound(g, Theme.Panel, new RectangleF(0, 0, w, h), 12);
            if (img == null)
            {
                using (var dp = new Pen(Theme.Line, 1.5f))
                {
                    dp.DashStyle = DashStyle.Dash;
                    using (var path = Util.Round(new RectangleF(10, 10, w - 20, h - 20), 10))
                        g.DrawPath(dp, path);
                }
                Icons.Pipette(g, w / 2 - 12, h / 2 - 42, 1.1f, Theme.Panel2, Theme.Muted, 1.5f);
                Gfx.Text(g, "Pilih gambar", Fonts.Semi(16), Theme.Fg,
                    new RectangleF(0, h / 2 - 30, w, 28), StringAlignment.Center, StringAlignment.Center);
                Gfx.Text(g, "atau seret file ke sini, atau tempel dengan Ctrl+V", Fonts.Ui(12), Theme.Muted,
                    new RectangleF(10, h / 2 + 0, w - 20, 22), StringAlignment.Center, StringAlignment.Center);
                Gfx.Text(g, "Lalu klik warna mana pun di gambar", Fonts.Ui(12), Theme.Muted,
                    new RectangleF(10, h / 2 + 22, w - 20, 22), StringAlignment.Center, StringAlignment.Center);
            }
            else
            {
                RectangleF r = Fit(w, h);
                InterpolationMode old = g.InterpolationMode;
                PixelOffsetMode po = g.PixelOffsetMode;
                bool up = r.Width > img.Width;
                g.InterpolationMode = up ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = up ? PixelOffsetMode.Half : PixelOffsetMode.HighQuality;
                g.DrawImage(img, r);
                g.InterpolationMode = old;
                g.PixelOffsetMode = po;
                if (!hover.IsEmpty)
                {
                    var chip = new RectangleF(14, h - 40, 124, 28);
                    Gfx.FillRound(g, Color.FromArgb(235, Theme.Panel), chip, 8);
                    Gfx.StrokeRound(g, Theme.Line, chip, 8);
                    Gfx.FillRound(g, hover, new RectangleF(chip.X + 6, chip.Y + 6, 16, 16), 4);
                    Gfx.Text(g, Util.Hex(hover), Fonts.Mono(12), Theme.Fg,
                        new RectangleF(chip.X + 28, chip.Y, 92, chip.Height));
                }
            }
            Gfx.StrokeRound(g, Theme.Line, new RectangleF(0.5f, 0.5f, w - 1, h - 1), 12);
        }

        bool PixelAt(PointF p, out Color c)
        {
            c = Color.Empty;
            if (img == null) return false;
            RectangleF r = Fit(Width / S, Height / S);
            if (!r.Contains(p)) return false;
            int x = (int)((p.X - r.X) / r.Width * img.Width);
            int y = (int)((p.Y - r.Y) / r.Height * img.Height);
            x = Math.Max(0, Math.Min(img.Width - 1, x));
            y = Math.Max(0, Math.Min(img.Height - 1, y));
            Color px = img.GetPixel(x, y);
            c = Color.FromArgb(255, px.R, px.G, px.B);
            return true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (img == null) return;
            Color c;
            hover = PixelAt(Lp(e), out c) ? c : Color.Empty;
            Invalidate();
        }

        protected override void HoverLeave()
        {
            hover = Color.Empty;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            if (img == null)
            {
                if (OpenRequested != null) OpenRequested();
                return;
            }
            Color c;
            if (PixelAt(Lp(e), out c) && ColorPicked != null) ColorPicked(c);
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
        }
    }

    class SwatchGrid : UiControl
    {
        const float CellH = 66, Gap = 8;
        List<string> items = new List<string>();
        string currentHex = "";
        int hot = -1;
        bool hotDel;
        public event Action<Color> Selected;
        public event Action<string> Deleted;

        public List<string> Items
        {
            get { return items; }
            set { items = value; Invalidate(); }
        }

        public string CurrentHex { get { return currentHex; } set { currentHex = value; Invalidate(); } }

        public override float LogicalHeight
        {
            get
            {
                if (items.Count == 0) return 120;
                int rows = (items.Count + 3) / 4;
                return rows * (CellH + Gap) - Gap;
            }
        }

        RectangleF Cell(int i, float w)
        {
            float cw = (w - Gap * 3) / 4f;
            int row = i / 4, col = i % 4;
            return new RectangleF(col * (cw + Gap), row * (CellH + Gap), cw, CellH);
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            if (items.Count == 0)
            {
                Gfx.FillRound(g, Theme.Panel, new RectangleF(0, 0, w, h), 12);
                Gfx.Text(g, "Belum ada warna", Fonts.Semi(14), Theme.Fg,
                    new RectangleF(0, h / 2 - 22, w, 24), StringAlignment.Center, StringAlignment.Center);
                Gfx.Text(g, "Warna yang kamu ambil tersimpan di sini", Fonts.Ui(12), Theme.Muted,
                    new RectangleF(0, h / 2 + 2, w, 22), StringAlignment.Center, StringAlignment.Center);
                Gfx.StrokeRound(g, Theme.Line, new RectangleF(0.5f, 0.5f, w - 1, h - 1), 12);
                return;
            }
            for (int i = 0; i < items.Count; i++)
            {
                Color c;
                if (!Util.TryParseHex(items[i], out c)) continue;
                RectangleF r = Cell(i, w);
                Gfx.FillRound(g, c, r, 10);
                bool isCur = string.Equals(items[i], currentHex, StringComparison.OrdinalIgnoreCase);
                Gfx.StrokeRound(g, isCur ? Theme.Focus : Theme.Line, r, 10, isCur ? 2.5f : 1f);
                Color ink = Util.InkOn(c);
                Gfx.Text(g, items[i], Fonts.Mono(10), ink,
                    new RectangleF(r.X + 8, r.Bottom - 22, r.Width - 12, 18));
                if (hot == i)
                {
                    var d = DelRect(r);
                    using (var b = new SolidBrush(Color.FromArgb(hotDel ? 90 : 50, ink)))
                        g.FillEllipse(b, d);
                    Gfx.Text(g, "×", Fonts.Semi(14), ink, d, StringAlignment.Center, StringAlignment.Center, false);
                }
            }
        }

        static RectangleF DelRect(RectangleF r)
        {
            return new RectangleF(r.Right - 24, r.Y + 5, 19, 19);
        }

        int HitCell(PointF p)
        {
            float w = Width / S;
            for (int i = 0; i < items.Count; i++)
                if (Cell(i, w).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF p = Lp(e);
            int i = HitCell(p);
            bool del = i >= 0 && DelRect(Cell(i, Width / S)).Contains(p);
            if (i != hot || del != hotDel) { hot = i; hotDel = del; SetHand(i >= 0); Invalidate(); }
        }

        protected override void HoverLeave()
        {
            hot = -1;
            hotDel = false;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            PointF p = Lp(e);
            int i = HitCell(p);
            if (i < 0) return;
            if (DelRect(Cell(i, Width / S)).Contains(p))
            {
                if (Deleted != null) Deleted(items[i]);
                return;
            }
            Color c;
            if (Util.TryParseHex(items[i], out c) && Selected != null) Selected(c);
        }
    }

    class HexBox : UiControl
    {
        static Color Field { get { return Theme.Dark ? Color.FromArgb(10, 11, 12) : Theme.Panel2; } }
        readonly TextBox tb = new TextBox();
        Color accent = Color.Gray;
        bool suppress;
        public event Action<Color> Submitted;

        public HexBox()
        {
            tb.BorderStyle = BorderStyle.None;
            tb.BackColor = Field;
            tb.ForeColor = Theme.Fg;
            tb.MaxLength = 7;
            tb.CharacterCasing = CharacterCasing.Upper;
            tb.Enter += (s, e) => Invalidate();
            tb.Leave += (s, e) => Invalidate();
            tb.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    Color c;
                    if (Util.TryParseHex(tb.Text, out c) && Submitted != null) Submitted(c);
                }
            };
            Controls.Add(tb);
        }

        public override float LogicalHeight { get { return 46; } }
        public bool HasFocus { get { return tb.Focused; } }
        public Color Accent { get { return accent; } set { accent = value; Invalidate(); } }

        public void SetColor(Color c)
        {
            if (suppress) return;
            tb.Text = Util.Hex(c).Substring(1);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            float s = S;
            tb.Font = Fonts.Mono(15 * s);
            int x = (int)(34 * s);
            tb.SetBounds(x, Math.Max(0, (Height - tb.Height) / 2), Math.Max(10, Width - x - (int)(14 * s)), tb.Height);
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            Gfx.FillRound(g, Field, new RectangleF(0, 0, w, h), 12);
            Gfx.StrokeRound(g, tb.Focused ? accent : Theme.Line,
                new RectangleF(0.5f, 0.5f, w - 1, h - 1), 12, tb.Focused ? 2f : 1f);
            Gfx.Text(g, "#", Fonts.Mono(15, true), Theme.Muted, new RectangleF(14, 0, 20, h));
        }
    }

    class Toast : UiControl
    {
        string text = "";
        readonly Timer timer = new Timer { Interval = 1600 };

        public Toast()
        {
            Visible = false;
            timer.Tick += (s, e) => { timer.Stop(); Visible = false; };
        }

        public void ShowText(string t, Control host)
        {
            text = t;
            float sc = S;
            float tw;
            using (Graphics g = CreateGraphics())
                tw = Gfx.Width(g, t, Fonts.Semi(13));
            int w = (int)Math.Ceiling((tw + 36) * sc);
            int h = (int)Math.Ceiling(34 * sc);
            Size = new Size(w, h);
            Location = new Point((host.ClientSize.Width - w) / 2, host.ClientSize.Height - h - (int)(22 * sc));
            if (Region != null) Region.Dispose();
            using (var p = Util.Round(new RectangleF(0, 0, w, h), h / 2f))
                Region = new Region(p);
            Visible = true;
            BringToFront();
            Invalidate();
            timer.Stop();
            timer.Start();
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            Gfx.FillRound(g, Theme.Fg, new RectangleF(0, 0, w, h), h / 2);
            Gfx.Text(g, text, Fonts.Semi(13), Theme.Bg, new RectangleF(0, 0, w, h),
                StringAlignment.Center, StringAlignment.Center, false);
        }
    }

    class FooterView : UiControl
    {
        public override float LogicalHeight { get { return 28; } }

        protected override void Draw(Graphics g, float w, float h)
        {
            g.Clear(Theme.Panel);
            Gfx.Fill(g, Theme.Line, new RectangleF(0, 0, w, 1));
            Gfx.Text(g, "Created by Egi Yudistia Amanda", Fonts.Ui(11), Theme.Muted,
                new RectangleF(0, 1, w, h - 1), StringAlignment.Center, StringAlignment.Center, false);
        }
    }
}
