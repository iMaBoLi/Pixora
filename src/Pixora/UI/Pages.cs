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
            var page = Page("هر متنی که می‌بینید، کپی کنید",
                "صفحه ثابت می‌شود، متن‌ها مشخص می‌شوند و روی هر کدام که بخواهید می‌کشید. همه چیز روی همین کامپیوتر انجام می‌شود.");

            var missing = new[] { "fas", "eng" }.Where(c => !ModelManager.Installed().Contains(c)).ToList();
            if (missing.Count > 0)
            {
                var action = Button("download", "دریافت مدل‌ها", () => Controller.ShowMain("languages"), "PrimaryButton");
                page.Children.Add(Row("یک قدم تا خواندن دقیق فارسی",
                    "مدل فارسی و انگلیسی را یک بار دانلود کنید؛ بعد از آن اینترنت لازم نیست.", action));
            }

            var scan = Button("scan", "خواندن متن‌های صفحه", () => Controller.Scan(ScanMode.Full), "PrimaryButton");
            scan.FontSize = 18;
            scan.MinHeight = 64;
            scan.Margin = new Thickness(0, 0, 0, 10);
            page.Children.Add(scan);

            page.Children.Add(Row("خواندن کل صفحه", "از هر برنامه‌ای که هستید",
                Keys(HotkeyManager.Describe(settings.ScanModifiers, settings.ScanKey))));
            page.Children.Add(Row("کپی سریع", "دور متن کادر بکشید؛ مستقیم کپی می‌شود",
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
            var page = Page("تاریخچه", "متن‌هایی که کپی کرده‌اید، فقط روی همین کامپیوتر.");
            var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var list = new StackPanel();
            var search = new TextBox { Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
            System.Windows.Automation.AutomationProperties.SetName(search, "جست‌وجو در تاریخچه");
            search.ToolTip = "جست‌وجو در تاریخچه";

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
                        ? "چیزی با این عبارت پیدا نشد."
                        : "هنوز چیزی کپی نکرده‌اید. یک بار صفحه را بخوانید تا اینجا ذخیره شود.", "Hint"));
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
                        ? at.ToString("yyyy/MM/dd  HH:mm", new System.Globalization.CultureInfo("fa-IR")) : "";
                    var copy = Button("copy", "کپی", () => { if (ClipboardHelper.SetText(item.Text)) Toast.Show("متن کپی شد"); });
                    var edit = Button("edit", "ویرایش", () => new EditorWindow(item.Text).Show(), "GhostButton");
                    var remove = Button("trash", "حذف", () => { Core.History.Remove(item); refresh(); }, "GhostButton");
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

            var clear = Button("trash", "پاک کردن همه", () =>
            {
                if (MessageBox.Show("همه تاریخچه پاک شود؟ قابل برگشت نیست.", "Pixora", MessageBoxButton.YesNo,
                        MessageBoxImage.Warning, MessageBoxResult.No, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign)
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
            var page = Page("زبان‌ها",
                "متن انگلیسی با موتور خود ویندوز فوری خوانده می‌شود. مدل‌های زیر فارسی و زبان‌های دیگر را اضافه می‌کنند و دقت را بالا می‌برند. هر مدل روشن، خواندن را کمی کندتر می‌کند.");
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
                    controls.Children.Add(Button("close", "لغو", () => Downloads[code].Cancel()));
                }
                else if (installed.Contains(code))
                {
                    var use = new CheckBox { IsChecked = settings.Languages.Contains(code), Margin = new Thickness(0, 0, 12, 0) };
                    System.Windows.Automation.AutomationProperties.SetName(use, "استفاده از " + model.Name);
                    use.Click += (s, e) =>
                    {
                        settings.Languages.Remove(code);
                        if (use.IsChecked == true) settings.Languages.Add(code);
                        settings.Save();
                    };
                    controls.Children.Add(use);
                    controls.Children.Add(Button("trash", "حذف", () =>
                    {
                        ModelManager.Delete(code);
                        Controller.ShowMain("languages");
                    }, "GhostButton"));
                }
                else controls.Children.Add(Button("download", "دانلود", () => Download(code)));

                var state = downloading ? "در حال دانلود" : installed.Contains(code) ? "نصب شده" : model.Size;
                page.Children.Add(Row(model.Name, state, controls));
            }

            var import = Button("upload", "افزودن فایل مدل از کامپیوتر (.traineddata)", () =>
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
                    Toast.Show("فایل اضافه نشد. دوباره انتخاب کنید.");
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
                Toast.Show("مدل نصب شد و آماده است");
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                Toast.Show("دانلود لغو شد");
            }
            catch (Exception error)
            {
                Log.Error("download " + code, error);
                Toast.Show("دانلود ناموفق بود. اینترنت را بررسی کنید و دوباره بزنید.");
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
            var page = Page("تنظیمات", "تغییرها همان لحظه ذخیره می‌شوند.");

            page.Children.Add(Toggle("اجرا همراه ویندوز", "در پس‌زمینه و بدون باز شدن پنجره",
                StartupManager.IsEnabled, StartupManager.Set));
            page.Children.Add(Toggle("دکمه شناور", "همیشه روی صفحه؛ قابل جابه‌جایی",
                settings.ShowFloatingButton, v => { settings.ShowFloatingButton = v; settings.Save(); }));
            page.Children.Add(Toggle("بستن بعد از کپی", null,
                settings.CloseAfterCopy, v => { settings.CloseAfterCopy = v; settings.Save(); }));
            page.Children.Add(Toggle("کپی در یک خط", "شکست خط‌ها با فاصله جایگزین می‌شود",
                settings.JoinLines, v => { settings.JoinLines = v; settings.Save(); }));
            page.Children.Add(Toggle("اصلاح حروف فارسی", "ي و ك عربی به ی و ک تبدیل می‌شوند",
                settings.NormalizePersian, v => { settings.NormalizePersian = v; settings.Save(); }));
            page.Children.Add(Toggle("ذخیره تاریخچه", "حداکثر ۲۰۰ متن آخر",
                settings.KeepHistory, v => { settings.KeepHistory = v; settings.Save(); }));

            var themes = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var pair in new[] { new[] { "system", "ویندوز" }, new[] { "dark", "تیره" }, new[] { "light", "روشن" } })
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
            page.Children.Add(Row("ظاهر", null, themes));

            page.Children.Add(Row("میانبر خواندن صفحه", "کلیک کنید و ترکیب تازه را فشار دهید",
                Recorder(settings.ScanModifiers, settings.ScanKey, (m, k) => { settings.ScanModifiers = m; settings.ScanKey = k; })));
            page.Children.Add(Row("میانبر کپی سریع", "کلیک کنید و ترکیب تازه را فشار دهید",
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
            var page = Page("راهنما و درباره", "Pixora 0.1.0، ساخته iMaBoLi");
            foreach (var pair in new[]
            {
                new[] { "انتخاب متن", "روی کلمه‌ها بکشید. دوبار کلیک یک خط را انتخاب می‌کند. Ctrl به انتخاب قبلی اضافه می‌کند." },
                new[] { "انتخاب کادری", "از جای خالی شروع کنید و دور متن‌ها کادر بکشید." },
                new[] { "متن ریز یا کم‌رنگ", "کلید R را بزنید و دور آن کادر بکشید تا با بزرگ‌نمایی بیشتر خوانده شود." },
                new[] { "میانبرهای صفحه اسکن", "Ctrl+C کپی، Ctrl+A همه، Ctrl+F جست‌وجو، E ویرایش، Tab نمایشگر بعدی، T جابه‌جایی نوار ابزار، Esc بستن." },
                new[] { "حریم خصوصی", "تصویر صفحه ذخیره یا ارسال نمی‌شود. اینترنت فقط برای دانلود مدل زبان استفاده می‌شود." },
            })
            {
                var content = new StackPanel();
                var title = Text(pair[0]);
                title.FontWeight = FontWeights.Bold;
                content.Children.Add(title);
                content.Children.Add(Text(pair[1], "Hint"));
                page.Children.Add(Card(content));
            }
            var link = Button("info", "صفحه پروژه در گیت‌هاب", () =>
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
