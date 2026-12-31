https://github.com/user-attachments/assets/49fd92fd-1f01-4f0a-b9f4-6b89d4707afb

<p align="center">
  <img src="docs/images/icon.png" width="90" height="90" alt="X剪贴板 · X Clipboard">
</p>

<h1 align="center">X剪贴板，可以替代win系统自带剪贴板</h1>
<h3 align="center">X Clipboard — An Alternative to the Built-in Windows Clipboard</h3>

<p align="center">
  <strong>完全本地运行 · 不联网 · 历史加密 · MIT 开源</strong><br>
  <strong>Fully offline · No network requests · Encrypted history · MIT licensed</strong>
</p>

<p align="center">
  <a href="#中文">中文</a> · <a href="#english">English</a> ·
  <a href="https://github.com/wangguan2000/XClipboard/releases/tag/v1.5.4">v1.5.4</a> ·
  <a href="https://github.com/wangguan2000/XClipboard/releases/download/v1.5.4/SHA256SUMS.txt">SHA-256</a> ·
  <a href="LICENSE">MIT</a>
</p>

| Windows 11 | 下载 v1.5.4 · Download | 大小 Size |
| --- | --- | ---: |
| **免安装版 · Portable** | [XClipboard-Portable.exe](https://github.com/wangguan2000/XClipboard/releases/download/v1.5.4/XClipboard-Portable.exe) | 356 KiB |
| **安装版 · Installer** | [XClipboard-Setup.exe](https://github.com/wangguan2000/XClipboard/releases/download/v1.5.4/XClipboard-Setup.exe) | 553.5 KiB |

[源代码 · Source ZIP](https://github.com/wangguan2000/XClipboard/archive/refs/tags/v1.5.4.zip) · [中文构建指南](docs/DEVELOPMENT.zh-CN.md) · [Build from source](docs/DEVELOPMENT.en.md)

**中文 · English · 日本語 · 한국어**　｜　齿轮 → 语言　·　Settings → Language　｜　[旧版下载 · Previous releases](https://github.com/wangguan2000/XClipboard/releases)

## 中文

### v1.5.4 · 显示风格

在「设置 → 显示风格」中选择「扁平化」或「液态玻璃」。扁平化采用胶囊形分类按钮、圆角卡片和蓝色选中状态，支持浅色、深色及跟随系统。选择会自动保存。扁平化模式下，外观、显示风格和语言三组选项的蓝色选中块与外框圆角贴合，组内按钮等宽，文字居中。

![扁平化主界面与设置](docs/images/flat-light.png)

### v1.5.3 · 窗口与图片预览

主面板、设置和图片预览已移除全屏按钮。按 F11 或双击标题栏都不会再进入全屏。拖动边缘或四角仍可调整窗口大小，按 **Ctrl + 0** 恢复默认尺寸。图片预览保留滚轮缩放和双击切换原始大小。

### v1.5.2 · Win + V 与系统搜索

在「设置」中开启「接管 Win + V」后，按一次快捷键即可检查是否收到按键。仍唤出系统剪贴板时，可选用本次运行有效的「管理员辅助」。在开始菜单和 Windows 搜索中，面板会优先在旁边打开，尽量保留原输入焦点。详见[操作与限制](docs/guide.zh-CN.md)。

### v1.5.1 右侧弹出与复制反馈

按 **Win + V** 或自定义快捷键，面板优先在鼠标右上方打开。上方放不下时改到右下方，靠近屏幕右边缘时翻到左侧。打开时列表停在第一条，即使鼠标正好落在左侧横条上，也要等你移动鼠标才会预览其他记录。

点击卡片右上角的复制按钮，成功后图标会变成绿色对勾，约两秒后恢复。图片预览也有相同反馈。复制失败时会显示提示。

<p align="center"><img src="docs/images/placement.png" width="720" alt="弹出位置示意 · Panel above or below the pointer on its right"></p>

<p align="center"><img src="docs/images/copy-feedback.gif" width="412" alt="文本和图片复制成功的绿色对勾 · Green check after copying text or an image"></p>

### v1.5.0 液态玻璃动效

试试从「全部」点到「图片」，再点回「文本」。玻璃选中框会在滑动时拉长，高光沿边缘移动，到达目标后轻轻回弹。即使中途改变方向，选中框也能从当前位置转向。文字始终留在原位。

外观、语言和安装器语言栏也有同样的动效。按住「接管 Win + V」「开机自启」或「点击记录时自动粘贴」的开关，滑块会略微拉长。松开后，滑块滑向另一侧，底色逐渐变化。想让选项立即切换，可关闭 **Windows 设置 → 辅助功能 → 视觉效果 → 动画效果**。

<p align="center"><img src="docs/images/glass-zh.gif" width="436" alt="分类、外观、语言和开关在浅色与深色模式下的切换动效"></p>

### 图标和界面跟随 Windows 换色

在 **Windows 设置 → 个性化 → 颜色** 中更改强调色，G1 玻璃夹板、托盘图标、分类标签、搜索高亮和开关就会一起换色。选择「跟随系统」时，图标和面板还会随 Windows 应用模式切换明暗。选择「明」或「暗」可固定明暗，仍会同步强调色。

<p align="center"><img src="docs/images/themes-zh.gif" width="816" alt="同一组搜索结果随 Windows 强调色切换蓝色、紫色、青绿和珊瑚橙，紫色图标在深色模式下显示浅色 X"></p>

安装版还会更新安装器创建的桌面和开始菜单快捷方式。程序退出后，下次启动时会同步。两版的 EXE 文件图标保留经典蓝色。

### 找回复制过的内容

只记得上周复制的行程海报里有「海岸」两个字？按 **Ctrl + Alt + V** 打开 X剪贴板，再按 **Ctrl + F** 搜索「海岸」。双击海报，滚动鼠标滚轮看清集合时间。确认是要找的那张图后，点右上角的复制图标就能复制原图。

![双击预览、文本卡片和设置底部的项目链接](docs/images/features-zh.png)

### 查看原图和阅读文本

<p align="center"><img src="docs/images/pictures-zh.gif" width="610" alt="打开原图、滚轮放大、拖动查看和切换到文本分类"></p>

- **查看细节。** 鼠标指向要放大的位置后滚动滚轮，按住左键拖动画面。按 1 查看原始大小，按 0 适应窗口，按 Esc 回到原来的列表。
- **灰度平滑。** 卡片、搜索框、菜单、设置、悬浮提示和安装界面统一使用灰度抗锯齿。保留原有字号、字重和行距，搜索关键词继续高亮。
- **复制图片。** 点击复制图标可立即复制原图。单击图片卡片会等待系统的双击间隔，再按设置复制或粘贴。

![浅色和深色界面，依次展示关键词搜索、右键置顶和全选时跳过置顶图片](docs/images/overview-zh.png)

### 搜索、置顶和清理

| 搜索文字和图片 → 置顶 → 全选 | 外观、语言、快捷键与本地存储 |
| :---: | :---: |
| <img src="docs/images/search-zh.gif" width="370" alt="输入海岸，置顶匹配的海报，然后全选，只勾选了文本"> | <img src="docs/images/settings-zh.png" width="350" alt="深色设置页，可切换四种语言、接管 Win + V 并查看历史占用"> |

- **重启后仍能找到。** 复制或剪切的纯文本、表情和图片按时间保存。用「全部 / 文本 / 图片」筛选，悬停左侧短线即可预览对应记录。
- **按关键词找回截图。** 搜索覆盖完整文本和图片里的字，多个词用空格分隔。图片由本机 Windows OCR 在后台识别，依赖已安装的语言包。软件不会下载模型。
- **保留常用内容。** 右键卡片选择「置顶」或「取消置顶」。清理时「全选」和 Ctrl + A 默认跳过置顶项。有搜索词时，只清理当前分类里的搜索结果。
- **沿用 Win + V。** 在设置中开启「接管 Win + V」即可用它打开 X剪贴板。退出软件后恢复系统快捷键。还可以自定义快捷键、开机自启、调整窗口大小，或让明暗外观跟随系统。

### 隐私与安全

X剪贴板的记录、搜索和图片识别全部在电脑上完成。应用**不联网、不上传剪贴板内容、无遥测、无云同步**，无需注册。文本、原图和识别结果使用 [Windows DPAPI](https://learn.microsoft.com/zh-cn/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata) 按当前账户加密，保存在 `%LOCALAPPDATA%\XClip\History`。在设置里可以查看占用、打开文件夹或清理记录。

Windows 自带的跨设备剪贴板同步由系统单独控制。需要将内容留在本机时，请在「设置 → 系统 → 剪贴板」中关闭跨设备同步。同一 Windows 账户下运行的其他程序仍可能读取内容。复制密码或验证码前，建议右击托盘图标选择「暂停记录」。

只有主动点击设置底部的仓库链接或「点击⭐收藏」时，系统才会调用默认浏览器访问 GitHub。链接只含固定的仓库地址。需要收藏时，在 GitHub 页面上点击 Star。

**开始使用**　免安装版双击即用，安装版仅为当前用户安装。升级前请从托盘退出旧版，两版共用本机历史和设置。两个 EXE 均未签名，可用[发布页的校验文件](https://github.com/wangguan2000/XClipboard/releases/download/v1.5.4/SHA256SUMS.txt)核对下载。

[中文使用指南](docs/guide.zh-CN.md) · [离线构建与测试](docs/DEVELOPMENT.zh-CN.md) · [查看源代码](src) · [MIT 许可证](LICENSE)

## English

https://github.com/user-attachments/assets/b80bf639-15cf-494a-aa1c-f1c7a83c0855

### Display style in v1.5.4

Choose **Flat** or **Liquid Glass** under **Settings → Display style**. Flat uses pill-shaped tabs, rounded cards and blue selection highlights. Both styles support Light, Dark and System. The app remembers your choice. In Flat mode, the blue highlight follows the curve of its track in Appearance, Display style and Language. Each group uses equal-width buttons with centered labels.

![Flat panel and settings in dark mode](docs/images/flat-dark.png)

### Window and image preview changes in v1.5.3

The clipboard panel, Settings and image viewer no longer have a full-screen button. F11 and double-clicking the title bar no longer switch to full screen. Drag an edge or corner to resize the window, or press **Ctrl + 0** to restore the default size. In the image viewer, the wheel still zooms and a double-click switches between fit and actual size.

### Win + V and Windows Search in v1.5.2

Test Win + V directly in Settings. If Windows history still appears, **Admin help** is available for the current session. The panel looks for space beside Start and Windows Search to preserve input focus. See the [instructions and limits](docs/guide.en.md).

### Panel placement and copy feedback in v1.5.1

Press **Win + V** or your custom shortcut to open the panel above and to the right of the pointer. It flips below when space is tight above, or to the left near the right edge. The list opens at the first record. A stationary pointer over the history rail no longer jumps to another item.

Click the copy button on a card or in the image viewer. A green check appears after a successful copy and changes back after about two seconds. If the copy fails, the app displays a warning.

<p align="center"><img src="docs/images/copy-feedback.gif" width="412" alt="Copying a text card and an image in light and dark modes"></p>

### Liquid Glass animations in v1.5.0

Try switching from **All** to **Images**, then back to **Text**. The glass highlight stretches as it glides, catches the light along its edge and settles with a soft bounce. Change direction midflight and it turns from its current position. Labels stay in place.

Appearance, language and the installer’s language picker use the same motion. Press and hold **Use Win + V**, **Start at sign-in** or **Paste on click** to stretch the switch. Release it to see the thumb glide as the track changes color. For instant switching, turn off **Windows Settings → Accessibility → Visual effects → Animation effects**.

<p align="center"><img src="docs/images/glass-en.gif" width="436" alt="Switching categories, appearance, languages and toggles in light and dark modes"></p>

### An icon and interface that follow Windows

Change the accent under **Windows Settings → Personalization → Colors**. The glass clipboard, tray icon, tabs, search highlights and switches update together. Choose **System** in X Clipboard to follow the Windows app mode too. **Light** and **Dark** keep the brightness fixed while still following the accent.

<p align="center"><img src="docs/images/themes-en.gif" width="816" alt="The same search results in blue, violet, jade and coral, with a light X on the dark glass icon"></p>

The installed edition also updates desktop and Start menu shortcuts created by the installer. If the app is closed, it catches up at the next launch. The EXE files keep the original blue icon.

### Find something you copied

Only remember the word **coast** from last week’s itinerary? Press **Ctrl + Alt + V**, then **Ctrl + F** and search for **coast**. Double-click the poster and zoom in on the meeting time. Click the copy icon in the upper right to copy the original image.

![Image preview, text cards and the project links in Settings](docs/images/features-en.png)

### View images and read text cards

<p align="center"><img src="docs/images/pictures-en.gif" width="610" alt="Preview an image, zoom, pan and switch to the Text tab"></p>

- **Read the details.** Point at the area you want to see and turn the mouse wheel. Drag to pan. Press 1 for actual pixels, 0 to fit the image or Esc to return to the list.
- **Grayscale text smoothing.** X Clipboard uses grayscale antialiasing on cards, in the search field, menus, settings, tooltips and installer. Text keeps its original size, weight and line spacing. Search matches stay highlighted.
- **Copy the picture.** Click the copy icon for immediate access to the original. A single click on the card waits for the Windows double-click interval before copying or pasting.

![The light and dark panels show keyword matches, the pin menu and a pinned image excluded from selection](docs/images/overview-en.png)

### Search, pin and clean up

| Search text and images → Pin → Select all | Appearance, language, shortcuts and storage |
| :---: | :---: |
| <img src="docs/images/search-en.gif" width="370" alt="Searching for coast, pinning the poster and selecting only the unpinned text"> | <img src="docs/images/settings-en.png" width="350" alt="Dark settings panel with four interface languages, Win + V and local storage controls"> |

- **Keep your history across restarts.** Browse copied or cut text, emoji and images by date. Filter by All, Text or Images. Hover over a mark on the left to preview an item.
- **Find screenshots by keyword.** Search full text and words inside images. Separate keywords with spaces to require all of them. Windows OCR runs locally in the background using installed language packs. The app downloads no models.
- **Keep favorites at the top.** Right-click a card to pin or unpin it. In Clean up, Select all and Ctrl + A skip pinned items. An active search limits cleanup to matching items in the current category.
- **Keep using Win + V.** Turn on **Use Win + V** to open X Clipboard in place of the Windows history panel. Quitting restores the Windows shortcut. Customize your hotkey, start at sign-in, resize the panel or follow the Windows light and dark theme.

### Privacy and security

Capture, search and OCR all run on your PC. X Clipboard **makes no network requests, uploads no clipboard data and has no telemetry or cloud sync**. No account is required. [Windows DPAPI](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata) encrypts saved text, images and OCR results for your Windows account. Both builds store history in `%LOCALAPPDATA%\XClip\History`. Open Settings to check its size, open the folder or clean up.

Windows manages its own clipboard sync separately. For local-only use, disable cross-device sync under **Settings → System → Clipboard** in Windows. Other programs running as the same Windows user may still access the data. Before copying passwords or one-time codes, right-click the tray icon and choose **Pause capture**.

Clicking the repository link or **Star on GitHub** in Settings opens the fixed project URL in your default browser. To star the project, click **Star** on GitHub.

**Get started**　Run the portable EXE directly or install for the current user. Choose **Quit** from the tray before upgrading. Both builds share your history and settings. The binaries are unsigned. Compare the file hashes with [the release checksums](https://github.com/wangguan2000/XClipboard/releases/download/v1.5.4/SHA256SUMS.txt).

[User guide](docs/guide.en.md) · [Offline build and tests](docs/DEVELOPMENT.en.md) · [Source code](src) · [MIT license](LICENSE)
