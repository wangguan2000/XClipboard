using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace XClip
{
    // Only an explicit click can start this session. No clipboard data, keystrokes,
    // window handles or commands cross the boundary: three single-purpose events.
    internal sealed class WinVAssist
    {
        internal const string Flag="--winv-assist";
        internal enum State { Ready, Pressed, Cancelled, Failed, Lost }
        readonly Action<WinVAssist,State> report;
        readonly object gate=new object();
        bool cancelled;
        EventWaitHandle stopping;
        internal WinVAssist(Action<WinVAssist,State> notify){report=notify;}
        internal static bool Elevated {
            get{
                using(var identity=WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }
        static string Channel(Guid id){return @"Local\XClip.WinV."+id.ToString("N")+".";}
        sealed class ExitSignal : WaitHandle
        {
            internal ExitSignal(Process p){SafeWaitHandle=new SafeWaitHandle(p.Handle,false);}
        }
        static EventWaitHandle Create(string name,EventResetMode mode){
            bool created;
            var evt=new EventWaitHandle(false,mode,name,out created);
            if(!created){evt.Dispose();throw new InvalidOperationException();}
            return evt;
        }
        internal void Start(){
            var thread=new Thread(Connect){IsBackground=true,Name="XClip Win+V assist"};
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }
        internal void Stop(){
            lock(gate){cancelled=true;if(stopping!=null)stopping.Set();}
        }
        void Connect(){
            State result=State.Failed;
            try{
                var id=Guid.NewGuid();
                var prefix=Channel(id);
                using(var stop=Create(prefix+"stop",EventResetMode.ManualReset))
                using(var ready=Create(prefix+"ready",EventResetMode.ManualReset))
                using(var press=Create(prefix+"press",EventResetMode.AutoReset))
                using(var self=Process.GetCurrentProcess()){
                    lock(gate){if(cancelled)return;stopping=stop;}
                    try{
                        var exe=Options.Executable;
                        if(exe.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(exe)).DriveType==DriveType.Network)
                            throw new InvalidOperationException();
                        var info=new ProcessStartInfo(exe,Flag+" "+self.Id+" "+id.ToString("N")){
                            UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory};
                        using(var child=Process.Start(info))
                        using(var ended=new ExitSignal(child)){
                            if(WaitHandle.WaitAny(new WaitHandle[]{stop,ended,ready},6000)==2){
                                result=State.Lost;
                                report(this,State.Ready);
                                WaitHandle[] signals={stop,ended,press};
                                while(WaitHandle.WaitAny(signals)==2)report(this,State.Pressed);
                            }
                        }
                    }finally{
                        lock(gate){stop.Set();stopping=null;}
                    }
                }
            }catch(Win32Exception ex){if(ex.NativeErrorCode==1223)result=State.Cancelled;}
            catch(Exception){/* No handoff on a launch or IPC error. */}
            lock(gate){if(cancelled)return;}
            report(this,result);
        }

        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        static bool SameUser(Process parent){
            IntPtr token;
            if(!OpenProcessToken(parent.Handle,8,out token))return false; // TOKEN_QUERY
            try{
                using(var owner=new WindowsIdentity(token))
                using(var self=WindowsIdentity.GetCurrent())return self.User==owner.User;
            }finally{CloseHandle(token);}
        }
        // Enter before the single-instance mutex, data directory, tray or clipboard are initialized.
        internal static int Run(string[] args){
            try{
                Guid id;int pid;
                if(args.Length!=3 || args[0]!=Flag || !int.TryParse(args[1],out pid) || pid<=0 ||
                   !Guid.TryParseExact(args[2],"N",out id) || id==Guid.Empty || !Elevated)return 1;
                using(var self=Process.GetCurrentProcess())
                using(var parent=Process.GetProcessById(pid)){
                    if(pid==self.Id || parent.SessionId!=self.SessionId || !SameUser(parent) ||
                       !String.Equals(parent.MainModule.FileName,Options.Executable,StringComparison.OrdinalIgnoreCase))return 1;
                    var prefix=Channel(id);
                    using(var ended=new ExitSignal(parent))
                    using(var stop=EventWaitHandle.OpenExisting(prefix+"stop",EventWaitHandleRights.Synchronize))
                    using(var ready=EventWaitHandle.OpenExisting(prefix+"ready",EventWaitHandleRights.Modify))
                    using(var press=EventWaitHandle.OpenExisting(prefix+"press",EventWaitHandleRights.Modify)){
                        if(stop.WaitOne(0) || ended.WaitOne(0))return 1;
                        var listener=new Hotkeys.WinVListener(IntPtr.Zero,press);
                        try{
                            if(!listener.Start())return 2;
                            ready.Set();
                            WaitHandle.WaitAny(new WaitHandle[]{stop,ended,listener.Finished});
                        }finally{listener.Stop();}
                    }
                }
                return 0;
            }catch(Exception){return 1;}
        }
    }
}
