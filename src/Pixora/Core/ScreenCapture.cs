using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace Pixora.Core
{
    internal sealed class Capture : IDisposable
    {
        public Bitmap Image { get; set; }
        public Rectangle Bounds { get; set; } // physical screen pixels

        public void Dispose() => Image?.Dispose();
    }

    internal static class ScreenCapture
    {
        public static int ScreenIndexAtCursor()
        {
            var current = Forms.Screen.FromPoint(Forms.Cursor.Position);
            return Math.Max(0, Array.IndexOf(Forms.Screen.AllScreens, current));
        }

        public static Capture Grab(int screenIndex)
        {
            var screens = Forms.Screen.AllScreens;
            var bounds = screens[screenIndex % screens.Length].Bounds;
            var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
                graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
            return new Capture { Image = bitmap, Bounds = bounds };
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);

        public static BitmapSource ToSource(Bitmap bitmap)
        {
            var handle = bitmap.GetHbitmap();
            try
            {
                var source = Imaging.CreateBitmapSourceFromHBitmap(
                    handle, IntPtr.Zero, System.Windows.Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            finally
            {
                DeleteObject(handle);
            }
        }
    }
}
