using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XClip;
using XClipSetup;

class SetupViewTests
{
    const BindingFlags Access = BindingFlags.Static | BindingFlags.NonPublic;
    static void Put(string name, object value) { typeof(Setup).GetField(name, Access).SetValue(null,value); }
    [STAThread] static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Put("Root", @"C:\Users\Demo\AppData\Local\Programs\XClip");
        Put("UserData", @"C:\Users\Demo\AppData\Local\XClip");
        var titles = new [] { "安装 X剪贴板","Install X Clipboard","Xクリップボードのインストール","X 클립보드 설치" };
        for(int mode=0;mode<=1;mode++){
            Put("appearance",mode);
            foreach(bool removal in new [] { false,true }) {
                var dialog=(Window)typeof(Setup).GetMethod("CreateDialog",Access)
                    .Invoke(null,new object[]{removal,new Action(delegate{throw new Exception("Unexpected installation");})});
                var panel=(FrameworkElement)dialog.Content;
                for(int lang=0;lang<4;lang++){
                    var previous=dialog.Icon;
                    var scheme=new Accent(Accent.Rgb(new[]{0x8C4CDE,0x008358,0xFFC000,0xC84832}[lang]),mode==1);
                    var option=(CheckBox)dialog.FindName("Desktop");
                    option.IsChecked=!removal;
                    Setup.Paint(dialog,removal,scheme);
                    ((RadioButton)dialog.FindName("Lang"+lang)).IsChecked=true;
                    panel.Measure(new Size(424,Double.PositiveInfinity));
                    panel.Arrange(new Rect(0,0,424,panel.DesiredSize.Height));
                    panel.UpdateLayout();
                    TextChecks.Tree(panel,"setup "+lang+" dark="+mode+" removing="+removal);
                    var choice=(RadioButton)dialog.FindName("Lang"+lang);
                    var glass=(GlassMotion)((Grid)dialog.FindName("LanguageGlass")).Children[0];
                    if(glass.IsHitTestVisible || glass.Current.Width<60 ||
                       Math.Abs(glass.Current.Width-choice.ActualWidth)>.01 ||
                       Math.Abs(glass.Current.X-choice.TranslatePoint(new Point(),glass).X)>.01)
                        throw new Exception("Installer language lens is misaligned");
                    var primary=(Button)dialog.FindName("Confirm");
                    if(previous==dialog.Icon || ((Image)dialog.FindName("Logo")).Source!=dialog.Icon ||
                       ((SolidColorBrush)choice.Foreground).Color!=scheme.Ink ||
                       ((SolidColorBrush)primary.Background).Color!=(removal?Accent.Rgb(0xC93344):scheme.Fill))
                        throw new Exception("Themed installer icon, language or action did not update");
                    if(!removal && ((SolidColorBrush)((Border)option.Template.FindName("Box",option)).Background).Color!=scheme.Toggle)
                        throw new Exception("Themed checkbox missing");
                    if(!removal && !((TextBlock)dialog.FindName("Hint")).Text.StartsWith("1.5.5"))
                        throw new Exception("Installer version missing");
                    if(!removal && dialog.Title!=titles[lang])throw new Exception("Incorrect title");
                    var errorBox=(ScrollViewer)dialog.FindName("ErrorBox");
                    if(errorBox.Visibility!=Visibility.Collapsed)throw new Exception("Stale setup error");
                    var message=(TextBlock)dialog.FindName("ErrorText");
                    message.Text=new string('W',400);
                    errorBox.Visibility=Visibility.Visible;
                    panel.Measure(new Size(424,Double.PositiveInfinity));
                    panel.Arrange(new Rect(0,0,424,panel.DesiredSize.Height));
                    panel.UpdateLayout();
                    TextChecks.Mode(message,"setup error");
                    if(errorBox.ActualHeight<15 || errorBox.ActualHeight>73 || errorBox.ScrollableHeight<=0)
                        throw new Exception("Setup error was not bounded");
                    errorBox.Visibility=Visibility.Collapsed;
                    panel.Measure(new Size(424,Double.PositiveInfinity));
                    panel.Arrange(new Rect(0,0,424,panel.DesiredSize.Height));
                    panel.UpdateLayout();
                    if(panel.DesiredSize.Height<140 || panel.DesiredSize.Height>520 || dialog.Icon==null)
                        throw new Exception("Setup layout is invalid");
                    var bmp=new RenderTargetBitmap(425,520,96,96,PixelFormats.Pbgra32);
                    bmp.Render(panel);
                    if(!removal && lang==2 && mode==1){
                        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                        using(var file=File.Create(@"bin\setup-ja.png"))png.Save(file);
                    }
                    if(!removal && lang==0){
                        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                        using(var file=File.Create(@"bin\setup-zh-"+mode+".png"))png.Save(file);
                    }
                }
                var lens=(GlassMotion)((Grid)dialog.FindName("LanguageGlass")).Children[0];
                double w=lens.ActualWidth;
                lens.PressAt(w*.875,10);
                lens.ReleaseAt(new Point(w*.80,14),49);
                if(((RadioButton)dialog.FindName("Lang2")).IsChecked!=true)
                    throw new Exception("Installer short left flick failed");
                lens.PressAt(w*.625,60);
                lens.ReleaseAt(new Point(-60,35),110);
                if(((RadioButton)dialog.FindName("Lang0")).IsChecked!=true || (!removal && dialog.Title!=titles[0]))
                    throw new Exception("Installer left overshoot failed");
                lens.PressAt(w*.125,120);
                lens.ReleaseAt(new Point(w+60,14),149);
                if(((RadioButton)dialog.FindName("Lang3")).IsChecked!=true || (!removal && dialog.Title!=titles[3]))
                    throw new Exception("Installer right overshoot failed");
                dialog.Close();
            }
        }
        app.Shutdown();
        Console.WriteLine("PASS installer and uninstaller layouts across all four languages in light and dark modes");
        Console.WriteLine("PASS installer glass follows the exact language button bounds");
        Console.WriteLine("PASS installer and uninstaller language flicks and overshoots in both directions");
        Console.WriteLine("PASS live accent repaints setup icons, checkbox and controls, keeping uninstall red");
    }
}
