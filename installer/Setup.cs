using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("X剪贴板 安装程序")]
[assembly: AssemblyProduct("X剪贴板")]
[assembly: AssemblyVersion("1.4.2.0")]
[assembly: AssemblyFileVersion("1.4.2.0")]

namespace XClipSetup
{
    internal static class Setup
    {
        const string Name = "X剪贴板";
        const string RegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\XClip.682C64B4-3100-4B52-8542-15BD41CD620D";
        const string Startup = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string AppMutex = @"Local\XClip.Desktop.1";
        static readonly string Self = Assembly.GetExecutingAssembly().Location;
        static string Root, AppFile, Uninstaller, UserData;
        static int language, appearance = 2;

        static string T(string zh, string en, string ja, string ko)
        {
            return language == 1 ? en : language == 2 ? ja : language == 3 ? ko : zh;
        }

        // Existing user settings may influence setup. Do not create or modify them here.
        static void ReadPreferences()
        {
            language = 0;
            appearance = 2;
            try
            {
                CheckPath(UserData);
                string path = Path.Combine(UserData, "preferences.dat");
                CheckPath(path);
                using (var f = File.OpenRead(path))
                {
                    if (f.Length != 7 || f.ReadByte() != 2) return;
                    f.Position = 5;
                    int a = f.ReadByte(), l = f.ReadByte();
                    if (a >= 0 && a <= 2) appearance = a;
                    if (l >= 0 && l <= 3) language = l;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
        }

        static bool Dark()
        {
            if (appearance != 2) return appearance == 1;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return key != null && object.Equals(key.GetValue("AppsUseLightTheme"), 0);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            return false;
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                var local = Folder(Environment.SpecialFolder.LocalApplicationData);
                Root = Path.Combine(local, "Programs", "XClip");
                AppFile = Path.Combine(Root, "XClip.exe");
                Uninstaller = Path.Combine(Root, "Uninstall.exe");
                UserData = Path.Combine(local, "XClip");
                ReadPreferences();
                bool removing = Same(Self, Uninstaller);
                if (args.Length != 0 && !(removing && args.Length == 1 && args[0] == "--uninstall"))
                    throw new InvalidOperationException(T("请直接双击安装包，或从 Windows 设置中的“已安装的应用”卸载。",
                        "Open the installer directly or uninstall from Installed apps in Windows Settings.",
                        "インストーラーを直接開くか、Windows の設定にある「インストールされているアプリ」から削除してください。",
                        "설치 파일을 직접 열거나 Windows 설정의 설치된 앱에서 제거하세요."));
                bool done = false;
                var app = new Application();
                var window = CreateDialog(removing, delegate { done = true; });
                app.Run(window);
                return done ? 0 : 1;
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, Name, MessageBoxButton.OK, MessageBoxImage.Warning);
                return 2;
            }
        }

        static bool Same(string first, string second)
        {
            return string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
        }

        static string Folder(Environment.SpecialFolder folder)
        {
            string path = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\") ||
                new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network)
                throw new IOException(T("请检查 Windows 本地文件夹位置。", "Check your local Windows folder location.",
                    "Windows のローカルフォルダーを確認してください。", "Windows 로컬 폴더 위치를 확인하세요.") + "\n" + folder);
            return path;
        }

