using System;
using System.IO;

namespace Pixora.Core
{
    /// <summary>Error log. Recognized text is never written here.</summary>
    internal static class Log
    {
        private static readonly object Gate = new object();

        public static void Error(string context, Exception error)
        {
            try
            {
                lock (Gate)
                {
                    var file = new FileInfo(AppPaths.LogFile);
                    if (file.Exists && file.Length > 256 * 1024) file.Delete();
                    File.AppendAllText(AppPaths.LogFile, $"{DateTime.Now:u} {context}: {error}{Environment.NewLine}");
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
