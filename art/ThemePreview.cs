// Render the real panel against simulated Windows accent events. No OS settings are changed.
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace XClip
{
    internal sealed partial class Panel
    {
        static readonly int[] swatches={0x0078D4,0x8C4CDE,0x009A79,0xE55737};
        static readonly int[] steps={0,1,1,2,3};
        static readonly string[] toneZh={"蓝色","紫罗兰","青绿","珊瑚橙"};
        static readonly string[] toneEn={"Blue","Violet","Jade","Coral"};

        static void ModeSymbol(DrawingContext dc,Point center,bool night,Brush ink)
        {
            var outline=new Pen(ink,1.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            if(night){
                dc.PushTransform(new TranslateTransform(center.X,center.Y));
                dc.DrawGeometry(null,outline,Geometry.Parse("M-3,-9 C-5,0 2,5 9,3 A9.5,9.5 0 1 1 -3,-9 Z"));
                dc.Pop();
            }else{
                dc.DrawEllipse(null,outline,center,4.6,4.6);
                for(int j=0;j<8;j++){
                    var unit=new Vector(Math.Cos(j*Math.PI/4),Math.Sin(j*Math.PI/4));
                    dc.DrawLine(outline,center+unit*7.5,center+unit*10);
                }
            }
        }

        DrawingVisual ThemeFrame(BitmapSource panel,BitmapSource logo,int step,double pulse)
        {
            int selected=steps[step];
            bool night=accent.Night;
            var backdrop=accent.Tint(night?0x181B21:0xF4F6FA,night?.12:.10);
            var v=new DrawingVisual();
            var ink=night?"F7F8FC":"152239";
            var muted=night?"BECADD":"4C6075";
            RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
            using(var dc=v.RenderOpen()){
                dc.DrawRectangle(new LinearGradientBrush(backdrop,Accent.Rgb(night?0x151922:0xF8FAFE),40),null,new Rect(0,0,816,566));
                dc.DrawImage(logo,new Rect(49,61,103,103));
                Label(dc,Strings.T("X剪贴板"),52,179,english?29:31,ink,true);
                Label(dc,"v1.5.1",english?244:188,193,15,muted,false);
                Label(dc,english?"Follows your Windows theme":"随 Windows 主题自动换色",53,232,english?20:22,ink,true);
                dc.DrawLine(new Pen(Accent.Brush(Accent.Alpha(accent.Ink,62)),1),new Point(54,291),new Point(343,291));
                Label(dc,english?"Windows accent color":"Windows 强调色",54,320,16,muted,false);
                for(int i=0;i<swatches.Length;i++){
                    var p=new Point(73+i*57,385);
                    if(i==selected){
                        double radius=22+3*pulse;
                        dc.DrawEllipse(null,new Pen(Accent.Brush(accent.Ink),2),p,radius,radius);
                    }
                    dc.DrawEllipse(Accent.Brush(Accent.Rgb(swatches[i])),null,p,16,16);
                    if(i==selected){
                        dc.PushTransform(new TranslateTransform(p.X,p.Y));
                        dc.DrawGeometry(null,new Pen(Brushes.White,2.5){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},Geometry.Parse("M-6,0 L-1,5 7,-5"));
                        dc.Pop();
                    }
                }
                ModeSymbol(dc,new Point(65,459),night,Solid(ink));
                string mode=english?(night?"Dark":"Light"):(night?"深色":"浅色");
                Label(dc,mode+"   ·   "+(english?toneEn:toneZh)[selected],89,445,18,ink,true);
                dc.DrawImage(panel,new Rect(387,18,404,530));
            }
            return v;
        }

        async Task ThemeDemo(bool animated)
        {
            var originalAccent=readAccent;
            var originalMode=readSystemDark;
            Color selected=Accent.Rgb(swatches[0]);
            bool night=false,handled=false;
            readAccent=()=>selected;
            readSystemDark=()=>night;
            N<RadioButton>("SystemMode").IsChecked=true;
            var image=rows.Single(row=>row.IsImage);
            await Type(SearchTerm);
            TogglePin(image);
            while(pinBusy)await Task.Delay(15);
            await Settle(110);
            for(int i=0;i<steps.Length;i++){
                selected=Accent.Rgb(swatches[steps[i]]);
                night=i==2 || i==3;
                Message(IntPtr.Zero,i==2?0x031A:0x0320,IntPtr.Zero,IntPtr.Zero,ref handled);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                LayoutView();
                if(accent.Source!=selected || accent.Night!=night || !image.Pinned || !filtered.Contains(image))
                    throw new Exception("Accent fixture did not update");
                var shot=Shot(2);
                var logo=ThemeIcon.Render(accent,256);
                Save(Render(ThemeFrame(shot,logo,i,0),816,566,2),"theme-"+i);
                if(animated)for(int j=0;j<9;j++){
                    var frame=Render(ThemeFrame(shot,logo,i,Math.Sin(Math.PI*j/8)),816,566,1.25);
                    frames.Add(new DemoFrame(frame,j==8?160:4));
                }
            }
            if(animated)Gif.Write(Path.Combine(Output,"themes.gif"),frames,new[]{0,9,18,27,36});
            frames.Clear();
            TogglePin(image);
            while(pinBusy)await Task.Delay(15);
            ClearQuery();
            readAccent=originalAccent;
            readSystemDark=originalMode;
            ApplyPalette(false);
            await Settle(90);
        }
    }
}
