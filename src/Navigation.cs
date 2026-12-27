using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace XClip
{
    internal sealed partial class Panel
    {
        HistoryRail rail;
        ScrollViewer scroller;
        ClipRow previewRow, chosenRow, pendingPreview;
        int previewPosition=-1;
        readonly DispatcherTimer hoverDwell=new DispatcherTimer{Interval=MotionClock.Delay(42)};
        readonly DispatcherTimer centerMotion=new DispatcherTimer(DispatcherPriority.Render){Interval=MotionClock.Delay(15)};
        readonly Stopwatch browseTime=new Stopwatch();
        long motionFrame;
        int centerAttempts;

        void InitializeNavigator(){
            rail=new HistoryRail();
            N<Grid>("RailHost").Children.Add(rail);
            rail.PreviewIndex=QueuePreview;
            rail.PickIndex=CommitMarker;
            rail.EndPreview=EndHover;
            rail.RightClick=delegate(int index,Point point){
                if(!CanBrowse(index))return;
                var targetRow=filtered[index];
                var anchor=rail.TranslatePoint(point,contentArea);
                ShowRowMenu(targetRow,anchor);
            };
            hoverDwell.Tick+=delegate{
                hoverDwell.Stop();
                if(pendingPreview==null)return;
                int index=rail.Current;
                if(CanBrowse(index) && filtered[index]==pendingPreview)PreviewMarker(index);
                pendingPreview=null;
            };
            centerMotion.Tick+=delegate{CenterStep();};
            feed.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler(FeedScrolled));
            feed.PreviewMouseWheel+=delegate{ CancelBrowse(true); };
            feed.PreviewMouseDown+=delegate{ CancelBrowse(false); };
            feed.IsVisibleChanged+=delegate{if(!feed.IsVisible)CancelBrowse(true);};
            rail.SizeChanged+=delegate{if(previewRow!=null)StartCentering();};
        }
        bool CanBrowse(int index){
            return index>=0 && index<filtered.Count && !erasing && !copying && !confirming &&
                   !settings && viewing==null && !draggingSize && !exiting && menuRow==null;
        }
        void UpdateRail(){
            if(rail==null)return;
            rail.SetCount(filtered.Count);
            Show("RailHost",filtered.Count>0);
            if(previewRow!=null)ShowPosition();
        }
        void QueuePreview(int index){
            if(!CanBrowse(index))return;
            if(previewRow==filtered[index]){
                hoverDwell.Stop();pendingPreview=null;
                return;
            }
            // Protect the path from a clicked line to its card. A diagonal move
            // often crosses another line before leaving the rail.
            bool justPicked=previewRow!=null && previewRow==chosenRow;
            pendingPreview=filtered[index];
            if(justPicked)hoverDwell.Stop();
            if(!hoverDwell.IsEnabled){
                hoverDwell.Interval=MotionClock.Delay(justPicked?125:previewRow==null?42:24);
                hoverDwell.Start();
            }
        }
        void ShowPosition(){
            if(previewPosition>=0 && previewPosition<filtered.Count)
                Set("Count",(previewPosition+1).ToString("N0")+"  /  "+filtered.Count.ToString("N0"));
        }
        void PreviewMarker(int index){
            if(!CanBrowse(index))return;
            hoverDwell.Stop();pendingPreview=null;
            if(previewRow==filtered[index] && previewPosition==index)return;
            previewPosition=index;previewRow=filtered[index];
            Dismiss();
            pressed=null;
            ShowPosition();
            StartCentering();
        }
        void CommitMarker(int index){
            if(!CanBrowse(index))return;
            PreviewMarker(index);
            var row=filtered[index];
            chosenRow=row;
            feed.SelectedIndex=index;
            if(cleaning)Choose(row,false);
            // Selection never calls ClipboardBridge.Write, SendInput or activation of another app.
            var item=feed.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem;
            if(item!=null && item.IsVisible && window.IsActive)item.Focus();
        }
        void StopCentering(){
            centerMotion.Stop();
            browseTime.Reset();
        }
        void EndHover(){
            hoverDwell.Stop();pendingPreview=null;
            StopCentering();
            if(previewRow==null)return;
            bool keep=chosenRow==previewRow && !settings && !exiting;
            previewPosition=-1;previewRow=null;
            UpdateFooter();
            SyncCards();
            if(keep)feed.ScrollIntoView(chosenRow);
        }
        void CancelBrowse(bool unselect){
            if(rail==null)return;
            if(unselect)chosenRow=null;
            if(rail.Current>=0)rail.Reset();
            else EndHover();
            if(unselect)SyncCards();
        }
        void ResetTimeline(){
            CancelBrowse(true);
            if(rail!=null)rail.Track(0);
        }
        void FeedScrolled(object sender,ScrollChangedEventArgs e){
            if(e.OriginalSource is ScrollViewer)scroller=(ScrollViewer)e.OriginalSource;
            if(previewRow==null)SyncCards();
        }
        void StartCentering(){
            if(previewRow==null)return;
            if(scroller==null && feed.Template!=null)
                scroller=feed.Template.FindName("PART_ScrollViewer",feed) as ScrollViewer;
            centerAttempts=0;
            motionFrame=0;browseTime.Restart();
            var container=feed.ItemContainerGenerator.ContainerFromIndex(previewPosition) as ListBoxItem;
            if(container==null || container.DataContext!=previewRow){
                feed.ScrollIntoView(previewRow);
            }
            SyncCards();
            centerMotion.Start();
        }
        void CenterStep(){
            if(!CanBrowse(previewPosition) || previewRow!=filtered[previewPosition]){
                StopCentering();return;
            }
            long elapsed=browseTime.ElapsedMilliseconds/MotionClock.Unit;
            var item=feed.ItemContainerGenerator.ContainerFromIndex(previewPosition) as ListBoxItem;
            if(scroller==null && feed.Template!=null)
                scroller=feed.Template.FindName("PART_ScrollViewer",feed) as ScrollViewer;
            if(item==null || item.DataContext!=previewRow || scroller==null || item.ActualHeight<=0){
                if(++centerAttempts>6 || elapsed>480){StopCentering();return;}
                feed.ScrollIntoView(previewRow);
                return;
            }
            SyncCards();
            double y=item.TranslatePoint(new Point(0,item.ActualHeight*.5),feed).Y;
            // Place the preview next to the hovered line, keeping the whole card
            // visible when the line is close to an edge of the viewport.
            double aim=rail.TranslatePoint(new Point(0,rail.CenterY(previewPosition)),feed).Y;
            double inset=Math.Min(feed.ActualHeight*.5,item.ActualHeight*.5+8);
            double displacement=y-Math.Max(inset,Math.Min(feed.ActualHeight-inset,aim));
            double current=scroller.VerticalOffset;
            double target=Math.Max(0,Math.Min(scroller.ScrollableHeight,current+displacement));
            double step=Math.Max(1,elapsed-motionFrame);motionFrame=elapsed;
            bool smooth=rail.AnimationsEnabled && elapsed<200;
            double portion=smooth?1-Math.Exp(-step/42.0):1.0;
            if(Math.Abs(target-current)>.45){
                double delta=(target-current)*portion;
                if(Math.Abs(delta)<.95)delta=target-current;
                scroller.ScrollToVerticalOffset(current+delta);
            }
            if(elapsed>320 || (elapsed>180 && Math.Abs(target-current)<.45))StopCentering();
        }
        static DoubleAnimation Ease(double from,double target,int ms){
            return new DoubleAnimation(from,target,MotionClock.Delay(ms)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        }
        static bool Expanded(string state){return state=="spot" || state=="chosen";}
        void AnimateHeight(ListBoxItem item,bool expand){
            var row=item.DataContext as ClipRow;
            if(row==null || row.Failed || item.Template==null)return;
            var body=item.Template.FindName("CardPresenter",item) as ContentPresenter;
            if(body==null || body.ContentTemplate==null || VisualTreeHelper.GetChildrenCount(body)==0)return;
            FrameworkElement element;
            try{element=body.ContentTemplate.FindName(row.IsImage?"Pic":row.HasHit?"HitText":"Text",body) as FrameworkElement;}
            catch(InvalidOperationException){return;} // Template was just detached by a filter change.
            if(element==null)return;
            if(!row.IsImage){
                // A two-line excerpt takes less space immediately. Animate its
                // remaining height so the cards below do not jump on collapse.
                double height=element.ActualHeight;
                element.BeginAnimation(FrameworkElement.MinHeightProperty,null);
                if(!expand && height>48)element.BeginAnimation(FrameworkElement.MinHeightProperty,Ease(height,48,155));
            }
            var prop=row.IsImage?FrameworkElement.HeightProperty:FrameworkElement.MaxHeightProperty;
            double from=(double)element.GetValue(prop);
            double to=row.IsImage?(expand?138:98):(expand?96:48);
            if(!double.IsInfinity(from) && !double.IsNaN(from) && Math.Abs(from-to)>.01)
                element.BeginAnimation(prop,Ease(from,to,155));
        }
        void StyleCard(ListBoxItem item,string state){
            var previous=(string)item.Tag;
            if(previous==state)return;
            if(rail.AnimationsEnabled && Expanded(previous)!=Expanded(state))AnimateHeight(item,Expanded(state));
            bool soft=state=="near",faint=state=="far";
            double scale=soft ? .925 : faint ? .865 : 1,alpha=soft ? .62 : faint ? .38 : 1;
            var tr=item.RenderTransform as ScaleTransform;
            if(tr==null || tr.IsFrozen){
                item.RenderTransformOrigin=new Point(.5,.5);
                item.RenderTransform=tr=new ScaleTransform();
            }
            var prior=tr.ScaleX;
            var opacity=item.Opacity;
            item.Tag=state;
            tr.BeginAnimation(ScaleTransform.ScaleXProperty,null);
            tr.BeginAnimation(ScaleTransform.ScaleYProperty,null);
            item.BeginAnimation(UIElement.OpacityProperty,null);
            tr.ScaleX=tr.ScaleY=scale;item.Opacity=alpha;
            if(!rail.AnimationsEnabled)return;
            if(Math.Abs(prior-scale)>.0001){
                var curve=Ease(prior,scale,165);
                tr.BeginAnimation(ScaleTransform.ScaleXProperty,curve);
                tr.BeginAnimation(ScaleTransform.ScaleYProperty,curve);
            }
            if(Math.Abs(opacity-alpha)>.0001)item.BeginAnimation(UIElement.OpacityProperty,Ease(opacity,alpha,145));
        }
        void SyncCards(){
            if(rail==null || filtered.Count==0 || feed.ActualHeight<=0 || settings)return;
            if(stack==null || !feed.IsAncestorOf(stack))stack=FindStack(feed);
            if(stack==null)return;
            double best=double.MaxValue;
            int current=-1;
            foreach(UIElement child in stack.Children){
                var item=child as ListBoxItem;
                if(item==null || item.ActualHeight<1)continue;
                var row=item.DataContext as ClipRow;
                if(row==null)continue;
                int index=feed.ItemContainerGenerator.IndexFromContainer(item);
                if(index<0 || index>=filtered.Count)continue;
                double y=item.TranslatePoint(new Point(0,item.ActualHeight*.5),feed).Y;
                double distance=Math.Abs(y-feed.ActualHeight*.5);
                bool chosen=chosenRow==row;
                if(previewRow==null){
                    StyleCard(item,chosen?"chosen":null);
                    if(y+item.ActualHeight*.5>0 && y-item.ActualHeight*.5<feed.ActualHeight){
                        if(chosen || item.IsKeyboardFocusWithin)distance=-2;
                        else if(scroller==null || scroller.VerticalOffset<.5)distance=y;
                        else if(scroller.ScrollableHeight-scroller.VerticalOffset<.5)distance=feed.ActualHeight-y;
                        if(distance<best){best=distance;current=index;}
                    }
                } else {
                    int offset=Math.Abs(index-previewPosition);
                    StyleCard(item,offset==0?"spot":offset==1?"near":"far");
                }
            }
            if(previewRow==null && current>=0){
                rail.Track(current);
                var last=filtered.Count<=rail.VisibleCount && (scroller==null || scroller.ScrollableHeight<.5)
                    ?feed.ItemContainerGenerator.ContainerFromIndex(filtered.Count-1) as ListBoxItem:null;
                double end=last!=null?last.TranslatePoint(new Point(0,last.ActualHeight),feed).Y:0;
                rail.MatchContentHeight(end);
            }
        }
        void InsertedOnTimeline(int index){
            if(previewRow!=null && index<=previewPosition)previewPosition++;
            rail.InsertAt(index);
            if(previewRow!=null)StartCentering();
        }
    }
}
