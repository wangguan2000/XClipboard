using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace XClip
{
    internal sealed partial class Panel
    {
        GlassMotion Lens(string key){return (GlassMotion)N<Grid>(key).Children[0];}
        static bool Near(double a,double b){return Math.Abs(a-b)<.03;}
        void VerifyLanding(string host,string key){
            var lens=Lens(host);
            var item=N<RadioButton>(key);
            var pose=lens.Current;
            Verify(item.IsChecked==true && pose.Width>30 && Near(pose.Width,item.ActualWidth)
                && Near(pose.X,item.TranslatePoint(new Point(),lens).X)
                && !lens.IsHitTestVisible && !lens.HasAnimatedProperties,host+" settled at "+key);
        }
        async Task VerifyTravel(GlassMotion lens,string label){
            if(!SystemParameters.ClientAreaAnimation){
                Verify(!lens.HasAnimatedProperties,label+" reduced motion");
                return;
            }
            await Within(()=>{double t=(double)lens.GetValue(GlassMotion.Travel);return t>.025 && t<.95;},label+" has intermediate frames");
        }
        async Task CheckGlass(){
            var a=new GlassMotion.Pose(2,19,19,0,0);
            var b=new GlassMotion.Pose(18,19,19,0,1);
            var mid=GlassMotion.Interpolate(a,b,.285,true,39);
            Verify(mid.Width>24 && mid.Height<19 && mid.Light>.95 && mid.Tint>.2 && mid.Tint<.7,"thumb stretches and track fades");
            for(int i=0;i<=1000;i++){
                double t=i/1000.0;
                var forward=GlassMotion.Interpolate(a,b,t,true,39);
                var back=GlassMotion.Interpolate(b,a,t,true,39);
                if(forward.X<1 || forward.X+forward.Width>38 || !Near(forward.X,39-back.X-back.Width)
                   || !Near(forward.Tint,1-back.Tint))throw new Exception("Asymmetric or clipped thumb");
            }
            Verify(true,"1001 mirrored switch positions stay within track");
            var pos=a;
            for(int i=0;i<500;i++){
                pos=GlassMotion.Interpolate(pos,i%2==0?b:a,.13+(i%37)*.01,true,39);
                if(pos.Width>29 || pos.Height<15 || pos.X<1 || pos.X+pos.Width>38)
                    throw new Exception("Accumulated thumb deformation");
            }
            Verify(true,"500 interrupted switches remain bounded");
            VerifyLanding("FilterGlass","All");
            var tabsLens=Lens("FilterGlass");
            Filter(2);
            await VerifyTravel(tabsLens,"cross-tab motion");
            window.UpdateLayout();
            var before=tabsLens.Current;
            Filter(0);
            var after=tabsLens.Current;
            Verify(Near(before.X,after.X) && Near(before.Width,after.Width) || !SystemParameters.ClientAreaAnimation,
                "reversal starts at displayed location and width");
            await Task.Delay(500);
            VerifyLanding("FilterGlass","All");
            Config(true);window.UpdateLayout();await Task.Delay(30);
            VerifyLanding("ModeGlass","SystemMode");
            VerifyLanding("StyleGlass","Liquid");
            VerifyLanding("LanguageGlass","Chinese");
            N<RadioButton>("Flat").IsChecked=true;window.UpdateLayout();
            var paste=N<CheckBox>("Paste");
            bool? oldValue=paste.IsChecked;
            paste.IsChecked=oldValue!=true;
            Verify(!Lens("StyleGlass").HasAnimatedProperties && !((GlassMotion)paste.Content).HasAnimatedProperties,
                "flat mode stops glass clocks");
            paste.IsChecked=oldValue;
            N<RadioButton>("Liquid").IsChecked=true;window.UpdateLayout();
            VerifyLanding("StyleGlass","Liquid");
            Verify(!Lens("ModeGlass").IsHitTestVisible && !Lens("LanguageGlass").IsHitTestVisible,
                "glass leaves buttons available to input");
            foreach(string name in new[]{"WinV","Startup","Paste"}){
                // Only exercise visual state, never Click (which writes autostart or registers a hook).
                var box=N<CheckBox>(name);
                bool value=box.IsChecked==true;
                var knob=(GlassMotion)box.Content;
                Verify(!knob.HasAnimatedProperties && knob.ActualWidth>37 && knob.Current.Width>18 && Near(knob.Current.Tint,value?1:0),name+" starts in sync without animation");
                box.IsChecked=!value;
                await VerifyTravel(knob,name);
                box.IsChecked=value;
                await Task.Delay(400);
                Verify(!knob.HasAnimatedProperties && Near(knob.Current.Tint,value?1:0),name+" settles after reversal");
            }
            foreach(var name in new[]{"Light","Dark","SystemMode"}){
                N<RadioButton>(name).IsChecked=true;
                await VerifyTravel(Lens("ModeGlass"),name);
                await Task.Delay(490);
                VerifyLanding("ModeGlass",name);
            }
            foreach(var name in new[]{"English","Japanese","Korean","Chinese"}){
                N<RadioButton>(name).IsChecked=true;
                await VerifyTravel(Lens("LanguageGlass"),name);
                await Task.Delay(490);
                VerifyLanding("LanguageGlass",name);
            }
            for(int i=0;i<40;++i)N<RadioButton>(languages[(i+1)%4]).IsChecked=true;
            Config(false);window.UpdateLayout();
            Verify(!Lens("LanguageGlass").HasAnimatedProperties,"hiding removes in-flight clocks");
            Config(true);window.UpdateLayout();
            VerifyLanding("LanguageGlass","Chinese");
            Config(false);window.UpdateLayout();
            Verify(bridge==null && hotkeys==null,"motion fixture isolated");
        }
    }
}
