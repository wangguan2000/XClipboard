using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using FilePath=System.IO.Path;
using Drawing=System.Drawing;

namespace XClip
{
    internal sealed partial class Panel
    {
        static void Check(bool value,string name)
        {
            if(!value)throw new Exception(name);
            Console.WriteLine("PASS "+name);
        }
        static double Channel(byte n)
        {
            double d=n/255.0;
            return d<=.04045?d/12.92:Math.Pow((d+.055)/1.055,2.4);
        }
        static double Brightness(Color c)
        {
            return .2126*Channel(c.R)+.7152*Channel(c.G)+.0722*Channel(c.B)+.05;
        }
        static double Contrast(Color a,Color b)
        {
            double first=Brightness(a),second=Brightness(b);
            return Math.Max(first,second)/Math.Min(first,second);
        }
        static Color Value(ResourceDictionary d,string key)
        {
            return ((SolidColorBrush)d[key]).Color;
        }

        static void ContrastChecks()
        {
            int count=0;
            double minimum=100,markMinimum=100;
            var resources=new ResourceDictionary();
            for(int red=0;red<=255;red+=17)
            for(int green=0;green<=255;green+=17)
            for(int blue=0;blue<=255;blue+=17)
            foreach(bool night in new[]{true,false}){
                var accent=new Accent(Color.FromRgb((byte)red,(byte)green,(byte)blue),night);
                accent.Apply(resources);
                ++count;
                double text=new[]{
                    Contrast(accent.Ink,Value(resources,"SegOn")),
                    Contrast(accent.Ink,Value(resources,"Pill")),
                    Contrast(accent.Ink,Value(resources,"TextBadge")),
                    Contrast(accent.HighlightInk,accent.Highlight),
                    Contrast(accent.Fill,Colors.White),
                    Contrast(Value(resources,"PicIcon"),Value(resources,"PicBadge"))
                }.Min();
                double mark=Contrast(accent.Toggle,Colors.White);
                if(night && Contrast(accent.Toggle,Accent.Rgb(0x262A33))<3)
                    throw new Exception("Dark toggle lacks contrast "+accent.Source);
                if(text<4.5 || mark<3)
                    throw new Exception("contrast "+accent.Source+" dark="+night+" text="+text+" mark="+mark);
                minimum=Math.Min(minimum,text);
                markMinimum=Math.Min(markMinimum,mark);
            }
            Check(count==8192,String.Format("4096 RGB accents in both modes, minimum text contrast {0:F2}, checkmark {1:F2}",minimum,markMinimum));
            foreach(bool night in new[]{false,true}){
                using(var navy=SmallIcon(new Accent(Accent.Rgb(0x002244),night)))
                using(var sky=SmallIcon(new Accent(Accent.Rgb(0xBBDDFF),night)))
                    Check(!IconPixels(navy).SequenceEqual(IconPixels(sky)),"same hue at two lightnesses has distinct icon pixels, dark="+night);
            }
        }

