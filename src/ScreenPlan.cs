using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace dontouchmypc {
internal static class ScreenPlan {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct DisplayDevice {
        public int size;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string description;
        public int flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string key;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string name,int i,ref DisplayDevice device,uint flags);
    public static string Identity(Screen s){
        var d=new DisplayDevice{size=Marshal.SizeOf(typeof(DisplayDevice))};
        string id=EnumDisplayDevices(s.DeviceName,0,ref d,1)?d.id:"";
        return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(s.DeviceName+"#"+id));
    }
    public static int Get(Options o,string id){
        foreach(string record in o.Rules.Split('|')){
            int n;
            if(record.StartsWith(id+":",StringComparison.Ordinal)&&int.TryParse(record.Substring(id.Length+1),out n)&&n>=0&&n<=5)return n;
        }
        return 0;
    }
    public static void Set(Options o,string id,int style){
        var list=o.Rules.Split('|').Where(x=>x!=""&&!x.StartsWith(id+":",StringComparison.Ordinal)).ToList();
        if(style!=0)list.Add(id+":"+style);o.Rules=String.Join("|",list);
    }
    public static bool HasTextRule(Options o){
        // Display identities are base64, so ':' and '|' only delimit rules.
        return o.Rules.Contains(":2") || o.Rules.Contains(":4");
    }
    public static bool Visible(Options o,Screen screen){return o.Overlay&&Get(o,Identity(screen))==5;}
    public static Bitmap Frame(Options o,int index){
        if(o.PictureCover){
            if(!o.PhotoCycle || index==0)return Artwork.Load(o.OverlayImage);
            var more=o.PhotoSlides.Split('|');
            int slot=index%(more.Length+1);
            return Artwork.Load(slot==0?o.OverlayImage:more[slot-1]);
        }
        if(o.MessageOnly || o.Mode==1)return null;
        string[] slides=(o.Slides==""?o.Background:o.Slides).Split('|');
        var path=slides[index%slides.Length];return path==""?null:Artwork.Load(path);
    }
}
}
