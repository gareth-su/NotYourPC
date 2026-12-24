using System;
using System.Threading;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace dontouchmypc {
internal sealed class Automation {
    public DateTime HotkeysUntil,AutoUntil;
    public readonly Stopwatch Elapsed=Stopwatch.StartNew();
    public bool Pending {get{return deadline>=0;}}
    public bool Checking {get;private set;}
    long deadline=-1, earliest, started, generation;
    bool timetable;
    DateTime usedDay;
    public bool HotkeysPaused {get{return HotkeysUntil>DateTime.UtcNow;}}
    public void Restart(){
        generation++;deadline=-1;Checking=false;earliest=Elapsed.ElapsedMilliseconds;
    }
    public void Cancel(){deadline=-1;Checking=false;generation++;}
    // Time and input values are sampled by the host before this state transition.
    internal bool Due(Options o,DateTime now,long ms,long idle){
        if(Pending){
            if(idle<ms-started || (!timetable && idle<o.Idle*60000L)){Restart();return false;}
            return ms>=deadline;
        }
        timetable=now.Hour*60+now.Minute==o.Schedule && usedDay!=now.Date;
        if(timetable)usedDay=now.Date;
        return timetable || (o.Idle>0 && Math.Min(idle,ms-earliest)>=o.Idle*60000L);
    }
    internal void Warn(long now){started=now;deadline=now+10000;}
    // Both checks (before warning and before entry) are read-only.
    internal static bool SkipPlayback(bool enabled,Func<bool> system,Func<bool> douyin){
        return enabled && (system() || douyin());
    }
    public void Tick(Options o,bool blocked,Action alert,Action run,Action<Action> post){
        if(blocked || AutoUntil>DateTime.UtcNow || (o.Schedule<0 && o.Idle==0)){Cancel();return;}
        if(Checking)return;
        var now=DateTime.Now;
        var ms=Elapsed.ElapsedMilliseconds;
        long idle=Native.IdleMs();
        if(!Due(o,now,ms,idle))return;
        if(Native.Front!="Default" || (o.SkipFull && Native.Fullscreen())){Restart();return;}
        long token=++generation;
        Checking=true;
        ThreadPool.QueueUserWorkItem(delegate{
            bool playing=SkipPlayback(o.SkipMedia,Media.Playing,DouyinLease.Playing);
            post(delegate{
                if(token!=generation)return;
                Checking=false;
                long elapsed=Elapsed.ElapsedMilliseconds;
                if(playing || Native.Front!="Default" || (o.SkipFull && Native.Fullscreen()) ||
                   Native.IdleMs()<elapsed-(Pending?started:ms)){Restart();return;}
                if(Pending){Restart();run();}
                else {Warn(elapsed);alert();}
            });
        });
    }
}
internal static class Diagnostics {
    public static string Inspect(Options o,IntPtr window,bool registered,bool ownedReturn=false){
        string yes=o.T("通过","OK"),no=o.T("冲突或不可用","Unavailable");
        string msg="Windows "+Environment.OSVersion.Version+"  ·  x64    "+Screen.AllScreens.Length+o.T(" 块屏幕"," display(s)");
        foreach(var s in Screen.AllScreens)msg+="\n"+s.DeviceName+"   "+s.Bounds.Width+" × "+s.Bounds.Height+(s.Primary?"  ★":"");
        bool ok=registered || Native.RegisterHotKey(window,120,o.EntryModifiers|0x4000,o.EntryKey);
        if(!registered && ok)Native.UnregisterHotKey(window,120);
        msg+="\n"+o.T("进入快捷键   ","Entry availability   ")+(ok?yes:no);
        bool ret=ownedReturn || Native.RegisterHotKey(window,121,0x4000|o.ReturnModifiers,o.ReturnKey);
        if(ret && !ownedReturn)Native.UnregisterHotKey(window,121);
        msg+="\n"+o.T("返回快捷键（当前桌面）   ","Return on current desktop   ")+(ret?yes:no);
        IntPtr desk=Native.CreateDesktop("dontouchmypc_test_"+Guid.NewGuid().ToString("N"),IntPtr.Zero,IntPtr.Zero,0,0x103,IntPtr.Zero);
        msg+="\n"+o.T("创建独立桌面   ","Desktop creation   ")+(desk!=IntPtr.Zero?yes:no);
        if(desk!=IntPtr.Zero)Native.CloseDesktop(desk);
        msg+="\n"+o.T("当前电源策略   ","Power policy   ")+(PowerLease.Want(o,0,Native.Power())?o.T("将请求保持唤醒","Request awake"):o.T("遵循系统","System plan"));
        return msg+"\n"+o.T("请用「全屏预览」检查遮挡效果、防睡眠和返回快捷键。","Check actual switch, coverage, power and return in a trial.");
    }
}
}
