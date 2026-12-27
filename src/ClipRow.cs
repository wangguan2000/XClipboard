using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace XClip
{
    internal sealed class ClipRow : INotifyPropertyChanged
    {
        // Limit simultaneous DPAPI reads and full-size PNG decodes, even after a fast scroll.
        static readonly SemaphoreSlim Slots = new SemaphoreSlim(2, 2);
        readonly HistoryStore store;
        volatile int generation;
        bool realized, marked;
        int quality;

        internal ClipRow(ClipEntry entry, HistoryStore store)
        {
            Entry = entry;
            PinOrder = entry.PinOrder;
            this.store = store;
            Preview = ExpandedPreview = Dimensions = String.Empty;
        }

        public ClipEntry Entry { get; private set; }
        public bool IsImage { get { return Entry.IsImage; } }
        internal long PinOrder { get; private set; }
        public bool Pinned { get { return PinOrder>0; } }
        internal void Pin(long order){
            PinOrder=Entry.PinOrder=order;
            Notify("Pinned");
        }
        internal bool Removed {get;set;}
        internal bool Queued {get;set;}
        public SearchHit Hit {get;private set;}
        public bool HasHit {get{return Hit!=null;}}
        internal void SetHit(SearchHit value){
            if(Hit==value)return;
            Hit=value;Notify("Hit");Notify("HasHit");
        }
        public bool Failed { get; private set; }
        public string Preview { get; private set; }
        public string ExpandedPreview { get; private set; }
        public ImageSource Thumbnail { get; private set; }
        public string Dimensions { get; private set; }
        public string Time
        {
            get
            {
                DateTime t = Entry.Created, today = DateTime.Today;
                if(t.Date==today.AddDays(-1))return Strings.T("昨天")+" "+t.ToString("HH:mm",CultureInfo.InvariantCulture);
                string format = t.Date == today ? "HH:mm" :
                    t.Year == today.Year ? "M/d" : "yyyy/M/d";
                return t.ToString(format, CultureInfo.InvariantCulture);
            }
        }

        public bool Marked
        {
            get { return marked; }
            set
            {
                if (marked == value) return;
                marked = value;
                Notify("Marked");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        void Notify(string name)
        {
            var handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }

        // Realize and Release are paired on the UI thread. A stale decode must never
        // repopulate a released row, even when the same row is immediately reused.
        internal void LanguageChanged()
        {
            Notify("Time");
            if(Failed)SetContent(Strings.T("记录无法读取"),null,String.Empty,true);
        }

        internal void Realize(int requestedQuality=1)
        {
            int level = IsImage ? Math.Min(3, Math.Max(1, requestedQuality)) : 1;
            if (realized && quality >= level) return;
            if (!realized) Notify("Time");
            quality = level;
            realized = true;
            Load(++generation, Dispatcher.CurrentDispatcher, level);
        }

        internal void Release()
        {
            if (!realized) return;
            realized = false;
            ++generation;
            SetContent(String.Empty, null, String.Empty, false);
        }

        void SetContent(string text, ImageSource image, string size, bool failed, string expanded=null)
        {
            if (Preview != text) { Preview = text; Notify("Preview"); }
            string details = expanded ?? text;
            if (ExpandedPreview != details) { ExpandedPreview = details; Notify("ExpandedPreview"); }
            if (Thumbnail != image) { Thumbnail = image; Notify("Thumbnail"); }
            if (Dimensions != size) { Dimensions = size; Notify("Dimensions"); }
            if (Failed != failed) { Failed = failed; Notify("Failed"); }
        }

        async void Load(int ticket, Dispatcher ui, int level)
        {
            string text = String.Empty, size = String.Empty, expanded = null;
            ImageSource image = null;
            bool failed = false;
            try
            {
                await Task.Delay(IsImage ? 50 : 15).ConfigureAwait(false);
                if (ticket != generation) return;
                await Slots.WaitAsync().ConfigureAwait(false);
                byte[] bytes = null;
                try
                {
                    if (ticket != generation) return;
                    bytes = store.Read(Entry);
                    if (ticket != generation) return;
                    if (IsImage) image = Decode(bytes, level, out size);
                    else
                    {
                        string excerpt = Normalize(bytes);
                        text = Excerpt(excerpt, 2, 250);
                        expanded = Excerpt(excerpt, 4, 512);
                    }
                }
                finally
                {
                    if (bytes != null) Array.Clear(bytes, 0, bytes.Length);
                    Slots.Release();
                }
            }
            catch (Exception)
            {
                text = Strings.T("记录无法读取");
                size = String.Empty;
                failed = true;
            }
            if (ticket != generation || ui.HasShutdownStarted) return;
            try
            {
                await ui.InvokeAsync(delegate
                {
                    if (ticket == generation) SetContent(text, image, size, failed, expanded);
                }, DispatcherPriority.Background).Task.ConfigureAwait(false);
            }
            catch (OperationCanceledException) { } // Dispatcher has shut down.
        }

        static string Normalize(byte[] data)
        {
            // Decode a bounded prefix once for both collapsed and focused previews.
            return Encoding.UTF8.GetString(data, 0, Math.Min(data.Length, 2048))
                .Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u2028', '\n')
                .Replace('\u2029', '\n').Replace('\u0085', '\n');
        }

        static string Excerpt(string s, int lines, int limit)
        {
            int cut = -1;
            for (int line = 0; line < lines; ++line)
            {
                cut = s.IndexOf('\n', cut + 1);
                if (cut < 0) break;
            }
            if (s.Length <= limit && cut < 0) return s;
            int n = Math.Min(limit - 1, cut < 0 ? s.Length : cut);
            if (n > 0 && Char.IsHighSurrogate(s[n-1])) n--;
            return s.Substring(0, n) + "…";
        }

        static int ReadBE(byte[] b, int p)
        {
            return (b[p] << 24) | (b[p+1] << 16) | (b[p+2] << 8) | b[p+3];
        }

        static ImageSource Decode(byte[] data, int level, out string dimensions)
        {
            if (!ClipboardCodec.IsPng(data)) throw new InvalidDataException();
            int w = ReadBE(data, 16), h = ReadBE(data, 20);
            if (w <= 0 || h <= 0 || w > 32768 || h > 32768 || (long)w * h > 16777216)
                throw new InvalidDataException();
            dimensions = w + " × " + h;
            double scale = Math.Min(1, Math.Min(600.0 * level / w, 240.0 * level / h));
            int width = Math.Max(1, (int)Math.Round(w * scale));
            int height = Math.Max(1, (int)Math.Round(h * scale));
            using (var stream = new MemoryStream(data, false))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bitmap.StreamSource = stream;
                bitmap.DecodePixelWidth = width;
                bitmap.DecodePixelHeight = height;
                bitmap.EndInit();
                // Detach the thumbnail from BitmapImage's original full-size stream.
                var bgra = new FormatConvertedBitmap(bitmap, PixelFormats.Pbgra32, null, 0);
                byte[] pixels = new byte[width * height * 4];
                bgra.CopyPixels(pixels, width * 4, 0);
                var result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32,
                    null, pixels, width * 4);
                result.Freeze();
                return result;
            }
        }
    }
}
