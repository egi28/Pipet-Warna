using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PipetWarna
{
    // Pipet layar MODE LANGSUNG: layar di belakang tidak dibekukan (video tetap berjalan).
    // Hanya kartu kecil (kaca pembesar + kode warna) yang mengikuti kursor; klik ditangkap
    // lewat hook mouse sehingga tidak sampai ke aplikasi di bawahnya.
    class PickerForm : Form
    {
        const int LoupeSize = 121;   // 11 sel x 11 px
        const int Cells = 11;
        const int Pad = 8;
        const int BoxW = 156;
        const int CardW = BoxW + Pad * 2;
        const int CardH = LoupeSize + 8 + 46 + 6 + 20 + Pad * 2;
        const int Offset = 26;

        const int WH_MOUSE_LL = 14;
        const int WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205;

        delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int id, HookProc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);
        [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr cur, uint id);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr icon, out ICONINFO info);
        [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref ICONINFO info);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

        [StructLayout(LayoutKind.Sequential)]
        struct ICONINFO { public bool fIcon; public int xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }

        bool cursorSwapped;

        // Ganti kursor sistem dengan ikon pipet (ujung pipet = titik ambil warna).
        static IntPtr MakePipetCursor()
        {
            using (var bmp = new Bitmap(56, 56, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Icons.Pipette(g, 12, 44, 0.9f, Color.White, Color.Black, 1.6f);
                }
                IntPtr hIcon = bmp.GetHicon();
                ICONINFO ii;
                if (!GetIconInfo(hIcon, out ii)) return hIcon;
                ii.fIcon = false; ii.xHotspot = 12; ii.yHotspot = 44;
                IntPtr cur = CreateIconIndirect(ref ii);
                DeleteObject(ii.hbmMask); DeleteObject(ii.hbmColor);
                DestroyIcon(hIcon);
                return cur;
            }
        }

        void SwapCursors()
        {
            try
            {
                foreach (uint id in new uint[] { 32512, 32513, 32649, 32515, 32650 }) // arrow, ibeam, hand, cross, appstarting
                {
                    IntPtr c = MakePipetCursor();
                    if (c != IntPtr.Zero) SetSystemCursor(c, id);
                }
                cursorSwapped = true;
            }
            catch (Exception) { }
        }

        void RestoreCursors()
        {
            if (!cursorSwapped) return;
            cursorSwapped = false;
            try { SystemParametersInfo(0x57, 0, IntPtr.Zero, 0); } catch (Exception) { }
        }

        readonly HookProc hookProc;
        IntPtr hook = IntPtr.Zero;
        volatile bool reqPick, reqCancel;

        readonly Bitmap grab = new Bitmap(Cells, Cells, PixelFormat.Format32bppArgb);
        readonly Timer tick = new Timer { Interval = 15 };
        Point cur;
        Color col = Color.Black;
        readonly bool[] keyDown = new bool[8];
        static readonly int[] Vk = { 0x1B, 0x0D, 0x20, 0x25, 0x27, 0x26, 0x01, 0x02 };
        int armed = 4; // abaikan beberapa tick pertama agar klik pembuka tidak langsung memilih

        public Color Result;
        public bool Picked;

        public PickerForm()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint, true);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.FromArgb(16, 18, 20);
            Size = new Size(CardW, CardH);
            hookProc = OnHook;
            tick.Tick += (s, e) => Step();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80 | 0x08000000; // TOOLWINDOW | NOACTIVATE
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                using (var p = Process.GetCurrentProcess())
                    hook = SetWindowsHookEx(WH_MOUSE_LL, hookProc, GetModuleHandle(p.MainModule.ModuleName), 0);
            }
            catch (Exception) { hook = IntPtr.Zero; }
            for (int i = 0; i < keyDown.Length; i++) keyDown[i] = (GetAsyncKeyState(Vk[i]) & 0x8000) != 0;
            SwapCursors();
            UpdateRegion();
            Step();
            tick.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            tick.Stop();
            RestoreCursors();
            if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
            grab.Dispose();
            base.OnFormClosed(e);
        }

        void UpdateRegion()
        {
            using (var gp = Util.Round(new RectangleF(0, 0, CardW, CardH), 14))
                Region = new Region(gp);
        }

        // Tangkap klik kiri/kanan agar tidak sampai ke video / aplikasi di bawahnya.
        IntPtr OnHook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                int m = wParam.ToInt32();
                if (m == WM_LBUTTONDOWN) { reqPick = true; return (IntPtr)1; }
                if (m == WM_RBUTTONDOWN) { reqCancel = true; return (IntPtr)1; }
                if (m == WM_LBUTTONUP || m == WM_RBUTTONUP) return (IntPtr)1;
            }
            return CallNextHookEx(hook, code, wParam, lParam);
        }

        bool KeyPressed(int i)
        {
            bool d = (GetAsyncKeyState(Vk[i]) & 0x8000) != 0;
            bool hit = d && !keyDown[i];
            keyDown[i] = d;
            return hit;
        }

        void Step()
        {
            if (IsDisposed) return;
            bool esc = KeyPressed(0), enter = KeyPressed(1), space = KeyPressed(2);
            bool left = KeyPressed(3), right = KeyPressed(4), up = KeyPressed(5);
            bool lbtn = KeyPressed(6), rbtn = KeyPressed(7);
            // tombol bawah dibaca terpisah agar array tetap kecil
            bool down = (GetAsyncKeyState(0x28) & 0x8000) != 0;
            bool shift = (GetAsyncKeyState(0x10) & 0x8000) != 0;
            int st = shift ? 10 : 1;

            Point p = Cursor.Position;
            int dx = 0, dy = 0;
            if (left) dx -= st;
            if (right) dx += st;
            if (up) dy -= st;
            if (down && !downPrev) dy += st;
            downPrev = down;
            if (dx != 0 || dy != 0) { p = new Point(p.X + dx, p.Y + dy); Cursor.Position = p; }

            if (armed > 0) { armed--; reqPick = false; reqCancel = false; }
            else
            {
                if (reqCancel || rbtn || esc) { Close(); return; }
                if (reqPick || lbtn || enter || space) { Pick(p); return; }
            }

            Sample(p);
            if (p != cur || true)
            {
                cur = p;
                Place(p);
                Invalidate();
            }
        }
        bool downPrev;

        void Sample(Point p)
        {
            int half = Cells / 2;
            try
            {
                using (Graphics g = Graphics.FromImage(grab))
                    g.CopyFromScreen(p.X - half, p.Y - half, 0, 0, new Size(Cells, Cells),
                        CopyPixelOperation.SourceCopy | CopyPixelOperation.CaptureBlt);
                Color c = grab.GetPixel(half, half);
                col = Color.FromArgb(255, c.R, c.G, c.B);
            }
            catch (Exception ex)
            {
                LogOnce(ex);
                // cadangan: ambil satu piksel di bawah kursor lewat GDI
                try
                {
                    IntPtr dc = GetDC(IntPtr.Zero);
                    uint v = GetPixel(dc, p.X, p.Y);
                    ReleaseDC(IntPtr.Zero, dc);
                    if (v != 0xFFFFFFFF) col = Color.FromArgb((int)(v & 0xFF), (int)((v >> 8) & 0xFF), (int)((v >> 16) & 0xFF));
                }
                catch (Exception) { }
            }
        }

        bool logged;
        void LogOnce(Exception ex)
        {
            if (logged) return;
            logged = true;
            try
            {
                string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PipetWarna");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "picker-error.txt"), ex.ToString());
            }
            catch (Exception) { }
        }

        void Place(Point p)
        {
            Rectangle wa = Screen.FromPoint(p).Bounds;
            int x = p.X + Offset, y = p.Y + Offset;
            if (x + CardW > wa.Right) x = p.X - Offset - CardW;
            if (y + CardH > wa.Bottom) y = p.Y - Offset - CardH;
            x = Math.Max(wa.Left, x);
            y = Math.Max(wa.Top, y);
            if (Location.X != x || Location.Y != y) Location = new Point(x, y);
        }

        void Pick(Point p)
        {
            Sample(p);
            Result = col;
            Picked = true;
            Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.FromArgb(16, 18, 20));
            using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), 1f))
            using (var gp = Util.Round(new RectangleF(0.5f, 0.5f, CardW - 1, CardH - 1), 14))
                g.DrawPath(pen, gp);

            int ox = Pad, oy = Pad;
            var lr = new Rectangle(ox + (BoxW - LoupeSize) / 2, oy, LoupeSize, LoupeSize);

            GraphicsState s0 = g.Save();
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(lr);
                g.SetClip(path, CombineMode.Replace);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(grab, lr, 0, 0, Cells, Cells, GraphicsUnit.Pixel);
            }
            g.Restore(s0);

            int cell = LoupeSize / Cells;
            var center = new Rectangle(lr.X + (Cells / 2) * cell, lr.Y + (Cells / 2) * cell, cell, cell);
            using (var pen = new Pen(Color.Black, 3f)) g.DrawRectangle(pen, center);
            using (var pen = new Pen(Color.White, 1.5f)) g.DrawRectangle(pen, center);
            using (var pen = new Pen(Color.Black, 4f)) g.DrawEllipse(pen, lr);
            using (var pen = new Pen(Color.White, 2f)) g.DrawEllipse(pen, lr);

            var info = new RectangleF(ox, oy + LoupeSize + 8, BoxW, 46);
            Gfx.FillRound(g, Color.FromArgb(34, 38, 42), info, 10);
            Gfx.FillRound(g, col, new RectangleF(info.X + 8, info.Y + 8, 30, 30), 6);
            using (var pen = new Pen(Color.FromArgb(120, 255, 255, 255), 1f))
                g.DrawRectangle(pen, info.X + 8, info.Y + 8, 30, 30);
            Gfx.Text(g, Util.Hex(col), Fonts.Mono(15, true), Color.White,
                new RectangleF(info.X + 46, info.Y + 4, info.Width - 50, 20));
            Gfx.Text(g, col.R + ", " + col.G + ", " + col.B, Fonts.Mono(11), Color.FromArgb(180, 255, 255, 255),
                new RectangleF(info.X + 46, info.Y + 24, info.Width - 50, 16));

            var hint = new RectangleF(ox, info.Bottom + 6, BoxW, 20);
            Gfx.Text(g, Loc.T("hint"), Fonts.Ui(11), Color.FromArgb(210, 255, 255, 255), hint,
                StringAlignment.Center, StringAlignment.Center, false);
        }
    }
}
