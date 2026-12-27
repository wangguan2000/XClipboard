using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Windows.Media.Ocr;

namespace XClip {
    // Place each line once in the main search index, with lower-confidence
    // alternatives after it. The best available match becomes the card snippet.
    internal sealed class OcrLayout {
        const int Limit=480000;
        const string Alternatives="\n\f\n";
        sealed class Run {
            internal double X,Y,W,H,Score;
            internal string Text,Key;
        }
        readonly List<Run> lines=new List<Run>();
        readonly HashSet<string> seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> variants=new List<string>();
        int characters,variantChars;
        internal bool Full { get { return characters>=Limit*2 || lines.Count>=24000; } }

        static bool Han(char ch) {
            return (ch>=0x3000 && ch<=0x9fff) || (ch>=0xf900 && ch<=0xfaff)
                || ch=='，' || ch=='。' || ch=='：' || ch=='！' || ch=='？';
        }
        static string ReadWords(OcrLine line){
            var text=new StringBuilder();
            double right=0;
            foreach(var word in line.Words){
                var rect=word.BoundingRect;
                string part=word.Text.Trim();
                if(part.Length==0)continue;
                if(text.Length!=0){
                    char last=text[text.Length-1],first=part[0];
                    double gap=rect.Left-right;
                    bool cjk=Han(last) && Han(first);
                    bool number=Char.IsDigit(first) && (Char.IsDigit(last) || last==':' || last=='：' || last=='.') ||
                                Char.IsDigit(last) && (first==':' || first=='：' || first=='.');
                    bool punctuation="，、。！？）】》,.!?)]".IndexOf(first)>=0 || "（【《([".IndexOf(last)>=0;
                    if(!punctuation && gap>Math.Max(1,rect.Height*(cjk ? .48 : number ? .34 : .06)))text.Append(' ');
                    if(part=="：" && Char.IsDigit(last))part=":";
                }
                text.Append(part);right=rect.Right;
            }
            return text.ToString().Replace('\0',' ').Replace('\f',' ').Trim();
        }
        internal void Add(OcrLine line,string language,double scale,int dx,int dy){
            if(Full || line.Words.Count==0)return;
            var bounds=line.Words.Select(w=>w.BoundingRect).ToList();
            double left=bounds.Min(r=>r.Left),top=bounds.Min(r=>r.Top);
            double width=bounds.Max(r=>r.Right)-left,height=bounds.Max(r=>r.Bottom)-top;
            if(height<=0 || width<=0)return;
            string value=ReadWords(line);
            Add(value,language,(left+dx)/scale,(top+dy)/scale,width/scale,height/scale,scale);
            // Keep the recognizer's tokenization searchable, too.
            Remember(line.Text.Trim().Replace('\f',' '));
        }
        void Remember(string value){
            if(variantChars>=Limit || value.Length==0 || !seen.Add(value))return;
            variants.Add(value);variantChars+=value.Length+1;
        }
        internal void Add(string value,string language,double x,double y,double w,double h,double scale){
            if(value.Length==0 || Full || w<=0 || h<=0)return;
            string key=Keyword.Prepare(value,true).Replace(" ","").ToUpperInvariant();
            if(key.Length==0)return;
            int letters=key.Count(Char.IsLetterOrDigit),cjk=key.Count(Han);
            bool japanese=key.Any(c=>c>=0x3040 && c<=0x30ff);
            bool korean=key.Any(c=>c>=0xac00 && c<=0xd7af);
            string script=korean?"ko":japanese?"ja":cjk>key.Length*.3?"zh":"en";
            // Prefer native-script readings and glyphs large enough for OCR.
            // An overly large heading usually reads better on the smaller pass.
            double score=language==script?3.5:0;
            score+=Math.Min(3,letters*.4)+2.0*letters/key.Length;
            score-=Math.Abs(Math.Log(Math.Max(1,h*scale)/29.0,2))*.92;
            if(scale==1)score+=.4;
            if(japanese || korean)score+=2;
            lines.Add(new Run{X=x,Y=y+h*.5,W=w,H=h,Text=value,Key=key,Score=score});
            characters+=value.Length+1;
            Remember(value);
        }
        static string ReadRow(List<Run> row) {
            double width=row.Max(r=>r.W);
            var support=row.GroupBy(r=>r.Key).ToDictionary(g=>g.Key,g=>g.Count());
            foreach(var run in row){
                run.Score+=4*run.W/width+Math.Min(4,support[run.Key]-1)*1.25;
            }
            var chosen=new List<Run>();
            foreach(var r in row.OrderByDescending(r=>r.Score)){
                if(chosen.Any(c=>Math.Min(c.X+c.W,r.X+r.W)-Math.Max(c.X,r.X)>.42*Math.Min(c.W,r.W)))continue;
                chosen.Add(r);
                if(chosen.Count>=256)break;
            }
            var result=new StringBuilder();
            Run last=null;
            foreach(var part in chosen.OrderBy(r=>r.X)){
                int overlap=0;
                if(last!=null){
                    if(last.X+last.W>part.X){
                        int limit=Math.Min(256,Math.Min(last.Text.Length,part.Text.Length));
                        for(int size=limit;size>=2;size--){
                            if(String.CompareOrdinal(last.Text,last.Text.Length-size,part.Text,0,size)==0){
                                overlap=size;break;
                            }
                        }
                    }
                    if(overlap==0)result.Append(' ');
                }
                result.Append(part.Text,overlap,part.Text.Length-overlap);
                last=part;
            }
            return result.ToString();
        }
        internal string Build(){
            var result=new StringBuilder();
            var included=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var row=new List<Run>();
            foreach(var line in lines.OrderBy(r=>r.Y)){
                if(row.Count>0 && (line.Y-row[0].Y>Math.Max(2,Math.Min(line.H,row[0].H)*.45) || row.Count>=1024)){
                    string text=ReadRow(row);row.Clear();
                    if(result.Length+text.Length+1>Limit)break;
                    result.Append(text).Append('\n');included.Add(text);
                }
                row.Add(line);
            }
            if(row.Count>0){
                string text=ReadRow(row);
                if(result.Length+text.Length<=Limit){result.Append(text);included.Add(text);}
            }
            if(result.Length>0 && result[result.Length-1]=='\n')result.Length--;
            bool extra=false;
            foreach(string value in variants){
                if(included.Contains(value))continue;
                if(result.Length+value.Length+Alternatives.Length>Limit)break;
                result.Append(extra?"\n":Alternatives).Append(value);extra=true;
            }
            return result.ToString();
        }
    }
}
