using System;
using System.Linq;
using System.IO;
using System.Xml.Serialization;
using System.Runtime.InteropServices;
using System.Text;
using System.Diagnostics;
using System.ComponentModel;
using System.Threading;
using System.IO.MemoryMappedFiles;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace NotYourPC {
public class Options {
    public bool AutoUpdate,PreviewUpdates;
    public int Mode=0, Delay=10, StartKey=76, Modifiers=3, EndKey=121;
    // Older versions followed only the function key, never the return gesture.
    public bool? FollowReturn;
    public int EnterStyle=-1, EnterKey=121, ReturnLetter=76, ReturnMods=3;
    public string PresetName="";
    public string OverlayImage="",PhotoSlides="";
    public bool CyclePhotos;
    public int PhotoSeconds=30;
    public bool PhotoCycle {get{return PictureCover && CyclePhotos && PhotoSlides!="";}}
    public int FrameAt(long ms){
        if(PictureCover)return PhotoCycle?(int)(ms/1000/PhotoSeconds):0;
        return !MessageOnly && Mode!=1 && Slides.Contains("|")?(int)(ms/1000/SlideSeconds):0;
    }
    public bool UseOverlayImage,OverlayClock,FitOverlayImage;
    // Keep the original XML field names for older settings and saved scenes.
    // Older builds ignored the image flag while isolated. Respect that on first load.
    bool sharedCover;
    public bool SharedCover {get{return true;} set{sharedCover=value;}}
    public bool MessageOnly;
    public int ClockFont;
    // Opaque RGB only. -1 preserves the original palette of existing profiles.
    public int SolidRgb,TextRgb=-1;
    public bool PictureCover {get{return UseOverlayImage && !String.IsNullOrEmpty(OverlayImage);}}
    public int DisplayStyle {get{return UseOverlayImage?3:MessageOnly?4:Mode;}}
    public string DisplayImage {get{return PictureCover?OverlayImage:MessageOnly || Mode==1?"":Background;}}
    bool LegacyDouble {get{return FollowReturn ?? (Modifiers==3 && StartKey==76);}}
    public bool Linked {get{return EnterStyle<0?LegacyDouble && ExitStyle==0:FollowReturn!=false;}}
    public void UpgradeKeys(){
        if(EnterStyle>=0)return;
        bool link=Linked;
        EnterStyle=LegacyDouble?0:3;
        EnterKey=EndKey;
        FollowReturn=link;
    }
    // Styles 0/1 are unmodified function keys, 2/3 are registered chords.
    public int EntryKind {get{return Linked?ExitStyle:EnterStyle<0?(LegacyDouble?0:3):EnterStyle;}}
    public int ReturnKey {get{return ExitStyle==3?ReturnLetter:EndKey;}}
    public int ReturnModifiers {get{return ExitStyle==3?ReturnMods:ExitStyle==2?6:0;}}
    public int EntryKey {get{return Linked?ReturnKey:EntryKind==3?StartKey:EnterStyle<0?EndKey:EnterKey;}}
    public int EntryModifiers {get{return Linked?ReturnModifiers:EntryKind==3?Modifiers:EntryKind==2?6:0;}}
    public bool PollEntry {get{return EntryKind<2;}}
    public bool SameChord(Options other){
        return !PollEntry && EntryKey==other.ReturnKey && EntryModifiers==other.ReturnModifiers;
    }
    public bool Awake=true, Duration=true, Symbol=false, Count=true;
    public bool Overlay, Capture, Mute, PauseMedia, ResumeMedia, AcOnly, Twelve, SkipFull=true, SkipMedia=true, History, Diagnostics, English;
    public int Schedule=-1, BatteryMinutes, Retention=7;
    public bool Ambient, ClickThrough;
    public int Position, Opacity=100, SlideSeconds=30, ScreenRulesVersion=1;
    public string Slides="", Rules="", Recovery="";
    public int Idle, KeepMinutes, MonitorSeconds, BatteryFloor=15, Bright=85, Zoom=100, Theme, Palette, DateStyle, ExitStyle;
    public string Note="", Background="", OpenScreens="", ClockScreens="primary", Pin="";
    // Keep the whole profile together, including presets, history and recovery backups.
    internal static string ProfilePath(string root){
        var current=Path.Combine(root,"NotYourPC");
        var previous=Path.Combine(root,"dontouchmypc");
        var dir=!Directory.Exists(current) && Directory.Exists(previous)?previous:current;
        return Path.Combine(dir,"options.xml");
    }
#if TEST
    public static readonly string FileName=Path.GetFullPath("bin/testhome/options.xml");
#else
    public static readonly string FileName=ProfilePath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
#endif
    public void Validate(){
        if(Position<0||Position>2||Opacity<35||Opacity>100||SlideSeconds<10||SlideSeconds>600 ||
            Slides==null||Slides.Length>12000||Rules==null||Rules.Length>4096||Recovery==null||
            (Recovery!="" && !PinGate.Valid(Recovery)) || ((Pin=="")!=(Recovery=="")))throw new InvalidDataException("Invalid appearance or recovery settings");
        if(Slides!="")foreach(string file in Slides.Split('|'))if(!LocalImage(file))throw new InvalidDataException("Invalid slideshow");
        if(Schedule< -1 || Schedule>=1440 || BatteryMinutes<0 || BatteryMinutes>1440 || Retention<1 || Retention>365 || Idle<0 || Idle>720 || KeepMinutes<0 || KeepMinutes>1440 || MonitorSeconds<0 || MonitorSeconds>3600 ||
            BatteryFloor<0 || BatteryFloor>100 || Bright<10 || Bright>100 || Zoom<60 || Zoom>135 ||
            EnterStyle< -1 || EnterStyle>3 || ExitStyle<0 || ExitStyle>3 || Theme<0 || Theme>8 || Palette<0 || Palette>3 || DateStyle<0 || DateStyle>2 ||
            PresetName==null || PresetName.Length>24 || System.Text.RegularExpressions.Regex.IsMatch(PresetName,@"[\p{Cc}\p{Zl}\p{Zp}\u202a-\u202e\u2066-\u2069]") ||
            Note==null || Note.Length>60 || Background==null || Background.Length>512 || ClockScreens==null || ClockScreens.Length>512 ||
            OpenScreens==null || OpenScreens.Length>512 || Pin==null || (Pin!="" && !PinGate.Valid(Pin)))throw new InvalidDataException("配置超出有效范围 / Invalid settings");
        if(Background!="" && !LocalImage(Background))throw new InvalidDataException("仅允许本地 JPG 或 PNG / Local JPG or PNG only");
        if(UseOverlayImage && OverlayImage=="")throw new InvalidDataException(T("请先选择保护图片。","Choose a cover image first."));
        if(PhotoSlides==null || PhotoSlides.Length>10000 || PhotoSeconds<5 || PhotoSeconds>600)
            throw new InvalidDataException(T("请重新设置图片轮播。","Check slideshow settings."));
        if(PhotoSlides!=""){
            var more=PhotoSlides.Split('|');
            if(String.IsNullOrEmpty(OverlayImage) || more.Length>=20 || more.Any(file=>file.Length>512 || !LocalImage(file)))
                throw new InvalidDataException(T("请重新选择轮播图片。","Choose the slideshow images again."));
        }
        if(OverlayImage==null || OverlayImage.Length>512 || (OverlayImage!="" && !LocalImage(OverlayImage)))throw new InvalidDataException(T("请重新选择本机的 JPG 或 PNG 图片。","Choose a local JPG or PNG."));
        if(Overlay && Pin!="")throw new InvalidDataException("PIN 仅限独立桌面 / PIN requires isolated desktop");
        if(SolidRgb<0 || SolidRgb>0xffffff || TextRgb< -1 || TextRgb>0xffffff)throw new InvalidDataException("Invalid cover color");
        if(ClockFont<0 || ClockFont>2 || Mode<0 || Mode>2 || Array.IndexOf(new int[]{5,10,15,30,60},Delay)<0 ||
            StartKey<65 || StartKey>90 || (Modifiers!=3 && Modifiers!=6 && Modifiers!=5) ||
            ReturnLetter<65 || ReturnLetter>90 || (ReturnMods!=3 && ReturnMods!=6 && ReturnMods!=5) ||
            EnterKey<113 || EnterKey>122 || EndKey<113 || EndKey>122) throw new InvalidDataException("设置无效，请重新保存。");
    }
    public static bool LocalImage(string path){
        return System.Text.RegularExpressions.Regex.IsMatch(path,@"^[a-zA-Z]:\\[^:]+[.](png|jpe?g)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            && new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Fixed;
    }
    public Options Copy(){return (Options)MemberwiseClone();}
    public string T(string zh,string en){return English?en:zh;}
    public static Options Decode(Stream stream){
        var settings=new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=131072};
        using(var reader=System.Xml.XmlReader.Create(stream,settings)){
            var value=(Options)new XmlSerializer(typeof(Options)).Deserialize(reader);
            if(!value.sharedCover && !value.Overlay)value.UseOverlayImage=false;
            value.Validate();value.UpgradeKeys();return value;
        }
    }
    public static Options Load(string path) {
        if(!File.Exists(path))return new Options();
        using(var f=File.OpenRead(path))return Decode(f);
    }
    public void Save(string path) {
        Validate();Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp=path+"."+Guid.NewGuid().ToString("N");
        try {using(var f=File.Create(tmp))new XmlSerializer(typeof(Options)).Serialize(f,this);
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}
        finally{if(File.Exists(tmp)) File.Delete(tmp);}
    }
    string Gesture(int style,int key,int mods){
        if(style==3)return (mods==3?"Ctrl + Alt":mods==6?"Ctrl + Shift":"Alt + Shift")+" + "+(char)key;
        string f="F"+(key-111);
        if(style==1)return T("长按 ","Hold ")+f+T(" 2 秒"," for 2 s");
        return (style==2?"Ctrl + Shift + ":T("双击 ","Double-tap "))+f;
    }
    public string Entry {get{return Gesture(EntryKind,EntryKey,EntryModifiers);}}
    public string Leave {get{return Gesture(ExitStyle,ReturnKey,ReturnModifiers);}}
}
internal sealed class HoldGesture {
    long since=-1;
    bool armed;
    internal long Since {get{return since;}}
    internal bool Sample(long ms,bool down,int delay){
        if(!down){armed=true;since=-1;return false;}
        if(!armed)return false;
        if(since<0)since=ms;
        if(ms-since<delay)return false;
        armed=false;return true;
    }
}
internal sealed class DoubleTap {
    uint first;
    bool waiting;
    public void Reset(){waiting=false;}
    public bool Press(uint ms) {
        uint elapsed=unchecked(ms-first);
        if(waiting && elapsed>0 && elapsed<=600){waiting=false;return true;}
        first=ms; waiting=true;return false;
    }
}
// Observe only the selected function key. Leave F10 available to the active application.
internal sealed class EntryGesture {
    readonly DoubleTap tap=new DoubleTap();
    bool wasDown=true,armed;uint since;
    public void Reset(){tap.Reset();wasDown=true;armed=false;}
    public bool Hold(uint now,bool down,bool modified){
        if(!down){armed=true;wasDown=false;return false;}
        if(modified)armed=false;
        if(!armed)return false;
        if(!wasDown){since=now;wasDown=true;}
        if(unchecked(now-since)<2000)return false;
        armed=false;return true;
    }
    public bool Sample(uint now,bool down,bool modified) {
        bool edge=down && !wasDown;
        wasDown=down;
        if(edge)since=now;
        if(modified || (down && unchecked(now-since)>450)){tap.Reset();return false;}
        return edge && tap.Press(now);
    }
    static bool Held(int vk){return (Native.GetAsyncKeyState(vk)&0x8000)!=0;}
    public bool Poll(Options o) {
        bool down=Held(o.EntryKey);
        bool modified=down && (Held(0x10)||Held(0x11)||Held(0x12)||Held(0x5b)||Held(0x5c));
        uint now=unchecked((uint)Environment.TickCount);
        return o.EntryKind==1?Hold(now,down,modified):Sample(now,down,modified);
    }
}
// Delay only aggregate samples so the return gesture is not part of the report.
internal sealed class ActivityReport {
    struct Sample {public long At;public DateTime Time;}
    readonly System.Collections.Generic.Queue<Sample> pending=new System.Collections.Generic.Queue<Sample>();
    readonly Activity committed=new Activity();
    public int Count {get{return committed.Episodes;}}
    public long LastTicks {get{return committed.Time.Ticks;}}
    public void Add(long at,DateTime time){
        if(at>=2000)pending.Enqueue(new Sample{At=at,Time=time});
    }
    public void DiscardFrom(long start){
        int n=pending.Count;
        while(n-->0){
            var sample=pending.Dequeue();
            if(sample.At<start)pending.Enqueue(sample);
        }
    }
    public bool Commit(long now,long holdSince=-1){
        bool changed=false;
        while(pending.Count>0 && now-pending.Peek().At>=1000){
            if(holdSince>=0 && pending.Peek().At>=holdSince)break;
            var s=pending.Dequeue();committed.Seen(s.At,s.Time,true);changed=true;
        }
        return changed;
    }
}
internal sealed class Activity {
    public int Episodes;
    public long Last;
    public DateTime Time;
    public void Seen(long ms,DateTime now,bool record) {
        if(ms>=2000 && record) {
            if(Episodes==0 || ms-Last>=5000) Episodes++;
            Time=now;
        }
        Last=ms;
    }
    public double Light(Options o,long ms) {
        if(o.PictureCover || o.MessageOnly)return 1;
        if(o.Mode==1)return o.SolidRgb==0 && !ScreenPlan.HasTextRule(o)?0:1;
        if(o.Mode==2)return 1;
        return Math.Max(0,Math.Min(1,1-(ms-Last-o.Delay*1000)/650d));
    }
    public static string Length(long ms) {
        var t=TimeSpan.FromMilliseconds(Math.Max(0,ms));
        return String.Format("{0:00}:{1:00}:{2:00}",(long)t.TotalHours,t.Minutes,t.Seconds);
    }
}

internal static partial class Native {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    internal struct Startup {
        public int cb;
        public string reserved,desktop,title;
        public int x,y,cx,cy,cols,rows,fill,flags;
        public short show,cb2;
        public IntPtr reserve2,input,output,error;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct PI { public IntPtr process,thread; public int id,tid; }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Input {public uint size,tick;}
    [DllImport("user32.dll",SetLastError=true,CharSet=CharSet.Unicode)] internal static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,uint flags,uint rights,IntPtr attrs);
    [DllImport("user32.dll",SetLastError=true,CharSet=CharSet.Unicode)] internal static extern IntPtr OpenDesktop(string name,uint flags,bool inherit,uint rights);
    [DllImport("user32.dll",SetLastError=true)] internal static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint rights);
    [DllImport("user32.dll",SetLastError=true)] internal static extern bool SwitchDesktop(IntPtr desk);
    [DllImport("user32.dll")] internal static extern bool CloseDesktop(IntPtr desk);
    [DllImport("user32.dll")] internal static extern IntPtr GetThreadDesktop(uint tid);
    [DllImport("kernel32.dll")] internal static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] internal static extern bool GetUserObjectInformation(IntPtr h,int index,StringBuilder name,int len,out int needed);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] internal static extern bool CreateProcess(string exe,StringBuilder command,IntPtr p,IntPtr t,bool inherit,uint flags,IntPtr env,string cwd,ref Startup s,out PI pi);
    [DllImport("kernel32.dll")] internal static extern bool TerminateProcess(IntPtr process,uint code);
    [DllImport("kernel32.dll")] internal static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] internal static extern uint WaitForSingleObject(IntPtr h,uint ms);
    [DllImport("kernel32.dll")] internal static extern uint SetThreadExecutionState(uint flags);
    [DllImport("user32.dll",SetLastError=true)] internal static extern bool RegisterHotKey(IntPtr hwnd,int id,int mod,int vk);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] internal static extern bool GetLastInputInfo(ref Input info);
    [DllImport("user32.dll")] internal static extern int GetMessageTime();
    public static string Name(IntPtr desk){
        var b=new StringBuilder(256);int n;
        if(desk==IntPtr.Zero || !GetUserObjectInformation(desk,2,b,b.Capacity*2,out n))return "";
        return b.ToString();
    }
    public static string Current {get{return Name(GetThreadDesktop(GetCurrentThreadId()));}}
    public static string Front {
        get {var h=OpenInputDesktop(0,false,1); try{return Name(h);}finally{if(h!=IntPtr.Zero)CloseDesktop(h);}}
    }
    public static bool Restore(IntPtr home,string guard){
        return ReturnToDefault(guard,()=>Front,()=>SwitchDesktop(home),()=>Thread.Sleep(100));
    }
    internal static bool ReturnToDefault(string guard,Func<string> foreground,Func<bool> restore,Action wait){
        for(int n=0;n<15;n++){
            string active=foreground();
            if(String.Equals(active,"Default",StringComparison.OrdinalIgnoreCase))return true;
            // Do not switch away from UAC, Windows lock or an unrelated desktop.
            if(active==guard && restore() && String.Equals(foreground(),"Default",StringComparison.OrdinalIgnoreCase))return true;
            wait();
        }
        return false;
    }
}

}
