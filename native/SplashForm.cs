using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Windows.Forms;

namespace PipetWarna
{
    // Opening 3 detik: logo + nama aplikasi + kredit.
    class SplashForm : Form
    {
        const int TotalMs = 2500, FadeIn = 280, FadeOut = 320;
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
            BackColor = Color.FromArgb(10, 15, 28);
            ClientSize = new Size((int)(440 * s), (int)(320 * s));
            Opacity = 0;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            try
            {
                using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
                    if (st != null) logo = Image.FromStream(st);
            }
            catch (Exception) { }
            using (var p = Util.Round(new RectangleF(0, 0, Width, Height), 26 * s))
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
            float w = 440, h = 320;

            using (var lg = new LinearGradientBrush(new RectangleF(0, 0, w, h),
                Color.FromArgb(10, 15, 28), Color.FromArgb(24, 40, 78), 60f))
                g.FillRectangle(lg, 0, 0, w, h);
            using (var pen = new Pen(Color.FromArgb(10, 255, 255, 255), 1f))
                for (int i = 0; i <= w; i += 32) { g.DrawLine(pen, i, 0, i, h); g.DrawLine(pen, 0, i, w, i); }

            if (logo != null)
                g.DrawImage(logo, new RectangleF(w / 2 - 54, 38, 108, 108));

            Gfx.Text(g, "Pipet Warna", Fonts.Bold(30), Color.White,
                new RectangleF(0, 158, w, 44), StringAlignment.Center, StringAlignment.Center, false);
            Gfx.Text(g, "Pengambil kode warna layar", Fonts.Ui(13), Color.FromArgb(150, 170, 200),
                new RectangleF(0, 202, w, 22), StringAlignment.Center, StringAlignment.Center, false);
            Gfx.Text(g, "Created by Egi Yudistia Amanda", Fonts.Semi(12), Color.FromArgb(200, 215, 235),
                new RectangleF(0, 270, w, 22), StringAlignment.Center, StringAlignment.Center, false);

            // bilah progres 2,5 detik
            double p = Math.Min(1, clock.ElapsedMilliseconds / (double)TotalMs);
            var track = new RectangleF(60, 246, w - 120, 4);
            Gfx.FillRound(g, Color.FromArgb(40, 255, 255, 255), track, 2);
            if (p > 0.01)
            {
                var fill = new RectangleF(track.X, track.Y, (float)(track.Width * p), track.Height);
                using (var fb = new LinearGradientBrush(new RectangleF(track.X, 0, track.Width, 4),
                    Color.FromArgb(0, 229, 200), Color.FromArgb(90, 140, 255), 0f))
                using (var path = Util.Round(fill, 2))
                    g.FillPath(fb, path);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); if (logo != null) logo.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
