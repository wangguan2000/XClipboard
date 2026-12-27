using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Threading;

namespace XClip {
    internal sealed class SearchHit {
        public string Before {get;private set;}
        public string Match {get;private set;}
        public string After {get;private set;}
        internal SearchHit(string before,string term,string after){
            Before=before;Match=term;After=after;
        }
    }

    internal sealed class Keyword {
        readonly string phrase;
        readonly string[] terms;
        static readonly char[] Breaks={'\r','\n','\t','\u0085','\u2028','\u2029'};
        internal Keyword(string value){
            phrase=Normalize(value.Trim());
            terms=phrase.Split((char[])null,StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        static string Normalize(string value){
            try{return value.Normalize(NormalizationForm.FormKC);}
            catch(ArgumentException){return value;}
        }
        static bool EastAsian(char c){
            return c>=0x2e80 && c<=0x9fff || c>=0xac00 && c<=0xd7af ||
                   c>=0xf900 && c<=0xfaff || c>=0x1100 && c<=0x11ff;
        }
        internal static string Prepare(string value,bool image){
            value=Normalize(value);
            if(!image)return value;
            // Several Windows recognizers put a space between every CJK glyph.
            var result=new StringBuilder(value.Length);
            for(int i=0;i<value.Length;i++){
                char c=value[i];
                if(c==' ' && i>0 && i+1<value.Length && (EastAsian(value[i-1]) || EastAsian(value[i+1])))continue;
                result.Append(c=='\f'?'\n':c);
            }
            return result.ToString();
        }
        static int Find(string text,string key,bool image,out int span){
            span=key.Length;
            int p=text.IndexOf(key,StringComparison.OrdinalIgnoreCase);
            if(p>=0 || !image || key.Length<2)return p;
            // OCR may split tokens such as order numbers and email addresses.
            // Retain the offsets of the original line for the highlighted snippet.
            string head=key.Substring(0,1);
            for(int at=0;at<text.Length;){
                at=text.IndexOf(head,at,StringComparison.OrdinalIgnoreCase);
                if(at<0)break;
                int k=1,i=at+1;
                for(;i<text.Length && k<key.Length && i-at<key.Length*3;i++){
                    if(text[i]==' ' || text[i]=='\t')continue;
                    if(Char.ToUpperInvariant(text[i])!=Char.ToUpperInvariant(key[k]))break;
                    k++;
                }
                if(k==key.Length){span=i-at;return at;}
                at++;
            }
            return -1;
        }
        internal SearchHit Match(string prepared,bool image,string original=null){
            if(String.IsNullOrEmpty(prepared) || terms.Length==0)return null;
            int width;
            int index=Find(prepared,phrase,image,out width);
            if(index<0){
                if(terms.Length==1)return null;
                int first=Int32.MaxValue;
                foreach(var term in terms){
                    int length;
                    int at=Find(prepared,term,image,out length);
                    if(at<0)return null;
                    if(at<first){first=at;width=length;}
                }
                index=first;
            }
            // A compatibility fold can replace full-width punctuation. Where
            // offsets still agree, show the original text in the result card.
            if(!image && original!=null && original.Length==prepared.Length &&
               !Char.IsLowSurrogate(original[index]) && !Char.IsHighSurrogate(original[index+width-1]))
                prepared=original;
            int start=Math.Max(0,index-8),end=Math.Min(prepared.Length,index+width+108);
            bool prefix=start!=0,suffix=end!=prepared.Length;
            if(start>0 && Char.IsLowSurrogate(prepared[start]))start--;
            if(end<prepared.Length && Char.IsLowSurrogate(prepared[end]))end++;
            if(index>0){
                int breakAt=prepared.LastIndexOfAny(Breaks,index-1,index-start);
                if(breakAt>=0){start=breakAt+1;prefix=false;}
            }
            int cut=prepared.IndexOfAny(Breaks,index+width,end-index-width);
            if(cut>=0){end=cut;suffix=false;}
            return new SearchHit((prefix?"…":"")+prepared.Substring(start,index-start),
                prepared.Substring(index,width),prepared.Substring(index+width,end-index-width)+(suffix?"…":""));
        }
    }

    // Keep frequently searched content in process-protected memory. Windows
    // ProtectedMemory uses a separate scope from the persistent DPAPI records.
    // Only a clone is unprotected while the search worker compares a document.
    internal sealed class SearchMemory {
        internal const int Limit=8*1024*1024, MaxItem=384*1024;
        sealed class Document {
            internal byte[] Buffer;
            internal int Length;
        }
        readonly Dictionary<ClipEntry,Document> docs=new Dictionary<ClipEntry,Document>();
        int used;
        bool closed,disabled;
        internal int Size {get{lock(docs)return used;}}
        internal bool Available {get{lock(docs)return !disabled && !closed && used<Limit-128;}}
        internal void Keep(ClipEntry e,byte[] plain){
            if(plain.Length>MaxItem || !Available || e.Deleted)return;
            int padded=Math.Max(16,(plain.Length+15)&~15);
            lock(docs)if(padded+112+used>Limit || docs.ContainsKey(e))return;
            byte[] copy=new byte[padded];
            try{
                Buffer.BlockCopy(plain,0,copy,0,plain.Length);
                ProtectedMemory.Protect(copy,MemoryProtectionScope.SameProcess);
                lock(docs){
                    if(e.Deleted || closed || disabled || used+padded+112>Limit || docs.ContainsKey(e))return;
                    docs.Add(e,new Document{Buffer=copy,Length=plain.Length});used+=padded+112;
                    copy=null;
                }
            }catch(CryptographicException){lock(docs)disabled=true;}
            catch(NotSupportedException){lock(docs)disabled=true;}
            finally{if(copy!=null)Array.Clear(copy,0,copy.Length);}
        }
        internal void Keep(ClipEntry e,string text){
            if(text.Length>MaxItem || !Available)return;
            var bytes=Encoding.UTF8.GetBytes(text);
            try{Keep(e,bytes);}finally{Array.Clear(bytes,0,bytes.Length);}
        }
        internal string Read(ClipEntry e){
            byte[] data;int length;
            lock(docs){
                Document doc;
                if(closed || disabled || e.Deleted || !docs.TryGetValue(e,out doc))return null;
                data=(byte[])doc.Buffer.Clone();length=doc.Length;
            }
            try{
                ProtectedMemory.Unprotect(data,MemoryProtectionScope.SameProcess);
                return Encoding.UTF8.GetString(data,0,length);
            }catch(CryptographicException){Forget(e);return null;}
            catch(NotSupportedException){Forget(e);return null;}
            finally{Array.Clear(data,0,data.Length);}
        }
        internal void Forget(ClipEntry e){
            lock(docs){
                Document doc;
                if(!docs.TryGetValue(e,out doc))return;
                used-=doc.Buffer.Length+112;docs.Remove(e);
                Array.Clear(doc.Buffer,0,doc.Buffer.Length);
            }
        }
        internal void Close(){
            lock(docs){
                closed=true;
                foreach(var d in docs.Values)Array.Clear(d.Buffer,0,d.Buffer.Length);
                docs.Clear();used=0;
            }
        }
        internal void Warm(HistoryStore store,IEnumerable<ClipEntry> snapshot,CancellationToken stop){
            foreach(var entry in snapshot){
                if(stop.IsCancellationRequested || !Available)break;
                if(entry.Deleted || entry.IsImage || entry.SizeBytes>MaxItem+512)continue;
                lock(docs)if(docs.ContainsKey(entry))continue;
                byte[] data=null;
                try{
                    data=store.Read(entry);
                    if(!stop.IsCancellationRequested)Keep(entry,data);
                }catch(Exception){} // Fallback to a direct read at query time.
                finally{if(data!=null)Array.Clear(data,0,data.Length);}
            }
        }
    }

    // This small, bounded cache is scoped to a single search interaction. It
    // becomes unreachable on clear/hide. No plaintext search database or logs.
    internal sealed class SearchSession {
        const int Limit=3*1024*1024;
        readonly SearchMemory memory;
        readonly HistoryStore store;
        readonly Dictionary<ClipEntry,string> cache=new Dictionary<ClipEntry,string>();
        int chars;
        bool closed;
        internal SearchSession(HistoryStore history,SearchMemory fast=null){store=history;memory=fast;}
        internal void Clear(){lock(cache){closed=true;cache.Clear();chars=0;}}
        internal void Forget(ClipEntry entry){
            lock(cache){
                string value;
                if(cache.TryGetValue(entry,out value)){chars-=value.Length+40;cache.Remove(entry);}
            }
        }
        internal SearchHit Find(ClipEntry entry,Keyword key,CancellationToken token){
            token.ThrowIfCancellationRequested();
            string text;
            lock(cache){
                if(closed)return null;
                cache.TryGetValue(entry,out text);
            }
            if(text==null){
                if(memory!=null)text=memory.Read(entry);
                if(text==null && entry.IsImage){
                    string profile;
                    text=store.ReadImageText(entry,out profile);
                    if(text==null)return null;
                    if(memory!=null)memory.Keep(entry,text);
                }else if(text==null){
                    byte[] bytes=store.Read(entry);
                    try{if(memory!=null)memory.Keep(entry,bytes);text=Encoding.UTF8.GetString(bytes);}
                    finally{Array.Clear(bytes,0,bytes.Length);}
                }
                token.ThrowIfCancellationRequested();
                lock(cache){
                    if(!closed && !entry.Deleted && !cache.ContainsKey(entry) && text.Length+chars+40<=Limit){
                        chars+=text.Length+40;cache[entry]=text;
                    }
                }
            }
            token.ThrowIfCancellationRequested();
            return key.Match(Keyword.Prepare(text,entry.IsImage),entry.IsImage,text);
        }
    }
}
