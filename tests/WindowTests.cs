using System;
using System.IO;
using System.Linq;
using System.Windows.Controls.Primitives;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace XClip {
 internal sealed partial class Panel {
  [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW")]
  static extern IntPtr SendFixtureMessage(IntPtr handle,int message,IntPtr wParam,IntPtr lParam);
  async Task CheckThemeMessages(){
    var src=HwndSource.FromHwnd(hwnd);
    var oldAccent=readAccent;
    var oldMode=readSystemDark;
    bool night=false;
    Color color=Accent.Rgb(0x0078D4);
    src.AddHook(Message);
    try{
        besideShell=true;
        Verify(SendFixtureMessage(hwnd,0x21,IntPtr.Zero,IntPtr.Zero)==new IntPtr(3),"shell mode declines mouse activation");
        Verify(!ShellFocused,"reject missing shell foreground");
        StopShell();
        readAccent=()=>color;
        readSystemDark=()=>night;
        UpdateTheme();
        var originalLogo=window.Icon;
        color=Accent.Rgb(0x8C4CDE);
        // Deliver only to this fixture. Do not broadcast or change Windows settings.
        SendFixtureMessage(hwnd,0x0320,IntPtr.Zero,IntPtr.Zero);
        await Within(()=>accent.Source==color && window.Icon!=originalLogo,"native color message while hidden");
        var selection=feed.SelectedItem;
        night=true;
        SendFixtureMessage(hwnd,0x031A,IntPtr.Zero,IntPtr.Zero);
        await Within(()=>dark==true && accent.Source==color,"native app-mode message");
        Verify(feed.SelectedItem==selection && !window.IsVisible && bridge==null,"theme messages preserve hidden state and avoid capture");
    }finally{
        src.RemoveHook(Message);
        readAccent=oldAccent;
        readSystemDark=oldMode;
        UpdateTheme();
    }
  }
  static void Verify(bool b,string s){if(!b)throw new Exception(s);Console.WriteLine("OK "+s);}
  static Button FindCopy(DependencyObject node){
    var button=node as Button;
    if(button!=null && button.Name=="Copy")return button;
    for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){
        var hit=FindCopy(VisualTreeHelper.GetChild(node,i));
        if(hit!=null)return hit;
    }
    return null;
  }
  async Task CheckCopyFeedback(){
    var first=FindCopy(feed.ItemContainerGenerator.ContainerFromIndex(0));
    var second=FindCopy(feed.ItemContainerGenerator.ContainerFromIndex(1));
    var glyph=(Grid)first.Content;
    var check=(System.Windows.Shapes.Path)glyph.Children[1];
    Verify(first.IsVisible && second.IsVisible && glyph.Children[0].Opacity==1 && check.Opacity==0,"copy button default glyphs");
    Verify(!ShowCopyFeedback(first,rows[1]) && acknowledged==null,"ignore late completion on reused card");
    Verify(ShowCopyFeedback(first,rows[0]) && check.Opacity==1 && glyph.Children[0].Opacity==0 &&
           (string)first.ToolTip=="已复制" && N<Border>("Toast").Visibility!=Visibility.Visible,"image card shows local check without toast");
    var original=((SolidColorBrush)check.Stroke).Color;
    ApplyPalette(dark!=true);window.UpdateLayout();
    Verify(original!=((SolidColorBrush)check.Stroke).Color,"success check adapts to dark and light");
    UpdateTheme();
    await Task.Delay(370);
    Verify(ShowCopyFeedback(second,rows[1]) && check.Opacity==0 && (string)first.ToolTip==Strings.T("仅复制到剪贴板"),"text copy clears earlier check");
    await Task.Delay(350);
    Verify(ShowCopyFeedback(second,rows[1]),"second click renews feedback");
    await Task.Delay(1850);
    Verify(acknowledged==second && copyReset.IsEnabled,"repeated confirmation still visible");
    await Within(()=>acknowledged==null && !copyReset.IsEnabled,"copy icon restores automatically");
    ShowCopyFeedback(first,rows[0]);
    Filter(1);window.UpdateLayout();
    Verify(acknowledged==null && !copyReset.IsEnabled,"filter change drops old feedback");
    Filter(0);window.UpdateLayout();
  }
  [STAThread]static int Main(){
    int result=1;
    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
    app.Startup+=async delegate{
        try{
            string dir=Path.GetFullPath(@"bin\window-test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            using(var p=new Panel(dir)){await p.WindowTests();}
            result=0;
        }catch(Exception e){Console.WriteLine(e);}
        finally{app.Shutdown();}
    };
    app.Run();return result;
  }
  static async Task Within(Func<bool> f,string label){
    for(int i=0;i<150 && !f();i++)await Task.Delay(25);
    Verify(f(),label);
  }
  async Task CheckWindowSize(){
    // Never activate the fixture or register a clipboard listener or a hotkey.
    var area=System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
    var anchor=new System.Drawing.Point(area.Left+10,area.Top+10);
    PositionPanel(anchor);await Task.Delay(150);
    var screen=System.Windows.Forms.Screen.FromHandle(hwnd);
    var before=Desktop.WindowBounds(hwnd);
    Verify(before==WindowSize.Place(screen.WorkingArea,anchor,WindowSize.PixelsAt(404,Dpi),WindowSize.PixelsAt(530,Dpi),Dpi),
        "actual lower-right popup uses cursor corner and display DPI");
    Console.WriteLine("Window "+before+" DPI scale "+Dpi+" normal zoom "+panelZoom.ScaleX);
    Verify(screen.WorkingArea.Contains(before) && before.Width==Math.Min(screen.WorkingArea.Width,WindowSize.PixelsAt(404,Dpi)),"bounded normal size on current display");
    var grip=N<Grid>("GripLayer").Children.OfType<Thumb>().Single(t=>(string)t.Tag=="BR");
    grip.RaiseEvent(new DragStartedEventArgs(0,0));
    Verify(draggingSize && resizeEdge=="BR","grip routes to resize handler");
    ResizeTo(new System.Drawing.Point(dragOrigin.X+48,dragOrigin.Y+54));await Task.Delay(100);
    var expected=WindowSize.Stretch(screen.WorkingArea,before,"BR",48,54,Dpi);
    Verify(Desktop.WindowBounds(hwnd)==expected,"drag bottom right changes actual bounds");
    grip.RaiseEvent(new DragCompletedEventArgs(48,54,true));
    await Task.Delay(90);
    Verify(!draggingSize && Desktop.WindowBounds(hwnd)==before,"cancel grip restores original size");
    grip.RaiseEvent(new DragStartedEventArgs(0,0));
    ResizeTo(new System.Drawing.Point(dragOrigin.X+48,dragOrigin.Y+54));
    grip.RaiseEvent(new DragCompletedEventArgs(48,54,false));await Task.Delay(95);
    Verify(!draggingSize && normalSize.Width==Math.Max(WindowSize.MinWidth,(int)Math.Round(expected.Width/Dpi)),"completed grip persists logical size");
    ChangeSize(1.12);await Task.Delay(190);
    var larger=Desktop.WindowBounds(hwnd);
    Verify(larger.Width>=before.Width && larger.Height>=before.Height && screen.WorkingArea.Contains(larger),"grow within work area");
    Verify(Math.Abs(panelZoom.ScaleX-WindowSize.Zoom(frameHost.ActualWidth,frameHost.ActualHeight,false))<.01 && panelZoom.ScaleX==panelZoom.ScaleY,"live uniform zoom after resize");
    SwitchFullscreen();await Task.Delay(200);
    Verify(fullscreen && Desktop.WindowBounds(hwnd)==screen.Bounds && N<Grid>("GripLayer").Visibility==Visibility.Collapsed,"fullscreen fills current display");
    Verify(Math.Abs(panelZoom.ScaleX-WindowSize.Zoom(frameHost.ActualWidth,frameHost.ActualHeight,true))<.01,"fullscreen scales content");
    SwitchFullscreen();await Task.Delay(185);
    Verify(!fullscreen && Desktop.WindowBounds(hwnd)==larger,"restore previous rectangle");
    ChangeSize(.12);await Task.Delay(120);
    var small=Desktop.WindowBounds(hwnd);
    Verify(small.Width==Math.Min(screen.WorkingArea.Width,WindowSize.PixelsAt(344,Dpi)) && small.Height==Math.Min(screen.WorkingArea.Height,WindowSize.PixelsAt(450,Dpi)),"minimum size enforced");
    ChangeSize(0);await Task.Delay(125);
    var normal=Desktop.WindowBounds(hwnd);
    Verify(normal.Size==before.Size && normalSize.Width==404 && normalSize.Height==530,"default size restored");
    await CheckPictureWindow();
    SwitchFullscreen();await Task.Delay(100);Hide();
    Verify(!fullscreen && !window.IsVisible && normalSize.Width==404,"hiding exits fullscreen without saving full dimensions");
    window.Left=-20000;window.Top=-20000;window.Show();window.UpdateLayout();
    await Task.Delay(150);
  }
  async Task CheckPictureWindow(){
    clipboardVersion=()=>100;
    Filter(2);window.UpdateLayout();
    await Within(()=>filtered.Count==1 && filtered[0].Thumbnail!=null,"live viewer fixture");
    var photo=filtered[0];
    var screen=System.Windows.Forms.Screen.FromHandle(hwnd);
    var before=Desktop.WindowBounds(hwnd);
    int w=normalSize.Width,h=normalSize.Height;
    DelayImageClick(photo);
    Verify(StartImageDoubleClick(photo,2) && viewing==photo && !clickDelay.IsEnabled,"double-click cancels scheduled single-click in real window");
    await Within(()=>picture!=null && pictureStage.ActualWidth>0,"real photo stage");
    Verify(ShowCopyFeedback(N<Button>("PictureCopy"),photo),"picture viewer copy feedback");
    await Task.Delay(150);
    var larger=Desktop.WindowBounds(hwnd);
    Verify(larger==PreviewBounds(screen.WorkingArea,before,Dpi) && screen.WorkingArea.Contains(larger),"viewer grows to a bounded temporary window");
    ActualPixels();
    Verify(Math.Abs(picture.Scale*Dpi*panelZoom.ScaleX-1)<.00001,"physical pixels in real DPI context");
    SwitchFullscreen();await Task.Delay(130);
    Verify(fullscreen && Desktop.WindowBounds(hwnd)==screen.Bounds && viewing==photo,"photo fills current display on F11");
    ClosePicture();await Task.Delay(200);
    Verify(acknowledged==null && !copyReset.IsEnabled,"picture close clears success state");
    Verify(!fullscreen && Desktop.WindowBounds(hwnd)==before && normalSize.Width==w && normalSize.Height==h &&
        original.Source==null && filtered.Count==1 && tab==2 && feed.SelectedItem==photo,"back restores window bounds, selected card and category");
    SwitchFullscreen();await Task.Delay(130);
    OpenPicture(photo);await Within(()=>picture!=null,"viewer from full list");
    SwitchFullscreen();await Task.Delay(130);ClosePicture();await Task.Delay(160);
    Verify(fullscreen && Desktop.WindowBounds(hwnd)==screen.Bounds,"closing restores previously fullscreen list");
    SwitchFullscreen();await Task.Delay(130);
    Verify(!fullscreen && Desktop.WindowBounds(hwnd)==before,"list still has original restore rectangle");
    OpenPicture(photo);await Within(()=>picture!=null,"viewer before resizing");
    var grip=N<Grid>("GripLayer").Children.OfType<Thumb>().Single(t=>(string)t.Tag=="BR");
    grip.RaiseEvent(new DragStartedEventArgs(0,0));ResizeTo(new System.Drawing.Point(dragOrigin.X-90,dragOrigin.Y-76));
    grip.RaiseEvent(new DragCompletedEventArgs(-90,-76,false));await Task.Delay(160);
    Verify(normalSize.Width==w && normalSize.Height==h && picture.Fitted,"viewer resize is temporary and auto-fits");
    Hide();await Task.Delay(75);
    Verify(!window.IsVisible && original.Source==null && picture==null && !copying && bridge==null,"hide releases full image without clipboard access");
    window.Show();Filter(0);window.UpdateLayout();await Task.Delay(180);
  }
  async Task CheckMotion(){
    Verify(rail.Count==rows.Count && rail.VisibleCount<rail.Count && rail.ActualHeight>0,"bounded live rail");
    int middle=rail.First+rail.VisibleCount/2;
    rail.Inspect(middle,false);
    await Within(()=>previewRow==filtered[middle] && live.Contains(previewRow) && previewRow.Preview.Length>0,"hover loads the intended offscreen item");
    await Task.Delay(390);
    var card=feed.ItemContainerGenerator.ContainerFromIndex(middle) as ListBoxItem;
    Verify(card!=null && (string)card.Tag=="spot" && card.Opacity>.99 && !copying,"active preview untouched");
    var side=feed.ItemContainerGenerator.ContainerFromIndex(middle+1) as ListBoxItem;
    Verify(side!=null && side.Opacity<.75 && ((ScaleTransform)side.RenderTransform).ScaleX<.96,"adjacent live preview reduced");
    double y=card.TranslatePoint(new Point(0,card.ActualHeight/2),feed).Y;
    Verify(Math.Abs(y-rail.CenterY(middle))<6,"live preview lines up with pointer");
    for(int i=0;i<22;i++){
        rail.Wheel(-120,rail.CenterY(rail.First+5));
        await Task.Delay(18);
        if(live.Count>14)throw new Exception("hover retained stale previews");
    }
    int current=rail.Current;
    await Within(()=>previewRow==filtered[current] && live.Contains(previewRow) && previewRow.Preview.Length>0,"rapid wheel settles on final record");
    rail.Pick(current);rail.Reset();await Task.Delay(210);
    Verify(feed.SelectedIndex==current && previewRow==null && !copying && bridge==null,"click selects without clipboard write");
    CancelBrowse(true);
    feed.ScrollIntoView(rows[101]);window.UpdateLayout();
    await Within(()=>rail.First+rail.VisibleCount==rows.Count && live.Contains(rows[101]),"scrollbar syncs to last markers");
    rail.Inspect(rail.First+rail.VisibleCount-1,true);
    rail.GuardOpening(System.Windows.Forms.Cursor.Position,Dpi);
    ShowFirstRecord();window.UpdateLayout();
    await Task.Delay(250);
    Verify(rail.Current==-1 && rail.First==0 && previewRow==null && pendingPreview==null &&
        feed.SelectedIndex==-1 && scroller.VerticalOffset==0 && live.Contains(rows[0]),"reopen cancels pending hover and restores first card");
    feed.ScrollIntoView(rows[101]);window.UpdateLayout();
    await Within(()=>rail.First+rail.VisibleCount==rows.Count,"rail still scrolls after open");
    var imageIndex=rows.Count-2;
    rail.Inspect(imageIndex,true);
    await Within(()=>previewRow==rows[imageIndex] && previewRow.Thumbnail!=null,"image expands on hover");
    await Task.Delay(350);
    var picture=feed.ItemContainerGenerator.ContainerFromIndex(imageIndex) as ListBoxItem;
    Verify(picture!=null && picture.ActualHeight>185 && picture.Opacity==1,"image preview expands vertically");
    rail.Reset();
    Filter(2);window.UpdateLayout();
    await Within(()=>rail.Count==1 && rail.First==0 && rows[imageIndex].Thumbnail!=null,"image-only rail");
    var single=feed.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
    Verify(single!=null && Math.Abs(rail.CenterY(0)-single.ActualHeight/2)<2,"one marker sits beside the single card");
    double start=rail.CenterY(0);
    rail.Inspect(0,true);await Task.Delay(290);
    Verify(Math.Abs(rail.CenterY(0)-start)<1 && single.ActualHeight>185,"still pointer does not lose an expanding preview");
    rail.Reset();
    Filter(0);window.UpdateLayout();await Task.Delay(260);
    Verify(rail.Count==102 && rail.First==0 && live.Count<12,"all tab restores top and releases old items");
  }
  async Task CheckSearchWindow(){
    var pinned=rows[4];
    TogglePin(pinned);await Within(()=>!pinBusy && filtered[0]==pinned,"pin reorders visible virtual list");
    searchBox.Text="test";
    // All one hundred numbered captures and the first emoji sample contain "test".
    await Within(()=>!searching && filtered.Count==101 && rail.Count==101 && live.Contains(pinned),"search refreshes viewport and rail");
    await Task.Delay(180);
    Verify(filtered[0]==pinned && pinned.Hit!=null && live.Count<12,"pinned result first without excessive previews");
    rail.Inspect(9,false);
    await Within(()=>previewRow==filtered[9] && live.Contains(previewRow),"search results support navigation");
    rail.Reset();
    searchBox.Text="test 95";await Within(()=>!searching && filtered.Count==1,"narrow live query");
    Verify(filtered[0]==pinned,"narrow result still refers to original pin");
    Hide();
    Verify(session==null && query==null && searchBox.Text.Length==0 && matched.Count==0 && live.Count==0,"hiding drops active query and excerpts");
    window.Show();window.UpdateLayout();await Task.Delay(120);
    TogglePin(pinned);await Within(()=>!pinBusy && filtered[4]==pinned && !pinned.Pinned,"unpin restored chronological position");
  }
  async Task WindowTests(){
    window.Topmost=false;window.Opacity=0;window.ShowActivated=false;window.IsHitTestVisible=false;window.Left=-20000;window.Top=-20000;
    hwnd=new WindowInteropHelper(window).EnsureHandle();
    await CheckThemeMessages();
    Load();await Within(()=>loaded,"load");
    string msg="X剪贴板 test 😆\r\n第二行";
    Captured(false,Encoding.UTF8.GetBytes(msg));
    await Within(()=>rows.Count==1,"saved while hidden");
    var img=BitmapSource.Create(2,2,96,96,PixelFormats.Bgr24,null,new byte[]{255,33,120,255,55,55,32,96,10,83,2,22},6);
    var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));
    using(var stream=new MemoryStream()){enc.Save(stream);Captured(true,stream.ToArray());}
    await Within(()=>rows.Count==2 && rows[0].IsImage,"image saved");
    window.Show();window.UpdateLayout();
    await Within(()=>live.Count==2 && rows[1].Preview!="" && rows[0].Thumbnail!=null,"realized text and preview");
    TextChecks.Tree((Visual)window.Content,"native history window");
    await CheckCopyFeedback();
    Hide();await Task.Delay(75);
    Verify(rows[1].Preview=="" && rows[0].Thumbnail==null,"release preview on hide");
    window.Show();window.UpdateLayout();
    await Within(()=>rows[1].Preview!="" && rows[0].Thumbnail!=null,"re-realize on show");
    Filter(1);window.UpdateLayout();await Within(()=>rows[1].Preview!="" && rows[0].Thumbnail==null,"filter releases images");
    Filter(0);window.UpdateLayout();await Within(()=>rows[0].Thumbnail!=null,"restore all");
    TogglePause();
    Captured(false,Encoding.UTF8.GetBytes("pause-test"));await Task.Delay(220);
    Verify(rows.Count==2,"pause");TogglePause();
    for(int i=0;i<100;i++)Captured(false,Encoding.UTF8.GetBytes("test "+i));
    await Within(()=>rows.Count==102 && rows[0].Preview!="","live list with multiple captures");
    await Task.Delay(250);
    Console.WriteLine("live "+live.Count);
    Verify(live.Count>0 && live.Count<13,"bounded realization");
    await CheckGlass();await CheckWindowSize();await CheckMotion();await CheckSearchWindow();
    feed.ScrollIntoView(rows[101]);window.UpdateLayout();
    await Within(()=>rows[101].Preview!="" && rows[0].Preview=="","scroll loads new rows and releases old");
    for(int i=0;i<100;i+=7){feed.ScrollIntoView(rows[i]);window.UpdateLayout();await Task.Delay(95);if(live.Count>12)throw new Exception("preview leak");}
    Console.WriteLine("PASS: repeated scroll, live="+live.Count);
    window.Hide();foreach(var row in rows)store.Delete(row.Entry);
  }
 }
}
