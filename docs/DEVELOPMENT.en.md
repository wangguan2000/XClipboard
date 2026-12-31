# Build and test X Clipboard 1.5.4

The app and installer run as the invoking user. Only **Admin help** requests approval for a separate instance. The helper branches before the mutex and data store. It checks the parent image, account and session and exits with its parent. Only ready, press and stop events cross the boundary. The original process handles paste.

Tests use two same-privilege processes with a simulated listener. They request no elevation and install no keyboard hooks. Shell tests cover host paths, monitor layouts, limited space and mouse activation. Manual checks still include clicking a card in Start and Search, cancelling paste on focus changes, approving and declining consent with the same account and restoring Win + V on quit.

[Project home](../README.md) · [中文](DEVELOPMENT.zh-CN.md) · [User guide](guide.en.md)

X Clipboard is a Windows 11 desktop application built with C# 5, WPF and .NET Framework 4.8. The build uses the compiler, WPF assemblies and Windows Runtime metadata already on the PC. No network connection, NuGet restore, Visual Studio or separate SDK is required.

## Build

Run the following in 64-bit Windows PowerShell 5.1 from the repository root.

```powershell
.\build.ps1
```

- `bin\XClip.exe` runs directly. GitHub Releases lists it as `XClipboard-Portable.exe`. The build compresses `src\Panel.xaml` to `bin\Panel.xaml.gz` and embeds the markup in the app.
- `bin\Setup.exe` embeds the same executable, installs for the current user and copies itself as `Uninstall.exe`. The published installer is named `XClipboard-Setup.exe`.
- The application icon is [art/G1.ico](../art/G1.ico). [Icons.cs](../art/Icons.cs) contains the drawing code and stays outside the application build.

The distributed binaries are unsigned. Local builds can have different timestamps and assembly IDs. The `SHA256SUMS.txt` file on GitHub Releases covers the published binaries and license.

## Tests and previews

| Command | What it does |
| --- | --- |
| `.\build.ps1 -GlassPreview` | Renders the glass controls in `bin\preview154\glass.gif` with synthetic samples and local Chinese OCR. Run `.\bin\NavigationPreview.exe --en --glass-only` for the English demo. |
| `.\build.ps1 -Test` | Tests storage, codecs, old settings, languages, themes, search, OCR, image preview, DPI-aware typography, pinning, cleanup, navigation, scaling and shutdown. It uses a mock clipboard and an isolated installer simulation with an in-memory registry. |
| `.\build.ps1 -WindowTest` | Exercises an invisible WPF window with synthetic data. Covers resize, cancel, F11 without resizing, reopening, categories, search, pinning, restoring the preview window and scrolling a virtualized list. Registers no hotkeys. |
| `.\build.ps1 -Preview` | Renders Chinese interface screenshots and GIFs for theme changes, search, image preview and text cards in `bin\preview154`. The optional demo needs a local Simplified Chinese OCR pack. |
| `.\bin\NavigationPreview.exe --en` | After compiling the preview tool, renders the English version into `bin\preview154-en` using local English OCR. Add `--still` to skip animation, `--themes-only` for the accent demo or `--pictures-only` to render just the image workflow and Settings. |

The preview uses the actual WPF controls, synthetic samples and a poster drawn by [NavigationPreview.cs](../art/NavigationPreview.cs). The preview build defines `RENDER_PREVIEW` for software rendering. Sample data and animation code are excluded from the app and installer. Generated test data belongs in `bin` and should stay out of commits.

## Source map

