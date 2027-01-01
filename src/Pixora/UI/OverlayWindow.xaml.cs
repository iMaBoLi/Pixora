using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using Pixora.Core;
using Pixora.Ocr;
using Capture = Pixora.Core.Capture;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Pixora.UI
{
    internal enum ScanMode { Full, QuickCopy }

    public partial class OverlayWindow : Window
    {
        private enum Drag { None, Flow, Band, Region }

        private readonly Capture capture;
        private readonly ScanMode mode;
        private List<OcrLine> lines = new List<OcrLine>();
        private List<OcrWord> flat = new List<OcrWord>();
        private HashSet<OcrWord> kept = new HashSet<OcrWord>();
        private Drag drag;
        private Point start;
        private int anchor;
        private bool regionArmed;
        private bool busy;
        private bool closed;
        private Button regionButton;

        /// <summary>Raised when the user asks to move to the next monitor.</summary>
        internal event Action NextScreen;

        internal OverlayWindow(Capture capture, ScanMode mode)
        {
            InitializeComponent();
            this.capture = capture;
            this.mode = mode;

            Surface.Width = capture.Image.Width;
            Surface.Height = capture.Image.Height;
            Shot.Source = ScreenCapture.ToSource(capture.Image);

            BuildToolbar();
            SourceInitialized += (s, e) => Place();
            Loaded += OnLoaded;
            Closed += (s, e) =>
            {
                closed = true;
                capture.Dispose();
                Shot.Source = null;
                Dispatcher.BeginInvoke(new Action(NativeMethods.TrimMemory), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            };
            PreviewKeyDown += OnKey;
            Surface.MouseLeftButtonDown += OnDown;
            Surface.MouseMove += OnMove;
            Surface.MouseLeftButtonUp += OnUp;
            Surface.MouseRightButtonUp += OnContext;
            Search.TextChanged += (s, e) => FindText(Search.Text);
        }

        private void Place()
        {
            var handle = new WindowInteropHelper(this).Handle;
            var b = capture.Bounds;
            NativeMethods.SetWindowPos(handle, NativeMethods.HWND_TOPMOST, b.X, b.Y, b.Width, b.Height, NativeMethods.SWP_SHOWWINDOW);
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            // Repeated after load: moving to a monitor with another scaling resizes the window once.
            Place();
            Activate();
            NativeMethods.SetForegroundWindow(new WindowInteropHelper(this).Handle);
            Focus();

            if (mode == ScanMode.QuickCopy)
            {
                regionArmed = true;
                Toolbar.Visibility = Visibility.Collapsed;
                return;
            }
            await Scan(new Rectangle(0, 0, capture.Image.Width, capture.Image.Height), false);
        }

        private async System.Threading.Tasks.Task Scan(Rectangle area, bool region)
        {
            if (busy || closed) return;
            busy = true;
            StartBeam(area);
            Status.Text = region ? "خواندن دقیق ناحیه…" : "در حال خواندن صفحه…";
            try
            {
                var existing = region ? lines : new List<OcrLine>();
                var result = await OcrService.RecognizeAsync(capture.Image, area, region, preview =>
                {
                    if (closed || region) return;
                    SetLines(preview);
                    Status.Text = $"{flat.Count} کلمه آماده است، در حال دقیق‌تر کردن…";
                });
                if (closed) return;

                if (region)
                {
                    var box = new Rect(area.X, area.Y, area.Width, area.Height);
                    foreach (var line in existing)
                        line.Words.RemoveAll(w => box.Contains(new Point(w.Box.X + w.Box.Width / 2, w.Box.Y + w.Box.Height / 2)));
                    existing.RemoveAll(l => l.Words.Count == 0);
                    var added = result.Lines.SelectMany(l => l.Words).ToList();
                    SetLines(Layout.Order(existing.Concat(result.Lines).ToList()));
                    Select(added);
                }
                else
                {
                    var chosen = Words.Selected.ToList();
                    SetLines(result.Lines);
                    // Keep what the user picked from the preview while the deeper pass was running.
                    Select(flat.Where(w => chosen.Any(c => c.Box.IntersectsWith(w.Box) && c.Box.Contains(
                        new Point(w.Box.X + w.Box.Width / 2, w.Box.Y + w.Box.Height / 2)))));
                }
                Status.Text = result.Warning ?? (flat.Count == 0
                    ? "متنی پیدا نشد. با R دور متن کادر بکشید تا دقیق‌تر خوانده شود."
                    : $"{flat.Count} کلمه پیدا شد. روی متن بکشید و Ctrl+C بزنید.");
            }
            catch (Exception error)
            {
                Log.Error("scan", error);
                if (!closed) Status.Text = "خواندن صفحه ناموفق بود. دوباره اسکن کنید.";
            }
            finally
            {
                busy = false;
                StopBeam();
            }
        }

        private void StartBeam(Rectangle area)
        {
            if (!SystemParameters.ClientAreaAnimation) return;
            Beam.Width = area.Width;
            Canvas.SetLeft(Beam, area.X);
            Beam.Visibility = Visibility.Visible;
            Beam.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(area.Y - Beam.Height, area.Bottom - Beam.Height,
                TimeSpan.FromSeconds(1.1)) { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() });
        }

        private void StopBeam()
        {
            Beam.BeginAnimation(Canvas.TopProperty, null);
            Beam.Visibility = Visibility.Collapsed;
        }

        private void SetLines(List<OcrLine> value)
        {
            lines = value;
            flat = lines.SelectMany(l => l.Words).ToList();
            Words.Lines = lines;
            Words.Selected = new HashSet<OcrWord>();
            kept = new HashSet<OcrWord>();
            drag = drag == Drag.Flow ? Drag.None : drag;
            Words.InvalidateVisual();
        }

        private void Select(IEnumerable<OcrWord> words)
        {
            Words.Selected = new HashSet<OcrWord>(words);
            Words.InvalidateVisual();
        }

        private OcrWord WordAt(Point point) => flat.LastOrDefault(w =>
        {
            var box = w.Box;
            box.Inflate(3, 3);
            return box.Contains(point);
        });

        private void OnDown(object sender, MouseButtonEventArgs e)
        {
            start = e.GetPosition(Surface);
            var word = WordAt(start);
            var add = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            kept = add ? new HashSet<OcrWord>(Words.Selected) : new HashSet<OcrWord>();

            if (regionArmed) drag = Drag.Region;
            else if (word != null)
            {
                if (e.ClickCount == 2)
                {
                    var line = lines.First(l => l.Words.Contains(word));
                    Select(kept.Concat(line.Words));
                    return;
                }
                drag = Drag.Flow;
                anchor = flat.IndexOf(word);
                Select(kept.Concat(new[] { word }));
            }
            else
            {
                drag = Drag.Band;
                Select(kept);
            }
            Surface.CaptureMouse();
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            var point = e.GetPosition(Surface);
            if (drag == Drag.None)
            {
                Surface.Cursor = !regionArmed && WordAt(point) != null ? Cursors.IBeam : Cursors.Cross;
                return;
            }
            if (drag == Drag.Flow)
            {
                var word = WordAt(point);
                if (word == null) return;
                var end = flat.IndexOf(word);
                Select(kept.Concat(flat.Skip(Math.Min(anchor, end)).Take(Math.Abs(end - anchor) + 1)));
                return;
            }

            var band = new Rect(start, point);
            Canvas.SetLeft(Band, band.X);
            Canvas.SetTop(Band, band.Y);
            Band.Width = band.Width;
            Band.Height = band.Height;
            Band.Visibility = Visibility.Visible;
            if (drag == Drag.Band) Select(kept.Concat(flat.Where(w => w.Box.IntersectsWith(band))));
        }

        private async void OnUp(object sender, MouseButtonEventArgs e)
        {
            var finished = drag;
            drag = Drag.None;
            Surface.ReleaseMouseCapture();
            Band.Visibility = Visibility.Collapsed;
            if (finished != Drag.Region) return;

            var band = new Rect(start, e.GetPosition(Surface));
            band.Intersect(new Rect(0, 0, capture.Image.Width, capture.Image.Height));
            if (band.IsEmpty || band.Width < 8 || band.Height < 8) return;
            var area = new Rectangle((int)band.X, (int)band.Y, (int)band.Width, (int)band.Height);

            if (mode == ScanMode.QuickCopy) await QuickCopy(area);
            else
            {
                SetRegionMode(false);
                await Scan(area, true);
            }
        }

        private async System.Threading.Tasks.Task QuickCopy(Rectangle area)
        {
            if (busy) return;
            busy = true;
            StartBeam(area);
            try
            {
                var result = await OcrService.RecognizeAsync(capture.Image, area, true, null);
                if (closed) return;
                var text = Layout.ToText(result.Lines, w => true, Settings.Current.JoinLines);
                Close();
                if (ClipboardHelper.SetText(text)) Toast.Show("متن کپی شد");
                else Toast.Show(result.Warning ?? "متنی در این ناحیه پیدا نشد");
            }
            catch (Exception error)
            {
                Log.Error("quick copy", error);
                Close();
                Toast.Show("خواندن ناحیه ناموفق بود");
            }
        }

        private string SelectedText(bool everything)
        {
            var all = everything || Words.Selected.Count == 0;
            return Layout.ToText(lines, w => all || Words.Selected.Contains(w), Settings.Current.JoinLines);
        }

        private void Copy(bool everything)
        {
            var text = SelectedText(everything);
            if (!ClipboardHelper.SetText(text))
            {
                Status.Text = text.Length == 0 ? "هنوز متنی برای کپی نیست." : "کلیپ‌بورد در دسترس نیست. دوباره بزنید.";
                return;
            }
            if (Settings.Current.CloseAfterCopy)
            {
                Close();
                Toast.Show("متن کپی شد");
            }
            else Status.Text = "متن کپی شد.";
        }

        private void Edit()
        {
            var text = SelectedText(false);
            Close();
            new EditorWindow(text).Show();
        }

        private void SetRegionMode(bool on)
        {
            regionArmed = on;
            Surface.Cursor = Cursors.Cross;
            if (regionButton != null)
                regionButton.Style = (Style)FindResource(on ? (object)"PrimaryButton" : typeof(Button));
            if (on) Status.Text = "دور متن ریز یا کم‌رنگ کادر بکشید.";
        }

        private Button AddButton(string icon, string text, string tip, Action action, string style = null)
        {
            var button = new Button { Content = Pixora.UI.Icon.Labeled(icon, text), ToolTip = tip, Margin = new Thickness(3), Focusable = false };
            if (style != null) button.Style = (Style)FindResource(style);
            button.Click += (s, e) => action();
            Buttons.Children.Add(button);
            return button;
        }

        private void BuildToolbar()
        {
            AddButton("copy", "کپی", "Ctrl+C یا Enter", () => Copy(false), "PrimaryButton");
            AddButton("all", "کپی همه", "Ctrl+Shift+C", () => Copy(true));
            AddButton("edit", "ویرایش متن", "E", Edit);
            regionButton = AddButton("crop", "خواندن دقیق ناحیه", "R", () => SetRegionMode(!regionArmed));
            if (System.Windows.Forms.Screen.AllScreens.Length > 1)
                AddButton("monitor", "نمایشگر بعدی", "Tab", () => NextScreen?.Invoke());
            AddButton("move", "جابه‌جایی نوار", "T", MoveToolbar, "GhostButton");
            AddButton("close", "بستن", "Esc", Close, "GhostButton");
        }

        /// <summary>Moves the toolbar to the other edge so the text under it can be selected.</summary>
        private void MoveToolbar()
        {
            var atBottom = Toolbar.VerticalAlignment == VerticalAlignment.Bottom;
            Toolbar.VerticalAlignment = atBottom ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            Toolbar.Margin = atBottom ? new Thickness(16, 36, 16, 16) : new Thickness(16, 16, 16, 36);
        }

        private void FindText(string query)
        {
            query = TextUtils.NormalizePersian(query.Trim());
            if (query.Length == 0)
            {
                Select(Enumerable.Empty<OcrWord>());
                return;
            }
            var found = flat.Where(w => TextUtils.NormalizePersian(w.Text)
                .IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            Select(found);
            Status.Text = $"{found.Count} مورد پیدا شد.";
        }

        private void OnContext(object sender, MouseButtonEventArgs e)
        {
            var word = WordAt(e.GetPosition(Surface));
            if (word != null && !Words.Selected.Contains(word)) Select(new[] { word });

            var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft };
            Action<string, Action> add = (title, action) =>
            {
                var item = new MenuItem { Header = title };
                item.Click += (s, a) => action();
                menu.Items.Add(item);
            };
            add("کپی", () => Copy(false));
            add("کپی همه", () => Copy(true));
            add("ویرایش متن", Edit);

            var text = SelectedText(false);
            var link = Regex.Match(text, @"(https?://|www\.)[^\s<>""]+", RegexOptions.IgnoreCase);
            if (link.Success)
                add("باز کردن پیوند", () => Open(link.Value.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
                    ? "https://" + link.Value : link.Value));
            if (text.Length > 0 && text.Length < 400)
                add("جست‌وجو در وب", () => Open("https://www.google.com/search?q=" + Uri.EscapeDataString(text)));
            menu.IsOpen = true;
        }

        private void Open(string address)
        {
            Close();
            try { System.Diagnostics.Process.Start(address); }
            catch (Exception error) { Log.Error("open link", error); }
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            var control = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            var shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            var typing = Search.IsKeyboardFocused;

            if (e.Key == Key.Escape) Close();
            else if (control && e.Key == Key.F) Search.Focus();
            else if (e.Key == Key.Enter) Copy(false);
            else if (typing) return;
            else if (control && e.Key == Key.C) Copy(shift);
            else if (control && e.Key == Key.A) Select(flat);
            else if (e.Key == Key.E) Edit();
            else if (e.Key == Key.T) MoveToolbar();
            else if (e.Key == Key.R) SetRegionMode(!regionArmed);
            else if (e.Key == Key.Tab && System.Windows.Forms.Screen.AllScreens.Length > 1) NextScreen?.Invoke();
            else return;
            e.Handled = true;
        }
    }
}
