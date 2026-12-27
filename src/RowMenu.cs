using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace XClip
{
    internal sealed partial class Panel
    {
        // Both the menu and the confirmation retain an entry, never a mutable row index.
        ClipRow menuRow, singleTarget;
        bool pinBusy;

        async void TogglePin(ClipRow row){
            if(row==null || row.Removed || pinBusy || confirming || erasing || copying || exiting)return;
            pinBusy=true;
            CancelBrowse(true);UpdateFooter();
            try {
                bool pin=!row.Pinned;
                long order=await OnDisk(()=>store.SetPin(row.Entry,pin));
                if(row.Removed || exiting)return;
                row.Pin(order);
                if(row.Marked){row.Marked=false;checkedCount--;}
                int from=filtered.IndexOf(row);
                if(from>=0){
                    int to=0;
                    foreach(var other in filtered){
                        if(other.PinOrder>row.PinOrder || (other.PinOrder==row.PinOrder &&
                             String.CompareOrdinal(other.Entry.Id,row.Entry.Id)>0))to++;
                    }
                    if(from!=to)filtered.Move(from,to);
                    if(window.IsVisible && !settings)feed.ScrollIntoView(row);
                }
            }catch(Exception){Notify("无法保存置顶状态，请检查目录权限");}
            finally{pinBusy=false;if(!exiting)UpdateFooter();}
        }

        void InitializeRowMenu(){
            feed.PreviewMouseUp+=delegate(object sender,MouseButtonEventArgs e){
                if(e.ChangedButton!=MouseButton.Right || confirming || copying || erasing || settings || viewing!=null)return;
                var node=e.OriginalSource as DependencyObject;
                var item=node==null ? null : ItemsControl.ContainerFromElement(feed,node) as ListBoxItem;
                if(item==null)return;
                var row=item.DataContext as ClipRow;
                if(row==null)return;
                e.Handled=true;
                ShowRowMenu(row,e.GetPosition(N<Grid>("RowPopup").Parent as IInputElement));
            };
            var overlay=N<Grid>("RowPopup");
            overlay.PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e){
                var button=N<Button>("RemoveOne");
                if((button.IsMouseOver || N<Button>("PinOne").IsMouseOver) && e.ChangedButton==MouseButton.Left)return;
                e.Handled=true;CloseRowMenu();
            };
            overlay.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e){
                e.Handled=true;CloseRowMenu();
            };
            Click("PinOne",delegate{
                var row=menuRow;CloseRowMenu();
                TogglePin(row);
            });
            Click("RemoveOne",delegate{
                var row=menuRow;CloseRowMenu();
                AskSingleDelete(row);
            });
        }
        void ShowRowMenu(ClipRow row,Point point){
            if(row==null || row.Removed || pinBusy || !filtered.Contains(row) || erasing || confirming || settings || copying || viewing!=null)return;
            CancelImageClick();
            CancelBrowse(false);
            Dismiss();pressed=null;
            menuRow=row;
            string command=Strings.T(row.Pinned?"取消置顶":"置顶");
            Set("PinLabel",command);
            System.Windows.Automation.AutomationProperties.SetName(N<Button>("PinOne"),command);
            Show("UnpinStroke",row.Pinned);
            var overlay=N<Grid>("RowPopup");
            var menuBox=N<Border>("DeleteMenu");
            Show("RowPopup",true);
            menuBox.Margin=new Thickness();
            menuBox.Measure(new Size(320,Double.PositiveInfinity));
            var host=(Grid)overlay.Parent;
            double x=Math.Max(6,Math.Min(point.X,host.ActualWidth-menuBox.DesiredSize.Width-7));
            double edge=x+menuBox.DesiredSize.Width>host.ActualWidth-24 && !fullscreen?23:7;
            double y=Math.Max(6,Math.Min(point.Y,host.ActualHeight-menuBox.DesiredSize.Height-edge));
            menuBox.Margin=new Thickness(x,y,0,0);
            N<Button>("PinOne").Focus();
        }
        void CloseRowMenu(){
            if(menuRow==null)return;
            menuRow=null;
            Show("RowPopup",false);
        }
        void AskSingleDelete(ClipRow row){
            if(row==null || pinBusy || !rows.Contains(row) || erasing || confirming || copying || settings)return;
            singleTarget=row;
            Confirm(true);
        }
        bool MenuKey(Key key){
            if(menuRow!=null){
                if(key==Key.Enter || key==Key.Space || key==Key.Delete){
                    bool remove=key==Key.Delete || N<Button>("RemoveOne").IsKeyboardFocusWithin;
                    var row=menuRow;CloseRowMenu();
                    if(remove)AskSingleDelete(row);else TogglePin(row);
                }else if(key==Key.Up || key==Key.Down || key==Key.Tab){
                    string[] items=new[]{"PinOne","RemoveOne"};
                    int current=Array.FindIndex(items,n=>N<Button>(n).IsKeyboardFocusWithin);
                    int delta=key==Key.Up || (key==Key.Tab && Keyboard.Modifiers==ModifierKeys.Shift)?-1:1;
                    N<Button>(items[(Math.Max(current,0)+delta+items.Length)%items.Length]).Focus();
                }else if(key==Key.Escape || key==Key.Apps)CloseRowMenu();
                return true;
            }
            if(confirming || settings || erasing || copying)return false;
            if(key!=Key.Apps && !(key==Key.F10 && Keyboard.Modifiers==ModifierKeys.Shift) &&
               !(key==Key.Delete && Keyboard.Modifiers==ModifierKeys.None))return false;
            var selected=feed.SelectedItem as ClipRow;
            if(selected==null)return false;
            if(key==Key.Delete){AskSingleDelete(selected);return true;}
            var item=feed.ItemContainerGenerator.ContainerFromItem(selected) as ListBoxItem;
            if(item!=null)ShowRowMenu(selected,item.TranslatePoint(new Point(32,36),(Grid)N<Grid>("RowPopup").Parent));
            return true;
        }
    }
}
