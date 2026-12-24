using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Windows.Forms;

namespace dontouchmypc {
// A held Esc that opened the prompt can continue to generate WM_KEYDOWN
// messages after focus moved. Bit 30 distinguishes repeats from a fresh press.
internal sealed class PinInput : TextBox {
    protected override void WndProc(ref Message msg){
        if(msg.Msg==0x100 && msg.WParam.ToInt32()==(int)Keys.Escape && (msg.LParam.ToInt64() & 0x40000000L)!=0)return;
        base.WndProc(ref msg);
    }
}
internal sealed class Cover : Form {
    readonly MemoryMappedViewAccessor data;
    readonly Options opt;
    readonly bool trial;
    readonly Process owner;
    readonly Timer timer = new Timer{Interval=60};
    readonly Stopwatch watch=new Stopwatch();
    readonly DoubleTap tap=new DoubleTap();
    readonly Activity activity=new Activity();
    readonly ActivityReport report=new ActivityReport();
    uint input;
    long esc=-1,shown=-1;
    int ticks;
    double light=-1;
    bool closing,registered;
    Rectangle primary;
    Bitmap picture;
    int frame;
    bool loading,recovering;
    long nextRetry,requestedAt=-1;
    readonly Stopwatch preparing=Stopwatch.StartNew();
    TextBox pinBox;
    bool monitorOff,verifying;
    readonly HoldGesture hold=new HoldGesture();
    long retry=0;
    string hint="";
    const int WS_EX_LAYERED=0x80000, WS_EX_TRANSPARENT=0x20;
    const uint LWA_ALPHA=2;
    const uint ExcludeFromCapture=0x11;
    bool NeedsLayer {get{return opt!=null && opt.Overlay && (opt.ClickThrough || opt.Opacity<100);}}
    protected override bool ShowWithoutActivation {get{return opt!=null && opt.Overlay;}}
    protected override CreateParams CreateParams {
        get {
            var cp=base.CreateParams;
            if(opt!=null && opt.Overlay){
                cp.ExStyle|=0x08000000|0x80;
                if(NeedsLayer)cp.ExStyle|=WS_EX_LAYERED;
                if(opt.ClickThrough)cp.ExStyle|=WS_EX_TRANSPARENT;
            }
            return cp;
        }
    }
    string name;
    IntPtr home;
    public static int Start(string id,int pid){
        if(!id.StartsWith("dontouchmypc_") || id.Length!=45)return 2;
        using(var owner=Process.GetProcessById(pid))
        using(var map=MemoryMappedFile.OpenExisting(id))
        using(var data=map.CreateViewAccessor()){
            var o=Wire.Receive(data);
            if(Native.Current!=(o.Overlay?"Default":id))return 2;
            var original=Native.OpenDesktop("Default",0,false,0x101);
            if(original==IntPtr.Zero)return 3;
            try{
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                using(var form=new Cover(data,owner,id,original)){
                    Application.Run(form);
                }
                return 0;
            } catch {data.Write(0,-1);return 4;}
            finally {
                if(!o.Overlay && data.ReadInt32(4)!=0 && data.ReadInt32(20)==0)Native.Restore(original,id);
                Native.CloseDesktop(original);
            }
        }
    }
    internal Cover(MemoryMappedViewAccessor d,Process parent,string id,IntPtr origin){
        data=d;owner=parent;home=origin;name=id;
        opt=Wire.Receive(d);trial=d.ReadBoolean(Wire.Trial);
        try{picture=ScreenPlan.Frame(opt,0);}catch{data.Write(Wire.Warning,1);}
        pinBox=new PinInput{UseSystemPasswordChar=true,Visible=false,MaxLength=12,Width=205,Font=new Font("Segoe UI",19),TextAlign=HorizontalAlignment.Center};
        pinBox.KeyDown+=PinKey;
        Controls.Add(pinBox);
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;TopMost=true;BackColor=Color.Black;DoubleBuffered=true;
        AutoScaleMode=AutoScaleMode.None;
        SetLayout();
        timer.Tick+=Tick;
    }
    void SetLayout(){
        var all=SystemInformation.VirtualScreen;
        Bounds=all;primary=Screen.PrimaryScreen.Bounds;
        primary.Offset(-all.X,-all.Y);
        if(pinBox!=null)pinBox.Location=new Point(primary.Left+(primary.Width-pinBox.Width)/2,primary.Top+primary.Height/2);
        if(opt.Overlay){
            var region=new Region(ClientRectangle);
            bool covered=false;
            foreach(var screen in Screen.AllScreens){
                var box=screen.Bounds;box.Offset(-Left,-Top);
                if(ScreenPlan.Visible(opt,screen))region.Exclude(box);
                else covered=true;
            }
            // Removing the last private display must not silently leave an empty overlay.
            if(!covered){region.Union(ClientRectangle);data.Write(Wire.Warning,1);}
            Region=region;
        }
        Invalidate();
    }
    // WinForms can skip initializing a layered window when Opacity stays at
    // its default 1.0. Initialize every layer explicitly, including alpha 255.
    bool layerInitialized;
    byte LayerAlpha {get{return (byte)(opt.Opacity*255/100);}}
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        layerInitialized=!NeedsLayer || Native.SetLayeredWindowAttributes(Handle,0,LayerAlpha,LWA_ALPHA);
    }
    bool LayerReady(){
        if(!NeedsLayer)return true;
        uint key,flags;byte alpha;
        return layerInitialized && Native.GetLayeredWindowAttributes(Handle,out key,out alpha,out flags)
            && flags==LWA_ALPHA && alpha==LayerAlpha;
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        if(opt.Overlay){
            bool any=false;
            foreach(var sc in Screen.AllScreens)any|=!ScreenPlan.Visible(opt,sc);
            if(!any){data.Write(Wire.Ready,-1);Finish();return;}
            if(opt.Capture && !Native.SetWindowDisplayAffinity(Handle,ExcludeFromCapture)){
                data.Write(Wire.Ready,-4);Finish();return;
            }
        }
        registered=opt.ExitStyle==1 || Native.RegisterHotKey(Handle,45,0x4000|opt.ReturnModifiers,opt.ReturnKey);
        if(!registered){data.Write(0,-1);Finish();return;}
        if(!opt.Overlay)Cursor.Hide(); light=activity.Light(opt,0); Refresh();
        if(!LayerReady()){data.Write(Wire.Ready,-3);Finish();return;}
        // Readback is supported on layered windows. A successful setter alone
        // can mean monitor-only capture on earlier versions of Windows.
        uint affinity;
        if(NeedsLayer && opt.Capture && (!Native.GetWindowDisplayAffinity(Handle,out affinity) || affinity!=ExcludeFromCapture)){
            data.Write(Wire.Ready,-4);Finish();return;
        }
        if(!Bounds.Contains(SystemInformation.VirtualScreen)){data.Write(0,-2);Finish();return;}
        data.Write(Wire.Bounds,true);timer.Start();data.Write(0,1);
    }
    protected override void WndProc(ref Message msg){
        if(msg.Msg==0x312 && msg.WParam.ToInt32()==45){
            if(watch.IsRunning && (opt.ExitStyle>=2 || tap.Press((uint)Native.GetMessageTime())))RequestReturn();
            return;
        }
        if(msg.Msg==0x218 && (msg.WParam.ToInt32()==4 || msg.WParam.ToInt32()==18))data.Write(Wire.PowerEvents,data.ReadInt32(Wire.PowerEvents)+1);
        base.WndProc(ref msg);
        if(msg.Msg==0x7e && IsHandleCreated){SetLayout();}
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(!closing && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;
        base.OnFormClosing(e);
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        timer.Dispose();
        if(registered){if(opt.ExitStyle!=1)Native.UnregisterHotKey(Handle,45);if(!opt.Overlay)Cursor.Show();}
        if(picture!=null)picture.Dispose();
        base.OnFormClosed(e);
    }
    void RequestReturn(long started=-1){
        report.DiscardFrom(started>=0?started:watch.ElapsedMilliseconds-600);
        if(opt.Pin==""){data.Write(Wire.Return,1);return;}
        monitorOff=false;
        pinBox.Visible=true;pinBox.Focus();Invalidate();
    }
    void PinKey(object sender,KeyEventArgs e){
        if(e.KeyCode==Keys.Escape){pinBox.Clear();pinBox.Hide();hint="";Invalidate();return;}
        if(e.KeyCode!=Keys.Enter)return;
        e.SuppressKeyPress=true;
        if(verifying || watch.ElapsedMilliseconds<retry)return;
        string entry=pinBox.Text;pinBox.Clear();verifying=true;
        hint=opt.T("验证中","Checking");Invalidate();
        System.Threading.ThreadPool.QueueUserWorkItem(delegate{
            bool ok=false;
            try{ok=PinGate.Unlock(entry,opt);}catch{}
            try{BeginInvoke(new Action(delegate{
                verifying=false;
                if(ok){data.Write(entry.Length==12?Wire.RecoveryVerified:Wire.PinVerified,true);data.Write(Wire.Return,1);return;}
                int n=data.ReadInt32(Wire.Attempts)+1;data.Write(Wire.Attempts,n);
                int delay=n%5==0?30:1;
                hint=opt.T("密码不正确，稍后再试","Incorrect PIN. Retry shortly.");
                retry=watch.ElapsedMilliseconds+delay*1000;Invalidate();
            }));}catch(InvalidOperationException){}
        });
    }
    internal void SampleEscape(long ms,bool pressed){
        if(!pressed){esc=-1;return;}
        if(esc<0)esc=ms;
        if(ms-esc<5000 || data.ReadInt32(Wire.Return)!=0)return;
        if(opt.Pin==""){data.Write(Wire.Reason,1);data.Write(Wire.Return,1);}
        else if(!pinBox.Visible)RequestReturn(esc);
    }
    void Finish(){closing=true;timer.Stop();Close();}
    void Tick(object sender,EventArgs e) {
        if(data.ReadInt32(20)==1){Finish();return;}
        if(owner.HasExited || data.ReadInt32(Wire.Recover)!=0){
            if(opt.Overlay || Native.Front=="Default"){Finish();return;}
            if(!recovering){recovering=true;pinBox.Hide();watch.Start();Invalidate();}
            if(watch.ElapsedMilliseconds>=nextRetry && Native.Front==name){
                if(Native.SwitchDesktop(home)){Finish();return;}
                nextRetry=watch.ElapsedMilliseconds+2000;
            }
            return;
        }
        if(data.ReadInt32(Wire.Active)==0){
            if(opt.Overlay && preparing.ElapsedMilliseconds>15000){data.Write(Wire.Ready,-1);Finish();}
            return;
        }
        data.Write(12,++ticks);
        var info=new Native.Input{size=8};
        bool ok=Native.GetLastInputInfo(ref info);
        if(!watch.IsRunning){watch.Start();input=info.tick;if(!opt.Overlay)Activate();}
        long ms=watch.ElapsedMilliseconds;
        if(opt.ExitStyle==1){
            bool hit=(Native.GetAsyncKeyState(opt.EndKey)&0x8000)!=0;
            if(hold.Sample(ms,hit,2000))RequestReturn(hold.Since);
        }
        SampleEscape(ms,(Native.GetAsyncKeyState(27)&0x8000)!=0);
        if(trial && ms>=15000 && data.ReadInt32(Wire.Return)==0){data.Write(Wire.Reason,2);data.Write(Wire.Return,1);}
        if(data.ReadInt32(8)!=0 && data.ReadInt32(20)==0) {
            // An acknowledged return must also work when the session worker stalls.
            if(requestedAt<0)requestedAt=ms;
            if(ms-requestedAt>=1000){
                if(opt.Overlay){Finish();return;}
                if(ms>=nextRetry && Native.Front==name){
                    Native.SwitchDesktop(home);
                    nextRetry=ms+2000;
                }
            }
            return;
        }
        if(ok && input!=info.tick){
            monitorOff=false;input=info.tick;
            DateTime now=DateTime.Now;
            activity.Seen(ms,now,false);
            if(opt.Count && esc<0 && !pinBox.Visible)report.Add(ms,now);
        }
        if(opt.Count && report.Commit(ms,hold.Since)){
            if(report.Count!=data.ReadInt32(Wire.Count))data.Write(Wire.Events+8*((report.Count-1)%8),report.LastTicks);
            data.Write(16,report.Count);data.Write(24,report.LastTicks);
        }
        if(!monitorOff && !trial && !pinBox.Visible && opt.MonitorSeconds>0 && ms-activity.Last>=1000L*opt.MonitorSeconds){
            monitorOff=true;
            if(!Native.PostMessage(Handle,0x112,(IntPtr)0xF170,(IntPtr)2))data.Write(Wire.Warning,1);
        }
        int index=opt.FrameAt(ms);
        if(!loading && index!=frame){
            frame=index;loading=true;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate{
                Bitmap nextPic=null;
                try{nextPic=ScreenPlan.Frame(opt,index);}catch{}
                try{BeginInvoke(new Action(delegate{
                    loading=false;
                    if(nextPic==null){data.Write(Wire.Warning,1);if(!opt.PictureCover)return;}
                    if(picture!=null)picture.Dispose();picture=nextPic;Invalidate();
                }));}catch(InvalidOperationException){if(nextPic!=null)nextPic.Dispose();}
            });
        }
        double next=monitorOff?0:activity.Light(opt,ms);
        bool still=(opt.DisplayStyle==1 && !ScreenPlan.HasTextRule(opt)) || (opt.PictureCover && !opt.OverlayClock && opt.Rules=="");
        if(light!=next || (!still && next>0 && shown!=ms/1000)){
            light=next;shown=ms/1000;Invalidate();
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(recovering){
            TextRenderer.DrawText(e.Graphics,opt.T("正在重试返回桌面。若持续失败，请按 Ctrl+Alt+Del。","Retrying return. If it fails, press Ctrl+Alt+Del."),Font,primary,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            return;
        }
        if(pinBox.Visible){
            using(var font=new Font("Microsoft YaHei UI",15))
            using(var sf=new StringFormat{Alignment=StringAlignment.Center}){
                e.Graphics.DrawString(hint==""?opt.T("输入返回密码或恢复码后按回车","Enter PIN or recovery code"):hint,font,Brushes.White,primary.Left+primary.Width/2,pinBox.Top-48,sf);
            }
            return;
        }
        foreach(var screen in Screen.AllScreens){
            int style=ScreenPlan.Get(opt,ScreenPlan.Identity(screen));
            if(style==1 || style==5 || (style==0&&!screen.Primary))continue;
            var box=screen.Bounds;box.Offset(-Left,-Top);
            Artwork.Paint(e.Graphics,box,opt,light,DateTime.Now,watch.ElapsedMilliseconds,picture,style);
        }
    }
}
}
