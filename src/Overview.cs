using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using F=System.Windows.Forms;

namespace dontouchmypc {
internal sealed partial class PanelView {
    readonly TextBlock modeNote=new TextBlock(),caption=new TextBlock(),entryValue=new TextBlock(),returnValue=new TextBlock();
    readonly RotateTransform second=new RotateTransform(0,129,129);
    string displayedMinute="";

    void BuildDial(){
        var face=C<Grid>("Dial");
        var marks=new DrawingGroup();
        using(var dc=marks.Open()){
            var minor=new Pen(Tone("Tick"),1.35){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            var major=new Pen(Tone("Index"),2.05){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            for(int i=0;i<60;i++){
                dc.PushTransform(new RotateTransform(i*6,129,129));
                bool hour=i%5==0;
                dc.DrawLine(hour?major:minor,new Point(129,4),new Point(129,hour?15:10));
                dc.Pop();
            }
        }
        face.Background=new DrawingBrush(marks){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,258,258)};
        face.Children.Add(new System.Windows.Shapes.Line{X1=129,X2=129,Y1=4,Y2=18,Stroke=Tone("Second"),StrokeThickness=3,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,RenderTransform=second});
    }
    internal void UpdateClock(DateTime now){
        if(Index!=0)return;
        double angle=now.Second*6;
        if(second.Angle!=angle)second.Angle=angle;
        var time=now.ToString(o.Twelve?"h:mm tt":"HH:mm",CultureInfo.InvariantCulture);
        string stamp=now.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+time;
        if(displayedMinute==stamp)return;
        displayedMinute=stamp;
        var locale=CultureInfo.GetCultureInfo(english?"en-US":"zh-CN");
        Text("TodayLabel",now.ToString(T("M月d日   dddd","ddd, MMM d"),locale));
        Text("Time",time);
        C<TextBlock>("Time").FontSize=o.Twelve?39:60;
        C<ContentControl>("SunMoon").Content=Symbol(now.Hour>=6 && now.Hour<18?"sun":"moon",23,0,Tone("Second"));
    }
    void ArrangeShell(){
        bool preview=Index==1 && (Section==1 || Section==2);
        C<Border>("Foot").Visibility=preview?Visibility.Visible:Visibility.Collapsed;
        C<Button>("Try").Content=Section==2?T("测试返回","Test return"):T("全屏预览","Full-screen preview");
        C<Button>("Save").Visibility=Dirty || ReviewRequired?Visibility.Visible:Visibility.Collapsed;
    }
    int[] idleValues={0,1,3,5,10,15,20,30,45,60,90,120};
    void IdlePicker(string id,string label){
        if(!idleValues.Contains(o.Idle))idleValues=idleValues.Concat(new[]{o.Idle}).OrderBy(v=>v).ToArray();
        Number(id,label,idleValues,o.Idle,T(" 分钟"," min"),T("关闭","Off"),i=>o.Idle=i);
    }
    public void SetStartup(bool enabled){
        Startup=enabled;
        C<CheckBox>("Auto").IsChecked=C<CheckBox>("HomeAuto").IsChecked=enabled;
    }
    void EngineSwitch(){
        var grid=new Grid();
        for(int i=0;i<2;i++){
            bool overlay=i!=0;
            var b=Btn(overlay?T("桌面遮罩","Overlay"):T("独立桌面","Isolated desktop"),()=>ChooseEngine(overlay));
            b.Style=Look("Quiet");b.Margin=new Thickness(0);b.MinHeight=36;
            b.Padding=new Thickness(10,5,10,5);
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(b,i);grid.Children.Add(b);
            fields[overlay?"HomeOverlay":"HomeIsolate"]=b;
        }
        var edge=new Border{CornerRadius=new CornerRadius(12),Background=Tone("Sidebar"),Padding=new Thickness(4),Child=grid};
        group.Children.Add(edge);
    }
    void PaintEngine(string id,bool chosen){
        var b=C<Button>(id);
        b.Foreground=chosen?Tone("Ink"):Sub;
        b.FontWeight=chosen?FontWeights.SemiBold:FontWeights.Normal;
        b.Background=chosen?Tone("Control"):Brushes.Transparent;
        b.BorderBrush=Tone("Edge");b.BorderThickness=new Thickness(chosen?1:0);
        AutomationProperties.SetItemStatus(b,chosen?T("当前","Selected"):"");
    }
    void Overview(){
        Page("home",T("概览","Overview"));
        BuildDial();
        C<Button>("Go").Tag=Symbol("lock",17,9);
        C<Button>("Try").Tag=Symbol("play",16,8);
        var edit=C<Button>("EditCover");
        edit.Content=T("调整画面","Edit cover");
        edit.Click+=delegate{Show(1,1,0);};
        var hero=C<StackPanel>("Hero");
        ((StackPanel)hero.Parent).Children.Remove(hero);
        var desk=new Grid{Margin=new Thickness(0,16,0,0),MinHeight=364};
        desk.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(314)});
        desk.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(36)});
        desk.ColumnDefinitions.Add(new ColumnDefinition());
        desk.Children.Add(hero);
        group=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        Grid.SetColumn(group,2);desk.Children.Add(group);
        page.Children.Add(desk);

        EngineSwitch();
        modeNote.FontSize=13;modeNote.LineHeight=20;modeNote.TextWrapping=TextWrapping.Wrap;
        modeNote.Margin=new Thickness(2,8,2,2);modeNote.Foreground=Tone("Warn");
        group.Children.Add(modeNote);fields["ModeNote"]=modeNote;
        var options=new StackPanel{Margin=new Thickness(3,10,3,0)};
        group.Children.Add(options);group=options;
        CoverPicker("HomeMode",T("保护画面","Cover style"),168);
        var photo=Btn(T("更换图片","Change image"),ChooseOverlayImage,"file");
        var adjust=Btn(T("图片设置","Image settings"),()=>Show(1,1,0));
        photo.Style=adjust.Style=Look("Quiet");
        photo.Margin=adjust.Margin=new Thickness(0);
        var tools=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        fields["ImageActions"]=tools;tools.Children.Add(photo);tools.Children.Add(adjust);group.Children.Add(tools);
        C<Image>("HomePicture").SetBinding(Image.SourceProperty,new System.Windows.Data.Binding("Source"){Source=preview});
        IdlePicker("HomeIdle",T("空闲后自动离席","Protect after idle"));
        C<ComboBox>("HomeIdle").Width=168;
        Toggle("HomeAwake",T("离席时防止睡眠","Keep awake while away"),o.Awake,b=>o.Awake=b);
        Toggle("HomeAuto",T("登录 Windows 时启动","Launch at sign-in"),Startup,SetStartup);

        var heading=new DockPanel{Margin=new Thickness(0,16,0,14)};
        var sync=SyncSwitch("HomeSync");
        DockPanel.SetDock(sync,Dock.Right);heading.Children.Add(sync);
        heading.Children.Add(new TextBlock{Text=T("快捷键","Shortcuts"),FontSize=17,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center});
        page.Children.Add(new Border{BorderThickness=new Thickness(0,1,0,0),BorderBrush=Tone("Line"),Margin=new Thickness(0,28,0,0),Child=heading});
        var routes=new Grid();
        routes.ColumnDefinitions.Add(new ColumnDefinition());
        routes.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});
        routes.ColumnDefinitions.Add(new ColumnDefinition());
        routes.Children.Add(KeyLink(false,entryValue));
        var back=KeyLink(true,returnValue);Grid.SetColumn(back,2);routes.Children.Add(back);
        page.Children.Add(routes);
    }
    Button KeyLink(bool back,TextBlock value){
        var area=new DockPanel();
        var arrow=Symbol("next",16,0,Sub);DockPanel.SetDock(arrow,Dock.Right);area.Children.Add(arrow);
        area.Children.Add(Symbol(back?"return":"enter",21,12));
        area.Children.Add(new TextBlock{Text=back?T("返回桌面","Return"):T("进入保护","Enter"),VerticalAlignment=VerticalAlignment.Center});
        value.VerticalAlignment=VerticalAlignment.Center;value.TextWrapping=TextWrapping.Wrap;value.FontSize=13.5;
        var cap=new Border{Child=value,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,
            Background=Tone("Control"),CornerRadius=new CornerRadius(6),BorderBrush=Tone("Edge"),BorderThickness=new Thickness(1,1,1,2),
            Padding=new Thickness(9,3,9,4),Margin=new Thickness(9,0,10,0)};
        area.Children.Add(cap);
        var key=new Button{Content=area,HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=Tone("Sidebar"),
            BorderBrush=Tone("Line"),Padding=new Thickness(16,10,12,10),MinHeight=74};
        key.Click+=delegate{Show(1,2,back?1:0);};
        fields[back?"KeyRoute":"EntryRoute"]=key;
        return key;
    }
    void UpdateOverview(){
        UpdateClock(DateTime.Now);
        var keys=o.Copy();keys.English=english;
        returnValue.Text=keys.Leave+(o.Pin!=""?T(" + 密码"," + PIN"):"");
        entryValue.Text=keys.Entry;
        C<CheckBox>("HomeSync").IsChecked=o.Linked;
        string returning=returnValue.Text;
        string help=T("进入  ","Enter  ")+keys.Entry+T("\n返回  ","\nReturn  ")+returning+
            (o.Pin==""?T("\n长按 Esc 5 秒也可返回","\nHold Esc for 5 seconds to return"):T("\n长按 Esc 5 秒可输入密码","\nHold Esc for 5 seconds to enter your PIN"));
        foreach(bool back in new[]{false,true}){
            var route=C<Button>(back?"KeyRoute":"EntryRoute");
            route.ToolTip=help;
            AutomationProperties.SetName(route,back?T("返回桌面 ","Return ")+returning:T("进入保护 ","Enter ")+keys.Entry);
            AutomationProperties.SetHelpText(route,help);
        }
        var primary=F.Screen.PrimaryScreen;
        bool open=ScreenPlan.Visible(o,primary);
        int visible=o.Overlay?F.Screen.AllScreens.Count(s=>ScreenPlan.Visible(o,s)):0;
        string engine=!o.Overlay?T("独立桌面","Isolated desktop"):T("桌面遮罩","Overlay");
        string note="";
        if(o.Overlay){
            note=o.ClickThrough?T("本机键鼠仍能操作原窗口。","Keys and clicks reach your apps. "):
                T("键盘仍可操作原窗口。","Keystrokes reach your apps. ");
            note+=SwitcherRisk;
            if(o.Capture)note+=T("录屏或共享屏幕时，别人可能看到原桌面。"," Recordings and screen shares may reveal your desktop.");
            if(o.Opacity<100 || visible>0)note=T("部分画面可见。","Content visible. ")+note;
        }
        modeNote.Text=o.Pin!=""?T("使用遮罩前，请先关闭返回密码。","Remove the PIN before switching to the overlay."):note;
        modeNote.Visibility=modeNote.Text!=""?Visibility.Visible:Visibility.Collapsed;
        string duration=T("15 秒后自动返回，不保存更改。","Returns in 15 seconds without saving.");
        if(o.Mute || o.PauseMedia)duration+=T("会应用声音设置。"," Audio settings apply.");
        Text("Applied",engine+"   ·   "+duration+(o.Overlay?"\n"+note:""));
        C<TextBlock>("Applied").Foreground=o.Overlay?Tone("Warn"):Sub;
        UpdateMode();
        PaintEngine("HomeIsolate",!o.Overlay);PaintEngine("HomeOverlay",o.Overlay);
        if(o.Overlay){
            string purpose=o.ClickThrough && o.Capture?T("会允许 Computer Use 截图和点击。","The overlay will allow Computer Use to capture and click. "):
                o.Capture?T("截图工具可能看到原桌面。","Capture tools may see your desktop. "):
                o.ClickThrough?"":T("可在「保护方式」为 Computer Use 开启截图和点击。","For Computer Use, enable capture and mouse input separately under Method. ");
            modeNote.Text=purpose+note;
        }
        Enabled("HomeOverlay",o.Pin=="");
        UpdateCoverPickers();
        fields["ImageActions"].Visibility=C<Grid>("ImageFace").Visibility=o.PictureCover?Visibility.Visible:Visibility.Collapsed;
        C<Viewbox>("ClockFace").Visibility=o.PictureCover?Visibility.Collapsed:Visibility.Visible;
        int idleIndex=Array.IndexOf(idleValues,o.Idle);
        C<ComboBox>("Idle").SelectedIndex=C<ComboBox>("HomeIdle").SelectedIndex=idleIndex;
        C<CheckBox>("HomeAwake").IsChecked=C<CheckBox>("Awake").IsChecked=o.Awake;
        var awake=C<CheckBox>("HomeAwake");
        string power=o.AcOnly?T("仅插电时防止睡眠","Keep awake on AC"):T("离席时防止睡眠","Keep awake while away");
        awake.Content=!o.Awake?T("离席时防止睡眠","Keep awake while away"):power+(o.KeepMinutes>0?" · "+o.KeepMinutes+T(" 分钟"," min"):"");
        SetStartup(Startup);
        int style=ScreenPlan.Get(o,ScreenPlan.Identity(primary));
        string look;
        if(open)look=T("保留原画面","Uncovered");
        else if(style==1 || style==5)look=T("纯黑","Black");
        else if(style==2)look=T("时钟","Clock");
        else if(style==3)look=o.DisplayImage==""?T("无图片，显示纯黑","No image, black screen"):T("仅图片","Image only");
        else if(style==4)look=T("仅留言","Message only");
        else if(o.DisplayStyle==1)look="#"+o.SolidRgb.ToString("X6");
        else look=o.PictureCover?T("自定义图片","Custom image"):o.MessageOnly?T("仅留言","Message only"):o.Mode==0?o.Delay+T(" 秒后渐隐"," s to fade"):T("常显","Always on");
        caption.Text=T("主屏预览","Primary preview")+"   ·   "+look+(!open && o.Overlay && o.Opacity<100?"   "+o.Opacity+"%":"");
    }
}
}
