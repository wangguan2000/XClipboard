# X Clipboard user guide

[Project home](../README.md) · [中文](guide.zh-CN.md) · [Download v1.3.0](https://github.com/wangguan2000/XClipboard/releases/tag/v1.3.0)

## Upgrading from 1.0, 1.1 or 1.2

Right-click the old tray icon and choose **Quit**. Run the new installer over the previous version, or replace the portable EXE. Your saved history, hotkeys, theme, language and window size stay with your Windows account. If you move the EXE, turn off **Start at sign-in** before moving it and turn it back on from the new location.

## 1. Choose a build

- **Portable** — Save `XClipboard-Portable.exe` to a permanent local folder and double-click it. The EXE runs directly. History stays in your Windows profile.
- **Installer** — Open `XClipboard-Setup.exe`. Review the location and choose whether to add a desktop shortcut. It installs in `%LOCALAPPDATA%\Programs\XClip` for the current user without administrator privileges.

Both builds share the same settings and history. Only one instance runs in a sign-in session. Quit from the tray before switching builds. On first launch, open the gear menu and select **English** in the row labeled **语言**. The installer has its own language switch.

## 2. Search notes and screenshots

Press **Ctrl + Alt + V** to open the panel. Press **Ctrl + F** to focus the field below the categories. Use the × inside the field or **Esc** to clear the query. Hiding the panel clears it too.

- The search covers complete text, including words beyond the visible preview. It ignores case. Enter `coast camera` to find items containing both words.
- Search **All**, or switch to **Text** or **Images** to narrow the results without losing your query. Selecting an image uses its original pixels, even if you found it by its text.
- Windows reads saved and newly copied images in the background. More results may appear as indexing completes. Long screenshots, blurry letters and handwriting may yield incorrect or missing results.
- Hover over the search field to check which OCR languages are available. These are independent of the interface language. The app never downloads language packs. Restart it after adding a language in Windows. Without an OCR pack you can still search plain text and previously indexed images.
- Search covers only the history this app captured. The first search of a large collection may take longer.

## 3. Pin items and protect them during cleanup

Right-click a card or its corresponding mark on the left and choose **Pin**. A blue pin marks the item. The most recently pinned items appear first, including in search results. Pins survive a restart. Choose **Unpin** to restore chronological order.

**Clean up → Select all** or **Ctrl + A** selects only unpinned items in the current view. To delete a pinned item, select it individually after using Select all, or right-click the card and choose **Delete**. A confirmation warns you when a selection contains pins. Using Select all again deselects any manually checked pins.

## 4. Resize the panel

Drag an edge or corner to resize. Drag an empty part of the title bar to move the panel. Text, emoji, icons and images scale together. Wider panels show more of each line, and taller panels show more cards.

The initial size is 404 × 530 and the minimum is 344 × 450 in Windows logical units, including the frame. At 150% scaling these correspond to 606 × 795 and 516 × 675 pixels. The panel fits smaller work areas when necessary.

**Ctrl + Plus / Minus** adjusts the scale. **Ctrl + 0** restores the default size. The panel remembers its last windowed dimensions. Double-click the title bar, use the full-screen button or press **F11** to toggle full screen. **Esc** also restores the window. A hidden panel reopens in windowed mode.

## 5. Browse with the left-hand marks

Each mark points to one item in the current category or search. Hover to expand it and dim nearby cards. The counter shows your position. When Windows animations are disabled, the preview switches immediately.

Click a mark or drag along the marks to select an item without changing the system clipboard. Click the card or press **Enter** to use it. The copy icon copies without pasting. In Clean up, a mark toggles the corresponding checkbox.

For long lists, the rail shows a continuous range of items. Scroll over it, hold **Ctrl** while scrolling to move by page, or drag toward the top or bottom to keep browsing. The scrollbar on the right stays in sync.

## 6. Appearance, language and shortcuts

- In **Settings → Appearance**, choose Light, Dark or System. System follows the Windows app color mode.
- Choose 中文, English, 日本語 or 한국어 under **Language**. The change applies immediately and leaves your copied content intact.
- While running, X Clipboard records supported plain text, emoji, screenshots, PNGs and bitmaps. Two separate copies of the same content create two entries. Restoring an item from X Clipboard does not create a duplicate. History has no automatic expiry.
- In **Show panel**, set a shortcut using Ctrl or Alt with a letter, digit, Space or F1–F11. Shift is optional. Ctrl + C, Ctrl + X and Ctrl + V stay available to Windows.
- **Use Win + V** and **Start at sign-in** are off by default. The Win + V override lasts only while the app is running. It does not change the Windows clipboard history setting. Other hotkey utilities may conflict.
- Click a card to paste into the previous window. If automatic paste is unavailable, use **Ctrl + V**. This can happen across privilege levels or in remote desktop sessions. Turn off **Paste on click** to copy only.
- Use the left and right arrows to switch categories, up and down to select, Enter to use an item and Esc to go back or hide. The window's × hides it to the tray. Right-click the tray icon to pause, resume or quit. Pausing lasts for the current session.

## 7. Storage, deletion and uninstall

Settings shows the storage used by history and opens `%LOCALAPPDATA%\XClip\History`. The parent folder contains `preferences.dat` and `panel.size`.

Right-click an item and select the red **Delete** action, or select it and press **Delete**. Confirm or press **Esc** to cancel. Right-clicking an item during bulk cleanup only targets that item.

To clear everything, clear the search, switch to **All**, then choose **Clean up → Select all** and manually check any pins you also want to delete. Switching categories resets selection. Deletion cannot be undone. It only affects X Clipboard's stored history. It leaves the current system clipboard, Windows history and other apps' records alone.

Quit from the tray and uninstall under **Windows Settings → Apps → Installed apps**. Uninstalling keeps your settings and history. Clear your history in the app first if you want to remove it. A temporary file may remain in the Windows temp directory. For the portable build, turn off startup, quit and remove the EXE.

## 8. Privacy and limits

- The app has no upload, sync, telemetry or online update features. Windows has its own independent clipboard sync setting under **System → Clipboard**.
- History files (`.xclip`) and recognized words (`.xocr`) are encrypted with Windows DPAPI for the current user. A separate file (`.xpin`) records pin status. Removing an image also removes its OCR cache. The app uses protected process memory for its warm search cache and writes no plain-text search index.
- File times, types, sizes and pin status remain visible. Software running under your Windows account may still decrypt the data. Moving files to a different account or reinstalling Windows may make them unreadable.
- Some clipboard formats ask applications to exclude their contents from history. The app respects supported exclusions but cannot identify every password or one-time code. Use **Pause capture** before handling sensitive data. Check storage periodically as history grows.
- Each text entry is limited to 8 MiB in UTF-16 including the terminator. PNG input is limited to 64 MiB, images to 16,777,216 pixels and each edge to 32,768 pixels. Rich text formatting and file operations in Explorer are outside the supported formats.
- The app only captures while it is running and recording. A busy clipboard, very rapid changes, full disk, oversized item or sudden shutdown may prevent a write from completing. Normal exit gives pending work time to finish.

## Verify a download

The two EXEs are unsigned. Windows may identify the publisher as unknown. In PowerShell, run the line for the file you downloaded. Compare the output with [SHA256SUMS.txt](https://github.com/wangguan2000/XClipboard/releases/download/v1.3.0/SHA256SUMS.txt). If the values differ, do not run the file.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\XClipboard-Portable.exe
Get-FileHash -Algorithm SHA256 -LiteralPath .\XClipboard-Setup.exe
```

## Windows references

- [Using the clipboard](https://support.microsoft.com/en-us/windows/apps/using-the-clipboard)
- [CryptProtectData](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata)
- [SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput)
