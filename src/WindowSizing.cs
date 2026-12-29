using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Pixels = System.Drawing.Rectangle;
using PixelPoint = System.Drawing.Point;

namespace XClip
{
    // Only the normal size is persisted, in 96-DPI units. Never save a fullscreen
    // rectangle or a desktop position that might be invalid on the next monitor.
    internal sealed class WindowSize
    {
        internal const int MinWidth=344, MinHeight=450;
        internal const int BaseWidth=404, BaseHeight=530;
        internal const double Frame=16;
        internal int Width=BaseWidth,Height=BaseHeight;
        readonly string path;

        internal WindowSize(string home){
            path=Path.Combine(home,"panel.size");
            try{
                var f=new FileInfo(path);
                if(!f.Exists || f.Length!=9 || (f.Attributes & FileAttributes.ReparsePoint)!=0)return;
                var b=File.ReadAllBytes(path);
                if(b.Length!=9 || b[0]!=1)return;
                int w=BitConverter.ToInt32(b,1),h=BitConverter.ToInt32(b,5);
                if(w>=MinWidth && h>=MinHeight && w<=32768 && h<=32768){Width=w;Height=h;}
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
        }

        internal bool Save(int width,int height){
            width=Math.Max(MinWidth,Math.Min(32768,width));
            height=Math.Max(MinHeight,Math.Min(32768,height));
            if(Width==width && Height==height)return true;
            Width=width; Height=height;
            string temp=path+"."+Guid.NewGuid().ToString("N");
            try{
                using(var writer=new BinaryWriter(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))){
                    writer.Write((byte)1);writer.Write(width);writer.Write(height);
                }
                if(File.Exists(path))File.Replace(temp,path,null);
                else File.Move(temp,path);
                return true;
            }catch(Exception){
                try{File.Delete(temp);}catch(Exception){}
                return false;
            }
        }

        internal static double Zoom(double width,double height,bool full){
            double border=full?0:Frame*2;
            return Math.Max(.05,Math.Min((width-border)/(BaseWidth-Frame*2),
                                         (height-border)/(BaseHeight-Frame*2)));
        }
        internal static int Limit(int n,int lo,int hi){return Math.Min(Math.Max(lo,n),hi);}
        internal static int PixelsAt(double dips,double dpi){return Math.Max(1,(int)Math.Round(dips*dpi));}
        internal static Pixels Fit(Pixels area,Pixels proposed,double dpi){
            int w=Limit(proposed.Width,PixelsAt(MinWidth,dpi),area.Width);
            int h=Limit(proposed.Height,PixelsAt(MinHeight,dpi),area.Height);
            return new Pixels(Limit(proposed.Left,area.Left,area.Right-w),Limit(proposed.Top,area.Top,area.Bottom-h),w,h);
        }
        internal static Pixels Place(Pixels area,PixelPoint cursor,int width,int height,double dpi){
            var rect=Fit(area,new Pixels(area.Left,area.Top,width,height),dpi);
            int w=rect.Width,h=rect.Height;
            // Anchor a corner to the pointer. Choose each axis independently so
            // a vertical flip never centers the panel horizontally over the pointer.
            int gap=PixelsAt(8,dpi);
            int right=area.Right-cursor.X,left=cursor.X-area.Left;
            int above=cursor.Y-area.Top,below=area.Bottom-cursor.Y;
            bool openRight=right>=w+gap || right>=left;
            bool openAbove=above>=h+gap || above>=below;
            int x=openRight?cursor.X+gap:cursor.X-gap-w;
            int y=openAbove?cursor.Y-gap-h:cursor.Y+gap;
            return Fit(area,new Pixels(x,y,w,h),dpi);
        }
        internal static Pixels Stretch(Pixels area,Pixels start,string edge,int dx,int dy,double dpi){
            int w=Math.Min(area.Width,PixelsAt(MinWidth,dpi));
            int h=Math.Min(area.Height,PixelsAt(MinHeight,dpi));
            int l=start.Left,t=start.Top,r=start.Right,b=start.Bottom;
            if(edge.Contains("L"))l=Limit(l+dx,area.Left,r-w);
            if(edge.Contains("T"))t=Limit(t+dy,area.Top,b-h);
            if(edge.Contains("R"))r=Limit(r+dx,l+w,area.Right);
            if(edge.Contains("B"))b=Limit(b+dy,t+h,area.Bottom);
            return Pixels.FromLTRB(l,t,r,b);
        }
    }

    internal sealed partial class Panel
    {
        WindowSize normalSize;
        bool fullscreen,draggingSize,screenChangeQueued;
        Pixels restoreRect,resizeStart,resizeArea;
        PixelPoint dragOrigin;
        double dragDpi,restoreDpi=1;
        readonly ScaleTransform panelZoom=new ScaleTransform();
        double cardTextSize;
        string resizeEdge;
        Grid frameHost,contentArea;
        Border surface,shadow;
        double Dpi {
            get{
                var source=hwnd==IntPtr.Zero?null:HwndSource.FromHwnd(hwnd);
                return source==null || source.CompositionTarget==null?1:source.CompositionTarget.TransformToDevice.M11;
            }
        }

