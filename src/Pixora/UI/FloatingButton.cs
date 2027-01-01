using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Pixora.Core;

namespace Pixora.UI
{
    /// <summary>Always-on-top round button: click to scan, drag to move, right-click for more.</summary>
    internal sealed class FloatingButton : Window
    {
        private Point press;
        private bool pressed;
        private bool moved;

        public FloatingButton(Action scan, ContextMenu menu)
        {
            Title = "Pixora";
            Width = Height = 60;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Opacity = 0.72;
            Cursor = Cursors.Hand;
            ToolTip = "Click to scan the screen text";
            ContextMenu = menu;

            var circle = new Ellipse { Width = 52, Height = 52, StrokeThickness = 2 };
            circle.SetResourceReference(Shape.FillProperty, "Primary");
            circle.Stroke = Brushes.White;
            var icon = new Icon { Kind = "scan", Width = 26, Height = 26, Foreground = Brushes.White };
            var grid = new Grid { Background = Brushes.Transparent };
            grid.Children.Add(circle);
            grid.Children.Add(icon);
            Content = grid;

            var saved = Settings.Current;
            var area = SystemParameters.WorkArea;
            var left = saved.FloatingLeft;
            var top = saved.FloatingTop;
            var visible = left >= SystemParameters.VirtualScreenLeft && top >= SystemParameters.VirtualScreenTop &&
                          left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 30 &&
                          top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 30;
            Left = visible ? left : area.Right - 76;
            Top = visible ? top : area.Top + area.Height * 0.6;

            SourceInitialized += (s, e) =>
            {
                var handle = new WindowInteropHelper(this).Handle;
                NativeMethods.SetWindowLong(handle, NativeMethods.GWL_EXSTYLE, NativeMethods.GetWindowLong(handle, NativeMethods.GWL_EXSTYLE)
                    | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
            };
            MouseEnter += (s, e) => Opacity = 1;
            MouseLeave += (s, e) => Opacity = 0.72;
            MouseLeftButtonDown += (s, e) =>
            {
                press = e.GetPosition(this);
                pressed = true;
                moved = false;
                CaptureMouse();
            };
            MouseMove += (s, e) =>
            {
                if (!pressed) return;
                var delta = e.GetPosition(this) - press;
                if (!moved && delta.Length < 5) return;
                moved = true;
                Left += delta.X;
                Top += delta.Y;
            };
            MouseLeftButtonUp += (s, e) =>
            {
                if (!pressed) return;
                pressed = false;
                ReleaseMouseCapture();
                if (!moved)
                {
                    scan();
                    return;
                }
                Settings.Current.FloatingLeft = Left;
                Settings.Current.FloatingTop = Top;
                Settings.Current.Save();
            };
        }
    }
}
