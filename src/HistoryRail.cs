using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace XClip
{
    internal static class MotionClock
    {
        // Software rendering for the optional example GIF takes multiple display frames.
        // Slow the test clock only for that export. The desktop build uses wall time.
#if RENDER_PREVIEW
        internal const int Unit=4;
#else
        internal const int Unit=1;
#endif
        internal static TimeSpan Delay(int milliseconds){return TimeSpan.FromMilliseconds(Unit*milliseconds);}
    }

    // The slots form a contiguous window over the filtered list, never a
    // statistical sample or groups of entries. Drawing cost depends on height.
    internal sealed class HistoryRail : FrameworkElement
    {
        const double Pitch=15.0;
        const double Inset=12.0;
        int count, first, hover=-1, anchor=-1;
        int wheelRemainder;
        double contentHeight=double.PositiveInfinity;
        bool dragging, releasing;
        System.Drawing.Point? openingPointer;
        int motionThreshold;
        internal void GuardOpening(System.Drawing.Point cursor,double dpi){
            openingPointer=cursor;
            motionThreshold=WindowSize.PixelsAt(4,dpi);
        }
        internal bool AllowHover(System.Drawing.Point cursor){
            if(!openingPointer.HasValue)return true;
            var p=openingPointer.Value;
            if(Math.Abs(cursor.X-p.X)<motionThreshold && Math.Abs(cursor.Y-p.Y)<motionThreshold)return false;
            openingPointer=null;
            return true;
        }
        readonly DispatcherTimer edgeScroll;
        int direction;
        public Action<int> PreviewIndex, PickIndex;
        public Action EndPreview;
        public Action<int, Point> RightClick;
        static readonly DependencyProperty WaveProperty=DependencyProperty.Register("Wave",typeof(double),
            typeof(HistoryRail),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly DependencyProperty EmphasisProperty=DependencyProperty.Register("Emphasis",typeof(double),
            typeof(HistoryRail),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        internal int First { get{return first;} }
        internal int Current { get{return hover;} }
        internal int Count { get{return count;} }
        internal int VisibleCount {get{return Math.Min(count,Math.Max(1,(int)Math.Floor((ActualHeight-2*Inset)/Pitch)));}}
        internal void MatchContentHeight(double height){
            // With only a few clips the marks belong next to the cards, not
            // next to empty space. Freeze hit targets throughout scrubbing.
            if(hover>=0 || dragging)return;
            double span=height>0?Math.Ceiling(height):double.PositiveInfinity;
            if(contentHeight==span)return;
            contentHeight=span;InvalidateVisual();
        }
        internal double CenterY(int index){
            int n=VisibleCount;
            double height=Math.Min(ActualHeight,Math.Max(2*Inset+n*Pitch,contentHeight));
            return height*.5+(index-first-(n-1)*.5)*Pitch;
        }
        internal int HitIndex(double y,bool clamp){
            if(count<=0 || ActualHeight<=0 || double.IsNaN(y))return -1;
            var slot=(int)Math.Floor((y-CenterY(first))/Pitch+.5);
            if(clamp)slot=Math.Max(0,Math.Min(VisibleCount-1,slot));
            return slot>=0 && slot<VisibleCount?first+slot:-1;
        }
        internal bool AnimationsEnabled {get{return SystemParameters.ClientAreaAnimation;}}
        internal HistoryRail(){
            Focusable=false;
            SnapsToDevicePixels=true;
            ClipToBounds=true;
            edgeScroll=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(135)};
            edgeScroll.Tick+=delegate {
                if(!dragging || !IsMouseCaptured){StopEdge();return;}
                if(Shift(direction)){
                    edgeScroll.Interval=TimeSpan.FromMilliseconds(82);
                    Inspect(direction>0?first+VisibleCount-1:first,true);
                }else StopEdge();
            };
            SizeChanged+=delegate{
                Reframe(hover>=0?hover:anchor);
                InvalidateVisual();
            };
            IsVisibleChanged+=delegate{if(!IsVisible)Reset();};
        }
        void Transition(DependencyProperty property,double to,int milliseconds){
            double from=(double)GetValue(property);
            BeginAnimation(property,null);
            SetValue(property,to);
            if(milliseconds==0 || !AnimationsEnabled || Math.Abs(to-from)<.01)return;
            var a=new DoubleAnimation(from,to,MotionClock.Delay(milliseconds)){
                FillBehavior=FillBehavior.Stop,
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}
            };
            BeginAnimation(property,a,HandoffBehavior.SnapshotAndReplace);
        }
        void Reframe(int index){
            int slots=VisibleCount;
            int limit=Math.Max(0,count-slots);
            if(index<0 || slots==0)first=0;
            else if(index<first || index>=first+slots || hover<0)
                first=Math.Max(0,Math.Min(limit,index-slots/2));
            first=Math.Max(0,Math.Min(limit,first));
            if(hover>=0)Transition(WaveProperty,hover-first,0);
        }
        internal void SetCount(int n){
            if(n==count)return;
            count=Math.Max(0,n);
            if(hover<0)contentHeight=double.PositiveInfinity;
            if(hover>=count)Reset();
            anchor=Math.Min(anchor,count-1);
            Reframe(hover>=0?hover:anchor);
            InvalidateVisual();
        }
        internal void InsertFirst(){InsertAt(0);}
        internal void InsertAt(int index){
            count++;
            if(hover>=index){first++;hover++;}
            if(anchor>=index)anchor++;
            Reframe(hover>=0?hover:anchor);
            InvalidateVisual();
        }
        internal void Track(int index){
            if(hover>=0 || count==0)return;
            index=Math.Max(0,Math.Min(count-1,index));
            if(index==anchor)return;
            anchor=index;
            Reframe(anchor);
            InvalidateVisual();
        }
        bool Shift(int delta){
            int next=Math.Max(0,Math.Min(count-VisibleCount,first+delta));
            if(first==next)return false;
            first=next;
            InvalidateVisual();
            return true;
        }
        internal void Inspect(int index,bool instant){
            if(index<0 || index>=count){Reset();return;}
            if(index==hover)return;
            int prior=hover;
            hover=index;
            if(index<first || index>=first+VisibleCount)Reframe(index);
            Cursor=Cursors.Hand;
            Transition(WaveProperty,hover-first,instant || prior<0 || Math.Abs(prior-index)>4?0:135);
            if(prior<0)Transition(EmphasisProperty,1,instant?0:140);
            InvalidateVisual();
            if(PreviewIndex!=null)PreviewIndex(index);
        }
        internal void Pick(int index){
            if(index<0 || index>=count)return;
            Inspect(index,false);
            if(PickIndex!=null)PickIndex(index);
        }
        void StopEdge(){edgeScroll.Stop();direction=0;}
        void StopDrag(){
            StopEdge();dragging=false;
            if(IsMouseCaptured){releasing=true;ReleaseMouseCapture();releasing=false;}
        }
        internal void Reset(){
            StopDrag();
            wheelRemainder=0;
            Cursor=null;
            if(hover<0)return;
            hover=-1;
            Transition(EmphasisProperty,0,155);
            InvalidateVisual();
            if(EndPreview!=null)EndPreview();
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            // Moving a window under a stationary pointer also generates WPF mouse moves.
            if(openingPointer.HasValue && !AllowHover(System.Windows.Forms.Cursor.Position))return;
            var p=e.GetPosition(this);
            int index=HitIndex(p.Y,dragging);
            if(index>=0)Inspect(index,false);
            else if(hover>=0)Reset();
            if(!dragging)return;
            int dir=p.Y<=CenterY(first)-2 && first>0?-1:
               p.Y>=CenterY(first+VisibleCount-1)+2 && first+VisibleCount<count?1:0;
            if(dir!=direction){
                StopEdge();direction=dir;
                if(dir!=0){edgeScroll.Interval=TimeSpan.FromMilliseconds(215);edgeScroll.Start();}
            }
            e.Handled=true;
        }
        protected override void OnMouseLeave(MouseEventArgs e){
            base.OnMouseLeave(e);
            if(!dragging)Reset();
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
            base.OnMouseLeftButtonDown(e);
            openingPointer=null;
            double y=e.GetPosition(this).Y;
            int index=HitIndex(y,false);
            if(index<0){
                if(count<=VisibleCount)return;
                int direction=y<CenterY(first)?-1:1;
                if(Shift(direction*Math.Max(1,VisibleCount-1))){
                    Inspect(HitIndex(y,true),false);
                    e.Handled=true;
                }
                return;
            }
            e.Handled=true;
            dragging=CaptureMouse();
            Inspect(index,false);
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
            base.OnMouseLeftButtonUp(e);
            if(!dragging)return;
            e.Handled=true;
            var p=e.GetPosition(this);
            int index=HitIndex(p.Y,true);
            StopDrag();
            if(p.X>=-10 && p.X<ActualWidth+10)Pick(index);
            if(!IsMouseOver)Reset();
        }
        protected override void OnLostMouseCapture(MouseEventArgs e){
            base.OnLostMouseCapture(e);
            if(!releasing && dragging)Reset();
        }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e){
            base.OnMouseRightButtonUp(e);
            openingPointer=null;
            var point=e.GetPosition(this);
            int index=HitIndex(point.Y,false);
            if(index<0 || RightClick==null)return;
            e.Handled=true;
            RightClick(index,point);
        }
        internal void Wheel(int delta,double y){
            openingPointer=null;
            if(count==0)return;
            wheelRemainder+=delta;
            int notches=wheelRemainder/120;
            wheelRemainder-=notches*120;
            if(notches==0)return;
            int index=HitIndex(y,true);
            int amount=(Keyboard.Modifiers & ModifierKeys.Control)!=0?Math.Max(1,VisibleCount-1):3;
            // Keep the hit target under the pointer, including at both ends.
            // Clamping only the viewport avoids committing a different line on click.
            int slot=index-first;
            Shift(-notches*amount);
            Inspect(first+slot,false);
        }
        protected override void OnMouseWheel(MouseWheelEventArgs e){
            base.OnMouseWheel(e);
            Wheel(e.Delta,e.GetPosition(this).Y);
            e.Handled=true;
        }
        static void Chevron(DrawingContext dc,Brush ink,double y, int direction){
            dc.PushOpacity(.38);
            var pen=new Pen(ink,1.25){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            dc.DrawLine(pen,new Point(10,y),new Point(13,y+direction*2.3));
            dc.DrawLine(pen,new Point(13,y+direction*2.3),new Point(16,y));
            dc.Pop();
        }
        protected override void OnRender(DrawingContext dc){
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
            var ink=TryFindResource("Ink") as Brush ?? Brushes.DimGray;
            var accent=TryFindResource("Accent") as Brush ?? ink;
            int n=VisibleCount;
            if(n<1)return;
            double strength=(double)GetValue(EmphasisProperty), wave=(double)GetValue(WaveProperty);
            if(first>0)Chevron(dc,ink,CenterY(first)-11,-1);
            if(first+n<count)Chevron(dc,ink,CenterY(first+n-1)+11,1);
            for(int i=0;i<n;i++){
                double distance=Math.Abs(wave-i);
                double lift=strength*Math.Exp(-.41*distance*distance);
                double on=(first+i==anchor ? 1-strength:0);
                double w=9+20*lift+4*on;
                double opacity=(.51-.27*strength)+.73*strength*Math.Exp(-1.8*distance*distance)+.23*on;
                double thickness=2+.45*lift;
                double y=CenterY(first+i);
                dc.PushOpacity(Math.Min(1,opacity));
                dc.DrawRoundedRectangle(lift>.5 || on>.5 ? accent : ink,null,new Rect(8,y-thickness*.5,w,thickness),.8,.8);
                dc.Pop();
            }
        }
    }
}