        void SetupSizing(string home){
            normalSize=new WindowSize(home);
            frameHost=N<Grid>("FrameHost");
            contentArea=N<Grid>("ContentArea");
            surface=N<Border>("Surface");
            shadow=N<Border>("WindowShadow");
            contentArea.LayoutTransform=panelZoom;
            frameHost.SizeChanged+=delegate(object sender,SizeChangedEventArgs e){
                ResizeContent(e.NewSize.Width,e.NewSize.Height);
            };
            MouseButtonEventHandler moveHeader=delegate(object sender,MouseButtonEventArgs e){
                if(e.ChangedButton!=MouseButton.Left || erasing || confirming)return;
                e.Handled=true;
                if(e.ClickCount==2){SwitchFullscreen();return;}
                if(fullscreen || e.LeftButton!=MouseButtonState.Pressed)return;
                try {
                    window.DragMove();
                    if(!exiting && window.IsVisible && !fullscreen)StayInBounds();
                }catch(InvalidOperationException){}
            };
            N<Grid>("Header").MouseLeftButtonDown+=moveHeader;
            N<Grid>("PictureHeader").MouseLeftButtonDown+=moveHeader;
            Click("Fullscreen",SwitchFullscreen);
            foreach(UIElement element in N<Grid>("GripLayer").Children){
                var grip=element as Thumb;
                if(grip==null)continue;
                grip.DragStarted+=BeginResize;
                grip.DragDelta+=DragResize;
                grip.DragCompleted+=EndResize;
            }
            ResizeContent(WindowSize.BaseWidth,WindowSize.BaseHeight);
        }
        // Preserve proportional scaling, but place the type size on a device
        // pixel at the current monitor DPI. Limit compensation on tiny displays.
        internal static double BodySize(double scale){
            if(scale<=0)return 16;
            double pixels=Math.Max(14,Math.Round(16*scale,MidpointRounding.AwayFromZero));
            return Math.Min(17,pixels/scale);
        }
        void ResizeContent(double w,double h){
            if(w<1 || h<1)return;
            double z=WindowSize.Zoom(w,h,fullscreen);
            if(viewing!=null)z=Math.Min(z,1);
            if(Math.Abs(panelZoom.ScaleX-z)>.00001){
                panelZoom.ScaleX=panelZoom.ScaleY=z;
            }
            double size=BodySize(z*VisualTreeHelper.GetDpi(frameHost).DpiScaleY);
            if(Math.Abs(cardTextSize-size)>.00001){
                cardTextSize=size;
                window.Resources["CardTextSize"]=size;
            }
            double r=fullscreen?0:Math.Min(32,21*z);
            shadow.CornerRadius=surface.CornerRadius=new CornerRadius(r);
            if(viewing!=null)MeasurePicture();
        }

