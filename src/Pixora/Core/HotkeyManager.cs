using System;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Interop;

namespace Pixora.Core
{
    internal sealed class HotkeyManager : IDisposable
    {
        private readonly HwndSource source;
        private readonly Dictionary<int, Action> actions = new Dictionary<int, Action>();

        public HotkeyManager()
        {
            var parameters = new HwndSourceParameters("PixoraHotkeys") { Width = 0, Height = 0, WindowStyle = 0 };
            source = new HwndSource(parameters);
            source.AddHook(OnMessage);
        }

        /// <summary>Returns false when another program already owns the shortcut.</summary>
        public bool Register(int id, uint modifiers, uint key, Action action)
        {
            NativeMethods.UnregisterHotKey(source.Handle, id);
            actions[id] = action;
            return NativeMethods.RegisterHotKey(source.Handle, id, modifiers | NativeMethods.MOD_NOREPEAT, key);
        }

        public void UnregisterAll()
        {
            foreach (var id in actions.Keys) NativeMethods.UnregisterHotKey(source.Handle, id);
        }

        public static string Describe(uint modifiers, uint key)
        {
            var parts = new List<string>();
            if ((modifiers & NativeMethods.MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((modifiers & NativeMethods.MOD_ALT) != 0) parts.Add("Alt");
            if ((modifiers & NativeMethods.MOD_SHIFT) != 0) parts.Add("Shift");
            if ((modifiers & NativeMethods.MOD_WIN) != 0) parts.Add("Win");
            var name = KeyInterop.KeyFromVirtualKey((int)key).ToString();
            if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) name = name.Substring(1);
            parts.Add(name);
            return string.Join(" + ", parts);
        }

        private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == NativeMethods.WM_HOTKEY && actions.TryGetValue(wParam.ToInt32(), out var action))
            {
                handled = true;
                action();
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            UnregisterAll();
            source.Dispose();
        }
    }
}
