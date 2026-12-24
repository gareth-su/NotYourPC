using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading.Tasks;

namespace dontouchmypc {
// Keep the original endpoint, never touch the user's volume slider.
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevices {
    void EnumAudioEndpoints(int flow,int mask,out IntPtr unused);
    void GetDefaultAudioEndpoint(int flow,int role,out IDevice dev);
}
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevice {
    void Activate(ref Guid id,int ctx,IntPtr param,[MarshalAs(UnmanagedType.Interface)]out IEndpoint volume);
}
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IEndpoint {
    void RegisterControlChangeNotify(IntPtr callback);
    void UnregisterControlChangeNotify(IntPtr callback);
    void GetChannelCount(out int count);
    void SetMasterVolumeLevel(float value,IntPtr ev);
    void SetMasterVolumeLevelScalar(float value,IntPtr ev);
    void GetMasterVolumeLevel(out float value);
    void GetMasterVolumeLevelScalar(out float value);
    void SetChannelVolumeLevel(int i,float value,IntPtr ev);
    void SetChannelVolumeLevelScalar(int i,float value,IntPtr ev);
    void GetChannelVolumeLevel(int i,out float value);
    void GetChannelVolumeLevelScalar(int i,out float value);
    void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,IntPtr ev);
    void GetMute([MarshalAs(UnmanagedType.Bool)]out bool mute);
}
internal static class Media {
    // Resolve WinRT at runtime. Stay usable on Windows editions without the media component.
    internal static Type Manager {get{return Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media, ContentType=WindowsRuntime",true);}}
    internal static MethodInfo Converter(Type operation){
        var item=operation.GetGenericArguments()[0];
        return typeof(System.WindowsRuntimeSystemExtensions).GetMethods()
            .Where(x=>x.Name=="AsTask" && x.IsGenericMethodDefinition && x.GetGenericArguments().Length==1 && x.GetParameters().Length==1)
            .Select(x=>x.MakeGenericMethod(item)).First(x=>x.GetParameters()[0].ParameterType==operation);
    }
    static object WaitFor(Type type,object target,string name){
        MethodInfo method=type.GetMethod(name,Type.EmptyTypes);
        var convert=Converter(method.ReturnType);
        object op=method.Invoke(target,null);
        var task=(Task)convert.Invoke(null,new object[]{op});
        if(!task.Wait(1800)){
            var info=op.GetType().GetInterface("Windows.Foundation.IAsyncInfo");
            if(info!=null)info.GetMethod("Cancel").Invoke(op,null);
            throw new TimeoutException();
        }
        return task.GetType().GetProperty("Result").GetValue(task,null);
    }
    public static object Current(){
        object manager=WaitFor(Manager,null,"RequestAsync");
        return manager.GetType().GetMethod("GetCurrentSession").Invoke(manager,null);
    }
    public static string Status(object session){
        if(session==null)return "";
        object info=session.GetType().GetMethod("GetPlaybackInfo").Invoke(session,null);
        return info.GetType().GetProperty("PlaybackStatus").GetValue(info,null).ToString();
    }
    public static bool Control(object session,string method){return (bool)WaitFor(session.GetType(),session,method);}
    public static bool Playing(){try{return Status(Current())=="Playing";}catch{return false;}}
}
[ComVisible(true),Guid("657804FA-D6AD-4496-8A60-352752AF4F89"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IVolumeEvents {
    [PreserveSig] int OnNotify(IntPtr info);
}
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public sealed class VolumeEvents:IVolumeEvents {
    internal volatile bool Released;
    public int OnNotify(IntPtr info){
        // AUDIO_VOLUME_NOTIFICATION_DATA starts with the event GUID and a BOOL.
        if(info==IntPtr.Zero || Marshal.ReadInt32(info,16)==0)Released=true;
        return 0;
    }
}
internal sealed class PlaybackWatch {
    internal volatile bool Released;
    object token,player;
    Delegate callback;
    public void Observe(object sender,object args){
        try{if(Media.Status(sender)!="Paused")Released=true;}catch{Released=true;}
    }
    public void Attach(object session){
        var add=session.GetType().GetMethod("add_PlaybackInfoChanged");
        callback=Delegate.CreateDelegate(add.GetParameters()[0].ParameterType,this,GetType().GetMethod("Observe"));
        player=session;
        token=add.Invoke(session,new object[]{callback});
    }
    public void Detach(){
        if(token!=null)try{player.GetType().GetMethod("remove_PlaybackInfoChanged").Invoke(player,new[]{token});}catch{}
        callback=null;token=null;player=null;
    }
}
internal sealed class AudioLease:IDisposable {
    readonly VolumeEvents muteWatch=new VolumeEvents();
    readonly PlaybackWatch playWatch=new PlaybackWatch();
    IntPtr observer;
    bool subscribed;
    public void Observe(){
        if(changed && !muteWatch.Released)try{
            bool muted;volume.GetMute(out muted);if(!muted)muteWatch.Released=true;
        }catch{muteWatch.Released=true;}
        if(douyin!=null)douyin.Observe();
        if(paused!=null && o.ResumeMedia && !playWatch.Released)playWatch.Observe(paused,null);
    }
    IEndpoint volume;bool changed;
    DouyinLease douyin;
    object paused;
    readonly Options o;
    public string Result="";
    readonly IntPtr playerWindow;
    public AudioLease(Options options,IntPtr playerWindow){o=options;this.playerWindow=playerWindow;}
    public void Apply(){
        if(o.Mute){
            IDevices devices=null;IDevice endpoint=null;
            try {
                devices=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
                devices.GetDefaultAudioEndpoint(0,1,out endpoint);
                Guid iid=typeof(IEndpoint).GUID;
                endpoint.Activate(ref iid,23,IntPtr.Zero,out volume);
                bool was;volume.GetMute(out was);
                if(!was){
                    observer=Marshal.GetComInterfaceForObject(muteWatch,typeof(IVolumeEvents));
                    volume.RegisterControlChangeNotify(observer);subscribed=true;
                    volume.SetMute(true,IntPtr.Zero);changed=true;
                }
                Result+=o.T(" · 静音"," · Muted");
            }catch{Result+=o.T(" · 静音失败"," · Mute failed");}
            finally{if(endpoint!=null)Marshal.ReleaseComObject(endpoint);if(devices!=null)Marshal.ReleaseComObject(devices);}
        }
        if(o.PauseMedia)try {
            var s=Media.Current();
            if(Media.Status(s)=="Playing" && Media.Control(s,"TryPauseAsync")){
                paused=s;Result+=o.T(" · 已暂停"," · Paused");
                if(o.ResumeMedia)try{playWatch.Attach(s);}catch{playWatch.Released=true;}
            }else if(s==null && playerWindow!=IntPtr.Zero && (douyin=DouyinLease.Open(playerWindow))!=null){
                douyin.Pause();
            }else Result+=o.T(" · 未暂停媒体"," · No media paused");
        }catch{Result+=o.T(" · 媒体不可用"," · Media unavailable");}
    }
    public void Dispose(){
        if(subscribed)try{volume.UnregisterControlChangeNotify(observer);}catch{muteWatch.Released=true;}
        if(observer!=IntPtr.Zero)Marshal.Release(observer);
        playWatch.Detach();
        if(douyin!=null)try{using(douyin)Result+=douyin.Finish(o);}
        catch{Result+=o.T(" · 请检查抖音"," · Check Douyin");}
        if(changed && muteWatch.Released)Result+=o.T(" · 静音状态交由用户管理"," · Check manual mute");
        if(changed && !muteWatch.Released)try{bool muted;volume.GetMute(out muted);if(muted)volume.SetMute(false,IntPtr.Zero);}catch{Result+=o.T(" · 请检查静音"," · Check mute state");}
        if(volume!=null)Marshal.ReleaseComObject(volume);
        if(paused!=null && o.ResumeMedia)try{
            // Never play an arbitrary app that later became the current player.
            if(!playWatch.Released && Media.Status(paused)=="Paused" && Media.Control(paused,"TryPlayAsync"))
                Result+=o.T(" · 已续播"," · Resumed");
            else Result+=o.T(" · 未续播"," · Not resumed");
        }catch{Result+=o.T(" · 续播失败"," · Could not resume");}
    }
}
}
