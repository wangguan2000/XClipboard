using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace XClip {
    internal sealed partial class Panel {
        TextBox searchBox;
        Keyword query;
        SearchSession session;
        CancellationTokenSource lookupStop;
        readonly HashSet<ClipRow> matched=new HashSet<ClipRow>();
        readonly DispatcherTimer searchDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(140)};
        bool searching,lookupError,recheckWhenCleanEnds;
        bool SearchingText {get{return searchBox!=null && searchBox.IsKeyboardFocusWithin;}}

        void UpdateSearchHelp(){
            string value=Strings.T("按 Ctrl + F 搜索，空格分隔多个关键词");
            value+="\n"+Strings.T("图片文字由本机 Windows 离线识别");
            if(reader!=null && reader.Profile.StartsWith("local4:",StringComparison.Ordinal))
                value+="\n"+reader.Profile.Substring(7).Replace(",","  ·  ");
            window.Resources["UiSearchTip"]=value;
        }
        void SetupSearch(){
            searchBox=N<TextBox>("SearchField");
            searchDelay.Tick+=delegate{searchDelay.Stop();RunSearch();};
            searchBox.TextChanged+=delegate{SearchChanged();};
            N<Border>("SearchBar").PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                if(!N<Button>("ClearSearch").IsMouseOver && !searchBox.IsMouseOver){
                    searchBox.Focus();e.Handled=true;
                }
            };
            Click("ClearSearch",delegate{
                if(cleaning)return;
                searchBox.Clear();searchBox.Focus();
            });
        }
        void ClearQuery(){
            if(searchBox.Text.Length!=0)searchBox.Clear();
            if(SearchingText)Keyboard.ClearFocus();
        }
        bool SearchKeys(Key key,KeyEventArgs e){
            if(settings || confirming || erasing || cleaning || recording || menuRow!=null)return false;
            if(key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){
                CancelBrowse(false);searchBox.Focus();searchBox.SelectAll();
                e.Handled=true;return true;
            }
            if(key==Key.Escape && (query!=null || searchBox.Text.Length!=0)){
                if(e.Key!=Key.ImeProcessed){ClearQuery();e.Handled=true;}
                return true;
            }
            if(!SearchingText)return false;
            if(e.Key==Key.ImeProcessed || e.Key==Key.DeadCharProcessed)return true;
            if(key==Key.Escape){Keyboard.ClearFocus();e.Handled=true;return true;}
            if((key==Key.Down || key==Key.Enter) && Keyboard.Modifiers==ModifierKeys.None){
                e.Handled=true;
                if(filtered.Count==0 || searching)return true;
                CancelBrowse(true);
                feed.SelectedIndex=0;feed.ScrollIntoView(filtered[0]);feed.UpdateLayout();
                var item=feed.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
                if(item!=null)item.Focus();
                return true;
            }
            if(key==Key.F11 || (Keyboard.Modifiers&ModifierKeys.Control)!=0 &&
               (key==Key.OemPlus || key==Key.OemMinus || key==Key.Add || key==Key.Subtract ||
                key==Key.D0 || key==Key.NumPad0))return false;
            // Native editing shortcuts, Ctrl+A, Delete, space, arrows and IME
            // composition belong to the text field, never to the selected row.
            return true;
        }
        void StopSearch(){
            searchDelay.Stop();
            if(lookupStop!=null){lookupStop.Cancel();lookupStop.Dispose();lookupStop=null;}
            foreach(var row in matched)row.SetHit(null);
            matched.Clear();query=null;searching=false;lookupError=false;
        }
        void ReleaseSearch(){
            StopSearch();
            if(session!=null){session.Clear();session=null;}
        }
        void SearchChanged(){
            if(exiting || cleaning)return;
            CancelImageClick();
            CloseRowMenu();Dismiss();StopSearch();
            Show("SearchHint",searchBox.Text.Length==0);
            Show("ClearSearch",searchBox.Text.Length>0);
            Show("FindShortcut",searchBox.Text.Length==0);
            string value=searchBox.Text.Trim();
            if(value.Length>0){
                if(session==null)session=new SearchSession(store,fastIndex);
                query=new Keyword(value);lookupStop=new CancellationTokenSource();
                searching=true;searchDelay.Start();
            }else ReleaseSearch();
            Refresh();
            if(filtered.Count!=0)feed.ScrollIntoView(filtered[0]);
        }
        sealed class Result {
            internal ClipRow Row;
            internal SearchHit Hit;
            internal bool Failed;
        }
        static Result Lookup(ClipRow row,Keyword term,SearchSession source,CancellationToken stop){
            var result=new Result{Row=row};
            try{result.Hit=source.Find(row.Entry,term,stop);}
            catch(OperationCanceledException){throw;}
            catch(Exception){result.Failed=true;}
            return result;
        }
        void AcceptHit(Result result,bool liveUpdate){
            var row=result.Row;
            if(row.Removed || exiting || query==null)return;
            if(result.Failed){
                if(row.IsImage && indexingEnabled && !noReader && !failedImages.Contains(row)){
                    QueueImage(row,true);ProcessImages();
                }else lookupError=true;
                return;
            }
            if(result.Hit==null)return;
            row.SetHit(result.Hit);
            if(matched.Add(row) && Matches(row)){
                if(liveUpdate)InsertVisible(row,false);
            }
        }
        async void RunSearch(){
            if(query==null || exiting)return;
            var term=query;var source=session;var token=lookupStop.Token;
            var list=rows.ToArray();
            int next=0;
            try {
                while(next<list.Length){
                    var batch=await Task.Run(delegate{
                        var hits=new List<Result>();
                        var watch=Stopwatch.StartNew();
                        do{
                            token.ThrowIfCancellationRequested();
                            var row=list[next++];
                            if(row.IsImage && !row.Entry.HasImageText)continue;
                            var item=Lookup(row,term,source,token);
                            if(item.Hit!=null || item.Failed)hits.Add(item);
                        }while(next<list.Length && watch.ElapsedMilliseconds<140 && hits.Count<1200);
                        return hits;
                    },token);
                    if(exiting || term!=query || token.IsCancellationRequested)return;
                    bool replace=filtered.Count==0 || (batch.Count>128 && previewRow==null && menuRow==null &&
                        feed.SelectedIndex<0 && (scroller==null || scroller.VerticalOffset<.5));
                    foreach(var hit in batch)AcceptHit(hit,!replace);
                    if(replace && batch.Count>0)Refresh();
                    else UpdateFooter();
                }
            }catch(OperationCanceledException){}
            catch(Exception){if(term==query)lookupError=true;}
            finally{
                if(!exiting && term==query){
                    searching=false;UpdateFooter();
                }
            }
        }
        async void MatchNewItem(ClipRow row){
            if(exiting || query==null || row.Removed)return;
            if(cleaning){recheckWhenCleanEnds=true;return;}
            var term=query;var source=session;var token=lookupStop.Token;
            try{
                var item=await Task.Run(()=>Lookup(row,term,source,token),token);
                if(exiting || term!=query || row.Removed || token.IsCancellationRequested)return;
                if(cleaning){recheckWhenCleanEnds=true;return;}
                AcceptHit(item,true);UpdateFooter();
            }catch(OperationCanceledException){}
            catch(Exception){if(term==query)lookupError=true;}
        }
        void DiscardResult(ClipRow row){
            if(viewing==row)ClosePicture();
            row.Removed=true;failedImages.Remove(row);fastIndex.Forget(row.Entry);
            if(session!=null)session.Forget(row.Entry);
            matched.Remove(row);row.SetHit(null);
        }
        void RenderSearchStatus(){
            bool active=query!=null;
            bool pictures=active && tab!=1;
            bool working=pictures && outstandingImages>0 && !cleaning;
            bool unavailable=pictures && noReader && rows.Any(r=>r.IsImage && !r.Entry.HasImageText);
            bool issues=active && (lookupError || (pictures && failedImages.Count!=0));
            bool busy=active && (working || searching);
            string count=filtered.Count.ToString("N0");
            var status=N<TextBlock>("SearchStatus");
            status.Text=busy?Strings.T(searching?"搜索中…":"识别中…"):
                unavailable?Strings.T("无识别包"):issues?Strings.T("部分跳过"):"";
            status.ToolTip=unavailable?Strings.T("未找到本机文字识别语言包。\n仍可搜索文本和已识别的图片。"):
                issues?Strings.T("部分内容无法读取或识别。"):
                working?Strings.T("正在本机识别图片，剩余 {0} 张",outstandingImages):null;
            Show("SearchStatus",status.Text.Length!=0);
            if(!active)return;
            Set("Count",Strings.T("找到 {0} 条",count));
            if(filtered.Count>0)return;
            Set("EmptyTitle",busy?Strings.T(searching?"正在搜索…":"正在识别图片…"):Strings.T("没有匹配的记录"));
            Set("EmptyHint",searching?Strings.T("正在查找本地历史记录。"):
                working?Strings.T("正在本机识别图片，剩余 {0} 张",outstandingImages):
                unavailable?Strings.T("未找到本机文字识别语言包。\n仍可搜索文本和已识别的图片。"):
                issues?Strings.T("部分内容无法读取或识别。"):Strings.T("请尝试其他关键词或切换分类。"));
        }

        bool Matches(ClipRow row){
            return !row.Removed && (tab==0 || (tab==2)==row.IsImage) && (query==null || row.HasHit);
        }
        IEnumerable<ClipRow> OrderedRows(){
            var list=rows.Where(Matches);
            return list.Where(r=>r.Pinned).OrderByDescending(r=>r.PinOrder).Concat(list.Where(r=>!r.Pinned));
        }
        void InsertVisible(ClipRow row,bool newest){
            int left=0,right=filtered.Count;
            while(left<right){
                int mid=left+(right-left)/2;
                var r=filtered[mid];
                if(r.PinOrder>row.PinOrder || (r.PinOrder==row.PinOrder && !newest &&
                    String.CompareOrdinal(r.Entry.Id,row.Entry.Id)>0))left=mid+1;
                else right=mid;
            }
            filtered.Insert(left,row);InsertedOnTimeline(left);
        }
    }
}