        static byte[] IconPixels(Drawing.Icon current)
        {
            if(current==null || current.Handle==IntPtr.Zero)throw new Exception("missing tray icon");
            using(var bmp=current.ToBitmap()){
                var pixels=new byte[bmp.Width*bmp.Height*4];
                var data=bmp.LockBits(new Drawing.Rectangle(0,0,bmp.Width,bmp.Height),
                    Drawing.Imaging.ImageLockMode.ReadOnly,Drawing.Imaging.PixelFormat.Format32bppArgb);
                try{Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}
                finally{bmp.UnlockBits(data);}
                return pixels;
            }
        }
        void ArrangeAccent(Size size)
        {
            frameHost.Measure(size);
            frameHost.Arrange(new Rect(size));
            frameHost.UpdateLayout();
            ResizeContent(frameHost.ActualWidth,frameHost.ActualHeight);
            frameHost.UpdateLayout();
        }
        void CheckCapsules(string name)
        {
            var host=N<Grid>(name);
            var track=(Border)host.Parent;
            var group=(System.Windows.Controls.Primitives.UniformGrid)host.Children[1];
            double gap=track.Padding.Left;
            double width=(track.ActualWidth-2*gap)/group.Columns;
            if(gap<=0 || Math.Abs(track.ActualHeight/2-track.CornerRadius.TopLeft)>.01)
                throw new Exception("Invalid selector track "+name);
            for(int i=0;i<group.Children.Count;i++){
                var radio=(RadioButton)group.Children[i];
                var tile=(Border)radio.Template.FindName("Tile",radio);
                var pos=tile.TranslatePoint(new Point(),track);
                if(Math.Abs(pos.X-gap-i*width)>.01 || Math.Abs(pos.Y-gap)>.01 ||
                   Math.Abs(width-tile.ActualWidth)>.01 || Math.Abs(track.ActualHeight-2*gap-tile.ActualHeight)>.01 ||
                   Math.Abs(tile.ActualHeight/2-tile.CornerRadius.TopLeft)>.01)
                    throw new Exception("Uneven capsule "+radio.Name+" at "+pos+" size "+tile.RenderSize);
            }
        }
        void CheckSpacing()
        {
            Config(true);
            foreach(var language in languages){
                N<RadioButton>(language).IsChecked=true;
                foreach(double dpi in new[]{1d,1.25,1.5,1.75,2}){
                    VisualTreeHelper.SetRootDpi(frameHost,new DpiScale(dpi,dpi));
                    foreach(var size in new[]{new Size(344,450),new Size(404,530),new Size(586,722)}){
                        ArrangeAccent(size);
                        if(prefs.Flat){
                            CheckCapsules("ModeGlass");
                            CheckCapsules("StyleGlass");
                            CheckCapsules("LanguageGlass");
                        }
                        var dot=N<Ellipse>("AccentDot");
                        double end=dot.TranslatePoint(new Point(dot.ActualWidth,0),N<RadioButton>("Light")).X;
                        var expected=prefs.Flat?Accent.Rgb(0x1668EC):accent.Source;
                        if(end > -5 || dot.ActualWidth<10 || ((SolidColorBrush)dot.Fill).Color!=expected)
                            throw new Exception("Appearance swatch overlap "+language+" "+dpi+" "+size+" "+end);
                        if(String.IsNullOrEmpty(((StackPanel)dot.Parent).ToolTip as string))throw new Exception("Missing swatch tip");
                        var label=N<TextBlock>("StyleLabel");
                        var motto=N<TextBlock>("Motto");
                        if(label.TranslatePoint(new Point(label.ActualWidth,0),N<RadioButton>("Liquid")).X>-4 ||
                           motto.TranslatePoint(new Point(0,motto.ActualHeight),contentArea).Y>contentArea.ActualHeight)
                            throw new Exception("Style row or footer overflow "+language+" "+dpi+" "+size);
                    }
                }
            }
            Check(true,(prefs.Flat?"flat capsules and swatch":"glass swatch")+" fit with four languages, five DPI scales and three window sizes");
            Config(false);
        }

        [DllImport("user32.dll")] static extern uint GetGuiResources(IntPtr process, uint flags);

