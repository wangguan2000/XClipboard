using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using Microsoft.Win32;
using XClipSetup;

namespace XClipSetup
{
    // In-memory stand-ins. This test assembly must never touch HKCU or shell folders.
    static class MemoryRegistry
    {
        internal static MemoryRegistryKey CurrentUser = new MemoryRegistryKey();
    }
    sealed class MemoryRegistryKey : IDisposable
    {
        internal Dictionary<string, MemoryRegistryKey> keys = new Dictionary<string,MemoryRegistryKey>();
        readonly Dictionary<string,object> values = new Dictionary<string,object>();
        public int ValueCount {get {return values.Count;}}
        public MemoryRegistryKey OpenSubKey(string name, bool write=false) { return keys.ContainsKey(name) ? keys[name] : null; }
        public MemoryRegistryKey CreateSubKey(string name)
        {
            if (!keys.ContainsKey(name)) keys.Add(name,new MemoryRegistryKey());
            return keys[name];
        }
        public object GetValue(string key,object fallback=null, RegistryValueOptions flags=RegistryValueOptions.None) {return values.ContainsKey(key) ? values[key] : fallback;}
        public void SetValue(string key,object value){values[key]=value;}
        public void DeleteValue(string key,bool required){values.Remove(key);}
        public void DeleteSubKey(string key,bool required){keys.Remove(key);}
        public void Dispose() {}
    }
    static class LocalFolders
    {
        internal static readonly string Sandbox = Path.GetFullPath("isolated-" + Guid.NewGuid().ToString("N"));
        public static string GetFolderPath(Environment.SpecialFolder name, Environment.SpecialFolderOption ignored)
        {
            switch(name)
            {
                case Environment.SpecialFolder.LocalApplicationData: return Path.Combine(Sandbox,"Local");
                case Environment.SpecialFolder.Programs: return Path.Combine(Sandbox,"Programs links");
                case Environment.SpecialFolder.DesktopDirectory: return Path.Combine(Sandbox,"Desktop links");
                default: throw new InvalidOperationException();
            }
        }
    }
}

