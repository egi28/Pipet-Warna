using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PipetWarna
{
    static class Util
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Hex(Color c)
        {
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        public static bool TryParseHex(string s, out Color c)
        {
            c = Color.Empty;
            if (string.IsNullOrWhiteSpace(s)) return false;
            s = s.Trim().TrimStart('#');
            if (s.Length == 3) s = string.Concat(s.Select(ch => new string(ch, 2)));
            if (s.Length != 6) return false;
            int n;
            if (!int.TryParse(s, NumberStyles.AllowHexSpecifier, Inv, out n)) return false;
            c = Color.FromArgb((n >> 16) & 255, (n >> 8) & 255, n & 255);
            return true;
        }

        static int Clamp255(double v)
        {
            return (int)Math.Round(Math.Max(0, Math.Min(255, v)));
        }

        public static Color Mix(Color a, Color b, double t)
        {
            return Color.FromArgb(
                Clamp255(a.R + (b.R - a.R) * t),
                Clamp255(a.G + (b.G - a.G) * t),
                Clamp255(a.B + (b.B - a.B) * t));
        }

        static double Chan(int v)
        {
            double x = v / 255.0;
            return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
        }

        public static double Lum(Color c)
        {
            return 0.2126 * Chan(c.R) + 0.7152 * Chan(c.G) + 0.0722 * Chan(c.B);
        }

        public static double Contrast(Color a, Color b)
        {
            double la = Lum(a), lb = Lum(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        public static string Grade(double r)
        {
            return r >= 7 ? "AAA" : r >= 4.5 ? "AA" : r >= 3 ? "AA besar" : "kurang";
        }

        public static Color InkOn(Color c)
        {
            return Contrast(c, Color.White) >= Contrast(c, Color.Black) ? Color.White : Color.Black;
        }

        public static void ToHsl(Color c, out int h, out int s, out int l)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            double hh = 0, ss = 0, ll = (max + min) / 2, d = max - min;
            if (d > 0)
            {
                ss = d / (1 - Math.Abs(2 * ll - 1));
                if (max == r) hh = ((g - b) / d) % 6;
                else if (max == g) hh = (b - r) / d + 2;
                else hh = (r - g) / d + 4;
                hh *= 60;
                if (hh < 0) hh += 360;
            }
            h = (int)Math.Round(hh);
            s = (int)Math.Round(ss * 100);
            l = (int)Math.Round(ll * 100);
        }

        public static void ToCmyk(Color c, out int cy, out int m, out int y, out int k)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double kk = 1 - Math.Max(r, Math.Max(g, b));
            if (kk >= 1) { cy = 0; m = 0; y = 0; k = 100; return; }
            cy = (int)Math.Round((1 - r - kk) / (1 - kk) * 100);
            m = (int)Math.Round((1 - g - kk) / (1 - kk) * 100);
            y = (int)Math.Round((1 - b - kk) / (1 - kk) * 100);
            k = (int)Math.Round(kk * 100);
        }

        public static List<KeyValuePair<string, string>> Formats(Color c)
        {
            int h, s, l, cy, m, y, k;
            ToHsl(c, out h, out s, out l);
            ToCmyk(c, out cy, out m, out y, out k);
            Func<int, string> f3 = v => (v / 255.0).ToString("0.000", Inv);
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("HEX", Hex(c)),
                new KeyValuePair<string, string>("RGB", "rgb(" + c.R + ", " + c.G + ", " + c.B + ")"),
                new KeyValuePair<string, string>("R, G, B", c.R + ", " + c.G + ", " + c.B),
                new KeyValuePair<string, string>("RGB 0–1", f3(c.R) + ", " + f3(c.G) + ", " + f3(c.B)),
                new KeyValuePair<string, string>("HSL", "hsl(" + h + ", " + s + "%, " + l + "%)"),
                new KeyValuePair<string, string>("CMYK", "cmyk(" + cy + "%, " + m + "%, " + y + "%, " + k + "%)")
            };
        }

        public static bool CopyText(string text)
        {
            try
            {
                Clipboard.SetDataObject(text, true, 4, 40);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2f);
            if (rad <= 0.5f)
            {
                p.AddRectangle(r);
                return p;
            }
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static RectangleF Inset(RectangleF r, float d)
        {
            return new RectangleF(r.X + d, r.Y + d, Math.Max(0, r.Width - 2 * d), Math.Max(0, r.Height - 2 * d));
        }
    }

    static class Theme
    {
        public static bool Dark = true;
        public static Color Bg, Panel, Panel2, Line, Fg, Muted, Focus;

        static Color C(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
        }

        static Theme() { Load(); }

        public static void Load()
        {
            bool d = true;
            try
            {
                object v = Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", null);
                if (v is int) d = (int)v == 0;
            }
            catch (Exception) { }

            Set(d);
        }

        public static void Set(bool dark)
        {
            Dark = dark;
            if (Dark)
            {
                Bg = C(0x0E1012); Panel = C(0x15181B); Panel2 = C(0x1C2024); Line = C(0x272C32);
                Fg = C(0xECEFF2); Muted = C(0x8B95A0); Focus = C(0x7FA2FF);
            }
            else
            {
                Bg = C(0xF1F3F5); Panel = C(0xFFFFFF); Panel2 = C(0xF5F6F8); Line = C(0xDCE1E6);
                Fg = C(0x14181C); Muted = C(0x5C6670); Focus = C(0x1F5BFF);
            }
        }

        static Color[] fadeFrom = new Color[7], fadeTo = new Color[7];

        static Color[] Palette() { return new[] { Bg, Panel, Panel2, Line, Fg, Muted, Focus }; }

        // Mulai transisi halus ke tema lain; panggil Blend(0..1) tiap frame.
        public static void BeginFade(bool dark)
        {
            fadeFrom = Palette();
            Set(dark);
            fadeTo = Palette();
            Blend(0f);
        }

        public static void Blend(float t)
        {
            Color[] c = new Color[7];
            for (int i = 0; i < 7; i++) c[i] = Util.Mix(fadeFrom[i], fadeTo[i], t);
            Bg = c[0]; Panel = c[1]; Panel2 = c[2]; Line = c[3]; Fg = c[4]; Muted = c[5]; Focus = c[6];
        }

        public static Color Accent(Color cur)
        {
            double l = Util.Lum(cur);
            if (Dark) return l < 0.2 ? Util.Mix(cur, Color.White, 0.55) : cur;
            return l > 0.5 ? Util.Mix(cur, Color.Black, 0.5) : cur;
        }
    }

    static class Fonts
    {
        static readonly Dictionary<string, Font> cache = new Dictionary<string, Font>();
        static readonly string UiFamily = "Segoe UI";
        static readonly string SemiFamily = Exists("Segoe UI Semibold") ? "Segoe UI Semibold" : "Segoe UI";
        static readonly string MonoFamily = Exists("Cascadia Mono") ? "Cascadia Mono" : (Exists("Consolas") ? "Consolas" : "Courier New");

        static bool Exists(string name)
        {
            try
            {
                using (var f = new Font(name, 10f))
                    return string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        static Font Make(string fam, float px, FontStyle st)
        {
            string key = fam + "|" + px.ToString("0.##", CultureInfo.InvariantCulture) + "|" + (int)st;
            Font f;
            if (!cache.TryGetValue(key, out f))
            {
                f = new Font(fam, px, st, GraphicsUnit.Pixel);
                cache[key] = f;
            }
            return f;
        }

        public static Font Ui(float px) { return Make(UiFamily, px, FontStyle.Regular); }
        public static Font Semi(float px) { return Make(SemiFamily, px, FontStyle.Regular); }
        public static Font Bold(float px) { return Make(UiFamily, px, FontStyle.Bold); }
        public static Font Link(float px) { return Make(SemiFamily, px, FontStyle.Underline); }
        public static Font Mono(float px, bool bold = false) { return Make(MonoFamily, px, bold ? FontStyle.Bold : FontStyle.Regular); }
    }

    static class Gfx
    {
        static readonly Dictionary<int, StringFormat> fmts = new Dictionary<int, StringFormat>();

        static StringFormat Fmt(StringAlignment h, StringAlignment v, bool ellipsis)
        {
            int key = ((int)h << 4) | ((int)v << 2) | (ellipsis ? 1 : 0);
            StringFormat f;
            if (!fmts.TryGetValue(key, out f))
            {
                f = new StringFormat(StringFormat.GenericTypographic);
                f.Alignment = h;
                f.LineAlignment = v;
                f.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
                f.Trimming = ellipsis ? StringTrimming.EllipsisCharacter : StringTrimming.None;
                fmts[key] = f;
            }
            return f;
        }

        public static void Text(Graphics g, string s, Font f, Color c, RectangleF r,
            StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center, bool ellipsis = true)
        {
            using (var b = new SolidBrush(c))
                g.DrawString(s, f, b, r, Fmt(h, v, ellipsis));
        }

        public static float Width(Graphics g, string s, Font f)
        {
            return g.MeasureString(s, f, PointF.Empty, Fmt(StringAlignment.Near, StringAlignment.Near, false)).Width;
        }

        public static void FillRound(Graphics g, Color c, RectangleF r, float rad)
        {
            using (var p = Util.Round(r, rad))
            using (var b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        public static void StrokeRound(Graphics g, Color c, RectangleF r, float rad, float w = 1f)
        {
            using (var p = Util.Round(r, rad))
            using (var pen = new Pen(c, w))
                g.DrawPath(pen, p);
        }

        public static void Fill(Graphics g, Color c, RectangleF r)
        {
            using (var b = new SolidBrush(c))
                g.FillRectangle(b, r);
        }
    }

    static class Icons
    {
        // Pipet dengan ujung di (tipX, tipY), badan mengarah ke kanan atas.
        public static void Pipette(Graphics g, float tipX, float tipY, float scale, Color fill, Color line, float lineW)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(tipX, tipY);
            g.RotateTransform(45);
            g.ScaleTransform(scale, scale);
            using (var tube = new GraphicsPath())
            using (var collar = Util.Round(new RectangleF(-5f, -18.5f, 10f, 4.5f), 1.8f))
            using (var bulb = Util.Round(new RectangleF(-3.8f, -33f, 7.6f, 15.5f), 3.8f))
            using (var pen = new Pen(line, Math.Max(0.01f, lineW / scale)))
            using (var br = new SolidBrush(fill))
            using (var glass = new SolidBrush(fill))
            {
                pen.LineJoin = LineJoin.Round;
                tube.AddPolygon(new[] { new PointF(-0.8f, -0.6f), new PointF(0.8f, -0.6f),
                    new PointF(2.8f, -14f), new PointF(-2.8f, -14f) });
                g.FillPath(glass, tube);
                g.FillPath(br, bulb);
                g.FillPath(br, collar);
                g.DrawPath(pen, tube);
                g.DrawPath(pen, bulb);
                g.DrawPath(pen, collar);
                // cairan di ujung tabung
                using (var liq = new SolidBrush(line))
                    g.FillPolygon(liq, new[] { new PointF(-0.8f, -0.6f), new PointF(0.8f, -0.6f),
                        new PointF(1.5f, -5.5f), new PointF(-1.5f, -5.5f) });
            }
            g.Restore(st);
        }

        public static void Pin(Graphics g, RectangleF r, Color c, bool filled)
        {
            float s = Math.Min(r.Width, r.Height) / 24f;
            GraphicsState st = g.Save();
            g.TranslateTransform(r.X + (r.Width - 24 * s) / 2, r.Y + (r.Height - 24 * s) / 2);
            g.ScaleTransform(s, s);
            var pts = new[]
            {
                new PointF(8, 2), new PointF(16, 2), new PointF(15, 6), new PointF(15, 11), new PointF(19, 15),
                new PointF(19, 17), new PointF(5, 17), new PointF(5, 15), new PointF(9, 11), new PointF(9, 6)
            };
            using (var pen = new Pen(c, 2f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                if (filled)
                    using (var b = new SolidBrush(c)) g.FillPolygon(b, pts);
                g.DrawPolygon(pen, pts);
                g.DrawLine(pen, 12, 17, 12, 22);
            }
            g.Restore(st);
        }
    }

    static class Native
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        public static void DarkTitleBar(IntPtr hwnd, bool dark)
        {
            try
            {
                int v = dark ? 1 : 0;
                if (DwmSetWindowAttribute(hwnd, 20, ref v, 4) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref v, 4);
            }
            catch (Exception) { }
        }

        public static void ScrollbarTheme(IntPtr hwnd, bool dark)
        {
            try { SetWindowTheme(hwnd, dark ? "DarkMode_Explorer" : "Explorer", null); }
            catch (Exception) { }
        }

        public static void DarkScrollbars(IntPtr hwnd)
        {
            try { SetWindowTheme(hwnd, "DarkMode_Explorer", null); }
            catch (Exception) { }
        }
    }

    static class Store
    {
        public static Color Current = Color.FromArgb(0x3E, 0x7C, 0x6B);
        public static List<string> History = new List<string>();
        public static string ThemePref, LangPref;
        static bool loaded;

        static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PipetWarna"); }
        }

        static string FilePath
        {
            get { return Path.Combine(Dir, "data.txt"); }
        }

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    Color c;
                    if (line.StartsWith("current=", StringComparison.Ordinal))
                    {
                        if (Util.TryParseHex(line.Substring(8), out c)) Current = c;
                    }
                    else if (line.StartsWith("lang=", StringComparison.Ordinal))
                    {
                        LangPref = line.Substring(5).Trim();
                    }
                    else if (line.StartsWith("theme=", StringComparison.Ordinal))
                    {
                        ThemePref = line.Substring(6).Trim();
                    }
                    else if (line.StartsWith("h=", StringComparison.Ordinal))
                    {
                        if (Util.TryParseHex(line.Substring(2), out c))
                        {
                            string hx = Util.Hex(c);
                            if (!History.Contains(hx)) History.Add(hx);
                        }
                    }
                }
                if (History.Count > 60) History.RemoveRange(60, History.Count - 60);
            }
            catch (Exception) { }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var lines = new List<string> { "current=" + Util.Hex(Current) };
                if (ThemePref != null) lines.Add("theme=" + ThemePref);
                if (LangPref != null) lines.Add("lang=" + LangPref);
                lines.AddRange(History.Select(h => "h=" + h));
                File.WriteAllLines(FilePath, lines);
            }
            catch (Exception) { }
        }
    }
}
