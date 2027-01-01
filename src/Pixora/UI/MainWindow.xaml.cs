using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Pixora.UI
{
    public partial class MainWindow : Window
    {
        private readonly Dictionary<string, RadioButton> items = new Dictionary<string, RadioButton>();

        public MainWindow()
        {
            InitializeComponent();
            CloseButton.Click += (s, e) => Close();
            MinimizeButton.Click += (s, e) => WindowState = WindowState.Minimized;

            AddPage("home", "خانه", () => Pages.Home());
            AddPage("history", "تاریخچه", () => Pages.History());
            AddPage("languages", "زبان‌ها", () => Pages.Languages());
            AddPage("settings", "تنظیمات", () => Pages.Settings());
            AddPage("info", "راهنما و درباره", () => Pages.About());
            Navigate("home");
            Closed += (s, e) => Page.Content = null;
        }

        public string Current { get; private set; }

        public void Navigate(string key)
        {
            // Navigating to the open page rebuilds it.
            if (items[key].IsChecked == true) items[key].IsChecked = false;
            items[key].IsChecked = true;
        }

        private void AddPage(string icon, string title, Func<UIElement> build)
        {
            var item = new RadioButton { Content = Pixora.UI.Icon.Labeled(icon, title), Style = (Style)FindResource("NavItem"), GroupName = "nav" };
            System.Windows.Automation.AutomationProperties.SetName(item, title);
            item.Checked += (s, e) =>
            {
                Current = icon;
                Page.Content = build();
            };
            items[icon] = item;
            Nav.Children.Add(item);
        }
    }
}
