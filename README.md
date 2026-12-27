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
  <a href="https://github.com/wangguan2000/XClipboard/releases/tag/v1.3.0">v1.3.0</a> ·
  <a href="https://github.com/wangguan2000/XClipboard/releases/download/v1.3.0/SHA256SUMS.txt">SHA-256</a> ·
  <a href="LICENSE">MIT</a>
</p>

| Windows 11 | 下载 Download | 大小 Size |
| --- | --- | ---: |
| **免安装版 · Portable** | [XClipboard-Portable.exe](https://github.com/wangguan2000/XClipboard/releases/download/v1.3.0/XClipboard-Portable.exe) | 319.5 KiB |
| **安装版 · Installer** | [XClipboard-Setup.exe](https://github.com/wangguan2000/XClipboard/releases/download/v1.3.0/XClipboard-Setup.exe) | 483 KiB |

**中文 · English · 日本語 · 한국어**　｜　齿轮 → 语言　·　Settings → Language

## 中文

上周复制过一张海报，只记得上面有「海岸」两个字？按 **Ctrl + Alt + V** 打开 X剪贴板，再按 **Ctrl + F** 搜索「海岸」。之前复制的路线文字和海报会一起出现。点中海报就能粘贴原图。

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

**开始使用**　两个版本任选其一。免安装版双击即用，安装版仅为当前用户安装。升级前从托盘退出旧版，两版共用本机历史和设置。发布文件尚未签名，可先核对上方 SHA-256。

[中文使用指南](docs/guide.zh-CN.md) · [离线构建与测试](docs/DEVELOPMENT.zh-CN.md) · [查看源代码](src) · [MIT 许可证](LICENSE)

## English

Remember a poster you copied last week, but only one word from its title? Press **Ctrl + Alt + V**, then **Ctrl + F** and type **coast**. The route note and the poster appear together. Select the poster to paste the original image.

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

**Get started**　Choose one download above. Run the portable EXE directly or install for the current user. Choose **Quit** from the tray before upgrading. Both builds share your history and settings. The binaries are unsigned. You can check the SHA-256 hashes above.

[User guide](docs/guide.en.md) · [Offline build and tests](docs/DEVELOPMENT.en.md) · [Source code](src) · [MIT license](LICENSE)
