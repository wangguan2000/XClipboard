# 构建和测试 X剪贴板 1.5.5

[项目首页](../README.md) · [English](DEVELOPMENT.en.md) · [使用指南](guide.zh-CN.md)

Windows 11 本地剪贴板历史工具。C# 5、WPF、.NET Framework 4.8。随附图标为 G1 蓝色夹板。

## 构建

1.5.5 的主程序和安装包仍按当前用户权限运行。只有用户点击「管理员辅助」时才向 Windows 申请为同一程序的快捷键辅助进程授权。辅助入口在单实例锁和历史目录初始化之前分流，核对父进程路径、账户和会话。通信仅包含就绪、按下、停止三个事件。父进程退出也会结束辅助。普通权限的主程序继续负责粘贴。

测试使用两个同权限进程和模拟的快捷键事件，不调用管理员授权，也不接管真实按键。ShellSearch.cs 的测试覆盖系统宿主路径、多屏布局、空间不足时的回退和鼠标激活消息。实机验收还需检查开始菜单与搜索框中点选记录、窗口切换时取消粘贴、同一账户确认与取消授权，以及退出后恢复系统快捷键。

在 Windows 11 上用 64 位 Windows PowerShell 5.1 打开仓库根目录，运行 `.\build.ps1`。仅使用本机 .NET Framework 编译器、WPF 程序集和 `System32\WinMetadata`。构建无需网络、NuGet 或 Visual Studio。

- `bin\XClip.exe` 为可直接运行的免安装版。构建时将 `src\Panel.xaml` 压缩为 `bin\Panel.xaml.gz` 并内嵌到 EXE，启动时从程序集读取。
- `bin\Setup.exe` 内嵌同一个 XClip.exe，按当前用户安装。安装时将自身复制为 Uninstall.exe。
- `.\build.ps1 -Test` 额外运行旧版偏好读取、外观和语言组合、主题变更通知模拟、全文和图片文字搜索、置顶、清理保护、图片预览、DPI 文字排版、右键删除目标、安装窗口渲染、存储、图文编解码、多 DPI 窗口边界、横线命中与悬停、卡片动画、跨分类导航、WPF 布局与选择、退出收尾、模拟剪贴板和模拟安装测试。会用自行生成的明暗图片测试本机 Windows 文字识别，另有可重复的模拟识别测试。测试数据写入 bin，不读写系统剪贴板，模拟安装不写入用户注册表。
- `.\build.ps1 -WindowTest` 验证真实窗口的拖动缩放、取消拖动、最小尺寸、F11 不改变窗口尺寸、窗口隐藏、重开、分类、搜索与置顶、滚轮导航、图片预览窗口还原与虚拟列表。使用不可见的 WPF 窗口和测试数据，不注册热键。
- `.\build.ps1 -Preview` 使用示例数据在 `bin\preview155` 生成中文界面截图、主题换色、搜索和图片预览动图。运行 `.\bin\NavigationPreview.exe --en` 可在 `bin\preview155-en` 导出英文版。生成示例需要相应的本机 Windows OCR 语言包。可传入 `--still` 跳过 GIF，`--themes-only` 只生成换色演示，或传入 `--pictures-only` 只演示图片预览、文字卡片和项目链接。编译预览工具时会定义 `RENDER_PREVIEW`，用软件渲染逐帧采样 WPF 动画。示例、绘制代码和动图均不进入主程序或安装包。
- 构建使用 `art\G1.ico`。原始图标的矢量绘制代码位于 `art\Icons.cs`，不参与主程序构建。

## 代码位置

- `src\GlassMotion.cs` 在原生单选按钮下和复选框内绘制玻璃滑块。窗口隐藏或控件尺寸变化时停止动画。运行 `.\build.ps1 -GlassPreview` 可生成 `bin\preview155\glass.gif`，再运行 `.\bin\NavigationPreview.exe --en --glass-only` 可导出英文动图。示例需要本地对应的 OCR 语言包。

