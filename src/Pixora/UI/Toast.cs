using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Pixora.Core;

namespace Pixora.UI
{
    /// <summary>A short confirmation at the bottom of the screen that never takes focus.</summary>
    internal static class Toast
    {
        private static Window current;

        public static void Show(string message)
        {
            current?.Close();
            var body = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20, 12, 20, 12),
                Child = new TextBlock { Text = message, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 },
            };
            body.SetResourceReference(Border.BackgroundProperty, "Marker");
            var window = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true,
                SizeToContent = SizeToContent.WidthAndHeight,
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = (FontFamily)Application.Current.FindResource("AppFont"),
                Content = body,
            };
            window.SetResourceReference(Control.ForegroundProperty, "OnMarker");
            window.SourceInitialized += (s, e) =>
            {
                var handle = new WindowInteropHelper(window).Handle;
                NativeMethods.SetWindowLong(handle, NativeMethods.GWL_EXSTYLE, NativeMethods.GetWindowLong(handle, NativeMethods.GWL_EXSTYLE)
                    | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
            };
            window.Loaded += (s, e) =>
            {
                var area = SystemParameters.WorkArea;
                window.Left = area.Left + (area.Width - window.ActualWidth) / 2;
                window.Top = area.Bottom - window.ActualHeight - 48;
            };
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                window.Close();
            };
            window.Closed += (s, e) =>
            {
                timer.Stop();
                if (current == window) current = null;
            };
            current = window;
            window.Show();
            timer.Start();
        }
    }
}
