using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using Pixora.Core;
using Pixora.Ocr;

namespace Pixora.UI
{
    /// <summary>The pages of the main window. Each is rebuilt when it is opened.</summary>
    internal static class Pages
    {
        private static readonly Dictionary<string, CancellationTokenSource> Downloads =
            new Dictionary<string, CancellationTokenSource>();
        private static readonly Dictionary<string, Progress<double>> Reporters =
            new Dictionary<string, Progress<double>>();
        private static readonly Dictionary<string, ProgressBar> Bars = new Dictionary<string, ProgressBar>();

        private static AppController Controller => ((App)Application.Current).Controller;

        private static TextBlock Text(string text, string style = null)
        {
            var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
            if (style != null) block.Style = (Style)Application.Current.FindResource(style);
            return block;
        }

        private static Border Card(UIElement child) => new Border
        {
            Style = (Style)Application.Current.FindResource("Card"),
            Child = child,
        };

        private static Button Button(string icon, string text, Action action, string style = null)
        {
            var button = new Button { Content = Icon.Labeled(icon, text) };
            if (style != null) button.Style = (Style)Application.Current.FindResource(style);
            button.Click += (s, e) => action();
            return button;
        }

        /// <summary>A label with a hint on one side and a control on the other.</summary>
        private static Border Row(string title, string hint, UIElement control)
        {
            var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            labels.Children.Add(Text(title));
            if (hint != null)
            {
                var small = Text(hint, "Hint");
                small.FontSize = 12.5;
                labels.Children.Add(small);
            }
            var dock = new DockPanel();
            DockPanel.SetDock(control, Dock.Right);
            ((FrameworkElement)control).VerticalAlignment = VerticalAlignment.Center;
            ((FrameworkElement)control).Margin = new Thickness(16, 0, 0, 0);
            dock.Children.Add(control);
            dock.Children.Add(labels);
            return Card(dock);
        }

        private static StackPanel Page(string title, string hint)
        {
            var page = new StackPanel();
            page.Children.Add(Text(title, "Title"));
            var sub = Text(hint, "Hint");
            sub.Margin = new Thickness(0, 0, 0, 20);
            page.Children.Add(sub);
            return page;
        }

        public static UIElement Home()
        {
            var settings = Core.Settings.Current;
            var page = Page("Copy any text you can see",
                "The screen freezes, the text is marked, and you drag over what you want. Everything happens on this computer.");

            var missing = new[] { "fas", "eng" }.Where(c => !ModelManager.Installed().Contains(c)).ToList();
            if (missing.Count > 0)
            {
                var action = Button("download", "Get language models", () => Controller.ShowMain("languages"), "PrimaryButton");
                page.Children.Add(Row("One step left for accurate Persian",
                    "Download the Persian and English models once. No internet is needed after that.", action));
            }

            var scan = Button("scan", "Scan screen text", () => Controller.Scan(ScanMode.Full), "PrimaryButton");
            scan.FontSize = 18;
            scan.MinHeight = 64;
            scan.Margin = new Thickness(0, 0, 0, 10);
            page.Children.Add(scan);

            page.Children.Add(Row("Scan the whole screen", "From any app",
                Keys(HotkeyManager.Describe(settings.ScanModifiers, settings.ScanKey))));
            page.Children.Add(Row("Quick copy", "Draw a box around text and it's copied right away",
                Keys(HotkeyManager.Describe(settings.QuickModifiers, settings.QuickKey))));
            return page;
        }

        private static UIElement Keys(string shortcut)
        {
            var text = new TextBlock { Text = shortcut, FlowDirection = FlowDirection.LeftToRight, FontWeight = FontWeights.Bold };
            var box = new Border { Child = text, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 4, 12, 4) };
            box.SetResourceReference(Border.BackgroundProperty, "Hover");
            return box;
        }

