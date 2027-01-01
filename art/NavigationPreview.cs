// Renders the actual embedded WPF view. Synthetic samples only. No hotkeys or clipboard access.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XClip {
 internal sealed partial class Panel {
  static bool english;
  static string Output { get { return Path.GetFullPath(english ? @"bin\preview155-en" : @"bin\preview155"); } }
  static string SearchTerm { get { return english ? "coast" : "海岸"; } }
  static Color C(string hex){return (Color)ColorConverter.ConvertFromString("#"+hex);}
  static Brush Solid(string hex){return new SolidColorBrush(C(hex));}
  static Brush Grad(string from,string to,double a){return new LinearGradientBrush(C(from),C(to),a);}
  static void Draw(DrawingContext dc,Brush b,string path){dc.DrawGeometry(b,null,Geometry.Parse(path));}
  static void Label(DrawingContext dc,string s,int x,int y,double size,string ink,bool strong){
    var face=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,strong?FontWeights.DemiBold:FontWeights.Normal,FontStretches.Normal);
    dc.DrawText(new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,face,size,Solid(ink),1.5),new Point(x,y));
  }
  static RenderTargetBitmap Render(Visual target,int w,int h,double scale){
    var frame=new RenderTargetBitmap((int)Math.Round(w*scale),(int)Math.Round(h*scale),96*scale,96*scale,PixelFormats.Pbgra32);
    frame.Render(target);frame.Freeze();return frame;
  }
  static void Save(BitmapSource frame,string name){
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(frame));
    using(var output=File.Create(Path.Combine(Output,name+".png")))png.Save(output);
  }
  static byte[] Sea(){
    var v=new DrawingVisual();
    using(var c=v.RenderOpen()){
      var sky=new LinearGradientBrush {StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
      sky.GradientStops.Add(new GradientStop(C("6F87D9"),0));
      sky.GradientStops.Add(new GradientStop(C("F9AD98"),.69));
      sky.GradientStops.Add(new GradientStop(C("FFDAA7"),1));
      c.DrawRectangle(sky,null,new Rect(0,0,960,320));
      c.DrawEllipse(Solid("FFF4C9"),null,new Point(613,231),56,56);
      Draw(c,Solid("F4CDD4"),"M0 159 Q95 159 144 141 Q208 121 321 154 Q378 174 448 167 Q379 187 228 164 Q123 157 0 173Z");
      Draw(c,Solid("F9CECC"),"M618 123 Q706 110 774 87 Q840 57 960 76 V94 Q858 85 792 108 Q745 121 618 123Z");
      Draw(c,Solid("A788B9"),"M0 279 L102 225 140 230 222 197 281 218 327 204 375 236 391 233 515 292 724 283 800 244 821 246 916 197 960 219 V330 H0Z");
      Draw(c,Grad("625FAD","9381BE",18),"M0 163 L91 204 122 237 169 243 216 276 298 291 385 311 518 319 960 316 V330 H0Z");
      Draw(c,Solid("7259A4"),"M654 309 L725 281 756 281 831 246 903 238 960 201 V322 H645Z");
      c.DrawRectangle(Grad("DB98A3","3D60AC",90),null,new Rect(0,315,960,165));
      var lines=new Random(543);
      for(int i=0;i<54;i++){
        double y=318+lines.Next(150);
        double width=lines.Next(6,76)*(1-(y-318)/255);
        c.DrawRoundedRectangle(Solid("8BFFE1AC"),null,new Rect(612+lines.Next(-43,43)-width/2,y,width,lines.Next(1,4)),2,2);
      }
      for(int i=0;i<60;i++){
        double y=319+lines.Next(154);
        c.DrawRoundedRectangle(Solid("46FFEBDE"),null,new Rect(lines.Next(960),y,lines.Next(6,120),lines.Next(1,4)),2,2);
      }
      Draw(c,Solid("48498E"),"M0 234 Q94 262 147 303 L193 304 288 335 0 330Z M698 317 L829 286 860 263 920 256 960 237 V334Z");
      Draw(c,Solid("2B366E"),"M0 381 L61 370 109 382 148 407 192 420 210 445 348 480 H0Z M960 340 L882 348 857 376 853 396 749 439 726 457 640 480 H960Z");
      Draw(c,Solid("FFF4DB"),"M392 262 Q347 300 341 355 L392 355Z M398 279 L427 355 398 355Z");
      Draw(c,Solid("283D7D"),"M330 361 H438 L421 373 H345Z");
      var pen=new Pen(Solid("414479"),3){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
      c.DrawGeometry(null,pen,Geometry.Parse("M423 128 Q439 126 452 141 Q462 127 473 125 M492 99 Q505 99 513 109 Q520 99 531 96 M389 96 Q400 95 407 102 Q413 94 421 94"));
    }
    var art=new DrawingVisual();
    using(var c=art.RenderOpen()){
      c.DrawRectangle(Grad("FFEEE0","FFF8EB",24),null,new Rect(0,0,960,330));
      var picture=Render(v,960,480,1);
      c.PushClip(Geometry.Parse("M380 0 H960 V330 H390 Q314 160 380 0Z"));
      c.DrawImage(picture,new Rect(295,0,665,333));
      c.Pop();
      Label(c,english ? "WALKS  /  03" : "COAST  /  03",38,40,27,"705D7F",true);
      if(english)Label(c,"Coast walk",32,110,52,"202C54",true);
      else Label(c,"海岸漫步",32,103,70,"202C54",true);
      c.DrawLine(new Pen(Solid("AB7667"),3),new Point(38,224),new Point(114,224));
      Label(c,english ? "18:10   Sunset" : "18:10   灯塔日落",36,244,29,"534865",false);
    }
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(Render(art,960,330,1)));
    using(var dst=new MemoryStream()){png.Save(dst);return dst.ToArray();}
  }
  async Task Samples(bool flat=false){
    string[] samples=english ? new string[]{
      "Meet at the library at 9:30 on Saturday.",
      "New coast route. Bring your camera!",
      null,
      "Return train\n19:45  Bay Station  →  20:30  South Station",
      "Camera, spare battery, hat, picnic blanket",
      "Visit the photo exhibition on Sunday."
    } : new string[]{
      "周六 9:30，在图书馆南门集合。",
      "海岸路线已更新，记得带上相机。",
      null,
      "回程车票\n19:45  海湾站  →  20:30  城南站",
      "相机、备用电池、遮阳帽、野餐垫",
      "周日去看新开的摄影展。"
    };
    int[] minutes={46,44,35,29,24,20};
    if(flat){
      samples[1]=null;
      samples[2]=english?"Bring a camera and a spare battery.":"记得带上相机和备用电池。";
    }
    for(int i=samples.Length-1;i>=0;i--){
      bool picture=samples[i]==null;
      var entry=store.Add(picture,picture?Itinerary():Encoding.UTF8.GetBytes(samples[i]));
      typeof(ClipEntry).GetProperty("Created",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
          .SetValue(entry,DateTime.Today.AddHours(9).AddMinutes(minutes[i]),null);
      var r=new ClipRow(entry,store);
      rows.Insert(0,r);r.Realize(2);
    }
    loaded=true;ApplyPalette(false);Refresh();
    SizeView(404,530);
    BeginIndexing();
    for(int k=0;k<500;k++){
      if(!indexing && rows.All(row=>row.IsImage?row.Thumbnail!=null:row.Preview.Length>0))break;
      await Task.Delay(25);
    }
    if(rows.Any(r=>r.Failed))throw new Exception("Cannot render samples");
    var image=rows.Single(row=>row.IsImage);string profile;
    string value=store.ReadImageText(image.Entry,out profile);
    if(value==null || Keyword.Prepare(value,true).IndexOf(SearchTerm,StringComparison.OrdinalIgnoreCase)<0)
        throw new Exception("Poster not recognized. Check the local "+(english?"English":"Simplified Chinese")+" OCR language pack.");
    Console.WriteLine("Poster matched by Windows OCR: "+profile);
    LayoutView();await Task.Delay(130);LayoutView();
  }
  int viewW,viewH;
  void SizeView(int width,int height){viewW=width;viewH=height;LayoutView();}
  void LayoutView(){
    var g=(FrameworkElement)window.Content;
    g.Measure(new Size(viewW,viewH));g.Arrange(new Rect(0,0,viewW,viewH));g.UpdateLayout();SyncCards();
  }
  async Task Settle(int ms){
    var watch=Stopwatch.StartNew();
    do{LayoutView();await Task.Delay(16);}while(watch.ElapsedMilliseconds<ms*MotionClock.Unit);
    LayoutView();
  }
  BitmapSource Shot(double scale){return Render((Visual)window.Content,viewW,viewH,scale);}
  Point Tip(int index){return rail.TranslatePoint(new Point(17,rail.CenterY(index)),frameHost);}
  static void Pointer(DrawingContext c,Point pos,double click){
    c.PushTransform(new TranslateTransform(pos.X,pos.Y));
    if(click>0){
      c.PushOpacity(1-click);
      c.DrawEllipse(null,new Pen(Solid("2375EE"),1.6),new Point(0,0),6+click*14,6+click*14);
      c.Pop();
    }
    var outline=Geometry.Parse("M0 0 L.4 16.5 4.3 12.7 7.4 19.8 10.6 18.4 7.5 11.4 13.3 11.2Z");
    c.PushTransform(new TranslateTransform(0,.7));
    c.DrawGeometry(Solid("41102044"),new Pen(Solid("33102044"),1.9){LineJoin=PenLineJoin.Round},outline);
    c.Pop();
    c.DrawGeometry(Solid("172439"),new Pen(Brushes.White,1.1){LineJoin=PenLineJoin.Round},outline);
    c.Pop();
  }
  readonly List<DemoFrame> frames=new List<DemoFrame>();
  Point mouse;
  const int CW=436,CH=562;
  const double density=1.5;
  void Frame(int delay,double click=0){
    LayoutView();
    var v=new DrawingVisual();
    using(var dc=v.RenderOpen()){
      dc.DrawRectangle(Grad("E1ECFB","EFF1F9",42),null,new Rect(0,0,CW,CH));
      dc.PushTransform(new TranslateTransform(16,16));
      dc.DrawImage(Shot(density),new Rect(0,0,viewW,viewH));
      Pointer(dc,mouse,click);
      dc.Pop();
    }
    var shot=Render(v,CW,CH,density);
    frames.Add(new DemoFrame(shot,delay));
    if(frames.Count==1 || delay>15)Save(shot,"frame-"+frames.Count.ToString("D3"));
  }
  async Task Trace(Point end,int ticks,int held=0,bool clicked=false){
    Point from=mouse;
    var watch=Stopwatch.StartNew();
    for(int i=1;i<=ticks;i++){
      double f=(double)i/ticks,t=f*f*(3-2*f);
      mouse=new Point(from.X+(end.X-from.X)*t,from.Y+(end.Y-from.Y)*t);
      var p=frameHost.TranslatePoint(mouse,rail);
      int ix=p.X>=0 && p.X<rail.ActualWidth?rail.HitIndex(p.Y,false):-1;
      if(ix>=0)rail.Inspect(ix,false);else if(rail.Current>=0)rail.Reset();
      Frame(4,clicked?f:0);
      await Task.Delay(Math.Max(1,40*i*MotionClock.Unit-(int)watch.ElapsedMilliseconds));
    }
    Console.WriteLine("Trace "+frames.Count+" "+ticks+" frames in "+watch.ElapsedMilliseconds+" ms, position "+previewPosition);
    if(held>0){
      await Settle(120);Frame(held);
    }
  }
  async Task Type(string key){
    searchBox.Text=key;
    for(int i=0;i<500 && searching;i++)await Task.Delay(15);
    LayoutView();await Task.Delay(110);LayoutView();
    if(key==SearchTerm && (filtered.Count!=2 || filtered.Count(r=>r.IsImage)!=1))throw new Exception("Missing sample matches");
  }
  Point At(string key){
    var control=N<FrameworkElement>(key);
    return control.TranslatePoint(new Point(control.ActualWidth*.53,control.ActualHeight*.55),frameHost);
  }
  void Press(string key){N<Button>(key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
  async Task ToggleDemoPin(){
    Press("PinOne");
    while(pinBusy)await Task.Delay(15);
    LayoutView();await Task.Delay(110);LayoutView();
  }
  async Task Animate(){
    var img=rows.Single(r=>r.IsImage);
    mouse=new Point(266,180);Frame(52);
    await Trace(new Point(116,131),9);
    await Trace(mouse,5,0,true);
    if(english){
      foreach(string partial in new[]{"c","co","coa","coas"}){await Type(partial);Frame(11);}
    }else{await Type("海");Frame(28);}
    await Type(SearchTerm);Frame(98);
    var card=feed.ItemContainerGenerator.ContainerFromItem(img) as ListBoxItem;
    var p=card.TranslatePoint(new Point(185,70),frameHost);
    await Trace(p,14,15);
    await Trace(mouse,5,0,true);
    ShowRowMenu(img,frameHost.TranslatePoint(mouse,contentArea));LayoutView();Frame(75);
    await Trace(At("PinOne"),7);
    await Trace(mouse,5,0,true);
    await ToggleDemoPin();
    if(filtered[0]!=img || !img.Pinned)throw new Exception("Pin did not move the image");
    Frame(85);
    await Trace(At("Clean"),10);
    await Trace(mouse,5,0,true);
    Press("Clean");LayoutView();Frame(55);
    await Trace(At("PickAll"),13);
    await Trace(mouse,5,0,true);
    Press("PickAll");LayoutView();
    if(img.Marked || checkedCount!=1)throw new Exception("Pinned record was selected");
    await Trace(new Point(158,486),6,154);
    Gif.Write(Path.Combine(Output,"search.gif"),frames);
    frames.Clear();
    Clean(false);
    TogglePin(img);while(pinBusy)await Task.Delay(15);
    ClearQuery();LayoutView();
  }
  async Task Showcase(){
    ApplyPalette(false);
    await Type(SearchTerm);
    var img=rows.Single(r=>r.IsImage);
    var found=Shot(2);
    ApplyPalette(true);LayoutView();
    ShowRowMenu(img,new Point(209,274));
    await Settle(80);
    var popup=Shot(2);
    await ToggleDemoPin();
    ApplyPalette(false);Clean(true);MarkAll();await Settle(75);
    var cleanup=Shot(2);
    var v=new DrawingVisual();
    RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
    using(var dc=v.RenderOpen()){
      dc.DrawRectangle(Grad("E0EBFB","F0F2FA",25),null,new Rect(0,0,1312,692));
      dc.DrawImage(window.Icon,new Rect(45,26,36,36));
      Label(dc,Strings.T("X剪贴板"),91,24,25,"192B45",true);
      Label(dc,"1.5.5",english?259:210,33,15,"506785",false);
      Label(dc,english ? "Ctrl + F  Search     /     Esc  Clear" : "Ctrl + F  搜索     /     Esc  清空搜索",1006,33,16,"486185",false);
      BitmapSource[] shots={found,popup,cleanup};
      string[] titles=english
        ? new[]{"Search text and images","Right-click to pin or unpin","Select all skips pinned items"}
        : new[]{"搜索文本和图片文字","右键置顶或取消置顶","全选保留置顶记录"};
      for(int i=0;i<3;i++){
        int left=28+i*426;
        Label(dc,titles[i],left+18,89,18,"304B6E",true);
        dc.DrawImage(shots[i],new Rect(left,122,404,530));
      }
    }
    Save(Render(v,1312,692,1.5),"preview");
  }
  async Task FlatPreview(){
    prefs.WinV=true;
    readSystemDark=()=>false;
    N<RadioButton>("Flat").IsChecked=true;
    TogglePin(rows[0]);
    while(pinBusy)await Task.Delay(15);
    foreach(bool night in new[]{false,true}){
      N<RadioButton>(night?"Dark":"Light").IsChecked=true;
      string suffix=night?"dark":"light";
      await Settle(160);
      var history=Shot(2);
      Save(history,"flat-main-"+suffix);
      Config(true);
      N<CheckBox>("Startup").IsChecked=false;
      await Settle(200);
      var settingsShot=Shot(2);
      Save(settingsShot,"flat-settings-"+suffix);
      var pair=new DrawingVisual();
      using(var dc=pair.RenderOpen()){
        dc.DrawRectangle(Solid(night?"10151E":"E6EBF2"),null,new Rect(0,0,808,530));
        dc.DrawImage(history,new Rect(0,0,404,530));
        dc.DrawImage(settingsShot,new Rect(404,0,404,530));
      }
      Save(Render(pair,808,530,1.5),"flat-"+suffix);
      Config(false);
    }
    VisualTreeHelper.SetRootDpi(frameHost,new DpiScale(1.25,1.25));
    N<RadioButton>("SystemMode").IsChecked=true;
    Config(true);
    await Settle(200);
    Save(Shot(1.25),"flat-settings-125");
  }
  [STAThread]static int Main(string[] args){
    english=args.Contains("--en");
    int status=1;
    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
    app.Startup+=async delegate{
      try{
        Directory.CreateDirectory(Output);
        string dir=Path.Combine(Output,"samples-"+Guid.NewGuid().ToString("N"));
        using(var panel=new Panel(dir)){
          panel.readAccent=()=>Accent.Rgb(0x0078D4);
          if(english)panel.N<RadioButton>("English").IsChecked=true;
          await panel.Samples(args.Contains("--flat-only"));
          if(args.Contains("--flat-only"))await panel.FlatPreview();
          else if(args.Contains("--lens-only"))await panel.LensDemo();
          else if(args.Contains("--glass-only"))await panel.GlassDemo();
          else {
            if(!args.Contains("--pictures-only"))await panel.ThemeDemo(!args.Contains("--still"));
            if(!args.Contains("--themes-only"))await panel.PictureDemo(!args.Contains("--still"));
          }
          if(!args.Contains("--flat-only") && !args.Contains("--lens-only") && !args.Contains("--glass-only") && !args.Contains("--pictures-only") && !args.Contains("--themes-only")){
            if(!args.Contains("--still"))await panel.Animate();
            await panel.Showcase();
          }
          foreach(var row in panel.rows){row.Release();panel.store.Delete(row.Entry);}
        }
        status=0;
      }catch(Exception e){Console.WriteLine(e);}
      finally{app.Shutdown();}
    };
    app.Run();return status;
  }
 }
}
