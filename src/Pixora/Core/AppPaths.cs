using System;
using System.IO;

namespace Pixora.Core
{
    internal static class AppPaths
    {
        public static readonly string UserData = Ensure(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pixora"));

        // Tesseract only reads ASCII paths reliably, so models live under ProgramData,
        // not in the user profile (whose folder name may be Persian).
        public static readonly string Models = Ensure(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Pixora", "tessdata"));

        public static string SettingsFile => Path.Combine(UserData, "settings.json");
        public static string HistoryFile => Path.Combine(UserData, "history.json");
        public static string LogFile => Path.Combine(UserData, "log.txt");
        public static string ExecutablePath => System.Reflection.Assembly.GetExecutingAssembly().Location;

        private static string Ensure(string path)
        {
            Directory.CreateDirectory(path);
            return path;
        }
    }
}