        public static UIElement History()
        {
            var page = Page("History", "Text you've copied, stored only on this computer.");
            var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var list = new StackPanel();
            var search = new TextBox { Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
            System.Windows.Automation.AutomationProperties.SetName(search, "Search history");
            search.ToolTip = "Search history";

            Action refresh = null;
            refresh = () =>
            {
                list.Children.Clear();
                var items = Core.History.Items
                    .Where(i => i.Text.IndexOf(search.Text, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    .Take(60).ToList();
                if (items.Count == 0)
                {
                    list.Children.Add(Text(search.Text.Length > 0
                        ? "Nothing matches that search."
                        : "You haven't copied anything yet. Scan the screen and your copies appear here.", "Hint"));
                    return;
                }
                foreach (var item in items)
                {
                    var preview = new TextBlock
                    {
                        Text = item.Text.Length > 240 ? item.Text.Substring(0, 240) + "…" : item.Text,
                        TextWrapping = TextWrapping.Wrap,
                        MaxHeight = 66,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        FlowDirection = TextUtils.IsRtl(item.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
                    };
                    var time = DateTime.TryParse(item.Time, null, System.Globalization.DateTimeStyles.RoundtripKind, out var at)
                        ? at.ToString("yyyy/MM/dd  HH:mm", System.Globalization.CultureInfo.InvariantCulture) : "";
                    var copy = Button("copy", "Copy", () => { if (ClipboardHelper.SetText(item.Text)) Toast.Show("Text copied"); });
                    var edit = Button("edit", "Edit", () => new EditorWindow(item.Text).Show(), "GhostButton");
                    var remove = Button("trash", "Delete", () => { Core.History.Remove(item); refresh(); }, "GhostButton");
                    var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                    actions.Children.Add(copy);
                    actions.Children.Add(edit);
                    actions.Children.Add(remove);
                    var content = new StackPanel();
                    content.Children.Add(preview);
                    var stamp = Text(time, "Hint");
                    stamp.FontSize = 12;
                    content.Children.Add(stamp);
                    content.Children.Add(actions);
                    list.Children.Add(Card(content));
                }
            };

            var clear = Button("trash", "Clear all", () =>
            {
                if (MessageBox.Show("Clear all history? This can't be undone.", "Pixora", MessageBoxButton.YesNo,
                        MessageBoxImage.Warning, MessageBoxResult.No)
                    != MessageBoxResult.Yes) return;
                Core.History.Clear();
                refresh();
            }, "GhostButton");
            DockPanel.SetDock(clear, Dock.Right);
            bar.Children.Add(clear);
            bar.Children.Add(search);
            search.TextChanged += (s, e) => refresh();
            page.Children.Add(bar);
            page.Children.Add(list);
            refresh();

            Action changed = () => page.Dispatcher.BeginInvoke(refresh);
            page.Loaded += (s, e) => Core.History.Changed += changed;
            page.Unloaded += (s, e) => Core.History.Changed -= changed;
            return page;
        }

        public static UIElement Languages()
        {
            var page = Page("Languages",
                "English is read instantly by the Windows engine. The models below add Persian and other languages and improve accuracy. Each enabled model makes scanning a little slower.");
            var installed = ModelManager.Installed();
            var settings = Core.Settings.Current;
            Bars.Clear();

            foreach (var model in ModelManager.Catalog)
            {
                var code = model.Code;
                var controls = new StackPanel { Orientation = Orientation.Horizontal };
                var downloading = Downloads.ContainsKey(code);
                if (downloading)
                {
                    var progress = new ProgressBar { Width = 130, Maximum = 1, Margin = new Thickness(0, 0, 10, 0) };
                    Bars[code] = progress;
                    controls.Children.Add(progress);
                    controls.Children.Add(Button("close", "Cancel", () => Downloads[code].Cancel()));
                }
                else if (installed.Contains(code))
                {
                    var use = new CheckBox { IsChecked = settings.Languages.Contains(code), Margin = new Thickness(0, 0, 12, 0) };
                    System.Windows.Automation.AutomationProperties.SetName(use, "Use " + model.Name);
                    use.Click += (s, e) =>
                    {
                        settings.Languages.Remove(code);
                        if (use.IsChecked == true) settings.Languages.Add(code);
                        settings.Save();
                    };
                    controls.Children.Add(use);
                    controls.Children.Add(Button("trash", "Delete", () =>
                    {
                        ModelManager.Delete(code);
                        Controller.ShowMain("languages");
                    }, "GhostButton"));
                }
                else controls.Children.Add(Button("download", "Download", () => Download(code)));

                var state = downloading ? "Downloading" : installed.Contains(code) ? "Installed" : model.Size;
                page.Children.Add(Row(model.Name, state, controls));
            }

            var import = Button("upload", "Add a model file from this computer (.traineddata)", () =>
            {
                var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Tesseract model|*.traineddata" };
                if (dialog.ShowDialog() != true) return;
                try
                {
                    ModelManager.Import(dialog.FileName);
                    Controller.ShowMain("languages");
                }
                catch (Exception error)
                {
                    Log.Error("import model", error);
                    Toast.Show("Couldn't add the file. Choose it again.");
                }
            });
            import.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(import);
            return page;
        }

        private static async void Download(string code)
        {
            if (Downloads.ContainsKey(code)) return;
            var cancel = Downloads[code] = new CancellationTokenSource();
            var progress = Reporters[code] = new Progress<double>(value =>
            {
                if (Bars.TryGetValue(code, out var bar)) bar.Value = value;
            });
            Controller.RefreshMain("languages");
            try
            {
                await ModelManager.DownloadAsync(code, progress, cancel.Token);
                if (!Core.Settings.Current.Languages.Contains(code))
                {
                    Core.Settings.Current.Languages.Add(code);
                    Core.Settings.Current.Save();
                }
                Toast.Show("Model installed and ready");
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                Toast.Show("Download canceled");
            }
            catch (Exception error)
            {
                Log.Error("download " + code, error);
                Toast.Show("Download failed. Check your internet connection and try again.");
            }
            finally
            {
                Downloads.Remove(code);
                Reporters.Remove(code);
                Controller.RefreshMain("languages");
            }
        }

        private static CheckBox Switch(string name, bool value, Action<bool> apply)
        {
            var box = new CheckBox { IsChecked = value };
            System.Windows.Automation.AutomationProperties.SetName(box, name);
            box.Click += (s, e) => apply(box.IsChecked == true);
            return box;
        }

        private static Border Toggle(string title, string hint, bool value, Action<bool> apply) =>
            Row(title, hint, Switch(title, value, apply));

        public static UIElement Settings()
        {
            var settings = Core.Settings.Current;
            var page = Page("Settings", "Changes are saved as you make them.");

            page.Children.Add(Toggle("Start with Windows", "In the background, without opening a window",
                StartupManager.IsEnabled, StartupManager.Set));
            page.Children.Add(Toggle("Floating button", "Always on screen; drag to move it",
                settings.ShowFloatingButton, v => { settings.ShowFloatingButton = v; settings.Save(); }));
            page.Children.Add(Toggle("Close after copying", null,
                settings.CloseAfterCopy, v => { settings.CloseAfterCopy = v; settings.Save(); }));
            page.Children.Add(Toggle("Copy as a single line", "Line breaks become spaces",
                settings.JoinLines, v => { settings.JoinLines = v; settings.Save(); }));
            page.Children.Add(Toggle("Fix Persian letters", "Converts Arabic Yeh and Kaf to their Persian forms",
                settings.NormalizePersian, v => { settings.NormalizePersian = v; settings.Save(); }));
            page.Children.Add(Toggle("Keep history", "Up to the last 200 copies",
                settings.KeepHistory, v => { settings.KeepHistory = v; settings.Save(); }));

            var themes = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var pair in new[] { new[] { "system", "Windows" }, new[] { "dark", "Dark" }, new[] { "light", "Light" } })
            {
                var key = pair[0];
                var button = new Button { Content = pair[1], Margin = new Thickness(3, 0, 3, 0) };
                if (settings.Theme == key) button.Style = (Style)Application.Current.FindResource("PrimaryButton");
                button.Click += (s, e) =>
                {
                    settings.Theme = key;
                    settings.Save();
                    ThemeManager.Apply();
                    Controller.RefreshMain("settings");
                };
                themes.Children.Add(button);
            }
            page.Children.Add(Row("Appearance", null, themes));

            page.Children.Add(Row("Scan shortcut", "Click, then press the new keys",
                Recorder(settings.ScanModifiers, settings.ScanKey, (m, k) => { settings.ScanModifiers = m; settings.ScanKey = k; })));
            page.Children.Add(Row("Quick copy shortcut", "Click, then press the new keys",
                Recorder(settings.QuickModifiers, settings.QuickKey, (m, k) => { settings.QuickModifiers = m; settings.QuickKey = k; })));
            return page;
        }

        private static Button Recorder(uint modifiers, uint key, Action<uint, uint> apply)
        {
            var button = new Button
            {
                Content = HotkeyManager.Describe(modifiers, key),
                FlowDirection = FlowDirection.LeftToRight,
                MinWidth = 150,
            };
            var recording = false;
            button.Click += (s, e) =>
            {
                recording = true;
                Controller.SuspendHotkeys();
                button.Content = "Ctrl / Alt + …";
            };
            Action stop = () =>
            {
                if (!recording) return;
                recording = false;
                Controller.ApplyHotkeys();
            };
            button.LostKeyboardFocus += (s, e) =>
            {
                stop();
                button.Content = HotkeyManager.Describe(modifiers, key);
            };
            button.PreviewKeyDown += (s, e) =>
            {
                if (!recording) return;
                e.Handled = true;
                var pressed = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
                if (pressed == System.Windows.Input.Key.Escape)
                {
                    stop();
                    button.Content = HotkeyManager.Describe(modifiers, key);
                    return;
                }
                if (pressed == System.Windows.Input.Key.LeftCtrl || pressed == System.Windows.Input.Key.RightCtrl ||
                    pressed == System.Windows.Input.Key.LeftAlt || pressed == System.Windows.Input.Key.RightAlt ||
                    pressed == System.Windows.Input.Key.LeftShift || pressed == System.Windows.Input.Key.RightShift ||
                    pressed == System.Windows.Input.Key.LWin || pressed == System.Windows.Input.Key.RWin) return;

                var held = Keyboard.Modifiers;
                // Shift alone would swallow ordinary typing.
                if ((held & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0) return;
                // ModifierKeys uses the same bit values as the Win32 MOD_ flags.
                modifiers = (uint)held;
                key = (uint)KeyInterop.VirtualKeyFromKey(pressed);
                apply(modifiers, key);
                Core.Settings.Current.Save();
                stop();
                button.Content = HotkeyManager.Describe(modifiers, key);
            };
            return button;
        }

        public static UIElement About()
        {
            var page = Page("Help & About", "Pixora 0.1.0, made by iMaBoLi");
            foreach (var pair in new[]
            {
                new[] { "Selecting text", "Drag over words. Double-click selects a line. Ctrl adds to the current selection." },
                new[] { "Box selection", "Start on an empty spot and draw a box around the text." },
                new[] { "Small or faint text", "Press R and draw a box around it to read it at a higher zoom." },
                new[] { "Scan screen shortcuts", "Ctrl+C copy, Ctrl+A select all, Ctrl+F search, E edit, Tab next monitor, T move toolbar, Esc close." },
                new[] { "Privacy", "Screen images are never saved or sent. The internet is used only to download language models." },
            })
            {
                var content = new StackPanel();
                var title = Text(pair[0]);
                title.FontWeight = FontWeights.Bold;
                content.Children.Add(title);
                content.Children.Add(Text(pair[1], "Hint"));
                page.Children.Add(Card(content));
            }
            var link = Button("info", "Project page on GitHub", () =>
            {
                try { System.Diagnostics.Process.Start("https://github.com/iMaBoLi/Pixora"); }
                catch (Exception error) { Log.Error("open project page", error); }
            });
            link.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(link);
            return page;
        }
    }
}
