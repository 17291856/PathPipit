using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Shape = System.Windows.Shapes.Path;

namespace PathPipit
{
    internal sealed class Launcher
    {
        private enum Mode { Home, Invalid, Network, Checking, Ready, Retry, Failed }
        private enum Request { None, Open, Reveal }
        private const string Arrow = "M2 13H18V5 M7 8L2 13L7 18";
        private const string Paste = "M6 4H3V19H18V4H15 M7 2H14V7H7Z";
        private const string Folder = "M2 17V4H8L11 7H19V17Z M2 9H19";
        private const string FileIcon = "M4 2H12L17 7V19H4Z M12 2V7H17 M7 11H14 M7 15H12";
        private const string Warning = "M1.5 10.5A9 9 0 1 1 19.5 10.5A9 9 0 1 1 1.5 10.5 M10.5 5.7V11 M10.5 14V14.6";
        private static readonly SemaphoreSlim Slots = new SemaphoreSlim(4);
        private static readonly Brush Blue = BrushOf("#3155E7"), Sky = BrushOf("#E7EDFF");
        private static readonly Brush Amber = BrushOf("#985203"), Sand = BrushOf("#FFF1D7");
        private static readonly Brush Ink = BrushOf("#192744");

        public readonly Window View;
        private readonly TextBox input;
        private readonly string preference;
        private readonly Action<Location, bool> launch;
        private bool zh, saved = true, closed;
        private int revision;
        private Mode mode;
        private Request pending;
        private Problem problem;
        private string normalized;
        private Location target;

        internal Launcher(string settings, Action<Location, bool> action)
        {
            preference = settings;
            launch = action;
            zh = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
            try
            {
                string choice = File.ReadAllText(settings).Trim();
                if (choice == "en" || choice == "zh-TW") zh = choice == "zh-TW";
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            using (Stream stream = typeof(Launcher).Assembly.GetManifestResourceStream("Window.xaml"))
                View = (Window)XamlReader.Load(stream);
            View.Width = Math.Min(710, SystemParameters.WorkArea.Width - 20);
            input = Get<TextBox>("Input");
            input.TextChanged += delegate { Change(); };
            input.CommandBindings.Add(new CommandBinding(ApplicationCommands.Paste,
                (s, e) => { PasteClipboard(); e.Handled = true; }, (s, e) => e.CanExecute = true));
            Get<Button>("Go").Click += delegate { Confirm(false); };
            Get<Button>("Locate").Click += delegate { Confirm(true); };
            Get<Button>("Clear").Click += delegate { input.Clear(); input.Focus(); };
            Get<Button>("Switch").Click += delegate { SwitchLanguage(); };
            foreach (string name in new[] { "Desktop", "Downloads", "Documents" })
                Get<Button>(name).Click += Quick;
            View.PreviewKeyDown += KeyDown;
            View.PreviewDragOver += DragOver;
            View.PreviewDrop += Drop;
            View.ContentRendered += delegate { input.Focus(); };
            View.Closed += delegate { closed = true; revision++; };
            Localize();
            Change();
        }

        private T Get<T>(string name) where T : class { return (T)View.FindName(name); }
        private string T(string en, string tw) { return zh ? tw : en; }
        private static Visibility Visible(bool show) { return show ? Visibility.Visible : Visibility.Collapsed; }
        private static Brush BrushOf(string hex)
        {
            var brush = (Brush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze();
            return brush;
        }

        private void Label(string key, string en, string tw)
        {
            Get<TextBlock>(key).Text = T(en, tw);
        }

        private void Menu(ContextMenu menu, string en, string tw, string hint, Action action)
        {
            var item = new MenuItem { Header = T(en, tw), InputGestureText = hint };
            item.Click += delegate { action(); };
            menu.Items.Add(item);
        }

        private void Localize()
        {
            View.Title = T("PathPipit  ·  Open a path", "PathPipit  ·  路徑直達");
            Label("Placeholder", "Paste a path or drop a file or folder", "貼上路徑，或拖入檔案與資料夾");
            Label("Quick", "Quick access", "快速前往");
            Label("DesktopLabel", "Desktop", "桌面");
            Label("DownloadsLabel", "Downloads", "下載");
            Label("DocumentsLabel", "Documents", "文件");
            Label("SwitchLabel", "繁體中文", "English");
            Label("LocateLabel", "Show in folder", "顯示位置");
            Label("Hint", "Ctrl + V  Paste       Enter  Confirm       Esc  Close", "Ctrl + V  貼上　　 Enter  確認　　 Esc  關閉");
            if (!saved) Label("Hint", "Language changed for this session only", "無法儲存語言偏好，本次仍可使用。");
            AutomationProperties.SetName(input, T("File or folder path", "檔案或資料夾路徑"));
            AutomationProperties.SetName(Get<Button>("Clear"), T("Clear", "清除"));
            foreach (string name in new[] { "Desktop", "Downloads", "Documents", "Switch", "Locate" })
                AutomationProperties.SetName(Get<Button>(name), Get<TextBlock>(name + "Label").Text);
            Get<Button>("Clear").ToolTip = T("Clear", "清除");
            var menu = new ContextMenu();
            Menu(menu, "Paste", "貼上", "Ctrl+V", PasteClipboard);
            Menu(menu, "Copy", "複製", "Ctrl+C", input.Copy);
            Menu(menu, "Select all", "全選", "Ctrl+A", input.SelectAll);
            Menu(menu, "Clear", "清除", "", input.Clear);
            input.ContextMenu = menu;
        }

        private void SwitchLanguage()
        {
            zh = !zh;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(preference));
                File.WriteAllText(preference, zh ? "zh-TW" : "en");
                saved = true;
            }
            catch (IOException) { saved = false; }
            catch (UnauthorizedAccessException) { saved = false; }
            Localize();
            Render();
            input.Focus();
        }