static class Simulation
{
    const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;
    static void Assign(string name, string value) { typeof(Setup).GetField(name, Flags).SetValue(null, value); }
    static string Constant(string name) { return (string)typeof(Setup).GetField(name, Flags).GetRawConstantValue(); }
    static readonly Dictionary<string,int> notices = new Dictionary<string,int>();
    static void Notice(int change, uint flags, string path, IntPtr extra)
    {
        bool installed = MemoryRegistry.CurrentUser.OpenSubKey(Constant("RegPath")) != null;
        if (flags != 0x1005 || extra != IntPtr.Zero || Path.GetFileName(path) != "X剪贴板.lnk" ||
            !path.StartsWith(LocalFolders.Sandbox+Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            installed != (change != 4) || File.Exists(path) != installed)
            throw new Exception("Unexpected or premature shell notification");
        notices.Add(path,change);
    }
    static void Apply(bool remove,bool desktop)
    {
        notices.Clear();
        Setup.Apply(remove,desktop,Notice);
    }
    static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }
    [STAThread]
    static int Main(string[] previousBuilds)
    {
        try
        {
            var user = MemoryRegistry.CurrentUser;
            string local = Path.Combine(LocalFolders.Sandbox, "Local");
            string root = Path.Combine(local, "Programs", "XClip");
            string file = Path.Combine(root,"XClip.exe");
            string uninstall = Path.Combine(root,"Uninstall.exe");
            string desk = Path.Combine(LocalFolders.Sandbox, "Desktop links", "X剪贴板.lnk");
            string menu = Path.Combine(LocalFolders.Sandbox, "Programs links", "X剪贴板.lnk");
            string data = Path.Combine(local,"XClip");
            Directory.CreateDirectory(data);
            var history = Path.Combine(data, "history.bin");
            File.WriteAllText(history,"synthetic");
            Assign("Root", root);
            Assign("AppFile", file);
            Assign("Uninstaller",uninstall);
            Assign("UserData", data);
            string key = Constant("RegPath");
            string startup = Constant("Startup");
            string mutex = Constant("AppMutex");
            Check(mutex.Contains("TestOnly"),"isolated mutex");
            using (new Mutex(false,mutex))
            {
                bool rejected=false;
                try { Apply(false,true); }
                catch(InvalidOperationException) {rejected=true;}
                Check(rejected && !Directory.Exists(root) && notices.Count==0,"busy check");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(desk));
            File.WriteAllText(desk,"foreign");
            bool conflict=false;
            try { Apply(false,true); }
            catch(IOException) { conflict=true; }
            Check(conflict && File.ReadAllText(desk)=="foreign" && !File.Exists(menu) && !File.Exists(file) &&
                !File.Exists(uninstall) && notices.Count==0,"conflicting shortcut rolls back without shell notifications");
            File.Delete(desk);
            Apply(false,true);
            Check(notices.Count==2 && notices[menu]==2 && notices[desk]==2,
                "first install announces both final shortcut names");
            byte[] desktopLink=File.ReadAllBytes(desk);
            Apply(false,true);
            Check(notices.Count==2 && notices[menu]==0x2000 && notices[desk]==0x2000 &&
                Convert.ToBase64String(File.ReadAllBytes(desk))==Convert.ToBase64String(desktopLink),
                "repair refreshes existing shortcuts without recreating the desktop item");
            ShortcutTests.Run(file,menu,desk);
            Apply(false,false);
            Check(notices.Count==1 && notices[menu]==0x2000 && File.Exists(desk),
                "unchecked upgrade leaves existing desktop shortcut alone");
            Apply(true,false);
            Check(notices.Count==2 && notices[menu]==4 && notices[desk]==4 && !File.Exists(desk),
                "uninstall announces only removed shortcuts");
            Check(!Directory.Exists(root) || Directory.GetFiles(root,"XClip-G1-*.ico").Length==0,
                "uninstall removes the generated icon cache");
            Apply(false,false);
            Check(File.Exists(file) && File.Exists(uninstall) && File.Exists(menu) && !File.Exists(desk),"install without desktop");
            Check(notices.Count==1 && notices[menu]==2,"unchecked install announces only the Start menu item");
            Check((string)user.OpenSubKey(key).GetValue("UninstallString") == "\"" + uninstall + "\" --uninstall","uninstall command");
            Apply(false,true);
            Check(File.Exists(desk) && notices.Count==2 && notices[menu]==0x2000 && notices[desk]==2,
                "upgrade creates and announces a previously absent desktop shortcut");
            var registration=user.OpenSubKey(key);
            Check((string)registration.GetValue("DisplayVersion")=="1.5.2","display version");
            // Optional fixture paths point to earlier exported binaries. They are
            // copied to the isolated installation and never executed.
            foreach(string dir in previousBuilds){
                File.Copy(Path.Combine(dir,"X剪贴板-免安装版.exe"),file,true);
                File.Copy(Path.Combine(dir,"X剪贴板-安装包.exe"),uninstall,true);
                using(var sha=System.Security.Cryptography.SHA256.Create()){
                    registration.SetValue("AppHash",Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(file))));
                    registration.SetValue("SetupHash",Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(uninstall))));
                }
                string version=AssemblyName.GetAssemblyName(file).Version.ToString();
                registration.SetValue("DisplayVersion",version);
                Apply(false,true);
                registration=user.OpenSubKey(key);
                Check(AssemblyName.GetAssemblyName(file).Version==new Version(1,4,3,0) &&
                    (string)registration.GetValue("DisplayVersion")=="1.5.2" && File.ReadAllText(history)=="synthetic",
                    "isolated upgrade from "+version);
            }
            var run = user.CreateSubKey(startup);
            const string portable = "\"C:\\Portable\\XClip.exe\" --startup";
            run.SetValue("XClip", portable);
            var other = Path.Combine(root,"unrelated.txt");
            File.WriteAllText(other,"keep");
            var previous = File.ReadAllBytes(file);
            File.AppendAllText(file,"modified");
            bool blocked=false;
            try { Apply(true,false); }
            catch(IOException) {blocked=true;}
            Check(blocked && notices.Count==0 && File.Exists(file) && File.Exists(uninstall) && File.Exists(menu) && File.Exists(desk),"reject modified target");
            File.WriteAllBytes(file,previous);
            Apply(true,false);
            Check(File.Exists(other) && File.ReadAllText(history)=="synthetic" && !File.Exists(file) && !File.Exists(uninstall) && !File.Exists(menu) && !File.Exists(desk),"uninstall keeps unrelated files and history");
            Check(user.OpenSubKey(key)==null && (string)run.GetValue("XClip")==portable,"remove only installed entry");
            Apply(false,false);
            run.SetValue("XClip","\""+file+"\" --startup");
            Apply(true,false);
            Check(run.GetValue("XClip")==null,"removed installed startup");
            Check(notices.Count==1 && notices[menu]==4,"no notification for absent desktop link on removal");
            return 0;
        }
        catch(Exception e) {Console.WriteLine(e); return 1;}
    }
}
