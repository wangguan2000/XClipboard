using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace XClip
{
    internal sealed partial class Panel
    {
        // One acknowledgement for the most recent confirmed clipboard write.
        // A recycled card can be assigned a different row while a write is pending.
        readonly DispatcherTimer copyReset=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(2090)};
        Button acknowledged;

        void InitializeCopyFeedback(){
            copyReset.Tick+=delegate{ClearCopyFeedback(true);};
        }

        static void SetCopyGlyph(Button button,bool done,bool animate){
            var grid=(Grid)button.Content;
            var icon=grid.Children[0];
            var check=grid.Children[1];
            icon.Opacity=done?0:1;
            check.Opacity=done?1:0;
            icon.RenderTransform=check.RenderTransform=Transform.Identity;
            var name=done?"UiCopied":button.Name=="PictureCopy"?"UiCopyPicture":"UiCopyOnly";
            button.SetResourceReference(FrameworkElement.ToolTipProperty,name);
            button.SetResourceReference(AutomationProperties.NameProperty,name);
            if(!animate || !SystemParameters.ClientAreaAnimation)return;
            var active=done?check:icon;
            active.RenderTransformOrigin=new Point(.5,.5);
            var zoom=new ScaleTransform();
            active.RenderTransform=zoom;
            var pulse=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            pulse.KeyFrames.Add(new LinearDoubleKeyFrame(done?.5:.72,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            pulse.KeyFrames.Add(new EasingDoubleKeyFrame(done?1.16:1.04,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(done?170:100)),
                new CubicEase{EasingMode=EasingMode.EaseOut}));
            pulse.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(done?290:180)),
                new QuadraticEase{EasingMode=EasingMode.EaseInOut}));
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty,pulse);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty,pulse);
        }

        void CopyTargetChanged(object sender,DependencyPropertyChangedEventArgs e){
            if(sender==acknowledged)ClearCopyFeedback(false);
        }
        void ClearCopyFeedback(bool animate){
            copyReset.Stop();
            var button=acknowledged;
            if(button==null)return;
            acknowledged=null;
            button.IsVisibleChanged-=CopyTargetChanged;
            button.DataContextChanged-=CopyTargetChanged;
            SetCopyGlyph(button,false,animate);
        }
        bool ShowCopyFeedback(Button button,ClipRow row){
            if(button==null || !button.IsVisible || row==null || row.Removed)return false;
            if(button==N<Button>("PictureCopy") ? viewing!=row : button.DataContext!=row || viewing!=null)return false;
            ClearCopyFeedback(false);
            Dismiss();
            acknowledged=button;
            button.DataContextChanged+=CopyTargetChanged;
            button.IsVisibleChanged+=CopyTargetChanged;
            SetCopyGlyph(button,true,true);
            copyReset.Start();
            return true;
        }
    }
}
