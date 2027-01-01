using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace XClip
{
    internal sealed partial class Panel
    {
        static readonly string[] tabs={"All","TextTab","ImageTab"};
        static readonly string[] categories={"全部","文本","图片"};
        ClipRow pressed;
        Point pressAt;

        readonly HashSet<ClipRow> viewport=new HashSet<ClipRow>();
        VirtualizingStackPanel stack;
        static VirtualizingStackPanel FindStack(DependencyObject node){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){
                var child=VisualTreeHelper.GetChild(node,i);
                var result=child as VirtualizingStackPanel ?? FindStack(child);
                if(result!=null)return result;
            }
            return null;
        }
        void PreviewVisibility(){
            viewport.Clear();
            if(feed.IsVisible && !exiting){
                if(stack==null || !feed.IsAncestorOf(stack)) stack=FindStack(feed);
                if(stack!=null) {
                    // WPF can keep out-of-view containers after scrolling or a focus change.
                    // Restrict decrypted previews to the viewport plus a single short buffer.
                    double scale=panelZoom.ScaleX*Dpi;
                    int quality=scale>3.4?3:scale>1.7?2:1;
                    foreach(UIElement child in stack.Children){
                        var item=child as ListBoxItem;
                        if(item==null || !item.IsVisible)continue;
                        var row=item.DataContext as ClipRow;
                        if(row==null)continue;
                        double top=item.TranslatePoint(new Point(),feed).Y;
                        if(top+item.ActualHeight < -70 || top>feed.ActualHeight+70)continue;
                        viewport.Add(row);
                        if(!live.Contains(row) || row.IsImage)row.Realize(quality);
                    }
                }
            }
            foreach(var old in live)if(!viewport.Contains(old))old.Release();
            live.Clear();live.UnionWith(viewport);
        }
        void Filter(int index){
            if(confirming || erasing || tab==index)return;
            CancelImageClick();
            ClearChecks();tab=index;
            N<RadioButton>(tabs[index]).IsChecked=true;
            Refresh();
            if(filtered.Count!=0)feed.ScrollIntoView(filtered[0]);
        }
        void Refresh(){
            ResetTimeline();
            feed.ItemsSource=null;
            filtered=new System.Collections.ObjectModel.ObservableCollection<ClipRow>(OrderedRows());
            feed.ItemsSource=filtered;
            UpdateFooter();
        }
        void UpdateFooter(){
            int n=filtered.Count;
            Show("Empty",n==0);
            Set("Count",loaded?Strings.T("共 {0} 条",n.ToString("N0")):Strings.T("正在读取…"));
            if(n==0){
                Set("EmptyTitle",Strings.T(!loaded?"正在读取历史…":tab==0?"还没有记录":"还没有"+categories[tab]+"记录"));
                Set("EmptyHint",Strings.T(paused?"记录已暂停，点击上方「已暂停」继续。":
                    tab==0?"复制或剪切文本、表情和图片后，\n它们会保存在这里。":
                    tab==1?"复制的文字和表情会保存在这里。":"复制图片或截图后，它们会保存在这里。"));
            }
            RenderSearchStatus();
            N<Button>("Clean").IsEnabled=n>0 && !searching && !pinBusy;
            N<Button>("CleanFromSettings").IsEnabled=rows.Count>0;
            if(cleaning){
                N<Button>("Delete").Content=Strings.T("删除 ({0})",checkedCount);
                N<Button>("Delete").IsEnabled=checkedCount>0 && !pinBusy;
                N<Button>("PickAll").Content=Strings.T(AllRegularMarked()?"取消全选":"全选");
                N<Button>("PickAll").IsEnabled=!pinBusy && (checkedCount>0 || filtered.Any(r=>!r.Pinned));
                N<Button>("PickAll").ToolTip=Strings.T("全选会跳过置顶记录");
                string help=Strings.T(query==null?"全选会跳过置顶记录":"仅清理搜索结果，全选跳过置顶");
                Set("PolicyLabel",help);N<Border>("CleanupPolicy").ToolTip=help;
                Set("PolicyCount",checkedCount.ToString("N0")+"  /  "+n.ToString("N0"));
            }
            UpdateRail();
        }
        void ClearChecks(){
            if(checkedCount!=0) foreach(var row in filtered)row.Marked=false;
            checkedCount=0;
        }
        void Clean(bool value){
            if(erasing || confirming || cleaning==value || (value && (pinBusy || searching)))return;
            if(value && filtered.Count==0){Notify("没有可清理的记录");return;}
            CancelImageClick();
            CancelBrowse(true);
            ClearChecks();cleaning=value;
            if(value && SearchingText)Keyboard.ClearFocus();
            Show("SearchBar",!value);Show("CleanupPolicy",value);
            Show("CleanFoot",value);Show("Foot",!value);Show("Settings",!value);
            feed.Tag=value?"clean":null;
            if(value)UpdateFooter();
            else if(recheckWhenCleanEnds && query!=null){recheckWhenCleanEnds=false;SearchChanged();}
            else {recheckWhenCleanEnds=false;Refresh();}
        }
        bool AllRegularMarked(){
            return checkedCount>0 && !filtered.Any(r=>!r.Pinned && !r.Marked);
        }
        void MarkAll(){SelectOrdinary(!AllRegularMarked());}
        void SelectOrdinary(bool mark){
            if(pinBusy || erasing || confirming || !cleaning)return;
            int skipped=0;checkedCount=0;
            foreach(var row in filtered){
                row.Marked=mark && !row.Pinned;
                if(row.Marked)checkedCount++;
                if(row.Pinned)skipped++;
            }
            Dismiss();
            UpdateFooter();
            if(mark && skipped!=0)Set("PolicyLabel",Strings.T("已跳过 {0} 条置顶记录",skipped));
        }
        void Confirm(bool value){
            if(erasing || (value && (pinBusy || (checkedCount==0 && singleTarget==null))))return;
            if(value){CancelImageClick();CancelBrowse(true);Dismiss();}
            confirming=value;
            if(value){
                Set("ConfirmTitle",singleTarget!=null?Strings.T(singleTarget.Pinned?"删除这条置顶记录？":"删除这条记录？"):Strings.T("删除选中的 {0} 条记录？",checkedCount));
                Set("ConfirmBody",Strings.T(singleTarget!=null?"这条记录将从本地历史中删除，无法撤销。":
                    "仅删除选中的本地历史，无法撤销。\n系统剪贴板中的当前内容会保留。"));
                if(singleTarget==null){
                    int pinned=filtered.Count(r=>r.Marked && r.Pinned);
                    if(pinned!=0)Set("ConfirmBody",Strings.T("包含手动勾选的 {0} 条置顶记录。\n删除后无法撤销。",pinned));
                }
            }else singleTarget=null;
            Show("Confirm",value);
            N<Grid>("History").IsEnabled=!value;
            N<Grid>("Header").IsEnabled=!value;
            if(value)N<Button>("Keep").Focus();
        }
        async void Erase(){
            if(!confirming || erasing)return;
            erasing=true;
            var one=singleTarget;
            var remove=one!=null?new List<ClipRow>{one}:filtered.Where(r=>r.Marked).ToList();
            N<Button>("Erase").IsEnabled=N<Button>("Keep").IsEnabled=false;
            N<Button>("Erase").Content=Strings.T("删除中…");
            var done=await OnDisk(delegate{
                var result=new HashSet<ClipRow>();
                foreach(var row in remove){
                    try{store.Delete(row.Entry);result.Add(row);}
                    catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
                }
                return result;
            });
            foreach(var row in done)DiscardResult(row);
            rows.RemoveAll(done.Contains);
            erasing=false;
            N<Button>("Erase").IsEnabled=N<Button>("Keep").IsEnabled=true;
            N<Button>("Erase").Content=Strings.T("确认删除");
            Confirm(false);
            if(one==null)Clean(false);
            else {
                if(done.Contains(one)){
                    filtered.Remove(one);
                    if(one.Marked)checkedCount--;
                    one.Marked=false;
                }
                if(cleaning && filtered.Count==0)Clean(false);
                UpdateFooter();
            }
            Notify(done.Count==remove.Count?Strings.T("已删除 {0} 条记录",done.Count):
                Strings.T("{0} 条删除失败，请检查文件是否被占用",remove.Count-done.Count));
        }

        ClipRow Resolve(object source){
            var node=source as DependencyObject;
            while(node!=null && node!=feed){
                if(node is Button)return null;
                var item=node as ListBoxItem;
                if(item!=null)return item.DataContext as ClipRow;
                if(node is Visual)node=VisualTreeHelper.GetParent(node);
                else node=LogicalTreeHelper.GetParent(node);
            }
            return null;
        }
        void RowDown(object sender,MouseButtonEventArgs e){
            pressed=Resolve(e.OriginalSource); pressAt=e.GetPosition(feed);
            if(StartImageDoubleClick(pressed,e.ClickCount)){pressed=null;e.Handled=true;}
        }
        void RowClick(object sender,MouseButtonEventArgs e){
            var row=pressed;pressed=null;
            if(row==null || row!=Resolve(e.OriginalSource) || (e.GetPosition(feed)-pressAt).Length>=6)return;
            if(row.IsImage && !cleaning && !copying && viewing==null)DelayImageClick(row);
            else Choose(row,false);
        }
        void CopyClick(object sender,RoutedEventArgs e){
            var b=e.OriginalSource as Button;
            if(b!=null && (b.Tag as string)=="copy" && !cleaning){
                e.Handled=true; Choose(b.DataContext as ClipRow,true,b);
            }
        }
        async void Choose(ClipRow row,bool copyOnly,Button copyButton=null){
            if(row==null || row.Removed || confirming || copying || erasing || exiting ||
               (viewing!=null && (viewing!=row || !copyOnly)))return;
            CancelImageClick();
            if(cleaning){
                row.Marked=!row.Marked;checkedCount+=row.Marked?1:-1;UpdateFooter();return;
            }
            if(chosenRow!=null && chosenRow!=row){chosenRow=null;SyncCards();}
            ClearCopyFeedback(false);
            if(row.Failed){ Notify("此记录无法读取，可在清理中删除"); return; }
            copying=true;
            int ticket=epoch;
            var dest=target;uint pid=targetPid;
            bool side=besideShell;
            bool paste=(!copyOnly && prefs.AutoPaste && dest!=IntPtr.Zero);
            uint sequence=Desktop.GetClipboardSequenceNumber();
            try{
                var data=await Task.Run(()=>store.Read(row.Entry));
                if(ticket!=epoch || exiting || (side ? !ShellFocused : !window.IsActive) || sequence!=Desktop.GetClipboardSequenceNumber()){
                    Array.Clear(data,0,data.Length);copying=false;
                    if(ticket==epoch && window.IsVisible)Notify("窗口或剪贴板已变化，请重新选择");
                    return;
                }
                bridge.WriteIfUnchanged(row.IsImage,data,sequence,async delegate(bool ok){
                    Array.Clear(data,0,data.Length);
                    try{
                        if(ticket!=epoch || exiting)return;
                        if(!ok){Notify("写入剪贴板失败，请重试");return;}
                        if(copyOnly && ShowCopyFeedback(copyButton,row))return;
                        bool focused=side ? ShellFocused && dest==target && pid==targetPid :
                            window.IsActive && Desktop.GetForegroundWindow()==hwnd;
                        if(!paste || !focused || !Desktop.SameWindow(dest,pid)){
                            Notify("已复制，可按 Ctrl + V 粘贴");return;
                        }
                        if(!side)Desktop.SetForegroundWindow(dest);
                        Hide();
                        if(!await Desktop.Paste(hwnd,dest,pid))
                            Notify("未自动粘贴，请确认内容后按 Ctrl + V");
                    }finally{copying=false;}
                });
            }catch(Exception){copying=false; Notify("无法读取这条记录，请检查本地文件");}
        }
        void Config(bool enable){
            if(confirming || erasing)return;
            CancelImageClick();ClosePicture();
            CloseRowMenu();
            CancelBrowse(true);
            if(cleaning)Clean(false);
            settings=enable;
            StopRecording(); Dismiss();
            Show("History",!enable);Show("Brand",!enable);Show("Settings",!enable);
            if(enable){
                if(hotkeys!=null && !hotkeys.Active)Notify(Strings.T("{0} 不可用，请单击更换快捷键",prefs.Shortcut));
                UpdateWinV();
                N<CheckBox>("Paste").IsChecked=prefs.AutoPaste;
                try{N<CheckBox>("Startup").IsChecked=Options.Startup;}catch(Exception){Notify("无法读取开机自启状态");}
            }
            Show("Config",enable);Show("ConfigHeader",enable);
            if(enable){UpdateSize();UpdateFooter();}
        }
        async void UpdateSize(){
            int ticket=++sizeToken;
            try {
                long bytes=await Task.Run(()=>store.SizeBytes());
                if(ticket==sizeToken)Set("Size",FormatSize(bytes));
            }catch(Exception){if(ticket==sizeToken)Set("Size",Strings.T("无法读取"));}
        }
        internal static string FormatSize(long bytes){
            double count=bytes;
            string[] units={"B","KB","MB","GB","TB"};int i=0;
            while(count>=1024 && i<4){count/=1024;++i;}
            return count.ToString(i==0?"0":"0.##")+" "+units[i];
        }
        const string ProjectUrl="https://github.com/wangguan2000/XClipboard";
        void OpenProject(){
            if(!settings || exiting)return;
            try{
                // No HTTP client, tracking parameters, clipboard data or account actions.
                using(Process.Start(new ProcessStartInfo(ProjectUrl){UseShellExecute=true})){}
                Hide();
            }catch(Exception){Notify("无法打开浏览器，请检查默认浏览器设置");}
        }
        void OpenFolder(){
            try{
                Directory.CreateDirectory(store.DirectoryPath);
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                    "\""+store.DirectoryPath+"\""){UseShellExecute=false});
                UpdateSize();
            }catch(Exception){Notify("无法打开存储文件夹");}
        }
        void SavePrefs(){
            if(!prefs.Save()) Notify("设置仅本次有效，请检查存储目录权限");
        }
        void Record(){
            if(recording){StopRecording();return;}
            recording=true;
            N<Button>("Shortcut").Content=Strings.T("请按下组合键…");
            Notify("按 Ctrl 或 Alt 搭配字母、数字或 F1–F11\n可加 Shift，按 Esc 取消");
        }
        void StopRecording(){
            if(recording)Dismiss();
            recording=false;
            N<Button>("Shortcut").Content=prefs.Shortcut;
        }
        void KeyDown(object sender,KeyEventArgs e){
            Key key=e.Key==Key.System?e.SystemKey:e.Key==Key.ImeProcessed?e.ImeProcessedKey:e.Key;
            CancelImageClick();
            if(viewing!=null){PictureKey(key,e);return;}
            if(SearchKeys(key,e))return;
            if(MenuKey(key)){e.Handled=true;return;}
            if(recording){
                e.Handled=true;
                if(key==Key.Escape){StopRecording();return;}
                if(key==Key.LeftAlt||key==Key.RightAlt||key==Key.LeftCtrl||key==Key.RightCtrl||
                   key==Key.LeftShift||key==Key.RightShift||key==Key.LWin||key==Key.RWin)return;
                int mods=(int)Keyboard.Modifiers;
                int vk=KeyInterop.VirtualKeyFromKey(key);
                if(!Options.Valid(mods,vk)){Notify("请用 Ctrl 或 Alt 搭配字母、数字或 F1–F11\nCtrl + C / X / V 保留给系统");return;}
                if(!hotkeys.Register(mods,vk)){Notify("快捷键已被占用，请换一组或按 Esc");return;}
                prefs.Mods=mods; prefs.KeyCode=vk;
                UpdateTray();
                StopRecording();SavePrefs();return;
            }
            if(!e.IsRepeat && SizeKey(key)){e.Handled=true;return;}
            if(key==Key.Escape){
                e.Handled=true;
                if(motion!=null)foreach(var lens in motion)if(lens.CancelGesture())return;
                if(confirming)Confirm(false);
                else if(previewRow!=null)CancelBrowse(false);
                else if(cleaning)Clean(false);
                else if(settings)Config(false);
                else Hide();
                return;
            }
            if(confirming || settings || erasing)return;
            if(cleaning && key==Key.A && Keyboard.Modifiers==ModifierKeys.Control){
                SelectOrdinary(true);
                e.Handled=true;return;
            }
            if(Keyboard.Modifiers==ModifierKeys.None && !e.IsRepeat){
                if(key==Key.Left || key==Key.Right){
                    Filter((tab+(key==Key.Left?2:1))%3);e.Handled=true;
                }else if(key==Key.Down || key==Key.Up){
                    if(feed.Items.Count==0)return;
                    int pos=previewRow!=null?previewPosition:feed.SelectedIndex;
                    CancelBrowse(true);
                    int ix=pos<0?0:Math.Max(0,Math.Min(feed.Items.Count-1,pos+(key==Key.Down?1:-1)));
                    feed.SelectedIndex=ix;feed.ScrollIntoView(filtered[ix]);feed.UpdateLayout();
                    var item=feed.ItemContainerGenerator.ContainerFromIndex(ix) as ListBoxItem;
                    if(item!=null)item.Focus();e.Handled=true;
                }else if((key==Key.Enter || key==Key.Space) && !(Keyboard.FocusedElement is Button) && !(Keyboard.FocusedElement is RadioButton)){
                    if(previewRow!=null && previewRow!=feed.SelectedItem)CommitMarker(previewPosition);
                    else if(feed.SelectedItem!=null)Choose(feed.SelectedItem as ClipRow,false);
                    else if(filtered.Count>0 && key==Key.Enter)Choose(filtered[0],false);
                    e.Handled=true;
                }
            }
        }
    }
}
