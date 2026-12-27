using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using B=System.Windows.Media.Brush;
using Geo=System.Windows.Media.Geometry;
class Icons {
 static Color C(string s){return (Color)ColorConverter.ConvertFromString("#"+s);}
 static B S(string s){return new SolidColorBrush(C(s));}
 static B G(string s,bool diag=false){var p=s.Split(' ');var b=new LinearGradientBrush(C(p[0]),C(p[p.Length-1]),new Point(diag?0:.5,0),new Point(diag?1:.5,1));for(int i=1;i<p.Length-1;i++)b.GradientStops.Add(new GradientStop(C(p[i]),(double)i/(p.Length-1)));return b;}
 static B Glow(string s,double x,double y,double r){var b=new RadialGradientBrush(C(s),C("00"+s.Substring(s.Length-6)));b.Center=b.GradientOrigin=new Point(x,y);b.RadiusX=b.RadiusY=r;return b;}
 static DrawingContext d;
 static Geo Rect(double x,double y,double w,double h,double r){return new RectangleGeometry(new Rect(x,y,w,h),r,r);}
 static void Fill(Geo g,B brush){d.DrawGeometry(brush,null,g);}
 static void Edge(Geo g,double sw,B b){d.DrawGeometry(null,new Pen(b,sw){LineJoin=PenLineJoin.Round},g);}
 static Geo Path(string p){return Geo.Parse(p);}
 static Geo Line(double x,double y,double dx,double dy,double w){
 return (new LineGeometry(new Point(x,y),new Point(x+dx,y+dy))).GetWidenedPathGeometry(new Pen(Brushes.Black,w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},0.025,ToleranceType.Absolute);}
 static Geo Cross(double x,double y,double l,double w){return Geo.Combine(Line(x-l,y-l,2*l,2*l,w),Line(x+l,y-l,-2*l,2*l,w),GeometryCombineMode.Union,null,0.025,ToleranceType.Absolute);}
 static Geo Tile(){return Path("M64,4 C84,4 97,3 107,9 C117,15 122,24 123,37 C124,50 124,78 123,91 C122,104 117,113 107,119 C97,125 84,124 64,124 C44,124 31,125 21,119 C11,113 6,104 5,91 C4,78 4,50 5,37 C6,24 11,15 21,9 C31,3 44,4 64,4Z");}
 static void Shadow(Geo g,double h){d.PushTransform(new TranslateTransform(0,h));Fill(g,S("26031539"));for(int i=0;i<5;i++)Edge(g,i*1.45+.8,S("080D235A"));d.Pop();}
 static void Glaze(Geo g,double f){
 d.PushClip(g);
 Edge(g,11*f,G("22FFFFFF 10FFFFFF 1205355E 2869D9FF",true));
 Edge(g,6*f,G("36FFFFFF 20D1FFFF 200B4080 40FFFFFF"));
 Edge(g,3.6*f,G("ADFFFFFF 70FFFFFF 40B6EFFF 99FFFFFF 41DCF9FF",true));
 Edge(g,1.65*f,G("FFFFFF 8AFFFFFF 4FFFFFFF FFFFFF 87FFFFFF",true));
 Fill(g,Glow("8FFFFFFF",.17,.02,.27));Fill(g,Glow("70EDFFFF",.95,.78,.3));
 d.Pop();Edge(g,.46*f,G("DDFFFFFF 4193B6DC 78FFFFFF EFFFFFFF",true));}
 static bool glass,small;
 static void Lens(Geo g,B b,double f=1){if(glass)Shadow(g,2.4*f);Fill(g,b);if(glass)Glaze(g,f);}
 static void Design(int k,int size){
 glass=k<4;small=size<32;
 int i=k%4;var tile=Tile();
 string[] colors={"49BDFF 137DF9 1145E3","FFFFFF F8F8FF E7E8F0","333441 15161E","34DCC0 04AE96 00887A"};
 string[] light={"31C8FF 2C8AFB 104DF0 1A28B7","E4F3FF EEE9FF B1D2F9 F1FCFF","444556 22213C 10101A 070913","A5FAFF 28E4D0 00B4A0 007065"};
 Fill(tile,G(glass?light[i]:colors[i]));
 if(glass){
 d.PushClip(tile);
 Fill(tile,Glow(new[]{"ED44EDFF","C7FFFFFF","E9FF8052","E0B0FFED"}[i],.06,.77,.52));
 Fill(tile,Glow(new[]{"D44A31FF","EDC58EFF","BA6332A9","960082A3"}[i],.92,.38,.68));
 Fill(Path("M-5,92 C24,55 78,88 130,30 L130,132 L-5,132Z"),G("11FFFFFF 62FFFFFF 00000000",true));
 Fill(Path("M-2,110 C46,77 81,114 133,49 L133,137 L-2,137Z"),G("0AFFFFFF 68FFFFFF 09FFFFFF",true));
 Fill(tile,Glow("86FFFFFF",.75,1,.32));d.Pop();Glaze(tile,1.3);
 }else Edge(tile,.7,S(i==1?"B7C0D1":"19001C44"));
 if(i==0){
 var plate=Rect(29,27,70,78,14);
 var x=Cross(64,69,14,small?12:10);
 if(glass){
 Lens(plate,G("BDEFFFFF 92F5FDFF DDCCF7FF DAF6FFFF",true));Lens(x,G("499AFF 005BF6 082ABD",true),.45);
 Lens(Rect(47,19,34,17,6.8),G("FFFFFF C0F4FF 83D9FF"),.58);
 }else{Fill(Geo.Combine(plate,x,GeometryCombineMode.Exclude,null),Brushes.White);
 Fill(Rect(43.5,21,41,20,8),S("259AFF"));Fill(Rect(47,19,34,17,6.8),Brushes.White);}
 }else if(i==1){
 var a=Line(37,35,54,58,small?22:21);var b=Line(91,35,-54,58,small?22:21);
 Lens(a,G(glass?"FFEE85 FFA542 FE5369 EA1361":"FFB523 FF603F F5296B",true));
 Lens(b,G(glass?"32EEF5 DD189DFF D25749EF 7549FF":"12DFD5 1980F6 694AEF"),.95);
 }else if(i==2){
 d.PushTransform(new RotateTransform(-13,59,59));Lens(Rect(27,24,61,73,14),G(glass?"FFF69C FFA924 FF4632":"FFCD43 FF8B24"),.9);d.Pop();
 d.PushTransform(new RotateTransform(8,71,71));var card=Rect(39,32,64,74,14);var x=Cross(71,69,12.5,small?11:9);
 if(glass){Lens(card,G("B6FFF9DC 9FFFBC8E EEFF8655 FFFB442D",true));Lens(x,G("FFFEEC FFF5E0"),.45);}
 else{Fill(card,G("FF7450 F73C56"));Fill(x,Brushes.White);}d.Pop();
 }else{
 d.PushTransform(new RotateTransform(-12,58,60));Lens(Rect(26,22,63,75,12),G(glass?"D1F8FFFF B77DFFEE 822FDCCF":"90FFDD 6DF2CA"));d.Pop();
 var page=Rect(39,32,63,75,12);
 var x=Cross(70.5,69.5,13.5,small?11:9);
 if(glass){Lens(page,G("DAFFFFFF B1F9FFFF 7EC3FFFB E8E0FFFF",true));Lens(x,G("14C8A5 008671 026F62"),.5);}
 else {Fill(page,Brushes.White);Fill(x,S("00AD92"));}
 }}
 static BitmapSource Draw(int k,int size){var v=new DrawingVisual();using(d=v.RenderOpen()){d.PushTransform(new ScaleTransform(size/128.0,size/128.0));Design(k,size);d.Pop();}var m=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);m.Render(v);return m;}
 static byte[] Png(BitmapSource img){var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(img));using(var m=new MemoryStream()){e.Save(m);return m.ToArray();}}
 static void Label(double x,double y,double sz,string label,string col,bool bold,bool center=false){var f=new FormattedText(label,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal),sz,S(col),1); d.DrawText(f,new Point(center?x-f.Width/2:x,y));}
 [STAThread]static void Main(){
 var icons=new BitmapSource[8,10];int[] sizes={16,20,24,32,40,48,64,96,128,256};
 for(int k=0;k<8;k++){ var bytes=new byte[sizes.Length][];using(var w=new BinaryWriter(File.Create("art/"+Id(k)+".ico"))){w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)sizes.Length);int loc=6+16*sizes.Length;
 for(int i=0;i<sizes.Length;i++){int sz=sizes[i];icons[k,i]=Draw(k,sz);bytes[i]=Png(icons[k,i]);w.Write((byte)sz);w.Write((byte)sz);w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)32);w.Write(bytes[i].Length);w.Write(loc);loc+=bytes[i].Length;}
 foreach(var bytes1 in bytes)w.Write(bytes1);}}
 var visual=new DrawingVisual();
 using(d=visual.RenderOpen()){
 Fill(Rect(0,0,1040,732,0),G("E8F2FF F4F4FA F1F4F9",true));Label(40,26,26,"X剪贴板", "152136",true); Label(174,35,16,"应用图标", "64758B",false);
 string[] names={"蓝色夹板","彩色交叠","日落卡片","薄荷叠页"};
 for(int k=0;k<8;k++){int x=40+244*(k%4);int y=135+318*(k/4);
 if(k%4==0)Label(42,y-41,19,k==0?"液态玻璃":"扁平风格","26334D",true);
 Fill(Rect(x,y,228,246,22),S("DEFFFFFF"));Label(x+114,y+17,17,Id(k)+"    "+names[k%4],"283348",true,true);d.DrawImage(icons[k,8],new Rect(x+50,y+50,128,128));
 Fill(Rect(x+18,y+188,96,42,11),S("E9EEF6"));Fill(Rect(x+114,y+188,96,42,11),S("222530"));
 for(int j=0;j<2;j++){d.DrawImage(icons[k,0],new Rect(x+33+j*96,y+201,16,16));d.DrawImage(icons[k,3],new Rect(x+65+j*96,y+193,32,32));}}}
 var bmp=new RenderTargetBitmap(1040,732,96,96,PixelFormats.Pbgra32);bmp.Render(visual);File.WriteAllBytes("../outputs/图标对比.png",Png(bmp));
 }
 static string Id(int n){return (n<4?"G":"F")+((n%4)+1);}
}
