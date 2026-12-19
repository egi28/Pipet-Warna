using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Windows.Forms;

namespace PipetWarna
{
    // Opening singkat: logo + nama + progres dalam warna terakhir yang dipilih. Memakai palet dan tema yang sama dengan aplikasi.
    class SplashForm : Form
    {
        const int TotalMs = 1500, FadeIn = 220, FadeOut = 260;
        static readonly Color Black = Color.FromArgb(8, 9, 11);
        static readonly float[] Widths = { 16f, 10f, 5f, 2.5f };
        static readonly int[] Alphas = { 16, 26, 60, 255 };
        static readonly Color Soft = Color.FromArgb(150, 158, 168);
        readonly Stopwatch clock = new Stopwatch();
        readonly Timer timer = new Timer { Interval = 15 };
        Image logo;
        readonly float s;
        public event Action Ready;

        public SplashForm()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) s = g.DpiX / 96f;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint, true);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            Text = "Pipet Warna";
            BackColor = Black;
            ClientSize = new Size((int)(320 * s), (int)(212 * s));
            Opacity = SystemInformation.UIEffectsEnabled ? 0 : 1;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            try
            {
                using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
                    if (st != null) logo = Image.FromStream(st);
            }
            catch (Exception) { }
            using (var p = Util.Round(new RectangleF(0, 0, Width, Height), 28 * s))
                Region = new Region(p);
            timer.Tick += (a, b) => Tick();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            clock.Start();
            timer.Start();
            // muat jendela utama sambil opening tampil
            BeginInvoke(new Action(() => { if (Ready != null) Ready(); }));
        }

        void Tick()
        {
            long t = clock.ElapsedMilliseconds;
            if (t >= TotalMs) { timer.Stop(); Close(); return; }
            if (!SystemInformation.UIEffectsEnabled) { Invalidate(); return; }
            double o = 1;
            if (t < FadeIn) o = t / (double)FadeIn;
            else if (t > TotalMs - FadeOut) o = (TotalMs - t) / (double)FadeOut;
            Opacity = Math.Max(0, Math.Min(1, o));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.ScaleTransform(s, s);
            float w = 320, h = 212;
            g.Clear(Black);

            if (logo != null)
                g.DrawImage(logo, new RectangleF(w / 2 - 32, 30, 64, 64));

            Gfx.Text(g, "Pipet Warna", Fonts.Semi(22), Color.White,
                new RectangleF(0, 104, w, 32), StringAlignment.Center, StringAlignment.Center, false);

            // progres tipis dalam warna terakhir yang dipilih
            double p = Math.Min(1, clock.ElapsedMilliseconds / (double)TotalMs);
            var track = new RectangleF(w / 2 - 60, 148, 120, 3);
            Gfx.FillRound(g, Color.FromArgb(44, 48, 54), track, 1.5f);
            if (p > 0.01)
                Gfx.FillRound(g, Theme.Accent(Store.Current),
                    new RectangleF(track.X, track.Y, (float)(track.Width * p), track.Height), 1.5f);

            Gfx.Text(g, "Created by Egi Yudistia Amanda", Fonts.Ui(12), Soft,
                new RectangleF(0, 172, w, 20), StringAlignment.Center, StringAlignment.Center, false);

            DrawRgbFrame(g, w, h);
        }

        // Garis bingkai pelangi yang berputar terus (loop): warna digeser menurut waktu.
        void DrawRgbFrame(Graphics g, float w, float h)
        {
            float shift = SystemInformation.UIEffectsEnabled ? (clock.ElapsedMilliseconds % 1800) / 1800f : 0f;
            using (var path = Util.Round(new RectangleF(2f, 2f, w - 4, h - 4), 26f))
            {
                path.Flatten(null, 0.2f);
                var plist = new System.Collections.Generic.List<PointF>(path.PathPoints);
                plist.Add(plist[0]); // tutup bingkai agar tidak ada celah
                PointF[] pts = plist.ToArray();
                int n = pts.Length;
                float[] cum = new float[n];
                for (int i = 1; i < n; i++)
                {
                    float dx = pts[i].X - pts[i - 1].X, dy = pts[i].Y - pts[i - 1].Y;
                    cum[i] = cum[i - 1] + (float)Math.Sqrt(dx * dx + dy * dy);
                }
                float total = Math.Max(1f, cum[n - 1]);
                for (int i = 1; i < n; i++)
                {
                    // sisi lurus dipecah per ~3 px supaya warnanya mengalir mulus di sepanjang bingkai
                    float len = cum[i] - cum[i - 1];
                    int steps = Math.Max(1, (int)Math.Ceiling(len / 4f));
                    for (int k = 0; k < steps; k++)
                    {
                        float t0 = k / (float)steps, t1 = (k + 1) / (float)steps;
                        var p0 = new PointF(pts[i - 1].X + (pts[i].X - pts[i - 1].X) * t0, pts[i - 1].Y + (pts[i].Y - pts[i - 1].Y) * t0);
                        var p1 = new PointF(pts[i - 1].X + (pts[i].X - pts[i - 1].X) * t1, pts[i - 1].Y + (pts[i].Y - pts[i - 1].Y) * t1);
                        float hue = (((cum[i - 1] + len * t1) / total) + shift) % 1f;
                        Color hc = Hue(hue);
                        // lapisan pendar lembut di sisi dalam, lalu garis utama yang tajam
                        for (int pass = 0; pass < Widths.Length; pass++)
                            using (var pen = new Pen(Color.FromArgb(Alphas[pass], hc), Widths[pass]))
                            {
                                if (pass == Widths.Length - 1) { pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; }
                                g.DrawLine(pen, p0, p1);
                            }
                    }
                }
            }
        }

        static Color Hue(float h)
        {
            float x = h * 6f;
            int k = (int)Math.Floor(x) % 6;
            float f = x - (float)Math.Floor(x);
            int v = 255, q = (int)(255 * (1f - f)), t = (int)(255 * f);
            switch (k)
            {
                case 0: return Color.FromArgb(v, t, 0);
                case 1: return Color.FromArgb(q, v, 0);
                case 2: return Color.FromArgb(0, v, t);
                case 3: return Color.FromArgb(0, q, v);
                case 4: return Color.FromArgb(t, 0, v);
                default: return Color.FromArgb(v, 0, q);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); if (logo != null) logo.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
