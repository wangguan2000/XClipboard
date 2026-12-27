using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Foundation;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace XClip {
    internal interface IImageTextReader {
        string Profile {get;}
        Task<string> ReadAsync(byte[] png,CancellationToken stop);
        void Idle();
    }

    // Runs on a single background queue. Windows OCR receives pixels in memory,
    // never a file name, and no plaintext bitmap is written to disk.
    internal sealed class ImageTextReader : IImageTextReader {
        readonly List<Language> languages=new List<Language>();
        readonly List<OcrEngine> engines=new List<OcrEngine>();
        public string Profile { get; private set; }
        internal static IImageTextReader Create(){
            try{
                var reader=new ImageTextReader();
                return reader.languages.Count==0?null:reader;
            }catch(Exception){return null;}
        }
        ImageTextReader(){
            var installed=OcrEngine.AvailableRecognizerLanguages.ToList();
            // Include the local language and available UI scripts. Avoid running
            // numerous redundant Latin recognizers over every screenshot.
            var profile=OcrEngine.TryCreateFromUserProfileLanguages();
            if(profile!=null)languages.Add(profile.RecognizerLanguage);
            foreach(string code in new[]{"zh","en","ja","ko"}){
                if(languages.Any(x=>Base(x)==code))continue;
                var language=installed.FirstOrDefault(x=>Base(x)==code);
                if(language!=null)languages.Add(language);
            }
            if(languages.Count==0 && installed.Count!=0)languages.Add(installed[0]);
            Profile="local4:"+String.Join(",",languages.Select(x=>x.LanguageTag));
        }
        static string Base(Language language){return language.LanguageTag.Split('-')[0].ToLowerInvariant();}
        public void Idle(){engines.Clear();}
        void Warm(){
            if(engines.Count!=0)return;
            foreach(var language in languages){
                try {
                    var engine=OcrEngine.TryCreateFromLanguage(language);
                    if(engine!=null)engines.Add(engine);
                }catch(Exception){}
            }
            if(engines.Count==0)throw new InvalidOperationException();
        }
        static int Read32(byte[] b,int offset){
            return b[offset]<<24|b[offset+1]<<16|b[offset+2]<<8|b[offset+3];
        }
        static BitmapSource Load(byte[] png){
            if(!ClipboardCodec.IsPng(png))throw new InvalidDataException();
            int w=Read32(png,16),h=Read32(png,20);
            if(w<=0||h<=0||w>32768||h>32768||(long)w*h>16777216)throw new InvalidDataException();
            using(var source=new MemoryStream(png,false)){
                var input=new BitmapImage();input.BeginInit();
                input.CacheOption=BitmapCacheOption.OnLoad;
                input.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
                input.StreamSource=source;input.EndInit();
                if(input.PixelWidth!=w || input.PixelHeight!=h)throw new InvalidDataException();
                BitmapSource pixels=new FormatConvertedBitmap(input,PixelFormats.Pbgra32,null,0);
                pixels.Freeze();return pixels;
            }
        }
        static SoftwareBitmap MakeBitmap(BitmapSource source,int x,int y,int w,int h){
            // White matte for transparency, and invert dark screenshots for contrast.
            int stride=w*4;
            var band=new byte[stride*Math.Min(64,h)];
            var gray=new byte[w*h];
            try{
                long sum=0;
                for(int line=0;line<h;line+=64){
                    int rows=Math.Min(64,h-line);
                    source.CopyPixels(new Int32Rect(x,y+line,w,rows),band,stride,0);
                    for(int p=0,j=line*w,jEnd=j+rows*w;j<jEnd;p+=4,j++){
                        int value=((29*band[p]+150*band[p+1]+77*band[p+2])>>8)+255-band[p+3];
                        gray[j]=(byte)Math.Min(255,value);sum+=gray[j];
                    }
                }
                if(sum<gray.Length*100L)
                    for(int i=0;i<gray.Length;i++)gray[i]=(byte)(255-gray[i]);
                using(var writer=new DataWriter()){
                    writer.WriteBytes(gray);
                    return SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),
                        BitmapPixelFormat.Gray8,w,h,BitmapAlphaMode.Ignore);
                }
            }finally{
                Array.Clear(band,0,band.Length);
                Array.Clear(gray,0,gray.Length);
            }
        }
        static async Task<OcrResult> Run(OcrEngine engine,SoftwareBitmap bitmap,CancellationToken token){
            token.ThrowIfCancellationRequested();
            var op=engine.RecognizeAsync(bitmap);
            var signal=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            op.Completed=delegate(IAsyncOperation<OcrResult> done,AsyncStatus status){signal.TrySetResult(true);};
            using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
                limit.CancelAfter(25000);
                using(limit.Token.Register(delegate{try{op.Cancel();}catch(Exception){}})){
                    try{
                        await signal.Task.ConfigureAwait(false);
                        token.ThrowIfCancellationRequested();
                        return op.GetResults();
                    }finally{try{op.Close();}catch(Exception){}}
                }
            }
        }
        public async Task<string> ReadAsync(byte[] png,CancellationToken stop){
            stop.ThrowIfCancellationRequested();
            var source=Load(png);
            int width=source.PixelWidth,height=source.PixelHeight;
            if(width<8 || height<5)return String.Empty;
            Warm();
            var page=new OcrLayout();
            // Keep a native-resolution pass, downsample for large headings and
            // enlarge small captures where the original type is only a few pixels.
            int completed=0;
            var scales=new List<double>{1};
            int longest=Math.Max(width,height);
            double reduced=Math.Min(.5,1440.0/longest);
            if(Math.Min(width,height)*reduced>=20 && longest>=190)scales.Add(reduced);
            if(longest<=1150 && (long)width*height<=800000)scales.Add(2);
            foreach(double scale in scales){
                stop.ThrowIfCancellationRequested();
                try{
                    BitmapSource input=source;
                    if(scale!=1){
                        input=new TransformedBitmap(source,new ScaleTransform(scale,scale));
                        input.Freeze();
                    }
                    await Scan(input,scale,page,stop).ConfigureAwait(false);
                    completed++;
                }catch(Exception){stop.ThrowIfCancellationRequested();}
                if(page.Full)break;
            }
            stop.ThrowIfCancellationRequested();
            string result=page.Build();
            if(completed==0 && result.Length==0)throw new InvalidOperationException();
            return result;
        }
        // A solid bullet can be reported as a standalone "0" on a magnified
        // pass. Only reject solid, nearly square marks with contrasting corners.
        // A real zero has a counter (the inside is background), even on dark UI.
        internal static bool FilledMarker(BitmapSource src,Int32Rect rect){
            int w=rect.Width,h=rect.Height;
            if(w<8 || h<8 || w>96 || h>96 || w<h*.86 || w>h*1.14 ||
               rect.X<0 || rect.Y<0 || rect.X+w>src.PixelWidth || rect.Y+h>src.PixelHeight ||
               src.Format!=PixelFormats.Pbgra32)return false;
            byte[] b=new byte[4*w*h];
            try{
                src.CopyPixels(rect,b,4*w,0);
                int c=(w*(h/2)+w/2)*4,edge=0,mid=0,different=0;
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    bool core=x>=w/4 && x<w-w/4 && y>=h/4 && y<h-h/4;
                    bool corner=(x<w/6 || x>=w-w/6) && (y<h/6 || y>=h-h/6);
                    if(!core && !corner)continue;
                    int at=(y*w+x)*4;
                    int delta=Math.Abs(b[at]-b[c])+Math.Abs(b[at+1]-b[c+1])+
                        Math.Abs(b[at+2]-b[c+2])+Math.Abs(b[at+3]-b[c+3]);
                    if(corner){edge++;if(delta>115)different++;}
                    if(core){mid++;if(delta>38)return false;}
                }
                return mid>0 && edge>0 && different>=edge*.65;
            }finally{Array.Clear(b,0,b.Length);}
        }
        static bool IsMarker(BitmapSource src,OcrLine line,int dx,int dy){
            if(line.Words.Count!=1 || line.Text.Length!=1 || "0Oo〇○".IndexOf(line.Text[0])<0)return false;
            var r=line.Words[0].BoundingRect;
            return FilledMarker(src,new Int32Rect(dx+(int)r.Left,dy+(int)r.Top,(int)r.Width,(int)r.Height));
        }
        async Task Scan(BitmapSource source,double scale,OcrLayout page,CancellationToken stop){
            int width=source.PixelWidth,height=source.PixelHeight;
            int tile=(int)Math.Min(2400u,OcrEngine.MaxImageDimension);
            if(tile<256)throw new InvalidOperationException();
            // Overlap adjacent tiles to preserve words near a boundary of a long screenshot.
            for(int y=0;y<height;y+=tile-128){
                int h=Math.Min(tile,height-y);
                for(int x=0;x<width;x+=tile-128){
                    stop.ThrowIfCancellationRequested();
                    int w=Math.Min(tile,width-x);
                    using(var bitmap=MakeBitmap(source,x,y,w,h)){
                        int completed=0;
                        foreach(var engine in engines){
                            try{
                                var result=await Run(engine,bitmap,stop).ConfigureAwait(false);
                                foreach(var line in result.Lines){
                                    if(IsMarker(source,line,x,y))continue;
                                    page.Add(line,Base(engine.RecognizerLanguage),scale,x,y);
                                    if(page.Full)return;
                                }
                                completed++;
                            }catch(Exception){stop.ThrowIfCancellationRequested();}
                        }
                        if(completed==0)throw new InvalidOperationException();
                    }
                    if(x+w>=width)break;
                }
                if(y+h>=height)break;
            }
        }
    }
}
