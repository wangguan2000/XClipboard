using System;
using System.IO;
using XClip;

internal static class ThemeTests
{
    static void Check(bool passed, string name)
    {
        if (!passed) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static void Main()
    {
        var home = Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            "prefs-" + Guid.NewGuid().ToString("N"))).FullName;
        string path = Path.Combine(home, "preferences.dat");
        try {
            var prefs = new Options(home);
            Check(prefs.Appearance == 2 && prefs.Language == 0 && !File.Exists(path), "initial system theme and Chinese");
            File.WriteAllBytes(path, new byte[]{1,6,75,1,0});
            prefs = new Options(home);
            Check(prefs.Appearance == 2 && prefs.Language == 0 && prefs.WinV && !prefs.AutoPaste &&
                prefs.Shortcut == "Ctrl + Shift + K" && File.ReadAllBytes(path).Length == 5, "read v1 without rewriting");
            for (int mode=0; mode<3; ++mode) {
                for (int lang=0; lang<4; ++lang) {
                    prefs.Appearance = mode;
                    prefs.Language = lang;
                    if (!prefs.Save()) throw new Exception("save v2");
                    prefs = new Options(home);
                    if (prefs.Appearance != mode || prefs.Language != lang ||
                        prefs.Shortcut != "Ctrl + Shift + K" || !prefs.WinV || prefs.AutoPaste)
                        throw new Exception("v2 round trip");
                }
            }
            Check(Directory.GetFiles(home).Length == 1 && File.ReadAllBytes(path).Length == 7, "all 12 theme-language combinations");
            prefs.Language = -1;
            Check(!prefs.Save() && new Options(home).Language == 3, "invalid selection preserves previous file");
            File.WriteAllBytes(path, new byte[]{2,6,75,1,0,9,3});
            prefs = new Options(home);
            Check(prefs.Appearance == 2 && prefs.Language == 3, "invalid theme falls back independently");
            File.WriteAllBytes(path, new byte[]{2,6,75,1,0,1,255});
            prefs = new Options(home);
            Check(prefs.Appearance == 1 && prefs.Language == 0, "invalid language falls back independently");
            foreach (var broken in new byte[][] {
                new byte[0], new byte[]{2,6,75,1,0}, new byte[]{1,6,75,1,0,1,1},
                new byte[]{3,6,75,1,0,0,0}, new byte[]{2,2,86,1,0,0,2}, new byte[]{2,6,75,1,3,1,1}
            }) {
                File.WriteAllBytes(path, broken);
                prefs = new Options(home);
                if (prefs.Appearance != 2 || prefs.Language != 0 || prefs.WinV || !prefs.AutoPaste ||
                    prefs.Shortcut != "Ctrl + Alt + V") throw new Exception("bad settings accepted");
            }
            Check(true, "invalid version, length, key and flags fall back safely");
            Check(SystemTheme.IsChange(0x1a) && SystemTheme.IsChange(0x31a) &&
                  SystemTheme.IsChange(0x320) && SystemTheme.IsChange(0x15) &&
                  !SystemTheme.IsChange(0x31d) && !SystemTheme.IsChange(0x312), "theme notifications");
            foreach (bool dark in new bool[] {false,true,false}) {
                if (SystemTheme.Resolve(0,dark) || !SystemTheme.Resolve(1,dark) ||
                    SystemTheme.Resolve(2,dark) != dark) throw new Exception("theme resolution");
            }
            Check(true, "system light to dark to light and fixed modes");
        } finally {
            File.Delete(path);
            Directory.Delete(home);
        }
    }
}