        static void CheckPath(string path)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException(T("为保护已有文件，无法写入链接或重定向的位置。", "Cannot write to a link or redirected path.",
                        "リンク先またはリダイレクト先に書き込めません。", "링크 또는 리디렉션된 위치에 쓸 수 없습니다.") + "\n" + path);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }

        static string Hash(byte[] data)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(data));
        }

        static void CheckOwner(string path, RegistryKey registration, string value)
        {
            CheckPath(path);
            if (!File.Exists(path)) return;
            var expected = registration == null ? null : registration.GetValue(value) as string;
            if (expected != null)
            {
                using (var s = File.OpenRead(path))
                using (var sha = SHA256.Create())
                    if (Convert.ToBase64String(sha.ComputeHash(s)) == expected) return;
            }
            throw new IOException(T("文件已更改或不属于本安装程序，已停止操作。请先检查文件。",
                "The file has changed or belongs to another app. Check it before continuing.",
                "変更されたファイル、または別のアプリのファイルです。続行する前に確認してください。",
                "변경되었거나 다른 앱에 속한 파일입니다. 계속하기 전에 확인하세요.") + "\n" + path);
        }

        static byte[] Payload()
        {
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("XClip.exe"))
            using (var bytes = new MemoryStream())
            {
                if (input == null || input.Length == 0)
                    throw new IOException(T("安装包缺少程序文件，请使用完整安装包。", "The app file is missing. Use the complete installer.",
                        "アプリのファイルがありません。完全なインストーラーを使用してください。", "앱 파일이 없습니다. 전체 설치 파일을 사용하세요."));
                input.CopyTo(bytes);
                return bytes.ToArray();
            }
        }

        // Explorer may observe the short-lived staging name but miss the final
        // rename. Notify it about committed shortcuts only, including repairs.
        enum LinkChange { None = 0, Created = 0x0002, Deleted = 0x0004, Updated = 0x2000 }
        const uint PathW = 0x0005, Flush = 0x1000; // SHCNF_PATHW | SHCNF_FLUSH

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern void SHChangeNotify(int eventId, uint flags, string path, IntPtr unused);

        internal static void Apply(bool removing, bool desktop, Action<int, uint, string, IntPtr> notify)
        {
            bool created;
            using (var gate = new Mutex(false, AppMutex, out created))
            {
                if (!created)
                    throw new InvalidOperationException(T("X剪贴板正在运行。请右键单击任务栏托盘图标，选择“退出”后再试。",
                        "X Clipboard is running. Right-click its system tray icon, choose Exit, and try again.",
                        "Xクリップボードは実行中です。タスクトレイのアイコンを右クリックして終了し、再試行してください。",
                        "X 클립보드가 실행 중입니다. 시스템 트레이 아이콘을 우클릭하여 종료한 후 다시 시도하세요."));

                string programs = Path.GetDirectoryName(Root);
                CheckPath(programs);
                CheckPath(Root);
                using (var registration = Registry.CurrentUser.OpenSubKey(RegPath))
                {
                    if (removing && registration == null)
                        throw new IOException(T("没有找到当前用户的安装记录。", "No installation found for this user.",
                            "このユーザーのインストール情報が見つかりません。", "현재 사용자의 설치 기록을 찾을 수 없습니다."));
                    if (registration != null && !Same(registration.GetValue("InstallLocation") as string, Root))
                        throw new IOException(T("安装位置与注册信息不符，已停止操作。", "The installation path differs from the registered location.",
                            "インストール先が登録情報と一致しません。", "설치 경로가 등록된 위치와 다릅니다."));
                    CheckOwner(AppFile, registration, "AppHash");
                    CheckOwner(Uninstaller, registration, "SetupHash");
                }

                string menu = Path.Combine(Folder(Environment.SpecialFolder.Programs), Name + ".lnk");
                string desk = null;
                if (desktop || removing)
                {
                    try { desk = Path.Combine(Folder(Environment.SpecialFolder.DesktopDirectory), Name + ".lnk"); }
                    catch (IOException) { if (!removing) throw; }
                }

                LinkChange menuChange, deskChange = LinkChange.None;
                using (var changes = new Changes())
                {
                    if (removing)
                    {
                        menuChange = RemoveLink(changes, menu);
                        if (desk != null) deskChange = RemoveLink(changes, desk);
                        if (File.Exists(AppFile)) changes.RemoveFile(AppFile);
                        // The running uninstaller cannot normally be deleted. Move just that
                        // registered file to the user's local temp directory, never run a script.
                        string temp = Path.Combine(Path.GetDirectoryName(UserData), "Temp");
                        CheckPath(temp);
                        Directory.CreateDirectory(temp);
                        changes.MoveSelf(Uninstaller, temp);
                        Unregister();
                    }
                    else
                    {
                        var payload = Payload();
                        var setup = File.ReadAllBytes(Self);
                        Directory.CreateDirectory(Root);
                        changes.PutFile(AppFile, payload);
                        changes.PutFile(Uninstaller, setup);
                        menuChange = AddLink(changes, menu);
                        if (desktop) deskChange = AddLink(changes, desk);
                        Register(payload, setup);
                    }
                    changes.Commit();
                }
                if (menuChange != LinkChange.None)
                    notify((int)menuChange, PathW | Flush, menu, IntPtr.Zero);
                if (deskChange != LinkChange.None)
                    notify((int)deskChange, PathW | Flush, desk, IntPtr.Zero);
                if (removing)
                {
                    // Never recurse. Leave any other files or directories alone.
                    try { Directory.Delete(Root, false); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        static void Register(byte[] payload, byte[] setup)
        {
            var values = new Dictionary<string, object> {
                { "DisplayName", Name }, { "DisplayVersion", "1.4.2" }, { "InstallLocation", Root },
                { "DisplayIcon", "\"" + AppFile + "\",0" },
                { "UninstallString", "\"" + Uninstaller + "\" --uninstall" },
                { "NoModify", 1 }, { "NoRepair", 1 },
                { "EstimatedSize", (payload.Length + setup.Length + 1023) / 1024 },
                { "AppHash", Hash(payload) }, { "SetupHash", Hash(setup) }
            };
            using (var key = Registry.CurrentUser.CreateSubKey(RegPath))
            {
                var old = new Dictionary<string, object>();
                try
                {
                    foreach (var pair in values)
                    {
                        old.Add(pair.Key, key.GetValue(pair.Key, null, RegistryValueOptions.DoNotExpandEnvironmentNames));
                        key.SetValue(pair.Key, pair.Value);
                    }
                }
                catch
                {
                    foreach (var pair in old)
                        if (pair.Value == null) key.DeleteValue(pair.Key, false);
                        else key.SetValue(pair.Key, pair.Value);
                    if (key.ValueCount == 0) Registry.CurrentUser.DeleteSubKey(RegPath, false);
                    throw;
                }
            }
        }

        static void Unregister()
        {
            using (var run = Registry.CurrentUser.OpenSubKey(Startup, true))
            {
                string own = "\"" + AppFile + "\" --startup";
                bool startup = run != null && Same(run.GetValue("XClip", null,
                    RegistryValueOptions.DoNotExpandEnvironmentNames) as string, own);
                if (startup) run.DeleteValue("XClip", false);
                try { Registry.CurrentUser.DeleteSubKey(RegPath, false); }
                catch
                {
                    if (startup) run.SetValue("XClip", own);
                    throw;
                }
            }
        }

        // Rename staged files in their original directory so a failed update can roll back.
        internal sealed class Changes : IDisposable
        {
            readonly Stack<Action> undo = new Stack<Action>();
            readonly List<string> retired = new List<string>();
            static string Temp(string directory)
            {
                return Path.Combine(directory, "XClip-" + Guid.NewGuid().ToString("N") + ".tmp");
            }

            public void PutFile(string target, byte[] data)
            {
                string dir = Path.GetDirectoryName(target);
                string staging = Temp(dir);
                using (var f = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    undo.Push(delegate { File.Delete(staging); });
                    f.Write(data, 0, data.Length);
                    f.Flush(true);
                }
                if (File.Exists(target))
                {
                    string previous = Temp(dir);
                    File.Replace(staging, target, previous);
                    retired.Add(previous);
                    undo.Push(delegate { File.Replace(previous, target, null); });
                }
                else AddFile(staging, target);
            }

            public void AddFile(string staged, string target)
            {
                File.Move(staged, target);
                undo.Push(delegate { File.Delete(target); });
            }

            public void RemoveFile(string target)
            {
                MoveSelf(target, Path.GetDirectoryName(target));
            }

            public void MoveSelf(string original, string temporaryDirectory)
            {
                string staged = Temp(temporaryDirectory);
                File.Move(original, staged);
                undo.Push(delegate { File.Move(staged, original); });
                retired.Add(staged);
            }

            public void Commit()
            {
                undo.Clear();
                foreach (var path in retired)
                    try { File.Delete(path); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
            }

            public void Dispose()
            {
                while (undo.Count != 0)
                    try { undo.Pop()(); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
            }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLink
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, IntPtr data, uint flags);
            void GetIDList(out IntPtr result);
            void SetIDList(IntPtr value);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int length);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int length);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int command);
            void SetShowCmd(int command);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder icon, int length, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }

        static bool OwnLink(string path)
        {
            if (!File.Exists(path)) return false;
            IShellLink link = (IShellLink)new ShellLink();
            try
            {
                CheckPath(path);
                ((IPersistFile)link).Load(path, 0);
                var target = new StringBuilder(32768);
                var desc = new StringBuilder(256);
                var args = new StringBuilder(2048);
                link.GetPath(target, target.Capacity, IntPtr.Zero, 4); // SLGP_RAWPATH, no resolution
                link.GetDescription(desc, desc.Capacity);
                link.GetArguments(args, args.Capacity);
                return Same(target.ToString(), AppFile) && desc.ToString() == Name && args.Length == 0;
            }
            catch (COMException) { return false; }
            catch (IOException) { return false; }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        static LinkChange RemoveLink(Changes changes, string path)
        {
            if (!OwnLink(path)) return LinkChange.None;
            changes.RemoveFile(path);
            return LinkChange.Deleted;
        }

        static LinkChange AddLink(Changes changes, string path)
        {
            if (OwnLink(path)) return LinkChange.Updated;
            if (File.Exists(path)) throw new IOException(T("已存在同名快捷方式，请先重命名后重试。",
                "A shortcut with this name already exists. Rename it and try again.",
                "同名のショートカットがあります。名前を変更して再試行してください。",
                "이름이 같은 바로 가기가 있습니다. 이름을 변경하고 다시 시도하세요.") + "\n" + path);
            string parent = Path.GetDirectoryName(path);
            Directory.CreateDirectory(parent);
            string staged = Path.Combine(parent, "XClip-" + Guid.NewGuid().ToString("N") + ".lnk");
            var link = (IShellLink)new ShellLink();
            try
            {
                link.SetPath(AppFile);
                link.SetDescription(Name);
                link.SetWorkingDirectory(Root);
                link.SetIconLocation(AppFile, 0);
                ((IPersistFile)link).Save(staged, true);
                changes.AddFile(staged, path);
                return LinkChange.Created;
            }
            finally
            {
                Marshal.FinalReleaseComObject(link);
                if (File.Exists(staged)) File.Delete(staged);
            }
        }

        [DllImport("user32.dll", EntryPoint = "PrivateExtractIconsW", CharSet = CharSet.Unicode)]
        static extern uint PrivateExtractIcons(string file, int index, int width, int height,
            out IntPtr icon, out uint id, uint count, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int length);

        static SolidColorBrush Brush(int color)
        {
            return new SolidColorBrush(Color.FromRgb((byte)(color >> 16), (byte)(color >> 8), (byte)color));
        }

        static Window CreateDialog(bool removing, Action complete)
        {
            var dialog = (Window)XamlReader.Parse(Layout);
            if (Application.Current != null)
                Application.Current.Resources[typeof(TextBlock)] = dialog.Resources[typeof(TextBlock)];
            bool dark = Dark();
            dialog.Background = Brush(dark ? 0x191C22 : 0xF5F6F9);
            dialog.Foreground = Brush(dark ? 0xF1F3F9 : 0x20242D);
            dialog.Resources["Card"] = Brush(dark ? 0x262B35 : 0xFFFFFF);
            dialog.Resources["Border"] = Brush(dark ? 0x373D49 : 0xE4E7ED);
            dialog.Resources["Secondary"] = Brush(dark ? 0xC4CDDD : 0x535D70);
            dialog.Resources["ButtonFill"] = Brush(dark ? 0x323845 : 0xE6E9EF);
            dialog.Resources["Chosen"] = Brush(dark ? 0x43516A : 0xFFFFFF);
            dialog.Resources["Accent"] = Brush(dark ? 0xB3D3FF : 0x155BCD);
            dialog.Resources["ErrorInk"] = Brush(dark ? 0xFF9DA6 : 0xB02A3A);
            if (dark) dialog.SourceInitialized += delegate {
                int enabled = 1;
                DwmSetWindowAttribute(new WindowInteropHelper(dialog).Handle, 20, ref enabled, sizeof(int));
            };
            var heading = (TextBlock)dialog.FindName("Heading");
            var hint = (TextBlock)dialog.FindName("Hint");
            var caption = (TextBlock)dialog.FindName("Caption");
            var path = (TextBlock)dialog.FindName("Path");
            var desktop = (CheckBox)dialog.FindName("Desktop");
            var action = (Button)dialog.FindName("Confirm");
            var error = (TextBlock)dialog.FindName("ErrorText");
            var errorBox = (ScrollViewer)dialog.FindName("ErrorBox");
            var back = (Button)dialog.FindName("Back");
            var logo = (Image)dialog.FindName("Logo");
            IntPtr icon;
            uint id;
            if (PrivateExtractIcons(Self, 0, 128, 128, out icon, out id, 1, 0) == 1 && icon != IntPtr.Zero)
            {
                try
                {
                    dialog.Icon = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    logo.Source = dialog.Icon;
                }
                finally { DestroyIcon(icon); }
            }
            else logo.Visibility = Visibility.Collapsed;
            path.Text = removing ? UserData : Root;
            if (removing) action.Background = Brush(0xC93344);
            bool finished = false;
            Action refresh = delegate
            {
                errorBox.Visibility = Visibility.Collapsed;
                dialog.FontFamily = new FontFamily(T("Microsoft YaHei UI", "Segoe UI", "Yu Gothic UI, Meiryo", "Malgun Gothic"));
                dialog.Title = removing
                    ? T("卸载 X剪贴板", "Uninstall X Clipboard", "Xクリップボードの削除", "X 클립보드 제거")
                    : T("安装 X剪贴板", "Install X Clipboard", "Xクリップボードのインストール", "X 클립보드 설치");
                heading.Text = !finished ? dialog.Title : removing
                    ? T("已卸载 X剪贴板", "X Clipboard uninstalled", "削除が完了しました", "X 클립보드 제거 완료")
                    : T("安装完成", "Installation complete", "インストール完了", "설치 완료");
                hint.Text = finished
                    ? (removing
                       ? T("现有记录已保留，重新安装后仍可使用。", "Your history will be available if you reinstall the app.",
                           "再インストールすると、保存済みの履歴を利用できます。", "앱을 다시 설치하면 저장된 기록을 사용할 수 있습니다.")
                       : T("可以从开始菜单打开 X剪贴板。", "Open X Clipboard from the Start menu.",
                           "スタートメニューから起動できます。", "시작 메뉴에서 X 클립보드를 열 수 있습니다."))
                    : (removing
                       ? T("将移除程序、快捷方式和安装版的自启项。", "Removes the app, shortcuts and startup entry.",
                           "アプリ、ショートカット、自動起動の設定を削除します。", "앱, 바로 가기 및 시작 프로그램 항목을 제거합니다.")
                       : "1.4.2   ·   " + T("仅为当前用户安装", "For this user only", "現在のユーザーのみ", "현재 사용자만"));
                caption.Text = removing
                    ? T("保留历史记录和设置", "History and settings retained", "履歴と設定の保存先", "기록 및 설정 유지")
                    : T("安装位置", "Installation folder", "インストール先", "설치 위치");
                desktop.Content = " " + T("在桌面创建快捷方式", "Create a desktop shortcut", "デスクトップにショートカットを作成", "바탕 화면에 바로 가기 만들기");
                desktop.Visibility = finished || removing ? Visibility.Collapsed : Visibility.Visible;
                back.Content = finished ? T("完成", "Done", "完了", "완료") : T("取消", "Cancel", "キャンセル", "취소");
                action.Visibility = finished && removing ? Visibility.Collapsed : Visibility.Visible;
                action.Content = finished ? T("打开 X剪贴板", "Open X Clipboard", "Xクリップボードを開く", "X 클립보드 열기")
                    : removing ? T("卸载", "Uninstall", "削除", "제거") : T("安装", "Install", "インストール", "설치");
            };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var choice = (RadioButton)dialog.FindName("Lang" + i);
                choice.IsChecked = language == i;
                choice.Checked += delegate { language = index; refresh(); };
            }
            refresh();
            back.Click += delegate { dialog.Close(); };
            action.Click += delegate
            {
                errorBox.Visibility = Visibility.Collapsed;
                try
                {
                    if (finished)
                    {
                        if (!removing) Process.Start(new ProcessStartInfo(AppFile) { WorkingDirectory = Root, UseShellExecute = false });
                        dialog.Close();
                        return;
                    }
                    action.IsEnabled = false;
                    Apply(removing, desktop.IsChecked == true, SHChangeNotify);
                    finished = true;
                    complete();
                    refresh();
                }
                catch (Exception e)
                {
                    // Keep recoverable errors in the same themed and scaled window.
                    error.Text = e.Message;
                    errorBox.Visibility = Visibility.Visible;
                    errorBox.ScrollToTop();
                    errorBox.Focus();
                }
                finally { action.IsEnabled = true; }
            };
            return dialog;
        }

        const string Layout = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Background='#F5F6F9' Width='442'
 SizeToContent='Height' WindowStartupLocation='CenterScreen' ResizeMode='NoResize'
 FontFamily='Microsoft YaHei UI' FontSize='13' Foreground='#151F2E' UseLayoutRounding='True' SnapsToDevicePixels='True'
 TextOptions.TextFormattingMode='Ideal' TextOptions.TextHintingMode='Fixed'>
 <Window.Resources>
  <Style TargetType='TextBlock'>
   <Setter Property='TextOptions.TextRenderingMode' Value='Grayscale'/>
   <Setter Property='TextOptions.TextFormattingMode' Value='Ideal'/>
   <Setter Property='TextOptions.TextHintingMode' Value='Fixed'/>
  </Style>
  <Style TargetType='RadioButton'>
   <Setter Property='Foreground' Value='{DynamicResource Secondary}'/>
   <Setter Property='FontSize' Value='12'/>
   <Setter Property='Cursor' Value='Hand'/>
   <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'>
    <Border x:Name='Bg' Background='Transparent' CornerRadius='7'>
     <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bg' Property='Background' Value='#201982FA'/></Trigger>
     <Trigger Property='IsChecked' Value='True'>
      <Setter TargetName='Bg' Property='Background' Value='{DynamicResource Chosen}'/>
      <Setter Property='Foreground' Value='{DynamicResource Accent}'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
     </Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='Button'>
   <Setter Property='Background' Value='{DynamicResource ButtonFill}'/><Setter Property='Foreground' Value='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Window}}'/>
   <Setter Property='Height' Value='34'/><Setter Property='MinWidth' Value='86'/>
   <Setter Property='Cursor' Value='Hand'/><Setter Property='Padding' Value='18,0'/>
   <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
    <Border Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' CornerRadius='9'>
     <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='0.84'/></Trigger>
     <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='0.65'/></Trigger>
     <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate></Setter.Value></Setter>
  </Style>
 </Window.Resources>
 <StackPanel Margin='24,25,24,22' TextOptions.TextHintingMode='Fixed'>
  <DockPanel>
   <Image x:Name='Logo' Width='58' Height='58' RenderOptions.BitmapScalingMode='HighQuality' Margin='0,0,15,0'/>
   <StackPanel VerticalAlignment='Center'>
    <TextBlock x:Name='Heading' FontWeight='SemiBold' FontSize='20' TextWrapping='Wrap'/>
    <TextBlock x:Name='Hint' Foreground='{DynamicResource Secondary}' Margin='0,5,0,0' TextWrapping='Wrap'/>
   </StackPanel>
  </DockPanel>
  <Border Background='{DynamicResource ButtonFill}' CornerRadius='10' Padding='3' Margin='0,18,0,0'>
   <UniformGrid Columns='4' Height='28'>
    <RadioButton x:Name='Lang0' Content='中文' FontFamily='Microsoft YaHei UI'/>
    <RadioButton x:Name='Lang1' Content='English' FontFamily='Segoe UI'/>
    <RadioButton x:Name='Lang2' Content='日本語' FontFamily='Yu Gothic UI, Meiryo'/>
    <RadioButton x:Name='Lang3' Content='한국어' FontFamily='Malgun Gothic'/>
   </UniformGrid>
  </Border>
  <Border Background='{DynamicResource Card}' BorderBrush='{DynamicResource Border}' BorderThickness='1' CornerRadius='12' Padding='15,12' Margin='0,14,0,0'>
   <StackPanel>
    <TextBlock x:Name='Caption' FontWeight='SemiBold'/>
    <TextBlock x:Name='Path' Margin='0,5,0,0' Foreground='{DynamicResource Secondary}' FontFamily='Segoe UI, Microsoft YaHei UI' TextWrapping='Wrap'/>
   </StackPanel>
  </Border>
  <CheckBox x:Name='Desktop' Foreground='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Window}}' Margin='3,16,0,0' VerticalContentAlignment='Center'/>
  <ScrollViewer x:Name='ErrorBox' Visibility='Collapsed' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'
                MaxHeight='72' Margin='0,12,0,0' AutomationProperties.Name='{Binding Text, ElementName=ErrorText}'>
   <TextBlock x:Name='ErrorText' TextWrapping='Wrap' Foreground='{DynamicResource ErrorInk}' AutomationProperties.LiveSetting='Assertive'/>
  </ScrollViewer>
  <StackPanel Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,23,0,0'>
   <Button x:Name='Back' IsCancel='True' Content='取消' Margin='0,0,9,0'/>
   <Button x:Name='Confirm' Background='#1768EB' Foreground='White' IsDefault='True'/>
  </StackPanel>
 </StackPanel>
</Window>";
    }
}
