using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace XClip
{
    // One moving lens under the native radio buttons, or inside a native CheckBox.
    // Only the lens is repainted. Labels, hit targets and focus stay in place.
    internal sealed class GlassMotion : FrameworkElement
    {
        static DependencyProperty PaintProperty(string name,Type type,object value) {
            return DependencyProperty.Register(name,type,typeof(GlassMotion),
                new FrameworkPropertyMetadata(value,FrameworkPropertyMetadataOptions.AffectsRender));
        }
        internal static readonly DependencyProperty Travel = PaintProperty("Travel",typeof(double),1.0);
        static readonly DependencyProperty Pressure = PaintProperty("Pressure",typeof(double),0.0);
        static readonly DependencyProperty Face = PaintProperty("Face",typeof(Brush),Brushes.White);
        static readonly DependencyProperty Tone = PaintProperty("Tone",typeof(Brush),Brushes.DodgerBlue);
        static readonly DependencyProperty Off = PaintProperty("Off",typeof(Brush),Brushes.LightGray);
        static readonly DependencyProperty Down = DependencyProperty.Register("Down",typeof(bool),typeof(GlassMotion),
            new PropertyMetadata(false,delegate(DependencyObject o,DependencyPropertyChangedEventArgs e){
                var lens=(GlassMotion)o;
                bool down=(bool)e.NewValue;
                lens.Animate(Pressure,(double)lens.GetValue(Pressure),down?1:0,down?85:165);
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
        AnimationClock travelClock, pressureClock;
        bool flat;
        internal void SetFlat(bool value){
            if(flat==value)return;
            flat=value;
            Reset();
        }
        internal const int TabMs=380, SwitchMs=295;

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
            lens.WatchPress(box);
            box.Checked+=lens.Flip;
            box.Unchecked+=lens.Flip;
            return lens;
        }
        void WatchPress(ButtonBase button){
            SetBinding(Down,new Binding("IsPressed"){Source=button,Mode=BindingMode.OneWay});
        }
        void Reset(){
            travelClock=pressureClock=null;
            BeginAnimation(Travel,null);
            BeginAnimation(Pressure,null);
            SetValue(Travel,1.0);
            SetValue(Pressure,0.0);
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
            bool hasOrigin=selected!=null && selected.ActualWidth>0;
            if(hasOrigin)start=Current;
            selected=button;
            WatchPress(button);
            if(hasOrigin && button.ActualWidth>0)Animate(Travel,0,1,TabMs);
            else Reset();
            InvalidateVisual();
        }
        void Flip(object sender,RoutedEventArgs e){
            // IsChecked is already the new value when Checked/Unchecked fires.
            start=Sample(toggle.IsChecked!=true);
            Animate(Travel,0,1,SwitchMs);
            InvalidateVisual();
        }
        internal Pose Current {get{return Sample(toggle!=null && toggle.IsChecked==true);}}
        Pose Sample(bool on){
            double h=ActualHeight, w=ActualWidth;
            bool knob=toggle!=null;
            if(h<=0 || w<=0 || (!knob && selected==null))return new Pose();
            double width=knob?h-4:selected.ActualWidth;
            double x=knob?(on?w-width-2:2):selected.TranslatePoint(new Point(),this).X;
            double t=(double)GetValue(Travel);
            var end=new Pose(x,width,knob?h-4:h,0,on?1:0);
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
            double stretch=(knob?.35:.32)*swell-.082*bounce+.025*settle;
            // Add displacement in rest-size units so repeated mid-flight reversals
            // cannot keep multiplying the size of an already stretched lens.
            double width=a.Width+(b.Width-a.Width)*p+b.Width*stretch*strength;
            double height=a.Height+(b.Height-a.Height)*p+b.Height*(-.08*swell+.052*bounce-.016*settle)*strength;
            height=Math.Max(b.Height*.82,Math.Min(b.Height*1.075,height));
            double edge=knob?1.25:-.75;
            double center=a.X+a.Width*.5+distance*p+Math.Sign(distance)*strength*(bounce*(knob?.9:2.4)-.66*settle);
            width=Math.Min(width,Math.Min(span-2*edge,Math.Max(a.Width,b.Width*1.48)));
            double x=Math.Max(edge,Math.Min(span-edge-width,center-width*.5));
            return new Pose(x,width,height,Math.Min(1,a.Light*(1-p)+strength*(swell+.18*bounce)),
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
            double light=Math.Min(1,pose.Light+press*.6);
            double width=pose.Width, height=pose.Height;
            double left=pose.X;
            if(knob){
                var track=new Rect(RenderSize);
                double radius=track.Height/2;
                var fill=Accent.Mix(Read(Off),tone,pose.Tint);
                dc.DrawRoundedRectangle(Accent.Brush(fill),null,track,radius,radius);
                dc.DrawRoundedRectangle(trackShine,null,track,radius,radius);
                double extension=4*press;
                width=Math.Min(width+extension,track.Width-2);
                left=Math.Max(1,Math.Min(track.Width-width-1,left-extension*pose.Tint));
                height+=press;
                face=Colors.White;
            }else{
                left+=width*.018*press;
                width*=1-.036*press;
                height*=1-.06*press;
            }
            double r=knob?height/2:Math.Min(height*.5,8.5+light*6);
            var rect=new Rect(left,(ActualHeight-height)/2,width,height);
            for(int i=0;i<3;i++){
                var shadow=rect;
                shadow.Inflate((2-i)*.65,(2-i)*.55);
                shadow.Offset(0,1.2-i*.15);
                dc.DrawRoundedRectangle(shadows[i],null,shadow,r,r);
            }
            var top=Accent.Mix(face,Colors.White,night?.075+light*.08:.45);
            var baseColor=Accent.Mix(face,tone,light*(knob?.12:night?.035:.09));
            var bottom=Accent.Mix(face,tone,(night?.05:.04)+light*.18);
            var fillBrush=Gradient(top,baseColor,bottom,0);
            dc.DrawRoundedRectangle(fillBrush,null,rect,r,r);
            // Accent caustic on the trailing edge, with a moving reflection across the bevel.
            if(light>.001){
                double t=(double)GetValue(Travel);
                bool reverse=pose.X+pose.Width*.5<start.X+start.Width*.5;
                double shine=Smooth(t/.64);
                var glint=new LinearGradientBrush{
                    StartPoint=new Point(reverse?1:0,.5),EndPoint=new Point(reverse?0:1,.5)
                };
                glint.GradientStops.Add(new GradientStop(Accent.Alpha(tone,(byte)(light*105)),0));
                glint.GradientStops.Add(new GradientStop(White(0),.08));
                glint.GradientStops.Add(new GradientStop(White((int)(light*(night?20:193))),.14+shine*.72));
                glint.GradientStops.Add(new GradientStop(White(0),.92));
                glint.GradientStops.Add(new GradientStop(Accent.Alpha(tone,(byte)(light*78)),1));
                glint.Freeze();
                dc.DrawRoundedRectangle(glint,null,rect,r,r);
            }
            rect.Inflate(-.5,-.5);
            dc.DrawRoundedRectangle(null,new Pen(night?nightRim:rim,1),rect,r-.5,r-.5);
        }
    }
}
