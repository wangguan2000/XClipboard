using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Drawing=System.Drawing;

namespace XClip
{
    internal sealed partial class Panel
    {
        [DllImport("user32.dll",SetLastError=true)]
        static extern IntPtr CreateIconFromResourceEx(byte[] bits,uint length,bool isIcon,
            uint version,int width,int height,uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr iconHandle);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern void SHChangeNotify(int id,uint flags,string path,IntPtr extra);

        static Drawing.Icon SmallIcon(Accent colors)
        {
            // Feed the shell an alpha-preserving PNG. Clone the native icon before
            // releasing its handle; NotifyIcon needs the clone for its whole lifetime.
            byte[] png;
            using(var stream=new MemoryStream()){
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(ThemeIcon.Render(colors,32)));
                encoder.Save(stream);
                png=stream.ToArray();
            }
            IntPtr h=CreateIconFromResourceEx(png,(uint)png.Length,true,0x30000,32,32,0);
            if(h==IntPtr.Zero)return null;
            try{
                using(var native=Drawing.Icon.FromHandle(h))return (Drawing.Icon)native.Clone();
            }finally{DestroyIcon(h);}
        }

        void ApplyBrandIcon()
        {
            try{
                var logo=ThemeIcon.Render(accent,128);
                window.Icon=logo;
                N<Image>("Logo").Source=logo;
                var next=SmallIcon(accent);
                if(next!=null){
                    var previous=icon;
                    try{
                        if(tray!=null)tray.Icon=next;
                        icon=next;
                    }catch{next.Dispose();throw;}
                    if(previous!=null)previous.Dispose();
                }
            }catch(Exception){ } // A resource failure must not interrupt clipboard capture.
            if(icon==null){
                try{icon=Drawing.Icon.ExtractAssociatedIcon(Options.Executable);}
                catch(Exception){ }
            }
            QueueIconRefresh();
        }

        // Only the registered per-user installation owns Start and desktop links.
        // Rendering the shell's 10 DPI sizes and updating links happens off the UI thread.
        DispatcherTimer iconTimer;
        Thread iconWorker;
        static bool IsInstallation()
        {
            try{
                var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs","XClip");
                if(!String.Equals(Options.Executable,Path.Combine(root,"XClip.exe"),StringComparison.OrdinalIgnoreCase))return false;
                using(var reg=Registry.CurrentUser.OpenSubKey(ShellIcons.Registration))
                    return reg!=null && String.Equals(reg.GetValue("InstallLocation") as string,root,StringComparison.OrdinalIgnoreCase);
            }catch(Exception){return false;}
        }
        void StartIconRefresh()
        {
            if(!IsInstallation())return;
            iconTimer=new DispatcherTimer(DispatcherPriority.Background,window.Dispatcher);
            iconTimer.Interval=TimeSpan.FromMilliseconds(280);
            iconTimer.Tick+=delegate{
                if(iconWorker!=null && iconWorker.IsAlive)return;
                iconTimer.Stop();
                var current=accent;
                iconWorker=new Thread(new ThreadStart(delegate{
                    try{
                        string menu=ShortcutAt(Environment.SpecialFolder.Programs);
                        string desktop=ShortcutAt(Environment.SpecialFolder.DesktopDirectory);
                        ShellIcons.Sync(Options.Executable,menu,desktop,current,delegate(string path){
                            SHChangeNotify(0x2000,0x2005,path,IntPtr.Zero); // UPDATEITEM, PATHW, FLUSHNOWAIT
                        });
                    }catch(Exception){ }
                    finally{
                        var d=Dispatcher.FromThread(Thread.CurrentThread);
                        if(d!=null && !d.HasShutdownStarted)d.InvokeShutdown();
                    }
                }));
                iconWorker.IsBackground=true;
                iconWorker.SetApartmentState(ApartmentState.STA);
                iconWorker.Start();
            };
            QueueIconRefresh();
        }
        static string ShortcutAt(Environment.SpecialFolder folder)
        {
            string dir=Environment.GetFolderPath(folder,Environment.SpecialFolderOption.DoNotVerify);
            return String.IsNullOrEmpty(dir) ? null : Path.Combine(dir,ShellIcons.AppName+".lnk");
        }
        void QueueIconRefresh()
        {
            if(iconTimer==null || exiting)return;
            iconTimer.Stop();
            iconTimer.Start();
        }
        void StopIconRefresh()
        {
            if(iconTimer!=null)iconTimer.Stop();
            if(iconWorker!=null && iconWorker.IsAlive)iconWorker.Join(350);
        }
    }
}
