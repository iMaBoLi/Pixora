using System;
using System.Collections.Generic;

namespace Pixora.Core
{
    public sealed class Settings
    {
        public uint ScanModifiers { get; set; } = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;
        public uint ScanKey { get; set; } = 0x58; // X
        public uint QuickModifiers { get; set; } = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT;
        public uint QuickKey { get; set; } = 0x58; // X

        public bool ShowFloatingButton { get; set; } = true;
        public double FloatingLeft { get; set; } = -1;
        public double FloatingTop { get; set; } = -1;

        public string Theme { get; set; } = "system"; // system | dark | light
        public List<string> Languages { get; set; }
        public bool NormalizePersian { get; set; } = true;
        public bool CloseAfterCopy { get; set; } = true;
        public bool JoinLines { get; set; }
        public bool KeepHistory { get; set; } = true;
        public bool FirstRunDone { get; set; }

        private static Settings current;

        public static Settings Current
        {
            get
            {
                if (current == null)
                {
                    current = JsonStore.Load<Settings>(AppPaths.SettingsFile);
                    // Set here and not in the initializer: the serializer would append to a default list.
                    if (current.Languages == null) current.Languages = new List<string> { "fas", "eng" };
                }
                return current;
            }
        }

        public static event Action Changed;

        public void Save()
        {
            JsonStore.Save(AppPaths.SettingsFile, this);
            Changed?.Invoke();
        }
    }
}
