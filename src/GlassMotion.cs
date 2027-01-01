using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace XClip
{
    // One moving lens under the native radio buttons, or inside a native CheckBox.
    // At rest the labels stay native. Only a lifted lens samples the label row.
    internal sealed class GlassMotion : FrameworkElement
    {
        static DependencyProperty PaintProperty(string name,Type type,object value) {
            return DependencyProperty.Register(name,type,typeof(GlassMotion),
                new FrameworkPropertyMetadata(value,FrameworkPropertyMetadataOptions.AffectsRender,
                    delegate(DependencyObject o,DependencyPropertyChangedEventArgs e){((GlassMotion)o).UpdateLayer();}));
        }
        internal static readonly DependencyProperty Travel = PaintProperty("Travel",typeof(double),1.0);
        internal static readonly DependencyProperty Pressure = PaintProperty("Pressure",typeof(double),0.0);
        static readonly DependencyProperty Face = PaintProperty("Face",typeof(Brush),Brushes.White);
        static readonly DependencyProperty Tone = PaintProperty("Tone",typeof(Brush),Brushes.DodgerBlue);
        static readonly DependencyProperty Off = PaintProperty("Off",typeof(Brush),Brushes.LightGray);
        static readonly DependencyProperty Down = DependencyProperty.Register("Down",typeof(bool),typeof(GlassMotion),
            new PropertyMetadata(false,delegate(DependencyObject o,DependencyPropertyChangedEventArgs e){
                var lens=(GlassMotion)o;
                bool down=(bool)e.NewValue;
                if(!lens.held)lens.Lift(down);
            }));

        internal struct Pose {
            internal double X, Width, Height, Light, Tint;
            internal Pose(double x,double w,double h,double light,double tint){
                X=x;Width=w;Height=h;Light=light;Tint=tint;
            }
        }
        readonly CheckBox toggle;
        RadioButton selected;
        Pose start;
        System.Windows.Controls.Panel labels;
        FrameworkElement input;
        bool held, dragging, raised;
        double anchor, pointer, offset;
        double sampleX, previousX;
        int sampleTime, previousTime;
        Pose origin;
        Pose? drop;
        RadioButton pressed;
        ToggleButton clickTarget;
        AnimationClock travelClock, pressureClock;
        bool flat;
        internal void SetFlat(bool value){
            if(flat==value)return;
            flat=value;
            Reset();
        }
        internal const int TabMs=415, SwitchMs=325;
        internal const int TabClickMs=300, SwitchClickMs=240;

        GlassMotion(CheckBox box) {
            toggle=box;
            IsHitTestVisible=false;
            SnapsToDevicePixels=false;
            IsVisibleChanged+=delegate{if(!IsVisible)Reset();};
            SizeChanged+=delegate{Reset();};
        }

        internal static GlassMotion Attach(Grid host,string face="SegOn") {
            var lens=new GlassMotion(null);
            var group=(System.Windows.Controls.Panel)host.Children[0];
            lens.labels=group;
            lens.WatchPointer(host);
            lens.SetResourceReference(Face,face);
            lens.SetResourceReference(Tone,"Accent");
            host.Children.Insert(0,lens);
            foreach(RadioButton button in group.Children){
                if(button.IsChecked==true)lens.Select(button);
                button.Checked+=delegate(object sender,RoutedEventArgs e){lens.Select((RadioButton)sender);};
                button.SizeChanged+=delegate{lens.Reset();};
            }
            return lens;
        }
        internal static GlassMotion Attach(CheckBox box) {
            var lens=new GlassMotion(box);
            box.Content=lens;
            lens.SetResourceReference(Tone,"ToggleOn");
            lens.SetResourceReference(Off,"ToggleOff");
            lens.WatchPointer(box);
            lens.WatchPress(box);
            box.Checked+=lens.Flip;
            box.Unchecked+=lens.Flip;
            return lens;
        }
        void WatchPress(ButtonBase button){
            SetBinding(Down,new Binding("IsPressed"){Source=button,Mode=BindingMode.OneWay});
        }
        void Lift(bool down){
            Animate(Pressure,(double)GetValue(Pressure),down?1:0,down?125:205);
        }
        void UpdateLayer(){
            if(labels==null)return;
            bool up=!flat && ((double)GetValue(Pressure)>.001 || (double)GetValue(Travel)<1);
            if(raised==up)return;
            raised=up;
            System.Windows.Controls.Panel.SetZIndex(this,up?1:0);
        }
        void WatchPointer(FrameworkElement target){
            input=target;
            target.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                if(held || e.Handled || !target.IsEnabled || Keyboard.Modifiers!=ModifierKeys.None)return;
                double x=e.GetPosition(this).X;
                var button=toggle!=null?(ButtonBase)toggle:At(x);
                if(button==null || !button.IsEnabled)return;
                button.Focus();
                if(!target.CaptureMouse())return;
                e.Handled=true;
                PressAt(x,e.Timestamp);
            };
            target.PreviewMouseMove+=delegate(object sender,MouseEventArgs e){
                if(!held)return;
                // A queued move can see the physical button already up. Keep capture
                // until the matching MouseUp supplies its final point, or capture is lost.
                if(e.LeftButton==MouseButtonState.Pressed)DragTo(e.GetPosition(this).X,e.Timestamp);
            };
            target.PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){
                if(!held)return;
                e.Handled=true;
                ReleaseAt(e.GetPosition(this),e.Timestamp);
            };
            target.LostMouseCapture+=delegate{if(held && !target.IsMouseCaptured)Release(false);};
            target.IsEnabledChanged+=delegate{if(held && !target.IsEnabled)Release(false);};
            target.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape && CancelGesture())e.Handled=true;
            };
        }
        RadioButton At(double x){
            RadioButton nearest=null;
            double best=Double.MaxValue;
            foreach(RadioButton item in labels.Children){
                double center=item.TranslatePoint(new Point(item.ActualWidth/2,0),this).X;
                if(Math.Abs(x-center)<best){nearest=item;best=Math.Abs(x-center);}
            }
            return nearest;
        }
        // Coordinates are local to the control, including under DPI and panel zoom.
        // The gesture previews a position only. Settings are committed once on release.
        internal void PressAt(double x,int time=0){
            if(held)return;
            origin=toggle==null?Current:Destination(null,toggle.IsChecked==true);
            anchor=pointer=x;
            sampleX=previousX=x;
            sampleTime=previousTime=time;
            pressed=toggle==null?At(x):null;
            held=true;
            dragging=false;
            offset=0;
            if(pressed!=null && pressed!=selected){
                start=origin;
                Animate(Travel,0,1,TabClickMs);
            }
            Lift(true);
            InvalidateVisual();
        }
        internal void DragTo(double x,int time=0){
            if(!held)return;
            // Keep two short windows of pointer history without a timer. This also
            // recognizes a flick after holding still on the selected button.
            if(unchecked(time-sampleTime)>=45){
                previousX=sampleX;previousTime=sampleTime;
                sampleX=x;sampleTime=time;
            }
            pointer=x;
            double dx=x-anchor;
            if(!dragging && Math.Abs(dx)<SystemParameters.MinimumHorizontalDragDistance)return;
            if(!dragging){
                dragging=true;
                Animate(Travel,1,1,0);
            }
            offset=dx;
            InvalidateVisual();
        }
        internal void ReleaseAt(Point p,int time){
            if(!held)return;
            DragTo(p.X,time);
            // Horizontal overshoot should land on the end option. Allow a little
            // more vertical drift on long swipes, but not a drag into another row.
            double drift=dragging?Math.Min(ActualHeight*.72,7+Math.Abs(offset)*.12):7;
            bool inside=p.Y>=-drift && p.Y<=ActualHeight+drift &&
                (dragging || (p.X>=-12 && p.X<=ActualWidth+12));
            bool flick=false;
            if(inside && dragging && pressed!=null && pressed==selected){
                int elapsed=unchecked(time-previousTime);
                double dx=p.X-previousX;
                if(elapsed>105){
                    elapsed=unchecked(time-sampleTime);
                    dx=p.X-sampleX;
                }
                double threshold=Math.Max(9,Math.Min(18,pressed.ActualWidth*.2));
                flick=elapsed>=0 && elapsed<=105 && Math.Abs(offset)>=threshold &&
                    Math.Sign(offset)*dx>=Math.Max(6,.23*elapsed);
            }
            Release(inside,flick);
        }
        static double Elastic(double excess){
            return 4.5*excess/(excess+10);
        }
        Pose DragPose(){
            bool knob=toggle!=null;
            var pose=knob?origin:Destination(pressed,false);
            double low=knob?2:0, high=Math.Max(low,ActualWidth-pose.Width-low);
            double x=pose.X+offset;
            pose.X=x<low ? low-Elastic(low-x) : x>high ? high+Elastic(x-high) : x;
            pose.Tint=knob?Math.Max(0,Math.Min(1,(x-low)/Math.Max(1,high-low))):0;
            pose.Light=SystemParameters.ClientAreaAnimation?1:0;
            return pose;
        }
        internal void Release(bool commit,bool flick=false){
            if(!held)return;
            Pose shown=Current;
            bool knob=toggle!=null;
            var choice=knob?null:(dragging?At(shown.X+shown.Width/2):pressed);
            // A short, decisive swipe advances one option. Never add momentum
            // to a drag that has already reached another option, or to a switch.
            if(flick && choice==pressed){
                int next=labels.Children.IndexOf(pressed)+Math.Sign(offset);
                if(next>=0 && next<labels.Children.Count)choice=(RadioButton)labels.Children[next];
            }
            bool change=commit && input.IsEnabled;
            if(knob && dragging)change&=(shown.Tint>=.5)!=(toggle.IsChecked==true);
            if(!knob)change&=choice!=null && choice.IsEnabled && choice!=selected;
            bool click=!dragging;
            held=dragging=false;
            pressed=null;
            if(input.IsMouseCaptured)input.ReleaseMouseCapture();
            Lift(false);
            if(!change){
                if(click && !knob && choice==selected)return;
                start=shown;
                Animate(Travel,0,1,knob?SwitchMs:TabMs);
                InvalidateVisual();
                return;
            }
            // Native keyboard and accessibility activation still follow the controls'
            // own path. A mouse gesture must send the same Checked and Click events.
            var button=knob?(ToggleButton)toggle:choice;
            drop=shown;
            clickTarget=click?button:null;
            try{
                button.SetCurrentValue(ToggleButton.IsCheckedProperty,button.IsChecked!=true);
            }finally{drop=null;clickTarget=null;}
            if(button.IsVisible)button.Focus();
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,button));
        }
        internal bool CancelGesture(){
            if(!held)return false;
            Release(false);
            return true;
        }
        void Reset(){
            bool captured=held && input!=null && input.IsMouseCaptured;
            held=dragging=false;
            pressed=null;
            if(captured)input.ReleaseMouseCapture();
            travelClock=pressureClock=null;
            BeginAnimation(Travel,null);
            BeginAnimation(Pressure,null);
            SetValue(Travel,1.0);
            SetValue(Pressure,0.0);
            UpdateLayer();
            InvalidateVisual();
        }
        void Animate(DependencyProperty property,double first,double last,int ms){
            bool moving=property==Travel;
            if(moving)travelClock=null;else pressureClock=null;
            BeginAnimation(property,null);
            if(flat || !IsVisible || !IsLoaded || ActualWidth<=0 || first==last || !SystemParameters.ClientAreaAnimation){
                SetValue(property,last);
                return;
            }
            // WPF can read the base value before the first tick, notably on rapid reversals.
            SetValue(property,first);
            var move=new DoubleAnimation(first,last,TimeSpan.FromMilliseconds(ms));
            if(property==Pressure)move.EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut};
            var clock=move.CreateClock();
            if(moving)travelClock=clock;else pressureClock=clock;
            clock.Completed+=delegate{
                if(clock!=(moving?travelClock:pressureClock))return;
                if(moving)travelClock=null;else pressureClock=null;
                SetValue(property,last);
                BeginAnimation(property,null);
            };
            ApplyAnimationClock(property,clock);
        }
        void Select(RadioButton button) {
            if(selected==button)return;
            // A click is already travelling toward this button from mouse-down.
            // Keep its clock and origin so mouse-up never restarts the easing.
            bool continuing=button==clickTarget;
            bool hasOrigin=selected!=null && selected.ActualWidth>0;
            if(!continuing && hasOrigin)start=drop??Current;
            selected=button;
            WatchPress(button);
            if(!continuing){
                if(hasOrigin && button.ActualWidth>0)Animate(Travel,0,1,TabMs);
                else Reset();
            }
            InvalidateVisual();
        }
        void Flip(object sender,RoutedEventArgs e){
            // IsChecked is already the new value when Checked/Unchecked fires.
            start=drop??Sample(toggle.IsChecked!=true);
            Animate(Travel,0,1,clickTarget==toggle?SwitchClickMs:SwitchMs);
            InvalidateVisual();
        }
        internal Pose Current {get{return Sample(toggle!=null && toggle.IsChecked==true);}}
        Pose Destination(RadioButton item,bool on){
            double w=ActualWidth,h=ActualHeight;
            if(toggle!=null)return new Pose(on?w-h+2:2,h-4,h-4,0,on?1:0);
            return new Pose(item.TranslatePoint(new Point(),this).X,item.ActualWidth,h,0,0);
        }
        Pose Sample(bool on){
            double h=ActualHeight, w=ActualWidth;
            bool knob=toggle!=null;
            if(h<=0 || w<=0 || (!knob && selected==null))return new Pose();
            if(dragging)return DragPose();
            double t=(double)GetValue(Travel);
            var end=Destination(pressed??selected,on);
            return t>=1 ? end : Interpolate(start,end,t,knob,w);
        }

        static double Smooth(double x){
            x=Math.Min(1,Math.Max(0,x));
            return x*x*(3-2*x);
        }
        // The front edge leads the back. At contact the lens compresses, rebounds,
        // and settles with no overshoot outside the track, even on a two-tab jump.
        internal static Pose Interpolate(Pose a,Pose b,double t,bool knob,double span){
            if(t<=0)return a;
            if(t>=1)return b;
            double p=Smooth(t/.57);
            double swell=4*p*(1-p);
            double bounce=Math.Sin(Math.PI*Smooth((t-.46)/.34));
            double settle=Math.Sin(Math.PI*Smooth((t-.68)/.32));
            double distance=b.X+b.Width*.5-a.X-a.Width*.5;
            double strength=Math.Min(1,Math.Abs(distance)/Math.Max(1,b.Width*.75));
            double stretch=(knob?.35:.17)*swell-.057*bounce+.018*settle;
            // Add displacement in rest-size units so repeated mid-flight reversals
            // cannot keep multiplying the size of an already stretched lens.
            double width=a.Width+(b.Width-a.Width)*p+b.Width*stretch*strength;
            double height=a.Height+(b.Height-a.Height)*p+b.Height*((knob?-.08:.046)*swell+.052*bounce-.016*settle)*strength;
            height=Math.Max(b.Height*.82,Math.Min(b.Height*1.075,height));
            double edge=knob?1.25:-.75;
            double center=a.X+a.Width*.5+distance*p+Math.Sign(distance)*strength*(bounce*(knob?.9:2.4)-.66*settle);
            width=Math.Min(width,Math.Min(span-2*edge,Math.Max(a.Width,b.Width*1.48)));
            double x=Math.Max(edge,Math.Min(span-edge-width,center-width*.5));
            return new Pose(x,width,height,Math.Min(1,a.Light*(1-p)+strength*(swell+.45*bounce+.08*settle)),
                a.Tint+(b.Tint-a.Tint)*Smooth(t/.68));
        }

        static LinearGradientBrush Gradient(Color top,Color mid,Color bottom,double axis){
            var brush=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(axis,1)};
            brush.GradientStops.Add(new GradientStop(top,0));
            brush.GradientStops.Add(new GradientStop(mid,.56));
            brush.GradientStops.Add(new GradientStop(bottom,1));
            brush.Freeze();
            return brush;
        }
        static Color White(int a){return Accent.Alpha(Colors.White,(byte)a);}
        static Color Shade(int a){return Accent.Alpha(Accent.Rgb(0x122842),(byte)a);}
        static readonly Brush trackShine=Gradient(Shade(18),White(0),White(23),0);
        static readonly Brush rim=Gradient(White(255),White(63),White(187),.16);
        static readonly Brush nightRim=Gradient(White(135),White(20),White(71),.16);
        static readonly Brush[] shadows={Accent.Brush(Shade(10)),Accent.Brush(Shade(14)),Accent.Brush(Shade(21))};
        VisualBrush ink;
        // Re-sample just the sibling row, never the desktop, clipboard or the lens
        // itself. The center magnifies gently and the two bevels compress the ink.
        void Refract(DrawingContext dc,Rect rect,double lift){
            if(!raised || labels==null || ActualWidth<1 || ActualHeight<1)return;
            if(ink==null)ink=new VisualBrush(labels){
                AutoLayoutContent=false,ViewboxUnits=BrushMappingMode.Absolute,Stretch=Stretch.Fill
            };
            var area=new Rect(RenderSize);
            if(ink.Viewbox!=area)ink.Viewbox=area;
            var center=new Point(rect.X+rect.Width/2,rect.Y+rect.Height/2);
            double r=rect.Height/2;
            dc.PushClip(new RectangleGeometry(rect,r,r));
            double zoom=1+lift*.045;
            double bevel=lift>.01?Math.Min(r*.76,rect.Width*.16):0;
            double interior=rect.Width/2-bevel;
            // Map each strip continuously onto the next one. No bitmap cache
            // survives a scale, language or theme change.
            double y=center.Y*(1-zoom);
            if(bevel==0)dc.DrawRectangle(ink,null,area);
            else{
                dc.PushClip(new RectangleGeometry(new Rect(center.X-interior,rect.Y,2*interior,rect.Height)));
                dc.DrawRectangle(ink,null,new Rect(center.X*(1-zoom),y,ActualWidth*zoom,ActualHeight*zoom));
                dc.Pop();
                for(int side=-1;side<=1;side+=2){
                    double from=center.X+side*interior;
                    double source=center.X+side*interior/zoom;
                    for(int i=0;i<4;i++){
                        double step=bevel/4;
                        double sx=zoom/(1+lift*.048*i*i);
                        dc.PushClip(new RectangleGeometry(new Rect(side<0?from-step:from,rect.Y,step+.05,rect.Height)));
                        dc.DrawRectangle(ink,null,new Rect(from-source*sx,y,ActualWidth*sx,ActualHeight*zoom));
                        dc.Pop();
                        source+=side*step/sx;
                        from+=side*step;
                    }
                }
            }
            dc.Pop();
        }
        Color Read(DependencyProperty key){
            var b=GetValue(key) as SolidColorBrush;
            return b==null?Colors.White:b.Color;
        }
        protected override void OnRender(DrawingContext dc){
            if(flat){
                // Radio tiles paint their own solid fill. The switch is two simple shapes.
                if(toggle!=null && ActualHeight>6){
                    double half=ActualHeight/2;
                    bool on=toggle.IsChecked==true;
                    dc.DrawRoundedRectangle((Brush)GetValue(on?Tone:Off),null,new Rect(RenderSize),half,half);
                    dc.DrawEllipse(Brushes.White,null,new Point(on?ActualWidth-half:half,half),half-3,half-3);
                }
                return;
            }
            var pose=Current;
            if(pose.Width<=1 || pose.Height<=1)return;
            bool knob=toggle!=null;
            Color tone=Read(Tone),face=Read(Face);
            bool night=!knob && face.R<160;
            double press=(double)GetValue(Pressure);
            double light=Math.Min(1,pose.Light+press);
            double width=pose.Width, height=pose.Height;
            double left=pose.X;
            Color trackColor=Read(Off);
            if(knob){
                var track=new Rect(RenderSize);
                double radius=track.Height/2;
                trackColor=Accent.Mix(trackColor,tone,pose.Tint);
                dc.DrawRoundedRectangle(Accent.Brush(trackColor),null,track,radius,radius);
                dc.DrawRoundedRectangle(trackShine,null,track,radius,radius);
                double extension=3.2+4.6*light;
                width=Math.Min(width+extension,track.Width-2);
                left=Math.Max(1-light,Math.Min(track.Width-width-1+light,
                    left-3.2*pose.Tint-2.3*light));
                height+=4.8*light;
                face=Colors.White;
            }else{
                double growth=Math.Min(8,width*.10)*light;
                left-=growth/2;
                width+=growth;
                height+=5*light;
            }
            double r=height/2;
            var rect=new Rect(left,(ActualHeight-height)/2,width,height);
            for(int i=0;i<3;i++){
                var shadow=rect;
                shadow.Inflate((2-i)*(.65+.7*light),(2-i)*(.55+.25*light));
                shadow.Offset(0,(1.2+light*.7)-i*.22);
                dc.DrawRoundedRectangle(shadows[i],null,shadow,shadow.Height/2,shadow.Height/2);
            }
            var top=Accent.Mix(face,Colors.White,night?.12+light*.11:.55);
            var baseColor=Accent.Mix(face,knob?trackColor:tone,light*(knob?.59:night?.05:.105));
            var bottom=Accent.Mix(face,knob?trackColor:tone,(night?.06:.055)+light*(knob?.23:.13));
            var fillBrush=Gradient(top,baseColor,bottom,0);
            dc.DrawRoundedRectangle(fillBrush,null,rect,r,r);
            Refract(dc,rect,light);
            // Accent caustic on the trailing edge, with a moving reflection across the bevel.
            if(light>.001){
                double t=(double)GetValue(Travel);
                bool reverse=pose.X+pose.Width*.5<start.X+start.Width*.5;
                double shine=held?Math.Max(0,Math.Min(1,(pointer-left)/width)):Smooth(t/.64);
                if(held)reverse=false;
                var glint=new LinearGradientBrush{
                    StartPoint=new Point(reverse?1:0,.5),EndPoint=new Point(reverse?0:1,.5)
                };
                glint.GradientStops.Add(new GradientStop(Accent.Alpha(tone,(byte)(light*105)),0));
                glint.GradientStops.Add(new GradientStop(White(0),.08));
                glint.GradientStops.Add(new GradientStop(White((int)(light*(knob?125:night?14:42))),.14+shine*.72));
                glint.GradientStops.Add(new GradientStop(White(0),.92));
                glint.GradientStops.Add(new GradientStop(Accent.Alpha(tone,(byte)(light*78)),1));
                glint.Freeze();
                dc.DrawRoundedRectangle(glint,null,rect,r,r);
                var inner=rect;
                inner.Inflate(-1.5,-1.5);
                dc.DrawRoundedRectangle(null,new Pen(Gradient(White((int)(light*128)),
                    Accent.Alpha(tone,(byte)(light*78)),White((int)(light*218)),.22),1.55),
                    inner,inner.Height/2,inner.Height/2);
            }
            rect.Inflate(-.5,-.5);
            dc.DrawRoundedRectangle(null,new Pen(Accent.Brush(Shade(night?65:24)),1.5),rect,r-.5,r-.5);
            dc.DrawRoundedRectangle(null,new Pen(night?nightRim:rim,1),rect,r-.5,r-.5);
        }
    }
}
