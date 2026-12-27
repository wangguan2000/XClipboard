using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace XClip
{
    // Use only known HGLOBAL formats. Never ask OLE to materialize arbitrary data objects.
    internal sealed class ClipboardBridge : IDisposable
    {
        const uint UnicodeText = 13, Dib = 8, DibV5 = 17;
        const int MiB = 1024 * 1024;
        readonly uint png, mimePng, exclude, history, confidential;
        readonly IntPtr window;
        readonly Dispatcher ui;
        readonly Action<bool, byte[]> captured;
        readonly Action<string> error;
        readonly object gate = new object();
        readonly Queue<Raw> queue = new Queue<Raw>();
        readonly Queue<Ready> ready = new Queue<Ready>();
        int readyBytes;
        bool finishing;
        volatile bool disposed;
        bool readRequested, reading, converting, writing;
        int queuedBytes;
        uint lastRead;

        internal ClipboardBridge(IntPtr window, Action<bool, byte[]> onCapture, Action<string> onError)
        {
            this.window = window;
            ui = Dispatcher.CurrentDispatcher;
            captured = onCapture;
            error = onError;
            png = Register("PNG");
            mimePng = Register("image/png");
            exclude = Register("ExcludeClipboardContentFromMonitorProcessing");
            history = Register("CanIncludeInClipboardHistory");
            confidential = Register("Clipboard Viewer Ignore");
            if (window == IntPtr.Zero || !AddClipboardFormatListener(window))
                throw new InvalidOperationException("无法监听系统剪贴板");
        }

        static uint Register(string name)
        {
            uint format = RegisterClipboardFormat(name);
            if (format == 0) throw new InvalidOperationException("无法注册剪贴板格式");
            return format;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (!finishing) RemoveClipboardFormatListener(window);
            lock (gate) { queue.Clear(); ready.Clear(); queuedBytes = readyBytes = 0; }
        }

        sealed class Ready { internal bool Image; internal byte[] Bytes; }

        void Publish(bool image, byte[] bytes)
        {
            lock (gate)
            {
                if (disposed) return;
                if (readyBytes + bytes.Length > 96 * MiB || ready.Count >= 256)
                {
                    Report("复制过于频繁，未保存此条记录");
                    return;
                }
                ready.Enqueue(new Ready { Image = image, Bytes = bytes });
                readyBytes += bytes.Length;
            }
            Dispatch(Deliver);
        }

        void Deliver()
        {
            Ready next;
            lock (gate)
            {
                if (ready.Count == 0) return;
                next = ready.Dequeue();
                readyBytes -= next.Bytes.Length;
            }
            captured(next.Image, next.Bytes);
        }

        // Stop accepting notifications, then give any current image conversion
        // a bounded chance to finish. Deliver posted items on this UI thread
        // without pumping unrelated keyboard, activation or paste messages.
        internal void Finish(int budgetMs)
        {
            if (disposed || finishing) return;
            RemoveClipboardFormatListener(window);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            lock (gate)
            {
                finishing = true;
                while (reading || converting)
                {
                    int ms = budgetMs - (int)timer.ElapsedMilliseconds;
                    if (ms <= 0) break;
                    Monitor.Wait(gate, ms);
                }
            }
            for (;;)
            {
                lock (gate) { if (ready.Count == 0) break; }
                Deliver();
            }
        }

        void Dispatch(Action action)
        {
            if (disposed || ui.HasShutdownStarted) return;
            ui.BeginInvoke(new Action(delegate { if (!disposed) action(); }));
        }

        void Report(string message)
        {
            Dispatch(delegate { error(message); });
        }

        // Only coalesce wake-ups, never spend time waiting for a clipboard owner on the UI thread.
        internal void OnChanged()
        {
            lock (gate)
            {
                if (disposed || finishing) return;
                readRequested = true;
                if (reading) return;
                reading = true;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                while (true)
                {
                    lock (gate)
                    {
                        if (disposed || !readRequested) { reading = false; Monitor.PulseAll(gate); return; }
                        readRequested = false;
                    }
                    try
                    {
                        Raw item = Read();
                        if (item != null) Enqueue(item);
                    }
                    catch (InvalidDataException) { Report("内容过大，未保存此条记录"); }
                    catch (Exception) { Report("读取剪贴板失败"); }
                }
            });
        }

        bool Open(IntPtr owner)
        {
            for (int i = 0; i < 10 && !disposed; ++i)
            {
                if (OpenClipboard(owner)) return true;
                Thread.Sleep(Math.Min(10 * (i + 1), 80));
            }
            Report("剪贴板被占用，请重试");
            return false;
        }

        sealed class Raw
        {
            internal uint Format;
            internal byte[] Bytes;
        }

        Raw Read()
        {
            if (!Open(IntPtr.Zero)) return null;
            try
            {
                uint current = GetClipboardSequenceNumber();
                if (current != 0 && lastRead == current) return null;
                if (GetClipboardOwner() == window || IsClipboardFormatAvailable(exclude) ||
                    IsClipboardFormatAvailable(confidential))
                    return null;
                if (IsClipboardFormatAvailable(history))
                {
                    byte[] flag = CopyGlobal(history, 1024);
                    if (flag == null || flag.Length < 4 || BitConverter.ToUInt32(flag, 0) != 1) return null;
                }

                // Prefer an explicit lossless image, then text (Office also offers a bitmap of text).
                bool v5 = PreferV5();
                foreach (uint format in new uint[] { png, mimePng, UnicodeText, v5 ? DibV5 : Dib, v5 ? Dib : DibV5 })
                {
                    if (!IsClipboardFormatAvailable(format)) continue;
                    int max = format == UnicodeText ? 8 * MiB :
                              format == Dib || format == DibV5 ? 65 * MiB : 64 * MiB;
                    byte[] data = CopyGlobal(format, max);
                    if (data == null) continue;
                    if ((format == png || format == mimePng) && !ClipboardCodec.IsPng(data)) continue;
                    if (format == UnicodeText && (data.Length < 2 || (data[0] | data[1]) == 0)) continue;
                    // Rendering a delayed format may itself change the sequence number.
                    lastRead = GetClipboardSequenceNumber();
                    return new Raw { Format = format, Bytes = data };
                }
                return null;
            }
            finally { CloseClipboard(); }
        }

        // Windows synthesizes either DIB from the other. Prefer the original to keep explicit alpha.
        static bool PreferV5()
        {
            for (uint f = EnumClipboardFormats(0); f != 0; f = EnumClipboardFormats(f))
            {
                if (f == DibV5) return true;
                if (f == Dib) return false;
            }
            return false;
        }

        static byte[] CopyGlobal(uint format, int max)
        {
            IntPtr handle = GetClipboardData(format);
            if (handle == IntPtr.Zero) return null;
            ulong length = GlobalSize(handle).ToUInt64();
            if (length == 0) return null;
            if (length > (ulong)max) throw new InvalidDataException();
            IntPtr source = GlobalLock(handle);
            if (source == IntPtr.Zero) return null;
            try
            {
                byte[] bytes = new byte[(int)length];
                Marshal.Copy(source, bytes, 0, bytes.Length);
                return bytes;
            }
            finally { GlobalUnlock(handle); }
        }

        // Release the native clipboard before converting images. Keep conversions in copy order.
        void Enqueue(Raw item)
        {
            lock (gate)
            {
                if (disposed) return;
                if (queuedBytes + item.Bytes.Length > 80 * MiB || queue.Count >= 256)
                {
                    Report("复制过于频繁，未保存此条记录");
                    return;
                }
                queue.Enqueue(item);
                queuedBytes += item.Bytes.Length;
                if (converting) return;
                converting = true;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                while (true)
                {
                    Raw next;
                    lock (gate)
                    {
                        if (disposed || queue.Count == 0) { converting = false; Monitor.PulseAll(gate); return; }
                        next = queue.Dequeue();
                        queuedBytes -= next.Bytes.Length;
                    }
                    try
                    {
                        bool image = next.Format != UnicodeText;
                        byte[] bytes = !image ? ClipboardCodec.FromUnicode(next.Bytes) :
                            next.Format == Dib || next.Format == DibV5 ? ClipboardCodec.FromDib(next.Bytes) :
                            ClipboardCodec.FromPng(next.Bytes);
                        if (bytes.Length != 0) Publish(image, bytes);
                    }
                    catch (Exception) { Report("图片过大或格式不支持，未保存"); }
                }
            });
        }

        internal void Write(bool isImage, byte[] data, Action<bool> onComplete)
        {
            WriteIfUnchanged(isImage,data,GetClipboardSequenceNumber(),onComplete);
        }

        internal void WriteIfUnchanged(bool isImage, byte[] data, uint expected, Action<bool> onComplete)
        {
            lock (gate)
            {
                if (disposed) return;
                if (writing) { Dispatch(delegate { onComplete(false); }); return; }
                writing = true;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                try
                {
                    // Finish all potentially expensive work before opening or emptying the clipboard.
                    byte[] primary = isImage ? data : ClipboardCodec.ToUnicode(data);
                    byte[] fallback = isImage ? ClipboardCodec.ToDib(data) : null;
                    try
                    {
                        using (Block marker = new Block(BitConverter.GetBytes(1)))
                        using (Block main = new Block(primary))
                        using (Block bitmap = isImage ? new Block(fallback) : null)
                        {
                            if (Open(window))
                            {
                                try
                                {
                                    if (!disposed && expected == GetClipboardSequenceNumber() &&
                                        EmptyClipboard() && marker.GiveToSystem(exclude))
                                    {
                                        ok = main.GiveToSystem(isImage ? png : UnicodeText);
                                        if (bitmap != null) ok |= bitmap.GiveToSystem(Dib);
                                    }
                                }
                                finally { CloseClipboard(); }
                            }
                        }
                    }
                    finally
                    {
                        if (!isImage) Array.Clear(primary,0,primary.Length);
                        if (fallback!=null) Array.Clear(fallback,0,fallback.Length);
                    }
                }
                catch (Exception) { Report("无法将记录写入剪贴板"); }
                finally
                {
                    // CloseClipboard can add synthesized formats and change the sequence number.
                    // Keep the write gate closed until the UI verifies ownership before auto-paste.
                    Dispatch(delegate
                    {
                        lock (gate) { writing = false; }
                        onComplete(ok && GetClipboardOwner() == window);
                    });
                }
            });
        }

        // SetClipboardData takes ownership only on success.
        sealed class Block : IDisposable
        {
            IntPtr handle;
            internal Block(byte[] bytes)
            {
                handle = GlobalAlloc(0x42, (UIntPtr)bytes.Length); // GMEM_MOVEABLE | GMEM_ZEROINIT
                if (handle == IntPtr.Zero) throw new OutOfMemoryException();
                try
                {
                    IntPtr p = GlobalLock(handle);
                    if (p == IntPtr.Zero) throw new OutOfMemoryException();
                    try { Marshal.Copy(bytes, 0, p, bytes.Length); }
                    finally { GlobalUnlock(handle); }
                }
                catch { Dispose(); throw; }
            }
            internal bool GiveToSystem(uint format)
            {
                if (SetClipboardData(format, handle) == IntPtr.Zero) return false;
                handle = IntPtr.Zero;
                return true;
            }
            public void Dispose()
            {
                if (handle != IntPtr.Zero) GlobalFree(handle);
                handle = IntPtr.Zero;
            }
        }

        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
        [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
        [DllImport("user32.dll")] static extern uint EnumClipboardFormats(uint last);
        [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr h);
        [DllImport("user32.dll")] static extern bool CloseClipboard();
        [DllImport("user32.dll")] static extern bool EmptyClipboard();
        [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32.dll")] static extern IntPtr SetClipboardData(uint format, IntPtr data);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags, UIntPtr size);
        [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr mem);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr mem);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr mem);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr mem);
    }

    internal static class ClipboardCodec
    {
        internal static byte[] FromUnicode(byte[] littleEndian)
        {
            int n = 0;
            while (n + 1 < littleEndian.Length && (littleEndian[n] | littleEndian[n+1]) != 0) n += 2;
            return Encoding.Convert(Encoding.Unicode, Encoding.UTF8, littleEndian, 0, n);
        }

        internal static byte[] ToUnicode(byte[] utf8)
        {
            return Encoding.Unicode.GetBytes(Encoding.UTF8.GetString(utf8) + "\0");
        }

        static void Dimensions(int width, int height)
        {
            if (width <= 0 || height <= 0 || width > 32768 || height > 32768 ||
                (long)width * height > 16777216) throw new InvalidDataException();
        }

        static uint BigEndian(byte[] data, int offset)
        {
            return ((uint)data[offset] << 24) | ((uint)data[offset+1] << 16) |
                   ((uint)data[offset+2] << 8) | data[offset+3];
        }

        internal static bool IsPng(byte[] data)
        {
            return data.Length >= 33 && BigEndian(data, 0) == 0x89504e47 && BigEndian(data, 4) == 0x0d0a1a0a &&
                   BigEndian(data, 8) == 13 && BigEndian(data, 12) == 0x49484452;
        }

        internal static BitmapSource Decode(byte[] png)
        {
            if (!IsPng(png)) throw new InvalidDataException();
            Dimensions((int)BigEndian(png, 16), (int)BigEndian(png, 20));
            using (MemoryStream stream = new MemoryStream(png, false))
            {
                PngBitmapDecoder decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.IgnoreColorProfile,
                                                                BitmapCacheOption.OnLoad);
                BitmapSource source = decoder.Frames[0];
                Dimensions(source.PixelWidth, source.PixelHeight);
                return source;
            }
        }

        // Keep PNG pixels and transparency, strip optional metadata and HGLOBAL padding.
        internal static byte[] FromPng(byte[] data)
        {
            if (!IsPng(data)) throw new InvalidDataException();
            int end = 8;
            for (int start = 8; start <= data.Length - 12; )
            {
                uint size = BigEndian(data, start);
                if (size > data.Length - start - 12) throw new InvalidDataException();
                uint kind = BigEndian(data, start + 4);
                int chunk = (int)size + 12;
                // IHDR, PLTE, IDAT, IEND and tRNS. No ancillary profiles, text or private chunks.
                if (start == 8 || kind == 0x504c5445 || kind == 0x49444154 ||
                    kind == 0x49454e44 || kind == 0x74524e53)
                {
                    if (end != start) Buffer.BlockCopy(data, start, data, end, chunk);
                    end += chunk;
                }
                if (kind == 0x49454e44)
                {
                    Array.Resize(ref data, end);
                    Decode(data);
                    return data;
                }
                start += chunk;
            }
            throw new InvalidDataException();
        }

        // Parse bounded, uncompressed DIBs directly. Never open linked profiles or embedded codecs.
        internal static byte[] FromDib(byte[] data)
        {
            if (data.Length < 40) throw new InvalidDataException();
            int header = BitConverter.ToInt32(data, 0);
            if ((header != 40 && header != 52 && header != 56 && header != 108 && header != 124) ||
                header > data.Length || BitConverter.ToUInt16(data, 12) != 1) throw new InvalidDataException();
            int width = BitConverter.ToInt32(data, 4);
            int rows = BitConverter.ToInt32(data, 8);
            if (rows == int.MinValue) throw new InvalidDataException();
            int height = Math.Abs(rows);
            Dimensions(width, height);
            int bits = BitConverter.ToUInt16(data, 14);
            int compression = BitConverter.ToInt32(data, 16);
            int offset = header;
            int colors = BitConverter.ToInt32(data, 32);
            if (colors < 0 || colors > 65536) throw new InvalidDataException();
            BitmapPalette palette = null;
            PixelFormat format;
            if (compression == 0)
            {
                switch (bits)
                {
                    case 32: format = PixelFormats.Bgr32; break; // unused high byte is not alpha
                    case 24: format = PixelFormats.Bgr24; break;
                    case 16: format = PixelFormats.Bgr555; break;
                    case 8: format = PixelFormats.Indexed8; break;
                    case 4: format = PixelFormats.Indexed4; break;
                    case 1: format = PixelFormats.Indexed1; break;
                    default: throw new InvalidDataException();
                }
                if (bits <= 8)
                {
                    if (colors == 0) colors = 1 << bits;
                    if (colors > (1 << bits) || offset + 4 * colors > data.Length) throw new InvalidDataException();
                    List<Color> shades = new List<Color>();
                    for (int i = 0; i < colors; ++i)
                    {
                        int p = offset + 4 * i;
                        shades.Add(Color.FromRgb(data[p+2], data[p+1], data[p]));
                    }
                    palette = new BitmapPalette(shades);
                }
            }
            else if (compression == 3 || compression == 6)
            {
                if (header == 40) offset += compression == 3 ? 12 : 16;
                if (offset > data.Length) throw new InvalidDataException();
                uint r = BitConverter.ToUInt32(data, 40), g = BitConverter.ToUInt32(data, 44),
                     b = BitConverter.ToUInt32(data, 48);
                if (bits == 32 && r == 0xff0000 && g == 0xff00 && b == 0xff)
                    format = offset >= 56 && BitConverter.ToUInt32(data, 52) == 0xff000000 ?
                             PixelFormats.Bgra32 : PixelFormats.Bgr32;
                else if (bits == 16 && r == 0xf800 && g == 0x7e0 && b == 0x1f) format = PixelFormats.Bgr565;
                else if (bits == 16 && r == 0x7c00 && g == 0x3e0 && b == 0x1f) format = PixelFormats.Bgr555;
                else throw new InvalidDataException();
            }
            else throw new InvalidDataException();

            offset += colors * 4;
            int stride = ((width * bits + 31) / 32) * 4;
            if (offset + stride * height > data.Length) throw new InvalidDataException();
            byte[] pixels = new byte[stride * height];
            for (int y = 0; y < height; y++)
                Buffer.BlockCopy(data, offset + (rows > 0 ? height-1-y : y) * stride, pixels, y * stride, stride);
            BitmapSource bitmap = BitmapSource.Create(width, height, 96, 96, format, palette, pixels, stride);
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (MemoryStream stream = new MemoryStream())
            {
                encoder.Save(stream);
                if (stream.Length > 64 * 1024 * 1024) throw new InvalidDataException();
                return stream.ToArray();
            }
        }

        // PNG is the primary paste format. Composite over white for older opaque DIB consumers.
        internal static byte[] ToDib(byte[] png)
        {
            BitmapSource src = Decode(png);
            int w = src.PixelWidth, h = src.PixelHeight;
            BitmapSource bgra = new FormatConvertedBitmap(src, PixelFormats.Pbgra32, null, 0);
            int stride = (w * 3 + 3) & ~3;
            byte[] dib = new byte[40 + stride * h];
            dib[0] = 40;
            Buffer.BlockCopy(BitConverter.GetBytes(w), 0, dib, 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(h), 0, dib, 8, 4);
            dib[12] = 1;
            dib[14] = 24;
            Buffer.BlockCopy(BitConverter.GetBytes(stride * h), 0, dib, 20, 4);
            byte[] row = new byte[w * 4];
            for (int y = 0; y < h; y++)
            {
                bgra.CopyPixels(new System.Windows.Int32Rect(0, y, w, 1), row, row.Length, 0);
                int p = 40 + (h-1-y) * stride;
                for (int j = 0; j < row.Length; j += 4)
                {
                    int white = 255 - row[j+3];
                    dib[p++] = (byte)(row[j] + white);
                    dib[p++] = (byte)(row[j+1] + white);
                    dib[p++] = (byte)(row[j+2] + white);
                }
            }
            return dib;
        }
    }
}
