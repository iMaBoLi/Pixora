using System;
using System.Windows;
using Forms = System.Windows.Forms;

namespace Pixora.UI
{
    internal sealed class TrayIcon : IDisposable
    {
        private readonly Forms.NotifyIcon icon;

        public TrayIcon(Action scan, Action quickCopy, Action open, Action toggleButton, Action exit)
        {
            var menu = new Forms.ContextMenuStrip { RightToLeft = Forms.RightToLeft.Yes };
            menu.Items.Add("خواندن متن‌های صفحه", null, (s, e) => scan());
            menu.Items.Add("کپی سریع یک ناحیه", null, (s, e) => quickCopy());
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("باز کردن Pixora", null, (s, e) => open());
            menu.Items.Add("نمایش یا پنهان کردن دکمه شناور", null, (s, e) => toggleButton());
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("خروج", null, (s, e) => exit());

            using (var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/pixora.ico")).Stream)
            {
                icon = new Forms.NotifyIcon
                {
                    Icon = new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize),
                    Text = "Pixora",
                    ContextMenuStrip = menu,
                    Visible = true,
                };
            }
            icon.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) scan(); };
            icon.MouseDoubleClick += (s, e) => { if (e.Button == Forms.MouseButtons.Middle) open(); };
        }

        public void Notify(string title, string message) =>
            icon.ShowBalloonTip(5000, title, message, Forms.ToolTipIcon.Info);

        public void Dispose()
        {
            icon.Visible = false;
            icon.Dispose();
        }
    }
}
