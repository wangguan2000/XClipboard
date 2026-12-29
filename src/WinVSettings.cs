using System;
using System.Windows.Controls;

namespace XClip
{
    internal sealed partial class Panel
    {
        readonly bool elevated=WinVAssist.Elevated;
        WinVAssist assist;
        bool assisted,verified,listenerFailed;

        void UpdateWinV(){
            bool enabled=assisted || (hotkeys==null?prefs.WinV:hotkeys.WinV);
            bool pendingAssist=assist!=null && !assisted;
            N<CheckBox>("WinV").IsChecked=enabled;
            Set("WinVStatus",Strings.T(pendingAssist?"等待 Windows 确认":listenerFailed?"接管失败，请用备用快捷键":
                !enabled?"仅在 X剪贴板运行时生效":verified?"已收到 Win + V":"按 Win + V 测试"));
            var button=N<Button>("WinVHelp");
            Show("WinVHelp",!elevated && (enabled || listenerFailed || pendingAssist));
            button.IsEnabled=!pendingAssist;
            button.Content=Strings.T(assisted?"停用辅助":"管理员辅助");
            button.ToolTip=Strings.T(assisted?"停止辅助，恢复普通模式":"仅本次运行。需 Windows 授权，仅处理 Win + V，不读取剪贴板。");
        }
        void SetNormal(bool enable){
            verified=false;
            bool bound=hotkeys!=null && hotkeys.SetWinV(enable);
            listenerFailed=enable && !bound;
            UpdateWinV();
            if(listenerFailed)Notify("Win + V 不可用，请使用自定义快捷键");
        }
        void ChangeWinV(){
            bool enable=N<CheckBox>("WinV").IsChecked==true;
            StopAssist();
            SetNormal(enable);
            if(!listenerFailed){prefs.WinV=enable;SavePrefs();}
        }
        void StopAssist(){
            if(assist!=null)assist.Stop();
            assist=null;
            assisted=false;
        }
        void ToggleAssist(){
            if(exiting || elevated || hotkeys==null)return;
            if(assisted){StopAssist();SetNormal(true);return;}
            if(assist!=null || (!hotkeys.WinV && !listenerFailed))return;
            assist=new WinVAssist(delegate(WinVAssist sender,WinVAssist.State state){
                if(!window.Dispatcher.HasShutdownStarted)
                    window.Dispatcher.BeginInvoke(new Action(delegate{OnAssist(sender,state);}));
            });
            UpdateWinV();
            try{assist.Start();}catch(Exception){OnAssist(assist,WinVAssist.State.Failed);}
        }
        void OnAssist(WinVAssist sender,WinVAssist.State state){
            if(exiting || sender!=assist)return;
            switch(state){
                case WinVAssist.State.Ready:
                    assisted=true;listenerFailed=false;verified=false;
                    hotkeys.SetWinV(false);
                    if(!prefs.WinV){prefs.WinV=true;SavePrefs();}
                    UpdateWinV();
                    return;
                case WinVAssist.State.Pressed:
                    if(assisted)HandleShortcut(true);
                    return;
                default:
                    StopAssist();
                    SetNormal(true);
                    if(!listenerFailed)Notify(state==WinVAssist.State.Cancelled?"已取消，继续使用普通模式":
                        state==WinVAssist.State.Lost?"辅助已退出，已恢复普通模式":"辅助未启动，请使用同一账户授权或改用备用快捷键");
                    return;
            }
        }
        void HandleShortcut(bool winV){
            if(recording){StopRecording();return;}
            if(winV){
                verified=true;
                UpdateWinV();
                if(settings && window.IsActive){Notify("Win + V 测试成功");return;}
            }
            if(window.IsVisible && (window.IsActive || besideShell))Hide();
            else Open(false,false);
        }
    }
}
