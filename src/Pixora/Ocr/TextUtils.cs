using System.Linq;
using System.Text;

namespace Pixora.Ocr
{
    internal static class TextUtils
    {
        public static bool IsRtlChar(char c) =>
            (c >= '\u0590' && c <= '\u08FF') || (c >= '\uFB1D' && c <= '\uFDFF') || (c >= '\uFE70' && c <= '\uFEFF');

        private static bool IsLatin(char c) => c <= '\u024F';

        public static bool IsRtl(string text)
        {
            int rtl = 0, ltr = 0;
            foreach (var c in text.Where(char.IsLetter))
            {
                if (IsRtlChar(c)) rtl++;
                else ltr++;
            }
            return rtl > 0 && rtl >= ltr;
        }

        /// <summary>Share of letters outside the Latin script (Persian, Cyrillic, CJK...).</summary>
        public static double NonLatinRatio(string text)
        {
            var letters = text.Count(char.IsLetter);
            return letters == 0 ? 0 : (double)text.Count(c => char.IsLetter(c) && !IsLatin(c)) / letters;
        }

        /// <summary>Replaces Arabic code points OCR often returns with their Persian forms.</summary>
        public static string NormalizePersian(string text)
        {
            var result = new StringBuilder(text.Length);
            foreach (var c in text)
            {
                if (c == '\u064A' || c == '\u0649') result.Append('\u06CC');
                else if (c == '\u0643') result.Append('\u06A9');
                else if (c >= '\u0660' && c <= '\u0669') result.Append((char)(c - '\u0660' + '\u06F0'));
                else result.Append(c);
            }
            return result.ToString();
        }

        public static bool IsCjk(char c) =>
            (c >= '\u3040' && c <= '\u30FF') || (c >= '\u3400' && c <= '\u9FFF') || (c >= '\uF900' && c <= '\uFAFF');
    }
}
