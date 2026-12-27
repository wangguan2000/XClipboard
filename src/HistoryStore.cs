using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace XClip
{
    internal sealed class ClipEntry
    {
        internal const string Extension = ".xclip";
        internal string Id { get; private set; }
        internal bool IsImage { get; private set; }
        internal DateTime Created { get; private set; }
        internal long SizeBytes { get; private set; }
        internal long UtcTicks { get; private set; }
        internal long PinOrder { get; set; }
        internal volatile bool HasImageText, Deleted;

        private ClipEntry(string id, long ticks, bool image, long size)
        {
            Id = id;
            UtcTicks = ticks;
            Created = new DateTime(ticks, DateTimeKind.Utc).ToLocalTime();
            IsImage = image;
            SizeBytes = size;
        }

        // The fixed-width UTC timestamp sorts correctly across daylight-saving changes.
        internal static string NewId(long ticks, bool image)
        {
            return "v1-" + ticks.ToString("D19", CultureInfo.InvariantCulture) +
                (image ? "-i-" : "-t-") + Guid.NewGuid().ToString("N");
        }

        internal static ClipEntry Parse(string fileName, long size)
        {
            if (fileName.Length != 57 + Extension.Length ||
                !fileName.StartsWith("v1-", StringComparison.Ordinal) ||
                !fileName.EndsWith(Extension, StringComparison.Ordinal) ||
                fileName[22] != '-' || fileName[24] != '-' ||
                (fileName[23] != 'i' && fileName[23] != 't')) return null;

            long ticks;
            Guid unique;
            if (!long.TryParse(fileName.Substring(3, 19), NumberStyles.None,
                    CultureInfo.InvariantCulture, out ticks) || ticks > DateTime.MaxValue.Ticks ||
                !Guid.TryParseExact(fileName.Substring(25, 32), "N", out unique)) return null;

            return new ClipEntry(fileName.Substring(0, 57), ticks, fileName[23] == 'i', size);
        }
    }

    // One independently protected file per item. Only the timestamp, type, size
    // and random identifier are visible without decrypting an entry.
    internal sealed class HistoryStore
    {
        internal const int MaxPayload = 64 * 1024 * 1024;
        private const int MaxOverhead = 64 * 1024;
        private const DataProtectionScope Scope = DataProtectionScope.CurrentUser;
        private readonly object gate = new object();
        private ClipEntry latest;
        private bool indexed;
        const string PinExtension=".xpin", IndexExtension=".xocr";
        const int MaxIndexBytes=2*1024*1024;
        long pinClock;
        internal string DirectoryPath { get; private set; }

        internal HistoryStore(string directory)
        {
            DirectoryPath = Directory.CreateDirectory(directory).FullName;
        }

        private string PathFor(ClipEntry entry)
        {
            if (entry == null) throw new ArgumentNullException("entry");
            return Path.Combine(DirectoryPath, entry.Id + ClipEntry.Extension);
        }

        private static byte[] Entropy(string id)
        {
            // Bind the payload to its metadata, so exchanging files fails closed.
            return Encoding.ASCII.GetBytes("XClip/History/" + id);
        }

        internal List<ClipEntry> List()
        {
            lock (gate)
            {
                var items = new List<ClipEntry>();
                var root = Directory.CreateDirectory(DirectoryPath);
                foreach (var file in root.EnumerateFiles("*" + ClipEntry.Extension))
                {
                    if ((file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    var item = ClipEntry.Parse(file.Name, file.Length);
                    if (item != null) items.Add(item);
                }
                // Keep the original payload file format unchanged. A pin is an independent
                // marker, so even a truncated marker still protects the associated item.
                var byId = new Dictionary<string,ClipEntry>(StringComparer.Ordinal);
                foreach (var record in items) byId[record.Id]=record;
                foreach (var marker in root.EnumerateFiles("*.x*"))
                {
                    bool pin=marker.Extension==PinExtension;
                    if(!pin && marker.Extension!=IndexExtension)continue;
                    ClipEntry record;
                    if(!byId.TryGetValue(Path.GetFileNameWithoutExtension(marker.Name),out record))continue;
                    if(pin){
                        record.PinOrder=Math.Max(1,marker.LastWriteTimeUtc.Ticks);
                        if(record.PinOrder<=DateTime.UtcNow.AddDays(1).Ticks)
                            pinClock=Math.Max(pinClock,record.PinOrder);
                    }else if(record.IsImage && (marker.Attributes & FileAttributes.ReparsePoint)==0)
                        record.HasImageText=marker.Length>0 && marker.Length<=MaxIndexBytes+MaxOverhead;
                }
                items.Sort((a, b) => string.CompareOrdinal(b.Id, a.Id));
                latest = items.Count > 0 ? items[0] : null;
                indexed = true;
                return items;
            }
        }

        internal ClipEntry Add(bool isImage, byte[] data)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (data.Length == 0 || data.Length > MaxPayload) throw new InvalidDataException();
            lock (gate)
            {
                if (!indexed) List();
                // Each distinct clipboard event gets its own entry, even with equal bytes.

                long ticks = DateTime.UtcNow.Ticks;
                if (latest != null && ticks <= latest.UtcTicks &&
                    latest.UtcTicks - ticks < TimeSpan.TicksPerSecond)
                    ticks = latest.UtcTicks + 1;
                string id = ClipEntry.NewId(ticks, isImage);
                byte[] blob = ProtectedData.Protect(data, Entropy(id), Scope);
                Directory.CreateDirectory(DirectoryPath);
                string name = id + ClipEntry.Extension;
                string path = Path.Combine(DirectoryPath, name);
                string temp = path + ".part";
                bool pending = false;
                try
                {
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        pending = true;
                        stream.Write(blob, 0, blob.Length);
                        stream.Flush(true);
                    }
                    File.Move(temp, path);
                    pending = false;
                }
                finally
                {
                    if (pending)
                    {
                        try { File.Delete(temp); }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                }
                latest = ClipEntry.Parse(name, blob.Length);
                return latest;
            }
        }

        // Reads do not serialize thumbnail decoding with the capture queue.
        // Opening an already deleted entry fails normally with FileNotFoundException.
        internal byte[] Read(ClipEntry entry)
        {
            string path = PathFor(entry);
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException();
            byte[] blob;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                long length = stream.Length;
                if (length <= 0 || length > MaxPayload + MaxOverhead || length != entry.SizeBytes)
                    throw new InvalidDataException();
                blob = new byte[(int)length];
                int offset = 0;
                while (offset < blob.Length)
                {
                    int count = stream.Read(blob, offset, blob.Length - offset);
                    if (count == 0) throw new EndOfStreamException();
                    offset += count;
                }
            }
            byte[] data = ProtectedData.Unprotect(blob, Entropy(entry.Id), Scope);
            if (data.Length == 0 || data.Length > MaxPayload) throw new InvalidDataException();
            return data;
        }

        string SideFile(ClipEntry e,string suffix){return Path.Combine(DirectoryPath,e.Id+suffix);}
        static void RejectLink(string path){
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Invalid local file.");
        }
        internal long SetPin(ClipEntry entry,bool value)
        {
            lock(gate){
                string path=SideFile(entry,PinExtension);
                if(!value){
                    File.Delete(path);
                    return 0;
                }
                RejectLink(PathFor(entry));
                if(File.Exists(path)){
                    RejectLink(path);
                    return Math.Max(1,File.GetLastWriteTimeUtc(path).Ticks);
                }
                long stamp=pinClock=Math.Max(DateTime.UtcNow.Ticks,pinClock+1);
                using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){
                    f.WriteByte(1);f.Flush(true);
                }
                try{File.SetLastWriteTimeUtc(path,new DateTime(stamp,DateTimeKind.Utc));}
                catch(IOException){}catch(UnauthorizedAccessException){}
                return stamp;
            }
        }

        // Each OCR result is encrypted independently, including the recognition
        // profile. Bind it to the clip ID in a separate DPAPI entropy domain.
        internal bool WriteImageText(ClipEntry e,string profile,string text)
        {
            if(!e.IsImage || String.IsNullOrEmpty(profile) || profile.Length>512 || profile.IndexOf('\n')>=0)
                throw new InvalidDataException();
            if(text==null || Encoding.UTF8.GetByteCount(text)>MaxIndexBytes-2048)
                throw new InvalidDataException();
            byte[] data=Encoding.UTF8.GetBytes(profile+"\n"+text),blob;
            try{blob=ProtectedData.Protect(data,Entropy("OCR1/"+e.Id),Scope);}
            finally{Array.Clear(data,0,data.Length);}
            lock(gate){
                string clip=PathFor(e),target=SideFile(e,IndexExtension);
                var source=new FileInfo(clip);
                if(!source.Exists || source.Length!=e.SizeBytes ||
                    (source.Attributes&FileAttributes.ReparsePoint)!=0)return false;
                // Keep the atomic write in the same directory. A second ID
                // appended to the full path can exceed the Framework path limit.
                string tmp=Path.Combine(DirectoryPath,Guid.NewGuid().ToString("N")+IndexExtension+".part");
                bool created=false;
                try {
                    using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        created=true;file.Write(blob,0,blob.Length);file.Flush(true);
                    }
                    if(File.Exists(target)){RejectLink(target);File.Replace(tmp,target,null);}
                    else File.Move(tmp,target);
                    created=false;
                    e.HasImageText=true;
                    return true;
                } finally {
                    if(created)try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
            }
        }

        internal string ReadImageText(ClipEntry e,out string profile)
        {
            profile=null;
            if(!e.IsImage || !e.HasImageText)return null;
            string path=SideFile(e,IndexExtension);
            RejectLink(path);
            if(!File.Exists(PathFor(e)))return null;
            byte[] blob;
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                long n=f.Length;
                if(n<1 || n>MaxIndexBytes+MaxOverhead)throw new InvalidDataException();
                blob=new byte[(int)n];int p=0;
                while(p<blob.Length){
                    int read=f.Read(blob,p,blob.Length-p);
                    if(read==0)throw new EndOfStreamException();
                    p+=read;
                }
            }
            byte[] data=ProtectedData.Unprotect(blob,Entropy("OCR1/"+e.Id),Scope);
            try{
                int split=Array.IndexOf(data,(byte)10);
                if(split<=0 || split>512 || data.Length>MaxIndexBytes)throw new InvalidDataException();
                profile=Encoding.UTF8.GetString(data,0,split);
                return Encoding.UTF8.GetString(data,split+1,data.Length-split-1);
            }finally{Array.Clear(data,0,data.Length);}
        }

        internal void Delete(ClipEntry entry)
        {
            lock (gate)
            {
                // Serialize cache commits and removals. A recognition finishing
                // after deletion must not recreate a searchable copy.
                if(entry.IsImage){File.Delete(SideFile(entry,IndexExtension));entry.HasImageText=false;}
                File.Delete(PathFor(entry));
                entry.Deleted=true;
                try{File.Delete(SideFile(entry,PinExtension));}
                catch(IOException){}catch(UnauthorizedAccessException){}
                if (latest != null && latest.Id == entry.Id)
                {
                    latest = null;
                    indexed = false;
                }
            }
        }

        internal long SizeBytes()
        {
            lock (gate)
            {
                long total = 0;
                foreach (var file in Directory.CreateDirectory(DirectoryPath).EnumerateFiles())
                {
                    if ((file.Attributes & FileAttributes.ReparsePoint) == 0) total += file.Length;
                }
                return total;
            }
        }
    }
}
