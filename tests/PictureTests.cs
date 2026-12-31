using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace XClip {
 internal sealed partial class Panel {
    static void Assert(bool result,string test){
        if(!result)throw new Exception("FAIL "+test);
        Console.WriteLine("PASS "+test);
    }
    static async Task Until(Func<bool> ready,string text){
        for(int i=0;i<500 && !ready();i++)await Task.Delay(12);
        if(!ready())throw new Exception("TIMEOUT "+text);
    }
    static void ViewChecks(){
        foreach(double d in new[]{1,1.25,1.5,2,3}){
            var v=new PictureViewport(1500,800);
            v.Resize(600,400,d);
            Assert(v.Fitted && Math.Abs(v.Scale-.4)<.00001 && !v.CanPan,"fit at DPI "+d);
            v.ZoomTo(1,v.Center);
            Assert(Math.Abs(v.Scale*d-1)<.00001,"1:1 maps to physical pixels "+d);
            v.ZoomTo(3,v.Center);
            var p=new Point(171,182);
            var cursor=v.PixelAt(p);
            v.Wheel(120,p);
            Assert((v.PixelAt(p)-cursor).Length<.001 && Math.Abs(v.Zoom-3.6)<.001,"wheel focus stays under pointer "+d);
            v.Pan(new Vector(-1e6,1e6));
            Assert(Math.Abs(v.PixelAt(new Point(600,0)).X-1500)<.001 && v.PixelAt(new Point()).Y==0,"pan clamped "+d);
            v.Wheel(24000,p);bool max=v.Zoom==16;
            v.Wheel(-24000,p);
            Assert(max && !v.CanPan && v.Zoom==v.Minimum,"zoom limits "+d);
        }
        var sheet=new PictureViewport(8,32768);
        sheet.Resize(322,410,2);
        Assert(sheet.Zoom<.05 && !sheet.CanPan && Math.Abs(sheet.Center.X-sheet.Transform.Transform(new Point(4,0)).X)<.0001,"long image centered");
        sheet.ZoomTo(2,sheet.Center);
        var anchor=sheet.PixelAt(sheet.Center);
        sheet.Resize(420,680,1.25);
        Assert(sheet.Zoom==2 && (anchor-sheet.PixelAt(sheet.Center)).Length<.001,"resize keeps source pixel at center");
        var area=new System.Drawing.Rectangle(-1600,-200,1600,976);
        var old=new System.Drawing.Rectangle(-690,0,582,755);
        var next=PreviewBounds(area,old,1.5);
        Assert(area.Contains(next) && next.Width>old.Width && next.Height>old.Height,"preview respects negative-origin monitor");
    }
    static void MarkerChecks(){
        foreach(bool night in new[]{false,true}){
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()){
                var ink=night?Brushes.White:Brushes.Black;
                dc.DrawRectangle(night?Brushes.Black:Brushes.White,null,new Rect(0,0,180,60));
                dc.DrawEllipse(ink,null,new Point(24,30),20,20);
                var face=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
                var glyph=new FormattedText("0O",System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,face,43,ink,1);
                dc.DrawText(glyph,new Point(65,0));
            }
            var image=new RenderTargetBitmap(180,60,96,96,PixelFormats.Pbgra32);
            image.Render(visual);
            Assert(ImageTextReader.FilledMarker(image,new Int32Rect(4,10,40,40)),"filled bullet detected "+night);
            Assert(!ImageTextReader.FilledMarker(image,new Int32Rect(65,10,25,32)) &&
                   !ImageTextReader.FilledMarker(image,new Int32Rect(90,10,34,32)),
                   "digit zero and letter O retained "+night);
        }
    }
    static void LayoutChecks(){
        var text=new OcrLayout();
        text.Add("Next","en",12,65,100,19,1);
        text.Add("Next","en",12,98,100,19,1);
        text.Add("海岸漫步","zh",12,12,190,42,.5);
        text.Add("海 岸 漫 步","zh",12,12,190,42,1);
        text.Add("BAD ALT","en",14,13,96,40,1);
        string s=text.Build();
        Assert(s.Contains("BAD ALT") && s.Replace(" ","").StartsWith("海岸漫步\nNext\nNext"),
               "main matches precede alternate search readings, repeated lines preserved");
        var columns=new OcrLayout();
        columns.Add("B","en",300,64,50,24,1);
        columns.Add("A","en",12,65,50,23,1);
        Assert(columns.Build().StartsWith("A B",StringComparison.Ordinal),"same-row text sorted left to right");
    }
    static byte[] PictureSample(){
        int w=1280,h=740;
        var data=new byte[w*h*4];
        for(int i=0;i<w*h;i++){
            data[4*i]=(byte)(120+i%w/14);
            data[4*i+1]=(byte)(30+i/w/4);
            data[4*i+2]=(byte)(190-i%w/10);
            data[4*i+3]=(byte)(i==0?0:255);
        }
        var img=BitmapSource.Create(w,h,144,144,PixelFormats.Bgra32,null,data,4*w);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));
        using(var ms=new MemoryStream()){enc.Save(ms);return ms.ToArray();}
    }
    void ArrangeTest(int w,int h){
        var frame=(FrameworkElement)window.Content;
        frame.Measure(new Size(w,h));frame.Arrange(new Rect(0,0,w,h));frame.UpdateLayout();
    }
    void Shot(string name,int w=404,int h=530){
        ArrangeTest(w,h);
        var bmp=new RenderTargetBitmap(w*2,h*2,192,192,PixelFormats.Pbgra32);
        bmp.Render((Visual)window.Content);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create("bin/picture-"+name+".png"))png.Save(f);
    }
    void Press(string id){N<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    static void ImageMouse(ListBoxItem item,int count,bool down){
        var e=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left);
        e.RoutedEvent=down?Mouse.PreviewMouseDownEvent:Mouse.MouseUpEvent;
        typeof(MouseButtonEventArgs).GetProperty("ClickCount").GetSetMethod(true).Invoke(e,new object[]{count});
        item.RaiseEvent(e);
    }
    async Task PictureFlow(){
        clipboardVersion=()=>55;
        store.Add(false,Encoding.UTF8.GetBytes("Sample text"));
        var png=PictureSample();
        store.Add(true,png);
        Load();await Until(()=>loaded,"load pictures");
        var row=rows[0];
        row.Realize(1);ArrangeTest(404,530);
        await Until(()=>row.Thumbnail!=null,"thumbnail");
        var card=feed.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem;
        Assert(card!=null && row.IsImage && row.Dimensions=="1280 × 740","image card available");
        ImageMouse(card,1,true);ImageMouse(card,1,false);
        Assert(clickCandidate==row && clickDelay.IsEnabled && !copying && viewing==null,"first image click waits for double-click");
        ImageMouse(card,2,true);ImageMouse(card,2,false);
        Assert(viewing==row && clickCandidate==null && !copying && !clickDelay.IsEnabled,"double-click opens only the picture");
        ArrangeTest(810,582);
        await Until(()=>picture!=null,"full resolution preview");
        ArrangeTest(810,582);
        var source=(BitmapSource)original.Source;
        Console.WriteLine("Preview source {0}x{1}, frozen={2}, fit={3}, viewport={4}, frame={5}, zoom={6}",
            source.PixelWidth,source.PixelHeight,source.IsFrozen,picture.Fitted,pictureStage.RenderSize,
            frameHost.RenderSize,panelZoom.ScaleX);
        Shot("initial",810,582);
        Assert(source.PixelWidth==1280 && source.PixelHeight==740 && source.IsFrozen &&
               picture.Fitted && bridge==null,"loads full original instead of thumbnail without clipboard access");
        // Each side has 15 + 13 DIP margins, 6 DIP padding and two 1 DIP borders.
        // WPF rounds each border to physical pixels independently.
        double dpi=VisualTreeHelper.GetDpi(frameHost).DpiScaleX;
        double inset=(15+13+6)*dpi+2*Math.Round(dpi);
        Assert(Math.Abs((frameHost.ActualWidth-pictureStage.ActualWidth)*dpi-2*inset)<=1,
               "preview fills the available width at DPI scale "+dpi);
        double z=picture.Zoom;
        var wheel=new MouseWheelEventArgs(Mouse.PrimaryDevice,Environment.TickCount,120){RoutedEvent=Mouse.MouseWheelEvent};
        pictureStage.RaiseEvent(wheel);
        Assert(wheel.Handled && picture.Zoom>z,"wheel routed only to picture");
        Press("PicturePercent");
        Assert(picture.Zoom==1 && N<Button>("PicturePercent").Content.ToString()=="100%","original size button");
        Press("PicturePlus");Press("PicturePlus");Press("PictureMinus");
        Assert(Math.Abs(picture.Zoom-1.2)<.001 && picture.CanPan,"zoom toolbar");
        Press("PictureFit");
        Assert(picture.Fitted && !picture.CanPan,"fit button");
        Assert(N<StackPanel>("PictureTools").Children.Count==1 &&
               N<Button>("PictureCopy").IsEnabled && !copying && !indexing && rows.Count==2 &&
               !row.Entry.HasImageText,"viewer offers only image controls and does not start recognition");
        Press("PictureBack");ArrangeTest(404,530);
        Assert(viewing==null && original.Source==null && picture==null && feed.SelectedItem==row,"close clears decoded image and restores selection");
        var strings=new[]{"置顶","Pin","ピン留め","상단 고정"};
        for(int i=0;i<4;i++){
            N<RadioButton>(languages[i]).IsChecked=true;
            ApplyPalette(i%2!=0);ArrangeTest(344,450);
            ShowRowMenu(rows[1],new Point(200,310));
            Assert(N<TextBlock>("PinLabel").Text==strings[i],"translated text-card menu "+i);
            CloseRowMenu();ShowRowMenu(row,new Point(369,496));
            Shot("menu-"+i,344,450);
            var box=N<Border>("DeleteMenu");
            Assert(((StackPanel)box.Child).Children.OfType<Button>().Count()==2 && N<TextBlock>("PinLabel").Text==strings[i] &&
                N<Button>("PinOne").ActualHeight>30 && N<Button>("RemoveOne").ActualHeight>30 &&
                box.Margin.Top+box.ActualHeight<contentArea.ActualHeight && box.Margin.Left+box.ActualWidth<contentArea.ActualWidth,
                "image menu visible, translated and clamped "+i);
            Assert(MenuKey(Key.Escape) && menuRow==null && !confirming && !row.Pinned &&
                   bridge==null && !copying,"dismissing image menu leaves photo unchanged "+i);
            OpenPicture(row);ArrangeTest(344,450);
            await Until(()=>picture!=null,"localized preview");
            Shot("small-"+i,344,450);
            TextChecks.Tree(N<Grid>("PictureView"),"preview "+i);
            Assert(N<Button>("PictureFit").IsEnabled && N<Button>("PictureCopy").IsEnabled && pictureStage.ActualWidth>300 &&
                N<Grid>("PictureView").ActualHeight>=490,"all picture tools available at minimum size "+i);
            ClosePicture();
            Config(true);
            N<RadioButton>(i%2==0?"Flat":"Liquid").IsChecked=true;
            Shot("settings-"+i,344,450);
            TextChecks.Tree(N<Grid>("ProjectFooter"),"project footer "+i);
            var motto=N<TextBlock>("Motto");var footer=N<Grid>("ProjectFooter");
            Assert(motto.Text=="DON'T PANIC   别慌" && motto.TranslatePoint(new Point(0,motto.ActualHeight),contentArea).Y<contentArea.ActualHeight &&
                footer.ActualWidth<=contentArea.ActualWidth-26 &&
                ProjectUrl=="https://"+N<TextBlock>("ProjectLink").Text &&
                N<Button>("Repository").ToolTip.ToString().Contains(ProjectUrl),
                "settings link, star and motto fit at minimum size "+i);
            Config(false);
        }
        N<RadioButton>("Chinese").IsChecked=true;
        Clean(true);ArrangeTest(404,530);
        card=feed.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem;
        ImageMouse(card,1,true);ImageMouse(card,1,false);
        Assert(row.Marked && clickCandidate==null && viewing==null && !copying,"cleanup selects without delay or copy");
        Clean(false);ArrangeTest(404,530);
        DelayImageClick(row);ShowRowMenu(row,new Point(89,140));
        Assert(clickCandidate==null && !clickDelay.IsEnabled && menuRow==row,"context menu cancels pending single click");CloseRowMenu();
        DelayImageClick(row);Hide();
        Assert(clickCandidate==null && !clickDelay.IsEnabled,"hide cancels deferred paste");
        OpenPicture(row);ClosePicture();await Task.Delay(160);
        Assert(picture==null && viewing==null && original.Source==null,"late decode cannot reopen viewer");
        foreach(var r in rows)store.Delete(r.Entry);
    }
    [STAThread]static int Main(){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        int exit=1;
        app.Startup+=async delegate{
            try{
                ViewChecks();LayoutChecks();MarkerChecks();
                string dir=Path.GetFullPath(@"bin\picture-tests-"+Guid.NewGuid().ToString("N"));
                using(var p=new Panel(dir))await p.PictureFlow();
                exit=0;
            }catch(Exception e){Console.WriteLine(e);}
            finally{app.Shutdown();}
        };
        app.Run();return exit;
    }
 }
}
