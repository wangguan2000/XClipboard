using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace XClip
{
    internal static class StoreTests
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception("Failed: " + message);
        }

        private static void CheckInvalid(HistoryStore store, ClipEntry entry)
        {
            try { store.Read(entry); }
            catch (CryptographicException) { return; }
            catch (InvalidDataException) { return; }
            throw new Exception("Invalid record was accepted");
        }

        private static void Main()
        {
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "store-test-" + Guid.NewGuid().ToString("N"));
            // The clip fits under MAX_PATH, but appending a GUID to its full
            // path for a temporary OCR file would exceed that limit.
            root = root.PadRight(175, 's');
            var store = new HistoryStore(root);
            try
            {
                Check(store.List().Count == 0 && store.SizeBytes() == 0, "fresh store");
                byte[] text = Encoding.UTF8.GetBytes("测试 👩🏿‍🎨 🦊\r\nA\tB alpha");
                byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a6P8AAAAASUVORK5CYII=");
                ClipEntry first = store.Add(false, text);
                var repeat = store.Add(false, text);
                Check(repeat.Id != first.Id && store.List().Count == 2, "one record per copy");
                store.Delete(repeat);
                ClipEntry second = store.Add(true, png);
                Check(store.SizeBytes() == first.SizeBytes + second.SizeBytes, "folder size");
                string profile;
                Check(store.WriteImageText(second,"test1","initial") &&
                    store.WriteImageText(second,"test2","updated") &&
                    store.ReadImageText(second,out profile)=="updated" && profile=="test2" &&
                    !Directory.EnumerateFiles(root,"*.part").Any(), "OCR cache in deep directory");
                Console.WriteLine("PASS OCR cache creation and atomic update in deep directory");
                string firstPath = Path.Combine(root, first.Id + ClipEntry.Extension);
                string secondPath = Path.Combine(root, second.Id + ClipEntry.Extension);
                byte[] ciphertext = File.ReadAllBytes(firstPath);
                Check(!Encoding.UTF8.GetString(ciphertext).Contains(Encoding.UTF8.GetString(text)), "no plaintext on disk");
                store = new HistoryStore(root);
                var again = store.Add(true, png);
                Check(again.Id != second.Id && store.List().Count == 3, "new image event after restart");
                store.Delete(again);
                var list = store.List();
                Check(list.Count == 2 && list[0].IsImage && !list[1].IsImage, "record order");
                Check(list[1].Created.Kind == DateTimeKind.Local && list[1].Created == first.Created, "timestamp");
                Check(store.Read(list[0]).SequenceEqual(png) && store.Read(list[1]).SequenceEqual(text), "round trip");
                store.Delete(second);
                Check(store.List().Count == 1 && !File.Exists(secondPath), "selective deletion");
                byte[] altered = (byte[])ciphertext.Clone();
                altered[altered.Length - 1] ^= 255;
                File.WriteAllBytes(firstPath, altered);
                CheckInvalid(store, first);
                ClipEntry replacement = store.Add(false, text);
                Check(first.Id != replacement.Id, "save after damaged record");
                string replacementPath = Path.Combine(root, replacement.Id + ClipEntry.Extension);
                File.WriteAllBytes(firstPath, File.ReadAllBytes(replacementPath));
                CheckInvalid(store, first);
                File.WriteAllBytes(firstPath, new byte[0]);
                CheckInvalid(store, first);
                File.WriteAllBytes(Path.Combine(root, "unrelated.xclip"), new byte[] { 1 });
                File.WriteAllBytes(firstPath + ".part", new byte[] { 2 });
                Check(store.List().Count == 2, "ignore unrelated and partial files");
                foreach (var item in store.List()) store.Delete(item);
                Check(store.List().Count == 0 && store.SizeBytes() == 2, "clear history only");
                Parallel.For(0, 30, i =>
                {
                    byte[] data = Encoding.UTF8.GetBytes("concurrent " + i);
                    var entry = store.Add(false, data);
                    Check(store.Read(entry).SequenceEqual(data), "thread-safe read");
                });
                Check(store.List().Count == 30, "concurrent adds");
                Parallel.ForEach(store.List(), item => store.Delete(item));
                Check(store.List().Count == 0, "concurrent deletes");
                Console.WriteLine("PASS: DPAPI, UTF8/emoji, PNG, restart, order, size, repeated events, tampering, isolation, deletes, concurrency");
            }
            finally
            {
                foreach (string file in Directory.GetFiles(root)) File.Delete(file);
                Directory.Delete(root);
            }
        }
    }
}
