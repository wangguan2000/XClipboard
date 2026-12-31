using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace XClip
{
    internal sealed class Options
    {
        internal int Mods = 3, KeyCode = 0x56; // Ctrl + Alt + V
        internal bool WinV, AutoPaste = true, Flat;
        internal int Appearance = 2; // Light, dark, Windows app mode
        internal int Language = 0;   // Chinese, English, Japanese, Korean
        internal static readonly string Executable = Assembly.GetExecutingAssembly().Location;
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static string Command { get { return "\"" + Executable + "\" --startup"; } }
        readonly string path,stylePath;

        internal static string DataFolder()
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (String.IsNullOrEmpty(root) || root.StartsWith(@"\\") ||
                new DriveInfo(Path.GetPathRoot(root)).DriveType == DriveType.Network)
                throw new IOException("本地数据文件夹不可用。");
            string home = Path.Combine(root, "XClip");
            LocalDirectory(home);
            LocalDirectory(Path.Combine(home,"History"));
            return home;
        }
        static void LocalDirectory(string directory)
        {
            var info = Directory.CreateDirectory(directory);
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("存储目录是链接，请改用本地目录。");
        }
        internal Options(string home)
        {
            path = Path.Combine(home,"preferences.dat");
            // Keep the seven-byte preferences file usable by older portable releases.
            stylePath=Path.Combine(home,"display.style");
            try {
                var style=new FileInfo(stylePath);
                if(style.Exists && style.Length==1 && (style.Attributes & FileAttributes.ReparsePoint)==0){
                    using(var input=File.OpenRead(stylePath))Flat=input.ReadByte()==1;
                }
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
            try {
                var info = new FileInfo(path);
                if (!info.Exists || (info.Length != 5 && info.Length != 7) ||
                    (info.Attributes & FileAttributes.ReparsePoint)!=0) return;
                byte[] bytes = File.ReadAllBytes(path);
                // Read older preferences without rewriting them on startup.
                if (!(bytes.Length == 5 && bytes[0] == 1) &&
                    !(bytes.Length == 7 && bytes[0] == 2)) return;
                if (!Valid(bytes[1],bytes[2]) || bytes[3] > 1 || bytes[4] > 1) return;
                Mods = bytes[1]; KeyCode = bytes[2];
                WinV = bytes[3] == 1;
                AutoPaste = bytes[4] == 1;
                if (bytes[0] == 2) {
                    if (bytes[5] <= 2) Appearance = bytes[5];
                    if (bytes[6] <= 3) Language = bytes[6];
                }
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        internal bool SaveStyle(){
            return WriteSettings(stylePath,new byte[]{(byte)(Flat?1:0)});
        }
        internal bool Save(){
            if (!Valid(Mods,KeyCode) || Appearance < 0 || Appearance > 2 ||
                Language < 0 || Language > 3) return false;
            return WriteSettings(path,new byte[]{2,(byte)Mods,(byte)KeyCode,
                (byte)(WinV?1:0),(byte)(AutoPaste?1:0),(byte)Appearance,(byte)Language});
        }
        static bool WriteSettings(string path,byte[] data)
        {
            string stage = path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllBytes(stage,data);
                if (File.Exists(path)) File.Replace(stage,path,null); else File.Move(stage,path);
                return true;
            } catch (Exception) { try { File.Delete(stage); } catch (Exception) { } return false; }
        }

        internal static bool Valid(int mods, int vk)
        {
            return mods>0 && mods<=7 && (mods&3)!=0 &&
                ((vk>=0x30 && vk<=0x39) || (vk>=0x41 && vk<=0x5a) ||
                 (vk>=0x70 && vk<=0x7a) || vk==0x20) &&
                 !(mods==2 && (vk==0x56 || vk==0x43 || vk==0x58)); // Keep copy, cut and paste available
        }
        internal string Shortcut {
            get {
                return ((Mods & 2)!=0 ? "Ctrl + " : "") + ((Mods & 1)!=0 ? "Alt + " : "") +
                    ((Mods & 4)!=0 ? "Shift + " : "") + (KeyCode==32 ? "Space" :
                     KeyCode>=0x70 ? "F"+(KeyCode-0x6f) : ((char)KeyCode).ToString());
            }
        }
        internal static bool Startup {
            get {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key!=null && String.Equals(key.GetValue("XClip") as string,Command,StringComparison.OrdinalIgnoreCase);
            }
            set {
                if (!value && !Startup) return;
                if (value && (Executable.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(Executable)).DriveType==DriveType.Network ||
                    Command.Length >= 260)) throw new IOException("请将程序放在较短的本地路径。");
                using(var key = Registry.CurrentUser.CreateSubKey(RunKey)){
                    if(value) key.SetValue("XClip",Command,RegistryValueKind.String);
                    else key.DeleteValue("XClip",false);
                }
            }
        }
    }

    internal static class Desktop
    {
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")] internal static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern uint SendInput(uint count, [In] Input[] inputs, int size);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr insertAfter,int x,int y,int cx,int cy,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int n);
        [StructLayout(LayoutKind.Sequential)]
        internal struct Input {
            public uint type;
            public Keyboard keyboard;
            public uint pad1,pad2;
            public Input(ushort key, bool up) : this() {
                type=1; keyboard.vk=key; keyboard.flags=up ? 2u : 0;
            }
        }
        [StructLayout(LayoutKind.Sequential)]
        internal struct Keyboard {public ushort vk,scan; public uint flags,time; public IntPtr extra;}

        static readonly int ownPid=Process.GetCurrentProcess().Id;
        internal static IntPtr Target(out uint process)
        {
            process=0;
            var h=GetForegroundWindow(); if (h==IntPtr.Zero) return IntPtr.Zero;
            GetWindowThreadProcessId(h,out process);
            if (process==0 || process==ownPid) return IntPtr.Zero;
            var buf=new System.Text.StringBuilder(256);
            GetClassName(h,buf,buf.Capacity);
            switch(buf.ToString()){
                case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd": case "Progman": case "WorkerW":
                case "NotifyIconOverflowWindow": case "TopLevelWindowForOverflowXamlIsland": return IntPtr.Zero;
            }
            return h;
        }

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr handle,out NativeRect rect);
        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect { public int Left,Top,Right,Bottom; }
        internal static System.Drawing.Rectangle WindowBounds(IntPtr handle){
            NativeRect r;
            return GetWindowRect(handle,out r)?System.Drawing.Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom):System.Drawing.Rectangle.Empty;
        }
        internal static bool ApplyBounds(IntPtr handle,System.Drawing.Rectangle r){
            // Screen coordinates stay in device pixels, including on negative-origin monitors.
            return SetWindowPos(handle,IntPtr.Zero,r.X,r.Y,r.Width,r.Height,0x214);
        }
        internal static bool SameWindow(IntPtr target,uint pid)
        {
            uint current;
            return target!=IntPtr.Zero && IsWindowVisible(target) && !IsIconic(target) &&
                GetWindowThreadProcessId(target,out current)!=0 && pid==current;
        }
        static bool Held()
        {
            foreach(int vk in new int[]{0x10,0x11,0x12,0x5b,0x5c,0x56})
                if(GetAsyncKeyState(vk)<0) return true;
            return false;
        }
        internal static async Task<bool> Paste(IntPtr owner,IntPtr target,uint pid)
        {
            uint seq=GetClipboardSequenceNumber();
            if (!SameWindow(target,pid)) return false;
            for(int i=0;i<20;i++){
                await Task.Delay(28);
                if(GetClipboardOwner()!=owner || GetClipboardSequenceNumber()!=seq ||
                   GetForegroundWindow()!=target || !SameWindow(target,pid)) return false;
                if(Held()) continue;
                Input[] keys={new Input(17,false),new Input(86,false),new Input(86,true),new Input(17,true)};
                int size=Marshal.SizeOf(typeof(Input));
                uint sent=SendInput(4,keys,size);
                if(sent>0 && sent<4) SendInput(2,new Input[]{keys[2],keys[3]},size);
                return sent==4;
            }
            return false;
        }
    }
}
