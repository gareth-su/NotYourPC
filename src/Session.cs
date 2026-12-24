using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace dontouchmypc {
// A failed synchronous restore transfers only native handles to the tray.
internal sealed class RecoveryPending {
    readonly string guard;
    readonly IntPtr home,desk,child;
    readonly Stopwatch timer=Stopwatch.StartNew();
    internal RecoveryPending(string name,IntPtr original,IntPtr desktop,IntPtr process){
        guard=name;home=original;desk=desktop;child=process;
    }
    internal static bool Attempt(string name,Func<string> front,Func<bool> switchHome){
        string active=front();
        return active=="Default" || (active==name && switchHome() && front()=="Default");
    }
    internal bool TryFinish(){
        if(timer.ElapsedMilliseconds<2000)return false;
        timer.Restart();
        if(!Attempt(guard,()=>Native.Front,()=>Native.SwitchDesktop(home)))return false;
        Native.CloseDesktop(desk);Native.CloseDesktop(home);
        System.Threading.ThreadPool.QueueUserWorkItem(delegate{Session.CloseCover(child);});
        return true;
    }
}
internal struct SessionTime {
    internal readonly DateTime Ended;
    internal readonly long Duration;
    internal SessionTime(DateTime ended,long duration){Ended=ended;Duration=duration;}
    internal string Range(DateTime start){
        string format=Ended.Date==start.Date?"HH:mm:ss":"yyyy-MM-dd HH:mm:ss";
        return start.ToString(format)+" → "+Ended.ToString(format);
    }
}
internal enum SessionEnd { Running, Returned, TrialExpired, CoverExited, HeartbeatLost, UnexpectedDesktop, Delayed, Error }
internal static class SessionState {
    internal static bool Success(SessionEnd end){return end==SessionEnd.Returned || end==SessionEnd.TrialExpired;}
    internal static SessionEnd Sample(bool requested,bool deadline,bool childExited,bool stalled,bool unexpected){
        if(requested)return deadline?SessionEnd.TrialExpired:SessionEnd.Returned;
        if(childExited)return SessionEnd.CoverExited;
        if(stalled)return SessionEnd.HeartbeatLost;
        if(unexpected)return SessionEnd.UnexpectedDesktop;
        return deadline?SessionEnd.TrialExpired:SessionEnd.Running;
    }
    internal static string FinalReason(ref SessionEnd end,Options o,bool emergency,bool delayed){
        if(!delayed)return Reason(end,o,emergency);
        string delay=o.T("返回延迟，本次不计为成功。","Delayed return. Session not counted as successful.");
        if(Success(end)){end=SessionEnd.Delayed;return delay;}
        return Reason(end,o,emergency)+" · "+delay;
    }
    internal static string Reason(SessionEnd end,Options o,bool emergency){
        switch(end){
            case SessionEnd.CoverExited:return o.T("保护异常中断，窗口已退出","Protection interrupted. Cover exited");
            case SessionEnd.HeartbeatLost:return o.T("保护异常中断，窗口无响应","Protection interrupted. Cover unresponsive");
            case SessionEnd.UnexpectedDesktop:return o.T("保护异常中断，意外返回工作桌面","Protection interrupted. Unexpected desktop return");
            case SessionEnd.TrialExpired:return o.T("预览结束","Preview complete");
            case SessionEnd.Returned:return emergency?o.T("应急返回","Emergency exit"):o.T("保护结束","Returned");
            default:return o.T("保护失败","Protection failed");
        }
    }
}
// Run on one worker thread for the lifetime of the execution state request.
internal static class Session {
    internal static void CloseCover(IntPtr child){
        // Only close the disposable process holding the original creation handle.
        if(child==IntPtr.Zero)return;
        if(Native.WaitForSingleObject(child,2500)==258){
            Native.TerminateProcess(child,8);Native.WaitForSingleObject(child,1500);
        }
        Native.CloseHandle(child);
    }
    internal static bool Exited(Process task){return task!=null && task.HasExited;}
    internal static void WaitForCover(Options o,MemoryMappedViewAccessor m,Func<bool> stillWaiting){
        // Always sample the final status after the wait. A fast failure may write
        // its reason and exit before the host gets another polling interval.
        bool live=true;
        while(true){
            int ready=m.ReadInt32(Wire.Ready);
            if(ready==-4)throw new Exception(o.T("无法确认截图能否跳过遮罩，保护未启动。请改用独立桌面。","Cannot confirm capture exclusion. Protection did not start. Check compatibility or use the isolated desktop."));
            if(ready==-3)throw new Exception(o.T("未能确认遮罩不透明度，保护未启动。请改用独立桌面。","Cannot verify overlay opacity. Protection did not start. Try the isolated desktop."));
            if(!live || ready<0)throw new Exception(o.T("保护画面或返回键未就绪。请检查图片、截图设置和快捷键。","Cannot prepare cover. Check image, capture and shortcut."));
            if(ready==1)return;
            live=stillWaiting();
        }
    }
    public static string Run(Options o,bool trial,out int verified,out SessionTime timing,out SessionEnd end,out RecoveryPending pending,Process task=null,IntPtr playerWindow=default(IntPtr)) {
        verified=0;timing=new SessionTime();end=SessionEnd.Error;pending=null;
        o.Validate();
        string home=Native.Current;
        if(!String.Equals(home,"Default",StringComparison.OrdinalIgnoreCase)||Native.Front!=home)
            throw new Exception(o.T("请在 Windows 默认桌面重试。","Use the default Windows desktop."));
        string name="dontouchmypc_"+Guid.NewGuid().ToString("N");
        IntPtr original=IntPtr.Zero,desk=IntPtr.Zero,child=IntPtr.Zero;
        bool active=false;
        var power=new PowerLease();
        var sound=new AudioLease(o,playerWindow);
        var start=DateTime.Now;
        string battery=Native.Power().Text;
        var watch=Stopwatch.StartNew();
        using(var map=MemoryMappedFile.CreateNew(name,Wire.Size))
        using(var m=map.CreateViewAccessor()){
            try {
                if(!o.Overlay){
                    original=Native.OpenDesktop(home,0,false,0x101);
                    if(original==IntPtr.Zero)throw new Win32Exception();
                    desk=Native.CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x1ff,IntPtr.Zero);
                    if(desk==IntPtr.Zero)throw new Win32Exception();
                }
                Wire.Send(m,o,trial);
                string exe=Application.ExecutablePath;
                var s=new Native.Startup{desktop=o.Overlay?home:name};s.cb=Marshal.SizeOf(s);
                Native.PI pi;
                if(!Native.CreateProcess(exe,new StringBuilder("\""+exe+"\" --cover "+name+" "+Process.GetCurrentProcess().Id),IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,Path.GetDirectoryName(exe),ref s,out pi))
                    throw new Win32Exception();
                child=pi.process;Native.CloseHandle(pi.thread);
                WaitForCover(o,m,()=>Native.WaitForSingleObject(child,30)==258 && watch.ElapsedMilliseconds<=15000);
                if(Exited(task))o.Awake=false;
                power.Update(o,0);
                if(Native.WaitForSingleObject(child,0)!=258 || Native.Front!=home || (!o.Overlay && !Native.SwitchDesktop(desk)))
                    throw new Exception(o.T("桌面已变化，已取消。","Desktop changed. Cancelled."));
                active=true;watch.Restart();start=DateTime.Now;m.Write(Wire.Active,1);
                sound.Apply();
                int beat=0;long lastBeat=watch.ElapsedMilliseconds,refresh=0,nextAudio=0;
                while(true){
                    bool childExited=Native.WaitForSingleObject(child,80)!=258;
                    long ms=watch.ElapsedMilliseconds;
                    int b=m.ReadInt32(Wire.Beat);
                    string front=Native.Front;
                    if(b!=beat || front=="" || front.Equals("Winlogon",StringComparison.OrdinalIgnoreCase)){
                        lastBeat=ms;beat=b;
                    }
                    bool requested=m.ReadInt32(Wire.Return)==1;
                    end=SessionState.Sample(requested,trial && (ms>=15000 || m.ReadInt32(Wire.Reason)==2),
                        childExited,ms-lastBeat>8000,!o.Overlay && ms>600 && front==home);
                    if(end!=SessionEnd.Running)break;
                    if(ms>=nextAudio){sound.Observe();nextAudio=ms+250;}
                    if(ms>=refresh){
                        if(Exited(task))o.Awake=false;
                        power.Update(o,ms);refresh=ms+1200;
                    }
                }
                watch.Stop();
                timing=new SessionTime(DateTime.Now,watch.ElapsedMilliseconds);
            } finally {
                try {
                    power.Dispose();
                    if(active && !o.Overlay && !Native.Restore(original,name)){
                        m.Write(Wire.Recover,1);
                        pending=new RecoveryPending(name,original,desk,child);
                        original=desk=child=IntPtr.Zero;
                    }
                }finally{
                    bool recover=m.ReadInt32(Wire.Recover)!=0;
                    if(!recover)m.Write(Wire.Stop,1);
                    CloseCover(child);
                    if(desk!=IntPtr.Zero)Native.CloseDesktop(desk);
                    if(original!=IntPtr.Zero)Native.CloseDesktop(original);
                    sound.Dispose();
                }
            }
            string reason=SessionState.FinalReason(ref end,o,m.ReadInt32(Wire.Reason)==1,pending!=null);
            if(end==SessionEnd.Returned)verified=m.ReadBoolean(Wire.PinVerified)?1:m.ReadBoolean(Wire.RecoveryVerified)?2:0;
            string result=reason+"   "+Activity.Length(timing.Duration)+"     "+timing.Range(start);
            result+="\n"+o.T("电量 ","Battery ")+battery+" → "+Native.Power().Text+"    "+
                (power.Failed?o.T("请检查电源请求","Check power"):power.Ever?o.T("已恢复系统睡眠设置","Power request released"):o.T("遵循系统电源计划","System power plan"))+sound.Result;
            if(trial && SessionState.Success(end))result+=o.T("\n保护画面就绪 · ","\nCover ready · ")+(o.Overlay?o.T("遮罩","Overlay"):o.T("桌面切换成功","Desktop switch OK"))+
                (m.ReadBoolean(Wire.Bounds)?o.T(" · 屏幕边界匹配"," · Bounds OK"):"")+
                (verified==1?o.T(" · 返回密码已验证"," · PIN verified"):verified==2?o.T(" · 恢复码已验证"," · Recovery verified"):o.Pin!=""?o.T(" · 返回密码尚未验证"," · PIN untested"):"");
            int events=m.ReadInt32(Wire.PowerEvents);
            if(events!=0)result+=o.T("\n睡眠与唤醒事件 ","\nSuspend/resume events ")+events;
            if(Exited(task))result+=o.T("\n关联任务已结束，不再阻止睡眠","\nTask exited, power request stopped");
            if(o.Count) {
                long t=m.ReadInt64(Wire.Last);int count=m.ReadInt32(Wire.Count);
                result+="\n"+o.T("输入活动 ","Input episodes ")+count+(t>0?o.T("   最后 ","   Last ")+new DateTime(t).ToString("HH:mm:ss"):"");
                if(count>0){
                    result+=o.T("\n最近活动  ","\nRecent  ");
                    for(int i=Math.Max(0,count-8);i<count;i++)
                        result+=new DateTime(m.ReadInt64(Wire.Events+(i%8)*8)).ToString("HH:mm:ss")+"  ";
                }
            }
            if(m.ReadInt32(Wire.Attempts)>0)result+=o.T("\n密码错误次数 ","\nPIN errors ")+m.ReadInt32(Wire.Attempts);
            if(m.ReadInt32(Wire.Warning)!=0)result+=o.T("\n部分画面未能显示，请检查图片和息屏设置。","\nCheck display settings.");
            return result;
        }
    }
}
}
