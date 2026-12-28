using System;
using System.Windows.Media;

namespace XClip
{
    // One palette for the WPF panel, the native tray menu, the installer and the G1 icon.
    // Keep the exact system swatch. Text and solid controls need different lightness
    // ranges, particularly for yellow, near-white and nearly black accents.
    internal sealed class Accent
    {
        internal readonly Color Source, Tone, Ink, Fill, Toggle, Edge, Highlight, HighlightInk;
        internal readonly bool Night;
        readonly double hue, saturation, brightness;

        internal Accent(Color source, bool night)
        {
            Source = Color.FromRgb(source.R,source.G,source.B);
            Night = night;
            var rgb = System.Drawing.Color.FromArgb(source.R,source.G,source.B);
            hue = rgb.GetHue();
            brightness = rgb.GetBrightness();
            // Near-neutrals have unstable hue, even for a 1/255 RGB difference.
            int spread = Math.Max(source.R,Math.Max(source.G,source.B))-Math.Min(source.R,Math.Min(source.G,source.B));
            saturation = Math.Min(rgb.GetSaturation()*1.08,Math.Min(1.0,spread/55.0));
            // Compress the extremes but keep distinct tones of the same hue.
            Tone = Hue(0,1,.26+.48*brightness);
            Ink = Readable(Tone,night ? Rgb(0x515560) : Rgb(0xE1E3E7),night,4.65);
            Fill = Readable(Tone,Colors.White,false,4.75);
            Toggle = Readable(night ? Readable(Tone,Rgb(0x262A33),true,3.1) : Tone,Colors.White,false,3.05);
            Edge = Mix(Ink,Tone,.40);
            Highlight = Mix(night ? Rgb(0x22252D) : Colors.White,Tone,night ? .31 : .18);
            HighlightInk = Readable(Tone,Highlight,night,5.8);
        }

        internal static Color Rgb(int rgb)
        {
            return Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
        }
        static byte Byte(double v) { return (byte)Math.Max(0,Math.Min(255,Math.Round(v))); }
        internal static Color Mix(Color a,Color b,double t)
        {
            return Color.FromRgb(Byte(a.R+(b.R-a.R)*t),Byte(a.G+(b.G-a.G)*t),Byte(a.B+(b.B-a.B)*t));
        }
        internal static Color Alpha(Color c,byte alpha) { return Color.FromArgb(alpha,c.R,c.G,c.B); }
        internal static SolidColorBrush Brush(Color c)
        {
            var b=new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        internal Color Glass(double offset,double strength,double lightness)
        {
            // Bias midtones towards the chosen Windows shade. Keep highlights
            // and shadows anchored to preserve the relief in small icons.
            return Hue(offset,strength,lightness+(brightness-.5)*1.12*lightness*(1-lightness));
        }
        Color Hue(double offset,double strength,double lightness)
        {
            double h=((hue+offset+360)%360)/60;
            double c=(1-Math.Abs(2*lightness-1))*Math.Min(1,saturation*strength);
            double x=c*(1-Math.Abs(h%2-1)),m=lightness-c*.5;
            double r=0,g=0,b=0;
            switch((int)h){
                case 0:r=c;g=x;break;
                case 1:r=x;g=c;break;
                case 2:g=c;b=x;break;
                case 3:g=x;b=c;break;
                case 4:r=x;b=c;break;
                default:r=c;b=x;break;
            }
            return Color.FromRgb(Byte((r+m)*255),Byte((g+m)*255),Byte((b+m)*255));
        }
        static double Linear(byte channel)
        {
            double c=channel/255.0;
            return c<=.04045 ? c/12.92 : Math.Pow((c+.055)/1.055,2.4);
        }
        static double Luminance(Color c)
        {
            return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);
        }
        static Color Readable(Color source,Color surface,bool brighter,double ratio)
        {
            var target=brighter ? Colors.White : Colors.Black;
            double background=Luminance(surface)+.05;
            // Monotone search keeps as much of the accent as contrast permits.
            int lo=0,hi=255;
            while(lo<hi){
                int mid=(lo+hi)/2;
                double sample=Luminance(Mix(source,target,mid/255.0))+.05;
                if((brighter ? sample/background : background/sample)>=ratio)hi=mid;
                else lo=mid+1;
            }
            return Mix(source,target,lo/255.0);
        }
        internal Color Tint(int background,double amount)
        {
            return Mix(Rgb(background),Tone,amount);
        }

        internal void Apply(System.Windows.ResourceDictionary resources)
        {
            bool dark=Night;
            var pane=dark ? Rgb(0x262A33) : Colors.White;
            var icon=Hue(44,.82,dark ? .66 : .50);
            var photo=Mix(pane,icon,dark ? .20 : .10);
            resources["SystemAccent"]=Brush(Source);
            resources["Accent"]=Brush(Ink);
            resources["ToggleOn"]=Brush(Toggle);
            resources["SelectedEdge"]=Brush(Edge);
            resources["Selection"]=Brush(Mix(Tone,Ink,.32));
            resources["TextBadge"]=Brush(Mix(pane,Tone,dark ? .21 : .10));
            resources["TextIcon"]=Brush(Ink);
            resources["PicBadge"]=Brush(photo);
            resources["PicIcon"]=Brush(Readable(icon,photo,dark,4.5));
            resources["Focus"]=Brush(Alpha(Tone,(byte)(dark ? 47 : 27)));
            resources["Hover"]=Brush(Alpha(Ink,(byte)(dark ? 24 : 17)));
            resources["Press"]=Brush(Alpha(Ink,(byte)(dark ? 43 : 35)));
            resources["CardHover"]=Brush(Mix(pane,Tone,dark ? .095 : .035));
            resources["HoverEdge"]=Brush(Mix(pane,Edge,dark ? .58 : .48));
            resources["ActiveCard"]=Brush(Mix(pane,Tone,dark ? .19 : .085));
            resources["SegOn"]=Brush(dark ? Tint(0x343843,.16) : Colors.White);
            resources["Pill"]=Brush(Mix(pane,Tone,dark ? .17 : .08));
            resources["MatchBack"]=Brush(Highlight);
            resources["MatchInk"]=Brush(HighlightInk);
            resources["EmptyCircle"]=Brush(Mix(pane,Tone,dark ? .12 : .09));
            resources["EmptyBack"]=Brush(Mix(pane,Tone,.34));
            resources["EmptyLine"]=Brush(Mix(pane,Ink,.58));
        }
    }
}
