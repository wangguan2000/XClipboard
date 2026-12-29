using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using Pixels=System.Drawing.Rectangle;

namespace XClip
{
    internal static class ShellSearch
    {
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights,bool inherit,uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr proc,uint flags,StringBuilder buffer,ref int length);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);

        internal static bool IsHost(string path){
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"SystemApps")+@"\";
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))return false;
            switch(Path.GetFileName(path).ToLowerInvariant()){
                case "startmenuexperiencehost.exe":case "searchhost.exe":case "searchapp.exe":case "searchui.exe":return true;
                default:return false;
            }
        }
        internal static bool Matches(IntPtr handle,uint pid){
            if(!Desktop.SameWindow(handle,pid))return false;
            IntPtr process=OpenProcess(0x1000,false,pid); // QUERY_LIMITED_INFORMATION
            if(process==IntPtr.Zero)return false;
            try{
                int n=1024;
                var path=new StringBuilder(n);
                return QueryFullProcessImageName(process,0,path,ref n) && IsHost(path.ToString());
            }finally{CloseHandle(process);}
        }
        internal static void Raise(IntPtr handle){
            SetWindowPos(handle,new IntPtr(-1),0,0,0,0,0x213); // TOPMOST, no move/resize/activation or owner change
        }

        // The shell can be above ordinary topmost windows. Prefer unused space.
        // An exceptionally narrow lane can use a temporary compact view without
        // changing the user's normal size or minimum manual resize dimensions.
        internal static Pixels Beside(Pixels area,Pixels preferred,Pixels host,double dpi){
            if(host.Width<=0 || host.Height<=0)return Pixels.Empty;
            host.Inflate(WindowSize.PixelsAt(6,dpi),WindowSize.PixelsAt(6,dpi));
            if(!host.IntersectsWith(preferred))return preferred;
            Pixels best=Pixels.Empty;
            double score=double.MinValue;
            foreach(var lane in new[]{
                Pixels.FromLTRB(host.Right,area.Top,area.Right,area.Bottom),
                Pixels.FromLTRB(area.Left,area.Top,host.Left,area.Bottom),
                Pixels.FromLTRB(area.Left,area.Top,area.Right,host.Top),
                Pixels.FromLTRB(area.Left,host.Bottom,area.Right,area.Bottom)}){
                int w=Math.Min(lane.Width,preferred.Width),h=Math.Min(lane.Height,preferred.Height);
                if(w<WindowSize.PixelsAt(256,dpi) || h<WindowSize.PixelsAt(340,dpi))continue;
                var r=new Pixels(WindowSize.Limit(preferred.Left,lane.Left,lane.Right-w),
                                 WindowSize.Limit(preferred.Top,lane.Top,lane.Bottom-h),w,h);
                double value=(double)w*h-(Math.Abs(r.Left-preferred.Left)+Math.Abs(r.Top-preferred.Top))*.01;
                if(value>score){best=r;score=value;}
            }
            return best;
        }
    }

    internal sealed partial class Panel
    {
        readonly DispatcherTimer shellWatch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
        bool besideShell;
        bool ShellFocused {
            get{return besideShell && Desktop.GetForegroundWindow()==target && Desktop.SameWindow(target,targetPid);}
        }
        void WatchShell(){
            shellWatch.Tick+=delegate {
                if(!besideShell || exiting || !window.IsVisible){StopShell();return;}
                if(window.IsActive){TakeFocus();return;}
                if(!ShellFocused){Hide();return;}
                var bounds=Desktop.WindowBounds(target);
                if(bounds.IntersectsWith(Desktop.WindowBounds(hwnd)) && !draggingSize){
                    if(!PositionPanel(System.Windows.Forms.Cursor.Position,bounds))ActivateInstead();
                }
            };
            window.PreviewGotKeyboardFocus+=delegate(object sender,System.Windows.Input.KeyboardFocusChangedEventArgs e){
                if(besideShell)e.Handled=true;
            };
            window.PreviewMouseDown+=delegate {
                if(besideShell && (N<System.Windows.Controls.Border>("SearchBar").IsMouseOver || N<System.Windows.Controls.Grid>("Header").IsMouseOver ||
                    N<System.Windows.Controls.Grid>("GripLayer").IsMouseOver || N<System.Windows.Controls.Button>("Clean").IsMouseOver)){
                    TakeFocus();
                    window.Activate();
                }
            };
        }
        void StopShell(){
            shellWatch.Stop();
            besideShell=false;
        }
        void TakeFocus(){
            StopShell();
            target=IntPtr.Zero; // The shell can disappear on activation. Never restore an unrelated input target.
        }
        void ActivateInstead(){
            IntPtr original=target;
            uint pid=targetPid;
            int ticket=epoch;
            TakeFocus();
            if(!window.IsActive && Desktop.GetForegroundWindow()!=original)return;
            ShellSearch.Raise(hwnd);
            window.Activate();
            Desktop.SetForegroundWindow(hwnd);
            RetryShellActivation(original,pid,ticket);
        }
        async void RetryShellActivation(IntPtr original,uint pid,int ticket){
            await System.Threading.Tasks.Task.Delay(160);
            if(exiting || ticket!=epoch || !window.IsVisible || window.IsActive ||
               Desktop.GetForegroundWindow()!=original || !Desktop.SameWindow(original,pid))return;
            ShellSearch.Raise(hwnd);
            window.Activate();
            Desktop.SetForegroundWindow(hwnd);
        }
    }
}
