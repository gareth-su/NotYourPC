using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace NotYourPC {
internal sealed class UpdateSchedule {
    internal long Last,Until;
    internal string Skip="",Reminder="";
    internal byte[] Manifest;
    static string StateFile {get{return Path.Combine(Records.Dir,"updates.txt");}}
    internal static UpdateSchedule Load(){
        try{
            var file=new FileInfo(StateFile);
            if(file.Exists && file.Length<100000){
                string[] data=File.ReadAllLines(file.FullName);
                if(data.Length==5)return new UpdateSchedule{Last=Int64.Parse(data[0]),Skip=data[1],Until=Int64.Parse(data[2]),
                    Reminder=data[3],Manifest=Convert.FromBase64String(data[4])};
            }
        }catch{}
        return new UpdateSchedule();
    }
    internal void Save(){
        try{
            Directory.CreateDirectory(Records.Dir);
            File.WriteAllLines(StateFile,new[]{Last.ToString(),Skip,Until.ToString(),Reminder,Manifest==null?"":Convert.ToBase64String(Manifest)});
        }catch{} // Scheduling is advisory. A storage error cannot authorize a download.
    }
    internal void ClearReminder(){Until=0;Reminder="";Manifest=null;}
    internal bool Due(long now){return Last<=now-TimeSpan.TicksPerDay || Last>now;}
}
internal sealed partial class Tray {
    UpdateStep step;
    UpdateOffer offer;
    byte[] package;
    CancellationTokenSource transfer;
    readonly UpdateSchedule schedule=UpdateSchedule.Load();
    int progress;
    bool NotifyUpdate {get{return step==UpdateStep.Available||step==UpdateStep.Ready;}}
    void RenderUpdates(){view.RenderUpdates(step,offer,progress,NotifyUpdate);}
    void ResetUpdates(){
        if(transfer!=null){transfer.Cancel();transfer=null;}
        offer=null;package=null;progress=0;step=UpdateStep.Idle;
    }
    void CheckUpdateSchedule(){
        if(disposed||quit||editing||transfer!=null||view.Dirty||view.ReviewRequired||!win.IsEnabled)return;
        long now=DateTime.UtcNow.Ticks;
        if(schedule.Until!=0 && now>=schedule.Until && (offer==null||step==UpdateStep.Later)){
            try{
                var reminder=UpdateOffer.Read(schedule.Manifest,schedule.Reminder);
                if(current.PreviewUpdates||!AppVersion.Parse(reminder.Version).Preview){
                    offer=reminder;step=UpdateStep.Available;RenderUpdates();
                }
            }catch{}
            schedule.ClearReminder();schedule.Save();
        }
#if !TEST
        if(current.AutoUpdate && schedule.Due(now) && step!=UpdateStep.Ready && step!=UpdateStep.InstallFailed)Transfer(true,false);
#endif
    }
    internal static bool CanUpdate(bool protecting,bool draft,bool review,bool modal,bool visible,bool closing){
        return !protecting&&!draft&&!review&&!modal&&visible&&!closing;
    }
    void HandleUpdate(string action){
        if(action=="Cancel" && transfer!=null){
            var prior=offer;ResetUpdates();
            if(prior!=null){offer=prior;step=UpdateStep.Available;}
            RenderUpdates();return;
        }
        if(transfer!=null || !CanUpdate(busy||pendingReturn!=null,view.Dirty,view.ReviewRequired,
            editing||!win.IsEnabled||menu.Visible,win.IsVisible&&win.IsActive,disposed||quit))return;
        if(action=="Check"){Transfer(false,false);return;}
        if(offer==null || !NotifyUpdate)return;
        if(action=="Get" && step==UpdateStep.Available){Transfer(false,true);return;}
        if(action=="Later"||action=="Skip"){
            schedule.ClearReminder();package=null;
            if(action=="Skip"){schedule.Skip=offer.Version;step=UpdateStep.Skipped;}
            else{
                schedule.Skip="";schedule.Reminder=offer.Version;schedule.Manifest=offer.Manifest;
                schedule.Until=DateTime.Today.AddDays(1).ToUniversalTime().Ticks;step=UpdateStep.Later;
            }
            schedule.Save();RenderUpdates();return;
        }
        if(action!="Install" || step!=UpdateStep.Ready || package==null)return;
        busy=true;win.IsEnabled=false;step=UpdateStep.Restarting;RenderUpdates();
        var selected=offer;var bytes=package;
        ThreadPool.QueueUserWorkItem(delegate{
            try{UpdateInstall.Launch(selected,bytes);}
            catch{
                Post(delegate{
                    busy=false;win.IsEnabled=true;ResetUpdates();
                    step=UpdateStep.InstallFailed;RenderUpdates();
                });return;
            }
            Post(delegate{quit=true;Application.Current.Shutdown();});
        });
    }
    internal void FinishUpdate(string[] args){
        step=args[0]=="--updated"?UpdateStep.Installed:UpdateStep.Restored;
        view.Show(6,3,2);RenderUpdates();UpdateInstall.Confirm(args);
    }
    void Transfer(bool automatic,bool download){
        if(!download){
            ResetUpdates();schedule.Last=DateTime.UtcNow.Ticks;schedule.Save();
        }
        var source=transfer=new CancellationTokenSource();
        var token=source.Token;
        bool preview=current.PreviewUpdates;
        UpdateOffer selected=offer;
        step=download?UpdateStep.Downloading:UpdateStep.Checking;progress=0;RenderUpdates();
        ThreadPool.QueueUserWorkItem(delegate{
            byte[] result=null;
            UpdateStep next;
            try{
                if(download){
                    result=UpdateFeed.Download(selected,token,n=>Post(delegate{
                        if(transfer==source){progress=n;RenderUpdates();}
                    }));
                    next=UpdateStep.Ready;
                }else{
                    selected=UpdateFeed.Find(preview,token);
                    next=selected==null?UpdateStep.Current:UpdateStep.Available;
                }
            }catch(System.Net.WebException ex){
                if(ex.Response!=null)ex.Response.Close();
                next=UpdateStep.Offline;
            }catch(TimeoutException){next=UpdateStep.Offline;}
            catch{next=UpdateStep.Invalid;}
            Post(delegate{
                source.Dispose();
                if(transfer!=source)return;
                transfer=null;
                if(next==UpdateStep.Available){
                    if(automatic && selected.Version==schedule.Skip)next=UpdateStep.Skipped;
                    else if(automatic && selected.Version==schedule.Reminder && schedule.Until>DateTime.UtcNow.Ticks)next=UpdateStep.Later;
                    else{
                        schedule.ClearReminder();
                        if(schedule.Skip==selected.Version)schedule.Skip="";
                        schedule.Save();
                    }
                }
                offer=selected;package=result;step=next;RenderUpdates();
            });
        });
    }
}
}
