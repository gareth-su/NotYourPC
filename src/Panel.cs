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
using System.Collections.Generic;
using System.Linq;

namespace NotYourPC {
internal sealed partial class PanelView:IDisposable {
    public const int W=1024,H=732;
    public readonly Grid Root;
    readonly Options o;
    public Action CheckSystem;
    readonly List<Button> buttons=new List<Button>();
    readonly List<string> labels=new List<string>(),hints=new List<string>();
    readonly Dictionary<string,FrameworkElement> fields=new Dictionary<string,FrameworkElement>();
    readonly Image preview=new Image{Stretch=Stretch.Uniform};
    readonly TextBlock detail=new TextBlock(),recent=new TextBlock();
    readonly TextBlock diag=new TextBlock();
    StackPanel page,group;
    D.Bitmap image;
    string loaded="";
    DateTime loadedAt;
    bool building=true;
    public bool Startup;
    bool dirty,activeStartup;
    Options active;
    // Every option field is a scalar or immutable string. Compare the draft to
    // the running settings, including after an import or preset replacement.
    static readonly FieldInfo[] settings=typeof(Options).GetFields(BindingFlags.Public|BindingFlags.Instance);
    internal void SetBaseline(Options saved,bool startup){
        active=saved.Copy();active.UpgradeKeys();
        StartupApplied(startup,false);
    }
    internal void StartupApplied(bool enabled,bool update=true){
        activeStartup=enabled;
        if(update)SetStartup(enabled);
        CheckChanges();
    }
    void CheckChanges(){
        Dirty=Startup!=activeStartup || settings.Any(f=>!Object.Equals(f.GetValue(o),f.GetValue(active)));
    }
    internal bool ReviewRequired;
    public bool Dirty {
        get{return dirty;}
        set{
            dirty=value;
            if(updateStatus!=null)RefreshUpdateDraft();
            C<Button>("Save").Visibility=value || ReviewRequired?Visibility.Visible:Visibility.Collapsed;
            C<StackPanel>("DraftBar").Visibility=value?Visibility.Visible:Visibility.Collapsed;
            C<Button>("Go").Content=value?T("保存并保护","Save & protect"):T("立即保护","Protect now");
        }
    }
    public Action<Options> Replace;
    public int Index {get;private set;}
    public static readonly int[] Mods={3,6,5};
    public T C<T>(string id) where T:FrameworkElement{return (T)(fields.ContainsKey(id)?fields[id]:Root.FindName(id));}
    DateTime clearNoticeAt=DateTime.MaxValue;
    public void Text(string id,string value){
        var field=C<TextBlock>(id);field.Text=value;
        if(id=="Notice"){field.Visibility=String.IsNullOrEmpty(value)?Visibility.Collapsed:Visibility.Visible;clearNoticeAt=DateTime.MaxValue;}
    }
    public void Feedback(string value){Text("Notice",value);clearNoticeAt=DateTime.UtcNow.AddSeconds(3);}
    public void ExpireFeedback(DateTime now){if(clearNoticeAt<=now)Text("Notice","");}
    public Options Read(){return o.Copy();}
    readonly bool english;
    public string T(string zh,string en){return english?en:zh;}
    internal Brush Tone(string key){return (Brush)Root.Resources[key];}
    static Brush B(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    Brush Sub {get{return (Brush)Root.Resources["Sub"];}}
    internal static bool SystemDark(Func<object> read){
        try{object value=read();return value is int && (int)value==0;}
        catch(UnauthorizedAccessException){return false;}
        catch(System.Security.SecurityException){return false;}
        catch(IOException){return false;}
    }
    bool SystemUsesDark {get {
        return SystemDark(()=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1));
    }}
    public PanelView(Options opt,bool startup,string last="",int sceneIndex=0){
        SceneIndex=sceneIndex;english=opt.English;
        o=opt.Copy();o.UpgradeKeys();Startup=startup;
        using(var x=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))Root=(Grid)XamlReader.Load(x);
        Root.Width=W;Root.Height=H;
        PrepareTheme();
        SetBaseline(o,startup);
        C<Button>("Minimize").Content=Symbol("minus",16);
        C<Button>("Hide").Content=Symbol("close",16);
        Text("DraftLabel",T("未保存","Unsaved"));
        C<Button>("Minimize").ToolTip=T("最小化到托盘","Minimize to tray");
        C<Button>("Hide").ToolTip=T("隐藏到托盘","Hide to tray");
        foreach(string id in new[]{"Minimize","Hide"})System.Windows.Automation.AutomationProperties.SetName(C<Button>(id),C<Button>(id).ToolTip.ToString());
        C<Button>("Revert").Content=T("放弃更改","Discard edits");
        C<Button>("Revert").ToolTip=T("恢复正在使用的设置，已存入的场景不变。","Restore active settings. Stored presets stay unchanged.");
        C<Button>("Try").Content=T("全屏预览","Full-screen preview");
        C<Button>("Save").Content=T("保存","Save");
        C<Button>("Try").ToolTip=T("使用当前设置，15 秒后自动返回。不会保存更改。","Try these settings without saving. Returns after 15 seconds.");
        Overview();Protection();
        Page("layers",T("场景预设","Presets"));IndexLabel("场景 空位 预设 存入 新建 自定义 presets slots");ScenePicker();
        Energy();Automation();Reports();Tools();
        SetupNavigation();building=false;Report(last);Show(0);
    }
    public void Report(string last){
        detail.Text=String.IsNullOrEmpty(last)?T("暂无离席报告","No recent sessions"):last;
        RefreshRecords();
    }
    public void RefreshRecords(){
        recent.Text=History.Read(o);
        if(recent.Text=="")recent.Text=T("没有已保存的离席记录。","No saved reports.");
    }
    readonly List<List<string>> tabs=new List<List<string>>();
    readonly List<List<StackPanel>> parts=new List<List<StackPanel>>();
    public int Section {get;private set;}
    internal int SectionCount(int index){return parts[index].Count;}
    Border Group(string title){
        IndexLabel(title);
        group=new StackPanel();
        bool first=page.Children.Count==0;
        var content=new StackPanel();
        if(title!="")content.Children.Add(new TextBlock{Text=title,FontSize=16,FontWeight=FontWeights.SemiBold,
            TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)});
        content.Children.Add(new Border{Child=group});
        var section=new Border{BorderBrush=Tone("Line"),BorderThickness=new Thickness(0,first?0:1,0,0),
            Padding=new Thickness(0,first?22:20,0,16),Child=content};
        page.Children.Add(section);return section;
    }
    void Help(string line){var t=new TextBlock{Text=line};Line(t);}
    void Line(TextBlock t){
        t.TextWrapping=TextWrapping.Wrap;t.FontSize=13;t.LineHeight=21;t.Foreground=Sub;
        t.Margin=new Thickness(0,3,0,4);group.Children.Add(t);
    }
    static Button Btn(string text,Action action,string icon=null){
        var b=new Button{Content=text,Margin=new Thickness(0,5,8,5)};
        if(icon!=null)b.Tag=Symbol(icon,16,8);
        b.Click+=delegate{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"NotYourPC");}};return b;
    }
    void Buttons(params Button[] items){
        var wrap=new WrapPanel();
        foreach(var b in items){IndexLabel(b.Content as string);wrap.Children.Add(b);}
        group.Children.Add(wrap);
    }
    void Row(string label,FrameworkElement field){
        IndexLabel(label);
        var row=new DockPanel{MinHeight=51};
        if(!(field is Button))System.Windows.Automation.AutomationProperties.SetName(field,label);
        DockPanel.SetDock(field,Dock.Right);field.VerticalAlignment=VerticalAlignment.Center;
        row.Children.Add(field);
        row.Children.Add(new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,12,0)});
        group.Children.Add(row);
    }
    void Change(){
        if(building)return;
        Inspect("");
        if(clearNoticeAt!=DateTime.MaxValue)Text("Notice","");
        CheckChanges();
        UpdatePreview();
    }
    CheckBox Toggle(string id,string label,bool value,Action<bool> apply){
        IndexLabel(label);
        var b=new CheckBox{Content=label,IsChecked=value};
        b.Click+=delegate{apply(b.IsChecked==true);Change();};
        group.Children.Add(b);fields[id]=b;return b;
    }
    ComboBox Pick(string id,string label,string[] values,int index,Action<int> apply,int width=200){
        var c=new ComboBox{Width=width,ItemsSource=values,SelectedIndex=index,MaxDropDownHeight=255};
        c.SelectionChanged+=delegate{if(!refreshing && c.SelectedIndex>=0){apply(c.SelectedIndex);Change();}};
        Row(label,c);fields[id]=c;fields[id+"Row"]=(DockPanel)c.Parent;return c;
    }
    void Number(string id,string label,int[] values,int v,string suffix,string zero,Action<int> apply){
        if(!values.Contains(v))values=values.Concat(new[]{v}).OrderBy(x=>x).ToArray();
        Pick(id,label,values.Select(x=>x==0?zero:x+suffix).ToArray(),Array.IndexOf(values,v),i=>apply(values[i]));
    }
    Button ModeButton(string id,string icon,string label,string hint,Action action){
        var b=Btn(label,action);
        b.Margin=new Thickness(0);b.Padding=new Thickness(18,16,18,16);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.VerticalContentAlignment=VerticalAlignment.Top;
        var panel=new StackPanel();
        var header=new DockPanel();
        var check=new Border{UseLayoutRounding=false,Width=18,Height=18,VerticalAlignment=VerticalAlignment.Center,CornerRadius=new CornerRadius(10),
            BorderThickness=new Thickness(1),Child=Symbol("check",13,0,Tone("AccentInk"))};
        DockPanel.SetDock(check,Dock.Right);header.Children.Add(check);fields[id+"Check"]=check;
        header.Children.Add(Symbol(icon,20,10));
        header.Children.Add(new TextBlock{Text=label,FontWeight=FontWeights.SemiBold,FontSize=15,TextWrapping=TextWrapping.Wrap});
        panel.Children.Add(header);
        panel.Children.Add(new TextBlock{Text=hint,FontSize=13,Margin=new Thickness(0,9,0,0),LineHeight=20,TextWrapping=TextWrapping.Wrap,Foreground=Sub});
        b.Content=panel;fields[id]=b;
        System.Windows.Automation.AutomationProperties.SetName(b,label);
        System.Windows.Automation.AutomationProperties.SetHelpText(b,hint);
        IndexLabel(label);
        return b;
    }
    void SelectMode(string id,bool active){
        var b=C<Button>(id);var check=C<Border>(id+"Check");
        b.BorderBrush=check.BorderBrush=active?Tone("Ink"):Tone("Edge");
        b.Background=active?Tone("Sidebar"):Tone("Paper");
        check.BorderThickness=new Thickness(active?0:1);
        check.Background=active?Tone("Accent"):Brushes.Transparent;
        check.Child.Visibility=active?Visibility.Visible:Visibility.Hidden;
        System.Windows.Automation.AutomationProperties.SetItemStatus(b,active?T("当前","Selected"):"");
    }
    void UpdateMode(){
        SelectMode("Isolate",!o.Overlay);SelectMode("Engine",o.Overlay);
        C<TextBlock>("PinLimit").Visibility=o.Pin==""?Visibility.Collapsed:Visibility.Visible;
    }
    void ChooseEngine(bool overlay){
        if(o.Overlay==overlay || (overlay && o.Pin!=""))return;
        o.Overlay=overlay;
        o.ClickThrough=o.Capture=false;
        C<CheckBox>("Click").IsChecked=C<CheckBox>("Capture").IsChecked=false;
        Change();
    }
    void Protection(){
        Page("shield",T("离席保护","Protection"));
        Tab(T("保护方式","Method"),"独立桌面 桌面遮罩 AI Computer Use Codex overlay 遮罩 截图 透明 鼠标 点击共享");
        Group("");
        var choices=new Grid{Margin=new Thickness(0,0,0,10)};
        choices.ColumnDefinitions.Add(new ColumnDefinition());
        choices.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(14)});
        choices.ColumnDefinitions.Add(new ColumnDefinition());
        var isolate=ModeButton("Isolate","shield",T("独立桌面","Isolated desktop"),
            T("键鼠无法操作原窗口。\n适合下载、编译和 Codex 后台任务。","Switch desktops to keep input away from your windows while background tasks run."),()=>{
            ChooseEngine(false);
        });
        var overlay=ModeButton("Engine","overlay",T("桌面遮罩","Overlay"),
            T("适合需要前台交互的任务。\n键盘仍能操作原窗口。","Keep apps in the foreground. Keystrokes still reach the original window."),()=>ChooseEngine(true));
        Grid.SetColumn(overlay,2);choices.Children.Add(isolate);choices.Children.Add(overlay);group.Children.Add(choices);
        var limit=new TextBlock{Text=T("要使用遮罩，请先在「进入与返回 → 返回」中关闭密码。","Turn off the PIN in Entry & return → Return to use the overlay.")};fields["PinLimit"]=limit;Line(limit);
        fields["OverlaySettings"]=Group(T("遮罩选项","Overlay options"));
        var switcher=new TextBlock{Text=SwitcherRisk};
        fields["SwitcherWarning"]=switcher;Line(switcher);switcher.Foreground=Tone("Warn");
        Toggle("Capture",T("允许截图工具看到原桌面","Reveal the desktop to compatible capture tools"),o.Capture,b=>o.Capture=b);
        var warning=new TextBlock{Text=T("录屏、共享屏幕或远程连接时，别人可能看到遮罩下的桌面。","Recordings, screen sharing and remote sessions may reveal your desktop.")};
        fields["CaptureWarning"]=warning;Line(warning);warning.Foreground=Tone("Warn");
        Toggle("Click",T("允许鼠标操作原窗口","Allow clicks through the overlay"),o.ClickThrough,b=>o.ClickThrough=b);
        Number("Opacity",T("遮罩不透明度","Overlay opacity"),new[]{35,50,65,80,90,100},o.Opacity,"%","",i=>o.Opacity=i);
        Help(T("不透明度低于 100% 时，原画面会透出来。其他窗口可能盖住遮罩。","Opacity below 100% reveals content. Other windows can cover the overlay."));
        Group(T("保护画面","Cover"));
        var edit=Btn(T("调整画面","Edit cover"),()=>Show(1,1,0),"screen");
        edit.HorizontalAlignment=HorizontalAlignment.Left;
        CoverPicker("MethodMode",T("样式","Style"),200);
        group.Children.Add(edit);
        AttachPreview();
        Visual();ShortcutPages();
    }

    void Visual(){
        Tab(T("保护画面","Cover"),"屏幕外观 预览 preview appearance");
        var parent=page;
        var pages=new TabControl{Style=Look("SubTabs")};
        fields["CoverTabs"]=pages;nested.Add(parent,pages);
        System.Windows.Automation.AutomationProperties.SetName(pages,tabs.Last().Last());
        parent.Children.Add(pages);
        SubTab(pages,T("样式","Style"),"screen","纯黑 纯色 黑屏 自定义图片 图片 轮播 custom image photo slideshow 渐隐 时钟 仅留言 预览 色盘 字体 字号 文字 颜色 fade black style preview solid color clock font message");
        StyleEditor();
        ExtraVisual(pages);
        pages.SelectedIndex=0;
        pages.SelectionChanged+=(sender,args)=>{
            if(args.OriginalSource!=pages || building)return;
            editingTextColor=false;
            UpdatePreview();
        };
        page=parent;
    }
    void Energy(){
        Page("power",T("电源与声音","Power & audio"),T("离席期间生效，不更改 Windows 电源计划。","Temporary requests only. Your Windows power plan stays unchanged."));
        Tab(T("电源","Power"));
        Group("");
        Toggle("Awake",T("阻止因空闲进入睡眠","Prevent idle sleep"),o.Awake,b=>o.Awake=b);
        Toggle("AC",T("仅在接通电源时启用","Only when plugged in"),o.AcOnly,b=>o.AcOnly=b);
        string minute=T(" 分钟"," min");
        Number("Limit",T("防止睡眠的最长时间","Total limit from start"),new[]{0,15,30,60,120,180,360,720,1440},o.KeepMinutes,minute,T("直到返回","Until return"),i=>o.KeepMinutes=i);
        Number("DC",T("使用电池时的最长时间","Battery cap from start"),new[]{0,5,10,15,30,60,120},o.BatteryMinutes,minute,T("不限","No extra cap"),i=>o.BatteryMinutes=i);
        Number("Floor",T("电量降至此值时允许睡眠","Allow sleep at or below"),new[]{0,5,10,15,20,30,40,50},o.BatteryFloor,"%","—",i=>o.BatteryFloor=i);
        Help(T("时限从离席时算起。到期后仍遮挡屏幕。合盖、主动睡眠或电量过低可能中断任务。","Limits start when you leave. The cover stays when time runs out. Closing the lid, manual sleep or low battery can interrupt tasks."));
        Tab(T("息屏","Display"));
        Group("");
        Number("Off",T("无输入后关闭显示器","Turn display off after"),new[]{0,10,30,60,120,300,600,900,1800},o.MonitorSeconds,T(" 秒"," s"),T("遵循系统","System setting"),i=>o.MonitorSeconds=i);
        Help(T("预览时不会关闭显示器。唤醒后仍需解除保护，不支持息屏的设备会保持黑屏。","Trials never turn displays off. Wake still requires a return gesture. Unsupported devices stay black."));
        Tab(T("声音与通知","Audio & alerts"));ExtraAudio();
    }
    void Automation(){
        Page("timer",T("自动离席","Automation"),T("自动离席前 10 秒提醒，移动鼠标或按键即可取消。","Move the mouse or press a key during the 10-second warning to cancel."));
        Tab(T("触发条件","Triggers"));
        Group("");
        IdlePicker("Idle",T("空闲时间","Idle time"));
        Toggle("Schedule",T("每天定时进入","Daily schedule"),o.Schedule>=0,b=>o.Schedule=b?C<ComboBox>("Hour").SelectedIndex*60+C<ComboBox>("Minute").SelectedIndex:-1);
        int time=o.Schedule<0?720:o.Schedule;
        Pick("Hour",T("小时","Hour"),Enumerable.Range(0,24).Select(i=>i.ToString("00")).ToArray(),time/60,i=>{if(o.Schedule>=0)o.Schedule=i*60+o.Schedule%60;});
        Pick("Minute",T("分钟","Minute"),Enumerable.Range(0,60).Select(i=>i.ToString("00")).ToArray(),time%60,i=>{if(o.Schedule>=0)o.Schedule=o.Schedule/60*60+i;});
        Group(T("以下情况跳过","Skip automatic entry"));
        Toggle("SkipFull",T("全屏或演示时","During full screen or presentation"),o.SkipFull,b=>o.SkipFull=b);
        Toggle("SkipMedia",T("系统媒体播放或前台抖音有声时","System playback or audible foreground Douyin"),o.SkipMedia,b=>o.SkipMedia=b);
        Help(T("设置窗口打开时也会跳过。可在托盘菜单暂停自动离席。","Opening settings also skips automatic entry. Pause it from the tray menu."));
        Tab(T("登录启动","Sign-in"),"开机自启 自启动 自动启动 startup launch");Group("");
        Toggle("Auto",T("登录 Windows 时启动","Start in tray at sign-in"),Startup,SetStartup);
        Help(T("登录后只在后台运行。移动程序后需重新设置。","Keep the app in place. Sign-in starts the tray only."));
    }
    void Reports(){
        Page("report",T("离席报告","Reports"),T("活动次数不代表有人操作过电脑。不会记录输入内容。","Activity does not identify a person. No keystroke contents are stored."));
        Tab(T("最近一次","Latest"));
        Group("");
        var report=new DockPanel();
        var history=Symbol("history",22,14,Sub);history.VerticalAlignment=VerticalAlignment.Top;history.Margin=new Thickness(0,4,14,0);
        report.Children.Add(history);
        detail.TextWrapping=TextWrapping.Wrap;detail.LineHeight=23;detail.VerticalAlignment=VerticalAlignment.Center;
        report.Children.Add(detail);
        group.Children.Add(new Border{Background=Tone("Sidebar"),CornerRadius=new CornerRadius(12),Padding=new Thickness(18,16,18,16),
            Child=report,Margin=new Thickness(0,0,0,4)});
        Group(T("记录选项","Recording"));
        Toggle("Count",T("统计输入活动时间与次数","Count input episodes and times"),o.Count,b=>o.Count=b);
        Toggle("History",T("在本机保存离席报告","Save reports locally"),o.History,b=>o.History=b);
        Number("Days",T("保留期限","Retention"),new[]{1,3,7,14,30,60,90},o.Retention,T(" 天"," days"),"",i=>o.Retention=i);
        Tab(T("本地历史","History"));
        Group("");Line(recent);
        var clear=Btn(T("清空报告和诊断记录","Clear reports and diagnostics"),()=>{
            if(MessageBox.Show(Window.GetWindow(Root),T("清空所有本地记录？","Clear local records?"),"NotYourPC",
                MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes){
                ClearReports();
            }
        });
        clear.Tag=Symbol("trash",16,8);clear.Foreground=Tone("Danger");Buttons(clear);
    }
    internal void ClearReports(){
        try{Records.Clear();}
        catch{
            RefreshRecords();
            Text("Notice",T("未能清空全部记录，请检查文件权限或占用后重试。","Some records remain. Check file access and retry."));
            throw;
        }
        Report("");
        if(Cleared!=null)Cleared();
        Feedback(T("已清空报告和诊断记录","Reports and diagnostics cleared."));
    }
    public Action Cleared;
    public void Inspect(string text){diag.Text=text;diag.Visibility=String.IsNullOrEmpty(text)?Visibility.Collapsed:Visibility.Visible;}
    void Tools(){
        Page("sliders",T("偏好设置","Preferences"),T("离席保护仅防随手偷看。重要资料请使用系统身份验证。","For casual privacy only. Use Windows authentication for sensitive work."));
        Tab(T("自检与日志","Checks & logs"));
        Group("");
        var run=Btn(T("运行自检","Run checks"),()=>{if(CheckSystem!=null)CheckSystem();});
        run.Tag=Symbol("pulse",17,8);Buttons(run);
        Line(diag);Inspect("");
        Group(T("诊断","Diagnostics"));
        Toggle("Log",T("保存本地诊断记录","Save local diagnostics"),o.Diagnostics,b=>o.Diagnostics=b);
        ExtraTools();
        Tab(T("软件外观","Appearance"),"浅色 深色 主题 语言 dark light theme language");
        Group("");
        ThemePicker();
        Pick("Language","语言 / Language",new[]{"简体中文","English"},o.English?1:0,i=>o.English=i==1);
        About();
    }
    void Enabled(string id,bool on){
        var el=fields[id];el.IsEnabled=on;
    }
    bool refreshing;
    public void UpdatePreview(){
        if(refreshing)return;
        refreshing=true;
        try{RefreshControls();}finally{refreshing=false;}
    }
    void RefreshControls(){
        UpdateOverview();
        fields["OverlaySettings"].Visibility=o.Overlay?Visibility.Visible:Visibility.Collapsed;
        UpdateKeys();
        ShowField("CaptureWarning",o.Overlay && o.Capture);
        Enabled("Click",o.Overlay);Enabled("Opacity",o.Overlay);Enabled("Capture",o.Overlay);Enabled("Engine",o.Pin=="");
        Enabled("AC",o.Awake);Enabled("Limit",o.Awake);Enabled("DC",o.Awake&&!o.AcOnly);Enabled("Floor",o.Awake&&!o.AcOnly);
        Enabled("Hour",o.Schedule>=0);Enabled("Minute",o.Schedule>=0);Enabled("Days",o.History);
        C<DockPanel>("HourRow").Visibility=C<DockPanel>("MinuteRow").Visibility=o.Schedule>=0?Visibility.Visible:Visibility.Collapsed;
        ExtraPreview();
        if(!(Index==1 && (Section==1 || Section==0)) && !(Index==0 && o.PictureCover))return;
        try{
            if(o.UseOverlayImage && !o.PictureCover){
                preview.Source=null;caption.Text=T("请选择图片","Choose an image");return;
            }
            string path=o.DisplayImage;
            DateTime modified=path==""?DateTime.MinValue:File.GetLastWriteTimeUtc(path);
            if(loaded!=path || loadedAt!=modified){
                if(image!=null)image.Dispose();image=null;loaded="";loadedAt=modified;
                if(path!=""){
                    try{image=Artwork.Load(path);loaded=path;}
                    catch{
                        if(!o.PictureCover)throw;
                        caption.Text=T("图片无法读取，将显示黑色","Image unavailable. Black fallback.");
                        modeNote.Visibility=Visibility.Visible;
                        modeNote.Text=T("图片无法读取，将显示黑色。","Image unavailable. Black fallback. ")+modeNote.Text;
                    }
                }
            }
            // Draw into a bounded preview buffer. Avoid a PNG encode/decode for each slider step.
            const int width=800,height=500;
            using(var bitmap=new D.Bitmap(width,height,D.Imaging.PixelFormat.Format32bppPArgb)){
                var area=new D.Rectangle(0,0,width,height);
                using(var g=D.Graphics.FromImage(bitmap)){
                    g.Clear(D.Color.Black);int style=ScreenPlan.Get(o,ScreenPlan.Identity(F.Screen.PrimaryScreen));
                    Artwork.Paint(g,area,o,1,DateTime.Now,0,image,style);
                    if(style==5 && o.Overlay)g.Clear(D.Color.FromArgb(57,59,95));
                }
                var data=bitmap.LockBits(area,D.Imaging.ImageLockMode.ReadOnly,D.Imaging.PixelFormat.Format32bppPArgb);
                try{
                    var frame=preview.Source as WriteableBitmap;
                    if(frame==null)frame=new WriteableBitmap(width,height,96,96,PixelFormats.Pbgra32,null);
                    frame.WritePixels(new Int32Rect(0,0,width,height),data.Scan0,data.Stride*height,data.Stride);
                    preview.Source=frame;
                }finally{bitmap.UnlockBits(data);}
            }
        }catch{preview.Source=null;Text("Notice",T("无法加载背景，请重新选择。","Select a readable image."));}
    }
    public void Dispose(){if(image!=null)image.Dispose();}
    partial void ExtraPreview();
    partial void ExtraAudio();
    partial void ExtraTools();
    partial void EditPin(bool remove);
}
}
