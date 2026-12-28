using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Threading;
using System.Windows.Media.Imaging;
using XClip;

static class ShortcutTests
{
    static void Check(bool value,string label)
    {
        if(!value)throw new Exception(label);
        Console.WriteLine("PASS "+label);
    }

    static string IconPath(string path,string custom=null)
    {
        var link=(ShellIcons.IShellLink)new ShellIcons.ShellLink();
        try{
            var persist=(IPersistFile)link;
            persist.Load(path,0);
            if(custom!=null){
                link.SetIconLocation(custom,0);
                persist.Save(path,true);
            }
            var buf=new System.Text.StringBuilder(32768);
            int index;
            link.GetIconLocation(buf,buf.Capacity,out index);
            if(index!=0)throw new Exception("unexpected icon index");
            return buf.ToString();
        }finally{Marshal.FinalReleaseComObject(link);}
    }

    static int Count(string root){return Directory.GetFiles(root,"XClip-G1-*.ico").Length;}
    internal static void Run(string exe,string menu,string desk)
    {
        string root=Path.GetDirectoryName(exe);
        string first=IconPath(menu);
        Check(first==IconPath(desk) && File.Exists(first) && Path.GetDirectoryName(first)==root &&
              Path.GetExtension(first)==".ico" && Count(root)==1,"fresh install shares one themed icon between Start and desktop");
        using(var f=File.OpenRead(first)){
            var decoder=new IconBitmapDecoder(f,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            int[] sizes={16,20,24,32,40,48,64,96,128,256};
            bool valid=decoder.Frames.Count==sizes.Length;
            for(int i=0;valid && i<sizes.Length;i++)
                valid=decoder.Frames[i].PixelHeight==sizes[i] && decoder.Frames[i].PixelWidth==sizes[i];
            Check(valid,"Windows decodes all 10 embedded DPI variants");
        }

        var notices=new List<string>();
        var violet=new Accent(Accent.Rgb(0x924BC9),true);
        var teal=new Accent(Accent.Rgb(0x00AA87),false);
        if(first.Contains("D924BC9"))violet=new Accent(Accent.Rgb(0x883399),true);
        Exception problem=null;
        var thread=new Thread(new ThreadStart(delegate{
            try{ShellIcons.Sync(exe,menu,desk,violet,notices.Add);}
            catch(Exception e){problem=e;}
        }));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if(!thread.Join(15000))throw new Exception("slow shell refresh");
        if(problem!=null)throw problem;
        string second=IconPath(desk);
        Check(second==IconPath(menu) && File.Exists(second) && second!=first && !File.Exists(first) &&
            notices.Count==2 && notices.Contains(desk) && notices.Contains(menu) &&
            ShellIcons.Owned(desk,exe) && ShellIcons.Owned(menu,exe),"STA update changes two icon paths while preserving both link targets");
        notices.Clear();
        var stamp=File.GetLastWriteTimeUtc(desk);
        ShellIcons.Sync(exe,menu,desk,violet,notices.Add);
        Check(File.GetLastWriteTimeUtc(desk)==stamp && notices.Count==0 && Count(root)==1,"same Windows theme leaves shortcut timestamps unchanged");

        string custom=Path.Combine(root,"chosen.ico");
        File.Copy(second,custom);
        IconPath(desk,custom);
        var saved=Convert.ToBase64String(File.ReadAllBytes(desk));
        ShellIcons.Sync(exe,menu,desk,teal,notices.Add);
        Check(notices.Count==1 && notices[0]==menu && File.Exists(IconPath(menu)) && Count(root)==1 &&
            Convert.ToBase64String(File.ReadAllBytes(desk))==saved && IconPath(desk)==custom && File.Exists(custom),
            "user-selected shortcut icon stays untouched while the other shortcut updates");

        File.Delete(desk);
        notices.Clear();
        ShellIcons.Sync(exe,menu,desk,violet,notices.Add);
        Check(!File.Exists(desk) && notices.Count==1 && notices[0]==menu && Count(root)==1,
              "a removed desktop shortcut stays removed");
        ShellIcons.Create(desk,exe);
        notices.Clear();
        ShellIcons.Sync(exe,menu,desk,violet,notices.Add);
        Check(notices.Count==1 && notices[0]==desk && IconPath(desk)==IconPath(menu),
            "legacy EXE-backed desktop shortcut upgrades to the themed icon");
        File.Delete(IconPath(desk));
        ShellIcons.Sync(exe,menu,desk,violet,notices.Add);
        Check(Count(root)==1 && File.Exists(IconPath(desk)) && File.Exists(IconPath(menu)),
            "deleted icon cache recovers without reinstalling");

        string foreign=Path.Combine(root,"XClip-G1-L112233-000000000000000000000000.ico");
        File.WriteAllText(foreign,"unrelated icon data");
        ShellIcons.Sync(exe,menu,desk,teal,null);
        Check(File.Exists(custom) && File.ReadAllText(foreign)=="unrelated icon data" && Count(root)==2,
            "cache cleanup preserves other files, including similarly named icons");
        File.Delete(foreign);
        File.Delete(custom);
    }
}
