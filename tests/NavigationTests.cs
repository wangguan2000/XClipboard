using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Pixels=System.Drawing.Rectangle;

namespace XClip {
 internal sealed partial class Panel {
  static void Check(bool ok,string label){
    if(!ok)throw new Exception("FAIL: "+label);
    Console.WriteLine("PASS "+label);
  }
  static bool Nearly(double a,double b){return Math.Abs(a-b)<.012;}
  [STAThread]static int Main(){
    int result=1;
    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
    app.Startup+=async delegate{
      try{
        string dir=Path.GetFullPath(@"bin\nav-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        GeometryTests(dir);
        RailTests();
        using(var panel=new Panel(dir)){await panel.CheckNavigation(dir);}
        result=0;
      }catch(Exception ex){Console.WriteLine(ex);}
      finally{app.Shutdown();}
    };
    app.Run();return result;
  }
  static void GeometryTests(string dir){
    var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"SystemApps","test");
    foreach(string host in new[]{"SearchHost.exe","StartMenuExperienceHost.exe","SearchApp.exe","SearchUI.exe"})
        Check(ShellSearch.IsHost(Path.Combine(path,host)),"recognize shell "+host);
    Check(!ShellSearch.IsHost(Path.Combine(dir,"SearchHost.exe")) && !ShellSearch.IsHost(Path.Combine(path,"Other.exe")),"exclude lookalikes");
    foreach(double d in new[]{1.0,1.25,1.5,2.0}){
        Func<int,int> px=n=>(int)Math.Round(n*d);
        var screen=new Pixels(px(-1920),px(70),px(1920),px(1040));
        var panel=new Pixels(px(-1030),px(390),px(404),px(530));
        foreach(var obstacle in new[]{
              new Pixels(px(-1360),px(260),px(800),px(850)),
              new Pixels(px(-1920),px(250),px(1090),px(865)),
              new Pixels(px(-1190),px(200),px(1190),px(910)),
              new Pixels(px(-1920),px(770),px(1920),px(340))}){
            var side=ShellSearch.Beside(screen,panel,obstacle,d);
            Check(screen.Contains(side) && !side.IntersectsWith(obstacle) && side.Size==panel.Size,"avoid Start/Search at "+d+" "+obstacle);
        }
        var compact=ShellSearch.Beside(screen,panel,new Pixels(px(-1620),px(70),px(1320),px(1040)),d);
        Check(compact.Width>=px(256) && compact.Width<px(300) && screen.Contains(compact),"temporary narrow layout "+d);
        Check(ShellSearch.Beside(screen,panel,screen,d).IsEmpty,"no lane requests activation "+d);
        Check(ShellSearch.Beside(screen,panel,new Pixels(50,50,1000,900),d)==panel,"unaffected second monitor "+d);
    }
    var normal=new WindowSize(dir);
    Check(normal.Width==404 && normal.Height==530,"original size without settings");
    Check(normal.Save(720,830) && new WindowSize(dir).Height==830,"persistent normal size");
    Check(normal.Save(1,10) && new WindowSize(dir).Width==344 && new WindowSize(dir).Height==450,"persistent minimum");
    File.WriteAllBytes(Path.Combine(dir,"panel.size"),new byte[9]);
    Check(new WindowSize(dir).Width==404,"ignore invalid size");
    Check(Nearly(WindowSize.Zoom(404,530,false),1) && Nearly(WindowSize.Zoom(776,1028,false),2)
       && Nearly(WindowSize.Zoom(1920,1080,true),1080.0/498),"uniform scaling and fullscreen");
    var area=new Pixels(-1920,60,1920,1060);
    foreach(double dpi in new[]{1,1.25,1.5,2,2.5}){
      int width=WindowSize.PixelsAt(404,dpi),height=WindowSize.PixelsAt(530,dpi);
      int gap=WindowSize.PixelsAt(8,dpi);
      foreach(var area2 in new[]{area,new Pixels(80,-900,1200,850),new Pixels(0,0,325,290)}){
        for(int i=0;i<=20;i++)for(int j=0;j<=20;j++){
          var pt=new System.Drawing.Point(area2.Left+(area2.Width-1)*i/20,area2.Top+(area2.Height-1)*j/20);
          var pos=WindowSize.Place(area2,pt,width,height,dpi);
          bool free=pt.X-area2.Left>=pos.Width+gap || area2.Right-pt.X>=pos.Width+gap ||
                    pt.Y-area2.Top>=pos.Height+gap || area2.Bottom-pt.Y>=pos.Height+gap;
          if(!area2.Contains(pos) || free && pos.Contains(pt))throw new Exception("Pointer covered "+pos+" "+pt);
          if(pt.X+gap+pos.Width<=area2.Right){
            if(pos.Left!=pt.X+gap)throw new Exception("Right-side alignment lost");
          }else if(pt.X-gap-pos.Width>=area2.Left){
            if(pos.Right!=pt.X-gap)throw new Exception("Right edge did not flip to left");
          }else if(pos.Left!=area2.Left && pos.Right!=area2.Right)throw new Exception("Unexpected horizontal centering");
          if(pt.Y-gap-pos.Height>=area2.Top){
            if(pos.Bottom!=pt.Y-gap)throw new Exception("Upper offset lost");
          }else if(pt.Y+gap+pos.Height<=area2.Bottom){
            if(pos.Top!=pt.Y+gap)throw new Exception("Lower offset lost");
          }else if(pos.Top!=area2.Top && pos.Bottom!=area2.Bottom)throw new Exception("Unexpected vertical centering");
        }
      }
      int minW=WindowSize.PixelsAt(344,dpi),minH=WindowSize.PixelsAt(450,dpi);
      var r=WindowSize.Fit(area,new Pixels(-1450,140,950,900),dpi);
      var small=WindowSize.Fit(area,new Pixels(3900,-4000,1,1),dpi);
      if(!area.Contains(small) || small.Width!=minW || small.Height!=Math.Min(minH,area.Height))
        throw new Exception("minimum at "+dpi);
      foreach(var edge in new[]{"L","R","T","B","TL","TR","BL","BR"}){
        foreach(int dx in new[]{-4000,29,4000})foreach(int dy in new[]{-4000,-55,4000}){
          var z=WindowSize.Stretch(area,r,edge,dx,dy,dpi);
          if(!area.Contains(z) || z.Width<minW || z.Height<Math.Min(minH,area.Height) ||
             !edge.Contains("L") && z.Left!=r.Left || !edge.Contains("T") && z.Top!=r.Top ||
             !edge.Contains("R") && z.Right!=r.Right || !edge.Contains("B") && z.Bottom!=r.Bottom)
            throw new Exception("invalid grip bounds "+edge+" "+dpi+" "+z);
        }
      }
    }
    Check(WindowSize.Fit(new Pixels(0,0,350,300),area,2)==new Pixels(0,0,350,300),"small display + 360 resize cases, 8 grips, 5 DPI scales");
    Check(true,"6615 diagonal placements, work areas, edge fallback and mixed DPI");
    var desktop=new Pixels(0,0,1920,1200);
    Check(WindowSize.Place(desktop,new System.Drawing.Point(900,600),404,530,1)==new Pixels(908,62,404,530),
          "upper right preferred when both corners are free");
    Check(WindowSize.Place(desktop,new System.Drawing.Point(900,250),404,530,1)==new Pixels(908,258,404,530),
          "lower right when clipped above");
  }
  static void RailTests(){
    var r=new HistoryRail();
    r.Measure(new Size(40,340));r.Arrange(new Rect(0,0,40,340));
    int current=-1,clicked=-1,resets=0;
    r.PreviewIndex=i=>current=i; r.PickIndex=i=>clicked=i; r.EndPreview=delegate{resets++;};
    Check(r.HitIndex(172,true)==-1 && r.VisibleCount==0,"empty rail");
    r.SetCount(5);
    var pointer=new System.Drawing.Point(-721,890);
    r.GuardOpening(pointer,1.5);
    Check(!r.AllowHover(pointer) && !r.AllowHover(new System.Drawing.Point(-716,891)) &&
          r.AllowHover(new System.Drawing.Point(-715,890)) && r.AllowHover(pointer),
          "activation moves and tiny jitter ignored until real motion");
    r.GuardOpening(pointer,1.5);
    r.Wheel(30,r.CenterY(1));
    Check(r.AllowHover(pointer),"intentional wheel input immediately re-enables hover");
    r.Reset();
    for(int i=0;i<5;i++){
      var y=r.CenterY(i);
      if(r.HitIndex(y,false)!=i || r.HitIndex(y-7,false)!=i || r.HitIndex(y+7,false)!=i)throw new Exception("wrong slot");
    }
    Check(r.HitIndex(0,false)==-1 && r.HitIndex(330,false)==-1,"independent, centered targets");
    r.Inspect(2,true);r.Wheel(-120,r.CenterY(2));
    Check(current==2 && clicked==-1,"no hidden selection under stationary cursor");
    r.Pick(4);r.Reset();
    Check(clicked==4 && resets==1 && r.Current==-1,"pick and reset");
    r.SetCount(1000000);r.Track(0);
    int n=r.VisibleCount;double location=r.CenterY(6);
    r.Inspect(6,true);r.Wheel(-60,location);r.Wheel(-60,location);
    Check(n>10 && n<25 && current==9 && r.HitIndex(location,false)==9,"one million entries with bounded rendering and precision wheel");
    for(int i=0;i<10;i++)r.Wheel(-360,location);
    Check(current==99 && r.First==93,"contiguous wheel paging");
    r.InsertFirst();
    Check(r.Count==1000001 && r.Current==100 && r.HitIndex(location,false)==100,"active identity on insert");
    r.Reset();r.Track(1000000);
    Check(r.First+n==r.Count && r.HitIndex(r.CenterY(1000000),false)==1000000,"final record reachable");
    r.SetCount(1);r.Pick(0);r.SetCount(0);
    Check(r.Current==-1 && r.Count==0 && clicked==0,"deleting last entry");
    r.SetCount(2);r.MatchContentHeight(160);
    Check(r.CenterY(0)<80 && r.CenterY(1)>80 && r.CenterY(1)<100,"short list aligns both markers with cards");
  }
  double w=404,h=530;
  void LayoutPanel(){
    var root=(FrameworkElement)window.Content;
    var size=new Size(w,h);
    root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
    SyncCards();
  }
  async Task PumpPanel(int milliseconds){
    var watch=System.Diagnostics.Stopwatch.StartNew();
    do { LayoutPanel();await Task.Delay(15); }while(watch.ElapsedMilliseconds<milliseconds);
    LayoutPanel();
  }
  async Task PaintPanel(string name,double width,double height){
    w=width;h=height;await PumpPanel(85);
    var root=(FrameworkElement)window.Content;
    var img=new RenderTargetBitmap((int)w,(int)h,96,96,PixelFormats.Pbgra32);
    img.Render(root);
    var encoder=new PngBitmapEncoder();
    encoder.Frames.Add(BitmapFrame.Create(img));
    using(var f=File.Create("bin/nav-"+name+".png"))encoder.Save(f);
    Check(Nearly(panelZoom.ScaleX,panelZoom.ScaleY) && Nearly(panelZoom.ScaleX,WindowSize.Zoom(w,h,fullscreen))
      && contentArea.ActualWidth>=369 && contentArea.ActualHeight>=495,"proportional layout "+name);
  }
  ListBoxItem At(int i){return feed.ItemContainerGenerator.ContainerFromIndex(i) as ListBoxItem;}
  static T Descendant<T>(DependencyObject parent) where T:FrameworkElement{
    if(parent==null)return null;
    for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);++i){
      var child=VisualTreeHelper.GetChild(parent,i);
      var found=child as T ?? Descendant<T>(child);
      if(found!=null)return found;
    }
    return null;
  }
  async Task CheckNavigation(string dir){
    loaded=true;ApplyPalette(false);
    Check(rail.Count==0 && rail.Parent!=null && N<Grid>("RailHost").Visibility==Visibility.Collapsed,"empty view hides rail");
    string[] sample={
      "城市漫步计划 🚲\n周六上午，河边咖啡店见。",
      "记得带相机和备用电池",
      "向日葵花展\n周二至周日 09:00 – 17:00\n最后入场时间为 16:30。\n凭预约码入园。",
      "世间所有的相遇，都是久别重逢。",
      "山顶观景台 · 日落 18:09",
      "🪴 给阳台上的植物浇水",
      "下周的读书会改在一楼阅览室。\n请带上最近在读的一本书。",
      "艺术中心 3 号展厅",
      "相册已整理完成。",
      "带水杯、野餐垫、雨伞",
      "下午三点见",
      "河岸步道全长 5.8 公里"
    };
    foreach(var s in sample){
       var row=new ClipRow(store.Add(false,Encoding.UTF8.GetBytes(s)),store);
       rows.Add(row);row.Realize();
    }
    Refresh();await PumpPanel(240);
    Check(rail.Count==rows.Count && rows.All(r=>r.Preview.Length>0),"filtered count matches markers");
    await PaintPanel("default",404,530);
    Check(N<Grid>("GripLayer").Children.OfType<Thumb>().Select(t=>t.Tag).Distinct().Count()==8,"eight distinct window grips");
    foreach(var grip in N<Grid>("GripLayer").Children.OfType<Thumb>()){
       var center=grip.TranslatePoint(new Point(grip.ActualWidth*.5,grip.ActualHeight*.5),frameHost);
       var hit=VisualTreeHelper.HitTest(frameHost,center);
       var node=hit==null?null:hit.VisualHit;
       if(node!=grip && (node==null || !grip.IsAncestorOf(node)))throw new Exception("unreachable grip "+grip.Tag);
    }
    Check(true,"mouse can hit all eight resize handles");
    var bar=Descendant<ScrollBar>(feed);
    Check(bar!=null && bar.Orientation==Orientation.Vertical && bar.Visibility==Visibility.Visible && bar.Maximum>0,"right scrollbar remains available");
    rail.Inspect(2,true);PreviewMarker(2);LayoutPanel();
    var body=(ContentPresenter)At(2).Template.FindName("CardPresenter",At(2));
    var label=(TextBlock)body.ContentTemplate.FindName("Text",body);
    if(rail.AnimationsEnabled)
      Check(label.HasAnimatedProperties,"text height animates on focus");
    await PumpPanel(450);
    Check(label.Text==rows[2].ExpandedPreview && label.ActualHeight>80,"four visible lines when focused");
    var card=At(2);var neighbor=At(1);
    Check(card!=null && neighbor!=null && previewRow==rows[2] && (string)card.Tag=="spot" && Nearly(card.Opacity,1),"hover maps to focused row");
    Check((string)neighbor.Tag=="near" && ((ScaleTransform)neighbor.RenderTransform).ScaleX<.97 && neighbor.Opacity<.9,"neighbors shrink and fade");
    Check(card.ActualHeight>120 && Math.Abs(card.TranslatePoint(new Point(0,card.ActualHeight/2),feed).Y-rail.CenterY(2))<5,"expanded text aligned with hovered line");
    Check(N<TextBlock>("Count").Text.Contains("3  /  12") && !copying && feed.SelectedIndex<0,"preview does not select or copy");
    await PaintPanel("light",404,530);
    rail.Pick(2);rail.Inspect(3,false);await PumpPanel(25);
    Check(previewRow==rows[2] && pendingPreview==rows[3],"diagonal exit does not retarget selected item");
    rail.Reset();await PumpPanel(240);
    Check(chosenRow==rows[2] && feed.SelectedItem==rows[2] && previewRow==null && !copying && (string)At(2).Tag=="chosen","click selects without pasting");
    Check(Nearly(At(1).Opacity,1) && Nearly(((ScaleTransform)At(1).RenderTransform).ScaleX,1),"leaving restores card style");
    rail.Inspect(10,true);await PumpPanel(475);
    Check(previewRow==rows[10] && At(10)!=null && scroller.VerticalOffset>340,"jump to distant item");
    var pinned=previewRow;
    Captured(false,Encoding.UTF8.GetBytes(sample[0]));await PumpPanel(445);
    Check(previewRow==pinned && filtered[previewPosition]==pinned && previewPosition==11 && rail.Current==11 && rail.Count==13,"insertion does not retarget preview");
    rows[0].Realize();
    rail.RightClick(11,new Point(10,rail.CenterY(11)));LayoutPanel();
    Check(menuRow==pinned && previewRow==null && !copying,"right-click line targets same record");
    CloseRowMenu();
    Clean(true);rail.Pick(5);rail.Reset();
    Check(checkedCount==1 && filtered[5].Marked && !copying,"clean mode marks without copying");
    rail.Pick(7);rail.Reset();
    Check(checkedCount==2 && filtered[7].Marked,"multi-select via markers");
    Clean(false);
    Filter(2);await PumpPanel(75);
    Check(rail.Count==0 && previewRow==null && chosenRow==null,"switch filter clears hover");
    Filter(1);await PumpPanel(90);
    Check(rail.Count==13 && rail.First==0,"text filter restores its own markers");
    TogglePause();await PaintPanel("minimum",344,450);
    for(int i=0;i<4;++i){
       prefs.Language=i;ApplyLanguage();LayoutPanel();
       var pausedButton=N<Button>("Paused");var gear=N<Button>("Settings");
       var edge=pausedButton.TranslatePoint(new Point(pausedButton.ActualWidth,0),gear);
       Check(edge.X<=0,"header fit with paused status "+i);
    }
    prefs.Language=0;ApplyLanguage();TogglePause();
    await PaintPanel("wide",865,570);
    ApplyPalette(true);
    rail.Inspect(4,true);await PumpPanel(450);
    await PaintPanel("dark",660,875);
    CancelBrowse(true);
    SetFullChrome(true);await PaintPanel("full",1366,768);
    Check(N<Grid>("GripLayer").Visibility==Visibility.Collapsed && surface.Margin.Left==0 && N<UIElement>("RestoreIcon").Visibility==Visibility.Visible,"fullscreen chrome");
    SetFullChrome(false);
    Config(true);await PaintPanel("settings",344,450);
    Check(previewRow==null && rail.Current<0,"settings leaves no animation");
    Config(false);
    foreach(var row in rows){row.Release();store.Delete(row.Entry);}
  }
 }
}
