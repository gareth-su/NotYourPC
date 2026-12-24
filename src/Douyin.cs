using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace dontouchmypc {
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioDevice {
    void Activate(ref Guid id,int ctx,IntPtr param,out ISessionManager manager);
}
[ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISessionManager {
    void GetAudioSessionControl();
    void GetSimpleAudioVolume();
    void GetSessionEnumerator(out ISessions sessions);
}
[ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISessions {
    void GetCount(out int count);
    void GetSession(int i,[MarshalAs(UnmanagedType.IUnknown)] out object session);
}
[ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioControl {
    void GetState(out int state);
    void GetDisplayName(); void SetDisplayName(); void GetIconPath(); void SetIconPath();
    void GetGroupingParam(); void SetGroupingParam(); void RegisterAudioSessionNotification(); void UnregisterAudioSessionNotification();
    void GetSessionIdentifier(); void GetSessionInstanceIdentifier();
    void GetProcessId(out int pid);
}
[ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPeak {
    void GetPeakValue(out float value);
}
internal static class DouyinAudio {
    public static object Find(int[] ids){
        IDevices devices=null;IDevice endpoint=null;ISessionManager manager=null;ISessions sessions=null;
        try{
            devices=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
            devices.GetDefaultAudioEndpoint(0,1,out endpoint);
            Guid iid=typeof(ISessionManager).GUID;
            ((IAudioDevice)endpoint).Activate(ref iid,23,IntPtr.Zero,out manager);
            manager.GetSessionEnumerator(out sessions);
            int count;sessions.GetCount(out count);
            for(int i=0;i<count;i++){
                object s;sessions.GetSession(i,out s);
                try{
                    int pid;((IAudioControl)s).GetProcessId(out pid);
                    if(ids.Contains(pid) && Active(s) && Audible(s)){var found=s;s=null;return found;}
                }finally{if(s!=null)Marshal.ReleaseComObject(s);}
            }
            return null;
        }finally{
            if(sessions!=null)Marshal.ReleaseComObject(sessions);
            if(manager!=null)Marshal.ReleaseComObject(manager);
            if(endpoint!=null)Marshal.ReleaseComObject(endpoint);
            if(devices!=null)Marshal.ReleaseComObject(devices);
        }
    }
    internal static bool Active(object s){int state;((IAudioControl)s).GetState(out state);return state==1;}
    internal static bool Audible(object s){float peak;((IPeak)s).GetPeakValue(out peak);return peak>0.0001f;}
}

// Douyin 8.8.1 exposes audio but no Windows transport session.
// Send only to the original player window. Never activate it or synthesize global input.
internal sealed class DouyinLease : IDisposable {
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    readonly Process player;
    readonly IntPtr window;
    readonly object stream;
    readonly PauseObservation observation=new PauseObservation();
    bool sent;
    DouyinLease(Process p,IntPtr w,object session){player=p;window=w;stream=session;}
    internal static bool AllowShortcut(Options o,bool shortcut,bool trial){
        return shortcut && !trial && o.Overlay && o.PauseMedia;
    }
    internal static IntPtr Foreground(){return GetForegroundWindow();}
    internal static bool Playing(){
        try{
            using(var lease=Open(Foreground()))return lease!=null && lease.Valid() && Foreground()==lease.window;
        }catch{return false;}
    }
    internal static DouyinLease Open(IntPtr expected){
        if(expected==IntPtr.Zero || expected!=Foreground())return null;
        var processes=Process.GetProcessesByName("douyin");
        Process keep=null;
        try{
            var windows=processes.Where(p=>p.MainWindowHandle!=IntPtr.Zero).ToArray();
            if(windows.Length!=1 || windows[0].MainWindowHandle!=expected)return null;
            var main=windows[0];var file=main.MainModule;
            if(file.FileVersionInfo.ProductName!="douyin" || file.FileVersionInfo.CompanyName!="Beijing Microlive Vision Technology Co., Ltd.")return null;
            var ids=processes.Where(p=>p.MainModule.FileName==file.FileName).Select(p=>p.Id).ToArray();
            var audio=DouyinAudio.Find(ids);
            if(audio==null)return null;
            keep=main;
            return new DouyinLease(main,main.MainWindowHandle,audio);
        }finally{foreach(var p in processes)if(p!=keep)p.Dispose();}
    }
    bool Valid(){
        int id;
        return !player.HasExited && GetWindowThreadProcessId(window,out id)!=0 && id==player.Id &&
            IsWindowVisible(window) && IsWindowEnabled(window) && GetWindow(window,4)==IntPtr.Zero;
    }
    internal static bool Eligible(bool valid,bool active,bool first,bool second){
        return valid && active && first && second;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Gui {public int size,flags;public IntPtr active,focus,capture,menu,move,caret;public System.Drawing.Rectangle rect;}
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint tid,ref Gui info);
    [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder s,int n);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    IntPtr target;
    bool Focused(out IntPtr h){
        h=IntPtr.Zero;
        if(!Valid())return false;
        int id;
        var gui=new Gui{size=Marshal.SizeOf(typeof(Gui))};
        uint tid=GetWindowThreadProcessId(window,out id);
        if(tid==0 || !GetGUIThreadInfo(tid,ref gui) || gui.flags!=0 || gui.caret!=IntPtr.Zero)return false;
        h=gui.focus;
        var cls=new System.Text.StringBuilder(128);
        GetClassName(h,cls,128);
        if(GetForegroundWindow()!=window || gui.active!=window || (h!=window && cls.ToString()!="Chrome_RenderWidgetHostHWND"))return false;
        if(h==IntPtr.Zero || (h!=window && !IsChild(window,h)) || GetWindowThreadProcessId(h,out id)==0 || id!=player.Id)return false;
        return target==IntPtr.Zero || h==target;
    }
    bool Toggle(){
        IntPtr h;
        if(!Focused(out h))return false;
        target=h;
        return Native.PostMessage(h,0x100,(IntPtr)32,(IntPtr)0x390001) &&
            Native.PostMessage(h,0x101,(IntPtr)32,(IntPtr)unchecked((int)0xc0390001));
    }
    internal bool Pause(){
        bool first=DouyinAudio.Audible(stream);
        System.Threading.Thread.Sleep(85);
        if(!Eligible(Valid(),DouyinAudio.Active(stream),first,DouyinAudio.Audible(stream)))return false;
        sent=Toggle();return sent;
    }
    internal void Observe(){
        if(!sent || observation.Released)return;
        try{
            IntPtr h;
            observation.Sample(Focused(out h),DouyinAudio.Audible(stream));
        }catch{observation.Sample(false,false);}
    }
    internal string Finish(Options o){
        if(!sent)return o.T(" · 未暂停媒体"," · No media paused");
        Observe();
        if(!observation.Confirmed)return o.T(" · 未确认抖音暂停"," · Douyin pause unconfirmed");
        var result=o.T(" · 抖音声音已停"," · Douyin audio stopped");
        if(!o.ResumeMedia)return result;
        if(!observation.Released && DouyinAudio.Active(stream) && !DouyinAudio.Audible(stream) && Toggle()){
            for(int i=0;i<8;i++){
                System.Threading.Thread.Sleep(70);
                if(DouyinAudio.Audible(stream))return result+o.T(" · 已续播"," · Resumed");
            }
        }
        return result+o.T(" · 未确认续播"," · Resume unconfirmed");
    }
    public void Dispose(){Marshal.ReleaseComObject(stream);player.Dispose();}
}
internal sealed class PauseObservation {
    int quiet,samples;
    internal bool Confirmed {get;private set;}
    internal bool Released {get;private set;}
    internal void Sample(bool focused,bool audible){
        if(Released)return;
        if(!focused){Released=true;return;}
        samples++;
        if(audible){
            if(Confirmed || samples>=5)Released=true;
            quiet=0;
        }else if(++quiet>=3)Confirmed=true;
    }
}
}
