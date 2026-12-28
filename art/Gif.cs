using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XClip {
 internal sealed class DemoFrame {
    internal readonly BitmapSource Source;
    internal int Delay;
    internal DemoFrame(BitmapSource source,int delay){Source=source;Delay=delay;}
 }
 // Fixed palette across frames keeps the UI and the antialiased type stable.
 // Only the rectangles that changed since the preceding frame are encoded.
 internal static class Gif {
   static BitmapPalette Palette(List<DemoFrame> frames,int[] samples){
     int w=frames[0].Source.PixelWidth,h=frames[0].Source.PixelHeight;
     var v=new DrawingVisual();
     using(var dc=v.RenderOpen()){
       int n=0;
       foreach(int ix in samples){
          dc.DrawImage(frames[ix].Source,new Rect(n%2*w,n/2*h,w,h));++n;
       }
     }
     var atlas=new RenderTargetBitmap(w*2,h*((samples.Length+1)/2),96,96,PixelFormats.Pbgra32);atlas.Render(v);
     var colors=new BitmapPalette(atlas,256).Colors.ToList();
     while(colors.Count<256)colors.Add(Colors.White);
     return new BitmapPalette(colors);
   }
   static byte Index(int rgb,Color[] palette){
     int r=rgb>>16 & 255,g=rgb>>8 & 255,b=rgb & 255,distance=int.MaxValue,choice=0;
     for(int i=0;i<palette.Length;i++){
       var p=palette[i];
       int dr=r-p.R,dg=g-p.G,db=b-p.B;
       int d=3*dr*dr+5*dg*dg+2*db*db;
       if(d<distance){distance=d;choice=i;if(d==0)break;}
     }
     return (byte)choice;
   }
   static void Lzw(BinaryWriter dst,BitmapSource bitmap,Color[] palette){
     var image=new GifBitmapEncoder();
     image.Frames.Add(BitmapFrame.Create(bitmap));
     using(var ms=new MemoryStream()){
       image.Save(ms);
       var b=ms.ToArray();
       int p=13;
       if((b[10]&128)!=0)p+=3*(2<<(b[10]&7));
       while(b[p]==0x21){
         p+=2;while(b[p]!=0)p+=1+b[p];++p;
       }
       if(b[p]!=0x2c || (b[p+9]&64)!=0)throw new InvalidDataException("GIF frame");
       int table=13;
       if((b[p+9]&128)!=0){
          table=p+10;p+=3*(2<<(b[p+9]&7));
       }
       for(int i=0;i<palette.Length;i++)
          if(palette[i].R!=b[table+3*i] || palette[i].G!=b[table+3*i+1] || palette[i].B!=b[table+3*i+2])
            throw new InvalidDataException("GIF palette changed");
       p+=10;
       int start=p++;
       while(b[p]!=0)p+=1+b[p];
       dst.Write(b,start,p-start+1);
     }
   }
   internal static void Write(string name,List<DemoFrame> frames,int[] samples=null){
     int width=frames[0].Source.PixelWidth,height=frames[0].Source.PixelHeight;
     int[] pixels=new int[width*height];
     var target=Palette(frames,samples??new[]{0,21,40,frames.Count-1});var colors=target.Colors.ToArray();
     var match=new Dictionary<int,byte>();
     byte[] prior=null;
     var indexed=new byte[pixels.Length];
     int actual=0;
     using(var bw=new BinaryWriter(File.Create(name))){
       bw.Write(Encoding.ASCII.GetBytes("GIF89a"));
       bw.Write((ushort)width);bw.Write((ushort)height);
       bw.Write(new byte[]{247,0,0});
       foreach(var c in colors){bw.Write(c.R);bw.Write(c.G);bw.Write(c.B);}
       bw.Write(new byte[]{33,255,11});bw.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
       bw.Write(new byte[]{3,1,0,0,0});
       int lastDelay=0;long delayPos=0;
       foreach(var frame in frames){
          int l=width,r=-1,t=height,b=-1;
          frame.Source.CopyPixels(pixels,width*4,0);
          for(int i=0;i<pixels.Length;i++){
            int rgb=pixels[i];byte code;
            if(!match.TryGetValue(rgb,out code)){
              code=Index(rgb,colors);match[rgb]=code;
            }
            indexed[i]=code;
            if(prior==null || code!=prior[i]){
              int x=i%width,y=i/width;
              if(x<l)l=x;if(x>r)r=x;if(y<t)t=y;if(y>b)b=y;
            }
          }
          if(r<l){
            lastDelay+=frame.Delay;
            long end=bw.BaseStream.Position;bw.BaseStream.Position=delayPos;
            bw.Write((ushort)lastDelay);bw.BaseStream.Position=end;
            continue;
          }
          if(prior==null)prior=new byte[indexed.Length];
          Buffer.BlockCopy(indexed,0,prior,0,indexed.Length);
          int w=r-l+1,h=b-t+1;
          var region=new byte[w*h];
          for(int row=0;row<h;row++)Buffer.BlockCopy(indexed,(t+row)*width+l,region,row*w,w);
          var bmp=BitmapSource.Create(w,h,96,96,PixelFormats.Indexed8,target,region,w);
          bw.Write(new byte[]{33,249,4,4});
          delayPos=bw.BaseStream.Position;lastDelay=frame.Delay;
          bw.Write((ushort)lastDelay);bw.Write(new byte[]{0,0,44});
          bw.Write((ushort)l);bw.Write((ushort)t);bw.Write((ushort)w);bw.Write((ushort)h);bw.Write((byte)0);
          Lzw(bw,bmp,colors);actual++;
       }
       bw.Write((byte)59);
     }
     using(var check=File.OpenRead(name)){
       var gif=new GifBitmapDecoder(check,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
       if(gif.Frames.Count!=actual || actual<20)throw new InvalidDataException("GIF decode");
       int cs=0;
       foreach(var frame in gif.Frames)cs+=Convert.ToInt32(((BitmapMetadata)frame.Metadata).GetQuery("/grctlext/Delay"));
       if(cs!=frames.Sum(f=>f.Delay))throw new InvalidDataException("GIF timing");
       Console.WriteLine("Verified "+actual+" frames in "+cs+" cs ("+check.Length+" bytes)");
     }
   }
 }
}
