using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace Pixora.Core
{
    internal static class ClipboardHelper
    {
        /// <summary>Copies text, retrying while another program holds the clipboard.</summary>
        public static bool SetText(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (var attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    Clipboard.SetDataObject(text, true);
                    History.Add(text);
                    return true;
                }
                catch (ExternalException error)
                {
                    if (attempt == 9) Log.Error("clipboard", error);
                    Thread.Sleep(40);
                }
            }
            return false;
        }
    }
}
