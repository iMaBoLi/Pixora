using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Pixora.Ocr
{
    /// <summary>Image preparation: screen text is small, so it is enlarged before recognition.</summary>
    internal static class Imaging
    {
        public static Bitmap Scale(Bitmap source, Rectangle area, double factor)
        {
            var width = Math.Max(1, (int)Math.Round(area.Width * factor));
            var height = Math.Max(1, (int)Math.Round(area.Height * factor));
            var result = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(result))
            using (var attributes = new ImageAttributes())
            {
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.DrawImage(source, new Rectangle(0, 0, width, height),
                    area.X, area.Y, area.Width, area.Height, GraphicsUnit.Pixel, attributes);
            }
            return result;
        }

        public static byte[] Pixels(Bitmap bitmap)
        {
            var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var bytes = new byte[data.Stride * data.Height];
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                return bytes;
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        /// <summary>Share of dark pixels, used to detect dark themes.</summary>
        public static double DarkRatio(byte[] bgra)
        {
            long dark = 0, total = 0;
            for (var i = 0; i + 3 < bgra.Length; i += 4 * 7)
            {
                if (bgra[i] * 29 + bgra[i + 1] * 150 + bgra[i + 2] * 77 < 110 * 256) dark++;
                total++;
            }
            return total == 0 ? 0 : (double)dark / total;
        }

        /// <summary>Grayscale BMP bytes for Tesseract, optionally inverted (light text on dark).</summary>
        public static byte[] GrayBmp(byte[] bgra, int width, int height, bool invert)
        {
            var stride = (width + 3) & ~3;
            var header = 14 + 40 + 1024;
            using (var stream = new MemoryStream(header + stride * height))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((ushort)0x4D42);
                writer.Write(header + stride * height);
                writer.Write(0);
                writer.Write(header);
                writer.Write(40);
                writer.Write(width);
                writer.Write(height);
                writer.Write((ushort)1);
                writer.Write((ushort)8);
                writer.Write(0);
                writer.Write(stride * height);
                writer.Write(11811); // 300 dpi
                writer.Write(11811);
                writer.Write(256);
                writer.Write(0);
                for (var i = 0; i < 256; i++) writer.Write(i * 0x010101);

                var row = new byte[stride];
                for (var y = height - 1; y >= 0; y--)
                {
                    var offset = y * width * 4;
                    for (var x = 0; x < width; x++, offset += 4)
                    {
                        var gray = (bgra[offset] * 29 + bgra[offset + 1] * 150 + bgra[offset + 2] * 77) >> 8;
                        row[x] = (byte)(invert ? 255 - gray : gray);
                    }
                    writer.Write(row);
                }
                return stream.ToArray();
            }
        }
    }
}