        void UpdateFullButton(){
            var button=N<Button>("Fullscreen");
            string label=Strings.T(fullscreen?"退出全屏 (F11)":"全屏 (F11)");
            button.ToolTip=label;
            System.Windows.Automation.AutomationProperties.SetName(button,label);
            Show("ExpandIcon",!fullscreen);
            Show("RestoreIcon",fullscreen);
        }
        void SetFullChrome(bool value){
            fullscreen=value;
            surface.Margin=new Thickness(value?0:15);
            surface.BorderThickness=new Thickness(value?0:1);
            Show("WindowShadow",!value);
            Show("GripLayer",!value);
            UpdateFullButton();
            ResizeContent(frameHost.ActualWidth,frameHost.ActualHeight);
        }
        void SwitchFullscreen(){
            if(erasing || confirming || draggingSize || hwnd==IntPtr.Zero || exiting)return;
            CloseRowMenu();
            StopRecording();
            CancelBrowse(false);
            if(fullscreen){LeaveFullscreen();return;}
            var screen=Forms.Screen.FromHandle(hwnd);
            restoreRect=Desktop.WindowBounds(hwnd);
            if(restoreRect.IsEmpty)return;
            restoreDpi=Dpi;
            SetFullChrome(true);
            if(!Desktop.ApplyBounds(hwnd,screen.Bounds))SetFullChrome(false);
        }
        void LeaveFullscreen(){
            if(!fullscreen)return;
            var screen=Forms.Screen.FromRectangle(restoreRect);
            var r=restoreRect;
            double d=Dpi;
            if(Math.Abs(d-restoreDpi)>.001){
                r.Width=WindowSize.PixelsAt(r.Width/restoreDpi,d);
                r.Height=WindowSize.PixelsAt(r.Height/restoreDpi,d);
            }
            SetFullChrome(false);
            Desktop.ApplyBounds(hwnd,WindowSize.Fit(screen.WorkingArea,r,d));
        }
        void BeginResize(object sender,DragStartedEventArgs e){
            if(fullscreen || erasing || confirming || hwnd==IntPtr.Zero)return;
            CloseRowMenu();
            CancelBrowse(false);
            dragDpi=Dpi;
            resizeArea=Forms.Screen.FromHandle(hwnd).WorkingArea;
            resizeStart=WindowSize.Fit(resizeArea,Desktop.WindowBounds(hwnd),dragDpi);
            resizeEdge=(string)((Thumb)sender).Tag;
            dragOrigin=Forms.Cursor.Position;
            draggingSize=true;
        }
        void DragResize(object sender,DragDeltaEventArgs e){
            ResizeTo(Forms.Cursor.Position);
        }
        void ResizeTo(PixelPoint p){
            if(!draggingSize || fullscreen)return;
            var next=WindowSize.Stretch(resizeArea,resizeStart,resizeEdge,p.X-dragOrigin.X,p.Y-dragOrigin.Y,dragDpi);
            if(Desktop.WindowBounds(hwnd)!=next)Desktop.ApplyBounds(hwnd,next);
        }
        void EndResize(object sender,DragCompletedEventArgs e){
            if(!draggingSize)return;
            draggingSize=false;
            if(e.Canceled){Desktop.ApplyBounds(hwnd,resizeStart);return;}
            var current=Desktop.WindowBounds(hwnd);
            if(!current.IsEmpty && current!=resizeStart)RememberSize(current);
        }
        void RememberSize(Pixels r){
            if(viewing!=null)return;
            double d=Dpi;
            if(!normalSize.Save((int)Math.Round(r.Width/d),(int)Math.Round(r.Height/d)))
                Notify("未能保存窗口大小");
        }
        bool PositionPanel(PixelPoint pt,Pixels? obstacle=null){
            if(hwnd==IntPtr.Zero || fullscreen)return false;
            var area=Forms.Screen.FromPoint(pt).WorkingArea;
            double d=Dpi;
            int w=WindowSize.PixelsAt(normalSize.Width,d),h=WindowSize.PixelsAt(normalSize.Height,d);
            var r=WindowSize.Place(area,pt,w,h,d);
            if(obstacle.HasValue){
                r=ShellSearch.Beside(area,r,obstacle.Value,d);
                if(r.IsEmpty)return false;
            }
            return Desktop.ApplyBounds(hwnd,r);
        }
        void StayInBounds(){
            if(hwnd==IntPtr.Zero || draggingSize || !window.IsVisible)return;
            var screen=Forms.Screen.FromHandle(hwnd);
            var current=Desktop.WindowBounds(hwnd);
            var next=fullscreen?screen.Bounds:WindowSize.Fit(screen.WorkingArea,current,Dpi);
            if(!current.IsEmpty && next!=current)Desktop.ApplyBounds(hwnd,next);
        }
        void ScreenChanged(){
            if(screenChangeQueued || !window.IsVisible)return;
            screenChangeQueued=true;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                screenChangeQueued=false;
                if(!exiting){StayInBounds();ResizeContent(frameHost.ActualWidth,frameHost.ActualHeight);}
            }));
        }
        void ChangeSize(double factor){
            if(draggingSize || hwnd==IntPtr.Zero || erasing || confirming)return;
            if(fullscreen && factor>1)return;
            if(fullscreen)LeaveFullscreen();
            var area=Forms.Screen.FromHandle(hwnd).WorkingArea;
            var current=Desktop.WindowBounds(hwnd);
            double dpi=Dpi;
            int width=WindowSize.PixelsAt(factor==0?WindowSize.BaseWidth:current.Width*factor/dpi,dpi);
            int height=WindowSize.PixelsAt(factor==0?WindowSize.BaseHeight:current.Height*factor/dpi,dpi);
            var newSize=WindowSize.Fit(area,new Pixels(current.X+(current.Width-width)/2,
                         current.Y+(current.Height-height)/2,width,height),dpi);
            if(Desktop.ApplyBounds(hwnd,newSize)){
                if(factor==0){
                    if(!normalSize.Save(WindowSize.BaseWidth,WindowSize.BaseHeight))Notify("未能保存窗口大小");
                }
                else RememberSize(newSize);
            }
        }
        bool SizeKey(Key k){
            if(confirming || recording || erasing || draggingSize || menuRow!=null)return false;
            var mods=Keyboard.Modifiers;
            if(mods==ModifierKeys.None && k==Key.F11){ SwitchFullscreen();return true; }
            if(mods==(ModifierKeys.Control|ModifierKeys.Shift) && k==Key.OemPlus){ChangeSize(1.1);return true;}
            if(mods!=ModifierKeys.Control)return false;
            if(k==Key.OemPlus || k==Key.Add){ChangeSize(1.1);return true;}
            if(k==Key.OemMinus || k==Key.Subtract){ChangeSize(1/1.1);return true;}
            if(k==Key.D0 || k==Key.NumPad0){ChangeSize(0);return true;}
            return false;
        }
    }
}
