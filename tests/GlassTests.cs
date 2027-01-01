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
        void Swipe(string host,string from,string to,int direction,bool across){
            var lens=Lens(host);
            var start=N<RadioButton>(from);
            double x=start.TranslatePoint(new Point(start.ActualWidth/2,0),lens).X;
            double end=across?(direction<0?-80:lens.ActualWidth+80):x+direction*start.ActualWidth*.32;
            if(start.IsChecked!=true)throw new Exception("Wrong initial selection "+from);
            lens.PressAt(x,100);
            // No intermediate Move is guaranteed when input arrives in a burst.
            lens.ReleaseAt(new Point(end,lens.ActualHeight/2),145);
            window.UpdateLayout();
            Verify(N<RadioButton>(to).IsChecked==true,host+" swipe "+from+" to "+to);
        }
        void CheckSwitchSwipe(string name,CheckBox actual){
            // Use each switch's real template and dimensions on an isolated copy.
            // Do not invoke the Win+V or startup actions in the running test window.
            var box=new CheckBox{Style=actual.Style,IsChecked=true};
            var knob=GlassMotion.Attach(box);
            box.Measure(actual.RenderSize);box.Arrange(new Rect(actual.RenderSize));box.UpdateLayout();
            int clicks=0;box.Click+=delegate{clicks++;};
            double w=knob.ActualWidth,h=knob.ActualHeight;
            Verify(w>36 && Near(w,((GlassMotion)actual.Content).ActualWidth),name+" uses live switch dimensions");
            knob.PressAt(w-10,10);knob.ReleaseAt(new Point(-55,h/2),47);
            Verify(box.IsChecked==false && clicks==1,name+" fast swipe left beyond track");
            knob.PressAt(10,50);knob.ReleaseAt(new Point(w+60,h/2),78);
            Verify(box.IsChecked==true && clicks==2,name+" fast reversal right");
            knob.PressAt(w-10,88);knob.ReleaseAt(new Point(-40,h+36),128);
            Verify(box.IsChecked==true && clicks==2,name+" vertical exit cancels");
            knob.PressAt(w-10,150);knob.ReleaseAt(new Point(w-15,h/2),168);
            Verify(box.IsChecked==true && clicks==2,name+" small drift does not flip a setting");
        }
        async Task CheckGlassGestures(){
            var lens=Lens("FilterGlass");
            double first=lens.Current.Width/2, last=lens.ActualWidth-first;
            lens.PressAt(first);
            lens.DragTo(last);
            Verify(tab==0 && N<RadioButton>("All").IsChecked==true &&
                Math.Abs(lens.Current.X+lens.Current.Width/2-last)<1,"drag previews without filtering");
            lens.DragTo(last+120);
            double edge=lens.Current.X+lens.Current.Width-lens.ActualWidth;
            Verify(edge>0 && edge<4.51,"elastic edge resistance");
            Verify(lens.CancelGesture() && !lens.CancelGesture(),"escape cancels exactly one gesture");
            lens.Release(true);
            await Task.Delay(500);
            VerifyLanding("FilterGlass","All");
            lens.PressAt(first);lens.DragTo(last);lens.Release(true);
            window.UpdateLayout();
            Verify(tab==2,"filter changes only on release");
            await Task.Delay(500);
            VerifyLanding("FilterGlass","ImageTab");
            lens.PressAt(last,0);
            lens.ReleaseAt(new Point(last-24,13),400);
            Verify(tab==2,"a slow short drag returns to Images");
            lens.PressAt(last,10);lens.DragTo(last-2,550);lens.DragTo(last-18,575);
            lens.ReleaseAt(new Point(last-31,15),590);
            Verify(tab==1,"a quick left flick after a hold goes from Images to Text");
            Swipe("FilterGlass","TextTab","ImageTab",1,false);
            lens.PressAt(last,20);lens.ReleaseAt(new Point(lens.ActualWidth/2,lens.ActualHeight+10),55);
            Verify(tab==1,"fast left swipe with vertical drift does not skip Text");
            Swipe("FilterGlass","TextTab","ImageTab",1,false);
            lens.PressAt(last,80);lens.ReleaseAt(new Point(-55,lens.ActualHeight+45),125);
            Verify(tab==2,"dragging far below the track cancels");
            Swipe("FilterGlass","ImageTab","All",-1,true);
            Verify(tab==0,"fast left overshoot commits All");
            Swipe("FilterGlass","All","ImageTab",1,true);
            Swipe("FilterGlass","ImageTab","TextTab",-1,false);
            await Task.Delay(500);
            VerifyLanding("FilterGlass","TextTab");
            lens.PressAt(last);
            await VerifyTravel(lens,"pointer press toward Images");
            double progress=(double)lens.GetValue(GlassMotion.Travel);
            var shown=lens.Current;
            lens.Release(true);
            Verify(tab==2 && Near((double)lens.GetValue(GlassMotion.Travel),progress)
                && Near(lens.Current.X,shown.X),"click release keeps the original clock and position");
            lens.PressAt(first);
            Verify(!SystemParameters.ClientAreaAnimation || (Near(lens.Current.X,shown.X) &&
                Near(lens.Current.Width,shown.Width)),"rapid click reversal starts from the visible lens");
            lens.Release(true);
            window.UpdateLayout();
            await Task.Delay(GlassMotion.TabClickMs+85);
            VerifyLanding("FilterGlass","All");

            // No OS integrations are attached to this switch.
            var dummy=new CheckBox{IsChecked=false};
            var knob=GlassMotion.Attach(dummy);
            knob.Measure(new Size(39,23));knob.Arrange(new Rect(0,0,39,23));
            int clicks=0;
            dummy.Click+=delegate{clicks++;};
            knob.PressAt(10);knob.DragTo(29);
            Verify(dummy.IsChecked==false && knob.Current.Tint>.95 && clicks==0,"switch previews only");
            knob.Release(false);
            Verify(dummy.IsChecked==false && clicks==0,"cancelled switch has no side effects");
            knob.PressAt(10);knob.DragTo(29);knob.Release(true);knob.Release(true);
            Verify(dummy.IsChecked==true && clicks==1,"switch commits exactly once");
            knob.PressAt(29);knob.DragTo(10);knob.DragTo(29);knob.Release(true);
            Verify(dummy.IsChecked==true && clicks==1,"returning to the same side does not toggle");
            knob.PressAt(29);knob.Release(true);
            Verify(dummy.IsChecked==false && clicks==2,"single click still toggles");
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
            await CheckGlassGestures();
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
            Swipe("ModeGlass","SystemMode","Dark",-1,false);
            Swipe("ModeGlass","Dark","Light",-1,false);
            Swipe("ModeGlass","Light","SystemMode",1,true);
            Swipe("LanguageGlass","Chinese","Korean",1,true);
            Swipe("LanguageGlass","Korean","Japanese",-1,false);
            Swipe("LanguageGlass","Japanese","English",-1,false);
            Swipe("LanguageGlass","English","Chinese",-1,false);
            Swipe("StyleGlass","Liquid","Flat",1,false);
            Verify(prefs.Flat,"swipe into flat style");
            Swipe("LanguageGlass","Chinese","Korean",1,true);
            Swipe("LanguageGlass","Korean","Chinese",-1,true);
            var paste=N<CheckBox>("Paste");
            bool? oldValue=paste.IsChecked;
            paste.IsChecked=oldValue!=true;
            Verify(!Lens("StyleGlass").HasAnimatedProperties && !((GlassMotion)paste.Content).HasAnimatedProperties,
                "flat mode stops glass clocks");
            paste.IsChecked=oldValue;
            Swipe("StyleGlass","Flat","Liquid",-1,false);
            Verify(!prefs.Flat,"swipe back to glass style");
            VerifyLanding("StyleGlass","Liquid");
            Verify(!Lens("ModeGlass").IsHitTestVisible && !Lens("LanguageGlass").IsHitTestVisible,
                "glass leaves buttons available to input");
            foreach(string name in new[]{"WinV","Startup","Paste"}){
                // Only exercise visual state, never Click (which writes autostart or registers a hook).
                var box=N<CheckBox>(name);
                CheckSwitchSwipe(name,box);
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
