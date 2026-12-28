using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XClip
{
    // Geometry from the original G1 glass clipboard. All paths stay fixed when
    // Windows changes its accent. The dark plate uses a luminous X.
    internal static class ThemeIcon
    {
        static Geometry Path(string path)
        {
            var shape=Geometry.Parse(path);
            shape.Freeze();
            return shape;
        }
        static readonly Geometry Tile=Path("M64,4 C84,4 97,3 107,9 C117,15 122,24 123,37 C124,50 124,78 123,91 C122,104 117,113 107,119 C97,125 84,124 64,124 C44,124 31,125 21,119 C11,113 6,104 5,91 C4,78 4,50 5,37 C6,24 11,15 21,9 C31,3 44,4 64,4Z");
        static readonly Geometry Wave=Path("M-5,92 C24,55 78,88 130,30 L130,132 L-5,132Z");
        static readonly Geometry Lower=Path("M-2,110 C46,77 81,114 133,49 L133,137 L-2,137Z");
        static readonly Geometry Plate=Path("M43,27 H85 Q99,27 99,41 V91 Q99,105 85,105 H43 Q29,105 29,91 V41 Q29,27 43,27Z");
        static readonly Geometry Clip=Path("M54,19 H74 Q81,19 81,26 V29 Q81,36 74,36 H54 Q47,36 47,29 V26 Q47,19 54,19Z");
        static readonly Geometry Mark=Cross(10.5);
        static readonly Geometry SmallMark=Cross(13.5);
        static Geometry Cross(double width)
        {
            var p=new Pen(Brushes.Black,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            var a=new LineGeometry(new Point(50,55),new Point(78,83)).GetWidenedPathGeometry(p);
            var b=new LineGeometry(new Point(78,55),new Point(50,83)).GetWidenedPathGeometry(p);
            var shape=Geometry.Combine(a,b,GeometryCombineMode.Union,null);
            shape.Freeze();
            return shape;
        }
        static LinearGradientBrush Gradient(Color a,Color b,Color c,bool diagonal)
        {
            var brush=new LinearGradientBrush(a,c,new Point(diagonal?0:.5,0),new Point(diagonal?1:.5,1));
            brush.GradientStops.Add(new GradientStop(b,.5));
            return brush;
        }
        static RadialGradientBrush Glow(Color color,double x,double y,double radius)
        {
            var b=new RadialGradientBrush(color,Accent.Alpha(color,0));
            b.Center=b.GradientOrigin=new Point(x,y); b.RadiusX=b.RadiusY=radius;
            return b;
        }
        static Color White(byte alpha){return Accent.Alpha(Colors.White,alpha);}
        static void Bevel(DrawingContext dc,Geometry shape,double scale,bool dark)
        {
            dc.PushClip(shape);
            dc.DrawGeometry(null,new Pen(Gradient(White(60),White(7),White(55),true),7*scale),shape);
            dc.DrawGeometry(null,new Pen(Gradient(White(176),White(42),White(139),true),3*scale),shape);
            dc.DrawGeometry(null,new Pen(Gradient(White(245),White(86),White(180),false),1.35*scale),shape);
            dc.DrawGeometry(Glow(White((byte)(dark?64:115)),.22,.02,.34),null,shape);
            dc.Pop();
        }
        static void Glass(DrawingContext dc,Geometry shape,Brush face,double scale,bool dark)
        {
            dc.PushTransform(new TranslateTransform(0,2.4*scale));
            dc.DrawGeometry(Accent.Brush(Accent.Alpha(Accent.Rgb(0x081224),54)),null,shape);
            for(int i=1;i<=4;i++)dc.DrawGeometry(null,new Pen(Accent.Brush(Accent.Alpha(Colors.Black,10)),i*scale*1.5),shape);
            dc.Pop();
            dc.DrawGeometry(face,null,shape);
            Bevel(dc,shape,scale,dark);
        }

        internal static BitmapSource Render(Accent a,int size)
        {
            var visual=new DrawingVisual();
            bool night=a.Night;
            using(var dc=visual.RenderOpen()){
                dc.PushTransform(new ScaleTransform(size/128.0,size/128.0));
                dc.DrawGeometry(Gradient(a.Glass(-15,.98,night?.47:.62),a.Glass(5,.97,night?.29:.52),
                    a.Glass(22,.87,night?.13:.32),false),null,Tile);
                dc.PushClip(Tile);
                dc.DrawGeometry(Glow(Accent.Alpha(a.Glass(-28,.96,night?.50:.64),232),.06,.77,.56),null,Tile);
                dc.DrawGeometry(Glow(Accent.Alpha(a.Glass(32,.95,night?.42:.58),209),.92,.38,.68),null,Tile);
                dc.DrawGeometry(Gradient(White(16),White((byte)(night?60:95)),White(0),true),null,Wave);
                dc.DrawGeometry(Gradient(White(7),White((byte)(night?45:105)),White(8),true),null,Lower);
                dc.DrawGeometry(Glow(White((byte)(night?48:137)),.75,1,.32),null,Tile);
                dc.Pop();
                Bevel(dc,Tile,1.35,night);
                var plate=night
                    ? Gradient(Accent.Alpha(a.Glass(-5,.52,.21),236),Accent.Alpha(a.Glass(8,.51,.105),204),Accent.Alpha(a.Glass(-6,.66,.20),245),true)
                    : Gradient(White(205),Accent.Alpha(a.Glass(-12,.84,.94),172),Accent.Alpha(a.Glass(-22,.84,.94),239),true);
                Glass(dc,Plate,plate,1,night);
                var mark=night
                    ? Gradient(a.Glass(-5,.98,.95),a.Glass(-4,.96,.80),a.Glass(4,.99,.70),true)
                    : Gradient(a.Glass(-7,.99,.54),a.Fill,a.Glass(16,.89,.24),true);
                Glass(dc,size<=32?SmallMark:Mark,mark,.37,night);
                Glass(dc,Clip,Gradient(Colors.White,a.Glass(-14,.90,.90),a.Glass(-10,.95,.66),false),.58,night);
                dc.Pop();
            }
            var frame=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
            frame.Render(visual);
            frame.Freeze();
            return frame;
        }

        // Windows chooses the correct frame for desktop, Start and Explorer DPI.
        internal static byte[] FileBytes(Accent accent)
        {
            int[] sizes={16,20,24,32,40,48,64,96,128,256};
            using(var ms=new MemoryStream())
            using(var w=new BinaryWriter(ms)){
                w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)sizes.Length);
                int offset=6+16*sizes.Length;
                var frames=new byte[sizes.Length][];
                for(int i=0;i<sizes.Length;i++){
                    int n=sizes[i];
                    var encoder=new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(Render(accent,n)));
                    using(var png=new MemoryStream()){
                        encoder.Save(png);
                        frames[i]=png.ToArray();
                    }
                    w.Write((byte)n);w.Write((byte)n);w.Write((ushort)0);
                    w.Write((ushort)1);w.Write((ushort)32);w.Write(frames[i].Length);
                    w.Write(offset);offset+=frames[i].Length;
                }
                foreach(byte[] bytes in frames)w.Write(bytes);
                return ms.ToArray();
            }
        }
    }
}
