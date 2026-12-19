using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PipetWarna
{
    // Dasar semua kontrol gambar-sendiri. Semua koordinat di dalam Draw adalah piksel "logis" (96 DPI).
    class Ripple { public PointF C; public long T0; }

    abstract class UiControl : Control
    {
        readonly List<Ripple> ripples = new List<Ripple>();
        readonly Timer anim = new Timer { Interval = 15 };
        protected readonly Stopwatch clk = Stopwatch.StartNew();

        protected UiControl()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            anim.Tick += (s, e) =>
            {
                long now = clk.ElapsedMilliseconds;
                ripples.RemoveAll(r => now - r.T0 > 600);
                bool more = ripples.Count > 0;
                if (Step()) more = true;
                Invalidate();
                if (!more) anim.Stop();
            };
        }

        public virtual float LogicalHeight { get { return 40; } }

        protected float S
        {
            get { float s = DeviceDpi / 96f; return s <= 0 ? 1f : s; }
        }

        // Dipanggil tiap frame animasi; kembalikan true selama masih bergerak.
        protected virtual bool Step() { return false; }

        protected void ClearRipples()
        {
            ripples.Clear();
        }

        protected void Kick()
        {
            if (!anim.Enabled) anim.Start();
        }

        // Hormati pengaturan Windows "Show animations": bila mati, semua gerak langsung ke tujuan.
        protected static bool Motion { get { return SystemInformation.UIEffectsEnabled; } }

        protected static bool Approach(ref float v, float target, float k = 0.2f)
        {
            if (!Motion) { bool ch0 = v != target; v = target; return ch0; }
            float d = target - v;
            if (Math.Abs(d) < 0.01f)
            {
                bool ch = v != target;
                v = target;
                return ch;
            }
            v += d * k;
            return true;
        }

        protected void StartRipple(PointF p)
        {
            if (!Motion) return;
            ripples.Add(new Ripple { C = p, T0 = clk.ElapsedMilliseconds });
            Kick();
        }

        protected void DrawRipples(Graphics g, RectangleF area, float radius, Color col)
        {
            if (ripples.Count == 0) return;
            long now = clk.ElapsedMilliseconds;
            GraphicsState st = g.Save();
            using (var path = Util.Round(area, radius))
                g.SetClip(path, CombineMode.Intersect);
            float maxR = (float)Math.Sqrt(area.Width * area.Width + area.Height * area.Height);
            foreach (Ripple r in ripples)
            {
                float t = Math.Min(1f, (now - r.T0) / 550f);
                float e = 1f - (1f - t) * (1f - t) * (1f - t);
                int a = (int)(80 * (1f - t));
                if (a <= 0) continue;
                float rad = maxR * e;
                using (var b = new SolidBrush(Color.FromArgb(a, col)))
                    g.FillEllipse(b, r.C.X - rad, r.C.Y - rad, rad * 2, rad * 2);
            }
            g.Restore(st);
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
            int fs = FocusStop;
            if (fs >= 0) DrawFocusRing(g, StopRect(fs), StopRadius(fs), FocusColor);
        }

        // ---- navigasi keyboard: tiap kontrol komposit menyediakan "titik fokus" (stop) ----
        int stopIdx;
        bool kbFocus;

        protected bool Keyboard
        {
            set { SetStyle(ControlStyles.Selectable, value); TabStop = value; }
        }

        protected virtual int StopCount { get { return 0; } }
        protected virtual RectangleF StopRect(int i) { return RectangleF.Empty; }
        protected virtual float StopRadius(int i) { return 8f; }
        protected virtual string StopName(int i) { return ""; }
        protected virtual Color FocusColor { get { return Theme.Focus; } }
        protected virtual int StopStart(bool backward) { return backward ? StopCount - 1 : 0; }
        protected virtual bool StopKey(Keys k, int i) { return false; }

        protected virtual int StopStep(Keys k)
        {
            if (k == Keys.Left || k == Keys.Up) return -1;
            if (k == Keys.Right || k == Keys.Down) return 1;
            return 0;
        }

        // indeks titik fokus yang sedang aktif lewat keyboard, atau -1
        protected int FocusStop
        {
            get { return kbFocus && Focused && stopIdx >= 0 && stopIdx < StopCount ? stopIdx : -1; }
        }

        void SetStop(int i)
        {
            int n = StopCount;
            if (n <= 0) return;
            stopIdx = Math.Max(0, Math.Min(n - 1, i));
            try
            {
                AccessibleName = StopName(stopIdx);
                AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
            }
            catch (Exception) { }
            var pg = Parent as Page;
            if (pg != null) pg.EnsureVisible(this, StopRect(stopIdx));
            Kick();
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            if ((MouseButtons & MouseButtons.Left) != 0) { kbFocus = false; return; }
            kbFocus = true;
            SetStop(StopStart((ModifierKeys & Keys.Shift) != 0));
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Kick();
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (StopCount > 0)
            {
                switch (keyData & Keys.KeyCode)
                {
                    case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down:
                    case Keys.Home: case Keys.End:
                        return true;
                }
            }
            return base.IsInputKey(keyData);
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            int n = StopCount;
            if (n > 0 && Focused)
            {
                if (keyData == Keys.Tab && stopIdx < n - 1) { kbFocus = true; SetStop(stopIdx + 1); return true; }
                if (keyData == (Keys.Tab | Keys.Shift) && stopIdx > 0) { kbFocus = true; SetStop(stopIdx - 1); return true; }
            }
            return base.ProcessDialogKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int n = StopCount;
            if (n <= 0 || e.Handled) return;
            kbFocus = true;
            int d = StopStep(e.KeyCode);
            if (d != 0) { SetStop(stopIdx + d); e.Handled = e.SuppressKeyPress = true; return; }
            if (e.KeyCode == Keys.Home) { SetStop(0); e.Handled = e.SuppressKeyPress = true; return; }
            if (e.KeyCode == Keys.End) { SetStop(n - 1); e.Handled = e.SuppressKeyPress = true; return; }
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                ActivateStop(stopIdx);
                e.Handled = e.SuppressKeyPress = true;
                return;
            }
            if (StopKey(e.KeyCode, stopIdx)) e.Handled = e.SuppressKeyPress = true;
        }

        // Enter/Space = klik di tengah titik fokus, jadi jalurnya sama persis dengan klik mouse.
        protected void ActivateStop(int i)
        {
            if (i < 0 || i >= StopCount) return;
            RectangleF r = StopRect(i);
            float s = S;
            var me = new MouseEventArgs(MouseButtons.Left, 1,
                (int)((r.X + r.Width / 2f) * s), (int)((r.Y + r.Height / 2f) * s), 0);
            OnMouseDown(me);
            OnMouseUp(me);
            OnMouseClick(me);
        }

        static void DrawFocusRing(Graphics g, RectangleF r, float rad, Color col)
        {
            r.Inflate(2.5f, 2.5f);
            using (var halo = new Pen(Color.FromArgb(150, Theme.Bg), 4.5f))
            using (var p = Util.Round(r, rad + 2))
                g.DrawPath(halo, p);
            using (var pen = new Pen(col, 2f))
            using (var p = Util.Round(r, rad + 2))
                g.DrawPath(pen, p);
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

        protected override void Dispose(bool disposing)
        {
            if (disposing) anim.Dispose();
            base.Dispose(disposing);
        }
    }

    class Page : Panel
    {
        public readonly List<UiControl> Items = new List<UiControl>();
        public int TopPad = 16;
        bool busy;

        public Page()
        {
            AutoScroll = true;
            BackColor = Theme.Bg;
            HandleCreated += (s, e) => { Native.ScrollbarTheme(Handle, Theme.Dark); };
        }

        public void AddItem(UiControl c)
        {
            Items.Add(c);
            c.TabIndex = Items.Count;
            Controls.Add(c);
        }

        // Gulirkan halaman agar titik fokus keyboard selalu terlihat.
        public void EnsureVisible(Control c, RectangleF r)
        {
            float s = DeviceDpi / 96f;
            int top = c.Top + (int)(r.Y * s) - 10, bottom = c.Top + (int)Math.Ceiling(r.Bottom * s) + 10;
            int curY = -AutoScrollPosition.Y, want = curY;
            if (top < 0) want = curY + top;
            else if (bottom > ClientSize.Height) want = curY + bottom - ClientSize.Height;
            if (want != curY) AutoScrollPosition = new Point(-AutoScrollPosition.X, Math.Max(0, want));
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
                    int m = (int)Math.Round(16 * s), gap = (int)Math.Round(10 * s);
                    int w = Math.Max(10, ClientSize.Width - 2 * m);
                    int y = (int)Math.Round(TopPad * s);
                    int off = AutoScrollPosition.Y;
                    foreach (UiControl c in Items)
                    {
                        c.Left = m;
                        c.Width = w;
                        int hh = (int)Math.Ceiling(c.LogicalHeight * s);
                        c.SetBounds(m, y + off, w, hh);
                        y += hh + gap;
                    }
                    AutoScrollMinSize = new Size(0, y - gap + m);
                    if (ClientSize.Width - 2 * m == w) break;
                }
            }
            finally { busy = false; }
        }
    }

    class TabBar : UiControl
    {
        public readonly string[] Names = { "tab_code", "tab_tone", "tab_history", "tab_about" };
        int index, badge, hot = -1;
        float pos;
        Color accent = Color.Gray, accFrom = Color.Gray, accTo = Color.Gray;
        long accT0 = -100000;
        bool accInit;
        public event Action<int> Changed;

        public TabBar() { Keyboard = true; }

        protected override int StopCount { get { return Names.Length; } }
        protected override int StopStart(bool backward) { return backward ? Names.Length - 1 : index; }
        protected override float StopRadius(int i) { return 10f; }
        protected override string StopName(int i) { return Loc.T(Names[i]); }
        protected override RectangleF StopRect(int i)
        {
            RectangleF tr = Track(Width / S);
            float seg = (tr.Width - 8) / Names.Length;
            return new RectangleF(tr.X + 4 + i * seg, tr.Y + 4, seg, tr.Height - 8);
        }

        public override float LogicalHeight { get { return 58; } }
        public int Index { get { return index; } set { index = value; Kick(); Invalidate(); } }
        public int Badge { get { return badge; } set { badge = value; Invalidate(); } }
        public Color Accent
        {
            get { return accTo; }
            set
            {
                if (!accInit || !Motion) { accent = accFrom = accTo = value; accInit = true; Invalidate(); return; }
                if (value == accTo) return;
                accFrom = accent;
                accTo = value;
                accT0 = clk.ElapsedMilliseconds;
                Kick();
            }
        }

        protected override bool Step()
        {
            bool m = Approach(ref pos, index, 0.22f);
            long dt = clk.ElapsedMilliseconds - accT0;
            if (dt < 520)
            {
                double x = dt / 520.0;
                accent = Util.Mix(accFrom, accTo, 1 - Math.Pow(1 - x, 3));
                m = true;
            }
            else if (accent != accTo) { accent = accTo; m = true; }
            return m;
        }

        RectangleF Track(float w) { return new RectangleF(16, 9, w - 32, 40); }

        protected override void Draw(Graphics g, float w, float h)
        {
            g.Clear(Theme.Bg);
            RectangleF tr = Track(w);
            Gfx.FillRound(g, Theme.Panel, tr, 12);
            Gfx.StrokeRound(g, Theme.Edge, new RectangleF(tr.X + .5f, tr.Y + .5f, tr.Width - 1, tr.Height - 1), 12);
            float seg = (tr.Width - 8) / Names.Length;
            var ind = new RectangleF(tr.X + 4 + pos * seg, tr.Y + 4, seg, tr.Height - 8);
            Color barFill = accent;
            Color barInk = Util.InkOn(barFill);
            using (var path = Util.Round(ind, 10))
            {
                using (var b = new SolidBrush(barFill)) g.FillPath(b, path);
            }
            Font f = Fonts.Semi(13);
            for (int i = 0; i < Names.Length; i++)
            {
                bool sel = i == index;
                Color col = sel ? barInk : (hot == i ? Theme.Fg : Theme.Muted);
                float x = tr.X + 4 + i * seg;
                float textW = Gfx.Width(g, Loc.T(Names[i]), f);
                bool hasBadge = i == 2 && badge > 0;
                string bt = badge > 99 ? "99+" : badge.ToString();
                float bw = hasBadge ? (bt.Length > 2 ? 28 : 20) : 0;
                float x0 = x + (seg - textW - (hasBadge ? bw + 6 : 0)) / 2f;
                Gfx.Text(g, Loc.T(Names[i]), f, col, new RectangleF(x0, tr.Y, textW + 4, tr.Height),
                    StringAlignment.Near, StringAlignment.Center, false);
                if (hasBadge)
                {
                    var br = new RectangleF(x0 + textW + 6, tr.Y + tr.Height / 2f - 8.5f, bw, 17);
                    Gfx.FillRound(g, sel ? Color.FromArgb(60, barInk) : Theme.Panel2, br, 6f);
                    Gfx.Text(g, bt, Fonts.Semi(11), sel ? barInk : Theme.Muted, br,
                        StringAlignment.Center, StringAlignment.Center, false);
                }
            }
        }

        int HitTab(PointF p)
        {
            float w = Width / S;
            RectangleF tr = Track(w);
            if (!tr.Contains(p)) return -1;
            float seg = (tr.Width - 8) / Names.Length;
            int i = (int)((p.X - tr.X - 4) / seg);
            return Math.Max(0, Math.Min(Names.Length - 1, i));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = HitTab(Lp(e));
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
            int i = HitTab(Lp(e));
            if (i >= 0 && Changed != null) Changed(i);
        }
    }

    class HeaderView : UiControl
    {
        const float R = 42f;
        Color cur = Color.Gray, shown = Color.Gray, colFrom = Color.Gray, colTo = Color.Gray;
        long colT0 = -100000;
        float lead = 1f, follow = 1f;
        bool colInit;
        bool pinned, down, inside;
        int hot; // 0 none, 1 pin, 2 tombol bulat, 4 tema
        float prox, pinT, themeT, pressT, tipPin, tipTheme, tipLang, langT, langPos, pinFill;
        int tipHot;
        PointF mp;
        long burstT0 = -100000, themeT0 = -100000, pinT0 = -100000;
        public event Action PickClicked, PinClicked, ThemeClicked, LangClicked;

        // Hentikan semua animasi sementara (dipakai sebelum layar ditangkap agar tidak "beku" di tengah gerak).
        public void ResetAnim()
        {
            burstT0 = themeT0 = pinT0 = -100000;
            down = false;
            inside = false;
            hot = 0;
            tipHot = 0;
            prox = pressT = pinT = themeT = langT = 0f;
            tipPin = tipTheme = tipLang = 0f;
            colFrom = colTo = shown = cur;
            lead = follow = 1f;
            ClearRipples();
        }

        public HeaderView() { Keyboard = true; }

        // titik fokus keyboard: 0 pipet, 1 bahasa, 2 tema, 3 pin
        protected override int StopCount { get { return 4; } }
        protected override Color FocusColor { get { return Util.InkOn(shown); } }
        protected override float StopRadius(int i) { return i == 0 ? 60f : 9f; }
        protected override string StopName(int i)
        {
            if (i == 0) return Loc.T("pick");
            if (i == 1) return Loc.T("tip_lang");
            if (i == 2) return Loc.T(Theme.Dark ? "tip_light" : "tip_dark");
            return Loc.T(pinned ? "tip_unpin" : "tip_pin");
        }
        protected override RectangleF StopRect(int i)
        {
            if (i == 0) { PointF c0 = Center(); return new RectangleF(c0.X - R - 4, c0.Y - R - 4, 2 * R + 8, 2 * R + 8); }
            if (i == 1) return LangRect();
            if (i == 2) return ThemeRect();
            return PinRect();
        }

        public override float LogicalHeight { get { return 156; } }
        public Color Cur
        {
            get { return cur; }
            set
            {
                if (!colInit || !Motion)
                {
                    cur = shown = colFrom = colTo = value;
                    colInit = true;
                    Invalidate();
                    return;
                }
                if (value == cur) return;
                colFrom = shown;
                colTo = value;
                cur = value;
                colT0 = clk.ElapsedMilliseconds;
                Kick();
            }
        }
        public bool Pinned { get { return pinned; } set { pinned = value; Kick(); Invalidate(); } }

        // pusat tombol tema dalam piksel kontrol (untuk animasi lingkaran melebar)
        public Point ThemeCenterPx()
        {
            RectangleF r = ThemeRect();
            return new Point((int)((r.X + r.Width / 2f) * S), (int)((r.Y + r.Height / 2f) * S));
        }

        RectangleF PinRect() { return new RectangleF(Width / S - 40, 10, 28, 28); }
        RectangleF ThemeRect() { return new RectangleF(Width / S - 74, 10, 28, 28); }
        RectangleF LangRect() { return new RectangleF(Width / S - 140, 12, 58, 24); }
        PointF Center() { return new PointF(Width / S / 2f, 80); }

        bool OnCircle(PointF p)
        {
            PointF c = Center();
            float dx = p.X - c.X, dy = p.Y - c.Y;
            return dx * dx + dy * dy <= R * R;
        }

        static bool Contains(RectangleF r, PointF p, float pad)
        {
            return new RectangleF(r.X - pad, r.Y - pad, r.Width + 2 * pad, r.Height + 2 * pad).Contains(p);
        }

        static float Dist(PointF p, RectangleF r)
        {
            float dx = p.X - (r.X + r.Width / 2f), dy = p.Y - (r.Y + r.Height / 2f);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        float Proximity()
        {
            if (!inside) return 0f;
            PointF c = Center();
            float d = (float)Math.Sqrt((mp.X - c.X) * (mp.X - c.X) + (mp.Y - c.Y) * (mp.Y - c.Y));
            float t = Math.Max(0f, Math.Min(1f, 1f - (d - R) / 120f));
            return t * t * (3f - 2f * t);
        }

        protected override bool Step()
        {
            bool m = false;
            long cn = clk.ElapsedMilliseconds - colT0;
            if (cn < 700)
            {
                double x0 = cn / 700.0;
                lead = (float)(1 - Math.Pow(1 - x0, 3));
                double y0 = Math.Max(0.0, (x0 - 0.16) / 0.84);
                follow = (float)(1 - Math.Pow(1 - y0, 3));
                shown = Util.Mix(colFrom, colTo, follow);
                m = true;
            }
            else if (shown != colTo || lead < 1f || follow < 1f) { shown = colTo; lead = follow = 1f; m = true; }
            m |= Approach(ref prox, Proximity(), 0.22f);
            m |= Approach(ref pinT, hot == 1 ? 1f : 0f);
            m |= Approach(ref themeT, hot == 4 ? 1f : 0f);
            m |= Approach(ref pressT, down && hot == 2 ? 1f : 0f, 0.4f);
            m |= Approach(ref pinFill, pinned ? 1f : 0f, 0.2f);
            m |= Approach(ref langPos, Loc.En ? 1f : 0f, 0.3f);
            m |= Approach(ref langT, hot == 5 ? 1f : 0f);
            int fs = FocusStop;
            m |= Approach(ref tipLang, tipHot == 5 || fs == 1 ? 1f : 0f, 0.25f);
            m |= Approach(ref tipPin, tipHot == 1 || fs == 3 ? 1f : 0f, 0.25f);
            m |= Approach(ref tipTheme, tipHot == 4 || fs == 2 ? 1f : 0f, 0.25f);
            long now = clk.ElapsedMilliseconds;
            if (now - burstT0 < 650 || now - themeT0 < 450 || now - pinT0 < 480 || prox > 0.02f) m = true;
            return m;
        }

        void DrawThemeIcon(Graphics g, RectangleF r, Color ink, float angle)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(angle);
            g.ScaleTransform(0.86f, 0.86f);
            using (var br = new SolidBrush(ink))
            using (var pen = new Pen(ink, 1.8f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                if (Theme.Dark)
                {
                    g.FillEllipse(br, -4.2f, -4.2f, 8.4f, 8.4f);
                    for (int k = 0; k < 8; k++)
                    {
                        double a = k * Math.PI / 4;
                        g.DrawLine(pen, (float)Math.Cos(a) * 7f, (float)Math.Sin(a) * 7f,
                            (float)Math.Cos(a) * 9.6f, (float)Math.Sin(a) * 9.6f);
                    }
                }
                else
                {
                    using (var full = new GraphicsPath())
                    using (var cut = new GraphicsPath())
                    {
                        full.AddEllipse(-7f, -7f, 14f, 14f);
                        cut.AddEllipse(-2f, -10f, 13f, 13f);
                        using (var rg = new Region(full))
                        {
                            rg.Exclude(cut);
                            g.FillRegion(br, rg);
                        }
                    }
                }
            }
            g.Restore(st);
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            Color cur = shown;
            Color ink = Util.InkOn(cur);
            Color soft = ink;
            long now = clk.ElapsedMilliseconds;
            if (follow >= 1f) g.Clear(colTo);
            else
            {
                // gelombang warna baru melebar dari tombol pipet: pita terang di depan, warna asli menyusul
                PointF bc = Center();
                float mx = Math.Max(bc.X, w - bc.X), my = Math.Max(bc.Y, h - bc.Y);
                float maxR = (float)Math.Sqrt(mx * mx + my * my) + 6;
                g.Clear(colFrom);
                float r1 = maxR * lead, r2 = maxR * follow;
                Color band = Util.Mix(colTo, Color.White, 0.28);
                using (var b1 = new SolidBrush(band))
                    g.FillEllipse(b1, bc.X - r1, bc.Y - r1, r1 * 2, r1 * 2);
                if (r2 > 1)
                    using (var b2 = new SolidBrush(colTo))
                        g.FillEllipse(b2, bc.X - r2, bc.Y - r2, r2 * 2, r2 * 2);
                using (var pen = new Pen(Color.FromArgb((int)(120 * (1f - lead)), Color.White), 2.5f))
                    g.DrawEllipse(pen, bc.X - r1, bc.Y - r1, r1 * 2, r1 * 2);
            }

            // tombol tema + pin
            RectangleF tr = ThemeRect();
            int ta = (int)(55 * themeT);
            if (ta > 0)
                using (var b = new SolidBrush(Color.FromArgb(ta, ink))) g.FillEllipse(b, tr);
            float tb = (now - themeT0) / 450f;
            float ang = tb >= 0 && tb < 1 ? 180f * (1f - (1f - tb) * (1f - tb)) : 0f;
            DrawThemeIcon(g, tr, ink, ang);

            RectangleF lr = LangRect();
            {
                float rad = 9f;
                Gfx.FillRound(g, Color.FromArgb((int)(36 + 30 * langT), ink), lr, rad);
                Gfx.StrokeRound(g, Color.FromArgb(70, ink), new RectangleF(lr.X + .5f, lr.Y + .5f, lr.Width - 1, lr.Height - 1), rad, 1f);
                float pad = 3f, half = (lr.Width - pad * 2) / 2f;
                var knob = new RectangleF(lr.X + pad + langPos * half, lr.Y + pad, half, lr.Height - pad * 2);
                Gfx.FillRound(g, ink, knob, 7f);
                Font lf = Fonts.Bold(11);
                Gfx.Text(g, "ID", lf, langPos < 0.5f ? cur : Color.FromArgb(215, ink),
                    new RectangleF(lr.X + pad, lr.Y, half, lr.Height), StringAlignment.Center, StringAlignment.Center, false);
                Gfx.Text(g, "EN", lf, langPos >= 0.5f ? cur : Color.FromArgb(215, ink),
                    new RectangleF(lr.X + pad + half, lr.Y, half, lr.Height), StringAlignment.Center, StringAlignment.Center, false);
            }

            RectangleF pr = PinRect();
            float pcx = pr.X + pr.Width / 2f, pcy = pr.Y + pr.Height / 2f;
            float tp = (now - pinT0) / 480f;
            int pa = (int)(44 * pinFill + 42 * pinT);
            if (pa > 0)
                using (var b = new SolidBrush(Color.FromArgb(pa, ink))) g.FillEllipse(b, pr);
            if (tp >= 0 && tp < 1)
            {
                float ee = 1f - (1f - tp) * (1f - tp) * (1f - tp);
                float rr2 = 13f + 11f * ee;
                using (var pen = new Pen(Color.FromArgb((int)(150 * (1 - tp)), ink), 2f * (1 - tp) + 0.6f))
                    g.DrawEllipse(pen, pcx - rr2, pcy - rr2, rr2 * 2, rr2 * 2);
            }
            {
                float bounce = tp >= 0 && tp < 1 ? 1f + 0.28f * (float)Math.Sin(tp * Math.PI) : 1f;
                GraphicsState pst = g.Save();
                g.TranslateTransform(pcx, pcy);
                g.RotateTransform(42f * (1f - pinFill));
                g.ScaleTransform(bounce, bounce);
                g.TranslateTransform(-pcx, -pcy);
                Icons.Pin(g, Util.Inset(pr, 6), ink, pinFill > 0.5f);
                g.Restore(pst);
            }

            // ---- tombol pipet bulat di tengah ----
            PointF c = Center();
            float sc = 1f + 0.10f * prox - 0.13f * pressT;
            float rr = R * sc;

            if (prox > 0.02f)
            {
                float ph = (now % 1200) / 1200f;
                float rad = rr + 4 + 24 * ph;
                using (var pen = new Pen(Color.FromArgb((int)(120 * prox * (1f - ph)), ink), 2f))
                    g.DrawEllipse(pen, c.X - rad, c.Y - rad, rad * 2, rad * 2);
                float gr = rr + 10 * prox;
                using (var b = new SolidBrush(Color.FromArgb((int)(34 * prox), ink)))
                    g.FillEllipse(b, c.X - gr, c.Y - gr, gr * 2, gr * 2);
            }
            using (var b = new SolidBrush(Color.FromArgb((int)(46 + 18 * prox - 20 * pressT), 0, 0, 0)))
                g.FillEllipse(b, c.X - rr + 1, c.Y - rr + 5, rr * 2 - 2, rr * 2);
            var cr = new RectangleF(c.X - rr, c.Y - rr, rr * 2, rr * 2);
            using (var gb = new SolidBrush(ink))
                g.FillEllipse(gb, cr);
            using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), 1.2f))
                g.DrawEllipse(pen, c.X - rr + 1, c.Y - rr + 1, rr * 2 - 2, rr * 2 - 2);
            DrawRipples(g, cr, rr, cur);

            float bt = (now - burstT0) / 650f;
            float wob = bt >= 0 && bt < 1 ? (float)(Math.Sin(bt * 18) * 14 * (1 - bt)) : 0f;
            GraphicsState st = g.Save();
            g.TranslateTransform(c.X, c.Y);
            g.RotateTransform(-12f * prox + wob);
            g.ScaleTransform(sc, sc);
            g.TranslateTransform(-c.X, -c.Y);
            Icons.Pipette(g, c.X - 18, c.Y + 19, 1.55f, cur, ink, 0.9f);
            g.Restore(st);

            if (bt >= 0 && bt < 1)
            {
                float e = 1f - (1f - bt) * (1f - bt);
                float rad = rr + 4 + 36 * e;
                using (var pen = new Pen(Color.FromArgb((int)(170 * (1 - bt)), ink), 3f * (1 - bt) + 0.8f))
                    g.DrawEllipse(pen, c.X - rad, c.Y - rad, rad * 2, rad * 2);
            }

            Gfx.Text(g, Loc.T("pick"), Fonts.Semi(12), soft, new RectangleF(c.X - 60, h - 26, 120, 18),
                StringAlignment.Center, StringAlignment.Center, false);

            DrawTip(g, w, lr, Loc.T("tip_lang"), tipLang);
            DrawTip(g, w, tr, Loc.T(Theme.Dark ? "tip_light" : "tip_dark"), tipTheme);
            DrawTip(g, w, pr, Loc.T(pinned ? "tip_unpin" : "tip_pin"), tipPin);
        }

        void DrawTip(Graphics g, float w, RectangleF anchor, string text, float t)
        {
            if (t < 0.03f) return;
            Font f = Fonts.Semi(11);
            float tw = Gfx.Width(g, text, f);
            float bw = tw + 20, bh = 24;
            float x = Math.Max(6, Math.Min(w - bw - 6, anchor.X + anchor.Width / 2f - bw / 2f));
            float y = anchor.Bottom + 6 + (1f - t) * 4f;
            var r = new RectangleF(x, y, bw, bh);
            Gfx.FillRound(g, Color.FromArgb((int)(60 * t), 0, 0, 0), new RectangleF(r.X, r.Y + 2, r.Width, r.Height), 6);
            Gfx.FillRound(g, Color.FromArgb((int)(240 * t), 18, 20, 24), r, 6);
            Gfx.Text(g, text, f, Color.FromArgb((int)(255 * t), 255, 255, 255), r,
                StringAlignment.Center, StringAlignment.Center, false);
        }

        int Hit(PointF p)
        {
            if (OnCircle(p)) return 2;
            if (PinRect().Contains(p)) return 1;
            if (ThemeRect().Contains(p)) return 4;
            if (LangRect().Contains(p)) return 5;
            return 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            mp = Lp(e);
            inside = true;
            int h = Hit(mp);
            if (h != hot) { hot = h; SetHand(h != 0); }
            int th = 0;
            RectangleF pr0 = PinRect(), tr0 = ThemeRect();
            if (Dist(mp, pr0) < 26) th = 1;
            else if (Dist(mp, tr0) < 26) th = 4;
            else if (Contains(LangRect(), mp, 8)) th = 5;
            tipHot = th;
            Kick();
        }

        protected override void HoverLeave()
        {
            hot = 0;
            tipHot = 0;
            down = false;
            inside = false;
            Kick();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            down = true;
            if (Hit(Lp(e)) == 2)
            {
                StartRipple(Lp(e));
                burstT0 = clk.ElapsedMilliseconds;
            }
            Kick();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            down = false;
            Kick();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            int h = Hit(Lp(e));
            if (h == 1)
            {
                pinT0 = clk.ElapsedMilliseconds;
                Kick();
                if (PinClicked != null) PinClicked();
            }
            else if (h == 2 && PickClicked != null) PickClicked();
            else if (h == 5)
            {
                if (LangClicked != null) LangClicked();
                Kick();
            }
            else if (h == 4)
            {
                themeT0 = clk.ElapsedMilliseconds;
                Kick();
                if (ThemeClicked != null) ThemeClicked();
            }
        }
    }

    class FormatList : UiControl
    {
        const float RowH = 40;
        List<KeyValuePair<string, string>> rows = Util.Formats(Color.Gray);
        Color cur = Color.Gray, accent = Color.Gray;
        int hot = -1, flash = -1, rippleRow;
        readonly Timer timer = new Timer { Interval = 900 };
        public event Action<string, string> Copied;

        protected override int StopCount { get { return rows.Count; } }
        protected override float StopRadius(int i) { return 6f; }
        protected override string StopName(int i) { return rows[i].Key + " " + rows[i].Value; }
        protected override RectangleF StopRect(int i) { return new RectangleF(4, i * RowH + 3, Width / S - 8, RowH - 6); }

        public FormatList()
        {
            Keyboard = true;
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
            Gfx.FillRound(g, Theme.Panel, new RectangleF(0, 0, w, h), 10);
            for (int i = 0; i < rows.Count; i++)
            {
                float y = i * RowH;
                if (hot == i || FocusStop == i)
                    Gfx.FillRound(g, Theme.Panel2, new RectangleF(4, y + 3, w - 8, RowH - 6), 6);
                if (i > 0)
                    Gfx.Fill(g, Theme.Line, new RectangleF(16, y, w - 32, 1));
                if (flash != i)
                {
                    // ikon salin selalu terlihat: penanda bahwa baris ini bisa diklik
                    using (var pen = new Pen(hot == i || FocusStop == i ? Theme.Fg : Theme.Muted, 1.4f))
                    {
                        g.DrawPath(pen, Util.Round(new RectangleF(w - 31, y + 13, 9, 11), 2));
                        g.DrawPath(pen, Util.Round(new RectangleF(w - 28, y + 16, 9, 11), 2));
                    }
                }
                Gfx.Text(g, rows[i].Key, Fonts.Semi(12), Theme.Muted, new RectangleF(16, y, 90, RowH));
                bool fl = flash == i;
                Gfx.Text(g, fl ? Loc.T("copied") : rows[i].Value, Fonts.Mono(13), fl ? accent : Theme.Fg,
                    new RectangleF(108, y, w - 124, RowH));
            }
            DrawRipples(g, new RectangleF(4, rippleRow * RowH + 3, w - 8, RowH - 6), 6, accent);
            Gfx.StrokeRound(g, Theme.Line, new RectangleF(0.5f, 0.5f, w - 1, h - 1), 10);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int i = HitRow(Lp(e));
            if (i >= 0) { rippleRow = i; StartRipple(Lp(e)); }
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
            Gfx.FillRound(g, bg, r, 10);
            Gfx.StrokeRound(g, Theme.Line, new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), 10);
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
        int hot = -1, rippleCell;
        public event Action<Color> ColorClicked;

        protected override int StopCount { get { return 9; } }
        protected override float StopRadius(int i) { return 6f; }
        protected override string StopName(int i)
        {
            return title + " " + ((i + 1) * 10) + "% " + Util.Hex(At(i));
        }
        protected override RectangleF StopRect(int i) { return Cell(i, Width / S); }

        public RampView(string title, string subtitle, Color target)
        {
            Keyboard = true;
            this.title = title;
            this.subtitle = subtitle;
            this.target = target;
        }

        public override float LogicalHeight { get { return 108; } }
        public Color Cur { get { return cur; } set { cur = value; Invalidate(); } }

        Color At(int i) { return Util.Mix(cur, target, (i + 1) / 10.0); }

        RectangleF Cell(int i, float w)
        {
            float gap = 4;
            float cw = (w - 24 - gap * 8) / 9f;
            return new RectangleF(12 + i * (cw + gap), 56, cw, 32);
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            Gfx.FillRound(g, Theme.Panel, new RectangleF(0, 0, w, h), 10);

            // judul + titik warna asal
            using (var db = new SolidBrush(cur))
                g.FillEllipse(db, 14, 13, 13, 13);
            using (var dp = new Pen(Color.FromArgb(50, 0, 0, 0), 1f))
                g.DrawEllipse(dp, 14, 13, 13, 13);
            Gfx.Text(g, title, Fonts.Bold(14), Theme.Fg, new RectangleF(34, 8, 90, 24));

            // keterangan sebagai chip di kanan
            Font cf = Fonts.Ui(11);
            string st = Loc.T(subtitle);
            float tw = Gfx.Width(g, st, cf);
            var chip = new RectangleF(w - 14 - tw - 16, 10, tw + 16, 20);
            Gfx.FillRound(g, Theme.Panel2, chip, 6);
            Gfx.Text(g, st, cf, Theme.Muted, chip, StringAlignment.Center, StringAlignment.Center, false);

            // pita gradasi halus dari warna asal ke warna tujuan
            var bar = new RectangleF(12, 38, w - 24, 10);
            using (var bp = Util.Round(bar, 5))
            using (var lg = new LinearGradientBrush(bar, Util.Mix(cur, target, 0.1), Util.Mix(cur, target, 0.9), 0f))
            {
                g.FillPath(lg, bp);
                using (var pen = new Pen(Color.FromArgb(34, 0, 0, 0), 1f)) g.DrawPath(pen, bp);
            }

            int hv = hot >= 0 ? hot : FocusStop;
            for (int i = 0; i < 9; i++)
            {
                RectangleF r = Cell(i, w);
                Color c = At(i);
                bool on = hv == i;
                if (on) r = new RectangleF(r.X - 1, r.Y - 3, r.Width + 2, r.Height + 3);
                Gfx.FillRound(g, c, r, 6);
                Gfx.StrokeRound(g, Color.FromArgb(44, 0, 0, 0), r, 6, 1f);
                Gfx.Text(g, ((i + 1) * 10).ToString(), Fonts.Ui(11), on ? Theme.Fg : Theme.Muted,
                    new RectangleF(r.X - 4, 91, r.Width + 8, 14), StringAlignment.Center, StringAlignment.Center, false);
            }

            // penanda posisi di pita saat kursor di atas sebuah kotak
            if (hv >= 0)
            {
                RectangleF hc = Cell(hv, w);
                float mx = hc.X + hc.Width / 2f, my = bar.Y + bar.Height / 2f;
                Color mc = At(hv);
                using (var mb = new SolidBrush(mc)) g.FillEllipse(mb, mx - 5.5f, my - 5.5f, 11, 11);
                using (var mp = new Pen(Util.InkOn(mc), 2f)) g.DrawEllipse(mp, mx - 5.5f, my - 5.5f, 11, 11);
            }

            DrawRipples(g, Cell(rippleCell, w), 6, Util.InkOn(At(rippleCell)));
            Gfx.StrokeRound(g, Theme.Line, new RectangleF(0.5f, 0.5f, w - 1, h - 1), 10);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int i = HitCell(Lp(e));
            if (i >= 0) { rippleCell = i; StartRipple(Lp(e)); }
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
        const int Cols = 3;
        const float Pad = 9;
        const float CellH = 64, BtnH = 28, BtnGap = 5, CardPad = 5, GapX = 8, GapY = 8;
        const float CardH = CardPad * 2 + CellH + BtnGap + BtnH;
        List<string> items = new List<string>();
        string currentHex = "", popHex = "";
        Color accent = Color.Gray;
        int hot = -1, rippleCell = 0, downIdx = -1, burstIdx = -1;
        bool hotDel, hotBtn, rippleBtn, downBtn, firstSet = true;
        long popT0 = -100000, burstT0 = -100000;
        float[] hoverT = new float[0], btnT = new float[0], pressT = new float[0];
        public event Action<string> SaveRequested;
        public event Action<Color> Selected;
        public event Action<string> Deleted;

        public SwatchGrid() { Keyboard = true; }

        protected override int StopCount { get { return items.Count; } }
        protected override float StopRadius(int i) { return 10f; }
        protected override string StopName(int i) { return items[i]; }
        protected override RectangleF StopRect(int i) { return Card(i, Width / S); }
        protected override int StopStep(Keys k)
        {
            if (k == Keys.Left) return -1;
            if (k == Keys.Right) return 1;
            if (k == Keys.Up) return -Cols;
            if (k == Keys.Down) return Cols;
            return 0;
        }
        // S = simpan sebagai JPG, Delete = hapus dari riwayat
        protected override bool StopKey(Keys k, int i)
        {
            if (i < 0 || i >= items.Count) return false;
            if (k == Keys.S) { burstIdx = i; burstT0 = clk.ElapsedMilliseconds; Kick(); if (SaveRequested != null) SaveRequested(items[i]); return true; }
            if (k == Keys.Delete || k == Keys.Back) { if (Deleted != null) Deleted(items[i]); return true; }
            return false;
        }

        public List<string> Items
        {
            get { return items; }
            set
            {
                List<string> old = items;
                items = value;
                TabStop = value.Count > 0; // tanpa kartu tidak ada yang bisa difokuskan
                if (!firstSet && Motion && value.Count > 0 && !old.Contains(value[0]))
                {
                    popHex = value[0];
                    popT0 = clk.ElapsedMilliseconds;
                    Kick();
                }
                firstSet = false;
                EnsureArrays();
                Invalidate();
            }
        }

        public string CurrentHex { get { return currentHex; } set { currentHex = value; Invalidate(); } }
        public Color Accent { get { return accent; } set { accent = value; Invalidate(); } }

        void EnsureArrays()
        {
            if (hoverT.Length != items.Count)
            {
                hoverT = new float[items.Count];
                btnT = new float[items.Count];
                pressT = new float[items.Count];
            }
        }

        public override float LogicalHeight
        {
            get
            {
                if (items.Count == 0) return 120;
                int rows = (items.Count + Cols - 1) / Cols;
                return rows * (CardH + GapY) - GapY + 2 * Pad;
            }
        }

        RectangleF Card(int i, float w)
        {
            float cw = (w - 2 * Pad - GapX * (Cols - 1)) / Cols;
            int row = i / Cols, col = i % Cols;
            return new RectangleF(Pad + col * (cw + GapX), Pad + row * (CardH + GapY), cw, CardH);
        }

        RectangleF Cell(int i, float w)
        {
            RectangleF k = Card(i, w);
            return new RectangleF(k.X + CardPad, k.Y + CardPad, k.Width - 2 * CardPad, CellH);
        }

        RectangleF BtnRect(int i, float w)
        {
            RectangleF k = Cell(i, w);
            return new RectangleF(k.X, k.Bottom + BtnGap, k.Width, BtnH);
        }

        RectangleF Full(int i, float w)
        {
            return Card(i, w);
        }

        static RectangleF DelRect(RectangleF r)
        {
            return new RectangleF(r.Right - 26, r.Y + 6, 20, 20);
        }

        protected override bool Step()
        {
            EnsureArrays();
            bool m = false;
            for (int i = 0; i < items.Count; i++)
            {
                m |= Approach(ref hoverT[i], hot == i || FocusStop == i ? 1f : 0f, 0.22f);
                m |= Approach(ref btnT[i], hot == i && hotBtn ? 1f : 0f, 0.25f);
                m |= Approach(ref pressT[i], downIdx == i && downBtn ? 1f : 0f, 0.4f);
            }
            long now = clk.ElapsedMilliseconds;
            if (now - popT0 < 480 || now - burstT0 < 340) m = true;
            return m;
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = x - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            if (items.Count == 0)
            {
                Gfx.FillRound(g, Theme.Panel, new RectangleF(0, 0, w, h), 10);
                Gfx.Text(g, Loc.T("empty_1"), Fonts.Semi(14), Theme.Fg,
                    new RectangleF(0, h / 2 - 22, w, 24), StringAlignment.Center, StringAlignment.Center);
                Gfx.Text(g, Loc.T("empty_2"), Fonts.Ui(12), Theme.Muted,
                    new RectangleF(0, h / 2 + 2, w, 22), StringAlignment.Center, StringAlignment.Center);
                Gfx.StrokeRound(g, Theme.Line, new RectangleF(0.5f, 0.5f, w - 1, h - 1), 10);
                return;
            }
            EnsureArrays();
            long now = clk.ElapsedMilliseconds;
            Font bf = Fonts.Semi(12);
            string saveText = Loc.T("save");
            float stw = Gfx.Width(g, saveText, bf);
            for (int i = 0; i < items.Count; i++)
            {
                Color c;
                if (!Util.TryParseHex(items[i], out c)) continue;
                RectangleF r = Cell(i, w);
                RectangleF full = Full(i, w);

                // animasi muncul untuk warna yang baru diambil
                GraphicsState outer = g.Save();
                float pop = 1f;
                if (items[i] == popHex)
                {
                    float x = Math.Min(1f, (now - popT0) / 460f);
                    if (x < 1f) pop = 0.55f + 0.45f * EaseOutBack(x);
                }
                if (pop != 1f)
                {
                    float fx = full.X + full.Width / 2f, fy = full.Y + full.Height / 2f;
                    g.TranslateTransform(fx, fy);
                    g.ScaleTransform(pop, pop);
                    g.TranslateTransform(-fx, -fy);
                }

                // kartu: terangkat + membesar saat kursor mendekat
                float ht = hoverT[i];
                RectangleF card = Full(i, w);
                GraphicsState inner = g.Save();
                Gfx.FillRound(g, Theme.Panel, card, 10);
                Gfx.StrokeRound(g, Util.Mix(Theme.Line, Theme.Edge, ht), new RectangleF(card.X + .5f, card.Y + .5f, card.Width - 1, card.Height - 1), 10, 1f);
                Gfx.FillRound(g, c, r, 7);
                Gfx.StrokeRound(g, Color.FromArgb(40, 0, 0, 0), r, 7, 1f);
                bool isCur = string.Equals(items[i], currentHex, StringComparison.OrdinalIgnoreCase);
                Color ink = Util.InkOn(c);
                Gfx.Text(g, items[i], Fonts.Mono(11, isCur), ink,
                    new RectangleF(r.X + 10, r.Bottom - 24, r.Width - 14, 18));
                if (hot == i || FocusStop == i)
                {
                    var d = DelRect(r);
                    using (var b = new SolidBrush(Color.FromArgb(hotDel ? 90 : 50, ink)))
                        g.FillEllipse(b, d);
                    Gfx.Text(g, "×", Fonts.Semi(14), ink, d, StringAlignment.Center, StringAlignment.Center, false);
                }

                // tombol Simpan: isi menyala, ikon bergoyang, menekan saat diklik
                RectangleF br = BtnRect(i, w);
                float bt = btnT[i], pp = pressT[i];
                GraphicsState bs = g.Save();
                float bx = br.X + br.Width / 2f, by = br.Y + br.Height / 2f;
                float bsc = 1f - 0.07f * pp;
                g.TranslateTransform(bx, by);
                g.ScaleTransform(bsc, bsc);
                g.TranslateTransform(-bx, -by);
                Gfx.FillRound(g, Theme.Panel2, br, 8);
                if (bt > 0.01f)
                    Gfx.FillRound(g, Color.FromArgb((int)((Theme.Dark ? 80 : 56) * bt), accent), br, 8);
                Gfx.StrokeRound(g, Util.Mix(Theme.Edge, Theme.Fg, bt), new RectangleF(br.X + .5f, br.Y + .5f, br.Width - 1, br.Height - 1), 8, 1f);
                float total = 14 + 6 + stw;
                float ix = br.X + (br.Width - total) / 2f, icy = br.Y + br.Height / 2f;
                float bob = 0f;
                float bx2 = (now - burstT0) / 340f;
                if (burstIdx == i && bx2 >= 0 && bx2 < 1) bob += 4.5f * (float)Math.Sin(bx2 * Math.PI);
                using (var pen = new Pen(Theme.Fg, 1.8f))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                    g.DrawLine(pen, ix + 7, icy - 5.5f + bob, ix + 7, icy + 2 + bob);
                    g.DrawLines(pen, new[] { new PointF(ix + 3.5f, icy - 1.5f + bob), new PointF(ix + 7, icy + 2 + bob), new PointF(ix + 10.5f, icy - 1.5f + bob) });
                    g.DrawLines(pen, new[] { new PointF(ix + 1, icy + 2), new PointF(ix + 1, icy + 6), new PointF(ix + 13, icy + 6), new PointF(ix + 13, icy + 2) });
                }
                Gfx.Text(g, saveText, bf, Theme.Fg, new RectangleF(ix + 21, br.Y, stw + 6, br.Height),
                    StringAlignment.Near, StringAlignment.Center, false);
                g.Restore(bs);
                g.Restore(inner);
                g.Restore(outer);
            }
            Color rc;
            if (rippleCell < items.Count && Util.TryParseHex(items[rippleCell], out rc))
            {
                if (rippleBtn) DrawRipples(g, BtnRect(rippleCell, w), 8, accent);
                else DrawRipples(g, Cell(rippleCell, w), 7, Util.InkOn(rc));
            }
        }

        int HitCell(PointF p)
        {
            float w = Width / S;
            for (int i = 0; i < items.Count; i++)
            {
                RectangleF f = Full(i, w);
                f.Inflate(3, 3);
                if (f.Contains(p)) return i;
            }
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            PointF p = Lp(e);
            int i = HitCell(p);
            if (i < 0) return;
            rippleCell = i;
            rippleBtn = BtnRect(i, Width / S).Contains(p);
            downIdx = i;
            downBtn = rippleBtn;
            StartRipple(p);
            Kick();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            downIdx = -1;
            downBtn = false;
            Kick();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF p = Lp(e);
            int i = HitCell(p);
            bool del = i >= 0 && DelRect(Cell(i, Width / S)).Contains(p);
            bool btn = i >= 0 && BtnRect(i, Width / S).Contains(p);
            if (i != hot || del != hotDel || btn != hotBtn)
            {
                hot = i; hotDel = del; hotBtn = btn;
                SetHand(i >= 0);
                Kick();
            }
        }

        protected override void HoverLeave()
        {
            hot = -1;
            hotDel = false;
            hotBtn = false;
            downIdx = -1;
            Kick();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            PointF p = Lp(e);
            int i = HitCell(p);
            if (i < 0) return;
            float w = Width / S;
            if (BtnRect(i, w).Contains(p))
            {
                burstIdx = i;
                burstT0 = clk.ElapsedMilliseconds;
                Kick();
                if (SaveRequested != null) SaveRequested(items[i]);
                return;
            }
            if (DelRect(Cell(i, w)).Contains(p))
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
        static Color Field { get { return Theme.Dark ? Theme.Bg : Theme.Panel2; } }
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
            tb.AccessibleName = "HEX";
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

        public void ApplyTheme()
        {
            tb.BackColor = Field;
            tb.ForeColor = Theme.Fg;
            Invalidate();
        }

        public override float LogicalHeight { get { return 46; } }
        public bool HasFocus { get { return tb.Focused; } }
        public void FocusInput() { tb.Focus(); }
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
            Gfx.FillRound(g, Field, new RectangleF(0, 0, w, h), 10);
            Gfx.StrokeRound(g, tb.Focused ? Theme.Focus : Theme.Edge,
                new RectangleF(0.5f, 0.5f, w - 1, h - 1), 12, tb.Focused ? 2f : 1f);
            Gfx.Text(g, "#", Fonts.Mono(15, true), Theme.Muted, new RectangleF(14, 0, 20, h));
        }
    }

    class Toast : UiControl
    {
        string text = "";
        int finalY;
        long t0;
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
            finalY = host.ClientSize.Height - h - (int)(22 * sc);
            Location = new Point((host.ClientSize.Width - w) / 2, finalY + (int)(16 * sc));
            t0 = clk.ElapsedMilliseconds;
            Kick();
            if (Region != null) Region.Dispose();
            using (var p = Util.Round(new RectangleF(0, 0, w, h), 10f))
                Region = new Region(p);
            Visible = true;
            BringToFront();
            Invalidate();
            timer.Stop();
            timer.Start();
        }

        protected override bool Step()
        {
            float p = Math.Min(1f, (clk.ElapsedMilliseconds - t0) / 220f);
            float e = 1f - (1f - p) * (1f - p) * (1f - p);
            Top = finalY + (int)(16 * S * (1f - e));
            return p < 1f;
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            Gfx.FillRound(g, Theme.Fg, new RectangleF(0, 0, w, h), 10);
            Gfx.Text(g, text, Fonts.Semi(13), Theme.Bg, new RectangleF(0, 0, w, h),
                StringAlignment.Center, StringAlignment.Center, false);
        }
    }

    class ActionButton : UiControl
    {
        readonly string text;
        Color accent = Color.Gray;
        bool hovered, down;
        float hov, press, prox, proxT;
        bool danger;
        public bool Danger { get { return danger; } set { danger = value; Invalidate(); } }
        public int Icon; // 0 unduh, 1 sampah
        public event Action Clicked;

        public ActionButton(string text) { this.text = text; Keyboard = true; }
        protected override int StopCount { get { return 1; } }
        protected override float StopRadius(int i) { return 10f; }
        protected override string StopName(int i) { return Loc.T(text); }
        protected override RectangleF StopRect(int i) { return new RectangleF(6, 3, Width / S - 12, Height / S - 10); }
        public void SetProximity(float p) { proxT = p; Kick(); }
        public override float LogicalHeight { get { return 38; } }
        public Color Accent { get { return accent; } set { accent = value; Invalidate(); } }

        protected override bool Step()
        {
            bool m = false;
            m |= Approach(ref hov, hovered ? 1f : 0f);
            m |= Approach(ref press, down ? 1f : 0f, 0.4f);
            m |= Approach(ref prox, proxT, 0.2f);
            return m;
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            float rad = 10f;
            float act = Math.Max(hov, prox);
            float sc = 1f - 0.035f * press;
            GraphicsState st = g.Save();
            g.TranslateTransform(w / 2f, h / 2f);
            g.ScaleTransform(sc, sc);
            g.TranslateTransform(-w / 2f, -h / 2f);
            var r = new RectangleF(6, 3, w - 12, h - 10);
            Color ink;
            if (Danger)
            {
                Color dc = Theme.Dark ? Color.FromArgb(255, 107, 107) : Color.FromArgb(217, 45, 32);
                ink = dc;
                Gfx.FillRound(g, Theme.Panel, r, rad);
                if (act > 0.01f) Gfx.FillRound(g, Color.FromArgb((int)(44 * act), dc), r, rad);
                Gfx.StrokeRound(g, dc,
                    new RectangleF(r.X + 0.75f, r.Y + 0.75f, r.Width - 1.5f, r.Height - 1.5f), rad, 1.5f);
                DrawRipples(g, r, rad, dc);
            }
            else
            {
                ink = Util.InkOn(accent);
                Gfx.FillRound(g, Util.Mix(accent, ink, 0.12 * act), r, rad);
                DrawRipples(g, r, rad, ink);
            }

            Font f = Fonts.Semi(12);
            string label = Loc.T(text);
            float tw = Gfx.Width(g, label, f);
            float sx = (w - (tw + 27)) / 2f, cy = r.Y + r.Height / 2f;
            GraphicsState ig = g.Save();
            g.TranslateTransform(sx, cy);
            g.ScaleTransform(0.82f, 0.82f);
            g.TranslateTransform(-sx, -cy);
            using (var pen = new Pen(ink, 2f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                if (Icon == 1)
                {
                    g.DrawLine(pen, sx + 1, cy - 5, sx + 15, cy - 5);
                    g.DrawLines(pen, new[] { new PointF(sx + 5, cy - 5), new PointF(sx + 5, cy - 8), new PointF(sx + 11, cy - 8), new PointF(sx + 11, cy - 5) });
                    g.DrawLines(pen, new[] { new PointF(sx + 3, cy - 2), new PointF(sx + 4, cy + 8), new PointF(sx + 12, cy + 8), new PointF(sx + 13, cy - 2) });
                }
                else
                {
                    g.DrawLine(pen, sx + 8, cy - 8, sx + 8, cy + 3);
                    g.DrawLines(pen, new[] { new PointF(sx + 3.5f, cy - 1.5f), new PointF(sx + 8, cy + 3), new PointF(sx + 12.5f, cy - 1.5f) });
                    g.DrawLines(pen, new[] { new PointF(sx + 1, cy + 3), new PointF(sx + 1, cy + 8), new PointF(sx + 15, cy + 8), new PointF(sx + 15, cy + 3) });
                }
            }
            g.Restore(ig);
            Gfx.Text(g, label, f, ink, new RectangleF(sx + 24, r.Y, tw + 8, r.Height),
                StringAlignment.Near, StringAlignment.Center, false);
            g.Restore(st);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; SetHand(true); Kick(); }
        protected override void HoverLeave() { hovered = false; down = false; Kick(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            down = true;
            StartRipple(Lp(e));
            Kick();
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Kick(); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left && Clicked != null) Clicked();
        }
    }

    class ButtonRow : UiControl
    {
        public readonly ActionButton Save = new ActionButton("save_all");
        public readonly ActionButton Clear = new ActionButton("clear_all") { Danger = true, Icon = 1 };

        readonly Timer poll = new Timer { Interval = 50 };

        public ButtonRow()
        {
            poll.Tick += (s2, e2) => Poll();
            Controls.Add(Save);
            Controls.Add(Clear);
        }

        public override float LogicalHeight { get { return 38; } }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int gap = (int)Math.Round(4 * S);
            int wc = (int)((Width - gap) * 0.37);
            Save.SetBounds(0, 0, Width - gap - wc, Height);
            Clear.SetBounds(Width - wc, 0, wc, Height);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) poll.Start(); else poll.Stop();
        }

        static float RectDist(Point p, Rectangle r)
        {
            float dx = Math.Max(Math.Max(r.Left - p.X, 0), p.X - r.Right);
            float dy = Math.Max(Math.Max(r.Top - p.Y, 0), p.Y - r.Bottom);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        void Poll()
        {
            if (!IsHandleCreated) return;
            Point cp = PointToClient(Cursor.Position);
            float range = 70 * S;
            foreach (ActionButton b in new[] { Save, Clear })
            {
                float t = 1f - RectDist(cp, b.Bounds) / range;
                t = Math.Max(0f, Math.Min(1f, t));
                b.SetProximity(t * t * (3f - 2f * t));
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) poll.Dispose();
            base.Dispose(disposing);
        }

        protected override void Draw(Graphics g, float w, float h) { }
    }

    class AboutView : UiControl
    {
        static readonly string[] Heart =
        {
            "..###...###..",
            ".#####.#####.",
            "#############",
            "#############",
            "#############",
            ".###########.",
            "..#########..",
            "...#######...",
            "....#####....",
            ".....###.....",
            "......#......"
        };
        Color accent = Color.Gray;

        public override float LogicalHeight { get { return 372; } }
        public Color Accent { get { return accent; } set { accent = value; Invalidate(); } }

        protected override bool Step() { return Visible; }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) Kick();
        }

        protected override void Draw(Graphics g, float w, float h)
        {
            Gfx.FillRound(g, Theme.Panel, new RectangleF(0, 0, w, h), 12);
            Gfx.StrokeRound(g, Theme.Line, new RectangleF(0.5f, 0.5f, w - 1, h - 1), 12);
            Gfx.Text(g, Loc.T("about_1"), Fonts.Bold(28), Theme.Fg, new RectangleF(0, 34, w, 44),
                StringAlignment.Center, StringAlignment.Center, false);
            Gfx.Text(g, Loc.T("about_2"), Fonts.Semi(18), accent, new RectangleF(0, 80, w, 30),
                StringAlignment.Center, StringAlignment.Center, false);

            // hati pixel berdenyut (loop seperti gif, 6 bingkai)
            int frame = (int)((clk.ElapsedMilliseconds / 150) % 6);
            int[] sizes = { 10, 11, 12, 13, 12, 11 };
            float px = sizes[frame];
            int cols = Heart[0].Length, rows = Heart.Length;
            float hw = cols * px, hh = rows * px;
            float ox = (w - hw) / 2f, oy = 150 + (13 * rows - hh) / 2f;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Color main = Color.FromArgb(255, 59, 92), shade = Color.FromArgb(214, 30, 69),
                  light = Color.FromArgb(255, 179, 193);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    if (Heart[r][c] != '#') continue;
                    Color col = r >= 6 || (c >= 9 && r >= 3) ? shade : main;
                    if ((r == 1 && (c == 2 || c == 3)) || (r == 2 && c == 1)) col = light;
                    using (var b = new SolidBrush(col))
                        g.FillRectangle(b, ox + c * px, oy + r * px, px + 0.7f, px + 0.7f);
                }
            if (frame == 2 || frame == 3 || frame == 4)
            {
                Color sp = Color.FromArgb(255, 220, 120);
                Sparkle(g, sp, ox - 14, oy + 6, 4);
                Sparkle(g, sp, ox + hw + 8, oy - 6, 4);
                if (frame == 3) Sparkle(g, sp, ox + hw + 14, oy + hh * 0.6f, 3);
            }
            g.SmoothingMode = old;

            Gfx.FillRound(g, Theme.Line, new RectangleF(w / 2 - 24, h - 62, 48, 2), 1);
            Gfx.Text(g, "Created by Egi Yudistia Amanda", Fonts.Semi(13), Theme.Muted,
                new RectangleF(0, h - 52, w, 28), StringAlignment.Center, StringAlignment.Center, false);
        }

        static void Sparkle(Graphics g, Color c, float x, float y, float u)
        {
            using (var b = new SolidBrush(c))
            {
                g.FillRectangle(b, x, y - u, u, u * 3);
                g.FillRectangle(b, x - u, y, u * 3, u);
            }
        }
    }

    // Lapisan pudar: menampilkan tangkapan lama di atas tangkapan baru lalu memudarkannya (hanya 2 gambar per frame, jadi halus).
    class FadeOverlay : Control
    {
        readonly Bitmap oldImg, newImg;
        float alpha = 1f; // opasitas gambar lama

        public FadeOverlay(Bitmap oldImg, Bitmap newImg)
        {
            this.oldImg = oldImg;
            this.newImg = newImg;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.Opaque, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        public float Alpha { get { return alpha; } set { alpha = value; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            var dest = new Rectangle(0, 0, Width, Height);
            g.DrawImage(newImg, dest, 0, 0, newImg.Width, newImg.Height, GraphicsUnit.Pixel);
            if (alpha <= 0.002f) return;
            var cm = new System.Drawing.Imaging.ColorMatrix(new float[][]
            {
                new float[] { 1, 0, 0, 0, 0 },
                new float[] { 0, 1, 0, 0, 0 },
                new float[] { 0, 0, 1, 0, 0 },
                new float[] { 0, 0, 0, alpha, 0 },
                new float[] { 0, 0, 0, 0, 1 }
            });
            using (var ia = new System.Drawing.Imaging.ImageAttributes())
            {
                ia.SetColorMatrix(cm);
                g.DrawImage(oldImg, dest, 0, 0, oldImg.Width, oldImg.Height, GraphicsUnit.Pixel, ia);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { oldImg.Dispose(); newImg.Dispose(); }
            base.Dispose(disposing);
        }
    }

    // Tirai layar-transparan (jendela berlapis) untuk pergantian tema; opasitasnya digambar oleh DWM sehingga mulus.
    class ThemeCurtain : Form
    {
        public ThemeCurtain(Color c)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = c;
            Opacity = 0.995;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x80 | 0x20; // NOACTIVATE | TOOLWINDOW | TRANSPARENT (klik tembus)
                return cp;
            }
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
