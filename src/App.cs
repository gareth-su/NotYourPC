using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Reflection;
using System.Threading;
using Microsoft.Win32;
using F=System.Windows.Forms;
using D=System.Drawing;
[assembly: AssemblyTitle("NotYourPC")]
[assembly: AssemblyProduct("NotYourPC")]

namespace NotYourPC {
internal static class StartupSetting {
    const string Path=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Current="NotYourPC", Previous="dontouchmypc";
    internal static string EntryName(object current,object previous){
        // Reuse the former app's slot only on explicit opt-in, avoiding two login launches.
        string value=previous as string;
        if(current==null && value!=null && value.StartsWith("\"",StringComparison.Ordinal) &&
            (value.EndsWith("\\dontouchmypc.exe\" --tray",StringComparison.OrdinalIgnoreCase) ||
             value.EndsWith("\\NotYourPC.exe\" --tray",StringComparison.OrdinalIgnoreCase)))return Previous;
        return Current;
    }
    static string Name{get{
        using(var key=Registry.CurrentUser.OpenSubKey(Path)){
            return key==null?Current:EntryName(key.GetValue(Current),key.GetValue(Previous));
        }
    }}
    static string Command{get{return "\""+F.Application.ExecutablePath+"\" --tray";}}
    public static bool Enabled {get{return (Registry.GetValue(@"HKEY_CURRENT_USER\"+Path,Name,null) as string)==Command;}}
    public static void Set(bool enabled){
#if TEST
        throw new InvalidOperationException("Startup changes are disabled in tests.");
#else
        using(var key=Registry.CurrentUser.CreateSubKey(Path)){
            var name=EntryName(key.GetValue(Current),key.GetValue(Previous));
            if(enabled)key.SetValue(name,Command);
            else if((key.GetValue(name) as string)==Command)key.DeleteValue(name,false);
        }
#endif
    }
}

internal sealed partial class Tray:IDisposable {
    readonly Window win;
    PanelView view;
    readonly F.NotifyIcon icon;
    readonly F.ContextMenuStrip menu=new F.ContextMenuStrip();
    readonly IntPtr hwnd;
    readonly DispatcherTimer clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
    readonly DispatcherTimer poll=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(12)};
    readonly EntryGesture gesture=new EntryGesture();
    readonly EventWaitHandle show;
    readonly Automation auto=new Automation();
    bool quit,busy,disposed,editing;
    Action pendingReturn;
    RecoveryPending retryReturn;
    string last="",alert="";
    int id,minute=-1;
    Options current;
    readonly System.Diagnostics.Stopwatch cooldown=System.Diagnostics.Stopwatch.StartNew();
    string T(string zh,string en){return current.T(zh,en);}
    void Post(Action action){if(!disposed && !win.Dispatcher.HasShutdownStarted)win.Dispatcher.BeginInvoke(new Action(delegate{if(!disposed)action();}));}
    public Tray(bool hidden,EventWaitHandle request){
        show=request;
        string warning=null;
        try{
            current=LoadCurrent();
            repairSettings=!File.Exists(Options.FileName) && File.Exists(Preferences.Previous);
        }catch{
            try{if(!File.Exists(Preferences.Previous))throw new InvalidDataException();current=Options.Load(Preferences.Previous);repairSettings=true;}
            catch{current=new Options();needsReview=true;}
            warning="配置无效，请检查后保存。 / Invalid settings. Review before saving.";
        }
        if(repairSettings)warning=T("已载入上次保存的设置。请检查后保存，修复主配置。","Loaded the backup. Review and save to repair your settings.");
        double scale=Math.Min(1,Math.Min((SystemParameters.WorkArea.Width-36)/PanelView.W,(SystemParameters.WorkArea.Height-64)/PanelView.H));
        win=new Window{Title="NotYourPC",Width=PanelView.W*scale,Height=PanelView.H*scale,WindowStyle=WindowStyle.None,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.CanMinimize};
        win.PreviewKeyDown+=(sender,e)=>{
            if(e.Key==System.Windows.Input.Key.K && System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control && view!=null){
                view.FocusSearch();e.Handled=true;
            }
        };
        win.Closing+=(s,e)=>{if(!quit){e.Cancel=true;win.Hide();auto.Restart();}};
        win.StateChanged+=delegate{if(win.WindowState==WindowState.Minimized){win.Hide();auto.Restart();}};
        hwnd=new WindowInteropHelper(win).EnsureHandle();
        HwndSource.FromHwnd(hwnd).AddHook(WatchKey);
        icon=new F.NotifyIcon{Text="NotYourPC",Icon=D.Icon.ExtractAssociatedIcon(F.Application.ExecutablePath),
            ContextMenuStrip=menu};
#if !TEST
        icon.Visible=true;
#endif
        icon.DoubleClick+=delegate{Open();};
        menu.Opening+=(sender,e)=>{if(step==UpdateStep.Restarting)e.Cancel=true;else BuildMenu();};
        BuildMenu();
        Refresh(current,0);
        try{Bind(current);}catch(Exception ex){warning=ex.Message;}
        UpdateStatus();
        poll.Tick+=delegate{
            if(!busy && !editing && win.IsEnabled && current.PollEntry && !auto.HotkeysPaused && gesture.Poll(current))Begin(current,false,shortcut:true);
        };
        clock.Tick+=Tick;
        clock.Start();
        if(warning!=null)view.Text("Notice",warning);
        if(!hidden || warning!=null)Open();
        InitializeExtras();
    }
    void Refresh(Options o,int index,bool? draftStartup=null){
        bool samePage=view!=null && view.Index==index;
        int section=samePage?view.Section:0;
        double offset=samePage?view.C<ScrollViewer>("Scroll").VerticalOffset:0;
        var next=new PanelView(o,draftStartup??StartupSetting.Enabled,last,view==null?0:view.SceneIndex);
        if(draftStartup.HasValue)next.SetBaseline(current,StartupSetting.Enabled);
        System.Windows.Input.MouseButtonEventHandler drag=(sender,e)=>{
            if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed && !busy)win.DragMove();
        };
        next.C<DockPanel>("Chrome").MouseLeftButtonDown+=drag;
        next.C<StackPanel>("Brand").MouseLeftButtonDown+=drag;
        next.C<Button>("Minimize").Click+=delegate{win.WindowState=WindowState.Minimized;};
        next.C<Button>("Hide").Click+=delegate{win.Close();};
        next.C<Button>("Save").Click+=delegate{Save();};
        next.C<Button>("Go").Click+=delegate{if(!view.Dirty || Save())Begin(current,false);};
        next.C<Button>("Revert").Click+=delegate{
            if(view.Dirty && MessageBox.Show(win,T("放弃未保存的更改？已存入的场景不受影响。","Discard unsaved changes? Stored presets will be kept."),"NotYourPC",
                MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)DiscardDraft();
        };
        next.C<Button>("Try").Click+=delegate{Begin(view.Read(),true);};
        next.Cleared=delegate{last=alert="";UpdateStatus();};
        next.C<Button>("RetryEntry").Click+=delegate{RetryEntry();};
        next.C<Button>("ReviewError").Click+=delegate{ReviewError();};
        next.CheckSystem=delegate{
            Options selection=view.Read();selection.Validate();
            next.Inspect(Diagnostics.Inspect(selection,hwnd,id!=0 && selection.Entry==current.Entry,id!=0 && current.SameChord(selection)));
        };
        next.Replace=draft=>{
            bool fromPreset=view.Index==2;
            Refresh(draft,fromPreset?0:view.Index,view.Startup);
            view.UpdatePreview();
        };
        next.ReviewRequired=needsReview || repairSettings;
        next.Show(index,section,view!=null && view.Index==index?view.Subsection:-1);
        if(view!=null)view.Dispose();view=next;
        view.UpdateAction=HandleUpdate;RenderUpdates();
        win.Content=new Viewbox{Child=view.Root};
        win.Background=(Brush)view.Root.Resources["Paper"];
        if(offset>0)view.C<ScrollViewer>("Scroll").ScrollToVerticalOffset(offset);
        UpdateStatus();
    }
    void DiscardDraft(){
        Refresh(current,view.Index);
    }
    bool EntryMissing {get{return !auto.HotkeysPaused && !current.PollEntry && (id==0 || bound!=current.Entry);}}
    void UpdateStatus(){
        bool missing=EntryMissing;
        string label=auto.HotkeysPaused?T("快捷键暂停","Keys paused"):missing?T("快捷键不可用","Shortcut unavailable"):
            alert!=""?T("保护异常","Protection failed"):needsReview?T("请检查设置","Check settings"):
            auto.AutoUntil>DateTime.UtcNow?T("自动离席暂停","Auto paused"):"";
        bool problem=missing || alert!="";
        view.Text("State",label);
        view.C<TextBlock>("State").Visibility=label==""?Visibility.Collapsed:Visibility.Visible;
        view.C<TextBlock>("State").Foreground=view.Tone(problem||needsReview||auto.HotkeysPaused?"Warn":"Sub");
        var retry=view.C<Button>("RetryEntry");
        retry.Content=T("重试进入快捷键","Retry shortcut");
        retry.Visibility=missing?Visibility.Visible:Visibility.Collapsed;
        var review=view.C<Button>("ReviewError");
        review.Content=T("查看保护异常","Review failure");
        review.Visibility=alert!=""?Visibility.Visible:Visibility.Collapsed;
        string tip=label==""?"NotYourPC":"NotYourPC · "+(alert!="" && (missing || auto.HotkeysPaused)?T("保护异常 · ","Failure · "):"")+label;
        if(icon.Text!=tip)icon.Text=tip;
    }
    void ReviewError(){
        if(alert=="" || busy)return;
        Open();
        string shown=alert;
        if(MessageBox.Show(win,shown+"\n\n"+T("确认已读并清除提示？","Acknowledge this warning?"),"NotYourPC",
            MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes && alert==shown){
            alert="";UpdateStatus();
        }
    }
    void RetryEntry(){
        if(busy || auto.HotkeysPaused)return;
        try{Bind(current);view.Feedback(T("快捷键已恢复","Shortcut restored"));}
        catch(Exception ex){view.Text("Notice",ex.Message);Open();}
        UpdateStatus();
    }
    void Open(){
        if(busy)return;
        auto.Restart();view.RefreshScreens();view.UpdatePreview();win.WindowState=WindowState.Normal;win.Show();win.Activate();
    }
    F.ToolStripMenuItem Item(string caption,Action call){
        var it=new F.ToolStripMenuItem(caption);
        it.Click+=delegate{try{call();}catch(Exception ex){MessageBox.Show(ex.Message,"NotYourPC");}};
        menu.Items.Add(it);return it;
    }
    void Pause(bool keys,int mins){
        DateTime until=mins<0?DateTime.MaxValue:DateTime.UtcNow.AddMinutes(mins);
        if(keys){auto.HotkeysUntil=until;try{Bind(current);}finally{UpdateStatus();}}
        else{auto.AutoUntil=until;auto.Restart();}
    }
    void PauseMenu(bool keys){
        bool paused=keys?auto.HotkeysPaused:auto.AutoUntil>DateTime.UtcNow;
        var parent=Item(keys?T("进入快捷键","Entry shortcut"):T("自动离席","Auto entry"),delegate{});
        parent.Text+=paused?T("（已暂停）"," (paused)"):"";
        foreach(int minutes in new[]{0,30,60,-1}){
            int m=minutes;
            parent.DropDownItems.Add(m==0?T("恢复","Resume"):m<0?T("暂停至手动恢复","Pause until resumed"):T("暂停 ","Pause ")+m+" min",null,delegate{
                try{Pause(keys,m);}catch(Exception ex){MessageBox.Show(ex.Message,"NotYourPC");}
            });
        }
    }
    void BuildMenu(){
        while(menu.Items.Count>0){var item=menu.Items[0];menu.Items.RemoveAt(0);item.Dispose();}
        Item(T("立即保护","Protect now"),()=>Post(()=>Begin(current,false))).Enabled=!busy;
        Item(T("设置","Settings"),Open);
        if(NotifyUpdate)Item(T("有可用更新","Update available"),delegate{Open();view.Show(6,3,2);}).Enabled=!busy;
        menu.Items.Add(new F.ToolStripSeparator());
        if(alert!="")Item(T("查看保护异常","Review failure"),ReviewError).Enabled=!busy;
        if(EntryMissing)Item(T("快捷键不可用 · 重试","Shortcut unavailable · Retry"),RetryEntry).Enabled=!busy;
        PauseMenu(true);PauseMenu(false);
        Item(T("登录时启动","Launch at sign-in"),()=>{
            StartupSetting.Set(!StartupSetting.Enabled);view.StartupApplied(StartupSetting.Enabled);
        }).Checked=StartupSetting.Enabled;
        ExtraMenu();
        menu.Items.Add(new F.ToolStripSeparator());
        Item(T("退出","Quit"),delegate{if(!busy){quit=true;Application.Current.Shutdown();}}).Enabled=!busy;
    }
    void Tick(object sender,EventArgs e){
        view.ExpireFeedback(DateTime.UtcNow);
        if(show.WaitOne(0))Open();
        if(pendingReturn!=null && retryReturn.TryFinish()){
            retryReturn=null;
            var finish=pendingReturn;pendingReturn=null;finish();
        }
        PruneDaily();
        ServeCommand();
        if(busy)return;
        ExtrasTick();
        CheckUpdateSchedule();
        if(auto.HotkeysUntil!=DateTime.MinValue && !auto.HotkeysPaused){
            auto.HotkeysUntil=DateTime.MinValue;
            try{Bind(current);}catch(Exception ex){view.Text("Notice",ex.Message);Open();}
        }
        if(win.IsVisible && win.IsEnabled && !editing)view.RefreshScreens();
        if(win.IsVisible){
            var now=DateTime.Now;
            if(minute!=now.Minute){minute=now.Minute;view.UpdatePreview();}
            else view.UpdateClock(now);
        }
        UpdateStatus();
        auto.Tick(current,win.IsVisible||menu.Visible||editing||!win.IsEnabled,
            ()=>icon.ShowBalloonTip(10000,"NotYourPC",T("10 秒后进入离席保护，移动鼠标即可取消。","Protecting in 10 seconds. Move mouse to cancel."),F.ToolTipIcon.Info),
            ()=>{if(!busy&&!win.IsVisible&&!menu.Visible)Begin(current,false);},Post);
    }
    string bound;
    void Bind(Options o){
        gesture.Reset();poll.Stop();
        if(o.PollEntry || auto.HotkeysPaused){
            if(id!=0)Native.UnregisterHotKey(hwnd,id);
            id=0;bound=null;
            if(!auto.HotkeysPaused)poll.Start();
            return;
        }
        if(bound==o.Entry && id!=0)return;
        int next=id==10?11:10;
        if(!Native.RegisterHotKey(hwnd,next,o.EntryModifiers|0x4000,o.EntryKey))
            throw new InvalidOperationException(T("快捷键已占用，请更换。","Shortcut unavailable."));
        if(id!=0)Native.UnregisterHotKey(hwnd,id);
        id=next;bound=o.Entry;
    }
    bool Save(){
        editing=true;
        try{
            var o=view.Read();o.Validate();VerifySave(o);
            bool was=StartupSetting.Enabled;
            try {
                Bind(o);
                if(was!=view.Startup)StartupSetting.Set(view.Startup);
                Preferences.Store(o);
            }catch{
                if(was!=StartupSetting.Enabled)StartupSetting.Set(was);
                Bind(current);throw;
            }
            if(!o.Count)last="";
            if(current.AutoUpdate!=o.AutoUpdate || current.PreviewUpdates!=o.PreviewUpdates)ResetUpdates();
            current=o;auto.Restart();AfterSave();Refresh(current,view.Index);
            return true;
        }catch(Exception ex){MessageBox.Show(win,ex.Message,"NotYourPC");return false;}
        finally{editing=false;}
    }
    IntPtr WatchKey(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x312 && id!=0 && bound==current.Entry && w.ToInt32()==id){
            handled=true;
            if(!busy && !editing && !auto.HotkeysPaused && win.IsEnabled)Begin(current,false,shortcut:true);
        }
        return IntPtr.Zero;
    }
    void Begin(Options o,bool trial,System.Diagnostics.Process task=null,bool remote=false,bool shortcut=false){
        if(busy||editing||(!win.IsVisible && cooldown.ElapsedMilliseconds<550)){if(task!=null)task.Dispose();if(remote)throw new InvalidOperationException();return;}
        try{o.Validate();ValidateStart(o,trial);}
        catch(Exception ex){if(task!=null)task.Dispose();if(remote)throw;MessageBox.Show(win,ex.Message,"NotYourPC");return;}
        var playerWindow=DouyinLease.AllowShortcut(o,shortcut,trial)?DouyinLease.Foreground():IntPtr.Zero;
        bool visible=win.IsVisible;busy=true;poll.Stop();gesture.Reset();auto.Restart();win.Hide();
        YieldEntry(o);
        var selected=o.Copy();
        ThreadPool.QueueUserWorkItem(delegate{
            string result;SessionEnd end;RecoveryPending waiting=null;
            int verified=0;SessionTime timing=new SessionTime();
            try{result=Session.Run(selected,trial,out verified,out timing,out end,out waiting,task,playerWindow);}
            catch(Exception ex){end=SessionEnd.Error;result=selected.T("保护失败  ","Protection failed  ")+ex.Message;}
            finally{if(task!=null)task.Dispose();}
            Action finish=delegate{Complete(selected,trial,visible,end,result,timing,verified);};
            Post(delegate{if(waiting!=null){retryReturn=waiting;pendingReturn=finish;}else finish();});
        });
    }
    // The cover must be able to register the same chord, including during
    // a trial with different draft keys. Keep unrelated bindings reserved.
    void YieldEntry(Options selected){
        if(id==0 || !current.SameChord(selected))return;
        Native.UnregisterHotKey(hwnd,id);id=0;bound=null;
    }
    void ResumeEntry(){
        if(auto.HotkeysPaused)return;
        try{Bind(current);}catch(InvalidOperationException ex){view.Text("Notice",ex.Message);}
    }
    void Complete(Options selected,bool trial,bool visible,SessionEnd end,string result,SessionTime timing,int verified){
        busy=false;cooldown.Restart();gesture.Reset();auto.Restart();
        ResumeEntry();
        bool failed=!SessionState.Success(end);
        last=result;
        if(failed)alert=result;
        if(trial && verified!=0 && end==SessionEnd.Returned){
            string pair=selected.Pin+selected.Recovery;
            if(confirmed!=pair){confirmed=pair;approved=0;}
            approved|=verified;
        }
        if(!trial && selected.History && end!=SessionEnd.Error)History.Save(selected,result,timing);
        // A preview can opt out, but a draft alone cannot consent to disk logging.
        if(selected.Diagnostics && (!trial || current.Diagnostics))Records.Add("diagnostics.txt",(trial?"trial":"session")+" "+(selected.Overlay?"overlay":"isolated")+" "+(failed?"error "+end:"finished"));
        SessionEnded(selected,trial,failed,result);
        view.Report(last);UpdateStatus();
        if(visible || trial || failed)Open();
        if(failed)view.Show(5);
        else if(trial && verified!=0 && end==SessionEnd.Returned && selected.Pin!=current.Pin){
            view.Text("Notice",approved==3?T("密码和恢复码已验证，可以保存。","PIN and recovery code verified. Ready to save."):
                approved==1?T("再测试一次，请用恢复码返回。","Test again with the recovery code."):
                            T("再测试一次，请用返回密码返回。","Test again with the PIN."));
        }
    }
    public void Dispose(){
        disposed=true;ResetUpdates();clock.Stop();channel.Dispose();poll.Stop();if(id!=0)Native.UnregisterHotKey(hwnd,id);
        icon.Visible=false;menu.Dispose();icon.Dispose();view.Dispose();StopExtras();
    }

    partial void InitializeExtras();
    partial void StopExtras();
    partial void ExtraMenu();
    partial void ExtrasTick();
    string confirmed;
    int approved;
    void VerifySave(Options o){
        if(o.Pin!="" && (o.Pin!=current.Pin||o.Recovery!=current.Recovery) && (confirmed!=o.Pin+o.Recovery || approved!=3))
            throw new InvalidOperationException(T("请在「进入与返回 → 返回」点两次「测试返回」，分别用新密码和恢复码提前返回。","Complete two trials, one with the PIN and one with the recovery code."));
    }
    partial void ValidateStart(Options o,bool trial);
    partial void AfterSave();
    partial void SessionEnded(Options o,bool trial,bool failed,string result);
}
internal static class Program {
    [STAThread] static int Main(string[] args) {
        try{
            if(args.Length==3 && args[0]=="--cover")return Cover.Start(args[1],int.Parse(args[2]));
            if(args.Length>0 && args[0]=="--apply-update")return UpdateInstall.Apply(args);
            bool restart=UpdateInstall.RestartArgs(args);
            if(!restart && args.Length>0 && args[0]!="--tray")return Remote.Send(args);
            bool fresh;
            EventWaitHandle legacy;
            if(EventWaitHandle.TryOpenExisting(@"Local\AwayLock_Show_v1",out legacy)){
                legacy.Dispose();
                MessageBox.Show("请先从托盘退出 AwayLock，避免快捷键冲突。\nExit AwayLock from the tray first.","NotYourPC");return 2;
            }
            // Keep the existing single-instance signal so either version sees the other.
            using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\dontouchmypc_Show_v1",out fresh)){
                if(!fresh){show.Set();return 0;}
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                using(var tray=new Tray(args.Length>0 && args[0]=="--tray",show)){
                    if(restart)app.Dispatcher.BeginInvoke(new Action(delegate{tray.FinishUpdate(args);}));
                    app.Run();
                }
            }
            return 0;
        }catch(Exception e){if(!UpdateInstall.RestartArgs(args) && (args.Length==0 || args[0]!="--cover"))MessageBox.Show(e.Message,"NotYourPC");return 1;}
    }
}
}
