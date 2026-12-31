using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
namespace XClip {
 internal sealed partial class Panel {

  [STAThread]static int Main(){
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   int result=1;
   app.Startup+=async delegate{
    try {
     string dir=Path.GetFullPath(@"bin\test-"+Guid.NewGuid().ToString("N"));
     Directory.CreateDirectory(dir);
     using(var tc=new Panel(dir)){await tc.RunChecks(dir);}
    var flatPrefs=new Options(dir){Flat=true};
    Assert(flatPrefs.SaveStyle(),"store flat selection for restart");
    using(var tc=new Panel(dir)){
       Assert(tc.prefs.Flat && tc.N<RadioButton>("Flat").IsChecked==true && tc.surface.Background is SolidColorBrush,
           "reopening restores flat panel without opening settings");
       tc.Load();await tc.Wait(()=>tc.loaded);
       Assert(tc.rows.Count==0,"reopening a cleared folder");
     }
     result=0;
    }catch(Exception e){Console.WriteLine(e);}
    finally{app.Shutdown();}
   };
   app.Run();return result;
  }
  static void Assert(bool ok,string msg){
    if(!ok)throw new Exception("FAILED: "+msg); Console.WriteLine("PASS: "+msg);
  }
  async Task Wait(Func<bool> cond){
    for(int i=0;i<250 && !cond();i++)await Task.Delay(20);
    if(!cond())throw new Exception("Timed out");
  }
  static byte[] Png(BitmapSource bmp){
   var p=new PngBitmapEncoder();p.Frames.Add(BitmapFrame.Create(bmp));
   using(var m=new MemoryStream()){p.Save(m);return m.ToArray();}
  }
  static Color Col(string s){return (Color)ColorConverter.ConvertFromString("#"+s);}
  static Brush Grad(string s,string t,double a){return new LinearGradientBrush(Col(s),Col(t),a);}
  byte[] MockImage(){
   var v=new DrawingVisual();
   using(var ctx=v.RenderOpen()){
    ctx.DrawRectangle(Grad("373ECC","0D95F3",35),null,new Rect(0,0,900,300));
    ctx.DrawGeometry(Grad("ADCEFF","7643F8",90),null,Geometry.Parse("M0 0 H410 C192 25 268 164 0 145Z"));
    ctx.DrawGeometry(Grad("7EDDFC","009EF8",45),null,Geometry.Parse("M0 0 H240 Q149 130 0 95Z"));
    ctx.DrawGeometry(Grad("ADA0FF","7643F8",90),null,Geometry.Parse("M495 300 C717 245 710 15 900 78 L900 300Z"));
    ctx.DrawGeometry(Grad("71F6FC","2E95EB",45),null,Geometry.Parse("M590 300 C785 255 758 25 900 0 V300Z"));
    ctx.DrawImage(window.Icon,new Rect(214,88,125,125));
    var text=new FormattedText("X剪贴板",CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
        new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),84,Brushes.White,1);
    ctx.DrawText(text,new Point(357,94));
   }
   var img=new RenderTargetBitmap(900,300,96,96,PixelFormats.Pbgra32);img.Render(v);return Png(img);
  }
  void Layout(){
    var g=(FrameworkElement)window.Content;
    g.Measure(new Size(window.Width,window.Height));g.Arrange(new Rect(0,0,window.Width,window.Height));g.UpdateLayout();
  }
  async Task Paint(string name){
   Layout();await Task.Delay(120);Layout();
   TextChecks.Tree((Visual)window.Content,name);
   var bmp=new RenderTargetBitmap(808,1060,192,192,PixelFormats.Pbgra32);bmp.Render((Visual)window.Content);
   File.WriteAllBytes("bin/"+name+".png",Png(bmp));
  }
  void ClickTest(string name){
    N<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }
  async Task AppearanceChecks(string dir){
    bool handled=false, os=true;
    readSystemDark=delegate{return os;};
    Message(IntPtr.Zero,0x001A,IntPtr.Zero,IntPtr.Zero,ref handled);
    await Wait(()=>dark==true);
    Assert(!handled,"system to dark by notification");
    os=false;
    Message(IntPtr.Zero,0x031A,IntPtr.Zero,IntPtr.Zero,ref handled);
    await Wait(()=>dark==false);
    Assert(!handled,"system back to light by notification");
    var expectedTabs=new string[]{"全部","All","すべて","전체"};
    var expectedDelete=new string[]{"删除","Delete","削除","삭제"};
    for(int i=0;i<4;i++){
      Config(true);
      N<RadioButton>(languages[i]).IsChecked=true;
      for(int j=0;j<3;j++){
        N<RadioButton>(modes[j]).IsChecked=true;
        var current=new Options(dir);
        Assert(current.Appearance==j && current.Language==i && dark==(j==1),"live preferences "+i+"/"+j);
      }
      N<RadioButton>("Dark").IsChecked=true;
      Message(IntPtr.Zero,0x001A,IntPtr.Zero,IntPtr.Zero,ref handled);
      await Wait(()=>!themeRefreshQueued);
      Assert(dark==true,"fixed mode preserves brightness across OS changes");
      prefs.WinV=true;verified=false;UpdateWinV();
      await Paint("settings-"+i);
      Assert(N<TextBlock>("WinVStatus").Text==Strings.T("按 Win + V 测试") &&
          N<CheckBox>("WinV").IsChecked==true,"unverified shortcut "+i);
      verified=true;assisted=true;UpdateWinV();Layout();
      Assert(N<TextBlock>("WinVStatus").Text==Strings.T("已收到 Win + V") &&
          (string)N<Button>("WinVHelp").Content==Strings.T("停用辅助"),"assisted shortcut "+i);
      verified=false;assisted=false;prefs.WinV=false;UpdateWinV();
      Config(false);
      await Paint("history-"+i);
      Assert(N<RadioButton>("All").Content.ToString()==expectedTabs[i],"tab locale "+i);
      ShowRowMenu(rows[0],new Point(213,153));
      await Paint("popup-"+i);
      var label=N<TextBlock>("DeleteLabel");
      var ink=((SolidColorBrush)label.Foreground).Color;
      Assert(ink.R>ink.G+60 && label.Text==expectedDelete[i],"red context menu "+i);
      ClickTest("RemoveOne");
      Assert(confirming && singleTarget==rows[0],"right click targets row "+i);
      await Paint("ask-"+i);
      ClickTest("Keep");
      Assert(rows.Count==3 && singleTarget==null && !confirming,"cancel single delete "+i);
    }
    Config(true);
    N<RadioButton>("Chinese").IsChecked=true;
    N<RadioButton>("SystemMode").IsChecked=true;
    prefs.WinV=true;UpdateWinV();
    await Paint("settings-system");
    prefs.WinV=false;UpdateWinV();
    Config(false);
    ShowRowMenu(rows[0],new Point(213,153));
    await Paint("popup-light");
    CloseRowMenu();
    Assert(rows[0].Preview.StartsWith("周末") && rows[1].Thumbnail!=null,"user data unchanged by language");
  }
  async Task StyleChecks(string dir){
    var saved=readAccent;
    readAccent=()=>Col("0078D4");
    Config(true);
    N<RadioButton>("Flat").IsChecked=true;
    Assert(new Options(dir).Flat && prefs.Appearance==2 && prefs.Language==0,"style persisted independently");
    for(int i=0;i<4;i++){
      N<RadioButton>(languages[i]).IsChecked=true;
      Layout();
      var label=N<TextBlock>("StyleLabel");
      Assert(label.Text==Strings.T("显示风格") && label.TranslatePoint(new Point(label.ActualWidth,0),N<RadioButton>("Liquid")).X<0,
          "localized display style fits "+i);
    }
    N<RadioButton>("Chinese").IsChecked=true;
    prefs.WinV=true;UpdateWinV();
    foreach(bool night in new[]{false,true}){
      N<RadioButton>(night?"Dark":"Light").IsChecked=true;
      string suffix=night?"dark":"light";
      await Paint("flat-settings-"+suffix);
      var inactive=N<RadioButton>("Liquid");
      var back=(Border)inactive.Template.FindName("Tile",inactive);
      Assert(((SolidColorBrush)back.Background).Color.A==0,"inactive labels use the selector background "+suffix);
      Assert(surface.Background is SolidColorBrush && !shadow.IsVisible && N<Border>("SearchBar").CornerRadius.TopLeft==17 &&
          N<RadioButton>("Flat").Foreground==Brushes.White,"flat shape and selection "+suffix);
      Config(false);
      await Paint("flat-main-"+suffix);
      var tab=N<RadioButton>("All");
      var tile=(Border)tab.Template.FindName("Tile",tab);
      Assert(tile.CornerRadius.TopLeft==17 && ((SolidColorBrush)tile.Background).Color==Col(night?"2769CD":"1668EC"),
          "solid blue category "+suffix);
      ApplyPalette(night,Col("FF5500"));
      Assert(((SolidColorBrush)window.Resources["ToggleOn"]).Color==Col(night?"2769CD":"1668EC") && accent.Source==Col("FF5500"),
          "system accent keeps flat palette "+suffix);
      Config(true);
    }
    prefs.WinV=false;UpdateWinV();
    N<RadioButton>("SystemMode").IsChecked=true;
    readAccent=saved;
    N<RadioButton>("Liquid").IsChecked=true;Layout();
    Assert(!new Options(dir).Flat && surface.Background is LinearGradientBrush &&
           shadow.Visibility==Visibility.Visible && N<Border>("SearchBar").CornerRadius.TopLeft==10,"switch back to glass");
    Config(false);
  }
  async Task SingleDeletionChecks(){
    var original=rows.ToArray();
    var item=feed.ItemContainerGenerator.ContainerFromIndex(1) as ListBoxItem;
    Assert(item!=null,"card generated");
    var right=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Right);
    right.RoutedEvent=System.Windows.Input.Mouse.PreviewMouseUpEvent;
    item.RaiseEvent(right);
    Assert(menuRow==rows[1] && right.Handled && !copying,"routed right button event on image, no paste");
    CloseRowMenu();
    Captured(false,Encoding.UTF8.GetBytes("delete only me"));
    await Wait(()=>pendingBytes==0);
    var toDelete=rows[0];
    ShowRowMenu(toDelete,new Point(367,485));
    Layout();
    var box=N<Border>("DeleteMenu");
    Assert(box.Margin.Left+box.ActualWidth<373 && box.Margin.Top+box.ActualHeight<499,"menu clamped to panel");
    Captured(false,Encoding.UTF8.GetBytes("keep me"));
    await Wait(()=>pendingBytes==0);
    ClickTest("RemoveOne"); ClickTest("Erase"); await Wait(()=>!erasing);
    Assert(rows.Count==4 && !rows.Contains(toDelete) && rows.Skip(1).SequenceEqual(original) && store.List().Count==4,"only original right-click target removed after list changed");
    Clean(true);Choose(rows[1],false);Choose(rows[2],false);
    ShowRowMenu(rows[0],new Point(100,122));
    ClickTest("RemoveOne"); ClickTest("Erase");await Wait(()=>!erasing);
    Assert(rows.SequenceEqual(original) && checkedCount==2 && rows[1].Marked && rows[0].Marked && cleaning,"right click preserves other marked items");
    Clean(false);
  }
  async Task RunChecks(string dir){
    Assert(Marshal.SizeOf(typeof(Desktop.Input))==(IntPtr.Size==8?40:28),"Win32 INPUT structure size");
    Assert(!Options.Valid(2,0x56) && Options.Valid(3,0x56) && !Options.Valid(0,0x42),"shortcut validation");
    var tempOpts=new Options(dir);
    tempOpts.Mods=6;tempOpts.KeyCode=75;tempOpts.AutoPaste=false;
    Assert(tempOpts.Save() && tempOpts.Save(),"atomic creation and update of settings");
    var again=new Options(dir);Assert(!again.AutoPaste && again.Shortcut=="Ctrl + Shift + K","settings round trip");
    readSystemDark=delegate{return false;};
    UpdateTheme();
    Load();await Wait(()=>loaded);
    await Paint("empty");
    Assert(rows.Count==0,"initial store empty");
    var img=MockImage();
    Captured(false,Encoding.UTF8.GetBytes("明天下午三点，记得带上相机 📷"));
    Captured(true,img);
    Captured(false,Encoding.UTF8.GetBytes("周末出行清单 🏕️\n帐篷、相机、咖啡杯"));
    await Wait(()=>pendingBytes==0);
    Assert(rows.Count==3 && feed.Items.Count==3,"concurrent ordered capture + feed update");
    Assert(rows[1].IsImage,"image in middle");
    foreach(var row in rows)row.Realize();
    await Wait(()=>rows[1].Thumbnail!=null && rows[0].Preview!="" && rows[2].Preview!="");
    await Paint("history");
    await AppearanceChecks(dir);
    await StyleChecks(dir);
    await SingleDeletionChecks();
    prefs.KeyCode=75; prefs.Mods=6; prefs.AutoPaste=false; prefs.Save();

    Filter(2);Assert(filtered.Count==1 && filtered[0].IsImage,"images filter");
    Filter(1);Assert(filtered.Count==2 && !filtered[0].IsImage,"text filter");
    Filter(0);
    Config(true);
    await Paint("settings");
    Assert(N<TextBlock>("Size").Text==FormatSize(store.SizeBytes()),"size display");
    Config(false);
    Clean(true);Choose(filtered[1],false);Choose(filtered[2],false);
    Assert(checkedCount==2,"manual selection");
    await Paint("clean");
    Confirm(true);await Paint("confirm");Confirm(false);
    Assert(rows.Count==3,"cancel confirmation");
    Filter(1);Assert(checkedCount==0,"selection resets when filter changes");
    MarkAll();Assert(checkedCount==2 && filtered.All(t=>t.Marked),"select all filtered only");
    Captured(false,Encoding.UTF8.GetBytes("fresh"));
    await Wait(()=>pendingBytes==0);
    Assert(filtered.Count==2 && rows.Count==4,"freeze deletion scope on new capture");
    Confirm(true);Erase();await Wait(()=>!erasing);
    Assert(rows.Count==2 && store.List().Count==2 && filtered.Count==1 && !cleaning,"selection deletes only marked files");
    Filter(0);Clean(true);MarkAll();Confirm(true);Erase();await Wait(()=>!erasing);
    Assert(store.List().Count==0 && filtered.Count==0,"all cleared");
    Assert(new Options(dir).KeyCode==75,"settings retained");

  }
 }
}
