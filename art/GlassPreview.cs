using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace XClip
{
    internal sealed partial class Panel
    {
        // The fixture has no HWND or input hooks. Sample the real lens at fixed times
        // so that GIF encoding speed does not change the duration of a transition.
        void PointAt(string key){
            var control=N<FrameworkElement>(key);
            Point dest=At(key)+new Vector(control is CheckBox?12:6,control.ActualHeight*.32);
            Point origin=mouse;
            for(int i=1;i<=7;i++){
                double t=i/7.0;
                mouse=origin+(dest-origin)*(t*t*(3-2*t));
                Frame(3);
            }
        }
        async Task Demonstrate(string key,string host){
            PointAt(key);
            GlassMotion lens;
            bool knob=host==null;
            if(knob){
                var option=N<CheckBox>(key);
                lens=(GlassMotion)option.Content;
                // Never raise Click, which may affect login or keyboard preferences.
                option.IsChecked=option.IsChecked!=true;
                if(key=="WinV"){prefs.WinV=option.IsChecked==true;UpdateWinV();}
            }else{
                lens=(GlassMotion)N<Grid>(host).Children[0];
                N<RadioButton>(key).IsChecked=true;
            }
            LayoutView();
            await Task.Delay(120);
            LayoutView();
            if(settings)Set("Size","1.48 MB");
            int ms=knob?GlassMotion.SwitchClickMs:GlassMotion.TabClickMs;
            for(int time=0;time<ms;time+=30){
                lens.SetValue(GlassMotion.Travel,time/(double)ms);
                Frame(3,.01+.98*time/ms);
                if(time==(knob?60:90))Save(frames[frames.Count-1].Source,"motion-"+key);
            }
            lens.SetValue(GlassMotion.Travel,1.0);
            Frame(32);
        }
        async Task DemoDrag(string host,string key){
            var lens=(GlassMotion)N<Grid>(host).Children[0];
            var button=N<RadioButton>(key);
            double start=lens.Current.X+lens.Current.Width/2;
            double end=button.TranslatePoint(new Point(button.ActualWidth/2,0),lens).X;
            Point origin=mouse;
            Point dest=lens.TranslatePoint(new Point(start,lens.ActualHeight*.72),frameHost);
            for(int i=1;i<=8;i++){
                double t=i/8.0;
                mouse=origin+(dest-origin)*(t*t*(3-2*t));
                Frame(3);
            }
            lens.PressAt(start);
            for(int i=0;i<=4;i++){
                lens.SetValue(GlassMotion.Pressure,1-Math.Pow(1-i/4.0,2));
                Frame(3);
            }
            for(int i=1;i<=24;i++){
                double t=i/24.0;
                double x=start+(end-start)*.89*t*t*(3-2*t);
                lens.DragTo(x);
                mouse=dest+new Vector(x-start,0);
                Frame(3);
                if(i==13)Save(frames[frames.Count-1].Source,"drag-"+key);
            }
            lens.Release(true);
            LayoutView();await Task.Delay(120);LayoutView();
            if(settings)Set("Size","1.48 MB");
            for(int i=0;i<=14;i++){
                double t=i/14.0;
                lens.SetValue(GlassMotion.Travel,t);
                lens.SetValue(GlassMotion.Pressure,Math.Pow(Math.Max(0,1-2*t),2));
                Frame(3);
            }
            Frame(38);
        }
        async Task LensDemo(){
            readSystemDark=()=>false;
            UpdateTheme();
            await Settle(100);
            mouse=At("All")+new Vector(6,6);
            Frame(40);
            await DemoDrag("FilterGlass","ImageTab");
            PointAt("Settings");Press("Settings");
            await Settle(160);
            Set("Size","1.48 MB");
            int light=frames.Count;
            Frame(32);
            Save(Shot(2),"lens-light");
            await DemoDrag("ModeGlass","Dark");
            int dark=frames.Count-1;
            Save(Shot(2),"lens-dark");
            await DemoDrag("LanguageGlass",english?"Chinese":"English");
            await Demonstrate("Paste",null);
            Gif.Write(Path.Combine(Output,"lens.gif"),frames,new[]{0,light,dark,frames.Count-1});
            frames.Clear();
        }
        async Task GlassDemo(){
            var samples=new List<int>();
            readSystemDark=()=>false;
            UpdateTheme();
            mouse=At("All")+new Vector(6,6);
            samples.Add(0);
            Frame(55);
            await Demonstrate("TextTab","FilterGlass");
            await Demonstrate("ImageTab","FilterGlass");
            await Demonstrate("All","FilterGlass");
            PointAt("Settings");
            Press("Settings");
            N<CheckBox>("WinV").IsChecked=false;
            N<CheckBox>("Startup").IsChecked=false;
            N<CheckBox>("Paste").IsChecked=true;
            await Task.Delay(150);
            Set("Size","1.48 MB");
            samples.Add(frames.Count);
            Frame(40);
            await Demonstrate("WinV",null);
            await Demonstrate("Startup",null);
            await Demonstrate("Paste",null);
            await Demonstrate("Dark","ModeGlass");
            samples.Add(frames.Count-1);
            await Demonstrate(english?"Japanese":"English","LanguageGlass");
            await Demonstrate(english?"Chinese":"Japanese","LanguageGlass");
            await Demonstrate("Korean","LanguageGlass");
            await Demonstrate(english?"English":"Chinese","LanguageGlass");
            await Demonstrate("Paste",null);
            await Demonstrate("Light","ModeGlass");
            await Demonstrate("SystemMode","ModeGlass");
            samples.Add(frames.Count-1);
            PointAt("Back");Press("Back");LayoutView();
            await Task.Delay(150);
            PointAt("All");Frame(42);
            Gif.Write(Path.Combine(Output,"glass.gif"),frames,samples.ToArray());
            frames.Clear();
        }
    }
}
