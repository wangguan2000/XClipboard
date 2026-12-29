using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.ComponentModel;

namespace XClip
{
    // Standalone fixture. Neither Hotkeys.cs nor the UI are linked into this test.
    static class Options {internal static readonly string Executable=Assembly.GetExecutingAssembly().Location;}
    static class Hotkeys
    {
        internal class WinVListener
        {
            readonly EventWaitHandle pressed;
            readonly ManualResetEvent finished=new ManualResetEvent(false);
            internal WinVListener(IntPtr unused,EventWaitHandle input){pressed=input;}
            internal bool Start(){
                if(AssistTests.Mode=="failed")return false;
                pressed.Set();
                if(AssistTests.Mode=="lost")ThreadPool.QueueUserWorkItem(delegate{Thread.Sleep(400);finished.Set();});
                return true;
            }
            internal WaitHandle Finished{get{return finished;}}
            internal void Stop(){finished.Dispose();}
        }
    }
    static class AssistTests
    {
        internal static string Mode{get{return Environment.GetEnvironmentVariable("XCLIP_ASSIST_FIXTURE");}}

        internal static Process Start(ProcessStartInfo info){
            if(info.Verb!="runas" || !info.UseShellExecute || info.FileName!=Options.Executable)
                throw new Exception("unexpected helper launch");
            if(Mode=="cancelled")throw new Win32Exception(1223);
            var standard=new ProcessStartInfo(Options.Executable,info.Arguments){UseShellExecute=false,CreateNoWindow=true};
            var child=Process.Start(standard);
            if(Mode=="stop"){
                observer=Process.GetProcessById(child.Id);
                if(observer.HasExited)throw new Exception("early exit");
                if(observer.Handle==IntPtr.Zero)throw new Exception("no handle");
            }
            return child;
        }
        static void Verify(bool value,string name){
            if(!value)throw new Exception("FAILED "+name);
            Console.WriteLine("PASS "+name);
        }
        static int Main(string[] args){
            if(args.Length>0)return WinVAssist.Run(args);
            Verify(WinVAssist.Run(new[]{WinVAssist.Flag,"123","bad"})!=0,"reject malformed channel");
            Verify(WinVAssist.Run(new[]{WinVAssist.Flag,Process.GetCurrentProcess().Id.ToString(),Guid.NewGuid().ToString("N")})!=0,"reject self as parent");
            foreach(var mode in new[]{"cancelled","failed","lost","stop"}){
                Environment.SetEnvironmentVariable("XCLIP_ASSIST_FIXTURE",mode);
                string events="";
                using(var done=new ManualResetEvent(false)){
                    var helper=new WinVAssist(delegate(WinVAssist sender,WinVAssist.State state){
                        events+=state.ToString();
                        if(state==WinVAssist.State.Pressed && mode=="stop"){sender.Stop();done.Set();}
                        else if(state!=WinVAssist.State.Pressed && state!=WinVAssist.State.Ready)done.Set();
                    });
                    helper.Start();
                    if(!done.WaitOne(9000)){helper.Stop();throw new Exception("Timeout "+mode);}
                    string wanted=mode=="cancelled"?"Cancelled":mode=="failed"?"Failed":
                        mode=="lost"?"ReadyPressedLost":"ReadyPressed";
                    Verify(events==wanted,mode+" IPC events "+events);
                    if(mode=="stop"){
                        // The controller owns the process object; use a separate handle for this assertion.
                        Verify(observer.WaitForExit(3000) && observer.ExitCode==0,"orderly shutdown");
                        observer.Dispose();
                    }
                }
            }
            return 0;
        }
        static Process observer;
    }
}
