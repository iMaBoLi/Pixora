using System;
using System.Windows;
using Microsoft.Win32;
using Pixora.Core;

namespace Pixora.UI
{
    internal static class ThemeManager
    {
        public static void Apply()
        {
            var theme = Settings.Current.Theme;
            if (theme != "dark" && theme != "light") theme = SystemUsesLight() ? "light" : "dark";
            var name = theme == "light" ? "Light" : "Dark";
            Application.Current.Resources.MergedDictionaries[0] = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/UI/Themes/{name}.xaml"),
            };
        }

        private static bool SystemUsesLight()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return key?.GetValue("AppsUseLightTheme") is int value && value == 1;
        }
    }
}
