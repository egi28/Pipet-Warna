using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;

namespace PipetWarna
{
    // Menyimpan riwayat warna sebagai palet JPG 800 x 800 piksel.
    static class Exporter
    {
        public const int Size = 800;

        public static Bitmap Render(IList<string> hexes)
        {
            var bmp = new Bitmap(Size, Size, PixelFormat.Format24bppRgb);
            bmp.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                Color bg = Color.FromArgb(244, 245, 247), fg = Color.FromArgb(20, 24, 28), muted = Color.FromArgb(110, 120, 130);
                g.Clear(bg);

                Gfx.Text(g, "Pipet Warna", Fonts.Bold(40), fg, new RectangleF(40, 30, 720, 54),
                    StringAlignment.Near, StringAlignment.Center, false);
                Gfx.Text(g, "Palet warna · " + hexes.Count + " warna", Fonts.Ui(20), muted,
                    new RectangleF(40, 84, 720, 28), StringAlignment.Near, StringAlignment.Center, false);

                int n = hexes.Count;
                int cols = n <= 1 ? 1 : n <= 4 ? 2 : n <= 9 ? 3 : n <= 16 ? 4 : n <= 25 ? 5 : n <= 36 ? 6 : n <= 49 ? 7 : 8;
                int rows = (n + cols - 1) / cols;
                const float gap = 14f, ax = 40f, ay = 128f, aw = 720f, ah = 618f;
                float cw = (aw - gap * (cols - 1)) / cols;
                float ch = Math.Min((ah - gap * (rows - 1)) / rows, cw);
                float gridH = rows * ch + (rows - 1) * gap;
                float oy = ay + (ah - gridH) / 2f;
                float fs = Math.Max(11f, Math.Min(24f, cw / 6.5f));

                for (int i = 0; i < n; i++)
                {
                    Color c;
                    if (!Util.TryParseHex(hexes[i], out c)) continue;
                    int r = i / cols, k = i % cols;
                    var rect = new RectangleF(ax + k * (cw + gap), oy + r * (ch + gap), cw, ch);
                    Gfx.FillRound(g, c, rect, 16);
                    Gfx.StrokeRound(g, Color.FromArgb(40, 0, 0, 0), rect, 16, 1f);
                    Gfx.Text(g, Util.Hex(c), Fonts.Mono(fs, true), Util.InkOn(c),
                        new RectangleF(rect.X + 12, rect.Bottom - fs - 20, rect.Width - 16, fs + 12),
                        StringAlignment.Near, StringAlignment.Center, false);
                }

                Gfx.Text(g, "Created by Egi Yudistia Amanda", Fonts.Ui(15), muted,
                    new RectangleF(0, 760, Size, 30), StringAlignment.Center, StringAlignment.Center, false);
            }
            return bmp;
        }

        public static void SaveJpg(Bitmap bmp, string path)
        {
            ImageCodecInfo enc = ImageCodecInfo.GetImageEncoders().First(e => e.MimeType == "image/jpeg");
            using (var ep = new EncoderParameters(1))
            {
                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L);
                bmp.Save(path, enc, ep);
            }
        }
    }
}
