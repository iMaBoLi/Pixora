using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using Pixora.Core;

namespace Pixora.Ocr
{
    internal sealed class OcrResult
    {
        public List<OcrLine> Lines = new List<OcrLine>();
        public string Warning;
    }

    /// <summary>Combines the Windows recognizer (fast, Latin) with Tesseract (Persian and others).</summary>
    internal static class OcrService
    {
        public static string ActiveLanguages()
        {
            var installed = ModelManager.Installed();
            return string.Join("+", Settings.Current.Languages.Where(installed.Contains));
        }

        /// <param name="preview">Receives the fast Windows result while the deeper pass still runs.</param>
        /// <param name="detailed">True for a user-drawn region, which is read at a higher zoom.</param>
        public static async Task<OcrResult> RecognizeAsync(
            Bitmap image, Rectangle area, bool detailed, Action<List<OcrLine>> preview)
        {
            var result = new OcrResult();
            var fast = new List<OcrLine>();
            // The UI keeps drawing the captured image, so recognition works on its own copy.
            using (var copy = (Bitmap)image.Clone(new Rectangle(0, 0, image.Width, image.Height), image.PixelFormat))
            {
                try
                {
                    fast = await Task.Run(() => WindowsOcr.RecognizeAsync(copy, area, detailed ? 3.5 : 2.0));
                }
                catch (Exception error)
                {
                    Log.Error("windows ocr", error);
                }

                var languages = ActiveLanguages();
                if (languages.Length == 0)
                {
                    result.Warning = "برای خواندن فارسی، مدل آن را از بخش «زبان‌ها» دانلود کنید.";
                    result.Lines = Finish(fast);
                    return result;
                }

                preview?.Invoke(Finish(Copy(fast)));
                try
                {
                    var deep = await Task.Run(() =>
                        TesseractOcr.Recognize(copy, area, detailed ? 4.0 : 2.5, languages, !detailed));
                    result.Lines = Finish(Merge(fast, deep));
                }
                catch (Exception error)
                {
                    Log.Error("tesseract", error);
                    result.Warning = "موتور فارسی اجرا نشد. مدل را دوباره دانلود کنید و نصب بودن Visual C++ 2019 را بررسی کنید.";
                    result.Lines = Finish(fast);
                }
            }
            return result;
        }

        private static List<OcrLine> Copy(List<OcrLine> lines) => lines.Select(l => new OcrLine
        {
            Words = l.Words.Select(w => new OcrWord { Text = w.Text, Box = w.Box, Confidence = w.Confidence }).ToList(),
        }).ToList();

        private static List<OcrLine> Merge(List<OcrLine> windows, List<OcrLine> tesseract)
        {
            if (windows.Count == 0) return tesseract;
            var words = windows.SelectMany(l => l.Words).ToList();
            var extra = new List<OcrLine>();

            foreach (var line in tesseract)
            {
                var box = line.Box;
                var inside = words.Where(w => box.Contains(new System.Windows.Point(
                    w.Box.X + w.Box.Width / 2, w.Box.Y + w.Box.Height / 2))).ToList();
                var text = string.Concat(line.Words.Select(w => w.Text));

                // Windows reads Persian as Latin noise, so Tesseract wins on non-Latin lines.
                if (TextUtils.NonLatinRatio(text) > 0.4 && line.Confidence > 45)
                {
                    foreach (var word in inside) words.Remove(word);
                    extra.Add(line);
                }
                else if (inside.Count == 0 && line.Confidence > 60)
                {
                    extra.Add(line);
                }
            }
            return Layout.GroupWords(words).Concat(extra).ToList();
        }

        private static List<OcrLine> Finish(List<OcrLine> lines)
        {
            if (Settings.Current.NormalizePersian && Settings.Current.Languages.Contains("fas"))
                foreach (var word in lines.SelectMany(l => l.Words))
                    word.Text = TextUtils.NormalizePersian(word.Text);
            return Layout.Order(lines);
        }
    }
}
