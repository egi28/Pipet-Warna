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

        // Gambar datar penuh satu warna, tanpa teks.
        public static Bitmap RenderFlat(Color c)
        {
            var bmp = new Bitmap(Size, Size, PixelFormat.Format24bppRgb);
            bmp.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(bmp))
                g.Clear(Color.FromArgb(c.R, c.G, c.B));
            return bmp;
        }

        public static void SaveJpg(Bitmap bmp, string path)
        {
            ImageCodecInfo enc = ImageCodecInfo.GetImageEncoders().First(e => e.MimeType == "image/jpeg");
            using (var ep = new EncoderParameters(1))
            {
                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 100L);
                bmp.Save(path, enc, ep);
            }
        }
    }
}
