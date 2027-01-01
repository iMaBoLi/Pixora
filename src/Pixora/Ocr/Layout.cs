using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Pixora.Ocr
{
    /// <summary>Turns loose words and lines into reading order, and back into text.</summary>
    internal static class Layout
    {
        /// <summary>Groups left-to-right words into lines, splitting at column-sized gaps.</summary>
        public static List<OcrLine> GroupWords(IEnumerable<OcrWord> words)
        {
            var lines = new List<OcrLine>();
            foreach (var word in words.OrderBy(w => w.Box.X))
            {
                var line = lines.FirstOrDefault(l =>
                {
                    var last = l.Words[l.Words.Count - 1].Box;
                    var overlap = Math.Min(last.Bottom, word.Box.Bottom) - Math.Max(last.Top, word.Box.Top);
                    var height = Math.Max(last.Height, word.Box.Height);
                    return overlap > 0.5 * Math.Min(last.Height, word.Box.Height) && word.Box.Left - last.Right < 1.6 * height;
                });
                if (line == null) lines.Add(line = new OcrLine());
                line.Words.Add(word);
            }
            return lines;
        }

        /// <summary>Orders lines by a recursive XY cut so columns and side panels are not interleaved.</summary>
        public static List<OcrLine> Order(List<OcrLine> lines)
        {
            var result = new List<OcrLine>();
            if (lines.Count == 0) return result;
            var heights = lines.Select(l => l.Box.Height).OrderBy(h => h).ToList();
            var median = heights[heights.Count / 2];
            foreach (var line in lines) line.ParagraphStart = false;
            Cut(lines, median, result, 0);
            return result;
        }

        private static void Cut(List<OcrLine> lines, double height, List<OcrLine> output, int depth)
        {
            if (lines.Count > 1 && depth < 32)
            {
                // Large horizontal gaps first (sections), then column gutters, then paragraph gaps.
                if (TrySplit(lines, false, height * 2.0, out var parts) ||
                    TrySplit(lines, true, height * 1.2, out parts) ||
                    TrySplit(lines, false, height * 0.75, out parts))
                {
                    var horizontal = parts[0][0].Box.Bottom <= parts[1].Min(l => l.Box.Top);
                    if (!horizontal && lines.Count(l => l.IsRtl) * 2 > lines.Count) parts.Reverse();
                    foreach (var part in parts)
                    {
                        var start = output.Count;
                        Cut(part, height, output, depth + 1);
                        if (start > 0 && output.Count > start) output[start].ParagraphStart = true;
                    }
                    return;
                }
            }

            var rows = new List<List<OcrLine>>();
            foreach (var line in lines.OrderBy(l => l.Box.Top + l.Box.Height / 2))
            {
                var center = line.Box.Top + line.Box.Height / 2;
                var row = rows.LastOrDefault();
                if (row != null && Math.Abs(row[0].Box.Top + row[0].Box.Height / 2 - center) < height * 0.6) row.Add(line);
                else rows.Add(new List<OcrLine> { line });
            }
            foreach (var row in rows)
            {
                var rtl = row.Count(l => l.IsRtl) * 2 > row.Count;
                output.AddRange(rtl ? row.OrderByDescending(l => l.Box.Right) : row.OrderBy(l => l.Box.Left));
            }
        }

        private static bool TrySplit(List<OcrLine> lines, bool columns, double minimumGap, out List<List<OcrLine>> parts)
        {
            parts = new List<List<OcrLine>>();
            var end = double.MinValue;
            foreach (var line in lines.OrderBy(l => columns ? l.Box.Left : l.Box.Top))
            {
                Rect box = line.Box;
                var from = columns ? box.Left : box.Top;
                if (parts.Count == 0 || from - end > minimumGap) parts.Add(new List<OcrLine>());
                parts[parts.Count - 1].Add(line);
                end = Math.Max(end, columns ? box.Right : box.Bottom);
            }
            return parts.Count > 1;
        }

        /// <summary>Builds the clipboard text for the chosen words, keeping lines and paragraphs.</summary>
        public static string ToText(IEnumerable<OcrLine> lines, Func<OcrWord, bool> include, bool joinLines)
        {
            var output = new System.Text.StringBuilder();
            OcrLine previous = null;
            var pendingParagraph = false;
            foreach (var line in lines)
            {
                pendingParagraph |= line.ParagraphStart;
                var words = line.Words.Where(include).ToList();
                if (words.Count == 0) continue;

                if (previous != null)
                {
                    var sameRow = Math.Abs(previous.Box.Top - line.Box.Top) < line.Box.Height * 0.5;
                    if (joinLines) output.Append(' ');
                    else if (sameRow) output.Append('\t');
                    else output.Append(pendingParagraph ? "\r\n\r\n" : "\r\n");
                }

                for (var i = 0; i < words.Count; i++)
                {
                    var text = words[i].Text;
                    var cjk = i > 0 && TextUtils.IsCjk(text[0]) && TextUtils.IsCjk(words[i - 1].Text[words[i - 1].Text.Length - 1]);
                    if (i > 0 && words[i].SpaceBefore && !cjk) output.Append(' ');
                    output.Append(text);
                }
                previous = line;
                pendingParagraph = false;
            }
            return output.ToString();
        }
    }
}
