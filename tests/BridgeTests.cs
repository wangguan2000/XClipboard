using System;
using System.IO;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XClip;

// Pure in-memory tests. No clipboard access, listener, hardware, network, or test data files.
internal static class BridgeTests
{
    static int passed;
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        ++passed;
    }

    static void Reject(Action test, string name)
    {
        try { test(); }
        catch (InvalidDataException) { ++passed; return; }
        throw new Exception("Accepted malformed data: " + name);
    }

    static void Set(byte[] a, int position, int value)
    {
        Buffer.BlockCopy(BitConverter.GetBytes(value), 0, a, position, 4);
    }

    static byte[] Pixels(byte[] png)
    {
        using (MemoryStream stream = new MemoryStream(png))
        {
            BitmapSource bitmap = new PngBitmapDecoder(stream, BitmapCreateOptions.IgnoreColorProfile,
                                                      BitmapCacheOption.OnLoad).Frames[0];
            BitmapSource bgra = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
            byte[] pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
            bgra.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
            return pixels;
        }
    }

    static byte[] MakeDib(int width, int height, int bpp, int payload)
    {
        byte[] dib = new byte[40 + payload];
        Set(dib, 0, 40);
        Set(dib, 4, width);
        Set(dib, 8, height);
        dib[12] = 1;
        dib[14] = (byte)bpp;
        return dib;
    }

    static void Main()
    {
        const string text = "你好，X剪贴板 👨‍👩‍👦 🌈\r\n常用表情 🙂\t   ⚡";
        byte[] utf8 = Encoding.UTF8.GetBytes(text);
        byte[] unicode = ClipboardCodec.ToUnicode(utf8);
        Check(unicode.Length == 2 * (text.Length + 1), "NUL terminator");
        Array.Resize(ref unicode, unicode.Length + 5);
        unicode[unicode.Length - 2] = 42;
        Check(Encoding.UTF8.GetString(ClipboardCodec.FromUnicode(unicode)) == text, "emoji/terminator");
        Check(ClipboardCodec.FromUnicode(new byte[] { 1 }).Length == 0, "odd length");

        byte[] source = MakeDib(1, 2, 24, 8);
        source[40] = 255; // blue, bottom; 1 byte row padding
        source[46] = 255; // red, top
        byte[] png = ClipboardCodec.FromDib(source);
        byte[] pixels = Pixels(png);
        Check(pixels[2] == 255 && pixels[4] == 255 && pixels[3] == 255, "24-bit bottom-up BGR");
        byte[] restored = ClipboardCodec.ToDib(png);
        Check(restored.Length == 48 && restored[40] == 255 && restored[46] == 255, "DIB round trip");
        Set(source, 8, -2);
        pixels = Pixels(ClipboardCodec.FromDib(source));
        Check(pixels[0] == 255 && pixels[6] == 255, "24-bit top-down BGR");

        source = MakeDib(1, 1, 32, 4);
        source[41] = 200;
        pixels = Pixels(ClipboardCodec.FromDib(source));
        Check(pixels[1] == 200 && pixels[3] == 255, "BI_RGB high byte ignored");

        source = MakeDib(1, 1, 32, 88);
        source[0] = 124;
        source[16] = 3;
        Set(source, 40, 0xff0000); Set(source, 44, 0xff00); Set(source, 48, 0xff);
        Set(source, 52, unchecked((int)0xff000000));
        source[126] = 255;
        source[127] = 128;
        byte[] alpha = ClipboardCodec.FromDib(source);
        Array.Resize(ref alpha, alpha.Length + 16);
        byte[] clean = ClipboardCodec.FromPng(alpha);
        pixels = Pixels(clean);
        Check(clean.Length < alpha.Length && pixels[2] == 255 && pixels[3] == 128, "V5 alpha and PNG trim");
        restored = ClipboardCodec.ToDib(clean);
        Check(restored[40] == 127 && restored[41] == 127 && restored[42] == 255, "legacy white background");

        source = MakeDib(1, 1, 1, 12);
        source[46] = 255; // palette index 1 is red
        source[48] = 128;
        Check(Pixels(ClipboardCodec.FromDib(source))[2] == 255, "indexed 1bpp");
        source = MakeDib(1, 1, 16, 16);
        source[16] = 3;
        Set(source, 40, 0xf800); Set(source, 44, 0x07e0); Set(source, 48, 0x001f);
        source[53] = 0xf8;
        Check(Pixels(ClipboardCodec.FromDib(source))[2] == 255, "RGB565");

        Reject(delegate { ClipboardCodec.FromDib(MakeDib(int.MaxValue, 2, 32, 16)); }, "oversize");
        Reject(delegate { ClipboardCodec.FromDib(MakeDib(1, int.MinValue, 32, 16)); }, "negative height");
        Reject(delegate { ClipboardCodec.FromDib(MakeDib(2, 2, 32, 15)); }, "truncated pixels");
        Reject(delegate { ClipboardCodec.FromDib(MakeDib(1, 1, 8, 32)); }, "truncated palette");
        Reject(delegate { ClipboardCodec.FromDib(MakeDib(1, 1, 2, 32)); }, "unsupported depth");
        Reject(delegate { ClipboardCodec.FromPng(new byte[33]); }, "bad PNG magic");
        png[16] = 127;
        Reject(delegate { ClipboardCodec.FromPng(png); }, "PNG dimensions");
        png[33] = 255;
        Reject(delegate { ClipboardCodec.FromPng(png); }, "PNG length");

        // Simulate a 4K screenshot on the MTA worker used by the bridge.
        source = MakeDib(3840, 2160, 32, 3840 * 2160 * 4);
        source[40] = source[source.Length - 2] = 255;
        restored = ClipboardCodec.ToDib(ClipboardCodec.FromDib(source));
        Check(restored[40] == 255 && restored[restored.Length - 1] == 255, "4K capture and restore");
        Console.WriteLine("Clipboard codec: " + passed + " passed.");
    }
}
