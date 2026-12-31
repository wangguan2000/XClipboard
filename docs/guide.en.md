# X Clipboard 1.5.4 user guide

[Project home](../README.md) · [中文](guide.zh-CN.md) · [Repository](https://github.com/wangguan2000/XClipboard)

## Display style in v1.5.4

Open Settings and select **Flat** or **Liquid Glass** under **Display style**. Changes take effect immediately and persist between sessions. New installations and upgrades start with Liquid Glass until you choose a style.

Flat uses pill-shaped tabs, a rounded search field and solid cards. Light mode pairs white cards with a pale gray background. Dark mode uses slate tones. Selected controls stay blue. The icon still follows the Windows accent. Both styles support Light, Dark and System independently of your language, shortcuts and history.

## Window and image preview changes in v1.5.3

The clipboard panel, Settings and image viewer no longer have a full-screen button. F11 and double-clicking the title bar no longer switch to full screen. Drag an edge or corner to resize the window, or press **Ctrl + 0** to restore the default size. In the image viewer, the wheel still zooms and a double-click switches between fit and actual size.

## Using Start and Windows Search in v1.5.2

Press Win + V or your custom shortcut in Start or Windows Search. The panel looks for free space beside the system window. It may shrink temporarily without changing your saved size. Click a card with the mouse or press the shortcut again to dismiss the panel. Using X Clipboard's own search box or settings moves focus to the app.

In this side view, automatic paste requires the original system window to remain in front and Paste on click to be enabled. When there is no room, X Clipboard tries to take focus. This may dismiss Windows Search. Use the copy icon and press Ctrl + V back in the search box.

### If Win + V still opens Windows clipboard history

1. Open Settings from the tray, enable **Use Win + V**, keep Settings in front and press Win + V. **Win + V received** confirms that the app received that keypress.
2. If Windows history appears, close it and choose **Admin help**. Check the app path in the Windows prompt, approve with the same account and test again. The helper handles only Win + V and has no clipboard logic. The main app keeps its original permissions.
3. Choose **Stop help** to return to standard mode. Turning off Win + V or quitting also stops the helper. Each launch starts in standard mode, including at sign-in. If approval is unavailable or another utility or policy interferes, use your custom shortcut, initially Ctrl + Alt + V. Elevated apps may still require manual paste.

## Opening the panel and confirming copies in v1.5.1

At launch or when you press Win + V or your custom shortcut, the panel opens above and to the right of the pointer. If space is tight above, it opens below and to the right. Near the right edge it flips to the left. If neither side fits, it uses the edge with more space. Even if the pointer lands on the history rail, the list opens at the top. Move the pointer to preview a record. Clicks and the scroll wheel work immediately.

Use the copy button in the upper right of a card to copy without pasting. A green check appears only after a successful copy and resets after about two seconds. The image viewer uses the same feedback. If a copy fails, the original icon stays in place and the app displays a warning.

## Liquid glass controls in v1.5.0

The highlight slides between categories, appearance options and languages, including in the installer. Press a switch to stretch its thumb, then release to see it glide as the track changes color. You can change your selection again before the animation ends.

Controls follow **Windows Settings → Accessibility → Visual effects → Animation effects**. Turn this off for instant switching. The app draws these effects locally without downloading components.

## Upgrading from versions 1.0 through 1.5.3

Right-click the old tray icon and choose **Quit**. Run the new installer over the previous version, or replace the portable EXE. Your saved history, hotkeys, theme, language and window size stay with your Windows account. If you move the EXE, turn off **Start at sign-in** before moving it and turn it back on from the new location.

## 1. Choose a build

- **Portable** — Save `XClipboard-Portable.exe` to a permanent local folder and double-click it. The EXE runs directly. History stays in your Windows profile.
- **Installer** — Open `XClipboard-Setup.exe`. Review the location and choose whether to add a desktop shortcut. It installs in `%LOCALAPPDATA%\Programs\XClip` for the current user without administrator privileges.

**Missing desktop icon?** Press Win + D, click an empty area of the desktop and press F5. If the icon is still missing, quit X Clipboard from the tray, run the v1.5.4 installer, select **Create a desktop shortcut** and click **Install**. The installer creates a missing shortcut or refreshes the existing icon. Your history and settings stay in place. If the icon is already visible, you can skip reinstalling.

Both builds share the same settings and history. Only one instance runs in a sign-in session. Quit from the tray before switching builds. On first launch, open the gear menu and select **English** in the row labeled **语言**. The installer has its own language switch.

## 2. Search notes and screenshots

Press **Ctrl + Alt + V** to open the panel. Press **Ctrl + F** to focus the field below the categories. Use the × inside the field or **Esc** to clear the query. Hiding the panel clears it too.

- The search covers complete text, including words beyond the visible preview. It ignores case. Enter `coast camera` to find items containing both words.
- Search **All**, or switch to **Text** or **Images** to narrow the results without losing your query. Selecting an image uses its original pixels, even if you found it by its text.
- Windows reads saved and newly copied images in the background. More results may appear as indexing completes. Long screenshots, blurry letters and handwriting may yield incorrect or missing results.
- Hover over the search field to check which OCR languages are available. These are independent of the interface language. The app never downloads language packs. Restart it after adding a language in Windows. Without an OCR pack you can still search plain text and previously indexed images.
- Search covers only the history this app captured. The first search of a large collection may take longer.

### Preview an image

Double-click an image card to open the original. Opening a preview leaves the system clipboard alone. Press Esc or click the back arrow to return to the same category and results. During cleanup, clicking a card only changes the selection.

- Point at a detail and roll the mouse wheel to zoom. Drag with the left button or use the arrow keys to pan.
- Use + and − to zoom around the center. Press 1 or click the percentage for actual pixels. Press 0 to fit the image to the window. Double-click inside the preview to switch between fit and actual size.
- A single click on an image card waits for the Windows double-click interval before copying or pasting. Click the copy icon on the card or in the viewer to copy the original immediately. Ctrl + C also copies the original in the viewer.

### Text display and image search

The app uses grayscale text smoothing throughout the panel, search field, context menus, settings, image controls, tray menu and installer. Windows draws native notifications and title bars. Image pixels and the text on your clipboard stay unchanged.

Text cards and search results share a default type size of 16 device-independent pixels and a line height of 24. Text adjusts to the panel size and display scale. Press Ctrl + Plus to enlarge the panel or Ctrl + 0 to restore its default size.

Right-click an image card to pin, unpin or delete it. Words inside images remain searchable locally. Copying an image puts the original picture on the clipboard. Version 1.5.4 can reuse image indexes from 1.4.0 through 1.5.3.

## 3. Pin items and protect them during cleanup

Right-click a card or its corresponding mark on the left and choose **Pin**. A blue pin marks the item. The most recently pinned items appear first, including in search results. Pins survive a restart. Choose **Unpin** to restore chronological order.

**Clean up → Select all** or **Ctrl + A** selects only unpinned items in the current view. To delete a pinned item, select it individually after using Select all, or right-click the card and choose **Delete**. A confirmation warns you when a selection contains pins. Using Select all again deselects any manually checked pins.

## 4. Resize the panel

Drag an edge or corner to resize. Drag an empty part of the title bar to move the panel. Text, emoji, icons and images scale together. Wider panels show more of each line, and taller panels show more cards.

The initial size is 404 × 530 and the minimum is 344 × 450 in Windows logical units, including the frame. At 150% scaling these correspond to 606 × 795 and 516 × 675 pixels. The panel fits smaller work areas when necessary.

**Ctrl + Plus / Minus** adjusts the scale. **Ctrl + 0** restores the default size. The panel remembers its last size.

## 5. Browse with the left-hand marks

Each mark points to one item in the current category or search. Hover to expand it and dim nearby cards. The counter shows your position. When Windows animations are disabled, the preview switches immediately.

Click a mark or drag along the marks to select an item without changing the system clipboard. Click the card or press **Enter** to use it. The copy icon copies without pasting. In Clean up, a mark toggles the corresponding checkbox.

For long lists, the rail shows a continuous range of items. Scroll over it, hold **Ctrl** while scrolling to move by page, or drag toward the top or bottom to keep browsing. The scrollbar on the right stays in sync.

## 6. Appearance, language and shortcuts

- Change the accent under **Windows Settings → Personalization → Colors**. With Liquid Glass, the dot next to **Appearance** shows the Windows color. Icons, tabs, pins, switches and search highlights adapt to it. In Flat, the dot and controls stay blue. Delete stays red.
- Choose **System** in X Clipboard to follow the Windows app light or dark mode. Select **Light** or **Dark** to keep the brightness fixed. The accent still updates, even when the app is hidden in the tray.
- The installed edition refreshes the desktop and Start menu shortcuts created by the installer. It leaves manually chosen icons alone and keeps deleted shortcuts deleted. If the app was closed, it updates the icons on its next launch. Click the desktop and press F5 if Explorer still shows an old icon.
- Both EXE files keep the original blue icon. The portable edition only updates its running interface and icons.
- Choose 中文, English, 日本語 or 한국어 under **Language**. The change applies immediately and leaves your copied content intact.
- While running, X Clipboard records supported plain text, emoji, screenshots, PNGs and bitmaps. Two separate copies of the same content create two entries. Restoring an item from X Clipboard does not create a duplicate. History has no automatic expiry.
- In **Show panel**, set a shortcut using Ctrl or Alt with a letter, digit, Space or F1–F11. Shift is optional. Ctrl + C, Ctrl + X and Ctrl + V stay available to Windows.
- **Use Win + V** and **Start at sign-in** are off by default. The Win + V override lasts only while the app is running. It does not change the Windows clipboard history setting. Other hotkey utilities may conflict.
- Click a card to paste into the previous window. If automatic paste is unavailable, use **Ctrl + V**. This can happen across privilege levels or in remote desktop sessions. Turn off **Paste on click** to copy only.
- Use the left and right arrows to switch categories, up and down to select, Enter to use an item and Esc to go back or hide. The window's × hides it to the tray. Right-click the tray icon to pause, resume or quit. Pausing lasts for the current session.

The bottom of Settings shows the repository link, **Star on GitHub** and the line `DON'T PANIC   别慌`. Clicking either link opens [the repository](https://github.com/wangguan2000/XClipboard) in your default browser. The app passes only the fixed URL. Click **Star** on GitHub to star the project.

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

## Check the local files

The two EXEs are unsigned. Windows may identify the publisher as unknown. Open PowerShell in the folder containing the two EXEs. Run the command for your file and compare the output with `SHA256SUMS.txt` from the release page. If the values differ, do not run the file.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\XClipboard-Portable.exe
Get-FileHash -Algorithm SHA256 -LiteralPath .\XClipboard-Setup.exe
```

## Windows references

- [Using the clipboard](https://support.microsoft.com/en-us/windows/apps/using-the-clipboard)
- [CryptProtectData](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata)
- [SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput)
