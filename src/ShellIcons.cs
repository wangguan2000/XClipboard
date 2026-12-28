using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;

namespace XClip
{
    internal static class ShellIcons
    {
        internal const string AppName = "X剪贴板";
        internal const string Registration = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\XClip.682C64B4-3100-4B52-8542-15BD41CD620D";
        const string Prefix = "XClip-G1-";

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        internal class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IShellLink
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, IntPtr data, uint flags);
            void GetIDList(out IntPtr result);
            void SetIDList(IntPtr value);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int length);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int length);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int command);
            void SetShowCmd(int command);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder icon, int length, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }

        static bool Same(string a,string b)
        {
            return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        }
        static bool LocalFile(string path)
        {
            if(String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
               path.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network)
                return false;
            // Never follow a redirection to a different disk or network share.
            for(string p=Path.GetDirectoryName(path);!String.IsNullOrEmpty(p);p=Path.GetDirectoryName(p))
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;
            return !File.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
        }

        static bool Matches(IShellLink link,string exe)
        {
            var target=new StringBuilder(32768);
            var desc=new StringBuilder(256);
            var args=new StringBuilder(2048);
            link.GetPath(target,target.Capacity,IntPtr.Zero,4); // SLGP_RAWPATH, no resolution
            link.GetDescription(desc,desc.Capacity);
            link.GetArguments(args,args.Capacity);
            return Same(target.ToString(),exe) && desc.ToString()==AppName && args.Length==0;
        }

        internal static bool Owned(string path,string exe)
        {
            if(!File.Exists(path))return false;
            var link=(IShellLink)new ShellLink();
            try{
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
                ((IPersistFile)link).Load(path,0);
                return Matches(link,exe);
            }catch(COMException){return false;}
            catch(IOException){return false;}
            finally{Marshal.FinalReleaseComObject(link);}
        }

        internal static void Create(string staged,string exe)
        {
            var link=(IShellLink)new ShellLink();
            try{
                link.SetPath(exe);
                link.SetDescription(AppName);
                link.SetWorkingDirectory(Path.GetDirectoryName(exe));
                link.SetIconLocation(exe,0);
                ((IPersistFile)link).Save(staged,true);
            }finally{Marshal.FinalReleaseComObject(link);}
        }

        static string Key(Accent a)
        {
            return Prefix+(a.Night?"D":"L")+a.Source.R.ToString("X2")+
                a.Source.G.ToString("X2")+a.Source.B.ToString("X2")+"-";
        }
        static string Fingerprint(byte[] data)
        {
            using(var hash=SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(data),0,12).Replace("-","");
        }
        // Treat the icon as a cache entry only when both the name and its contents match.
        static bool CacheName(string root,string path)
        {
            if(!Same(Path.GetDirectoryName(path),root))return false;
            string name=Path.GetFileName(path);
            int i=Prefix.Length;
            if(name.Length!=i+8+24+4 || !name.StartsWith(Prefix,StringComparison.Ordinal) ||
               !name.EndsWith(".ico",StringComparison.Ordinal) ||
               (name[i]!='D' && name[i]!='L') || name[i+7]!='-')return false;
            for(int n=i+1;n<i+8+24;n++)if(n!=i+7 && !Uri.IsHexDigit(name[n]))return false;
            return true;
        }
        static bool Managed(string root,string path)
        {
            if(!CacheName(root,path))return false;
            var f=new FileInfo(path);
            if(!f.Exists || (f.Attributes&FileAttributes.ReparsePoint)!=0 || f.Length<22 || f.Length>1024*1024)return false;
            return f.Name.Substring(Prefix.Length+8,24)==Fingerprint(File.ReadAllBytes(path));
        }

        static string Store(string root,Accent accent)
        {
            string key=Key(accent);
            foreach(string file in Directory.EnumerateFiles(root,key+"*.ico"))
                if(Managed(root,file))return file;
            byte[] data=ThemeIcon.FileBytes(accent);
            string dest=Path.Combine(root,key+Fingerprint(data)+".ico");
            string tmp=Path.Combine(root,"XClip-"+Guid.NewGuid().ToString("N")+".tmp");
            bool created=false;
            try{
                using(var s=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    created=true;
                    s.Write(data,0,data.Length);
                    s.Flush(true);
                }
                File.Move(tmp,dest);
                return dest;
            }finally{if(created && File.Exists(tmp))File.Delete(tmp);}
        }

        // A distinct file name prevents Explorer from returning the preceding
        // cached icon. Preserve the shortcut's placement and every other field.
        static bool Update(string path,string exe,Accent accent,ref string icon,Action<string> notify)
        {
            if(path==null || !LocalFile(path))return false;
            var file=new FileInfo(path);
            if(!file.Exists)return true;
            if(!Same(file.Name,AppName+".lnk"))return false;
            var link=(IShellLink)new ShellLink();
            try{
                var persist=(IPersistFile)link;
                persist.Load(path,0);
                var old=new StringBuilder(32768);
                int index;
                link.GetIconLocation(old,old.Capacity,out index);
                string previous=old.ToString(),root=Path.GetDirectoryName(exe);
                bool generated=CacheName(root,previous);
                if(!Matches(link,exe) || index!=0)return !generated;
                if(!Same(previous,exe) && !generated)return true; // A user-selected icon.
                if(generated && File.Exists(previous) && !Managed(root,previous))return true;
                bool missing=generated && !File.Exists(previous);
                if(icon==null)icon=Store(root,accent);
                if(Same(previous,icon)){
                    if(missing && notify!=null)notify(path);
                    return true;
                }
                link.SetIconLocation(icon,0);
                string staged=Path.Combine(file.DirectoryName,"XClip-"+Guid.NewGuid().ToString("N")+".tmp");
                try{
                    persist.Save(staged,false);
                    var current=new FileInfo(path);
                    if(!current.Exists || current.LastWriteTimeUtc!=file.LastWriteTimeUtc || current.Length!=file.Length ||
                       (current.Attributes&FileAttributes.ReparsePoint)!=0)return false;
                    File.Replace(staged,path,null);
                }finally{if(File.Exists(staged))File.Delete(staged);}
                if(notify!=null)notify(path);
                return true;
            }finally{Marshal.FinalReleaseComObject(link);}
        }

        internal static void Sync(string exe,string menu,string desktop,Accent accent,Action<string> notify)
        {
            // Missing, locked or customized shortcuts must never prevent startup.
            string icon=null;
            bool complete=true;
            try{if(!LocalFile(exe) || !File.Exists(exe))return;}catch(Exception){return;}
            foreach(string path in new[]{menu,desktop}){
                try{if(!Update(path,exe,accent,ref icon,notify))complete=false;}
                catch(Exception){complete=false;}
            }
            if(complete)Clean(Path.GetDirectoryName(exe),icon);
        }

        internal static void Clean(string root,string keep)
        {
            try{
                if(!LocalFile(Path.Combine(root,"XClip.exe")))return;
                foreach(string path in Directory.EnumerateFiles(root,Prefix+"*.ico"))
                    if(!Same(path,keep) && Managed(root,path))File.Delete(path);
            }catch(Exception){ } // Leave busy or modified files alone.
        }
    }
}