| Files | Responsibilities |
| --- | --- |
| [Main.cs](../src/Main.cs), [Platform.cs](../src/Platform.cs) | Single instance, window and tray, capture queue, local paths, preferences and the focus check before paste. |
| [ClipboardBridge.cs](../src/ClipboardBridge.cs) | Windows clipboard notifications, supported formats and asynchronous image conversion. Sequence numbers suppress duplicate notifications. Separate copy operations are kept. |
| [HistoryStore.cs](../src/HistoryStore.cs) | Current-user DPAPI encryption, atomic writes, pin markers and encrypted OCR results. Deletion and OCR commits use the same lock. |
| [Search.cs](../src/Search.cs), [SearchText.cs](../src/SearchText.cs) | Debounce, cancellation, category filtering, highlighted snippets and matching across case, width and East Asian spacing. The 8 MiB warm cache uses process-scoped protected memory. |
| [ImageIndex.cs](../src/ImageIndex.cs), [ImageTextReader.cs](../src/ImageTextReader.cs) | Background indexing of saved and new images. Windows OCR reads pixels in memory at multiple scales using installed recognizers. |
| [Panel.xaml](../src/Panel.xaml), [Interaction.cs](../src/Interaction.cs), [RowMenu.cs](../src/RowMenu.cs) | Categories, cleanup, settings, pin order, shortcuts, paste and item-specific confirmation. |
| [PictureViewer.cs](../src/PictureViewer.cs), [PictureViewport.cs](../src/PictureViewport.cs) | Double-click timing, original-image decoding, cursor-centered zoom, bounded panning, DPI and window restoration. |
| [OcrLayout.cs](../src/OcrLayout.cs) | Groups readings by image coordinates to preserve the main lines and alternative search terms. |
| [TypographyTests.cs](../tests/TypographyTests.cs), [TextChecks.cs](../tests/TextChecks.cs) | Check WPF text, template-generated labels, highlighted matches, tooltips and the tray menu across two themes, four languages, four window sizes and five display scales. The app uses `Ideal` formatting, `Grayscale` rendering and `Fixed` hinting. WPF draws tray labels at the target DPI while Windows Forms handles input. |
| [ClipRow.cs](../src/ClipRow.cs), [HistoryRail.cs](../src/HistoryRail.cs), [Navigation.cs](../src/Navigation.cs) | On-demand previews, thumbnail resolution, navigator hit testing and scroll synchronization. Browsing alone never pastes. |
| [WindowSizing.cs](../src/WindowSizing.cs) | Scaling, eight drag regions, and monitor work area limits. Normal dimensions are stored separately in `panel.size`. |
| [Appearance.cs](../src/Appearance.cs), [SystemTheme.cs](../src/SystemTheme.cs), [Strings.cs](../src/Strings.cs) | Palettes, Windows theme notifications and interface strings in four languages. |
| [Accent.cs](../src/Accent.cs), [ThemeIcon.cs](../src/ThemeIcon.cs) | Derive readable colors and render the original G1 geometry in light and dark glass. UISettings supplies the accent, and Windows notifications trigger a refresh on the WPF dispatcher. |
| [PanelIcon.cs](../src/PanelIcon.cs), [ShellIcons.cs](../src/ShellIcons.cs) | Replace the live tray and window icons. The installed app maintains a ten-size ICO in the installation folder after checking shortcut ownership. Cache cleanup verifies the file contents. The portable app leaves shell shortcuts alone. |
| [AccentTests.cs](../tests/AccentTests.cs), [ShortcutTests.cs](../tests/ShortcutTests.cs) | Cover 4,096 accent colors in light and dark, native icon disposal, localized layouts and real shell links in isolated folders. These checks leave the Windows theme unchanged. |
| [Hotkeys.cs](../src/Hotkeys.cs) | Uses RegisterHotKey by default. The Win + V keyboard hook is enabled only on request and does not store keystroke sequences. |
| [Setup.cs](../installer/Setup.cs) | Per-user setup, removal, shortcuts, ownership checks and rollback. |

`src\DisplayStyle.cs` applies the flat palette, rounded geometry and switch treatment. A separate `display.style` file preserves compatibility with older preferences. After building the preview tool, run `.\bin\NavigationPreview.exe --flat-only` for the light and dark previews.