        private void Go(string label, string shape)
        {
            Get<TextBlock>("GoLabel").Text = label;
            Get<Shape>("GoIcon").Data = Geometry.Parse(shape);
            AutomationProperties.SetName(Get<Button>("Go"), label);
        }

        private void Detail(string title, string subtitle, string icon, bool warn = false, bool reveal = false)
        {
            var heading = Get<TextBlock>("Heading");
            heading.Text = title;
            heading.ToolTip = title;
            heading.Foreground = warn ? Amber : Ink;
            var sub = Get<TextBlock>("Subline");
            sub.Text = subtitle;
            sub.ToolTip = subtitle;
            var glyph = Get<Shape>("BadgeIcon");
            glyph.Data = Geometry.Parse(icon);
            glyph.Stroke = warn ? Amber : Blue;
            Get<Border>("Badge").Background = warn ? Sand : Sky;
            Get<Button>("Locate").Visibility = Visible(reveal);
        }

        private void Render()
        {
            Get<TextBlock>("Placeholder").Visibility = Visible(input.Text.Length == 0);
            Get<Button>("Clear").Visibility = Visible(input.Text.Length > 0);
            Get<Grid>("Shortcuts").Visibility = Visible(mode == Mode.Home);
            Get<Grid>("Preview").Visibility = Visible(mode != Mode.Home);
            switch (mode)
            {
                case Mode.Home:
                    Go(T("Paste", "貼上"), Paste);
                    break;
                case Mode.Network:
                    Go(T("Connect", "確認連線"), Arrow);
                    Detail(T("Connect to this network location?", "這是網路位置，確認後才會連線"), normalized, Warning, true);
                    break;
                case Mode.Checking:
                    Go(T("Open", "開啟"), Arrow);
                    Detail(T("Checking path…", "正在確認位置"), normalized, Folder);
                    break;
                case Mode.Invalid:
                    Go(T("Paste", "重貼"), Paste);
                    Detail(problem.Text(zh), T("Edit the path or paste one item.", "請修改路徑，或重新貼上單一項目。"), Warning, true);
                    break;
                case Mode.Retry:
                case Mode.Failed:
                    Go(T("Retry", "重試"), Arrow);
                    Detail(problem.Text(zh), T("Check the path or press Enter to retry.", "請檢查路徑，或按 Enter 重試。"),
                           Warning, true, mode == Mode.Failed && target != null && target.Kind == Kind.Document);
                    break;
                case Mode.Ready:
                    if (target.Kind == Kind.Missing)
                    {
                        Go(T("Open folder", "開啟上層"), Arrow);
                        Detail(T("Can't find “" + target.Name + "”", "找不到「" + target.Name + "」"),
                               T("Closest folder    ", "最近的資料夾　") + target.Parent, Warning, true);
                    }
                    else if (target.Kind == Kind.Select)
                    {
                        Go(T("Show in folder", "顯示位置"), Arrow);
                        Detail(target.Name, T("Show only, no launch    ", "僅選取，不執行　") + target.Parent, FileIcon);
                    }
                    else
                    {
                        bool root = target.Parent == target.Path;
                        Go(T("Open", "開啟"), Arrow);
                        Detail(target.Name, root ? T("Drive or share", "磁碟或共用資料夾") : target.Parent,
                               target.Kind == Kind.Folder ? Folder : FileIcon, false, !root);
                    }
                    break;
            }
        }

        private void KeyDown(object sender, KeyEventArgs e)
        {
            var mods = Keyboard.Modifiers;
            if (e.Key == Key.Escape) View.Close();
            else if (e.Key == Key.L && mods == (ModifierKeys.Control | ModifierKeys.Shift)) SwitchLanguage();
            else if (e.Key == Key.L && mods == ModifierKeys.Control) { input.Focus(); input.SelectAll(); }
            else if ((e.Key == Key.V && mods == ModifierKeys.Control) ||
                     (e.Key == Key.Insert && mods == ModifierKeys.Shift)) PasteClipboard();
            else if (e.Key == Key.Enter && (input.IsKeyboardFocused || mods == ModifierKeys.Control))
                Confirm(mods == ModifierKeys.Control);
            else return;
            e.Handled = true;
        }

