using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Pixels=System.Drawing.Rectangle;

namespace XClip {
    internal sealed partial class Panel {
        ClipRow viewing,clickCandidate;
        readonly DispatcherTimer clickDelay=new DispatcherTimer(DispatcherPriority.Background);
        uint clickVersion;
        Func<uint> clipboardVersion=Desktop.GetClipboardSequenceNumber;
        readonly SemaphoreSlim pictureSlot=new SemaphoreSlim(1,1);
        volatile int pictureTicket;
        Canvas pictureStage;
        Image original;
        PictureViewport picture;
        Point dragFrom;
        Pixels previousPanel,previousRestore;
        double previousDpi;
        bool previousFull;

        void InitializeViewer(){
            pictureStage=N<Canvas>("PictureStage");
            original=N<Image>("PictureOriginal");
            window.PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e){
                if(clickCandidate!=null && (e.ChangedButton!=MouseButton.Left || e.ClickCount!=2 ||
                        Resolve(e.OriginalSource)!=clickCandidate))CancelImageClick();
            };
            window.PreviewMouseWheel+=delegate{CancelImageClick();};
            clickDelay.Tick+=delegate{FinishImageClick();};
            pictureStage.SizeChanged+=delegate{MeasurePicture();};
            pictureStage.MouseWheel+=delegate(object sender,MouseWheelEventArgs e){
                e.Handled=true;
                if(picture==null)return;
                picture.Wheel(e.Delta,e.GetPosition(pictureStage));DrawPicture();
            };
            pictureStage.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                if(picture==null)return;
                e.Handled=true;pictureStage.Focus();
                var pos=e.GetPosition(pictureStage);
                if(e.ClickCount==2){
                    if(picture.Fitted)picture.ZoomTo(Math.Abs(picture.Zoom-1)<.01?2:1,pos);
                    else picture.Fit();
                    DrawPicture();return;
                }
                if(picture.CanPan){
                    dragFrom=pos;
                    if(pictureStage.CaptureMouse())pictureStage.Cursor=Cursors.SizeAll;
                }
            };
            pictureStage.MouseMove+=delegate(object sender,MouseEventArgs e){
                if(!pictureStage.IsMouseCaptured || picture==null)return;
                if(e.LeftButton!=MouseButtonState.Pressed){pictureStage.ReleaseMouseCapture();return;}
                Point p=e.GetPosition(pictureStage);
                picture.Pan(p-dragFrom);dragFrom=p;DrawPicture();
            };
            pictureStage.MouseLeftButtonUp+=delegate{
                if(pictureStage.IsMouseCaptured)pictureStage.ReleaseMouseCapture();
            };
            pictureStage.LostMouseCapture+=delegate{DrawPicture();};
            Click("PictureBack",ClosePicture);
            Click("PictureFull",SwitchFullscreen);
            Click("PictureCopy",delegate{Choose(viewing,true,N<Button>("PictureCopy"));});
            Click("PictureMinus",delegate{ZoomPicture(-120);});
            Click("PicturePlus",delegate{ZoomPicture(120);});
            Click("PictureFit",delegate{if(picture!=null){picture.Fit();DrawPicture();}});
            Click("PicturePercent",ActualPixels);
        }

        void CancelImageClick(){
            clickDelay.Stop();clickCandidate=null;
        }
        bool StartImageDoubleClick(ClipRow row,int clicks){
            bool preview=clicks==2 && row!=null && row==clickCandidate && !cleaning;
            CancelImageClick();
            if(preview)OpenPicture(row);
            return preview;
        }
        void DelayImageClick(ClipRow row){
            CancelImageClick();
            clickCandidate=row;
            clickVersion=clipboardVersion();
            clickDelay.Interval=TimeSpan.FromMilliseconds(Forms.SystemInformation.DoubleClickTime);
            clickDelay.Start();
        }
        void FinishImageClick(){
            var row=clickCandidate;
            CancelImageClick();
            if(row==null || row.Removed || (!window.IsActive && !ShellFocused) || exiting || hiding || settings || cleaning ||
                confirming || erasing || menuRow!=null || viewing!=null || !filtered.Contains(row))return;
            if(clickVersion!=clipboardVersion()){Notify("剪贴板已变化，未覆盖新内容");return;}
            Choose(row,false);
        }

        static Pixels PreviewBounds(Pixels screen,Pixels before,double dpi){
            int w=Math.Max(before.Width,Math.Min(WindowSize.PixelsAt(880,dpi),(int)(screen.Width*.90)));
            int h=Math.Max(before.Height,Math.Min(WindowSize.PixelsAt(650,dpi),(int)(screen.Height*.92)));
            return WindowSize.Fit(screen,new Pixels(before.X+(before.Width-w)/2,before.Y+(before.Height-h)/2,w,h),dpi);
        }
        void ShowPictureFrame(ClipRow row){
            if(besideShell){TakeFocus();window.Activate();}
            previousFull=fullscreen;previousRestore=restoreRect;previousDpi=restoreDpi;
            previousPanel=hwnd==IntPtr.Zero?Pixels.Empty:Desktop.WindowBounds(hwnd);
            viewing=row;
            N<Border>("Toast").Margin=new Thickness(10,0,10,101);
            Show("History",false);Show("Header",false);Show("PictureView",true);
            Show("PictureLoading",true);
            N<StackPanel>("PictureTools").IsEnabled=false;
            N<Button>("PictureCopy").IsEnabled=false;
            Set("PictureDimensions",row.Dimensions);
            N<Button>("PicturePercent").Content="—";
            ResizeContent(frameHost.ActualWidth,frameHost.ActualHeight);
            if(!previousFull && !previousPanel.IsEmpty){
                var screen=Forms.Screen.FromHandle(hwnd).WorkingArea;
                Desktop.ApplyBounds(hwnd,PreviewBounds(screen,previousPanel,Dpi));
            }
            if(window.IsActive)pictureStage.Focus();
        }
        BitmapSource ReadOriginal(ClipEntry entry,int ticket){
            pictureSlot.Wait();
            try{
                if(ticket!=pictureTicket)return null;
                byte[] data=store.Read(entry);
                try{
                    if(ticket!=pictureTicket)return null;
                    var pixels=ClipboardCodec.Decode(data);
                    if(!pixels.IsFrozen)pixels.Freeze();
                    return pixels;
                }finally{Array.Clear(data,0,data.Length);}
            }finally{pictureSlot.Release();}
        }
        async void OpenPicture(ClipRow row){
            if(row==null || row.Removed || !row.IsImage || viewing!=null || exiting || erasing ||
                draggingSize || confirming || cleaning || settings || copying)return;
            CancelImageClick();CancelBrowse(false);CloseRowMenu();Dismiss();pressed=null;
            int ticket=++pictureTicket;
            ShowPictureFrame(row);
            try{
                var source=await Task.Run(()=>ReadOriginal(row.Entry,ticket));
                if(ticket!=pictureTicket || row!=viewing || exiting || source==null)return;
                original.Width=source.PixelWidth;original.Height=source.PixelHeight;
                original.Source=source;
                Set("PictureDimensions",source.PixelWidth+" × "+source.PixelHeight);
                picture=new PictureViewport(source.PixelWidth,source.PixelHeight);
                Show("PictureLoading",false);
                N<StackPanel>("PictureTools").IsEnabled=true;
                N<Button>("PictureCopy").IsEnabled=true;
                MeasurePicture();
            }catch(Exception){
                if(ticket!=pictureTicket || exiting)return;
                ClosePicture();Notify("无法打开原图，请检查本地文件");
            }
        }
        void ClosePicture(){
            if(viewing==null)return;
            ++pictureTicket;
            ClipRow last=viewing;
            viewing=null;
            picture=null;
            if(pictureStage.IsMouseCaptured)pictureStage.ReleaseMouseCapture();
            original.Source=null;
            original.RenderTransform=Transform.Identity;
            pictureStage.Cursor=Cursors.Arrow;
            if(exiting)return;
            Dismiss();
            N<Border>("Toast").Margin=new Thickness(10,0,10,57);
            Show("PictureView",false);
            Show("Header",true);Show("History",true);
            restoreRect=previousRestore;restoreDpi=previousDpi;
            if(previousFull!=fullscreen)SetFullChrome(previousFull);
            if(!previousPanel.IsEmpty && hwnd!=IntPtr.Zero){
                var screen=Forms.Screen.FromRectangle(previousPanel);
                Desktop.ApplyBounds(hwnd,previousFull?screen.Bounds:
                    WindowSize.Fit(screen.WorkingArea,previousPanel,Dpi));
            }
            ResizeContent(frameHost.ActualWidth,frameHost.ActualHeight);
            if(!hiding && !last.Removed && filtered.Contains(last)){
                feed.SelectedItem=last;feed.ScrollIntoView(last);
                if(window.IsActive)feed.Focus();
            }
        }
        void MeasurePicture(){
            if(picture==null || pictureStage.ActualWidth<1 || pictureStage.ActualHeight<1)return;
            picture.Resize(pictureStage.ActualWidth,pictureStage.ActualHeight,Dpi*panelZoom.ScaleX);
            DrawPicture();
        }
        void DrawPicture(){
            if(picture==null)return;
            var matrix=picture.Transform;
            double device=Dpi*panelZoom.ScaleX;
            if(Math.Abs(picture.Zoom-1)<.00001){
                matrix.OffsetX=Math.Round(matrix.OffsetX*device)/device;
                matrix.OffsetY=Math.Round(matrix.OffsetY*device)/device;
            }
            original.RenderTransform=new MatrixTransform(matrix);
            RenderOptions.SetBitmapScalingMode(original,picture.Zoom>=3?BitmapScalingMode.NearestNeighbor:BitmapScalingMode.HighQuality);
            if(!pictureStage.IsMouseCaptured)pictureStage.Cursor=picture.CanPan?Cursors.Hand:Cursors.Arrow;
            N<Button>("PicturePercent").Content=(picture.Zoom*100).ToString(picture.Zoom<.1?"0.##":"0")+"%";
            N<Button>("PictureMinus").IsEnabled=picture.Zoom>picture.Minimum+.000001;
            N<Button>("PicturePlus").IsEnabled=picture.Zoom<16;
        }
        void ActualPixels(){
            if(picture!=null){picture.ZoomTo(1,picture.Center);DrawPicture();}
        }
        void ZoomPicture(int delta){
            if(picture!=null){picture.Wheel(delta,picture.Center);DrawPicture();}
        }
        void PictureKey(Key key,KeyEventArgs e){
            if(key==Key.Tab || key==Key.Space || key==Key.Enter || key==Key.F4 && Keyboard.Modifiers==ModifierKeys.Alt)return;
            e.Handled=true;
            if(key==Key.Escape || key==Key.Back){if(!e.IsRepeat)ClosePicture();return;}
            if(key==Key.F11){if(!e.IsRepeat)SwitchFullscreen();return;}
            if(picture==null)return;
            if(key==Key.C && Keyboard.Modifiers==ModifierKeys.Control){if(!e.IsRepeat)Choose(viewing,true,N<Button>("PictureCopy"));return;}
            if(key==Key.OemPlus || key==Key.Add)ZoomPicture(120);
            else if(key==Key.OemMinus || key==Key.Subtract)ZoomPicture(-120);
            else if(key==Key.D0 || key==Key.NumPad0){picture.Fit();DrawPicture();}
            else if(key==Key.D1 || key==Key.NumPad1)ActualPixels();
            else if(key==Key.Up || key==Key.Down || key==Key.Left || key==Key.Right){
                picture.Pan(new Vector(key==Key.Left?44:key==Key.Right?-44:0,key==Key.Up?44:key==Key.Down?-44:0));
                DrawPicture();
            }
        }
    }
}
