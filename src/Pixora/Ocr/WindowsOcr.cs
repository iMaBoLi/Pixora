using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Rect = System.Windows.Rect;

namespace Pixora.Ocr
{
    /// <summary>The recognizer built into Windows 10/11: offline, fast and strong on Latin text.</summary>
    internal static class WindowsOcr
    {
        private const int Overlap = 200;

        private static OcrEngine CreateEngine()
        {
            var english = OcrEngine.AvailableRecognizerLanguages
                .FirstOrDefault(l => l.LanguageTag.StartsWith("en", StringComparison.OrdinalIgnoreCase));
            return english != null
                ? OcrEngine.TryCreateFromLanguage(english)
                : OcrEngine.TryCreateFromUserProfileLanguages();
        }

        public static bool IsAvailable
        {
            get
            {
                try { return CreateEngine() != null; }
                catch (Exception error) { Core.Log.Error("windows ocr", error); return false; }
            }
        }

        /// <summary>
        /// Reads the area in overlapping tiles, each enlarged, so small text keeps enough pixels
        /// while staying under the engine's size limit.
        /// </summary>
        public static async Task<List<OcrLine>> RecognizeAsync(Bitmap image, Rectangle area, double zoom)
        {
            var engine = CreateEngine();
            if (engine == null) return new List<OcrLine>();

            var limit = (int)OcrEngine.MaxImageDimension;
            var tile = Math.Max(Overlap * 2, (int)(limit / zoom));
            var words = new List<OcrWord>();

            foreach (var top in Starts(area.Height, tile))
            foreach (var left in Starts(area.Width, tile))
            {
                var part = new Rectangle(area.X + left, area.Y + top,
                    Math.Min(tile, area.Width - left), Math.Min(tile, area.Height - top));
                using (var scaled = Imaging.Scale(image, part, zoom))
                using (var software = SoftwareBitmap.CreateCopyFromBuffer(
                    Imaging.Pixels(scaled).AsBuffer(), BitmapPixelFormat.Bgra8, scaled.Width, scaled.Height))
                {
                    var result = await engine.RecognizeAsync(software);
                    foreach (var word in result.Lines.SelectMany(l => l.Words))
                    {
                        var r = word.BoundingRect;
                        var box = new Rect(part.X + r.X / zoom, part.Y + r.Y / zoom, r.Width / zoom, r.Height / zoom);
                        // A word touching an inner tile edge is cut off; the neighbor tile has it whole.
                        if ((left > 0 && box.Left <= part.Left + 2) || (top > 0 && box.Top <= part.Top + 2) ||
                            (part.Right < area.Right && box.Right >= part.Right - 2) ||
                            (part.Bottom < area.Bottom && box.Bottom >= part.Bottom - 2)) continue;
                        if (words.Any(w => Covers(w.Box, box))) continue;
                        words.Add(new OcrWord { Text = word.Text, Box = box, Confidence = 85 });
                    }
                }
            }
            return Layout.GroupWords(words);
        }

        private static IEnumerable<int> Starts(int length, int tile)
        {
            for (var start = 0; ; start += tile - Overlap)
            {
                yield return start;
                if (start + tile >= length) yield break;
            }
        }

        private static bool Covers(Rect a, Rect b)
        {
            var shared = Rect.Intersect(a, b);
            return !shared.IsEmpty && shared.Width * shared.Height > 0.5 * Math.Min(a.Width * a.Height, b.Width * b.Height);
        }
    }
}
