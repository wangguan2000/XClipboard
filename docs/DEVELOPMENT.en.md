# Build and test X Clipboard 1.3.0

[Project home](../README.md) · [中文](DEVELOPMENT.zh-CN.md) · [User guide](guide.en.md)

X Clipboard is a Windows 11 desktop application built with C# 5, WPF and .NET Framework 4.8. The build uses the compiler, WPF assemblies and Windows Runtime metadata already on the PC. No network connection, NuGet restore, Visual Studio or separate SDK is required.

## Build

Run the following in 64-bit Windows PowerShell 5.1 from the repository root.

```powershell
.\build.ps1
```

- `bin\XClip.exe` runs directly. Releases name this file `XClipboard-Portable.exe`.
- `bin\Setup.exe` embeds the same executable, installs for the current user and copies itself as `Uninstall.exe`. The release file is named `XClipboard-Setup.exe`.
- The application icon is [art/G1.ico](../art/G1.ico). [Icons.cs](../art/Icons.cs) contains the drawing code and stays outside the application build.

The distributed binaries are unsigned. Local builds can have different timestamps and assembly IDs. The release checksums apply to the published files.

## Tests and previews

| Command | What it does |
| --- | --- |
| `.\build.ps1 -Test` | Tests storage, codecs, old settings, languages, themes, search, OCR, pinning, cleanup, navigation, scaling and shutdown. It uses a mock clipboard and an isolated installer simulation with an in-memory registry. |
| `.\build.ps1 -WindowTest` | Exercises an invisible WPF window with synthetic data. Covers resize, cancel, full screen, reopening, categories, search, pinning and scrolling a virtualized list. Registers no hotkeys. |
| `.\build.ps1 -Preview` | Renders the Chinese PNG overview and animated GIF in `bin\preview13`. The optional demo needs a local Simplified Chinese OCR pack. |
| `.\bin\NavigationPreview.exe --en` | After compiling the preview tool, renders the English version into `bin\preview13-en` using local English OCR. Add `--still` to skip animation. |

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
| [ClipRow.cs](../src/ClipRow.cs), [HistoryRail.cs](../src/HistoryRail.cs), [Navigation.cs](../src/Navigation.cs) | On-demand previews, thumbnail resolution, navigator hit testing and scroll synchronization. Browsing alone never pastes. |
| [WindowSizing.cs](../src/WindowSizing.cs) | Scaling, eight drag regions, monitor limits and full-screen behavior. Normal dimensions are stored separately in `panel.size`. |
| [Appearance.cs](../src/Appearance.cs), [SystemTheme.cs](../src/SystemTheme.cs), [Strings.cs](../src/Strings.cs) | Palettes, Windows theme notifications and interface strings in four languages. |
| [Hotkeys.cs](../src/Hotkeys.cs) | Uses RegisterHotKey by default. The Win + V keyboard hook is enabled only on request and does not store keystroke sequences. |
| [Setup.cs](../installer/Setup.cs) | Per-user setup, removal, shortcuts, ownership checks and rollback. |
