using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace PathPipit
{
    internal static class Desktop
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int SHParseDisplayName(string name, IntPtr context, out IntPtr item,
                                                     uint flags, IntPtr attributes);

        [DllImport("shell32.dll")]
        private static extern int SHOpenFolderAndSelectItems(IntPtr item, uint count, IntPtr children, uint flags);

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath(ref Guid folder, uint flags, IntPtr token, out IntPtr path);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern uint GetDriveType(string root);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int command);

        public static bool ActivateExisting()
        {
            using (var current = Process.GetCurrentProcess())
            {
                foreach (Process other in Process.GetProcessesByName(current.ProcessName))
                using (other)
                {
                    if (other.Id == current.Id || other.MainWindowHandle == IntPtr.Zero ||
                        !other.MainWindowTitle.StartsWith("PathPipit  ", StringComparison.Ordinal)) continue;
                    ShowWindow(other.MainWindowHandle, 9);
                    return SetForegroundWindow(other.MainWindowHandle);
                }
            }
            return false;
        }

        public static bool IsNetwork(string path)
        {
            return path.StartsWith(@"\\", StringComparison.Ordinal) || GetDriveType(path.Substring(0, 3)) == 4;
        }

        public static string KnownFolder(string id)
        {
            Guid folder = new Guid(id);
            IntPtr path;
            // KF_FLAG_DONT_VERIFY avoids a network lookup before the user confirms.
            Marshal.ThrowExceptionForHR(SHGetKnownFolderPath(ref folder, 0x4000, IntPtr.Zero, out path));
            try { return Marshal.PtrToStringUni(path); }
            finally { Marshal.FreeCoTaskMem(path); }
        }

        public static void Launch(Location target, bool reveal)
        {
            if (target.Reveal(reveal))
            {
                IntPtr item;
                Marshal.ThrowExceptionForHR(SHParseDisplayName(target.Path, IntPtr.Zero, out item, 0, IntPtr.Zero));
                try { Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(item, 0, IntPtr.Zero, 0)); }
                finally { Marshal.FreeCoTaskMem(item); }
                return;
            }

            string path = target.Kind == Kind.Missing ? target.Parent : target.Path;
            // Recheck in case a file replaced the directory after the preview.
            if (target.Kind != Kind.Document && !Directory.Exists(path))
                throw new Problem("Folder is no longer available.", "資料夾已無法使用。");
            if (target.Kind == Kind.Document && !File.Exists(path))
                throw new Problem("File is no longer available.", "檔案已無法使用。");
            using (Process.Start(new ProcessStartInfo
            {
                FileName = path, UseShellExecute = true, Verb = "open", ErrorDialog = false
            })) { }
        }
    }
}
