# 路徑直達 · PathPipit

[English](README.md) · [下載 Windows 版](https://github.com/17291856/PathPipit/releases/latest/download/PathPipit.exe) · [MIT 授權](LICENSE)

從聊天、編輯器或 Markdown 連結複製一條路徑，貼上後按 **Enter** 開啟，按 **Ctrl + Enter** 在檔案總管選取。檔案搬走了，可以直接回到最近還在的上層資料夾。

![路徑直達的貼上欄、三個常用資料夾和語言切換](docs/zh-TW.png)

## 開始使用

1. 從 [Releases](https://github.com/17291856/PathPipit/releases) 下載 **PathPipit.exe** 到想放的位置。
2. 雙擊啟動，試著貼上 `%USERPROFILE%` 後按 Enter。也可以直接拖入一個檔案或資料夾。
3. 按右下角的 **English** 或 **Ctrl + Shift + L** 切換語言。

適用 Windows 11，使用[系統內建的 .NET Framework 4.8 以上版本](https://learn.microsoft.com/en-us/dotnet/framework/install/on-windows-and-server)。只需一個執行檔，免裝 Python。本版尚未數位簽章，部分 Windows 應用程式控管原則可能阻擋執行。請保留原有防護。

## 一次貼一個位置

| 複製的文字 | 處理方式 |
|---|---|
| `"C:\Users\Public"` | 自動移除引號，開啟資料夾。 |
| `[報告](/C:/Work/Q4%20Report.pdf)` | 取出 Markdown 連結中的路徑，還原空格。 |
| `file:///C:/Work/Notes%20v2.md` | 將檔案連結轉成 Windows 路徑。 |
| `/mnt/c/Work/notes.md:42:3` | 轉成 Windows 檔案位置，忽略行號與欄號。 |
| `\\server\share\report.pdf` | 確認後才查詢網路分享。連線前請核對主機名稱。 |

一般路徑中的百分比符號會保留。檔名真的以 `#L12` 結尾時，優先使用完整檔名。工具只查目標及其上層資料夾，無須掃描整顆硬碟。

按 **Ctrl + V** 貼上，**Ctrl + L** 全選，**Esc** 關閉。輸入欄空白時按一次 Enter 會先貼上。需要全域熱鍵時，可為 EXE 建立桌面捷徑，在捷徑的內容中設定快速鍵。

## 開啟方式與隱私

- 資料夾會在檔案總管開啟。常見文件、圖片和影音檔交由 Windows 預設程式開啟。
- 程式、腳本、捷徑、壓縮檔及[清單](src/Locations.cs)以外的類型只會在檔案總管選取。只開啟可信來源的檔案。
- 貼上時才讀剪貼簿，沒有路徑歷史、背景服務或使用分析。切換語言只會將 `en` 或 `zh-TW` 寫到 `%LOCALAPPDATA%\PathPipit\language.txt`。刪除此檔即可恢復自動判斷。
- Windows、網路分享、同步服務及開啟檔案的程式仍可能處理檔名或內容。

詳見[隱私權政策](docs/Privacy.md)與[程式碼簽章政策（Code signing policy）](docs/Code-signing.md)。免費簽章申請正在等候審核，v0.3.0 尚未簽章。

## 自行建置與驗證

在已安裝 .NET Framework 4.8 以上的 64 位元 Windows 桌面環境，從專案根目錄開啟 PowerShell，執行下列指令。

```powershell
.\build.ps1 -Test
```

輸出為 `bin\PathPipit.exe`。使用系統的 C# 編譯器和 WPF，不需要下載 NuGet 套件。測試會建立暫存檔並短暫開啟視窗，檢查中英文介面、路徑處理、快速換貼和執行檔啟動。
