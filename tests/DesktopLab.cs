using System;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.IO;
using System.IO.MemoryMappedFiles;
using NotYourPC;

// Explicit opt-in. No SwitchDesktop, SendInput or global input simulation.
internal static class DesktopLab {
    delegate bool WindowProc(IntPtr hwnd, IntPtr arg);
    [DllImport("user32.dll")]static extern bool EnumDesktopWindows(IntPtr desk,WindowProc callback,IntPtr p);
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")]static extern bool GetLayeredWindowAttributes(IntPtr hwnd,out uint key,out byte alpha,out uint flags);
    [DllImport("user32.dll")]static extern bool GetWindowDisplayAffinity(IntPtr hwnd,out uint affinity);
    static string CheckOverlay(IntPtr hwnd,Options opt){
        int style=GetWindowLong(hwnd,-20);
        bool layered=(style&0x80000)!=0,through=(style&0x20)!=0;
        Assert(IsWindowVisible(hwnd) && (style&8)!=0,"visible topmost overlay");
        Assert(through==opt.ClickThrough && layered==(opt.ClickThrough||opt.Opacity<100),"overlay styles");
        uint key,flags,affinity;byte alpha;
        string result=" clickThrough="+through+" captureExclusion="+opt.Capture;
        if(layered){
            bool initialized=GetLayeredWindowAttributes(hwnd,out key,out alpha,out flags);
            result+=" alpha="+alpha+" flags="+flags;
            Assert(initialized && flags==2 && alpha==(byte)(opt.Opacity*255/100),"layer initialization"+result);
        }
        if(opt.Capture)Assert(GetWindowDisplayAffinity(hwnd,out affinity)&&affinity==0x11,"capture exclusion");
        return result;
    }
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out Rect rect);
    [StructLayout(LayoutKind.Sequential)]struct Rect {public int l,t,r,b;}
    static void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("OK "+msg);}
    static void Wait(Func<bool> fn,int timeout,string msg){
        var sw=Stopwatch.StartNew();while(!fn() && sw.ElapsedMilliseconds<timeout)Thread.Sleep(20);Assert(fn(),msg);
    }
    public static int Run(string[] args){
        if(args[0]=="--lab-overlay")return OverlayChild(args[1],args[2]);
        if(args[0]=="--overlay"){Overlay(args.Length==2?args[1]:"opaque");return 0;}
        if(args[0]!="--lab")return 2;
        for(int i=0;i<4;i++)CoverCheck(i,false);
        if(Array.IndexOf(args,"--slow")>=0)CoverCheck(0,true);
        return 0;
    }
    // Synthetic pixel fixture. Left half is transparent, right half opaque.
    internal static void SampleImage(string path){
        using(var b=new System.Drawing.Bitmap(240,240))
        using(var g=System.Drawing.Graphics.FromImage(b)){
            g.Clear(System.Drawing.Color.Transparent);
            g.FillRectangle(System.Drawing.Brushes.MediumSeaGreen,120,0,120,240);
            b.Save(path,System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void Overlay(string mode){
        var id="dtm_lab_"+Guid.NewGuid().ToString("N");var front=Native.Front;
        IntPtr desk=Native.CreateDesktop(id,IntPtr.Zero,IntPtr.Zero,0,0x1ff,IntPtr.Zero);
        Assert(desk!=IntPtr.Zero && front!=id,"test desk");
        var si=new Native.Startup{desktop=id};si.cb=Marshal.SizeOf(si);
        string exe=Path.GetFullPath("bin/Checks.exe");Native.PI pi;
        string logfile=Path.GetFullPath("bin/"+id+".log");
        try{
            Assert(Native.CreateProcess(exe,new System.Text.StringBuilder("\""+exe+"\" --lab-overlay "+id+" "+mode),IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,Path.GetDirectoryName(exe),ref si,out pi),"isolated UI test");
            uint rc=Native.WaitForSingleObject(pi.process,18000);
            Native.CloseHandle(pi.thread);Native.CloseHandle(pi.process);
            Assert(front==Native.Front,"no switch");
            string log=File.Exists(logfile)?File.ReadAllText(logfile):"no child log";
            Console.WriteLine(log);
            Assert(rc==0 && log.Contains("PASS"),"hidden application and cover");
        }finally{Native.CloseDesktop(desk);}
    }
    internal static void Pump(int ms){
        var watch=Stopwatch.StartNew();
        while(watch.ElapsedMilliseconds<ms){
            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(12);
        }
    }
    static void VerifyPin(string log,string id,MemoryMappedViewAccessor m,Process proc){
        string recovery=PinGate.NewCode();
        var opt=new Options{Mode=1,Awake=false,Count=false,Pin=PinGate.Create("841739"),Recovery=PinGate.Create(recovery,true)};
        Wire.Send(m,opt,false);
        using(var cover=new Cover(m,proc,id,IntPtr.Zero)){
            cover.Show();Pump(180);m.Write(Wire.Active,1);Pump(240);
            Assert(m.ReadInt32(Wire.Ready)==1,"PIN cover ready");
            var pin=(System.Windows.Forms.TextBox)cover.Controls[0];
            Native.PostMessage(cover.Handle,0x312,(IntPtr)45,IntPtr.Zero);Pump(160);
            Native.PostMessage(cover.Handle,0x312,(IntPtr)45,IntPtr.Zero);Pump(160);
            Assert(pin.Visible && m.ReadInt32(Wire.Return)==0,"PIN required");
            Action<string> submit=val=>{
                pin.Text=val;
                Native.PostMessage(pin.Handle,0x100,(IntPtr)13,IntPtr.Zero);
                Native.PostMessage(pin.Handle,0x101,(IntPtr)13,IntPtr.Zero);
            };
            submit("000000");
            var timer=Stopwatch.StartNew();
            while(m.ReadInt32(Wire.Attempts)==0&&timer.ElapsedMilliseconds<5000)Pump(50);
            Assert(m.ReadInt32(Wire.Attempts)==1 && m.ReadInt32(Wire.Return)==0,"wrong PIN stays protected");
            submit(recovery);Pump(250);
            Assert(m.ReadInt32(Wire.Return)==0 && pin.Text==recovery,"PIN cooldown");
            Pump(1000);submit(recovery);timer.Restart();
            while(m.ReadInt32(Wire.Return)==0&&timer.ElapsedMilliseconds<5000)Pump(50);
            Assert(m.ReadInt32(Wire.Return)==1 && m.ReadBoolean(Wire.RecoveryVerified) && !m.ReadBoolean(Wire.PinVerified),"recovery accepted");
            m.Write(Wire.Stop,1);Pump(200);
            Assert(!cover.Visible,"PIN cover returned");
            File.WriteAllText(log,"PASS recovery and PIN prompt on private desktop, wrong answer and cooldown");
        }
    }
    static void VerifyEscape(string log,string id,Process proc){
        var opt=new Options{Mode=1,Awake=false,Count=false,Pin=PinGate.Create("841739"),Recovery=PinGate.Create(PinGate.NewCode(),true)};
        foreach(bool trial in new[]{true,false})foreach(bool pin in new[]{true,false}){
            var choice=opt.Copy();
            if(!pin)choice.Pin=choice.Recovery="";
            using(var map=MemoryMappedFile.CreateNew(null,Wire.Size))
            using(var m=map.CreateViewAccessor()){
                Wire.Send(m,choice,trial);
                using(var cover=new Cover(m,proc,id,IntPtr.Zero)){
                    cover.Show();Pump(150);m.Write(Wire.Active,1);Pump(170);
                    var field=(System.Windows.Forms.TextBox)cover.Controls[0];
                    cover.SampleEscape(0,true);cover.SampleEscape(4999,true);
                    Assert(!field.Visible && m.ReadInt32(Wire.Return)==0,"no early Esc return");
                    cover.SampleEscape(5000,true);
                    Assert(field.Visible==pin && m.ReadInt32(Wire.Return)==(pin?0:1),"Esc path");
                    if(pin){
                        Native.PostMessage(field.Handle,0x100,(IntPtr)27,(IntPtr)0x40000002);
                        Native.PostMessage(field.Handle,0x101,(IntPtr)27,IntPtr.Zero);
                        Pump(130);
                        Assert(field.Visible && m.ReadInt32(Wire.Return)==0,"repeating Esc keeps PIN prompt visible after release");
                        Native.PostMessage(field.Handle,0x100,(IntPtr)27,(IntPtr)1);
                        Native.PostMessage(field.Handle,0x101,(IntPtr)27,IntPtr.Zero);
                        Pump(130);
                        Assert(!field.Visible && m.ReadInt32(Wire.Return)==0,"new Esc cancels prompt only");
                        cover.SampleEscape(6000,false);cover.SampleEscape(7000,true);cover.SampleEscape(12000,true);
                        Assert(field.Visible,"prompt reopens");
                        field.Text="841739";
                        Native.PostMessage(field.Handle,0x100,(IntPtr)13,IntPtr.Zero);
                        Native.PostMessage(field.Handle,0x101,(IntPtr)13,IntPtr.Zero);
                        var timer=Stopwatch.StartNew();
                        while(m.ReadInt32(Wire.Return)==0&&timer.ElapsedMilliseconds<5000)Pump(40);
                        Assert(m.ReadBoolean(Wire.PinVerified)&&m.ReadInt32(Wire.Return)==1,"Esc PIN accepted");
                    }
                    m.Write(Wire.Stop,1);Pump(160);
                }
            }
        }
        File.WriteAllText(log,"PASS sampled Esc at 4999/5000 ms in trial and regular modes, repeated Esc, release, fresh Esc, PIN submission");
    }
    static int OverlayChild(string id,string mode){
        if(!id.StartsWith("dtm_lab_") || id!=Native.Current || id==Native.Front)return 3;
        string log=id+".log";
        try{
            using(var map=MemoryMappedFile.CreateNew(null,Wire.Size))
            using(var m=map.CreateViewAccessor())
            using(var main=new System.Windows.Forms.Form())
            using(var proc=Process.GetCurrentProcess()){
                if(mode=="escape"){VerifyEscape(log,id,proc);return 0;}
                if(mode=="host"){
                    log=Path.GetFullPath(log);
                    Environment.CurrentDirectory=Directory.CreateDirectory(id).FullName;
                    Tray.VerifyHost(main.Handle);
                    File.WriteAllText(log,"PASS no trial log from draft alone, backup repair through Save, first-run clear, locked report retry, individual overlay switches and startup, contextual preview, normal return and return test navigation, return subtab after discard, custom preset draft, shared F-key and letter chord handoff with cover, hide and reopen, host startup and resume conflict, retry button and status, three abnormal reports, delayed fault history across midnight, persistent alerts, no failed trial credit, two PIN/recovery trials and settings save");return 0;
                }
                if(mode=="pin"){VerifyPin(log,id,m,proc);return 0;}
                if(mode=="panel"){
                    int visited=0;
                    var app=new System.Windows.Application{ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
                    using(var p=new PanelView(new Options(),false)){
                        var win=new System.Windows.Window{ShowInTaskbar=false,Content=p.Root,Width=PanelView.W+24,Height=PanelView.H+56};
                        win.Show();System.Windows.Forms.Application.DoEvents();
                        for(int i=0;i<7;i++)for(int j=0;j<p.SectionCount(i);j++)for(int k=0;k<p.ViewCount(i,j);k++){
                            visited++;
                            p.Show(i,j,k);win.UpdateLayout();System.Windows.Forms.Application.DoEvents();
                            Assert(p.C<System.Windows.Controls.Button>("Go").IsVisible==(i==0),"protect on overview only");
                            Assert(p.C<System.Windows.Controls.Button>("Try").IsVisible==(i==1 && j>0),"only show contextual preview or return test");
                            Assert(!p.C<System.Windows.Controls.Button>("Save").IsVisible,"no save when unchanged");
                        }
                        p.Show(6,2);win.UpdateLayout();
                        foreach(int theme in new[]{3,6,8,0}){
                            p.C<System.Windows.Controls.Button>("Theme"+theme).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                            win.UpdateLayout();Pump(60);
                            Assert(p.Read().Theme==theme && p.Dirty==(theme!=0),"live theme updates preserve draft tracking");
                        }
                        p.Show(1,1,0);win.UpdateLayout();
                        var coverTab=(System.Windows.Controls.Button)p.C<System.Windows.Controls.StackPanel>("Tabs").Children[1];
                        coverTab.Focus();win.UpdateLayout();
                        Assert(coverTab.Template.FindName("focus",coverTab)==null && coverTab.Background==p.Tone("Ink"),"focus keeps only the active tab underline");
                        var fill=p.C<System.Windows.Controls.ComboBox>("Mode");
                        fill.SelectedIndex=1;win.UpdateLayout();
                        var hex=p.C<System.Windows.Controls.TextBox>("Hex");
                        hex.Focus();hex.Text="#FF0000";win.UpdateLayout();
                        var hue=p.C<System.Windows.Controls.Slider>("Hue");
                        hue.Focus();hue.Value=120;win.UpdateLayout();
                        Assert(p.Read().SolidRgb==0x00ff00 && hex.Text=="#00FF00" && hue.IsVisible,"in-place hex and hue edit");
                        hex.Text="#000000";fill.SelectedIndex=0;win.UpdateLayout();
                        Assert(!p.Dirty && !hue.IsVisible && p.C<System.Windows.Controls.Slider>("Bright").IsVisible,"restoring style and color clears pending state");
                        p.Show(6,3,0);win.UpdateLayout();
                        Assert(p.C<System.Windows.Controls.TextBlock>("AboutRisk").IsVisible && !p.Dirty,"About shows privacy without changing settings");
                        p.Show(6,3,1);win.UpdateLayout();
                        var terms=p.C<System.Windows.Controls.TextBox>("LicenseText");
                        terms.SelectAll();
                        Assert(terms.IsVisible && terms.IsReadOnly && terms.SelectedText==terms.Text &&
                            terms.Text.TrimEnd().EndsWith("SOFTWARE.") && !p.Dirty,"MIT text fully selectable without a draft");
                        p.Show(6,3,2);win.UpdateLayout();
                        var update=p.C<System.Windows.Controls.Button>("UpdateCheck");
                        Assert(update.IsVisible && update.IsEnabled && !p.Dirty && !p.Read().AutoUpdate,"updates default to manual");
                        var channel=p.C<System.Windows.Controls.ComboBox>("UpdateChannel");
                        channel.SelectedIndex=1;
                        Assert(p.Dirty && !update.IsEnabled && p.Read().PreviewUpdates,"channel draft blocks checking");
                        channel.SelectedIndex=0;
                        Assert(!p.Dirty && update.IsEnabled,"restored channel re-enables checks");
                        p.FocusSearch();
                        var input=p.C<System.Windows.Controls.TextBox>("Find");input.Text="F10";win.UpdateLayout();
                        var results=p.C<System.Windows.Controls.StackPanel>("Results");
                        var hit=results.Children[0] as System.Windows.Controls.Button;
                        Assert(hit!=null && hit.IsVisible && hit.ActualWidth>80,"sidebar search result visible");
                        hit.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                        win.UpdateLayout();
                        Assert(p.Index==1 && p.Section==2 && p.Subsection==0 && input.Text=="" && !p.Dirty,"search opens shortcuts without changing draft");
                        var keys=p.C<System.Windows.Controls.TabControl>("KeyTabs");
                        var sync=p.C<System.Windows.Controls.CheckBox>("SyncKeys");
                        var password=p.C<System.Windows.Controls.Button>("SetPin");
                        Assert(sync.IsVisible && !password.IsVisible && p.C<System.Windows.Controls.ComboBox>("Enter").IsVisible,"entry editor visible without password");
                        var location=sync.TranslatePoint(new System.Windows.Point(0,0),win);
                        ((System.Windows.Controls.TabItem)keys.Items[1]).IsSelected=true;win.UpdateLayout();
                        Assert(p.Section==2 && p.Subsection==1 && !p.Dirty && password.IsVisible && sync.IsVisible &&
                            (sync.TranslatePoint(new System.Windows.Point(0,0),win)-location).Length<1,"switch in place with stationary sync");
                        var combo=p.C<System.Windows.Controls.ComboBox>("End");
                        combo.IsDropDownOpen=true;Pump(220);
                        var choice=combo.ItemContainerGenerator.ContainerFromIndex(8) as System.Windows.Controls.ComboBoxItem;
                        Assert(combo.IsDropDownOpen && choice!=null && choice.IsVisible && choice.ActualHeight>=32,"open styled combobox");
                        combo.SelectedIndex=7;combo.IsDropDownOpen=false;Pump(120);
                        Assert(p.Read().EndKey==120 && p.Dirty && p.C<System.Windows.Controls.Button>("Revert").IsVisible,"changed shortcut and draft bar");
                        p.Show(1,0);p.Show(1,2);win.UpdateLayout();
                        Assert(p.Subsection==1 && password.IsVisible && p.Read().EndKey==120,"reopening section retains return tab and edits");
                        bool prompt=false;
                        win.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                            foreach(System.Windows.Window dialog in win.OwnedWindows){
                                prompt=dialog.Title=="NotYourPC · PIN" && dialog.IsVisible && dialog.ActualHeight>150;
                                dialog.DialogResult=false;break;
                            }
                        }));
                        p.C<System.Windows.Controls.Button>("SetPin").RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                        Assert(prompt && p.Read().Pin=="","cancel themed PIN dialog without changing credentials");
                        win.Close();
                    }
                    File.WriteAllText(log,"PASS WPF settings: 7 pages, "+visited+" views, About privacy and selectable MIT text without a draft, tab focus, theme preview and rollback, color field and slider, nested tabs, stable sync, sidebar search, dropdown, draft state and PIN dialog cancel on private desktop");return 0;
                }
                var opt=new Options{Overlay=true,Mode=1,Awake=false,Count=false,
                    Capture=mode=="capture",
                    ClickThrough=mode=="dim"||mode=="through"||mode=="badalpha"};
                bool solid=mode=="solid" || mode=="isolatedsolid";
                if(solid){opt.Overlay=mode=="solid";opt.SolidRgb=0x274b83;}
                if(mode=="ai" || mode=="badaffinity" || mode=="recovery" || mode=="photo" || mode=="missingphoto"){
                    using(var panel=new PanelView(new Options{Awake=false,Count=false,Mode=1},false)){
                        panel.Show(1);Checks.Click(panel,"Engine");
                        Checks.Switch(panel,"Capture",true);Checks.Switch(panel,"Click",true);
                        opt=panel.Read();
                        Assert(opt.ClickThrough && opt.Capture && opt.Opacity==100 && opt.Mode==1 && opt.Rules=="","capture and click switches");
                    }
                }
                bool isolatedPhoto=mode=="isolatedphoto";
                if(isolatedPhoto)opt.Overlay=false;
                if(isolatedPhoto || mode=="photo" || mode=="missingphoto"){
                    opt.UseOverlayImage=true;
                    opt.OverlayImage=Path.GetFullPath(id+".png");
                    if(isolatedPhoto || mode=="photo"){
                        SampleImage(opt.OverlayImage);
                        opt.PhotoSeconds=5;opt.CyclePhotos=true;
                        opt.PhotoSlides=Path.GetFullPath(id+"-second.png");
                        using(var b=new System.Drawing.Bitmap(48,48)){
                            using(var g=System.Drawing.Graphics.FromImage(b))g.Clear(System.Drawing.Color.Coral);
                            b.Save(opt.PhotoSlides,System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                }
                if(mode=="dim"||mode=="shade")opt.Opacity=65;
                Wire.Send(m,opt,true);
                main.Text="Hidden lab";main.ShowInTaskbar=false;main.Show();main.Activate();
                System.Windows.Forms.Application.DoEvents();
                var before=System.Windows.Forms.Form.ActiveForm;
                using(var cover=new Cover(m,proc,id,IntPtr.Zero)){
                    if(isolatedPhoto || mode=="photo")File.Delete(opt.OverlayImage);
                    if(mode=="badaffinity"){
                        cover.Paint+=delegate{Assert(Native.SetWindowDisplayAffinity(cover.Handle,0),"inject lost capture exclusion");};
                        cover.Show();Pump(200);
                        Assert(m.ReadInt32(Wire.Ready)==-4 && !m.ReadBoolean(Wire.Bounds) && !cover.Visible,"reject missing capture exclusion");
                        File.WriteAllText(log,"PASS missing capture exclusion rejected before ready");return 0;
                    }
                    if(mode=="badalpha"){
                        cover.Load+=delegate{Assert(Native.SetLayeredWindowAttributes(cover.Handle,0,0,2),"inject zero alpha");};
                        cover.Show();Pump(200);
                        Assert(m.ReadInt32(Wire.Ready)==-3 && !m.ReadBoolean(Wire.Bounds) && !cover.Visible,"reject transparent layer");
                        File.WriteAllText(log,"PASS zero alpha rejected before ready");return 0;
                    }
                    cover.Show();System.Windows.Forms.Application.DoEvents();
                    Assert(m.ReadInt32(Wire.Ready)==1,"ready");
                    string attributes=CheckOverlay(cover.Handle,opt);
                    m.Write(Wire.Active,1);
                    int updates=0;
                    while(updates<20){
                        main.Text="Lab "+(++updates);main.Refresh();
                        System.Windows.Forms.Application.DoEvents();Thread.Sleep(35);
                    }
                    var state=System.Windows.Forms.Form.ActiveForm;
                    string focus=state==main && before==main?"retained":state==cover?"stolen":"unobservable";
                    string pixels="not checked";
                    using(var b=new System.Drawing.Bitmap(cover.Width,cover.Height)){
                        cover.DrawToBitmap(b,cover.ClientRectangle);
                        pixels=b.GetPixel(20,20).ToString();
                        if(solid){
                            var primary=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                            var center=b.GetPixel(primary.Left-cover.Left+primary.Width/2,primary.Top-cover.Top+primary.Height/2);
                            Assert(center.ToArgb()==unchecked((int)0xff274b83),"solid fill at primary center");
                            pixels=center.ToString();
                        }else Assert(b.GetPixel(20,20).ToArgb()==System.Drawing.Color.Black.ToArgb(),"cover painted");
                        if(opt.PictureCover){
                            var primary=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                            int y=primary.Top-cover.Top+primary.Height/2;
                            var left=b.GetPixel(primary.Left-cover.Left+primary.Width/4,y);
                            var right=b.GetPixel(primary.Left-cover.Left+primary.Width*3/4,y);
                            Assert(left.ToArgb()==System.Drawing.Color.Black.ToArgb(),"transparent region stays black");
                            if(isolatedPhoto || mode=="photo")Assert(right.G>140 && right.G>right.R && m.ReadInt32(Wire.Warning)==0,"custom cover painted");
                            else Assert(right.ToArgb()==System.Drawing.Color.Black.ToArgb() && m.ReadInt32(Wire.Warning)!=0,"black fallback on image failure");
                            pixels="left="+left+" right="+right;
                            if(opt.PhotoCycle){
                                Pump(4900);cover.DrawToBitmap(b,cover.ClientRectangle);
                                var second=b.GetPixel(primary.Left-cover.Left+primary.Width/2,y);
                                Assert(second.ToArgb()==System.Drawing.Color.Coral.ToArgb(),"second photo after 5 s");
                                pixels+=" next="+second;
                            }
                        }
                    }
                    Assert((!opt.Overlay || focus!="stolen") && m.ReadInt32(Wire.Beat)>3 && main.Text=="Lab 20","cover coexists");
                    Assert(CheckOverlay(cover.Handle,opt)==attributes,"stable overlay attributes");
                    if(mode=="recovery"){
                        m.Write(Wire.Recover,1);Pump(240);
                        Assert(!cover.Visible && m.ReadInt32(Wire.Return)==0 && m.ReadInt32(Wire.Stop)==0,"AI overlay releases on recovery signal");
                        Assert(Native.RegisterHotKey(main.Handle,93,0x4000,opt.EndKey),"return key released during recovery");
                        Native.UnregisterHotKey(main.Handle,93);
                    }else if(mode=="opaque" || mode=="ai" || mode=="photo" || mode=="missingphoto"){
                        Native.PostMessage(cover.Handle,0x312,(IntPtr)45,IntPtr.Zero);Pump(165);
                        Native.PostMessage(cover.Handle,0x312,(IntPtr)45,IntPtr.Zero);Pump(1600);
                        Assert(m.ReadInt32(Wire.Return)==1 && !cover.Visible && m.ReadInt32(Wire.Stop)==0,"overlay exits without parent acknowledgment");
                    }else m.Write(Wire.Stop,1);
                    for(int i=0;i<40&&!cover.IsDisposed;i++){System.Windows.Forms.Application.DoEvents();Thread.Sleep(15);}
                    Assert(!cover.Visible&&main.Visible,"client still visible");
                    File.WriteAllText(log,"PASS "+mode+attributes+(mode=="opaque" || mode=="ai" || mode=="photo" || mode=="missingphoto"?" independent return":mode=="recovery"?" recovery and key release":"")+" UI updates="+updates+" active form="+focus+" pixels="+pixels);
                }
            }
            return 0;
        }catch(Exception ex){File.WriteAllText(log,ex.ToString());return 1;}
        finally{if(mode=="photo" || mode=="isolatedphoto")File.Delete(id+"-second.png");}
    }
    static void CoverCheck(int style,bool slow){
        var front=Native.Front;
        string name="NotYourPC_"+Guid.NewGuid().ToString("N");
        var desk=Native.CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x1ff,IntPtr.Zero);
        Assert(desk!=IntPtr.Zero && name!=front,"private desktop");
        Native.PI p=new Native.PI();
        using(var map=MemoryMappedFile.CreateNew(name,Wire.Size))
        using(var m=map.CreateViewAccessor()){
            try{
                var o=new Options{ExitStyle=style,Count=false,Awake=false};
                Wire.Send(m,o,true);
                string exe=Path.GetFullPath("bin/NotYourPC.exe");
                var si=new Native.Startup{desktop=name};si.cb=Marshal.SizeOf(si);
                Assert(Native.CreateProcess(exe,new System.Text.StringBuilder("\""+exe+"\" --cover "+name+" "+Process.GetCurrentProcess().Id),IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,Path.GetDirectoryName(exe),ref si,out p),"production cover process");
                Wait(()=>m.ReadInt32(Wire.Ready)!=0||Native.WaitForSingleObject(p.process,0)==0,13000,"startup completed");
                Assert(m.ReadInt32(Wire.Ready)==1,"return registration "+style);
                IntPtr form=IntPtr.Zero;
                EnumDesktopWindows(desk,delegate(IntPtr hwnd,IntPtr arg){
                    int pid;GetWindowThreadProcessId(hwnd,out pid);
                    if(pid==p.id && IsWindowVisible(hwnd))form=hwnd;
                    return true;
                },IntPtr.Zero);
                Assert(form!=IntPtr.Zero,"cover visible on test desktop");
                Rect r;GetWindowRect(form,out r);var bounds=System.Windows.Forms.SystemInformation.VirtualScreen;
                Console.WriteLine("bounds "+r.l+","+r.t+" -> "+r.r+","+r.b+" expected "+bounds);
                Assert(r.l<=bounds.Left&&r.t<=bounds.Top&&r.r>=bounds.Right&&r.b>=bounds.Bottom,"virtual display bounds");
                m.Write(Wire.Active,1);Wait(()=>m.ReadInt32(Wire.Beat)>3,3000,"responsive");
                if(slow){
                    using(var writer=File.CreateText("bin/continuity.log")){
                        var watch=Stopwatch.StartNew();
                        while(m.ReadInt32(Wire.Return)==0 && watch.ElapsedMilliseconds<17000){
                            writer.WriteLine(DateTime.UtcNow.ToString("o")+" "+m.ReadInt32(Wire.Beat));writer.Flush();Thread.Sleep(250);
                        }
                        Assert(watch.ElapsedMilliseconds>=14000 && m.ReadInt32(Wire.Reason)==2,"trial deadline");
                    }
                }
                else if(style!=1){
                    Native.PostMessage(form,0x312,(IntPtr)45,IntPtr.Zero);Thread.Sleep(160);
                    if(style==0){
                        Assert(m.ReadInt32(Wire.Return)==0,"single message ignored");
                        Native.PostMessage(form,0x312,(IntPtr)45,IntPtr.Zero);
                    }
                    Wait(()=>m.ReadInt32(Wire.Return)==1,1300,"return handler via local WM_HOTKEY");
                }
                Assert(front==Native.Front,"user desktop unchanged");
            }finally{
                m.Write(Wire.Stop,1);
                if(p.process!=IntPtr.Zero){
                    var exit=Native.WaitForSingleObject(p.process,3000);
                    Native.CloseHandle(p.process);Native.CloseHandle(p.thread);
                    Console.WriteLine("process wait "+exit);
                    if(exit!=0)throw new Exception("child did not stop");
                }
                Native.CloseDesktop(desk);
            }
        }
    }
}
namespace NotYourPC {
internal sealed partial class Tray {
    void VerifyCredentials(){
        var draft=current.Copy();
        var recovery=PinGate.NewCode();
        draft.Pin=PinGate.Create("841739");draft.Recovery=PinGate.Create(recovery,true);
        Refresh(draft,1);
        foreach(string input in new[]{"841739",recovery}){
            bool blocked=false;
            try{VerifySave(draft);}catch(InvalidOperationException){blocked=true;}
            if(!blocked)throw new Exception("accepted incomplete trials");
            using(var proc=Process.GetCurrentProcess())
            using(var map=MemoryMappedFile.CreateNew(null,Wire.Size))
            using(var data=map.CreateViewAccessor()){
                Wire.Send(data,draft,true);
                using(var cover=new Cover(data,proc,Native.Current,IntPtr.Zero)){
                    cover.Show();DesktopLab.Pump(120);data.Write(Wire.Active,1);DesktopLab.Pump(180);
                    cover.SampleEscape(0,true);cover.SampleEscape(5000,true);
                    var field=(System.Windows.Forms.TextBox)cover.Controls[0];
                    if(!field.Visible)throw new Exception("missing trial prompt");
                    field.Text=input;
                    Native.PostMessage(field.Handle,0x100,(IntPtr)13,IntPtr.Zero);
                    Native.PostMessage(field.Handle,0x101,(IntPtr)13,IntPtr.Zero);
                    var watch=Stopwatch.StartNew();
                    while(data.ReadInt32(Wire.Return)==0 && watch.ElapsedMilliseconds<5000)DesktopLab.Pump(50);
                    if(data.ReadInt32(Wire.Return)!=1)throw new Exception("unable to validate credential");
                    data.Write(Wire.Stop,1);DesktopLab.Pump(150);
                    int verified=data.ReadBoolean(Wire.PinVerified)?1:data.ReadBoolean(Wire.RecoveryVerified)?2:0;
                    Complete(draft,true,true,SessionEnd.Returned,"trial",new SessionTime(DateTime.Now,1000),verified);
                }
            }
        }
        VerifySave(draft);
        view.Show(1,2,1);
        if(!Save() || view.Dirty || view.C<System.Windows.Controls.TextBlock>("Notice").Text!="" || view.Index!=1 || view.Section!=2 || view.Subsection!=1 ||
            Preferences.DefaultOrLegacy().Pin!=draft.Pin || Preferences.DefaultOrLegacy().Recovery!=draft.Recovery)
            throw new Exception("credential set did not persist");
        view.Show(1,2,0);
        DiscardDraft();
        if(view.Section!=2 || view.Subsection!=0 || view.Dirty)throw new Exception("entry subtab lost on discard");
    }
    void VerifySharedChord(int style){
        var original=current;
        var same=original.Copy();
        same.UpgradeKeys();same.FollowReturn=true;same.ExitStyle=style;
        same.ReturnLetter=75;same.ReturnMods=6;same.Overlay=true;same.Mode=1;
        Bind(same);current=same;
        if(EntryMissing || id==0)throw new Exception("synchronized binding not registered");
        YieldEntry(same);
        using(var proc=Process.GetCurrentProcess())
        using(var map=MemoryMappedFile.CreateNew(null,Wire.Size))
        using(var data=map.CreateViewAccessor()){
            Wire.Send(data,same,true);
            using(var cover=new Cover(data,proc,Native.Current,IntPtr.Zero)){
                cover.Show();DesktopLab.Pump(120);data.Write(Wire.Active,1);DesktopLab.Pump(220);
                if(data.ReadInt32(Wire.Ready)!=1 || data.ReadInt32(Wire.Return)!=0)throw new Exception("overlay chord claim failed");
                Native.PostMessage(cover.Handle,0x312,(IntPtr)45,IntPtr.Zero);DesktopLab.Pump(140);
                if(data.ReadInt32(Wire.Return)!=1)throw new Exception("shared chord did not request return");
                data.Write(Wire.Stop,1);DesktopLab.Pump(160);
            }
        }
        ResumeEntry();
        if(EntryMissing || id==0)throw new Exception("shared chord not restored");
        Bind(original);current=original;
    }
    internal static void VerifyHost(IntPtr competitor){
        var application=new System.Windows.Application{ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var fresh=new Tray(true,signal)){
            var defaults=fresh.current;
            var previewOnly=defaults.Copy();previewOnly.Diagnostics=previewOnly.History=true;
            fresh.Complete(previewOnly,true,true,SessionEnd.TrialExpired,"preview",new SessionTime(DateTime.Now,15000),0);
            if(File.Exists(Path.Combine(Records.Dir,"diagnostics.txt")) || File.Exists(Path.Combine(Records.Dir,"history.txt")))
                throw new Exception("unsaved diagnostics preference persisted a trial");
            fresh.Complete(defaults,true,true,SessionEnd.Error,"trial failure",new SessionTime(DateTime.Now,100),0);
            if(Directory.Exists(Records.Dir) || fresh.alert=="" || fresh.last=="")throw new Exception("expected unsaved first trial");
            fresh.view.ClearReports();
            fresh.view.ClearReports();
            if(Directory.Exists(Records.Dir) || fresh.alert!="" || fresh.last!="" ||
                fresh.view.C<System.Windows.Controls.Button>("ReviewError").Visibility!=System.Windows.Visibility.Collapsed)
                throw new Exception("clear on first trial did not reset host");
            fresh.view.Show(6,3,2);
            fresh.busy=true;Checks.Click(fresh.view,"UpdateCheck");fresh.busy=false;
            if(fresh.transfer!=null)throw new Exception("started check while protected");
            fresh.win.Hide();
            Checks.Click(fresh.view,"UpdateCheck");
            if(fresh.transfer!=null)throw new Exception("started manual check while hidden");
            fresh.Open();fresh.win.UpdateLayout();DesktopLab.Pump(130);
            fresh.Transfer(false,false);Checks.Click(fresh.view,"UpdateCancel");DesktopLab.Pump(120);
            if(fresh.transfer!=null||fresh.step!=UpdateStep.Idle)throw new Exception("cancelled check returned a stale result");
            fresh.Transfer(false,false);
            for(int i=0;i<50 && fresh.transfer!=null;i++)DesktopLab.Pump(50);
            if(fresh.step!=UpdateStep.Current || UpdateSchedule.Load().Last==0)throw new Exception("empty feed or check timer");
            File.Delete(Path.Combine(Records.Dir,"updates.txt"));
            if(Directory.GetFileSystemEntries(Records.Dir).Length==0)Directory.Delete(Records.Dir);
            fresh.view.Show(1);
            fresh.view.Startup=!StartupSetting.Enabled;
            Checks.Click(fresh.view,"Engine");
            Checks.Switch(fresh.view,"Capture",true);
            Checks.Switch(fresh.view,"Click",true);
            if(!fresh.view.Dirty || fresh.view.Index!=1 || fresh.view.Startup==StartupSetting.Enabled ||
                !fresh.view.Read().Capture || !fresh.view.Read().ClickThrough || fresh.current.Overlay || Directory.Exists(Records.Dir))
                throw new Exception("draft mutated saved options or dropped pending startup");
            fresh.view.Show(1,2,1);
            fresh.Complete(fresh.view.Read(),true,true,SessionEnd.TrialExpired,"trial",new SessionTime(DateTime.Now,15000),0);
            fresh.win.UpdateLayout();DesktopLab.Pump(150);
            if(fresh.view.Index!=1 || fresh.view.Section!=2 || fresh.view.Subsection!=1 || !fresh.view.Dirty || !fresh.view.Read().ClickThrough)
                throw new Exception("trial lost draft or location");
            fresh.view.Show(1,1,1);
            fresh.Complete(fresh.view.Read(),true,true,SessionEnd.TrialExpired,"trial",new SessionTime(DateTime.Now,15000),0);
            if(fresh.view.Index!=1 || fresh.view.Section!=1 || fresh.view.Subsection!=1 || !fresh.view.Dirty)
                throw new Exception("preview did not stay in image settings");
            fresh.view.Show(1,2,1);
            fresh.DiscardDraft();
            if(fresh.view.Dirty || fresh.view.Index!=1 || fresh.view.Section!=2 || fresh.view.Subsection!=1 || fresh.view.Read().Overlay ||
                fresh.view.Startup!=StartupSetting.Enabled || Directory.Exists(Records.Dir))
                throw new Exception("discard failed to restore active settings without writing");
            Scenes.Save(4,new Options{Overlay=true},"Custom");
            fresh.view.Show(2);
            fresh.view.C<System.Windows.Controls.Button>("Slot4").RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            fresh.view.C<System.Windows.Controls.Button>("SceneLoad").RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            if(fresh.view.Index!=0 || !fresh.view.Dirty || !fresh.view.Read().Overlay || fresh.current.Overlay ||
                !fresh.view.C<System.Windows.Controls.TextBlock>("ModeNote").Text.Contains("键盘仍可操作"))throw new Exception("custom overlay preview is stale");
            fresh.view.Show(2);
            // The preset replaces the root view. Wait for WPF to attach the new template.
            fresh.win.UpdateLayout();DesktopLab.Pump(120);
            var pending=fresh.view.C<System.Windows.Controls.Button>("Save");
            if(!pending.IsVisible || pending.ActualWidth<30 || !fresh.view.Dirty)
                throw new Exception("preset save: visible="+pending.IsVisible+" width="+pending.ActualWidth+" draft="+fresh.view.Dirty+" window="+fresh.win.IsVisible);
            fresh.view.C<System.Windows.Controls.Button>("Hide").RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            if(fresh.win.IsVisible)throw new Exception("hide to tray failed");
            fresh.Open();fresh.win.UpdateLayout();DesktopLab.Pump(120);
            if(!fresh.win.IsVisible || !fresh.view.Dirty || !fresh.view.Read().Overlay)throw new Exception("reopen lost draft");
            fresh.Complete(fresh.current,false,true,SessionEnd.Returned,"normal",new SessionTime(DateTime.Now,1000),0);
            if(fresh.view.Index!=2 || !fresh.view.Dirty || fresh.last!="normal")throw new Exception("normal return interrupted draft");
            fresh.win.Hide();
        }
        Preferences.Store(new Options{Mode=2,Theme=3});
        File.WriteAllText(Options.FileName,"<invalid");
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var recovered=new Tray(true,signal)){
            recovered.win.UpdateLayout();DesktopLab.Pump(120);
            var save=recovered.view.C<System.Windows.Controls.Button>("Save");
            if(!save.IsVisible || recovered.current.Theme!=3 || recovered.view.Dirty)
                throw new Exception("valid backup needs an immediately visible Save action");
            Checks.Click(recovered.view,"Save");
            if(Preferences.DefaultOrLegacy().Theme!=3 || recovered.view.C<System.Windows.Controls.Button>("Save").IsVisible)
                throw new Exception("backup repair failed");
            recovered.win.Hide();
        }
        var opt=new Options{FollowReturn=false,Modifiers=6,StartKey=75,English=true,History=true,Diagnostics=true};
        Preferences.Store(opt);
        Func<bool> take=()=>Native.RegisterHotKey(competitor,91,0x4006,75);
        if(!take())throw new Exception("cannot claim test shortcut");
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var tray=new Tray(true,signal)){
            var retry=tray.view.C<System.Windows.Controls.Button>("RetryEntry");
            var label=tray.view.C<System.Windows.Controls.TextBlock>("State");
            for(int i=0;i<2;i++){
                if(i==1){
                    tray.Pause(true,30);if(!take())throw new Exception("pause did not release hotkey");
                    tray.auto.HotkeysUntil=DateTime.UtcNow.AddSeconds(-1);
                }
                tray.Tick(null,EventArgs.Empty);tray.Tick(null,EventArgs.Empty);
                if(!tray.EntryMissing || !retry.IsVisible || !label.IsVisible || !label.Text.Contains("unavailable"))throw new Exception("conflict missing");
                Native.UnregisterHotKey(competitor,91);
                retry.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                if(tray.EntryMissing || retry.IsVisible || label.IsVisible || tray.id==0)throw new Exception("retry failed");
            }
            tray.VerifySharedChord(2);tray.VerifySharedChord(3);
            var trialChord=new Options{Overlay=true,ExitStyle=3,ReturnMods=6,ReturnLetter=75};
            tray.YieldEntry(trialChord);
            if(tray.id!=0 || !take())throw new Exception("identical return binding blocked");
            Native.UnregisterHotKey(competitor,91);
            tray.ResumeEntry();
            if(tray.EntryMissing || take())throw new Exception("entry not reacquired");
            tray.YieldEntry(new Options{ExitStyle=2});
            if(tray.EntryMissing || take())throw new Exception("unrelated binding lost");
            foreach(var end in new[]{SessionEnd.CoverExited,SessionEnd.HeartbeatLost,SessionEnd.UnexpectedDesktop}){
                tray.win.Hide();
                string reason=SessionState.Reason(end,opt,false);
                tray.Complete(opt,false,false,end,reason,new SessionTime(DateTime.Now,100),0);
                if(!tray.win.IsVisible || tray.view.Index!=5 || !History.Read(opt).Contains(reason))throw new Exception("missing abnormal report");
                tray.Complete(opt,true,false,end,reason,new SessionTime(DateTime.Now,100),1);
                tray.Tick(null,EventArgs.Empty);
                if(tray.approved!=0 || !tray.view.C<System.Windows.Controls.Button>("ReviewError").IsVisible ||
                    !tray.icon.Text.Contains("failed") || !Records.Recent("diagnostics.txt").Contains("error "+end))
                    throw new Exception("incorrect error or approval state");
            }
            if(!Records.Recent("diagnostics.txt").Contains("trial isolated error"))
                throw new Exception("diagnostics missing despite saved consent");
            var fault=SessionState.Sample(false,false,true,false,false);
            string delayed=SessionState.FinalReason(ref fault,opt,false,true);
            var prior=new SessionTime(DateTime.Today.AddMinutes(-1),12000);
            tray.Complete(opt,false,false,fault,delayed,prior,0);
            if(fault!=SessionEnd.CoverExited || !delayed.Contains("Cover exited") || !delayed.Contains("Delayed return") ||
                !History.Read(opt).Contains(delayed) || !Records.Recent("diagnostics.txt").Contains("session isolated error CoverExited") ||
                !File.ReadAllLines(Path.Combine(Records.Dir,"history.txt"))[3].StartsWith(prior.Ended.Ticks+"\t12000\t"))throw new Exception("missing deferred failure details");
            var normal=SessionEnd.Returned;
            string rejected=SessionState.FinalReason(ref normal,opt,false,true);
            tray.Complete(opt,true,false,normal,rejected,new SessionTime(DateTime.Now,100),1);
            if(normal!=SessionEnd.Delayed || tray.approved!=0)throw new Exception("delayed trial approval");
            if(Records.Recent("diagnostics.txt").Contains("finished"))throw new Exception("false success");
            bool failed=false;
            using(var file=File.Open(Path.Combine(Records.Dir,"history.txt"),FileMode.Open,FileAccess.Read,FileShare.None)){
                try{tray.view.ClearReports();}catch(IOException){failed=true;}
            }
            if(!failed || tray.last=="" || tray.alert=="")throw new Exception("locked file incorrectly claimed cleared");
            tray.view.ClearReports();
            if(tray.last!="" || tray.alert!="" || File.Exists(Path.Combine(Records.Dir,"history.txt")) ||
                File.Exists(Path.Combine(Records.Dir,"diagnostics.txt")) || !File.Exists(Options.FileName))throw new Exception("retry clearing reports");
            tray.VerifyCredentials();
            tray.win.Hide();
        }
        application.Shutdown();
    }
}
}
