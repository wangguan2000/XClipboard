// Optional local screenshots and demo. The application and setup never include this file.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XClip {
 internal sealed partial class Panel {
    static byte[] Itinerary(){
        var card=new DrawingVisual();
        using(var c=card.RenderOpen()){
            c.DrawRectangle(Solid("FFFAF1"),null,new Rect(0,0,960,560));
            c.DrawImage(ClipboardCodec.Decode(Sea()),new Rect(0,0,960,330));
            var times=new[]{"09:30","13:20","18:10"};
            var places=english?new[]{"Library","South Pier","Lighthouse"}:new[]{"图书馆集合","南码头散步","灯塔看日落"};
            Color[] colors={C("637CD1"),C("927BC1"),C("D87457")};
            c.DrawLine(new Pen(Solid("E6D7D3"),3),new Point(60,442),new Point(881,442));
            for(int i=0;i<3;i++){
                int x=60+i*304;
                Label(c,times[i],x-10,371,32,"233565",true);
                c.DrawEllipse(new SolidColorBrush(colors[i]),new Pen(Brushes.White,4),new Point(x,442),12,12);
                Label(c,places[i],x-10,470,31,"413E60",false);
            }
        }
        var poster=Render(card,960,560,1);
        Save(poster,"sample");
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(poster));
        using(var data=new MemoryStream()){encoder.Save(data);return data.ToArray();}
    }

    const int DemoWidth=716,DemoHeight=580;
    void PictureFrame(int delay,double ripple=0){
        LayoutView();
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(Grad("DFEBFD","F1F0F9",45),null,new Rect(0,0,DemoWidth,DemoHeight));
            dc.PushTransform(new TranslateTransform((DemoWidth-viewW)*.5,(DemoHeight-viewH)*.5));
            dc.DrawImage(Shot(1.25),new Rect(0,0,viewW,viewH));
            Pointer(dc,mouse,ripple);dc.Pop();
        }
        frames.Add(new DemoFrame(Render(visual,DemoWidth,DemoHeight,1.25),delay));
    }
    void MoveDemo(Point to,int count){
        Point start=mouse;
        for(int i=1;i<=count;i++){
            double t=(double)i/count;
            mouse=start+(to-start)*(t*t*(3-2*t));PictureFrame(4);
        }
    }
    void TapDemo(){
        for(int j=1;j<=4;j++)PictureFrame(4,j/4.0);
    }
    async Task PictureDemo(bool animated){
        clipboardVersion=()=>15;
        ApplyPalette(false);
        await Type(SearchTerm);
        var photo=rows.Single(r=>r.IsImage);
        var item=(ListBoxItem)feed.ItemContainerGenerator.ContainerFromItem(photo);
        Point location=item.TranslatePoint(new Point(150,91),frameHost);
        mouse=new Point(287,205);
        if(animated){
            PictureFrame(70);
            MoveDemo(location,9);TapDemo();TapDemo();
        }
        DelayImageClick(photo);
        if(!StartImageDoubleClick(photo,2))throw new Exception("Picture double click failed");
        SizeView(672,530);
        for(int i=0;i<400 && picture==null;i++)await Task.Delay(10);
        if(picture==null || copying || bridge!=null)throw new Exception("Cannot open image preview safely");
        LayoutView();MeasurePicture();LayoutView();
        var zoom=Shot(2);Save(zoom,"viewer");
        if(animated){
            var focus=new Point(pictureStage.ActualWidth*.65,pictureStage.ActualHeight*.42);
            mouse=new Point(342,260);
            PictureFrame(68);MoveDemo(pictureStage.TranslatePoint(focus,frameHost),8);
            for(int i=0;i<15;i++){
                picture.Wheel(40,focus);DrawPicture();PictureFrame(4);
            }
            PictureFrame(58);
            for(int j=0;j<12;j++){
                Vector slide=new Vector(13,1.5);
                picture.Pan(slide);mouse+=slide;DrawPicture();PictureFrame(4);
            }
            PictureFrame(62);
            MoveDemo(At("PictureFit"),8);TapDemo();
            Press("PictureFit");PictureFrame(48);
            MoveDemo(At("PictureBack"),10);TapDemo();
        }
        Press("PictureBack");
        SizeView(404,530);
        photo.Realize(2);
        await Task.Delay(140);LayoutView();
        if(animated){
            mouse=new Point(58,46);PictureFrame(53);
            MoveDemo(At("ClearSearch"),10);TapDemo();
        }
        ClearQuery();LayoutView();
        if(animated){PictureFrame(42);MoveDemo(At("TextTab"),8);TapDemo();}
        Filter(1);
        foreach(var row in filtered)row.Realize();
        await Task.Delay(175);LayoutView();
        var textView=Shot(2);Save(textView,"text");
        if(animated){
            PictureFrame(122);MoveDemo(At("Settings"),11);TapDemo();
        }
        prefs.WinV=true;
        Config(true);
        N<RadioButton>("Dark").IsChecked=true;
        await Task.Delay(140);LayoutView();
        var config=Shot(2);Save(config,"settings");
        if(animated){
            mouse=new Point(312,61);PictureFrame(40);
            MoveDemo(At("StarProject"),12);PictureFrame(125);
            Gif.Write(Path.Combine(Output,"pictures.gif"),frames);frames.Clear();
        }
        const int width=1544,height=668;
        var combined=new DrawingVisual();
        using(var dc=combined.RenderOpen()){
            dc.DrawRectangle(Grad("E4EEFD","EFF0F7",30),null,new Rect(0,0,width,height));
            dc.DrawImage(ThemeIcon.Render(new Accent(accent.Source,false),96),new Rect(38,23,36,36));
            Label(dc,Strings.T("X剪贴板"),85,21,25,"1B2D49",true);
            Label(dc,"1.5.4",english?254:204,30,15,"4D6686",false);
            Label(dc,english?"Windows 11  /  Local search":"Windows 11  /  本地离线搜索",1284,31,16,"506685",false);
            Label(dc,english?"Double-click to preview, scroll to zoom":"双击图片放大查看，滚轮缩放",40,85,18,"304B6E",true);
            Label(dc,english?"Grayscale text smoothing":"全界面灰度平滑",738,85,18,"304B6E",true);
            Label(dc,english?"Settings and GitHub":"设置与项目主页",1147,85,18,"304B6E",true);
            dc.DrawImage(zoom,new Rect(23,108,672,530));
            dc.DrawImage(textView,new Rect(720,108,404,530));
            dc.DrawImage(config,new Rect(1130,108,404,530));
        }
        Save(Render(combined,width,height,1.25),"features");
        N<RadioButton>("Light").IsChecked=true;
        Config(false);ClearQuery();Filter(0);LayoutView();
        foreach(var row in rows)row.Realize(2);
        await Task.Delay(130);LayoutView();
    }
 }
}
