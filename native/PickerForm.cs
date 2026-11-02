using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PipetWarna
{
    // Lapisan layar penuh: menampilkan tangkapan layar beku + ikon pipet + kaca pembesar.
    class PickerForm : Form
    {
        const int LoupeSize = 121;   // 11 sel x 11 px
        const int Cells = 11;
        const int BoxW = 156;
        const int BoxH = LoupeSize + 8 + 46 + 6 + 20;

        readonly Bitmap shot;
        readonly Rectangle vs;
        Point cur;
        bool cursorHidden;

        public Color Result;
        public bool Picked;

        public PickerForm(Bitmap shot, Rectangle vs)
        {
            this.shot = shot;
            this.vs = vs;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint, true);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.Black;
            Bounds = vs;
            Point p = Cursor.Position;
            cur = Clamp(new Point(p.X - vs.X, p.Y - vs.Y));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Location = vs.Location;
            Size = vs.Size;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Location = vs.Location;
            Size = vs.Size;
            Activate();
            Cursor.Hide();
            cursorHidden = true;
            Invalidate();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (cursorHidden) { Cursor.Show(); cursorHidden = false; }
            base.OnFormClosed(e);
        }

        Point Clamp(Point p)
        {
            return new Point(Math.Max(0, Math.Min(shot.Width - 1, p.X)),
                             Math.Max(0, Math.Min(shot.Height - 1, p.Y)));
        }

        Point BoxPos(Point p)
        {
            int x = p.X + 30, y = p.Y + 30;
            if (x + BoxW > shot.Width) x = p.X - 30 - BoxW;
            if (y + BoxH > shot.Height) y = p.Y - 30 - BoxH;
            return new Point(Math.Max(0, x), Math.Max(0, y));
        }

        Rectangle Dirty(Point p)
        {
            Point b = BoxPos(p);
            Rectangle r = Rectangle.Union(new Rectangle(b.X, b.Y, BoxW, BoxH),
                new Rectangle(p.X - 12, p.Y - 44, 54, 56));
            r.Inflate(8, 8);
            return r;
        }

        void MoveTo(Point p)
        {
            p = Clamp(p);
            if (p == cur) return;
            Invalidate(Dirty(cur));
            cur = p;
            Invalidate(Dirty(cur));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            MoveTo(e.Location);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) Pick();
            else Close();
        }

        void Pick()
        {
            Point p = Clamp(cur);
            Color c = shot.GetPixel(p.X, p.Y);
            Result = Color.FromArgb(255, c.R, c.G, c.B);
            Picked = true;
            Close();
        }

        void Nudge(int dx, int dy)
        {
            Point p = Cursor.Position;
            Cursor.Position = new Point(p.X + dx, p.Y + dy);
            MoveTo(new Point(cur.X + dx, cur.Y + dy));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            int step = (keyData & Keys.Shift) != 0 ? 10 : 1;
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Escape: Close(); return true;
                case Keys.Enter:
                case Keys.Space: Pick(); return true;
                case Keys.Left: Nudge(-step, 0); return true;
                case Keys.Right: Nudge(step, 0); return true;
                case Keys.Up: Nudge(0, -step); return true;
                case Keys.Down: Nudge(0, step); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle clip = Rectangle.Intersect(e.ClipRectangle, new Rectangle(0, 0, shot.Width, shot.Height));
            if (clip.Width <= 0 || clip.Height <= 0) return;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(shot, clip, clip, GraphicsUnit.Pixel);
            g.CompositingMode = CompositingMode.SourceOver;
            DrawOverlay(g);
        }

        void DrawOverlay(Graphics g)
        {
            Point p = Clamp(cur);
            Color c = shot.GetPixel(p.X, p.Y);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Icons.Pipette(g, p.X, p.Y, 0.9f, Color.White, Color.Black, 1.6f);

            Point b = BoxPos(cur);
            var lr = new Rectangle(b.X, b.Y, LoupeSize, LoupeSize);

            GraphicsState st = g.Save();
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(lr);
                g.SetClip(path, CombineMode.Replace);
                g.FillRectangle(Brushes.Black, lr);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                int half = Cells / 2;
                g.DrawImage(shot, lr, p.X - half, p.Y - half, Cells, Cells, GraphicsUnit.Pixel);
            }
            g.Restore(st);

            int cell = LoupeSize / Cells;
            var center = new Rectangle(lr.X + half(Cells) * cell, lr.Y + half(Cells) * cell, cell, cell);
            using (var pen = new Pen(Color.Black, 3f)) g.DrawRectangle(pen, center);
            using (var pen = new Pen(Color.White, 1.5f)) g.DrawRectangle(pen, center);
            using (var pen = new Pen(Color.Black, 4f)) g.DrawEllipse(pen, lr);
            using (var pen = new Pen(Color.White, 2f)) g.DrawEllipse(pen, lr);

            var info = new RectangleF(b.X, b.Y + LoupeSize + 8, BoxW, 46);
            Gfx.FillRound(g, Color.FromArgb(235, 16, 18, 20), info, 10);
            Gfx.FillRound(g, c, new RectangleF(info.X + 8, info.Y + 8, 30, 30), 6);
            using (var pen = new Pen(Color.FromArgb(120, 255, 255, 255), 1f))
                g.DrawRectangle(pen, info.X + 8, info.Y + 8, 30, 30);
            Gfx.Text(g, Util.Hex(c), Fonts.Mono(15, true), Color.White,
                new RectangleF(info.X + 46, info.Y + 4, info.Width - 50, 20));
            Gfx.Text(g, c.R + ", " + c.G + ", " + c.B, Fonts.Mono(11), Color.FromArgb(180, 255, 255, 255),
                new RectangleF(info.X + 46, info.Y + 24, info.Width - 50, 16));

            var hint = new RectangleF(b.X, info.Bottom + 6, BoxW, 20);
            Gfx.FillRound(g, Color.FromArgb(200, 16, 18, 20), hint, 10);
            Gfx.Text(g, "Klik: ambil   Esc: batal", Fonts.Ui(11), Color.FromArgb(210, 255, 255, 255), hint,
                StringAlignment.Center, StringAlignment.Center, false);
        }

        static int half(int n) { return n / 2; }
    }
}
