using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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
            {"Ink", "1D2738", "F2F4F8"},
            {"Muted", "68768B", "ADB7CA"},
            {"ControlInk", "4B586C", "C7D0DF"},
            {"Meta", "526175", "C0CADA"},
            {"Subtle", "75839A", "A7B4C9"},
            {"Blue", "1768E5", "7EB8FF"},
            {"AccentInk", "1262DC", "91C2FF"},
            {"Pane", "FFFFFF", "262A33"},
            {"PaneEdge", "E1E6F0", "393F4B"},
            {"WindowEdge", "CAD3DF", "4A5060"},
            {"Divider", "EBEFF4", "393F4A"},
            {"Rule", "DEE5F0", "343B47"},
            {"ShadowBase", "F5F7FA", "14171C"},
            {"CardHover", "FBFDFF", "2A3341"},
            {"HoverEdge", "A4C8FF", "4975AD"},
            {"ActiveCard", "EEF6FF", "223A55"},
            {"Press", "240E3875", "28FFFFFF"},
            {"Hover", "120E3875", "12FFFFFF"},
            {"Focus", "151E70EE", "203D91F2"},
            {"SegBar", "E6EBF2", "12151C"},
            {"SegText", "606B7C", "B9C2D1"},
            {"SegOn", "FFFFFF", "374356"},
            {"SegHover", "66FFFFFF", "22FFFFFF"},
            {"ToggleOff", "C8CFD9", "545D6E"},
            {"MutedIcon", "63738A", "A4B3C9"},
            {"TextBadge", "E9F2FF", "273C5A"},
            {"TextIcon", "2475E7", "85BCFF"},
            {"PicBadge", "F2ECFF", "423456"},
            {"PicIcon", "8057DC", "CAABFF"},
            {"PicBack", "F3F5FA", "191D26"},
            {"Circle", "B6C1D2", "728099"},
            {"Scroll", "548190A8", "709AA8C2"},
            {"MatchBack", "DCEBFF", "274C78"},
            {"MatchInk", "074DAA", "D2EBFF"},
            {"Red", "CB3544", "FF808A"},
            {"RedTint", "FFF0F1", "4C2D35"},
            {"RedButton", "D73F4C", "C8384B"},
            {"Veil", "44313C52", "8E02060D"},
            {"Pill", "EDF3FE", "293D59"},
            {"Return", "EDF0F5", "3B414F"},
            {"ToastBG", "F0223049", "FAE7ECF5"},
            {"ToastInk", "FFFFFF", "16233A"},
            {"AmberBG", "FFF0D4", "4B371F"},
            {"Amber", "A56303", "FFC779"},
            {"EmptyCircle", "E5EFFF", "202E45"},
            {"EmptyBack", "B5D6FF", "315783"},
            {"EmptySheet", "FFFFFF", "263B57"},
            {"EmptyLine", "90BBF9", "6DADF4"},
        };
        bool? dark;
        Func<bool> readSystemDark=SystemTheme.IsDark;
        bool themeRefreshQueued;

        void SetupAppearance(){
            N<RadioButton>(modes[prefs.Appearance]).IsChecked=true;
            N<RadioButton>(languages[prefs.Language]).IsChecked=true;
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
            if(themeRefreshQueued || prefs.Appearance!=2)return;
            themeRefreshQueued=true;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                themeRefreshQueued=false;
                if(!exiting && prefs.Appearance==2)UpdateTheme();
            }));
        }
        void UpdateTheme(){
            ApplyPalette(SystemTheme.Resolve(prefs.Appearance, prefs.Appearance==2 && readSystemDark()));
        }
        static Color ColorOf(string hex){return (Color)ColorConverter.ConvertFromString("#"+hex);}
        void ApplyPalette(bool night){
            if(dark==night)return;
            dark=night;
            for(int i=0;i<palette.GetLength(0);i++){
                var b=new SolidColorBrush(ColorOf(palette[i,night?2:1]));
                b.Freeze();window.Resources[palette[i,0]]=b;
            }
            var gradient=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(.25,1)};
            gradient.GradientStops.Add(new GradientStop(ColorOf(night?"20242C":"FAFCFF"),0));
            gradient.GradientStops.Add(new GradientStop(ColorOf(night?"191C23":"F1F4F9"),.66));
            gradient.GradientStops.Add(new GradientStop(ColorOf(night?"1B1F27":"F6F8FC"),1));
            gradient.Freeze();window.Resources["SurfaceFill"]=gradient;
            var tipStyle=new Style(typeof(ToolTip));
            tipStyle.Setters.Add(new Setter(Control.BackgroundProperty,window.Resources["Pane"]));
            tipStyle.Setters.Add(new Setter(Control.BorderBrushProperty,window.Resources["PaneEdge"]));
            tipStyle.Setters.Add(new Setter(Control.ForegroundProperty,window.Resources["Ink"]));
            tipStyle.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(9,5,9,5)));
            if(Application.Current!=null)Application.Current.Resources[typeof(ToolTip)]=tipStyle;
            if(rail!=null)rail.InvalidateVisual();
            ApplyTrayColors();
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
            window.Resources["UiWhileRunning"]=Strings.T("仅在 X剪贴板运行时生效");
            window.Resources["UiStartup"]=Strings.T("开机自启");
            window.Resources["UiPaste"]=Strings.T("点击记录时自动粘贴");
            window.Resources["UiSpace"]=Strings.T("历史记录占用");
            window.Resources["UiCounting"]=Strings.T("正在统计…");
            window.Resources["UiOpenFolder"]=Strings.T("打开文件夹");
            window.Resources["UiClear"]=Strings.T("清理记录");
            window.Resources["UiPrivacy"]=Strings.T("仅保存在本机，使用当前 Windows 账户加密");
            window.Resources["UiErase"]=Strings.T("确认删除");
            window.Resources["UiAppearance"]=Strings.T("外观");
            window.Resources["UiLanguage"]=Strings.T("语言");
            window.Resources["UiLight"]=Strings.T("明");
            window.Resources["UiDark"]=Strings.T("暗");
            window.Resources["UiSystem"]=Strings.T("跟随系统");
            window.Resources["UiDelete"]=Strings.T("删除");
            window.Resources["UiSearch"]=Strings.T("搜索文本和图片中的文字");
            window.Resources["UiClearSearch"]=Strings.T("清空搜索");
            window.Resources["UiPinned"]=Strings.T("已置顶");
            UpdateSearchHelp();
            UpdateFullButton();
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
            menu.Renderer=new Forms.ToolStripProfessionalRenderer(new TrayPalette(bg,night)){RoundedEdges=false};
            foreach(Forms.ToolStripItem item in menu.Items)item.ForeColor=fg;
        }
        sealed class TrayPalette : Forms.ProfessionalColorTable{
            readonly Drawing.Color bg,line,hover;
            internal TrayPalette(Drawing.Color bg,bool night){
                this.bg=bg;
                line=night?Drawing.Color.FromArgb(65,70,83):Drawing.Color.FromArgb(216,223,233);
                hover=night?Drawing.Color.FromArgb(51,76,109):Drawing.Color.FromArgb(228,240,255);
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
