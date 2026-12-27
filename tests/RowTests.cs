using System;
using System.IO;
using System.Text;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using XClip;

class RowTests {
    static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var stop = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        stop.Tick += delegate { frame.Continue = false; stop.Stop(); };
        stop.Start();
        Dispatcher.PushFrame(frame);
    }
    static void Ensure(bool result, string name)
    {
        if (!result) throw new Exception(name);
        Console.WriteLine("OK: "+name);
    }
    [STAThread]
    static void Main()
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "row-" + Guid.NewGuid().ToString("N"));
        var store = new HistoryStore(folder);
        try {
            var entry = store.Add(false, Encoding.UTF8.GetBytes("第一行\r\n第二行 😍\n第三行"));
            var row = new ClipRow(entry, store);
            row.Marked = true;
            row.PropertyChanged += delegate { if(!dispatcher.CheckAccess()) throw new Exception("bad thread"); };
            row.Realize();
            row.Release();
            Pump(160);
            Ensure(row.Preview.Length == 0 && !row.Failed && row.Marked, "rapid release");
            row.Realize();
            Pump(450);
            Ensure(row.Preview == "第一行\n第二行 😍…" && row.Time.Length == 5, "two lines + emoji + time");
            Ensure(row.ExpandedPreview == "第一行\n第二行 😍\n第三行","focused text reveals full third line");
            row.Release();
            Ensure(row.ExpandedPreview.Length == 0 && row.Preview.Length == 0 && row.Marked, "release preserves selection");
            var cut = new ClipRow(store.Add(false, Encoding.UTF8.GetBytes(new string('字',248) + "😍后续")),store);
            cut.Realize();
            Pump(200);
            Ensure(cut.Preview.EndsWith("…") && cut.Preview.Length == 249 && cut.Preview[247] == '字', "surrogate cut");
            var dib = new byte[40 + 1920*1080*4];
            dib[0] = 40; dib[4] = 128; dib[5] = 7; dib[8] = 56; dib[9] = 4; dib[12] = 1; dib[14] = 32;
            for (int i = 40; i < dib.Length; i+=4) dib[i+2] = 255;
            var img = new ClipRow(store.Add(true, ClipboardCodec.FromDib(dib)),store);
            img.Realize();
            img.Release();
            img.Realize();
            Pump(800);
            var bm = img.Thumbnail as BitmapSource;
            Ensure(bm != null && bm.IsFrozen && bm.PixelWidth == 427 && bm.PixelHeight == 240 && img.Dimensions == "1920 × 1080", "safe aspect-ratio thumbnails after recycle");
            byte[] pixels = new byte[bm.PixelWidth * bm.PixelHeight * 4];
            bm.CopyPixels(pixels,bm.PixelWidth*4,0);
            Ensure(pixels[2] == 255 && pixels[3] == 255, "detached thumbnail data survives clearing input");
            img.Realize(2);
            Pump(700);
            bm = img.Thumbnail as BitmapSource;
            Ensure(bm != null && bm.PixelHeight == 480 && bm.PixelWidth == 853, "higher DPI preview on demand");
            img.Realize(3);
            img.Release();
            Pump(100);
            Ensure(img.Thumbnail == null && img.Dimensions.Length == 0, "thumbnail released");
            store.Delete(entry);
            row.Realize();
            Pump(300);
            Ensure(row.Failed && row.Preview == "记录无法读取", "missing file");
        }
        finally {
            foreach (var e in store.List()) store.Delete(e);
            Directory.Delete(folder);
        }
    }
}
