using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace XClip
{
    internal sealed partial class Panel
    {
        GlassMotion[] motion;
        bool? appliedFlat;

        void SetupDisplayStyle(){
            N<RadioButton>(prefs.Flat?"Flat":"Liquid").IsChecked=true;
            motion=new[]{
                GlassMotion.Attach(N<Grid>("FilterGlass")),
                GlassMotion.Attach(N<Grid>("ModeGlass")),
                GlassMotion.Attach(N<Grid>("StyleGlass")),
                GlassMotion.Attach(N<Grid>("LanguageGlass")),
                GlassMotion.Attach(N<CheckBox>("WinV")),
                GlassMotion.Attach(N<CheckBox>("Startup")),
                GlassMotion.Attach(N<CheckBox>("Paste"))
            };
            N<RadioButton>("Liquid").Checked+=delegate{ChangeStyle(false);};
            N<RadioButton>("Flat").Checked+=delegate{ChangeStyle(true);};
        }
        void ChangeStyle(bool flat){
            if(prefs.Flat==flat)return;
            StopRecording();
            prefs.Flat=flat;
            UpdateTheme();
            if(!prefs.SaveStyle())Notify("设置仅本次有效，请检查存储目录权限");
        }
        void UpdateAccentTip(){
            window.Resources["UiAccentTip"]=Strings.T(prefs.Flat?
                "扁平化界面使用蓝色，图标跟随 Windows 强调色":"图标和界面颜色随 Windows 强调色变化");
        }

        // Fixed cool neutrals and blue for the panel. The icon still uses the Windows accent.
        static readonly string[,] flatPalette={
            {"SurfaceFill","F1F4F9","191F29"},
            {"Pane","FFFFFF","252E3C"},
            {"Ink","19263A","F0F4FB"},
            {"Muted","62738B","A9B7CA"},
            {"Divider","DFE5EE","354050"},
            {"SegBar","E1E7F0","303A4B"},
            {"Accent","1261DC","91BFFF"},
            {"ToggleOn","1668EC","2769CD"},
            {"Pill","E3EEFF","253F62"},
            {"WindowEdge","D4DCE7","303C50"},
            {"ToggleOff","C4CDDD","535F71"},
            {"Scroll","C4CEDD","46546B"},
            {"PicIcon","7351CB","C0B2FF"},
            {"PicBadge","EFEBFF","443969"},
            {"SegHover","CBDAF2","3F526E"}
        };
        void ApplyDisplayStyle(bool night){
            bool flat=prefs.Flat;
            var r=window.Resources;
            if(flat){
                for(int i=0;i<flatPalette.GetLength(0);i++)
                    r[flatPalette[i,0]]=Accent.Brush(ColorOf(flatPalette[i,night?2:1]));
                r["PicBack"]=r["SurfaceFill"];
                r["Meta"]=r["Ink"];
                r["PaneEdge"]=Brushes.Transparent;
                r["MutedIcon"]=r["Subtle"]=r["Muted"];
                r["TextBadge"]=r["Pill"];r["TextIcon"]=r["Accent"];
                r["SegText"]=r["ControlInk"]=r["Ink"];
                r["Rule"]=r["Divider"];
            }else{
                var gradient=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(.25,1)};
                gradient.GradientStops.Add(new GradientStop(ColorOf(night?"20242C":"FAFCFF"),0));
                gradient.GradientStops.Add(new GradientStop(ColorOf(night?"191C23":"F1F4F9"),.66));
                gradient.GradientStops.Add(new GradientStop(ColorOf(night?"1B1F27":"F6F8FC"),1));
                gradient.Freeze();r["SurfaceFill"]=gradient;
            }
            r["CheckedFill"]=flat?r["ToggleOn"]:Brushes.Transparent;
            r["TabFill"]=flat?r["SegBar"]:Brushes.Transparent;
            var rail=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            rail.GradientStops.Add(new GradientStop(ColorOf(night?"10141D":"DDE4ED"),0));
            rail.GradientStops.Add(new GradientStop(ColorOf(night?"191F2B":"E7EDF4"),.22));
            rail.GradientStops.Add(new GradientStop(ColorOf(night?"1B212D":"EBEFF6"),1));
            rail.Freeze();
            r["TabTrack"]=flat?Brushes.Transparent:(Brush)rail;
            r["SelectorTrack"]=flat?r["SegBar"]:rail;
            r["TabMargin"]=new Thickness(flat?10:14,0,flat?10:14,0);
            r["TabGap"]=flat?new Thickness(4,0,4,0):new Thickness(0);
            r["TabPadding"]=flat?new Thickness(0,1,0,1):new Thickness(3);
            r["TabRadius"]=new CornerRadius(flat?17:15);
            // Concentric capsules. Keep the inset fractional at intermediate DPI scales.
            const double height=30, inset=3;
            r["SelectorHeight"]=height;
            r["SelectorInset"]=new Thickness(inset);
            r["SelectorRadius"]=new CornerRadius(height/2);
            r["TileRadius"]=new CornerRadius(height/2-inset);
            r["SearchRadius"]=new CornerRadius(flat?17:10);
            r["HintRadius"]=new CornerRadius(flat?10:5);
            r["CardRadius"]=new CornerRadius(flat?18:13);
            r["CardMargin"]=new Thickness(0,0,1,flat?6:8);
            r["CardPadding"]=flat?new Thickness(12,7,10,8):new Thickness(12,8,10,11);
            r["GroupRadius"]=new CornerRadius(flat?16:13);
            r["ButtonRadius"]=new CornerRadius(flat?15:8);
            if(appliedFlat!=flat){
                appliedFlat=flat;
                foreach(var element in motion)element.SetFlat(flat);
                Show("WindowShadow",!flat);
                ResizeContent(frameHost.ActualWidth,frameHost.ActualHeight);
                UpdateAccentTip();
            }
        }
    }
}
