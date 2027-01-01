using System;
using Microsoft.Win32;

namespace Pixora.Core
{
    /// <summary>Start with Windows through the current user's Run key (no admin rights needed).</summary>
    internal static class StartupManager
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Pixora";

        public static bool IsEnabled
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key?.GetValue(ValueName) != null;
            }
        }

        public static void Set(bool enabled)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (enabled) key.SetValue(ValueName, $"\"{AppPaths.ExecutablePath}\" --tray");
                    else key.DeleteValue(ValueName, false);
                }
            }
            catch (Exception error)
            {
                Log.Error("startup", error);
            }
        }
    }
}