        private void DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText)
                ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            ReceiveData(e.Data);
        }

        private void PasteClipboard()
        {
            try { ReceiveData(Clipboard.GetDataObject()); }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                Reject(new Problem("Clipboard busy. Try again.", "剪貼簿忙碌中，請再試一次。"));
            }
        }

        internal void ReceiveData(IDataObject data)
        {
            if (data != null && data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length != 1) { Reject(OneItem()); return; }
                Receive(files[0]);
                return;
            }
            string text = data == null ? null : data.GetData(DataFormats.UnicodeText) as string;
            if (string.IsNullOrWhiteSpace(text)) Reject(new Problem("No path to paste.", "沒有可以貼上的路徑。"));
            else Receive(text);
        }

        private static Problem OneItem()
        {
            return new Problem("Use one file or folder at a time.", "請一次拖入一個檔案或資料夾。");
        }

        private void Reject(Problem error)
        {
            input.Clear();
            problem = error;
            mode = Mode.Invalid;
            Render();
            input.Focus();
        }

        internal void Receive(string raw)
        {
            string text = raw.Trim();
            try { text = Locations.Normalize(text); }
            catch (Problem ex)
            {
                if (text.Length > 32767 || text.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
                {
                    Reject(ex);
                    return;
                }
            }
            catch (Exception) { Reject(Invalid()); return; }
            if (input.Text == text) Change();
            else input.Text = text;
            input.Focus();
            input.CaretIndex = input.Text.Length;
            input.ScrollToEnd();
        }

        private static Problem Invalid()
        {
            return new Problem("Unable to read this path.", "無法辨認路徑，請檢查輸入內容。");
        }

        private void Quick(object sender, RoutedEventArgs e)
        {
            try
            {
                Receive(Desktop.KnownFolder((string)((Button)sender).Tag));
                if (mode == Mode.Checking || mode == Mode.Ready) Confirm(false);
            }
            catch (Exception)
            {
                Reject(new Problem("Windows folder unavailable.", "無法取得這個系統資料夾。"));
            }
        }

        private void Change()
        {
            revision++;
            pending = Request.None;
            target = null;
            if (input.Text.Length == 0) { mode = Mode.Home; Render(); return; }
            try
            {
                normalized = Locations.Normalize(input.Text);
                if (Desktop.IsNetwork(normalized)) { mode = Mode.Network; Render(); }
                else Check(normalized);
            }
            catch (Problem ex) { problem = ex; mode = Mode.Invalid; Render(); }
            catch (Exception) { problem = Invalid(); mode = Mode.Invalid; Render(); }
        }

        // Editing invalidates both the pending Enter and all older worker results.
        private void Check(string path)
        {
            int mine = revision;
            mode = Mode.Checking;
            Render();
            // Command-line input can arrive before Application.Run installs the
            // WPF synchronization context. Start every async lookup on the dispatcher.
            View.Dispatcher.BeginInvoke(DispatcherPriority.Normal,
                new Action(() => Lookup(path, mine)));
        }

        private async void Lookup(string path, int mine)
        {
            await Task.Delay(70);
            if (mine != revision || closed) return;
            try
            {
                if (!Slots.Wait(0))
                    throw new Problem("Other locations are still loading.", "其他位置仍在等待回應，請稍後重試。");
                Location result;
                try { result = await Task.Run(() => Locations.Find(path)); }
                finally { Slots.Release(); }
                if (mine != revision || closed) return;
                target = result;
                mode = Mode.Ready;
            }
            catch (Exception ex)
            {
                if (mine != revision || closed) return;
                problem = ex as Problem ?? new Problem("Can't read this location. Check the drive or network.",
                                                       "讀取失敗，請確認磁碟或網路連線。");
                mode = Mode.Retry;
            }
            Request requested = pending;
            pending = Request.None;
            Render();
            if (requested != Request.None && mode == Mode.Ready && target.Kind != Kind.Missing)
                Open(requested == Request.Reveal);
        }

        internal void Confirm(bool reveal)
        {
            switch (mode)
            {
                case Mode.Home:
                case Mode.Invalid: PasteClipboard(); break;
                case Mode.Network: Check(normalized); break;
                case Mode.Checking: pending = reveal ? Request.Reveal : Request.Open; break;
                case Mode.Retry: Change(); break;
                case Mode.Failed:
                case Mode.Ready: Open(reveal); break;
            }
        }

        private void Open(bool reveal)
        {
            try { launch(target, reveal); View.Close(); }
            catch (Exception ex)
            {
                mode = Mode.Failed;
                problem = ex as Problem ?? new Problem("Can't open this item. Check your default app.",
                                                       "無法開啟，請確認預設應用程式。");
                Render();
            }
        }

        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length == 0 && Desktop.ActivateExisting()) return;
            var app = new Application();
            string setting = Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData), "PathPipit", "language.txt");
            var launcher = new Launcher(setting, Desktop.Launch);
            if (args.Length == 1) launcher.Receive(args[0]);
            if (args.Length > 1) launcher.Reject(OneItem());
            app.Run(launcher.View);
        }
    }
}
