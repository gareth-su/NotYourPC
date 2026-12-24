using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace NotYourPC {
internal static class Preferences {
    public static string Previous {get{return Options.FileName+".good";}}
    public static string Legacy {get{return Path.GetFullPath(Path.Combine(Records.Dir,"..","AwayLock","options.xml"));}}
    public static void Store(Options o){StorePair(o,Options.FileName);}
    internal static void CheckCoverage(Options o){
        if(o.Overlay && System.Windows.Forms.Screen.AllScreens.All(s=>ScreenPlan.Visible(o,s)))
            throw new InvalidOperationException(o.T("至少保留一块遮挡的屏幕。","Cover at least one screen."));
    }
    internal static void StorePair(Options o,string path){
        CheckCoverage(o);
        string good=path+".good",swap=good+"."+Guid.NewGuid().ToString("N");
        string rollback=swap+".old";
        bool existed=File.Exists(good);
        // Publish the main file last. A failed save must not reach the reload watcher.
        o.Save(swap);
        try{
            if(existed)File.Replace(swap,good,rollback);else File.Move(swap,good);
            try{o.Save(path);}
            catch{
                if(existed)File.Replace(rollback,good,null);else File.Delete(good);
                throw;
            }
            try{if(existed)File.Delete(rollback);}catch(IOException){}catch(UnauthorizedAccessException){}
        }finally{if(File.Exists(swap))File.Delete(swap);}
    }
    internal static bool NeedsConfirmation(Options o,Options prior){
        return o.AutoUpdate!=prior.AutoUpdate||o.PreviewUpdates!=prior.PreviewUpdates||
            o.Pin!=prior.Pin||o.Recovery!=prior.Recovery||o.Capture!=prior.Capture||o.ClickThrough!=prior.ClickThrough||
            o.Overlay!=prior.Overlay||o.UseOverlayImage!=prior.UseOverlayImage||o.OverlayImage!=prior.OverlayImage||
            o.PhotoSlides!=prior.PhotoSlides||o.CyclePhotos!=prior.CyclePhotos||
            o.Rules!=prior.Rules||o.Opacity!=prior.Opacity||o.OpenScreens!=prior.OpenScreens||
            o.History!=prior.History||o.Diagnostics!=prior.Diagnostics||o.Count!=prior.Count||o.Retention!=prior.Retention;
    }
    public static Options DefaultOrLegacy(){
        if(File.Exists(Options.FileName)){
            var o=Options.Load(Options.FileName);
            var prior=File.Exists(Previous)?Options.Load(Previous):new Options();
            if(NeedsConfirmation(o,prior))throw new InvalidDataException();
            return o;
        }
        if(File.Exists(Previous))return Options.Load(Previous);
        return File.Exists(Legacy)?PublicCopy(Options.Load(Legacy)):new Options();
    }
    public static Options PublicCopy(Options o){
        var x=o.Copy();x.PresetName=x.Pin=x.Recovery=x.Note=x.Slides=x.Background=x.OverlayImage=x.PhotoSlides=x.Rules=x.OpenScreens="";
        x.AutoUpdate=x.PreviewUpdates=false;
        x.UseOverlayImage=x.CyclePhotos=false;
        x.ClockScreens="primary";x.Diagnostics=x.History=x.ClickThrough=x.Capture=false;x.Opacity=100;
        return x;
    }
    public static Options Import(string path,Options keep){
        if(!File.Exists(path))throw new FileNotFoundException();
        var x=PublicCopy(Options.Load(path));x.AutoUpdate=keep.AutoUpdate;x.PreviewUpdates=keep.PreviewUpdates;
        x.Pin=keep.Pin;x.Recovery=keep.Recovery;
        x.Validate();return x;
    }
    public static string Sanitized(Options o){
        return "NotYourPC "+ReleaseInfo.Version+
            "\nWindows build "+Environment.OSVersion.Version.Build+
            "\nx64 "+Environment.Is64BitProcess+
            "\nDisplay count "+System.Windows.Forms.Screen.AllScreens.Length+
            "\nEngine "+(o.Overlay?"overlay":"isolated")+
            "\nStyle "+o.DisplayStyle+"\nPower request enabled "+o.Awake+
            "\nMedia integration "+(o.Mute||o.PauseMedia)+"\n";
    }
}
internal sealed partial class PanelView {
    partial void ExtraTools(){
        Buttons(Btn(T("查看日志","View log"),()=>{
            string data=Records.Recent("diagnostics.txt");
            MessageBox.Show(data==""?T("没有日志。","No diagnostics."):data,"NotYourPC");
        }),Btn(T("导出脱敏诊断","Export diagnostics"),()=>{
            var save=new SaveFileDialog{Filter="Text|*.txt",FileName="NotYourPC-report.txt"};
            if(save.ShowDialog()==true)File.WriteAllText(save.FileName,Preferences.Sanitized(o));
        },"download"));
        Tab(T("导入与导出","Import & export"));
        Group("");
        Help(T("导入后需保存才生效。导出会移除密码、历史、留言、图片和屏幕标识，并关闭截图和鼠标操作原窗口的选项。","Review before saving. Excludes credentials, history, notes, images and display IDs. Sharing options reset."));
        Buttons(Btn(T("导出设置","Export"),()=>{
            var save=new SaveFileDialog{Filter="XML|*.xml",FileName="NotYourPC.xml"};
            if(save.ShowDialog()!=true)return;
            string path=Path.GetFullPath(save.FileName);
            if(path.StartsWith(Records.Dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||
               path.Equals(Preferences.Legacy,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException(T("请另选导出位置。","Choose another folder."));
            Preferences.PublicCopy(o).Save(path);
        },"download"),Btn(T("导入设置","Import"),()=>{
            var dlg=new OpenFileDialog{Filter="XML|*.xml"};
            if(dlg.ShowDialog()==true)Replace(Preferences.Import(dlg.FileName,o));
        },"upload"),Btn(T("从 AwayLock 导入","Import AwayLock"),()=>Replace(Preferences.Import(Preferences.Legacy,o))));
    }
}
internal sealed partial class Tray {
    long stamp;
    DateTime checkAt;
    bool needsReview,repairSettings;
    static long Stamp(){
        try{return File.GetLastWriteTimeUtc(Options.FileName).Ticks;}catch{return 0;}
    }
    static Options LoadCurrent(){return Preferences.DefaultOrLegacy();}
    DateTime lastPrune;
    internal static bool CleanupDue(DateTime last,DateTime now){return last.Date!=now.Date;}
    void PruneDaily(){
        if(needsReview || !CleanupDue(lastPrune,DateTime.Now))return;
        lastPrune=DateTime.Today;History.Prune(current);
        view.RefreshRecords();
    }
    partial void InitializeExtras(){stamp=Stamp();PruneDaily();}
    partial void AfterSave(){stamp=Stamp();needsReview=repairSettings=false;History.Prune(current);}
    partial void ExtrasTick(){
        if(DateTime.UtcNow<checkAt || editing || !win.IsEnabled)return;
        checkAt=DateTime.UtcNow.AddSeconds(2);
        long now=Stamp();
        if(now==stamp||now==0)return;
        if(view.Dirty){
            view.Text("Notice",T("外部设置已变动，保存将覆盖更改。","External edits detected. Saving will overwrite them."));return;
        }
        stamp=now;
        try{
            if(!File.Exists(Options.FileName))throw new InvalidDataException();
            var o=Options.Load(Options.FileName);
            if(Preferences.NeedsConfirmation(o,current))throw new InvalidDataException();
            Preferences.CheckCoverage(o);
            Bind(o);
            repairSettings=false;
            Refresh(o,view.Index);current=o;auto.Restart();
            view.Text("Notice",T("外部设置已载入。","External changes loaded."));
        }catch{
            try{Bind(current);}catch{needsReview=true;}
            view.Text("Notice",T("外部配置无效或受保护。保留上次设置。","Invalid or protected edits. Keeping previous settings."));
            if(current.Diagnostics)Records.Add("diagnostics.txt","reload rejected");
        }
    }
    partial void ValidateStart(Options o,bool trial){
        if(needsReview && !trial)throw new InvalidOperationException(T("请先检查并保存设置。","Review and save settings first."));
        Preferences.CheckCoverage(o);
    }
}
}
