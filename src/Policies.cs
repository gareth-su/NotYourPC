using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Drawing;
using System.Text;
using System.Xml.Serialization;

namespace NotYourPC {
internal static class PinGate {
    public static bool Valid(string value){
        try{return Convert.FromBase64String(value).Length==48;}catch{return false;}
    }
    public static string NewCode(){
        var s=new StringBuilder();var b=new byte[1];
        using(var rng=RandomNumberGenerator.Create())while(s.Length<12){rng.GetBytes(b);if(b[0]<250)s.Append(b[0]%10);}
        return s.ToString();
    }
    public static bool Unlock(string v,Options o){return Match(v,v.Length==12?o.Recovery:o.Pin);}
    public static string Create(string pin,bool recovery=false){
        if(!System.Text.RegularExpressions.Regex.IsMatch(pin,recovery?@"\A[0-9]{12}\z":@"\A[0-9]{6,10}\z"))throw new ArgumentException("PIN 需要 6–10 位数字 / Use 6–10 digits");
        var bytes=new byte[48];
        using(var k=new Rfc2898DeriveBytes(pin,16,210000,HashAlgorithmName.SHA256)){
            k.Salt.CopyTo(bytes,0);k.GetBytes(32).CopyTo(bytes,16);
        }
        return Convert.ToBase64String(bytes);
    }
    public static bool Match(string pin,string stored){
        var b=Convert.FromBase64String(stored);var salt=new byte[16];Array.Copy(b,salt,16);
        using(var k=new Rfc2898DeriveBytes(pin,salt,210000,HashAlgorithmName.SHA256)){
            var candidate=k.GetBytes(32);
            int diff=0;for(int i=0;i<32;i++)diff|=candidate[i]^b[16+i];
            return diff==0;
        }
    }
}
internal static class Wire {
    const string Prefix="NotYourPC_";
    internal static string NewSessionName(){return Prefix+Guid.NewGuid().ToString("N");}
    internal static bool ValidSessionName(string id){
        Guid session;
        return id!=null && id.StartsWith(Prefix,StringComparison.Ordinal) && id.Length==Prefix.Length+32 &&
            Guid.TryParseExact(id.Substring(Prefix.Length),"N",out session);
    }
    public const int Size=131072;
    public const int Ready=0,Active=4,Return=8,Beat=12,Count=16,Stop=20,Last=24,Reason=32,Trial=36,Warning=40,Attempts=44,Bounds=48,PinVerified=52,PowerEvents=56,RecoveryVerified=60,Recover=64;
    public const int Events=128,Settings=1024;
    public static void Send(MemoryMappedViewAccessor m,Options o,bool trial){
        using(var buf=new MemoryStream()){
            new XmlSerializer(typeof(Options)).Serialize(buf,o);
            byte[] b=buf.ToArray();
            if(b.Length>Size-Settings-4)throw new InvalidDataException();
            m.Write(Trial,trial);m.Write(Settings,b.Length);m.WriteArray(Settings+4,b,0,b.Length);
        }
    }
    public static Options Receive(MemoryMappedViewAccessor m){
        int len=m.ReadInt32(Settings);
        if(len<1 || len>Size-Settings-4)throw new InvalidDataException();
        byte[] b=new byte[len];m.ReadArray(Settings+4,b,0,len);
        using(var buf=new MemoryStream(b))return Options.Decode(buf);
    }
}
internal static partial class Native {
    [DllImport("user32.dll",SetLastError=true)] internal static extern bool SetLayeredWindowAttributes(IntPtr hwnd,uint key,byte alpha,uint flags);
    [DllImport("user32.dll",SetLastError=true)] internal static extern bool GetLayeredWindowAttributes(IntPtr hwnd,out uint key,out byte alpha,out uint flags);
    [DllImport("user32.dll")] internal static extern bool SetWindowDisplayAffinity(IntPtr h,uint mode);
    [DllImport("user32.dll")] internal static extern bool GetWindowDisplayAffinity(IntPtr h,out uint mode);
    [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Bounds b);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Battery status);
    [StructLayout(LayoutKind.Sequential)] struct Bounds {public int x,y,r,b;}
    [StructLayout(LayoutKind.Sequential)] internal struct Battery {
        public byte line,flags,level,saver;
        public uint left,total;
        public string Text {get{return level<=100?level+"%":"—";}}
    }
    public static Battery Power(){
        Battery b;if(!GetSystemPowerStatus(out b))b=new Battery{line=255,level=255};return b;
    }
    public static bool Fullscreen(){
        int s;
        if(SHQueryUserNotificationState(out s)==0 && (s==2 || s==3 || s==4))return true;
        var h=GetForegroundWindow();Bounds b;
        if(h==IntPtr.Zero || !GetWindowRect(h,out b))return false;
        var r=Screen.FromHandle(h).Bounds;
        return b.x<=r.Left && b.y<=r.Top && b.r>=r.Right && b.b>=r.Bottom;
    }
    public static long IdleMs(){
        var i=new Input{size=8};
        return GetLastInputInfo(ref i)?(long)unchecked((uint)Environment.TickCount-i.tick):0L;
    }
}
internal sealed class PowerLease:IDisposable {
    public bool Active,Ever,Failed;
    readonly Func<uint,uint> request;
    public PowerLease():this(Native.SetThreadExecutionState){}
    internal PowerLease(Func<uint,uint> set){request=set;}
    public static bool Want(Options o,long ms,Native.Battery b){
        if(!o.Awake || (o.KeepMinutes>0 && ms>=o.KeepMinutes*60000L))return false;
        if(b.line==1)return true;
        if(o.BatteryMinutes>0 && ms>=o.BatteryMinutes*60000L)return false;
        return !o.AcOnly && (o.BatteryFloor==0 || b.level>o.BatteryFloor);
    }
    public void Update(Options o,long ms){
        Transition(Want(o,ms,Native.Power()));
    }
    internal void Transition(bool want){
        if(Active==want)return;
        if(request(want?0x80000001u:0x80000000u)==0){
            Failed=true;
            // Power management is best effort and never terminates the privacy session.
        }else{Active=want;Ever|=want;}
    }
    public void Dispose(){if(Active && request(0x80000000)==0)Failed=true;Active=false;}
}
internal static class Records {
    internal static string Dir {get{return Path.GetDirectoryName(Options.FileName);}}
    public static string Recent(string file){
        string path=Path.Combine(Dir,file);
        try{return File.Exists(path)?File.ReadAllText(path):"";}catch{return "";}
    }
    public static void Add(string file,string report){
        try{
            Directory.CreateDirectory(Dir);
            string all=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"   "+report+"\n\n"+Recent(file);
            var parts=all.Split(new[]{"\n\n"},StringSplitOptions.RemoveEmptyEntries);
            File.WriteAllText(Path.Combine(Dir,file),String.Join("\n\n",parts,0,Math.Min(30,parts.Length)),Encoding.UTF8);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public static void Clear(){
        foreach(string n in new[]{"history.txt","diagnostics.txt"}){
            try{File.Delete(Path.Combine(Dir,n));}
            // No settings or logs yet on a first trial. Other I/O errors must reach the UI.
            catch(DirectoryNotFoundException){}
        }
    }
}
}
