using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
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

        public static void SaveJpg(Bitmap bmp, Stream stream)
        {
            ImageCodecInfo enc = ImageCodecInfo.GetImageEncoders().First(e => e.MimeType == "image/jpeg");
            using (var ep = new EncoderParameters(1))
            {
                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 100L);
                bmp.Save(stream, enc, ep);
            }
        }

        // Semua warna riwayat -> satu ZIP berisi JPG 800x800 per warna.
        public static void SaveZip(IList<string> hexes, string path)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                int i = 0;
                foreach (string h in hexes)
                {
                    Color c;
                    if (!Util.TryParseHex(h, out c)) continue;
                    i++;
                    using (Bitmap bmp = RenderFlat(c))
                    using (var ms = new MemoryStream())
                    {
                        SaveJpg(bmp, ms);
                        ms.Position = 0;
                        ZipArchiveEntry en = zip.CreateEntry(i.ToString("00") + "-" + Util.Hex(c).Substring(1) + ".jpg",
                            CompressionLevel.Fastest);
                        using (Stream es = en.Open()) ms.CopyTo(es);
                    }
                }
            }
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
