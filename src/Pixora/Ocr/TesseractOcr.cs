using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Tesseract;
using Rect = System.Windows.Rect;

namespace Pixora.Ocr
{
    /// <summary>Tesseract LSTM recognizer for Persian and the other downloadable models.</summary>
    internal static class TesseractOcr
    {
        private const double MaxPixels = 24e6;
        private static readonly object Gate = new object();
        private static TesseractEngine engine;
        private static string loaded;
        private static System.Threading.Timer idle;

        public static List<OcrLine> Recognize(Bitmap image, Rectangle area, double zoom, string languages, bool sparse)
        {
            zoom = Math.Max(1, Math.Min(zoom, Math.Sqrt(MaxPixels / ((double)area.Width * area.Height))));
            using (var scaled = Imaging.Scale(image, area, zoom))
            {
                var pixels = Imaging.Pixels(scaled);
                var dark = Imaging.DarkRatio(pixels);
                var lines = new List<OcrLine>();

                // Mixed light and dark regions need one pass for each text polarity.
                if (dark <= 0.9) lines = Read(Imaging.GrayBmp(pixels, scaled.Width, scaled.Height, false), area, zoom, languages, sparse);
                if (dark > 0.1)
                {
                    var inverted = Read(Imaging.GrayBmp(pixels, scaled.Width, scaled.Height, true), area, zoom, languages, sparse);
                    foreach (var line in inverted)
                    {
                        var clashes = lines.Where(l => Overlaps(l.Box, line.Box)).ToList();
                        if (clashes.Count > 0 && clashes.Average(l => l.Confidence) >= line.Confidence) continue;
                        foreach (var clash in clashes) lines.Remove(clash);
                        lines.Add(line);
                    }
                }
                return lines;
            }
        }

        private static bool Overlaps(Rect a, Rect b)
        {
            var shared = Rect.Intersect(a, b);
            return !shared.IsEmpty && shared.Width * shared.Height > 0.4 * Math.Min(a.Width * a.Height, b.Width * b.Height);
        }

        private static List<OcrLine> Read(byte[] bmp, Rectangle area, double zoom, string languages, bool sparse)
        {
            var lines = new List<OcrLine>();
            lock (Gate)
            {
                idle?.Dispose();
                if (engine == null || loaded != languages)
                {
                    engine?.Dispose();
                    engine = null;
                    engine = new TesseractEngine(Core.AppPaths.Models, languages, EngineMode.LstmOnly);
                    engine.SetVariable("preserve_interword_spaces", "1");
                    loaded = languages;
                }

                using (var pix = Pix.LoadFromMemory(bmp))
                using (var page = engine.Process(pix, sparse ? PageSegMode.SparseText : PageSegMode.Auto))
                using (var iterator = page.GetIterator())
                {
                    iterator.Begin();
                    OcrLine line = null;
                    do
                    {
                        if (line == null || iterator.IsAtBeginningOf(PageIteratorLevel.TextLine))
                            lines.Add(line = new OcrLine());
                        var text = iterator.GetText(PageIteratorLevel.Word)?.Trim();
                        var confidence = iterator.GetConfidence(PageIteratorLevel.Word);
                        if (string.IsNullOrEmpty(text) || confidence < 30 ||
                            !iterator.TryGetBoundingBox(PageIteratorLevel.Word, out var r)) continue;
                        // Lone symbols with low confidence are usually icons and borders.
                        if (text.Length == 1 && !char.IsLetterOrDigit(text[0]) && confidence < 70) continue;
                        line.Words.Add(new OcrWord
                        {
                            Text = text,
                            Confidence = confidence,
                            Box = new Rect(area.X + r.X1 / zoom, area.Y + r.Y1 / zoom, r.Width / zoom, r.Height / zoom),
                        });
                    } while (iterator.Next(PageIteratorLevel.Word));
                }

                // The model uses a lot of memory, so it is released shortly after the last scan.
                idle = new System.Threading.Timer(_ => Release(), null, 60000, System.Threading.Timeout.Infinite);
            }
            lines.RemoveAll(l => l.Words.Count == 0);
            return lines;
        }

        public static void Release()
        {
            lock (Gate)
            {
                if (engine == null) return;
                engine.Dispose();
                engine = null;
            }
            Core.NativeMethods.TrimMemory();
        }
    }
}