        async Task CheckAccent()
        {
            Check(!IsInstallation() && iconTimer==null,"portable/test binary never updates installed shortcuts");
            Check(window.Icon!=null && accent.Source==systemTheme.Accent() && icon!=null,"current Windows accent and icon at launch");
            var osColor=Accent.Rgb(0x0078D4);
            bool night=false,handled=false;
            int reads=0;
            readAccent=delegate{reads++;return osColor;};
            readSystemDark=()=>night;
            UpdateTheme();
            SetupTray(false);
            var logo=window.Icon;
            var blue=IconPixels(tray.Icon);
            var text=N<RadioButton>("All");
            var initial=Value(window.Resources,"Accent");
            var red=Value(window.Resources,"Red");
            var hover=((System.Windows.Forms.ToolStripProfessionalRenderer)menu.Renderer).ColorTable.MenuItemSelected;
            reads=0;
            for(int i=0;i<12;i++)Message(IntPtr.Zero,0x320,IntPtr.Zero,IntPtr.Zero,ref handled);
            osColor=Accent.Rgb(0x9519C9);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Check(!handled && reads==1 && !themeRefreshQueued && dark==false && accent.Source==osColor &&
                window.Icon!=logo && window.Icon==N<Image>("Logo").Source && !window.IsVisible &&
                tray.Icon==icon && !blue.SequenceEqual(IconPixels(tray.Icon)),
                "coalesced accent-only notifications update hidden panel and tray pixels");
            ArrangeAccent(new Size(404,530));
            Check(((SolidColorBrush)text.Foreground).Color==accent.Ink && accent.Ink!=initial &&
                ((SolidColorBrush)N<TextBox>("SearchField").SelectionBrush).Color==Value(window.Resources,"Selection") &&
                ((System.Windows.Forms.ToolStripProfessionalRenderer)menu.Renderer).ColorTable.MenuItemSelected!=hover &&
                red==Value(window.Resources,"Red"),"selected tab, native menu and search update while destructive actions remain red");
            logo=window.Icon;
            var oldIcon=icon;
            UpdateTheme();
            Check(logo==window.Icon && oldIcon==icon,"unchanged accent does not recreate icons");
            var light=IconPixels(icon);
            night=true;
            Message(IntPtr.Zero,0x031A,IntPtr.Zero,IntPtr.Zero,ref handled);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Check(dark==true && !light.SequenceEqual(IconPixels(icon)) && logo!=window.Icon,
                "app mode change alone repaints glass and X in both icons");
            N<RadioButton>("Light").IsChecked=true;
            osColor=Accent.Rgb(0xffc400);
            Message(IntPtr.Zero,0x001A,IntPtr.Zero,IntPtr.Zero,ref handled);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Check(dark==false && accent.Source==osColor && Contrast(accent.Ink,Colors.White)>=4.5,
                "manual light mode keeps its brightness while tracking a yellow accent");
            N<RadioButton>("Dark").IsChecked=true;
            night=false;
            osColor=Accent.Rgb(0x004121);
            systemTheme.Listen(ThemeChanged);
            var callback=typeof(SystemTheme).GetMethod("OnColorsChanged",BindingFlags.NonPublic|BindingFlags.Instance);
            await Task.Run(delegate{callback.Invoke(systemTheme,new object[]{null,null});});
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Check(dark==true && accent.Source==osColor,"WinRT worker notification uses dispatcher and respects fixed dark mode");
            N<RadioButton>("SystemMode").IsChecked=true;
            Check(dark==false && !exiting && !recording && bridge==null,"follow system resumes immediately without clipboard access");
            CheckSpacing();
            N<RadioButton>("Flat").IsChecked=true;
            CheckSpacing();
            N<RadioButton>("Liquid").IsChecked=true;
            using(var process=Process.GetCurrentProcess()){
                var previous=GetGuiResources(process.Handle,1);
                for(int i=0;i<64;i++){
                    ApplyPalette((i&1)==0,Accent.Rgb(0x14710B+i*0x27515));
                    if(ReferenceEquals(oldIcon,icon) || tray.Icon!=icon)throw new Exception("stale icon");
                    oldIcon=icon;
                    if(i%8==0)await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                }
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                long delta=(long)GetGuiResources(process.Handle,1)-previous;
                Check(delta<10,"64 theme changes without accumulating native icon handles (delta "+delta+")");
            }
            int atEnd=reads;
            ThemeChanged();
            End();
            await Task.Run(delegate{callback.Invoke(systemTheme,new object[]{null,null});});
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Check(atEnd==reads && !themeRefreshQueued,"pending and late callbacks ignored on exit");
        }

        [STAThread]static int Main()
        {
            int result=1;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{
                try{
                    ContrastChecks();
                    string home=Directory.CreateDirectory(FilePath.GetFullPath("bin/accent-"+Guid.NewGuid().ToString("N"))).FullName;
                    using(var panel=new Panel(home))await panel.CheckAccent();
                    result=0;
                }catch(Exception e){Console.WriteLine(e);}
                finally{app.Shutdown();}
            };
            app.Run();
            return result;
        }
    }
}
