using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace XClip {
    internal sealed partial class Panel {
        readonly SearchMemory fastIndex=new SearchMemory();
        readonly LinkedList<ClipRow> ocrQueue=new LinkedList<ClipRow>();
        readonly HashSet<ClipRow> failedImages=new HashSet<ClipRow>();
        readonly CancellationTokenSource indexStop=new CancellationTokenSource();
        Func<IImageTextReader> createReader=ImageTextReader.Create;
        IImageTextReader reader;
        bool indexingEnabled,readerChecked,indexing,noReader;
        int outstandingImages;
        enum IndexResult { Unavailable, Existing, Written, Removed, Failed }

        void QueueImage(ClipRow row,bool recent){
            if(!indexingEnabled || !row.IsImage || row.Removed || row.Queued || noReader || exiting)return;
            row.Queued=true;
            if(recent)ocrQueue.AddFirst(row);else ocrQueue.AddLast(row);
            outstandingImages++;
        }
        void BeginIndexing(){
            indexingEnabled=true;
            foreach(var row in rows)QueueImage(row,false);
            ProcessImages();
            var text=new List<ClipEntry>();
            foreach(var row in rows)if(!row.IsImage)text.Add(row.Entry);
            var token=indexStop.Token;
            if(text.Count>0)Task.Run(()=>fastIndex.Warm(store,text,token));
        }
        // Only one OCR job at a time, separate from the ordered clipboard write
        // queue. A slow photo can neither hold up a text copy nor block the UI.
        async Task<IndexResult> IndexOne(ClipEntry entry,CancellationToken token){
            token.ThrowIfCancellationRequested();
            if(!readerChecked){reader=createReader();readerChecked=true;}
            if(reader==null)return IndexResult.Unavailable;
            if(entry.HasImageText){
                try{
                    string profile;
                    string text=store.ReadImageText(entry,out profile);
                    if(text!=null && profile==reader.Profile){
                        fastIndex.Keep(entry,text);
                        return IndexResult.Existing;
                    }
                }catch(Exception){} // Cache failure is recoverable from the encrypted image.
            }
            token.ThrowIfCancellationRequested();
            byte[] png=store.Read(entry);
            try{
                string value=await reader.ReadAsync(png,token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if(!store.WriteImageText(entry,reader.Profile,value))return IndexResult.Removed;
                fastIndex.Forget(entry);fastIndex.Keep(entry,value);
                return IndexResult.Written;
            }finally{Array.Clear(png,0,png.Length);}
        }
        async void ProcessImages(){
            if(indexing || exiting || !indexingEnabled || ocrQueue.Count==0)return;
            indexing=true;
            var token=indexStop.Token;
            try{
                while(!exiting && ocrQueue.Count>0){
                    var row=ocrQueue.First.Value;
                    ocrQueue.RemoveFirst();
                    IndexResult result=IndexResult.Removed;
                    if(!row.Removed){
                        try {
                            result=await Task.Run(()=>IndexOne(row.Entry,token));
                        }catch(OperationCanceledException){if(exiting)return;result=IndexResult.Failed;}
                        catch(Exception){result=IndexResult.Failed;}
                    }
                    outstandingImages--;row.Queued=false;
                    if(exiting)return;
                    if(result==IndexResult.Unavailable){
                        noReader=true;
                        foreach(var pendingRow in ocrQueue)pendingRow.Queued=false;
                        ocrQueue.Clear();outstandingImages=0;
                    }else if(!row.Removed){
                        if(result==IndexResult.Failed)failedImages.Add(row);
                        else failedImages.Remove(row);
                        if(result==IndexResult.Written){
                            if(session!=null)session.Forget(row.Entry);
                            if(query!=null)MatchNewItem(row);
                        }
                    }
                    if(query!=null)UpdateFooter();
                    if(ocrQueue.Count>0 && result==IndexResult.Written)await Task.Delay(32);
                }
            }finally{
                indexing=false;
                if(reader!=null)reader.Idle();
                if(!exiting)UpdateSearchHelp();
                if(!exiting && settings)UpdateSize();
                if(!exiting && query!=null)UpdateFooter();
            }
        }
    }
}
