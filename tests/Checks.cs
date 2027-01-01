using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PathPipit
{
    internal static class Checks
    {
        private static int passed;
        private static void Expect(bool result, string label)
        {
            if (!result) throw new Exception(label);
            Console.WriteLine("PASS " + label);
            passed++;
        }

        private static void Reject(string path)
        {
            try { Locations.Normalize(path); }
            catch (Problem) { Expect(true, "Rejected " + path.Replace("\n", " / ")); return; }
            throw new Exception("Should have rejected " + path);
        }

        private static void Match(string input, string wanted)
        {
            string actual = Locations.Normalize(input);
            Expect(actual == wanted, "Normalize " + input + " -> " + actual);
        }

        private static void Paths(string folder, string file)
        {
            Match("\"C:\\Files\\A & B [2], 3.txt\"", @"C:\Files\A & B [2], 3.txt");
            Match("路徑：『D:/會議/中文.mp4』", @"D:\會議\中文.mp4");
            Match(@"Folder path: C:\Reports\old\..\new", @"C:\Reports\new");
            Match(@"File path: C:\Docs\50%20.txt", @"C:\Docs\50%20.txt");
            Match("[File](</C:/Reports/Q4%20(1).md:42:7>)", @"C:\Reports\Q4 (1).md");
            Match("file:///C:/%E6%AA%94%E6%A1%88/test%23v2.md#L4", @"C:\檔案\test#v2.md");
            Match("file://localhost/C:/Report.pdf", @"C:\Report.pdf");
            Match("file://server/share/a%20b.md", @"\\server\share\a b.md");
            Match("/mnt/c/Files/name.txt:21", @"C:\Files\name.txt");
            Match("/mnt/d", @"D:\");
            Match("C:/", @"C:\");
            Match(@"\\server\share\a\..\..\Reports", @"\\server\share\Reports");
            Match(@"%USERPROFILE%\Desktop", Environment.GetEnvironmentVariable("USERPROFILE") + @"\Desktop");
            Match(@"~\Desktop", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\Desktop");
            foreach (string input in new[] {
                "", "   ", "C:", "C:relative", "invoice.pdf", "https://example.com/report",
                "cmd /c dir", @"C:\dir\*.txt", @"C:\NUL.txt", @"C:\COM1", @"C:\test\PRN",
                @"\\?\GLOBALROOT\Device\something", @"\\.\pipe\name", @"\\host", @"\\host\..\file",
                @"C:\x:stream", @"C:\file.exe.", @"%PATHPIPIT_MISSING%\file", "C:\\1\nC:\\2",
                "C:\\a\u202Etxt.exe", "file:///C:/foo%00.exe", "file:///C:/foo%0A.txt"
            }) Reject(input);

            Expect(Desktop.IsNetwork(@"\\example.invalid\test"), "UNC before lookup");
            Expect(Locations.Find(folder).Kind == Kind.Folder, "Directory");
            Location doc = Locations.Find(file);
            Expect(doc.Kind == Kind.Document && doc.Parent == folder && !doc.Reveal(false) && doc.Reveal(true),
                   "Document open and reveal");
            string fragment = file + "#L22-L38";
            Expect(Locations.Find(fragment).Path == file, "Line fragment fallback");
            File.WriteAllText(fragment, "fixture");
            Expect(Locations.Find(fragment).Path == fragment, "Literal file before line fragment");
            File.Delete(fragment);
            Location missing = Locations.Find(Path.Combine(folder, "absent", "報告.pdf"));
            Expect(missing.Kind == Kind.Missing && missing.Parent == folder, "Nearest existing parent");
            foreach (string name in new[] { "app.exe", "run.ps1", "run.bat", "run.cmd", "test.lnk", "app.url",
                                            "script.js", "test.txt.vbs", "file.html", "file.docm", "no_extension" })
            {
                string test = Path.Combine(folder, name);
                File.WriteAllText(test, "");
                Location item = Locations.Find(test);
                Expect(item.Kind == Kind.Select && item.Reveal(false), "Reveal only " + name);
                File.Delete(test);
            }
        }

        private static void Pump(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static void WaitFor(Func<bool> ready)
        {
            var timeout = Stopwatch.StartNew();
            do { Pump(30); } while (!ready() && timeout.ElapsedMilliseconds < 6000);
            if (!ready()) throw new Exception("Timed out waiting for the UI");
        }

        private static void Capture(Window view, string name)
        {
            var content = (FrameworkElement)view.Content;
            view.UpdateLayout();
            var bounds = new Rect(0, 0, content.ActualWidth + 40, content.ActualHeight + 29);
            var visual = new DrawingVisual();
            using (DrawingContext canvas = visual.RenderOpen())
            {
                canvas.DrawRectangle(view.Background, null, bounds);
                canvas.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left,
                    AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute,
                    Viewbox = new Rect(0, 0, content.ActualWidth, content.ActualHeight) }, null,
                    new Rect(20, 19, content.ActualWidth, content.ActualHeight));
            }
            var image = new RenderTargetBitmap((int)bounds.Width * 2, (int)bounds.Height * 2, 192, 192, PixelFormats.Pbgra32);
            image.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            Directory.CreateDirectory(@"bin\screens");
            using (var output = File.Create(@"bin\screens\" + name + ".png")) encoder.Save(output);
        }

        private static void Interface(string folder, string file, string settings)
        {
            var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            int launches = 0;
            bool revealed = false;
            string selected = "";
            Action<Location, bool> record = delegate(Location item, bool reveal) {
                launches++;
                revealed = reveal;
                selected = item.Path;
            };
            File.WriteAllText(settings, "en");
            var app = new Launcher(settings, record);
            Window view = app.View;
            view.Show();
            Pump(120);
            var entry = (TextBox)view.FindName("Input");
            var go = (TextBlock)view.FindName("GoLabel");
            var heading = (TextBlock)view.FindName("Heading");
            var toggle = (Button)view.FindName("Switch");
            var click = new RoutedEventArgs(Button.ClickEvent);
            Expect(go.Text == "Paste" && entry.Text == "", "English startup");
            Capture(view, "en");
            toggle.RaiseEvent(click);
            Pump(60);
            Expect(go.Text == "貼上" && File.ReadAllText(settings) == "zh-TW", "Traditional Chinese preference");
            Capture(view, "zh-TW");
            app.Receive(@"\\example.invalid\share\report.txt");
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(120);
            Expect(go.Text == "Connect" && launches == 0, "Language switch preserves network confirmation");
            app.Receive("a\nb");
            Expect(entry.Text == "" && heading.Text.Contains("one path"), "Reject multiline paste");
            app.Receive(Path.Combine(folder, "absent", "old.txt"));
            app.Confirm(false);
            WaitFor(() => go.Text == "Open folder");
            Expect(launches == 0, "No automatic fallback on quick Enter");
            var data = new DataObject(DataFormats.FileDrop, new[] { file });
            app.ReceiveData(data);
            app.Confirm(false);
            app.Receive(folder);
            WaitFor(() => heading.Text == Path.GetFileName(folder));
            Expect(launches == 0, "Stale open discarded");
            app.ReceiveData(data);
            WaitFor(() => heading.Text == Path.GetFileName(file));
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(go.Text == "開啟" && entry.Text == file, "Drop and bilingual preview");
            app.Confirm(true);
            Expect(selected == file && revealed && launches == 1, "Reveal requested only once");
            var next = new Launcher(settings, record);
            next.View.Show();
            Expect(((TextBlock)next.View.FindName("GoLabel")).Text == "貼上", "Preference persisted");
            next.ReceiveData(new DataObject(DataFormats.UnicodeText, "\"" + file + "\""));
            next.Confirm(false);
            WaitFor(() => launches == 2);
            Expect(selected == file && !revealed, "Pasted document open request");
            application.Shutdown();
        }

        private static void Standalone()
        {
            var start = new ProcessStartInfo(Path.GetFullPath(@"bin\PathPipit.exe"), @"""C:\Windows""")
            {
                UseShellExecute = false, WorkingDirectory = Path.GetTempPath()
            };
            start.EnvironmentVariables["PATH"] = Environment.SystemDirectory;
            using (Process process = Process.Start(start))
            {
                try
                {
                    for (int i = 0; i < 100 && !process.HasExited; i++)
                    {
                        Thread.Sleep(100);
                        process.Refresh();
                        if (process.HasExited) break;
                        if (process.MainWindowTitle.StartsWith("PathPipit")) break;
                    }
                    Thread.Sleep(500);
                    process.Refresh();
                    Expect(!process.HasExited && process.MainWindowTitle.StartsWith("PathPipit") &&
                           process.Responding, "Real EXE startup without Python on PATH");
                }
                finally
                {
                    if (!process.HasExited) { process.CloseMainWindow(); process.WaitForExit(3000); }
                }
            }
        }

        [STAThread]
        public static int Main()
        {
            string folder = Path.Combine(Path.GetTempPath(), "Pipit " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "附件 (2) [1], A & B.txt");
            string settings = Path.Combine(folder, "language.txt");
            try
            {
                File.WriteAllText(file, "PathPipit test");
                Paths(folder, file);
                Standalone();
                Interface(folder, file, settings);
                Console.WriteLine("Total checks passed: " + passed);
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); return 1; }
            finally
            {
                File.Delete(file);
                File.Delete(settings);
                if (Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
            }
        }
    }
}
