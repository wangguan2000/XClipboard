using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("X剪贴板")]
[assembly: AssemblyProduct("X剪贴板")]
[assembly: AssemblyDescription("本地剪贴板历史")]
[assembly: AssemblyVersion("1.5.2.0")]
[assembly: AssemblyFileVersion("1.5.2.0")]
namespace XClip
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if(args.Length!=0 && args[0]==WinVAssist.Flag)return WinVAssist.Run(args);
            try {
                bool first;
                bool silent = args.Length==1 && args[0]=="--startup";
                using(var mutex=new Mutex(false,@"Local\XClip.Desktop.1",out first))
                using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\XClip.Show.1")){
                    if(!first){if(!silent) show.Set();return 0;}
                    var app = new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    using(var shell=new Panel(Options.DataFolder())){
                        app.MainWindow=shell.window;
                        app.Startup+=delegate {shell.Begin(silent);};
                        app.SessionEnding+=delegate {shell.End();};
                        var wait=ThreadPool.RegisterWaitForSingleObject(show,delegate {
                            if(!app.Dispatcher.HasShutdownStarted)
                                app.Dispatcher.BeginInvoke(new Action(delegate{shell.Open(true,false);}));
                        },null,Timeout.Infinite,false);
                        try{return app.Run();}finally{wait.Unregister(null);}
                    }
                }
            }catch(Exception ex) {
                MessageBox.Show(Strings.T("无法启动 X剪贴板，请检查本地文件夹权限或重新启动。\n\n")+Strings.T(ex.GetBaseException().Message),
                                Strings.T("X剪贴板"),MessageBoxButton.OK,MessageBoxImage.Warning);
                return 1;
            }
        }
    }

    internal sealed partial class Panel : IDisposable
    {
        internal readonly Window window;
        readonly HistoryStore store;
        readonly Options prefs;
        readonly ListBox feed;
        readonly DispatcherTimer toastTimer;
        System.Drawing.Icon icon;
        readonly HashSet<ClipRow> live = new HashSet<ClipRow>();
        readonly List<ClipRow> rows = new List<ClipRow>();
        ObservableCollection<ClipRow> filtered = new ObservableCollection<ClipRow>();
        Forms.NotifyIcon tray;
        Forms.ContextMenuStrip menu;
        Forms.ToolStripMenuItem pauseItem;
        IntPtr hwnd, target;
        uint targetPid;
        ClipboardBridge bridge;
        Hotkeys hotkeys;
        bool hiding, paused, exiting, settings, cleaning, recording, confirming, erasing, copying, loaded;
        int tab, checkedCount, epoch, sizeToken;
        Task disk=Task.FromResult(0);
        string pending;
        T N<T>(string name) where T:class {return (T)window.FindName(name);}
        void Show(string name,bool visible) {N<UIElement>(name).Visibility=visible?Visibility.Visible:Visibility.Collapsed;}
        void Click(string name,Action handler){N<Button>(name).Click+=delegate{handler();};}
        void Set(string name,string value){N<TextBlock>(name).Text=value;}

        internal Panel(string home)
        {
            store = new HistoryStore(Path.Combine(home,"History"));
            prefs = new Options(home);
            using (var packed=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml.gz"))
            using (var input=new GZipStream(packed,CompressionMode.Decompress))
                window=(Window)XamlReader.Load(input);
            // A ContentPresenter may create text inside a template scope.
            // Make the same implicit style available at application scope.
            if(Application.Current!=null)
                Application.Current.Resources[typeof(TextBlock)]=window.Resources[typeof(TextBlock)];
            toastTimer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(2700)};
            toastTimer.Tick+=delegate {Dismiss();};
            feed=N<ListBox>("Feed");
            InitializeCopyFeedback();
            feed.LayoutUpdated+=delegate{PreviewVisibility();SyncCards();};
            feed.IsVisibleChanged+=delegate{PreviewVisibility();};
            feed.AddHandler(Button.ClickEvent,new RoutedEventHandler(CopyClick));
            feed.AddHandler(UIElement.MouseLeftButtonUpEvent,new MouseButtonEventHandler(RowClick),true);
            feed.PreviewMouseLeftButtonDown+=RowDown;
            window.PreviewKeyDown+=KeyDown;
            window.Deactivated+=delegate{
                CancelImageClick();
                CloseRowMenu();
                if(recording) StopRecording();
                if(!settings && !cleaning && (!copying || viewing!=null) && !exiting) Hide();
            };
            window.Closing+=delegate(object s,CancelEventArgs e){
                if(!exiting){ e.Cancel=true; Hide(); }
            };
            Click("Close",Hide);
            Click("Back",delegate{Config(false);});
            Click("Settings",delegate{Config(true);});
            Click("Paused",TogglePause);
            Click("Clean",delegate{Clean(true);});
            Click("CleanFromSettings",delegate{Config(false);ClearQuery();Filter(0);Clean(true);});
            Click("PickAll",MarkAll);
            Click("Cancel",delegate{Clean(false);});
            Click("Delete",delegate{Confirm(true);});
            Click("Keep",delegate{Confirm(false);});
            Click("Erase",Erase);
            Click("Folder",OpenFolder);
            Click("Repository",OpenProject);
            Click("StarProject",OpenProject);
            Click("Shortcut",Record);
            N<CheckBox>("WinV").Click+=delegate {ChangeWinV();};
            Click("WinVHelp",ToggleAssist);
            N<CheckBox>("Startup").Click+=delegate{
                var check=N<CheckBox>("Startup");
                try{Options.Startup=check.IsChecked==true; check.IsChecked=Options.Startup;}
                catch(Exception){check.IsChecked=check.IsChecked!=true; Notify("无法更新开机自启，请检查权限和程序位置");}
            };
            N<CheckBox>("Paste").Click+=delegate{prefs.AutoPaste=N<CheckBox>("Paste").IsChecked==true;SavePrefs();};
            for(int i=0;i<3;i++){
                int t=i; N<RadioButton>(tabs[t]).Checked+=delegate{Filter(t);};
            }
            N<Button>("Folder").ToolTip=store.DirectoryPath;
            SetupSizing(home);
            InitializeNavigator();
            SetupSearch();
            WatchShell();
            SetupAppearance();
            GlassMotion.Attach(N<Grid>("FilterGlass"));
            GlassMotion.Attach(N<Grid>("ModeGlass"));
            GlassMotion.Attach(N<Grid>("LanguageGlass"));
            foreach(var key in new[]{"WinV","Startup","Paste"})GlassMotion.Attach(N<CheckBox>(key));
            InitializeRowMenu();
            InitializeViewer();
            Refresh();
        }
        internal void Begin(bool silent)
        {
            hwnd=new WindowInteropHelper(window).EnsureHandle();
            HwndSource.FromHwnd(hwnd).AddHook(Message);
            systemTheme.Listen(ThemeChanged);
            UpdateTheme();
            StartIconRefresh();
            SetupTray();
            bridge=new ClipboardBridge(hwnd,Captured,Notify);
            hotkeys=new Hotkeys(hwnd);
            if(!hotkeys.Register(prefs.Mods,prefs.KeyCode))
                Notify(Strings.T("{0} 已被占用，请在设置中更换",prefs.Shortcut));
            UpdateTray();
            if(prefs.WinV)SetNormal(true);
            indexingEnabled=true;
            Load();
            if(!silent) Open(true,false);
        }
        void SetupTray(bool visible=true)
        {
            tray=new Forms.NotifyIcon{Icon=icon??System.Drawing.SystemIcons.Application,Text="X剪贴板"};
            menu=new Forms.ContextMenuStrip {ShowImageMargin=false};
            menu.Items.Add("打开 X剪贴板",null,delegate{Open(false,false);});
            pauseItem=(Forms.ToolStripMenuItem)menu.Items.Add("暂停记录",null,delegate{TogglePause();});
            menu.Items.Add("设置",null,delegate{Open(false,true);});
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出",null,delegate{End();Application.Current.Shutdown();});
            tray.ContextMenuStrip=menu;
            tray.MouseClick+=delegate(object s,Forms.MouseEventArgs e){
                if(e.Button==Forms.MouseButtons.Left)Open(false,false);
            };
            ApplyTrayColors();
            UpdateTray();
            tray.Visible=visible;
        }
        void TogglePause(){
            paused=!paused;
            UpdateTray();
            Show("Paused",paused); UpdateFooter();
            if(window.IsVisible) Notify(paused?"已暂停记录":"已恢复记录");
        }

        IntPtr Message(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled)
        {
            if(exiting) return IntPtr.Zero;
            if(msg==0x0021 && besideShell){handled=true;return new IntPtr(3);} // WM_MOUSEACTIVATE: MA_NOACTIVATE
            if(msg==0x007E || msg==0x02E0 || (msg==0x1A && wp.ToInt64()==47)) ScreenChanged();
            if(SystemTheme.IsChange(msg)) ThemeChanged();
            if(msg==0x31D && !paused && bridge!=null) bridge.OnChanged();
            if((msg==0x312 && hotkeys!=null && hotkeys.Active) ||
               (msg==Hotkeys.WinVMessage && hotkeys!=null && hotkeys.WinV)){
                handled=true;
                HandleShortcut(msg==Hotkeys.WinVMessage);
            }
            return IntPtr.Zero;
        }

        internal void Open(bool fromLauncher,bool config)
        {
            if(exiting || erasing || copying) return;
            ClosePicture();
            CancelImageClick();
            CloseRowMenu();
            UpdateTheme();
            if(!window.IsActive) target=Desktop.Target(out targetPid);
            if(fromLauncher || config)target=IntPtr.Zero;
            var pointer=Forms.Cursor.Position;
            rail.GuardOpening(pointer,Dpi);
            StopShell();
            bool shell=!window.IsActive && !confirming && !cleaning && ShellSearch.Matches(target,targetPid);
            if(!shell && !window.IsActive && settings)target=IntPtr.Zero;
            if(!window.IsVisible || shell) {
                epoch++;
                if(shell && fullscreen)LeaveFullscreen();
                besideShell=shell && PositionPanel(pointer,Desktop.WindowBounds(target));
                if(!besideShell)PositionPanel(pointer);
                if(!window.IsVisible){
                    bool activate=window.ShowActivated;
                    try{
                        if(besideShell)window.ShowActivated=false;
                        window.Show();
                    }finally{window.ShowActivated=activate;}
                }
                if(shell && !window.IsActive && PositionPanel(pointer,Desktop.WindowBounds(target))){
                    besideShell=true;
                    ShellSearch.Raise(hwnd);
                    shellWatch.Start();
                }else{
                    besideShell=false;
                    PositionPanel(pointer);
                }
                rail.GuardOpening(pointer,Dpi);
            }
            if(!besideShell){
                if(shell)ActivateInstead();
                else{window.Activate();Desktop.SetForegroundWindow(hwnd);}
            }
            if(!confirming) {
                Config(config);
                if(!config && !cleaning){
                    Filter(0);
                    ShowFirstRecord();
                }
            }
            if(pending!=null) {var text=pending;pending=null; Notify(text);}
        }
        void ShowFirstRecord(){
            ResetTimeline();
            feed.SelectedIndex=-1;
            if(filtered.Count!=0)feed.ScrollIntoView(filtered[0]);
            // ScrollIntoView alone can leave part of the first card clipped.
            if(scroller!=null)scroller.ScrollToTop();
        }
        void Hide()
        {
            if(exiting || erasing || hiding) return;
            hiding=true;
            StopShell();
            ClearCopyFeedback(false);
            CancelImageClick();
            ClosePicture();
            CancelBrowse(true);
            CloseRowMenu();
            epoch++;
            Dismiss();
            if(recording) StopRecording();
            window.Hide();
            if(fullscreen)LeaveFullscreen();
            if(confirming)Confirm(false);
            if(cleaning)Clean(false);
            if(settings)Config(false);
            ClearQuery();
            target=IntPtr.Zero;
            foreach(var row in live)row.Release();
            live.Clear();hiding=false;
        }
        void Dismiss(){toastTimer.Stop();Show("Toast",false);}
        void Notify(string text){
            if(exiting)return;
            text=Strings.T(text);
            if(!window.IsVisible){
                pending=text;
                if(tray!=null)try{tray.ShowBalloonTip(2500,Strings.T("X剪贴板"),text,Forms.ToolTipIcon.Info);}catch(Exception){}
                return;
            }
            Set("Notice",text); Show("Toast",true);
            toastTimer.Stop(); toastTimer.Start();
        }

        // Queue mutations in observed order. Completion handlers run on the WPF dispatcher.
        Task<T> OnDisk<T>(Func<T> op){
            var task=disk.ContinueWith(t=>op(),CancellationToken.None,TaskContinuationOptions.None,TaskScheduler.Default);
            disk=task;
            return task;
        }
        async void Load(){
            try{
                var entries=await OnDisk(store.List);
                foreach(var entry in entries)rows.Add(new ClipRow(entry,store));
            }catch(Exception){Notify("无法读取历史目录，请检查文件夹权限");}
            if(exiting)return;
            loaded=true;
            if(indexingEnabled)BeginIndexing();
            if(query!=null)SearchChanged();else Refresh();
        }
        long pendingBytes;
        async void Captured(bool image,byte[] bytes){
            if(paused || pendingBytes+bytes.Length>96*1024*1024){
                Array.Clear(bytes,0,bytes.Length);
                if(!paused)Notify("正在保存大量内容，已跳过本条");
                return;
            }
            pendingBytes+=bytes.Length;
            try{
                var entry=await OnDisk(delegate{
                    var saved=store.Add(image,bytes);
                    if(!image)fastIndex.Keep(saved,bytes);
                    return saved;
                });
                if(exiting || (rows.Count>0 && rows[0].Entry.Id==entry.Id))return;
                var row=new ClipRow(entry,store); rows.Insert(0,row);
                if(image){QueueImage(row,true);ProcessImages();}
                if(query!=null){
                    if(cleaning)recheckWhenCleanEnds=true;
                    else if(!image)MatchNewItem(row);
                    UpdateFooter();
                }else if(!cleaning && Matches(row)){
                    InsertVisible(row,true);
                    UpdateFooter();
                    if(window.IsVisible && !settings && viewing==null && previewRow==null && pendingPreview==null)
                        feed.ScrollIntoView(filtered[0]);
                }
                if(settings) UpdateSize();
            }catch(Exception){Notify("这条记录保存失败，请检查磁盘空间和目录权限");}
            finally{pendingBytes-=bytes.Length;Array.Clear(bytes,0,bytes.Length);}
        }

        internal void End()
        {
            if(exiting)return;
            exiting=true;
            shellWatch.Stop();
            StopAssist();
            ClearCopyFeedback(false);
            systemTheme.Dispose();
            StopIconRefresh();
            CancelImageClick();ClosePicture();
            ReleaseSearch();indexStop.Cancel();ocrQueue.Clear();fastIndex.Close();
            CancelBrowse(true);
            toastTimer.Stop();
            var budget=System.Diagnostics.Stopwatch.StartNew();
            if(bridge!=null){bridge.Finish(1800);bridge.Dispose();}
            if(hotkeys!=null)hotkeys.Dispose();
            if(tray!=null){tray.Visible=false;tray.Dispose();}
            if(menu!=null)menu.Dispose();
            try{disk.Wait(Math.Max(350,3400-(int)budget.ElapsedMilliseconds));}catch(AggregateException){}
        }
        public void Dispose(){End(); if(icon!=null){icon.Dispose();icon=null;}}
    }
}
