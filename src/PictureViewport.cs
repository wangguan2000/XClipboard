using System;
using System.Windows;
using System.Windows.Media;

namespace XClip {
    // Image coordinates are source pixels. WPF positions are logical units.
    // A Zoom of 1 always means one image pixel per physical display pixel.
    internal sealed class PictureViewport {
        readonly int width,height;
        double display=1,wide,high,x,y;
        internal double Zoom {get;private set;}
        internal bool Fitted {get;private set;}
        internal double Scale {get{return Zoom/display;}}
        internal double FitZoom {get{return Math.Min(16,display*Math.Min(wide/width,high/height));}}
        internal double Minimum {get{return Math.Min(.05,FitZoom*.5);}}
        internal Point Center {get{return new Point(wide*.5,high*.5);}}
        internal Matrix Transform {get{return new Matrix(Scale,0,0,Scale,x,y);}}
        internal bool CanPan {get{return width*Scale>wide+.01 || height*Scale>high+.01;}}
        internal PictureViewport(int w,int h){
            if(w<=0 || h<=0)throw new ArgumentOutOfRangeException();
            width=w;height=h;Fitted=true;Zoom=1;
        }
        static double Bound(double offset,double frame,double extent){
            return extent<=frame?(frame-extent)*.5:Math.Max(frame-extent,Math.Min(0,offset));
        }
        void Position(double left,double top){
            x=Bound(left,wide,width*Scale);y=Bound(top,high,height*Scale);
        }
        internal Point PixelAt(Point pt){
            return new Point((pt.X-x)/Scale,(pt.Y-y)/Scale);
        }
        internal void Resize(double w,double h,double dpi){
            if(w<1 || h<1 || dpi<=0)return;
            var old=PixelAt(Center);
            wide=w;high=h;display=dpi;
            if(Fitted)Fit();
            else{
                Zoom=Math.Max(Minimum,Zoom);
                Position(w*.5-old.X*Scale,h*.5-old.Y*Scale);
            }
        }
        internal void Fit(){
            if(wide<1 || high<1)return;
            Fitted=true;Zoom=FitZoom;
            Position(0,0);
        }
        internal void ZoomTo(double zoom,Point focus){
            if(wide<1 || high<1 || double.IsNaN(zoom))return;
            Point before=PixelAt(focus);
            Fitted=false;
            Zoom=Math.Min(16,Math.Max(Minimum,zoom));
            Position(focus.X-before.X*Scale,focus.Y-before.Y*Scale);
        }
        internal void Wheel(int delta,Point focus){
            if(delta!=0)ZoomTo(Zoom*Math.Pow(1.2,delta/120.0),focus);
        }
        internal void Pan(Vector delta){Position(x+delta.X,y+delta.Y);}
    }
}