- `src\Main.cs` 负责单实例、窗口、托盘、监听和写入顺序。
- `src\WindowSizing.cs` 控制八个拖动区域、统一布局缩放、显示器工作区边界。独立的 panel.size 只保存普通窗口的逻辑宽高。旧版 preferences.dat 和历史文件无须迁移。
- `src\HistoryRail.cs` 按可见行数绘制横线，以连续的索引区间覆盖当前分类。`src\Navigation.cs` 将悬停和点击映射到原始虚拟列表的实际卡片，联动现有纵向滚动条。浏览操作本身不会粘贴。
- `src\SystemTheme.cs` 通过 Windows UISettings 读取强调色，监听 ColorValuesChanged 和窗口主题消息。「跟随系统」还读取 AppsUseLightTheme。界面更新在 WPF 调度线程合并处理。
- `src\Accent.cs` 和 `src\Appearance.cs` 从系统原色计算文字、按钮、搜索和选中状态的颜色。`src\ThemeIcon.cs` 沿用 G1 轮廓绘制浅色和深色图标。`src\PanelIcon.cs` 负责更新窗口和托盘，并在退出时释放图标句柄。
- `src\ShellIcons.cs` 负责安装版快捷方式。仅在安装目录生成含 10 档尺寸的 ICO 文件。同步前核对链接目标、描述、参数和图标来源，清理前校验图标文件内容。安装版在后台更新，免安装版跳过此流程。
- `tests\AccentTests.cs` 检查 4,096 种强调色、明暗切换、四种语言的布局和托盘资源释放。`tests\ShortcutTests.cs` 在隔离目录检查图标更新、用户自定义图标和卸载清理。测试不修改 Windows 个性化设置。
- `src\Strings.cs` 存放四种语言的界面文案，语言选择不会改写用户复制的内容。
- `src\RowMenu.cs` 负责卡片右键菜单、置顶顺序和键盘操作。单条删除在确认前保留目标对象，避免异步刷新导致误删其他记录。
- `src\Panel.xaml` 与 Interaction.cs 实现分类、选择删除、设置、快捷键编辑和粘贴流程。
- `src\ClipboardBridge.cs` 使用系统剪贴板更新通知，读取明确支持的格式。恢复记录时附加排除历史标志。图像转换在后台完成。用剪贴板序列号过滤重复通知，同样内容的两次独立复制分别入库。
- `src\HistoryStore.cs` 使用 DPAPI CurrentUser 保护内容并以临时文件完成原子写入。保留旧版 .xclip 格式，.xpin 用作置顶标记，.xocr 存储按记录加密的文字识别结果。删除记录和提交识别结果共用同一把锁。
- `src\Search.cs` 负责输入防抖、任务取消、分批显示、分类和命中片段。`src\SearchText.cs` 处理大小写、字符宽度、东亚文字间隔、多个关键词，以及有容量限制的进程内缓存。查询会话结束时释放明文缓存，预热缓存通过 ProtectedMemory 的 SameProcess 范围保护，预算 8 MiB。
- `src\ImageIndex.cs` 调度旧图片与新截图的后台识别。`src\ImageTextReader.cs` 使用 Windows.Media.Ocr，将内存中的图像转换为灰度并分块，对大字和小字使用不同倍率。只使用本机已安装的识别引擎，不下载模型或语言包。
- `src\PictureViewer.cs` 管理点击、双击、原图异步解码和预览窗口还原。`src\PictureViewport.cs` 将图像像素换算为窗口坐标，使滚轮围绕指针缩放，并约束拖动范围。
- `src\OcrLayout.cs` 按原图坐标合并不同语言和缩放比例下的文字结果。主要内容和备选识别结果都可搜索。
- `tests\TypographyTests.cs` 和 `tests\TextChecks.cs` 检查实际 WPF 控件、模板生成的文字、搜索高亮、独立的悬浮提示与托盘菜单。覆盖两种主题、四种语言、四档窗口大小与五档 DPI 缩放。窗口使用 `Ideal` 排版、`Grayscale` 抗锯齿与 `Fixed` 笔画对齐。托盘菜单保留 Windows Forms 交互，文字由 WPF 按目标屏幕的像素密度绘制。
- `src\ClipRow.cs` 按可视范围异步读取文本和缩略图。根据界面倍率和显示器 DPI 选择预览图分辨率，限制并发解码，滚出视区后释放预览。
- `src\Platform.cs` 管理设置、本地路径、窗口位置以及粘贴前的焦点校验。
- `src\Hotkeys.cs` 默认使用 RegisterHotKey，主动开启 Win + V 时才启用键盘钩子。未记录按键序列。
- `installer\Setup.cs` 实现安装、卸载、快捷方式、文件归属检查及失败回滚。

GitHub 发布页的 `XClipboard-Portable.exe` 和 `XClipboard-Setup.exe` 分别对应 `bin\XClip.exe` 和 `bin\Setup.exe`。本地重新编译可能产生不同的时间戳与程序集标识，`SHA256SUMS.txt` 中的校验值只适用于随附文件。

`src\DisplayStyle.cs` 独立控制扁平化的颜色、圆角和开关样式。选择保存在 `display.style` 中，旧版仍能读取原有偏好文件。编译预览工具后，运行 `.\bin\NavigationPreview.exe --flat-only` 可生成浅色和深色预览。
