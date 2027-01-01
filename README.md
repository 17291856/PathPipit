# PathPipit

[繁體中文](README.zh-TW.md) · [Windows download](https://github.com/17291856/PathPipit/releases/latest/download/PathPipit.exe) · [MIT](LICENSE)

Open the path you copied from a chat, an editor or a Markdown link. Press **Enter** to open the item or **Ctrl + Enter** to select it in File Explorer. If a file has moved, PathPipit offers the closest folder that still exists.

![PathPipit with the paste field, three folder shortcuts and language switch](docs/en.png)

## Run

1. Download **PathPipit.exe** from [Releases](https://github.com/17291856/PathPipit/releases). Keep it wherever you want.
2. Double-click it, paste `%USERPROFILE%` and press Enter. You can also drop a single item into the window.
3. To use Traditional Chinese, click **繁體中文** or press **Ctrl + Shift + L**.

Built for Windows 11 with [the included .NET Framework 4.8 or later](https://learn.microsoft.com/en-us/dotnet/framework/install/on-windows-and-server). A single executable, no Python or installer. The executable is unsigned. Some Windows policies may block unsigned downloads. Keep your protections enabled.

## Paste one location

| Copied text | What happens |
|---|---|
| `"C:\Users\Public"` | Removes the quotes and opens the folder. |
| `[Report](/C:/Work/Q4%20Report.pdf)` | Decodes the file path inside a Markdown link. |
| `file:///C:/Work/Notes%20v2.md` | Converts a file URI to a Windows path. |
| `/mnt/c/Work/notes.md:42:3` | Finds the Windows file. The line and column numbers are discarded. |
| `\\server\share\report.pdf` | Waits for confirmation before querying the share. Check the host before connecting. |

Native paths retain literal percent signs. A filename ending in `#L12` takes precedence over an editor line fragment. The app checks the path and its parents without scanning the directory tree.

**Ctrl + V** pastes. **Ctrl + L** selects the whole field. With an empty field, Enter pastes first. **Esc** closes the window. To add an optional global shortcut, create a desktop shortcut to the executable and set its shortcut key in Properties.

## What opens

- Folders open in Explorer. Common documents, images and media open in the associated Windows application.
- Scripts, executable files, shortcuts, archives and extensions outside the [document list](src/Locations.cs) are only selected in Explorer. Open files only from sources you trust.
- If the exact location is missing, review the proposed parent before opening it.

## Privacy

Read the [privacy policy](docs/Privacy.md) for details and support.

PathPipit reads the clipboard on paste. It keeps no path history, runs no background service and sends no analytics. Switching languages saves only `en` or `zh-TW` in `%LOCALAPPDATA%\PathPipit\language.txt`. Remove that file to restore automatic language selection. Windows, network shares, sync providers and applications you launch may process filenames or contents.

## Code signing policy

[Signing status, responsibilities and release checks](docs/Code-signing.md). PathPipit v0.3.0 is unsigned. The application for free code signing is pending.

## Build and test

On a 64-bit Windows desktop with .NET Framework 4.8 or later, run the following in PowerShell at the repository root.

```powershell
.\build.ps1 -Test
```

The script uses the framework C# compiler and WPF assemblies. The output is `bin\PathPipit.exe`. Tests check literal paths, stale input, file actions, bilingual UI, and standalone startup with only the Windows system directory on PATH. They use temporary files and open a test window. No NuGet packages are needed.
