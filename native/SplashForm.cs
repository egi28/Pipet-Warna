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
            if (Store.ThemePref == "light") Theme.Set(false);
            else if (Store.ThemePref == "dark") Theme.Set(true);
            BackColor = Theme.Bg;
            ClientSize = new Size((int)(380 * s), (int)(264 * s));
            Opacity = SystemInformation.UIEffectsEnabled ? 0 : 1;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            try
            {
                using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
                    if (st != null) logo = Image.FromStream(st);
            }
            catch (Exception) { }
            using (var p = Util.Round(new RectangleF(0, 0, Width, Height), 16 * s))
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
            float w = 380, h = 264;
            g.Clear(Theme.Bg);
            Gfx.StrokeRound(g, Theme.Edge, new RectangleF(0.5f, 0.5f, w - 1, h - 1), 16, 1f);

            if (logo != null)
                g.DrawImage(logo, new RectangleF(w / 2 - 42, 32, 84, 84));

            Gfx.Text(g, "Pipet Warna", Fonts.Bold(26), Theme.Fg,
                new RectangleF(0, 128, w, 36), StringAlignment.Center, StringAlignment.Center, false);
            Gfx.Text(g, Loc.T("splash_sub"), Fonts.Ui(13), Theme.Muted,
                new RectangleF(0, 164, w, 22), StringAlignment.Center, StringAlignment.Center, false);

            // progres dalam warna terakhir yang dipilih pengguna (motif identitas aplikasi)
            double p = Math.Min(1, clock.ElapsedMilliseconds / (double)TotalMs);
            var track = new RectangleF(w / 2 - 90, 204, 180, 4);
            Gfx.FillRound(g, Theme.Line, track, 2);
            if (p > 0.01)
            {
                var fill = new RectangleF(track.X, track.Y, (float)(track.Width * p), track.Height);
                Gfx.FillRound(g, Theme.Accent(Store.Current), fill, 2);
            }

            Gfx.Text(g, "Created by Egi Yudistia Amanda", Fonts.Semi(12), Theme.Muted,
                new RectangleF(0, 224, w, 22), StringAlignment.Center, StringAlignment.Center, false);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); if (logo != null) logo.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
