using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Pixora.Ocr
{
    /// <summary>One recognized word. Coordinates are pixels of the captured image.</summary>
    internal sealed class OcrWord
    {
        public string Text;
        public Rect Box;
        public float Confidence; // 0..100
        public bool SpaceBefore = true;
    }

    /// <summary>Words of one visual line, in logical reading order.</summary>
    internal sealed class OcrLine
    {
        public List<OcrWord> Words = new List<OcrWord>();
        public bool ParagraphStart;

        public Rect Box => Words.Aggregate(Rect.Empty, (box, word) => Rect.Union(box, word.Box));
        public bool IsRtl => TextUtils.IsRtl(string.Concat(Words.Select(w => w.Text)));
        public float Confidence => Words.Count == 0 ? 0 : Words.Average(w => w.Confidence);
    }
}
