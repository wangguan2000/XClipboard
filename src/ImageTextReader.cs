using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
        const int MaxCharacters=480000;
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
            Profile="local3:"+String.Join(",",languages.Select(x=>x.LanguageTag));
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
            var unique=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var output=new StringBuilder();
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
                    await Scan(input,unique,output,stop).ConfigureAwait(false);
                    completed++;
                }catch(Exception){stop.ThrowIfCancellationRequested();}
                if(output.Length>=MaxCharacters)return output.ToString(0,MaxCharacters);
            }
            if(completed==0 && output.Length==0)throw new InvalidOperationException();
            return output.ToString().TrimEnd();
        }
        async Task Scan(BitmapSource source,HashSet<string> unique,StringBuilder output,CancellationToken stop){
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
                                    string value=line.Text.Trim();
                                    if(value.Length>0 && unique.Add(value))output.Append(value).Append('\n');
                                    if(output.Length>=MaxCharacters)return;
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
