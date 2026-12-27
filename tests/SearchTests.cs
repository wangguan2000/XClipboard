using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
using System.Diagnostics;

namespace XClip {
 internal sealed partial class Panel {
    sealed class LocalReader : IImageTextReader {
        internal int calls;
        internal bool fail;
        internal TaskCompletionSource<bool> held;
        public string Profile {get{return "test:local";}}
        public async Task<string> ReadAsync(byte[] png,CancellationToken stop){
            Interlocked.Increment(ref calls);
            if(held!=null)await held.Task.ConfigureAwait(false);
            stop.ThrowIfCancellationRequested();
            if(fail)throw new InvalidDataException();
            return "海 岸 会 议 纪 要\nSEARCH 7 3 2 5 1\n海 风 计 划";
        }
        public void Idle(){}
    }
    [STAThread] static int Main(){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        int result=1;
        app.Startup+=async delegate{
            try{
                string root=Path.GetFullPath(@"bin\search-test-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(root);
                KeywordChecks();
                MemoryChecks(root);
                var first=new LocalReader{held=new TaskCompletionSource<bool>()};
                using(var p=new Panel(root)){
                    p.createReader=()=>first;
                    await p.Seed(first);
                }
                var second=new LocalReader();
                using(var p=new Panel(root)){
                    p.createReader=()=>second;
                    await p.Restart(second);
                }
                using(var p=new Panel(root)){await p.Races();}
                using(var p=new Panel(root)){await p.Unavailable();}
                using(var p=new Panel(root)){await p.Repair();}
                using(var p=new Panel(root)){await p.RealOcr();}
                result=0;
            }catch(Exception e){Console.WriteLine(e);}
            finally{app.Shutdown();}
        };
        app.Run();return result;
    }
    static void Check(bool value,string msg){
        if(!value)throw new Exception("FAIL "+msg);
        Console.WriteLine("PASS "+msg);
    }
    static async Task Until(Func<bool> predicate,string label){
        for(int i=0;i<650 && !predicate();i++)await Task.Delay(20);
        if(!predicate())throw new Exception("TIMEOUT "+label);
    }
    static byte[] Poster(bool night){
        var v=new DrawingVisual();
        using(var c=v.RenderOpen()){
            c.DrawRectangle(night?Brushes.Black:Brushes.White,null,new Rect(0,0,760,182));
            c.DrawText(new FormattedText("海岸会议纪要   设计讨论\nORBIT TRAVEL 73251\n海风计划   上海办公室",
                CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),
                32,night?Brushes.White:Brushes.Black,1),new Point(24,18));
        }
        var bitmap=new RenderTargetBitmap(760,182,96,96,PixelFormats.Pbgra32);bitmap.Render(v);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var buffer=new MemoryStream()){png.Save(buffer);return buffer.ToArray();}
    }
    void ApplyLayout(){
        var root=(FrameworkElement)window.Content;
        root.Measure(new Size(404,530));
        root.Arrange(new Rect(0,0,404,530));root.UpdateLayout();
    }
    async Task Snapshot(string name){
        foreach(var row in filtered.Take(6))row.Realize();
        ApplyLayout();await Task.Delay(220);ApplyLayout();
        var bmp=new RenderTargetBitmap(606,795,144,144,PixelFormats.Pbgra32);
        bmp.Render((Visual)window.Content);var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create("bin/search-"+name+".png"))png.Save(file);
    }
    void Press(string name){N<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    async Task Pin(ClipRow row){
        bool before=row.Pinned;
        ShowRowMenu(row,new Point(170,107));
        Check(menuRow==row && N<TextBlock>("PinLabel").Text==Strings.T(before?"取消置顶":"置顶"),"menu targets "+(before?"unpin":"pin"));
        Press("PinOne");await Until(()=>!pinBusy,"pin write");
        Check(row.Pinned!=before && !copying && menuRow==null,"toggled pin without clipboard write");
    }
    async Task Look(string value){
        searchBox.Text=value;await Until(()=>!searching,"keyword "+value);ApplyLayout();
        Check(rail.Count==filtered.Count,"search and rail synchronized");
    }
    static void KeywordChecks(){
        Func<string,string,bool,SearchHit> find=(needle,hay,photo)=>new Keyword(needle).Match(Keyword.Prepare(hay,photo),photo);
        Check(find("Ｆｏｃｕｓ","😀fOCus",false).Match=="fOCus","case and full-width search");
        Check(find("咖啡 周六","周六集合\r\n后来路过咖啡店。",false)!=null && find("咖啡 周日","周六集合咖啡",false)==null,"multi-keyword AND with line breaks");
        Check(find("海岸","海 岸",true).Match=="海岸" && find("한글","한 글",true)!=null && find("東京","東 京",true)!=null,"CJK OCR token spacing");
        Check(find("A52","A 5 2",true)!=null && find("A52","A 5 2",false)==null,"split OCR number matched without corrupting normal text");
        Check(find("🌊",new string('字',8192)+"🌊",false).Match=="🌊","emoji beyond preview");
        Check(find("abc","ABC",false).After==String.Empty && find("abc","ABC",false).Before==String.Empty,"start and end boundaries");
        string example="海岸路线，更新完成。";
        Check(new Keyword("海岸").Match(Keyword.Prepare(example,false),false,example).After=="路线，更新完成。","preserve original Chinese punctuation");
        Check(find("café","Cafe\u0301",false)!=null,"Unicode normalization");
    }
    static void MemoryChecks(string home){
        var cache=new SearchMemory();
        var docs=new HistoryStore(Path.Combine(home,"memory"));
        var data=Encoding.UTF8.GetBytes("搜索预热 🌈");
        var entry=docs.Add(false,data);
        cache.Warm(docs,new[]{entry},CancellationToken.None);
        Check(cache.Read(entry)=="搜索预热 🌈" && cache.Size>0,"process-protected search memory round trip");
        var large=new byte[SearchMemory.MaxItem];
        for(int i=0;i<26;i++){
            var id=ClipEntry.NewId(DateTime.UtcNow.Ticks,false)+ClipEntry.Extension;
            cache.Keep(ClipEntry.Parse(id,120),large);
        }
        Check(cache.Size<=SearchMemory.Limit,"bounded memory for large history");
        cache.Forget(entry);
        Check(cache.Read(entry)==null,"forgotten record absent from protected cache");
        cache.Close();docs.Delete(entry);
        Check(cache.Size==0,"protected memory released");
    }
    async Task Seed(LocalReader fake){
        var longItem=store.Add(false,Encoding.UTF8.GetBytes("议程和简报\n"+new string('行',5000)+"\n周五的海岸会议纪要，交给设计小组。"));
        var picture=store.Add(true,Poster(false));
        var simple=store.Add(false,Encoding.UTF8.GetBytes("海岸会议纪要已整理完成。"));
        store.Add(false,Encoding.UTF8.GetBytes("周六去露营 ⛺"));
        indexingEnabled=true;Load();
        await Until(()=>loaded && fake.calls==1,"begin OCR of old images");
        ApplyPalette(false);
        await Look("海岸");
        Check(filtered.Count==2 && filtered[1].Entry.Id==longItem.Id && filtered.All(r=>r.Hit.Match=="海岸"),"immediate full-text results while OCR runs");
        Check(N<TextBlock>("SearchStatus").Text=="识别中…","recognition progress");
        fake.held.SetResult(true);await Until(()=>!indexing && filtered.Count==3,"live image match");
        var image=rows.Single(r=>r.Entry.Id==picture.Id);
        var ordinary=rows.Single(r=>r.Entry.Id==simple.Id);
        var longRow=rows.Single(r=>r.Entry.Id==longItem.Id);
        Check(filtered[1]==image && image.Hit.Match=="海岸" && image.Hit.After=="会议纪要","OCR snippet and time order");
        var index=Directory.GetFiles(store.DirectoryPath,"*.xocr").Single();
        var cipher=File.ReadAllBytes(index);
        Check(!Encoding.UTF8.GetString(cipher).Contains("SEARCH") && !Encoding.UTF8.GetString(cipher).Contains("海 岸"),"no plaintext OCR in cache");
        string profile;
        Check(store.ReadImageText(image.Entry,out profile).Contains("SEARCH") && profile==fake.Profile,"OCR DPAPI round-trip");
        await Pin(image);
        Check(filtered[0]==image && image.Pinned,"pin inside search");
        await Snapshot("results");
        Filter(2);Check(filtered.Count==1 && filtered[0]==image && query!=null,"images-only refined search");
        Filter(1);Check(filtered.Count==2 && !filtered.Contains(image),"text-only refined search");
        Filter(0);await Look("会议 周五");
        Check(filtered.Count==1 && filtered[0]==longRow,"deep text AND search");
        await Pin(longRow);await Look("73251");
        Check(filtered.Count==1 && filtered[0]==image && longRow.Pinned,"search recognized number");
        await Look("not-present");Check(filtered.Count==0 && N<TextBlock>("EmptyTitle").Text=="没有匹配的记录","no results");
        await Look("");Check(query==null && session==null && rows.All(r=>!r.HasHit),"clear releases snippets and cache");
        Check(filtered[0]==longRow && filtered[1]==image && filtered[2]==rows[0],"pin order before chronological items");
        await Pin(longRow);Check(filtered.Last()==longRow,"unpin restores place");
        ShowRowMenu(ordinary,new Point(160,185));
        Captured(false,Encoding.UTF8.GetBytes("新的临时内容"));await Until(()=>pendingBytes==0,"insert with menu active");
        Check(menuRow==ordinary && filtered[0]==image && filtered[1]==rows[0],"capture respects existing pin");
        Press("PinOne");await Until(()=>!pinBusy,"pin context target");
        Check(filtered[0]==ordinary && filtered[1]==image && !rows[0].Pinned,"context target stable over insertion");
        await Snapshot("normal");
        ShowRowMenu(image,new Point(270,375));await Snapshot("unpin");CloseRowMenu();
        searchBox.Text="海岸";searchBox.Text="海岸会议";searchBox.Text="露营";
        await Until(()=>!searching,"latest query");
        Check(filtered.Count==1 && filtered[0].Hit.Match=="露营","latest query wins");
        Captured(false,Encoding.UTF8.GetBytes("一起去露营吧"));await Until(()=>filtered.Count==2,"live matching capture");
        Captured(false,Encoding.UTF8.GetBytes("不会出现在当前搜索"));await Until(()=>pendingBytes==0,"unmatched capture");
        await Task.Delay(85);Check(filtered.Count==2,"live filtering new captures");
        ClearQuery();Check(rail.Count==7 && matched.Count==0,"all visible after reset");
    }
    async Task Restart(LocalReader fake){
        indexingEnabled=true;Load();await Until(()=>loaded && !indexing,"reload encrypted cache");
        Check(fake.calls==0 && filtered.Count==7 && filtered.Take(2).All(r=>r.Pinned) && !filtered[0].IsImage && filtered[1].IsImage,"pins and OCR restored without recognition");
        var first=filtered[0];var second=filtered[1];
        await Look("海岸");
        Check(filtered.Count==3 && filtered[0]==first && filtered[1]==second,"pinned results ordered after restart");
        foreach(int lang in new[]{1,2,3,0}){
            prefs.Language=lang;ApplyLanguage();
            ShowRowMenu(first,new Point(250,215));
            Check(N<TextBlock>("PinLabel").Text==new[]{"取消置顶","Unpin","ピン留めを解除","고정 해제"}[lang],"localized command "+lang);
            CloseRowMenu();
            await Snapshot("lang"+lang);
        }
        ApplyPalette(true);await Snapshot("night");ApplyPalette(false);
        Clean(true);MarkAll();
        Check(checkedCount==1 && !first.Marked && !second.Marked && filtered.Last().Marked,"select all protects pinned search results");
        await Snapshot("select");
        Check(N<TextBlock>("PolicyLabel").Text.Contains("2") && N<TextBlock>("PolicyCount").Text.Contains("1"),"visible number of skipped and selected items");
        Choose(first,false);SelectOrdinary(true);
        Check(checkedCount==1 && !first.Marked,"Ctrl+A overrides an earlier manual pin selection");
        Choose(first,false);Confirm(true);
        Check(checkedCount==2 && N<TextBlock>("ConfirmBody").Text.Contains("置顶"),"manual pin selection warns");
        Confirm(false);ClearChecks();MarkAll();Confirm(true);Erase();
        await Until(()=>!erasing && !cleaning,"clear filtered ordinary records");
        Check(filtered.Count==2 && filtered.All(r=>r.Pinned) && store.List().Count==6,"filtered deletion respects pins and hidden results");
        Clean(true);
        Check(!N<Button>("PickAll").IsEnabled,"no selectable ordinary items");
        MarkAll();Check(checkedCount==0,"all pinned means none selected");
        Clean(false);await Look("");
        Clean(true);MarkAll();Check(checkedCount==4,"global select all excludes two pins");
        Confirm(true);Erase();await Until(()=>!cleaning && !erasing,"global delete");
        Check(store.List().Count==2 && filtered.Count==2 && filtered.All(r=>r.Pinned),"all ordinary removed, both pins survive");
        ShowRowMenu(second,new Point());Press("RemoveOne");
        Check(N<TextBlock>("ConfirmTitle").Text.Contains("置顶"),"individual pin confirmation");
        Erase();await Until(()=>!erasing,"pin removal");
        Check(filtered.Count==1 && filtered[0]==first && Directory.GetFiles(store.DirectoryPath,"*.xocr").Length==0 &&
            Directory.GetFiles(store.DirectoryPath,"*.xpin").Length==1,"pin removal deletes image and encrypted OCR together");
        Clean(true);Choose(first,false);Confirm(true);Erase();
        await Until(()=>!erasing && !cleaning,"explicitly delete pin");
        Check(store.List().Count==0 && store.SizeBytes()==0 && Directory.GetFiles(store.DirectoryPath).Length==0,"explicit deletion cleans markers");
    }
    async Task Races(){
        var fake=new LocalReader{held=new TaskCompletionSource<bool>()};
        createReader=()=>fake;indexingEnabled=true;Load();await Until(()=>loaded,"load for race");
        Captured(true,Poster(false));await Until(()=>fake.calls==1,"start delayed OCR");
        var active=rows[0];AskSingleDelete(active);Erase();await Until(()=>!erasing,"remove during OCR");
        fake.held.SetResult(true);await Until(()=>!indexing,"delayed completion");
        Check(store.SizeBytes()==0 && rows.Count==0 && !active.Entry.HasImageText,"late OCR cannot resurrect deleted item");
        fake.fail=true;Captured(true,Poster(false));await Until(()=>pendingBytes==0 && !indexing,"fail OCR");
        await Look("海岸");Check(filtered.Count==0 && failedImages.Count==1 && rows.Count==1,"recognizer failure keeps original");
        ClearQuery();var row=rows[0];store.Delete(row.Entry);
    }
    async Task Unavailable(){
        store.Add(true,Poster(false));store.Add(false,Encoding.UTF8.GetBytes("海岸"));
        createReader=()=>null;indexingEnabled=true;Load();await Until(()=>loaded && !indexing,"missing OCR");
        await Look("海岸");Check(filtered.Count==1 && noReader && N<TextBlock>("SearchStatus").Text=="无识别包","text still usable without language pack");
        Filter(2);Check(filtered.Count==0 && N<TextBlock>("EmptyHint").Text.Contains("语言包"),"local OCR pack hint");
        foreach(var row in rows)store.Delete(row.Entry);
    }
    async Task Repair(){
        var a=store.Add(true,Poster(false));
        var b=store.Add(true,Poster(true));
        store.SetPin(a,true);
        store.WriteImageText(a,"test:local","protected first image");
        store.WriteImageText(b,"test:local","protected second image");
        string left=Path.Combine(store.DirectoryPath,a.Id+".xocr");
        string right=Path.Combine(store.DirectoryPath,b.Id+".xocr");
        File.Copy(right,left,true);
        string language;
        bool rejected=false;
        try{store.ReadImageText(a,out language);}catch(System.Security.Cryptography.CryptographicException){rejected=true;}
        Check(rejected,"swapping OCR files cannot change record identity");
        File.WriteAllBytes(Path.Combine(store.DirectoryPath,a.Id+".xpin"),new byte[0]);
        File.WriteAllBytes(right,new byte[]{1,2,3});
        var fake=new LocalReader();
        createReader=()=>fake;indexingEnabled=true;
        Load();await Until(()=>loaded && !indexing,"repair tampered OCR");
        Check(fake.calls==2 && failedImages.Count==0,"corrupt caches regenerated from original images");
        Check(filtered[0].Pinned && filtered[0].Entry.Id==a.Id,"damaged pin marker still protects the record");
        await Look("海岸");Check(filtered.Count==2,"repaired cache searchable");
        Clean(true);MarkAll();
        Check(!filtered[0].Marked && checkedCount==1,"protection works after repair");
        Clean(false);ClearQuery();
        foreach(var row in rows)store.Delete(row.Entry);
    }
    async Task RealOcr(){
        var native=await Task.Run(()=>ImageTextReader.Create());
        if(native==null){Console.WriteLine("SKIP: local OCR language unavailable");return;}
        Console.WriteLine("Windows OCR profile "+native.Profile);
        var timer=Stopwatch.StartNew();
        foreach(bool darkMode in new[]{false,true}){
            var bytes=Poster(darkMode);
            var result=await Task.Run(()=>native.ReadAsync(bytes,CancellationToken.None));
            string prepared=Keyword.Prepare(result,true);
            Check(!prepared.Contains("\f") && !prepared.Contains("\0"),"search excludes index separators "+darkMode);
            if(native.Profile.Contains("en-") && native.Profile.Contains("zh-Hans")){
                Check(result.IndexOf("海岸会议纪要",StringComparison.Ordinal)>=0 &&
                      result.IndexOf("海岸会议纪要",StringComparison.Ordinal)<result.IndexOf("73251",StringComparison.Ordinal),
                      "main search lines in reading order "+darkMode);
            }
            if(native.Profile.Contains("en-"))Check(new Keyword("orbit 73251").Match(prepared,true)!=null,"real Latin OCR "+darkMode);
            if(native.Profile.Contains("zh-Hans"))Check(new Keyword("海岸会议纪要").Match(prepared,true)!=null,"real Chinese OCR "+darkMode);
        }
        native.Idle();
        Console.WriteLine("Two OCR samples took "+timer.ElapsedMilliseconds+" ms");
        createReader=()=>native;indexingEnabled=true;
        Load();await Until(()=>loaded,"real OCR empty launch");
        Captured(true,Poster(false));await Until(()=>pendingBytes==0 && !indexing,"native image pipeline");
        Check(rows.Count==1 && rows[0].Entry.HasImageText && failedImages.Count==0,"real capture to encrypted index");
        if(native.Profile.Contains("zh-Hans")){
            await Look("海岸会议");
            Check(filtered.Count==1 && filtered[0].IsImage && filtered[0].Hit.Match=="海岸会议","native image found by Chinese keyword");
        }
        if(native.Profile.Contains("en-")){
            await Look("orbit");Check(filtered.Count==1 && filtered[0].IsImage,"native image found by Latin keyword");
        }
        ClearQuery();
        foreach(var row in rows)store.Delete(row.Entry);
    }
 }
}
