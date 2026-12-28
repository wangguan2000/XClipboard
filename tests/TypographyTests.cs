using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;

namespace XClip {
    internal sealed partial class Panel {
        static void Require(bool ok,string label){
            if(!ok)throw new Exception(label);
        }
        static double Channel(byte c){
            double value=c/255.0;
            return value<=.04045?value/12.92:Math.Pow((value+.055)/1.055,2.4);
        }
        static double Luminance(Brush brush){
            var c=((SolidColorBrush)brush).Color;
            return .2126*Channel(c.R)+.7152*Channel(c.G)+.0722*Channel(c.B);
        }
        static double Ratio(Brush text,Brush background){
            double a=Luminance(text),b=Luminance(background);
            return (Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);
        }
        void ArrangeBody(Size size){
            frameHost.Measure(size);
            frameHost.Arrange(new Rect(size));
            frameHost.UpdateLayout();
            // Same refresh path as a monitor change with unchanged logical bounds.
            ResizeContent(frameHost.ActualWidth,frameHost.ActualHeight);
            frameHost.UpdateLayout();
        }
        TextBlock CardText(int i,string key){
            var container=(ListBoxItem)feed.ItemContainerGenerator.ContainerFromIndex(i);
            var presenter=(ContentPresenter)container.Template.FindName("CardPresenter",container);
            return (TextBlock)presenter.ContentTemplate.FindName(key,presenter);
        }
        void CheckRaster(TextBlock label,double dpi,bool night){
            var p=label.TranslatePoint(new Point(),frameHost);
            int width=(int)Math.Round(frameHost.ActualWidth*dpi),height=(int)Math.Round(frameHost.ActualHeight*dpi);
            var target=new RenderTargetBitmap(width,height,96*dpi,96*dpi,PixelFormats.Pbgra32);
            target.Render(frameHost);
            int left=(int)Math.Ceiling(p.X*dpi),top=(int)Math.Ceiling(p.Y*dpi);
            int w=(int)Math.Floor(label.ActualWidth*panelZoom.ScaleX*dpi)-2;
            int h=(int)Math.Floor(label.ActualHeight*panelZoom.ScaleY*dpi)-2;
            var pixels=new byte[w*h*4];
            target.CopyPixels(new Int32Rect(left,top,w,h),pixels,w*4,0);
            int ink1=0,ink2=0;
            for(int i=0;i<w*h;i++){
                int green=pixels[i*4+1];
                if(night?green>173:green<92){
                    if(i<w*(h/2))ink1++;else ink2++;
                }
            }
            Require(ink1>30 && ink2>30,"two rows of strong ink "+ink1+"/"+ink2);
        }
        void CheckSeparateSurfaces(double dpi,bool night){
            var tip=new ToolTip{Content=N<Button>("Settings").ToolTip};
            tip.Measure(new Size(500,120));tip.Arrange(new Rect(tip.DesiredSize));
            tip.UpdateLayout();
            TextChecks.Tree(tip,"popup tooltip "+Strings.Language);

            // Draw the production tray label into transparent pixels. GDI fallback
            // would not supply the antialiased alpha channel of the WPF layer.
            var ink=night?Drawing.Color.White:Drawing.Color.Black;
            var renderer=new TrayRenderer(new TrayPalette(night?Drawing.Color.Black:Drawing.Color.White,night,Drawing.Color.Gray));
            int width=(int)(200*dpi),height=(int)(36*dpi);
            using(var bitmap=new Drawing.Bitmap(width,height))
            using(var item=new Forms.ToolStripMenuItem(Strings.T("打开 X剪贴板"))){
                bitmap.SetResolution((float)(96*dpi),(float)(96*dpi));
                using(var g=Drawing.Graphics.FromImage(bitmap)){
                    var bounds=new Drawing.Rectangle(4,0,width-8,height);
                    renderer.DrawItemText(new Forms.ToolStripItemTextRenderEventArgs(g,item,item.Text,bounds,ink,
                        item.Font,Forms.TextFormatFlags.Left|Forms.TextFormatFlags.VerticalCenter));
                }
                int soft=0,strong=0;
                for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                    var c=bitmap.GetPixel(x,y);
                    if(c.A==0)continue;
                    if(c.R!=c.G || c.G!=c.B || x<4 || x>=width-4 || y<=0 || y>=height-1)
                        throw new Exception("tray label "+Strings.Language+" at "+dpi+" pixel "+x+","+y+" / "+c);
                    if(c.A>120)strong++;
                    if(c.A>0 && c.A<255)soft++;
                }
                Require(soft>20 && strong>25,"tray coverage "+soft+" / "+strong);
            }
        }
        async Task TypographyChecks(){
            var plain=store.Add(false,Encoding.UTF8.GetBytes("明天上午 09:30\n東京 한글 128 GB"));
            var match=store.Add(false,Encoding.UTF8.GetBytes("海岸漫步 16:30"));
            rows.Add(new ClipRow(plain,store));rows.Add(new ClipRow(match,store));
            loaded=true;Refresh();
            foreach(var row in rows)row.Realize();
            for(int i=0;i<200 && (rows[0].Preview.Length==0 || rows[1].Preview.Length==0);i++)await Task.Delay(10);
            rows[1].SetHit(new SearchHit("","海岸","漫步 16:30"));
            var bounds=new[]{new Size(344,450),new Size(404,530),new Size(479,618),new Size(614,822)};
            foreach(bool night in new[]{false,true}){
                ApplyPalette(night);
                var pane=(Brush)window.Resources["Pane"];
                Require(Ratio((Brush)window.Resources["Ink"],pane)>12 &&
                        Ratio((Brush)window.Resources["Muted"],pane)>4.5 &&
                        Ratio((Brush)window.Resources["MatchInk"],(Brush)window.Resources["MatchBack"])>4.5,
                        "contrast in theme "+night);
                foreach(double dpi in new[]{1.0,1.25,1.5,1.75,2.0}){
                    VisualTreeHelper.SetRootDpi(frameHost,new DpiScale(dpi,dpi));
                    foreach(string language in languages){
                      N<RadioButton>(language).IsChecked=true;
                      CheckSeparateSurfaces(dpi,night);
                      foreach(var dimensions in bounds){
                        ArrangeBody(dimensions);
                        var body=CardText(0,"Text");
                        var hit=CardText(1,"HitText");
                        var message=(night?"dark ":"light ")+"DPI "+dpi+" "+dimensions+" "+language;
                        string highlighted=new System.Windows.Documents.TextRange(hit.ContentStart,hit.ContentEnd).Text;
                        Require(body.Visibility==Visibility.Visible && hit.Visibility==Visibility.Visible &&
                            body.Text.Contains("09:30") && highlighted.Contains("海岸"),"sample content "+message+" / "+highlighted);
                        double em=body.FontSize*panelZoom.ScaleX*dpi;
                        Require(em>=13.99 && Math.Abs(Math.Round(em)-em)<.001 &&
                            Math.Abs(body.FontSize-hit.FontSize)<.001 && body.LineHeight==24 && hit.LineHeight==24,
                            "device-aligned main text and matches "+message+" em "+em);
                        TextChecks.Tree(frameHost,message);
                        foreach(var inline in hit.Inlines)TextChecks.Mode(inline,"highlighted span "+message);
                        Require(body.FontWeight==FontWeights.Normal && hit.FontWeight==FontWeights.Normal &&
                            body.SnapsToDevicePixels &&
                            body.ActualHeight>=47 && body.ActualHeight<49 && hit.ActualHeight>=23 &&
                            body.ActualWidth>238,"metrics "+message);
                        if(dimensions.Width==404)
                            Require(Math.Abs(em-16*dpi)<.001,"default displayed text size "+message);
                        Require(Math.Abs(body.Opacity-1)<.001 && Ratio(body.Foreground,pane)>12,"full ink "+message);
                        if(language==languages[0] || dimensions.Width==344)CheckRaster(body,dpi,night);
                      }
                    }
                    Console.WriteLine("PASS 4 languages x 4 sizes, text, matches, controls, tooltips and tray, DPI "+dpi+" dark="+night);
                }
            }
            Require(bridge==null && rows.Count==2 && !copying,"read-only fixture");
            foreach(var row in rows)store.Delete(row.Entry);
        }
        [STAThread]static int Main(){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            int exit=1;
            app.Startup+=async delegate{
                try{
                    string dir=Path.GetFullPath(@"bin\type-"+Guid.NewGuid().ToString("N"));
                    using(var p=new Panel(dir))await p.TypographyChecks();
                    exit=0;
                }catch(Exception ex){Console.WriteLine(ex);}
                finally{app.Shutdown();}
            };
            app.Run();return exit;
        }
    }
}
