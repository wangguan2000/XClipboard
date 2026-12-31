using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace XClip
{
    internal sealed partial class Panel
    {
        static readonly string[] modes = { "Light", "Dark", "SystemMode" };
        static readonly string[] languages = { "Chinese","English","Japanese","Korean" };
        static readonly string[] fonts = {
            "Microsoft YaHei UI, Segoe UI Emoji, Malgun Gothic",
            "Segoe UI, Microsoft YaHei UI, Segoe UI Emoji, Malgun Gothic",
            "Yu Gothic UI, Meiryo, Microsoft YaHei UI, Segoe UI Emoji, Malgun Gothic",
            "Malgun Gothic, Microsoft YaHei UI, Segoe UI Emoji"
        };
        static readonly string[,] palette = {
            {"Ink", "111C2E", "F9FBFF"},
            {"Muted", "546379", "BEC9DC"},
            {"ControlInk", "3C4960", "D0D9E9"},
            {"Meta", "44536A", "C9D4E6"},
            {"Subtle", "5C6D86", "BAC6D9"},
            {"Pane", "FFFFFF", "262A33"},
            {"PaneEdge", "E1E6F0", "393F4B"},
            {"WindowEdge", "CAD3DF", "4A5060"},
            {"Divider", "EBEFF4", "393F4A"},
            {"Rule", "DEE5F0", "343B47"},
            {"ShadowBase", "F5F7FA", "14171C"},
            {"SegBar", "E6EBF2", "12151C"},
            {"SegText", "4C5B70", "CBD4E4"},
            {"SegHover", "66FFFFFF", "22FFFFFF"},
            {"ToggleOff", "C8CFD9", "545D6E"},
            {"MutedIcon", "63738A", "A4B3C9"},
            {"CopySuccess", "00AA60", "50DE92"},
            {"PicBack", "F3F5FA", "191D26"},
            {"Circle", "B6C1D2", "728099"},
            {"Scroll", "548190A8", "709AA8C2"},
            {"Red", "CB3544", "FF808A"},
            {"RedTint", "FFF0F1", "4C2D35"},
            {"RedButton", "D73F4C", "C8384B"},
            {"Veil", "44313C52", "8E02060D"},
            {"Return", "EDF0F5", "3B414F"},
            {"ToastBG", "F0223049", "FAE7ECF5"},
            {"ToastInk", "FFFFFF", "16233A"},
            {"AmberBG", "FFF0D4", "4B371F"},
            {"Amber", "A56303", "FFC779"},
            {"Gold", "E59400", "FFCB53"},
            {"EmptySheet", "FFFFFF", "263B57"},
        };
        readonly SystemTheme systemTheme=new SystemTheme();
        Func<Color> readAccent;
        Accent accent;
        bool? dark;
        Func<bool> readSystemDark=SystemTheme.IsDark;
        bool themeRefreshQueued;

        void SetupAppearance(){
            readAccent=systemTheme.Accent;
            N<RadioButton>(modes[prefs.Appearance]).IsChecked=true;
            N<RadioButton>(languages[prefs.Language]).IsChecked=true;
            SetupDisplayStyle();
            for(int i=0;i<modes.Length;i++){
                int k=i;
                N<RadioButton>(modes[k]).Checked+=delegate{
                    if(prefs.Appearance==k)return;
                    StopRecording();
                    prefs.Appearance=k;
                    UpdateTheme();
                    SavePrefs();
                };
            }
            for(int i=0;i<languages.Length;i++){
                int k=i;
                N<RadioButton>(languages[k]).Checked+=delegate{
                    if(prefs.Language==k)return;
                    StopRecording();Dismiss();
                    prefs.Language=k;
                    ApplyLanguage();
                    SavePrefs();
                };
            }
            UpdateTheme();
            ApplyLanguage();
        }

        void ThemeChanged(){
            if(exiting || themeRefreshQueued || window.Dispatcher.HasShutdownStarted)return;
            themeRefreshQueued=true;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                themeRefreshQueued=false;
                if(!exiting)UpdateTheme();
            }));
        }
        void UpdateTheme(){
            ApplyPalette(SystemTheme.Resolve(prefs.Appearance, prefs.Appearance==2 && readSystemDark()));
        }
        static Color ColorOf(string hex){return (Color)ColorConverter.ConvertFromString("#"+hex);}
        void ApplyPalette(bool night){
            ApplyPalette(night,readAccent());
        }
        void ApplyPalette(bool night,Color color){
            bool modeChanged=dark!=night || appliedFlat!=prefs.Flat;
            if(!modeChanged && accent!=null && accent.Source==color)return;
            dark=night;
            accent=new Accent(color,night);
            ApplyBrandIcon();
            ApplyTrayColors();
            if(!modeChanged && prefs.Flat)return;
            var controls=prefs.Flat?new Accent(Accent.Rgb(0x1668EC),night):accent;
            controls.Apply(window.Resources);
            window.Resources["CheckedInk"]=prefs.Flat?Brushes.White:window.Resources["Accent"];
            window.Resources["PinFill"]=prefs.Flat?Brushes.Transparent:window.Resources["Accent"];
            window.Resources["PinStroke"]=prefs.Flat?Accent.Brush(Accent.Rgb(night?0xF6BB60:0xA8670C)):window.Resources["Accent"];
            if(rail!=null)rail.InvalidateVisual();
            if(!modeChanged)return;
            for(int i=0;i<palette.GetLength(0);i++){
                var b=new SolidColorBrush(ColorOf(palette[i,night?2:1]));
                b.Freeze();window.Resources[palette[i,0]]=b;
            }
            ApplyDisplayStyle(night);
            var tipStyle=new Style(typeof(ToolTip));
            // Tooltips are hosted in a separate popup outside the panel's visual tree.
            tipStyle.Setters.Add(new Setter(TextOptions.TextFormattingModeProperty,TextFormattingMode.Ideal));
            tipStyle.Setters.Add(new Setter(TextOptions.TextHintingModeProperty,TextHintingMode.Fixed));
            tipStyle.Setters.Add(new Setter(FrameworkElement.UseLayoutRoundingProperty,true));
            tipStyle.Setters.Add(new Setter(UIElement.SnapsToDevicePixelsProperty,true));
            tipStyle.Setters.Add(new Setter(Control.BackgroundProperty,window.Resources["Pane"]));
            tipStyle.Setters.Add(new Setter(Control.BorderBrushProperty,window.Resources["PaneEdge"]));
            tipStyle.Setters.Add(new Setter(Control.ForegroundProperty,window.Resources["Ink"]));
            tipStyle.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(9,5,9,5)));
            if(Application.Current!=null)Application.Current.Resources[typeof(ToolTip)]=tipStyle;
        }

        void ApplyLanguage(){
            Strings.Language=prefs.Language;
            window.FontFamily=new FontFamily(fonts[prefs.Language]);
            window.Language=System.Windows.Markup.XmlLanguage.GetLanguage(
                new string[]{"zh-CN","en-US","ja-JP","ko-KR"}[prefs.Language]);
            window.Resources["UiApp"]=Strings.T("X剪贴板");
            window.Resources["UiAll"]=Strings.T("全部");
            window.Resources["UiText"]=Strings.T("文本");
            window.Resources["UiImage"]=Strings.T("图片");
            window.Resources["UiCopyOnly"]=Strings.T("仅复制到剪贴板");
            window.Resources["UiCopied"]=Strings.T("已复制");
            window.Resources["UiPaused"]=Strings.T("已暂停");
            window.Resources["UiResume"]=Strings.T("继续记录");
            window.Resources["UiBack"]=Strings.T("返回");
            window.Resources["UiSettings"]=Strings.T("设置");
            window.Resources["UiHide"]=Strings.T("隐藏到系统托盘 (Esc)");
            window.Resources["UiCleanTip"]=Strings.T("选择要清理的记录");
            window.Resources["UiClean"]=Strings.T("清理");
            window.Resources["UiCancel"]=Strings.T("取消");
            window.Resources["UiOpenPanel"]=Strings.T("呼出面板");
            window.Resources["UiShortcutTip"]=Strings.T("单击后按下新快捷键");
            window.Resources["UiTakeover"]=Strings.T("接管 Win + V");
            UpdateWinV();
            window.Resources["UiStartup"]=Strings.T("开机自启");
            window.Resources["UiPaste"]=Strings.T("点击记录时自动粘贴");
            window.Resources["UiSpace"]=Strings.T("历史记录占用");
            window.Resources["UiCounting"]=Strings.T("正在统计…");
            window.Resources["UiOpenFolder"]=Strings.T("打开文件夹");
            window.Resources["UiClear"]=Strings.T("清理记录");
            window.Resources["UiPrivacy"]=Strings.T("仅保存在本机，使用当前 Windows 账户加密");
            window.Resources["UiErase"]=Strings.T("确认删除");
            window.Resources["UiAppearance"]=Strings.T("外观");
            window.Resources["UiDisplayStyle"]=Strings.T("显示风格");
            window.Resources["UiLiquid"]=Strings.T("液态玻璃");
            window.Resources["UiFlat"]=Strings.T("扁平化");
            window.Resources["UiLanguage"]=Strings.T("语言");
            window.Resources["UiLight"]=Strings.T("明");
            window.Resources["UiDark"]=Strings.T("暗");
            window.Resources["UiSystem"]=Strings.T("跟随系统");
            UpdateAccentTip();
            window.Resources["UiSystemTip"]=Strings.T("同时跟随 Windows 的应用明暗模式");
            window.Resources["UiDelete"]=Strings.T("删除");
            window.Resources["UiSearch"]=Strings.T("搜索文本和图片中的文字");
            window.Resources["UiClearSearch"]=Strings.T("清空搜索");
            window.Resources["UiPinned"]=Strings.T("已置顶");
            window.Resources["UiPicTip"]=Strings.T("双击放大查看，滚轮缩放");
            window.Resources["UiPreview"]=Strings.T("图片预览");
            window.Resources["UiPreviewBack"]=Strings.T("返回列表 (Esc)");
            window.Resources["UiCopyPicture"]=Strings.T("复制原图");
            window.Resources["UiPicLoading"]=Strings.T("正在打开原图…");
            window.Resources["UiZoomHint"]=Strings.T("滚轮缩放 · 拖动查看 · 双击切换原始大小");
            window.Resources["UiLarger"]=Strings.T("放大 (+)");
            window.Resources["UiSmaller"]=Strings.T("缩小 (−)");
            window.Resources["UiActual"]=Strings.T("原始大小 (100%)");
            window.Resources["UiFit"]=Strings.T("适应窗口");
            window.Resources["UiStar"]=Strings.T("点击⭐收藏");
            var starText=Strings.T("点击⭐收藏").Split('⭐');
            Set("StarLead",starText[0].Trim());
            Set("StarTail",starText[1].Trim());
            N<FrameworkElement>("ProjectStar").Margin=new Thickness(starText[0].Length==0?0:2,0,3,0);
            window.Resources["UiStarTip"]=Strings.T("在浏览器中打开项目页，点击 Star 收藏");
            window.Resources["UiProjectTip"]=Strings.T("在默认浏览器中打开 GitHub 仓库")+"\n"+ProjectUrl;
            UpdateSearchHelp();
            System.Windows.Automation.AutomationProperties.SetName(rail,Strings.T("记录导航"));
            foreach(var row in live)row.LanguageChanged();
            if(settings)UpdateSize();
            UpdateFooter();
            UpdateTray();
        }
        void UpdateTray(){
            if(menu==null || tray==null)return;
            menu.Items[0].Text=Strings.T("打开 X剪贴板");
            pauseItem.Text=Strings.T(paused?"继续记录":"暂停记录");
            menu.Items[2].Text=Strings.T("设置");
            menu.Items[4].Text=Strings.T("退出");
            tray.Text=paused?Strings.T("X剪贴板 · 已暂停"):Strings.T("X剪贴板")+
                ((hotkeys!=null && hotkeys.Active)?" · "+prefs.Shortcut:"");
        }

        void ApplyTrayColors(){
            if(menu==null)return;
            bool night=dark==true;
            var bg=night?Drawing.Color.FromArgb(38,42,51):Drawing.Color.White;
            var fg=night?Drawing.Color.WhiteSmoke:Drawing.Color.FromArgb(29,39,56);
            menu.BackColor=bg;menu.ForeColor=fg;
            var hover=accent.Tint(night?0x262A33:0xFFFFFF,night?.25:.12);
            menu.Renderer=new TrayRenderer(new TrayPalette(bg,night,Drawing.Color.FromArgb(hover.R,hover.G,hover.B)));
            foreach(Forms.ToolStripItem item in menu.Items)item.ForeColor=fg;
        }
        // Keep the native tray menu and its keyboard handling. Render its four
        // short labels through the same WPF text path as the main panel.
        sealed class TrayRenderer : Forms.ToolStripProfessionalRenderer {
            internal TrayRenderer(TrayPalette colors):base(colors){RoundedEdges=false;}

            protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e){
                var area=e.TextRectangle;
                if(String.IsNullOrEmpty(e.Text) || area.Width<=0 || area.Height<=0)return;
                try{
                    double dx=e.Graphics.DpiX/96.0,dy=e.Graphics.DpiY/96.0;
                    var brush=new SolidColorBrush(Color.FromArgb(e.TextColor.A,e.TextColor.R,e.TextColor.G,e.TextColor.B));
                    var label=new TextBlock{
                        Text=e.Text,Foreground=brush,FontFamily=new FontFamily(e.TextFont.Name+", "+fonts[Strings.Language]),
                        FontSize=e.TextFont.SizeInPoints*96.0/72,
                        FontWeight=e.TextFont.Bold?FontWeights.Bold:FontWeights.Normal,
                        UseLayoutRounding=true,SnapsToDevicePixels=true,TextWrapping=TextWrapping.NoWrap
                    };
                    TextOptions.SetTextFormattingMode(label,TextFormattingMode.Ideal);
                    TextOptions.SetTextRenderingMode(label,TextRenderingMode.Grayscale);
                    TextOptions.SetTextHintingMode(label,TextHintingMode.Fixed);
                    VisualTreeHelper.SetRootDpi(label,new DpiScale(dx,dy));
                    label.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
                    label.Arrange(new Rect(label.DesiredSize));
                    int w=(int)Math.Ceiling(label.DesiredSize.Width*dx),h=(int)Math.Ceiling(label.DesiredSize.Height*dy);
                    if(w<1 || h<1)return;
                    var frame=new RenderTargetBitmap(w,h,96*dx,96*dy,PixelFormats.Pbgra32);
                    frame.Render(label);
                    using(var bitmap=new Drawing.Bitmap(w,h,Drawing.Imaging.PixelFormat.Format32bppPArgb)){
                        var data=bitmap.LockBits(new Drawing.Rectangle(0,0,w,h),Drawing.Imaging.ImageLockMode.WriteOnly,bitmap.PixelFormat);
                        try{frame.CopyPixels(Int32Rect.Empty,data.Scan0,data.Stride*h,data.Stride);}
                        finally{bitmap.UnlockBits(data);}
                        // A bitmap defaults to 96 DPI. Preserve the rendered pixel
                        // dimensions even when the menu is on a high-DPI display.
                        var target=new Drawing.Rectangle(area.Left,area.Top+(area.Height-h)/2,w,h);
                        e.Graphics.DrawImage(bitmap,target,0,0,w,h,Drawing.GraphicsUnit.Pixel);
                    }
                }catch(Exception){
                    // Keep the menu usable if device resources become unavailable.
                    base.OnRenderItemText(e);
                }
            }
        }
        sealed class TrayPalette : Forms.ProfessionalColorTable{
            readonly Drawing.Color bg,line,hover;
            internal TrayPalette(Drawing.Color bg,bool night,Drawing.Color hover){
                this.bg=bg;
                line=night?Drawing.Color.FromArgb(65,70,83):Drawing.Color.FromArgb(216,223,233);
                this.hover=hover;
            }
            public override Drawing.Color ToolStripDropDownBackground {get{return bg;}}
            public override Drawing.Color MenuBorder {get{return line;}}
            public override Drawing.Color MenuItemSelected {get{return hover;}}
            public override Drawing.Color MenuItemBorder {get{return hover;}}
            public override Drawing.Color SeparatorDark {get{return line;}}
            public override Drawing.Color SeparatorLight {get{return bg;}}
        }
    }
}
