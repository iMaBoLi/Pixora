using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Pixora.Core;
using Pixora.UI;

namespace Pixora
{
    /// <summary>Owns the background parts: tray, shortcuts, floating button and the windows.</summary>
    internal sealed class AppController : IDisposable
    {
        private readonly HotkeyManager hotkeys = new HotkeyManager();
        private readonly TrayIcon tray;
        private FloatingButton button;
        private MainWindow main;
        private OverlayWindow overlay;
        private bool capturing;

        public AppController()
        {
            tray = new TrayIcon(() => ScanAfterMenu(ScanMode.Full), () => ScanAfterMenu(ScanMode.QuickCopy),
                () => ShowMain(), ToggleButton, () => Application.Current.Shutdown());
            ApplyHotkeys();
            UpdateButton();
            Settings.Changed += UpdateButton;
            SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        }

        private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General)
                Application.Current.Dispatcher.BeginInvoke(new Action(ThemeManager.Apply));
        }

        public void ApplyHotkeys()
        {
            var settings = Settings.Current;
            var scan = hotkeys.Register(1, settings.ScanModifiers, settings.ScanKey, () => Scan(ScanMode.Full));
            var quick = hotkeys.Register(2, settings.QuickModifiers, settings.QuickKey, () => Scan(ScanMode.QuickCopy));
            if (scan && quick) return;
            var taken = !scan
                ? HotkeyManager.Describe(settings.ScanModifiers, settings.ScanKey)
                : HotkeyManager.Describe(settings.QuickModifiers, settings.QuickKey);
            tray.Notify("Pixora", $"برنامه دیگری میانبر {taken} را گرفته است. در تنظیمات یک میانبر دیگر انتخاب کنید.");
        }

        public void SuspendHotkeys() => hotkeys.UnregisterAll();

        /// <summary>Waits for a menu to fade out so it is not part of the picture.</summary>
        private async void ScanAfterMenu(ScanMode mode)
        {
            await Task.Delay(220);
            Scan(mode);
        }

        /// <summary>Freezes the screen under the mouse and opens the overlay on it.</summary>
        public async void Scan(ScanMode mode, int? screen = null)
        {
            if (capturing) return;
            capturing = true;
            try
            {
                var index = screen ?? ScreenCapture.ScreenIndexAtCursor();
                var hidOverlay = overlay != null;
                overlay?.Close();

                // Our own windows must not appear in the picture.
                var hidMain = main != null && main.IsVisible && main.WindowState != WindowState.Minimized;
                var hidButton = button != null && button.IsVisible;
                if (hidMain) main.Hide();
                if (hidButton) button.Hide();
                if (hidMain || hidButton || hidOverlay) await Task.Delay(hidMain ? 260 : 90);

                Capture capture;
                try
                {
                    capture = ScreenCapture.Grab(index);
                }
                finally
                {
                    if (hidButton) button?.Show();
                }

                var window = new OverlayWindow(capture, mode);
                window.NextScreen += () => Scan(ScanMode.Full, index + 1);
                window.Closed += (s, e) =>
                {
                    if (overlay == window) overlay = null;
                    if (hidMain) main?.Show();
                };
                overlay = window;
                window.Show();
            }
            catch (Exception error)
            {
                Log.Error("capture", error);
                main?.Show();
                Toast.Show("گرفتن تصویر صفحه ممکن نشد. دوباره امتحان کنید.");
            }
            finally
            {
                capturing = false;
            }
        }

        public void ShowMain(string page = null)
        {
            if (main == null)
            {
                main = new MainWindow();
                main.Closed += (s, e) =>
                {
                    main = null;
                    Application.Current.Dispatcher.BeginInvoke(new Action(NativeMethods.TrimMemory),
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                };
            }
            main.Show();
            if (main.WindowState == WindowState.Minimized) main.WindowState = WindowState.Normal;
            main.Activate();
            if (page != null) Navigate(page);
        }

        /// <summary>Rebuilds a page only if the user is looking at it.</summary>
        public void RefreshMain(string page)
        {
            if (main != null && main.Current == page) Navigate(page);
        }

        private void Navigate(string page) => main.Navigate(page);

        private void ToggleButton()
        {
            Settings.Current.ShowFloatingButton = !Settings.Current.ShowFloatingButton;
            Settings.Current.Save();
        }

        private void UpdateButton()
        {
            if (!Settings.Current.ShowFloatingButton)
            {
                button?.Close();
                button = null;
                return;
            }
            if (button != null) return;

            var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft };
            foreach (var entry in new (string Title, Action Run)[]
            {
                ("خواندن متن‌های صفحه", () => ScanAfterMenu(ScanMode.Full)),
                ("کپی سریع یک ناحیه", () => ScanAfterMenu(ScanMode.QuickCopy)),
                ("باز کردن Pixora", () => ShowMain()),
                ("پنهان کردن این دکمه", ToggleButton),
            })
            {
                var item = new MenuItem { Header = entry.Title };
                var run = entry.Run;
                item.Click += (s, e) => run();
                menu.Items.Add(item);
            }
            button = new FloatingButton(() => Scan(ScanMode.Full), menu);
            button.Show();
        }

        public void Dispose()
        {
            Settings.Changed -= UpdateButton;
            SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
            hotkeys.Dispose();
            tray.Dispose();
        }
    }
}
