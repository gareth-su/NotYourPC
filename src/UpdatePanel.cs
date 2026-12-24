using System;
using System.Windows;
using System.Windows.Controls;

namespace NotYourPC {
internal enum UpdateStep { Idle,Checking,Current,Available,Downloading,Ready,Later,Skipped,Offline,Invalid,Restarting,Installed,Restored,InstallFailed }
internal sealed partial class PanelView {
    internal Action<string> UpdateAction;
    Button updateCheck,updateGet,updateInstall,updateCancel,updateLater,updateSkip;
    TextBlock updateStatus,updateNotes;
    ProgressBar updateProgress;
    Button UpdateButton(string action,string label){
        var b=Btn(label,delegate{if(UpdateAction!=null)UpdateAction(action);});
        fields["Update"+action]=b;
        return b;
    }
    void UpdatePage(TabControl sections){
        SubTab(sections,T("软件更新","Updates"),"download","软件更新 检查更新 下载 测试版 软件版本 GitHub check for updates beta stable download");
        Group("");
        updateStatus=new TextBlock{TextWrapping=TextWrapping.Wrap,FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,5)};
        fields["UpdateStatus"]=updateStatus;group.Children.Add(updateStatus);
        updateProgress=new ProgressBar{Height=4,Maximum=100,Margin=new Thickness(0,6,0,10)};
        System.Windows.Automation.AutomationProperties.SetName(updateProgress,T("下载进度","Download progress"));
        group.Children.Add(updateProgress);
        updateCheck=UpdateButton("Check",T("检查更新","Check for updates"));
        updateGet=UpdateButton("Get",T("下载更新","Download update"));
        updateInstall=UpdateButton("Install",T("重启并安装","Restart and install"));
        updateLater=UpdateButton("Later",T("明天提醒","Remind me tomorrow"));
        updateSkip=UpdateButton("Skip",T("跳过此版本","Skip this version"));
        updateCancel=UpdateButton("Cancel",T("取消","Cancel"));
        Buttons(updateCheck,updateGet,updateInstall,updateLater,updateSkip,updateCancel);
        updateNotes=new TextBlock();Line(updateNotes);
        Group("");
        Pick("UpdateChannel",T("更新范围","Release channel"),new[]{T("仅稳定版","Stable only"),T("包含测试版","Include beta & RC")},o.PreviewUpdates?1:0,i=>o.PreviewUpdates=i==1);
        Toggle("AutoUpdate",T("每天自动检查一次","Check automatically once a day"),o.AutoUpdate,v=>o.AutoUpdate=v);
        Help(T("检查更新时会连接 GitHub。发现新版后，只在应用和托盘菜单中提示。","Checks contact GitHub. New versions appear in the app and tray menu only."));
        RenderUpdates(UpdateStep.Idle,null,0,false);
    }
    string updateTitle;
    void RefreshUpdateDraft(){
        bool blocked=Dirty||ReviewRequired;
        updateCheck.IsEnabled=updateGet.IsEnabled=updateInstall.IsEnabled=updateSkip.IsEnabled=updateLater.IsEnabled=!blocked;
        updateStatus.Text=blocked?T("请先保存或放弃更改","Save or discard changes first"):updateTitle;
        updateStatus.Visibility=String.IsNullOrEmpty(updateStatus.Text)?Visibility.Collapsed:Visibility.Visible;
    }
    internal void RenderUpdates(UpdateStep step,UpdateOffer item,int percent,bool dot){
        if(buttons.Count>6)buttons[6].Content=labels[6]+(dot?"  •":"");
        string version=item==null?"":item.Version;
        string title;
        switch(step){
            case UpdateStep.Checking:title=T("正在检查更新…","Checking for updates…");break;
            case UpdateStep.Current:title=T("没有可用更新","No updates available");break;
            case UpdateStep.Available:title=T("发现新版 ","New version available · ")+version;break;
            case UpdateStep.Downloading:title=T("正在下载 ","Downloading ")+version+" · "+percent+"%";break;
            case UpdateStep.Ready:title=version+T(" 已就绪，重启后生效"," is ready. Restart to finish.");break;
            case UpdateStep.Later:title=T("明天再提醒你","Reminder set for tomorrow");break;
            case UpdateStep.Skipped:title=T("已跳过 ","Skipped ")+version;break;
            case UpdateStep.Invalid:title=T("更新文件未通过验证，请重新检查","Update could not be verified. Check again.");break;
            case UpdateStep.Offline:title=T("无法获取更新，请稍后重试","Updates unavailable. Try again later.");break;
            case UpdateStep.Installed:title=T("已更新到 ","Updated to ")+ReleaseInfo.Version;break;
            case UpdateStep.Restarting:title=T("正在准备重启，请稍候…","Preparing to restart…");break;
            case UpdateStep.Restored:title=T("更新未完成，已恢复原版","Update failed. Previous version restored.");break;
            case UpdateStep.InstallFailed:title=T("无法安装，请确认文件名为 NotYourPC.exe 且文件夹可写","Install failed. Check the filename (NotYourPC.exe) and folder permissions.");break;
            default:title="";break;
        }
        updateTitle=title;RefreshUpdateDraft();
        bool available=step==UpdateStep.Available,ready=step==UpdateStep.Ready;
        bool downloading=step==UpdateStep.Downloading,working=step==UpdateStep.Checking||downloading;
        updateProgress.Value=percent;
        updateProgress.Visibility=downloading?Visibility.Visible:Visibility.Collapsed;
        updateCheck.Visibility=!working&&!available&&!ready&&step!=UpdateStep.Restarting?Visibility.Visible:Visibility.Collapsed;
        updateGet.Visibility=available?Visibility.Visible:Visibility.Collapsed;
        updateInstall.Visibility=ready?Visibility.Visible:Visibility.Collapsed;
        updateLater.Visibility=updateSkip.Visibility=available||ready?Visibility.Visible:Visibility.Collapsed;
        updateCancel.Visibility=working?Visibility.Visible:Visibility.Collapsed;
        updateNotes.Text=(available||ready)&&item!=null?item.Notes:"";
        updateNotes.Visibility=updateNotes.Text==""?Visibility.Collapsed:Visibility.Visible;
    }
}
}
