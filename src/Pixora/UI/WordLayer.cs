using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Pixora.Ocr;

namespace Pixora.UI
{
    /// <summary>Draws the recognized words over the frozen screen, in image pixel coordinates.</summary>
    public sealed class WordLayer : FrameworkElement
    {
        private static readonly Brush Found = Frozen(Color.FromArgb(0x22, 0x3D, 0x7B, 0xFF));
        private static readonly Brush Marker = Frozen(Color.FromArgb(0x73, 0xFF, 0xE1, 0x4D));
        private static readonly Brush Underline = Frozen(Color.FromRgb(0xFF, 0xB8, 0x00));
        private static readonly Pen Outline = new Pen(Frozen(Color.FromArgb(0xB0, 0x3D, 0x7B, 0xFF)), 1);

        internal List<OcrLine> Lines = new List<OcrLine>();
        internal HashSet<OcrWord> Selected = new HashSet<OcrWord>();

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        protected override void OnRender(DrawingContext drawing)
        {
            foreach (var line in Lines)
            {
                Rect previous = Rect.Empty;
                foreach (var word in line.Words)
                {
                    var box = word.Box;
                    box.Inflate(1.5, 1.5);
                    if (!Selected.Contains(word))
                    {
                        drawing.DrawRoundedRectangle(Found, Outline, box, 3, 3);
                        previous = Rect.Empty;
                        continue;
                    }
                    // Fill the space between selected neighbors, like a highlighter stroke.
                    if (!previous.IsEmpty)
                    {
                        var left = System.Math.Min(previous.Right, box.Right);
                        var right = System.Math.Max(previous.Left, box.Left);
                        if (right > left) drawing.DrawRectangle(Marker, null, new Rect(left, box.Top, right - left, box.Height));
                    }
                    drawing.DrawRectangle(Marker, null, box);
                    drawing.DrawRectangle(Underline, null, new Rect(box.Left, box.Bottom - 2, box.Width, 2));
                    previous = box;
                }
            }
        }
    }
}
