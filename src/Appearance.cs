using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using F=System.Windows.Forms;
namespace dontouchmypc {
internal sealed partial class PanelView {
    StackPanel AttachPreview(){
        var card=(Border)group.Parent;
        var row=new DockPanel();
        card.Child=null;
        var imageCopy=new Image{Width=288,Height=180,Clip=new RectangleGeometry(new Rect(0,0,288,180),6,6)};
        imageCopy.SetBinding(Image.SourceProperty,new System.Windows.Data.Binding("Source"){Source=preview});
        RenderOptions.SetBitmapScalingMode(imageCopy,BitmapScalingMode.HighQuality);
        var copy=new TextBlock{FontSize=12,Width=294,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,Foreground=Sub,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,8,0,0)};
        copy.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Text"){Source=caption});
        var display=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(28,0,0,0)};
        display.Children.Add(new Border{Background=Tone("Edge"),Padding=new Thickness(3),CornerRadius=new CornerRadius(9),Child=imageCopy});
        display.Children.Add(copy);
        DockPanel.SetDock(display,Dock.Right);row.Children.Add(display);row.Children.Add(group);
        card.Child=row;return display;
    }
    string[] CoverStyles(){
        return new[]{T("智能渐隐","Fade to black"),T("纯色","Solid color"),T("常显时钟","Clock"),
            T("自定义图片","Custom image"),T("仅留言","Message only")};
    }
    void CoverPicker(string id,string label,int width){
        var picker=new ComboBox{Width=width,ItemsSource=CoverStyles(),SelectedIndex=o.DisplayStyle};
        fields[id]=picker;Row(label,picker);
        picker.SelectionChanged+=delegate{
            if(refreshing || picker.SelectedIndex<0)return;
            int style=picker.SelectedIndex;
            o.UseOverlayImage=style==3;
            if(style!=3)o.MessageOnly=style==4;
            if(style<3)o.Mode=style;
            if(style==3 && o.OverlayImage=="" && id!="Mode")Show(1,1,0);
            Change();
        };
    }
    void UpdateCoverPickers(){
        foreach(string id in new[]{"Mode","HomeMode","MethodMode"}){
            var picker=C<ComboBox>(id);
            picker.SelectedIndex=o.DisplayStyle;
        }
    }
    internal void ApplyOverlayImage(string path){
        if(path!=null)ApplyPhotos(path==""?new string[0]:new[]{path});
    }
    internal void ApplyPhotos(string[] files){
        if(files==null)return;
        if(files.Length>20)throw new ArgumentException(T("最多选择 20 张图片。","Choose up to 20 images."));
        foreach(var path in files){
            if(path.Length>512)throw new ArgumentException(T("图片路径过长，请移到较短的目录。","Choose an image with a shorter path."));
            using(var check=Artwork.Load(path)){}
        }
        // Validate the whole selection before replacing any part of the draft.
        o.OverlayImage=files.FirstOrDefault()??"";
        o.PhotoSlides=String.Join("|",files.Skip(1));
        if(files.Length<2)o.CyclePhotos=false;
        o.UseOverlayImage=files.Length!=0;
        if(image!=null){image.Dispose();image=null;}loaded="";
        Change();
    }
    void ChooseOverlayImage(){
        var dlg=new OpenFileDialog{Title=T("选择保护图片（最多 20 张）","Choose up to 20 cover images"),Multiselect=true,Filter="JPG / PNG|*.jpg;*.jpeg;*.png"};
        if(dlg.ShowDialog(Window.GetWindow(Root))==true)ApplyPhotos(dlg.FileNames);
    }
    void PhotoControls(){
        var left=group;
        group=new StackPanel();fields["PhotoControls"]=group;left.Children.Add(group);
        var pick=Btn(T("选择图片","Choose images"),ChooseOverlayImage,"file");
        var clear=Btn(T("清除","Clear"),()=>ApplyOverlayImage(""));
        clear.Style=Look("Quiet");
        fields["OverlayPick"]=pick;fields["OverlayClear"]=clear;
        Buttons(pick,clear);
        var hint=new TextBlock();fields["OverlayHint"]=hint;Line(hint);
        Toggle("CyclePhotos",T("轮播图片","Slideshow"),o.CyclePhotos,b=>o.CyclePhotos=b);
        Number("PhotoSeconds",T("轮播间隔","Change every"),new[]{5,10,15,30,60,120,300},o.PhotoSeconds,T(" 秒"," s"),"",i=>o.PhotoSeconds=i);
        C<ComboBox>("PhotoSeconds").Width=244;
        Pick("FitImage",T("图片显示","Image fit"),new[]{T("填满屏幕","Fill screen"),T("完整显示","Fit to screen")},o.FitOverlayImage?1:0,i=>o.FitOverlayImage=i==1,244);
        Toggle("PhotoClock",T("叠加时钟和留言","Show clock and message"),o.OverlayClock,b=>o.OverlayClock=b);
        foreach(FrameworkElement row in group.Children)if(row is DockPanel || row is CheckBox)row.MinHeight=42;
        group=left;
    }
    int lastStyle=-1;
    void ScaleControl(string id,string label,int min,int max,int initial,Action<int> apply){
        var scale=new Slider{Style=Look("ScaleSlider"),Minimum=min,Maximum=max,Value=initial,Width=186,SmallChange=1,LargeChange=5};
        var amount=new TextBlock{Text=initial+"%",Width=58,TextAlignment=TextAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        scale.ValueChanged+=delegate{
            int size=(int)Math.Round(scale.Value);
            amount.Text=size+"%";apply(size);Change();
        };
        System.Windows.Automation.AutomationProperties.SetName(scale,label);
        var wrap=new StackPanel{Orientation=Orientation.Horizontal};
        wrap.Children.Add(scale);wrap.Children.Add(amount);
        fields[id]=scale;Row(label,wrap);
    }
    void StyleEditor(){
        Group("").Padding=new Thickness(0,9,0,0);
        CoverPicker("Mode",T("样式","Style"),244);
        PhotoControls();
        var chip=new DockPanel();
        colorChip.BorderBrush=Tone("Edge");colorChip.Margin=new Thickness(0,0,10,0);
        chip.Children.Add(colorChip);
        var arrow=Symbol("next",15,0,Sub);DockPanel.SetDock(arrow,Dock.Right);chip.Children.Add(arrow);
        chip.Children.Add(colorLabel);
        var pick=Btn(null,()=>{editingTextColor=!editingTextColor;UpdatePreview();});
        pick.Content=chip;pick.Width=244;pick.Padding=new Thickness(12,5,10,5);
        pick.Margin=new Thickness(0);pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        fields["InkPicker"]=pick;
        Row(T("文字颜色","Text color"),pick);fields["InkRow"]=(DockPanel)pick.Parent;
        var solid=new TextBlock{Text=T("背景颜色","Background color"),Margin=new Thickness(0,10,0,6)};
        fields["FillLabel"]=solid;group.Children.Add(solid);
        BuildPalette();
        var close=Btn(T("收起色盘","Close palette"),()=>{editingTextColor=false;UpdatePreview();},"back");
        close.Style=Look("Quiet");close.HorizontalAlignment=HorizontalAlignment.Left;
        fields["ClosePalette"]=close;group.Children.Add(close);
        var left=group;
        group=new StackPanel();fields["Typography"]=group;left.Children.Add(group);
        ScaleControl("Bright",T("文字亮度","Brightness"),10,100,o.Bright,i=>o.Bright=i);
        ScaleControl("Zoom",T("字号","Font size"),60,135,o.Zoom,i=>o.Zoom=i);
        var box=new TextBox{Width=244,Height=36,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(9,0,9,0),MaxLength=60,Text=o.Note};
        fields["Note"]=box;
        box.TextChanged+=delegate{o.Note=box.Text;Change();};Row(T("离席留言","Away message"),box);
        Pick("Position",T("文字位置","Position"),new[]{T("居中","Center"),T("偏上","Upper"),T("偏下","Lower")},o.Position,i=>o.Position=i,244);
        Pick("ClockFont",T("时钟字体","Clock font"),new[]{"Segoe UI Light","Segoe UI","Consolas"},o.ClockFont,i=>o.ClockFont=i,244);
        Pick("Date",T("日期","Date"),new[]{T("月日与星期","Day and weekday"),"YYYY-MM-DD",T("不显示","Hide")},o.DateStyle,i=>o.DateStyle=i,244);
        Number("Delay",T("静置多久后渐隐","Fade after"),new[]{5,10,15,30,60},o.Delay,T(" 秒"," s"),"",i=>o.Delay=i);
        C<ComboBox>("Delay").Width=244;
        foreach(FrameworkElement row in group.Children)row.MinHeight=44;
        group=left;
        var hint=new TextBlock();fields["StyleHint"]=hint;Line(hint);
        var right=AttachPreview();
        right.VerticalAlignment=VerticalAlignment.Top;
        right.Margin=new Thickness(28,7,0,0);
        fields["CaptionDivider"]=new Border{Background=Tone("Line"),Height=1,Margin=new Thickness(0,11,0,6)};
        right.Children.Add(fields["CaptionDivider"]);
        group=right;
        Toggle("Twelve",T("12 小时制","12-hour time"),o.Twelve,b=>o.Twelve=b);
        Toggle("Duration",T("显示离席时长","Show elapsed time"),o.Duration,b=>o.Duration=b);
        Toggle("Symbol",T("显示锁图标","Show lock symbol"),o.Symbol,b=>o.Symbol=b);
        foreach(string id in new[]{"Twelve","Duration","Symbol"})fields[id].MinHeight=39;
        group=left;
    }
    void ShowField(string id,bool visible){fields[id].Visibility=visible?Visibility.Visible:Visibility.Collapsed;}
    void UpdateStyleEditor(){
        int style=o.DisplayStyle;
        if(style!=lastStyle){editingTextColor=false;lastStyle=style;}
        bool clock=style==0 || style==2 || (style==3 && o.OverlayClock);
        bool text=clock || style==4;
        if(!text || Index!=1 || Section!=1)editingTextColor=false;
        ShowField("InkRow",text);ShowField("FillLabel",Solid);
        ShowField("ColorEditor",Solid || editingTextColor);
        ShowField("ClosePalette",editingTextColor);
        ShowField("Typography",text && !editingTextColor);
        ShowField("PhotoControls",style==3 && !editingTextColor);
        ShowField("DelayRow",style==0);
        Enabled("Delay",style==0);
        foreach(string id in new[]{"ClockFontRow","DateRow","Twelve","Duration","Symbol"}){
            ShowField(id,clock);Enabled(id,clock);
        }
        ShowField("CaptionDivider",clock);
        UpdatePicker();
        string hint=style==4 && String.IsNullOrWhiteSpace(o.Note)?T("未填写留言时，屏幕显示纯黑。","An empty message leaves the screen black."):
            text && Artwork.LetterColor(o)==0?T("黑色文字在深色背景上可能看不清。","Black text may be hard to read on dark backgrounds."):"";
        Text("StyleHint",hint);ShowField("StyleHint",hint!="" && !editingTextColor);
    }
    void ExtraVisual(TabControl pages){
        SubTab(pages,T("时钟背景","Clock background"),"file","时钟壁纸 渐隐 背景图 wallpaper background");
        Group("");
        Toggle("Motion",T("无图片时显示缓慢变化的渐变","Animated gradient when no image is set"),o.Ambient,b=>o.Ambient=b);
        var clearShared=Btn(T("清除背景","Clear background"),()=>{o.Background=o.Slides="";Change();});
        fields["ClearShared"]=clearShared;
        Buttons(Btn(T("选择本地图片（可多选）","Choose local images"),()=>{
            var dlg=new OpenFileDialog{Filter="JPG / PNG|*.jpg;*.jpeg;*.png",Multiselect=true};
            if(dlg.ShowDialog()!=true)return;
            var files=dlg.FileNames;
            if(files.Length>20 || String.Join("|",files).Length>12000)throw new Exception(T("最多 20 张图片","Select up to 20 images"));
            foreach(var file in files)using(var bmp=Artwork.Load(file)){}
            o.Background=files[0];o.Slides=String.Join("|",files);Change();
        },"file"),clearShared);
        var caption=new TextBlock();fields["Files"]=caption;Line(caption);
        Number("Slide",T("轮播间隔","Slide interval"),new[]{10,30,60,120,300},o.SlideSeconds,T(" 秒"," s"),"",i=>o.SlideSeconds=i);
        Help(T("仅用于常显时钟和智能渐隐。多选图片会自动轮播。","Choose Clock or Fade to black to see these images. Select multiple images for a slideshow."));
        SubTab(pages,T("分屏","Displays"),"layers","多屏 显示器 主屏 monitor secondary");
        Group(T("屏幕布局","Display layout"));
        screenRows=new StackPanel();group.Children.Add(screenRows);
        RefreshScreens(true);
        Help(T("新屏幕默认遮挡。「仅图片」在当前样式没有图片时显示纯黑。只有遮罩模式可以保留原画面。","New displays are covered. Image only falls back to black when the current style has no image. Only overlays can leave a display visible."));
    }
    StackPanel screenRows;
    string screenSignature;
    internal void RefreshScreens(bool force=false){
        var screens=F.Screen.AllScreens;
        var signature=String.Join("|",screens.Select(screen=>ScreenPlan.Identity(screen)+screen.Bounds.ToString()+screen.Primary));
        if(!force && signature==screenSignature)return;
        var previous=group;
        try{
            group=screenRows;
            foreach(var name in fields.Keys.Where(k=>k.StartsWith("Screen",StringComparison.Ordinal)).ToArray())fields.Remove(name);
            screenRows.Children.Clear();
            BuildScreens(screens);
            screenSignature=signature;
        }finally{group=previous;}
        if(!building)UpdatePreview();
    }
    void BuildScreens(F.Screen[] screens){
        var r=F.SystemInformation.VirtualScreen;
        var map=new Canvas{Width=420,Height=125,HorizontalAlignment=HorizontalAlignment.Center};
        double s=Math.Min(416.0/r.Width,121.0/r.Height);
        group.Children.Add(map);
        for(int i=0;i<screens.Length;i++){
            var screen=screens[i];var box=screen.Bounds;var n=(i+1).ToString();
            var tile=new Border{Background=screen.Primary?Tone("Accent"):Tone("Track"),CornerRadius=new CornerRadius(5),
                Width=Math.Max(1,box.Width*s-4),Height=Math.Max(1,box.Height*s-4),
                Child=new TextBlock{Text=n,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Foreground=screen.Primary?Tone("AccentInk"):Brushes.White,FontSize=21}};
            Canvas.SetLeft(tile,(420-r.Width*s)/2+(box.Left-r.Left)*s+2);
            Canvas.SetTop(tile,(125-r.Height*s)/2+(box.Top-r.Top)*s+2);
            map.Children.Add(tile);
            string id=ScreenPlan.Identity(screen);
            Pick("Screen"+n,n+"   "+box.Width+" × "+box.Height+(screen.Primary?T("   主屏","   Primary"):""),
                new[]{T("默认","Default"),T("纯黑","Black"),T("时钟","Clock"),T("仅图片","Image only"),T("仅留言","Message only"),T("保留原画面 · 遮罩","Show desktop · overlay")},ScreenPlan.Get(o,id),choice=>ScreenPlan.Set(o,id,choice),240);
        }
    }
    partial void ExtraAudio(){
        Group("");
        Toggle("Mute",T("离席时静音，返回后恢复","Mute current output and restore on return"),o.Mute,b=>o.Mute=b);
        Toggle("Pause",T("离席时暂停播放","Pause current system media session"),o.PauseMedia,b=>o.PauseMedia=b);
        Toggle("Resume",T("返回时继续播放","Resume only the session paused here"),o.ResumeMedia,b=>o.ResumeMedia=b);
        Help(T("抖音请在视频播放时用快捷键离席，避开输入框。部分播放器不支持暂停。","For Douyin, use the shortcut with the video focused. Some players cannot pause."));
        Buttons(Btn(T("打开系统通知设置","Notification settings"),()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:notifications"){UseShellExecute=true})));
    }
    partial void ExtraPreview(){
        Enabled("Resume",o.PauseMedia);
        fields["SlideRow"].Visibility=o.Slides.Contains("|")?Visibility.Visible:Visibility.Collapsed;
        fields["ClearShared"].Visibility=fields["Files"].Visibility=o.Background==""?Visibility.Collapsed:Visibility.Visible;
        bool chosen=o.OverlayImage!="";
        ShowField("OverlayClear",chosen);
        Enabled("CyclePhotos",o.PhotoSlides!="");
        C<CheckBox>("CyclePhotos").IsChecked=o.CyclePhotos;
        ShowField("PhotoSecondsRow",o.PhotoCycle);
        C<Button>("OverlayPick").Content=chosen?T("重新选择","Replace images"):T("选择图片","Choose images");
        UpdateStyleEditor();
        int count=o.PhotoSlides==""?1:1+o.PhotoSlides.Split('|').Length;
        Text("OverlayHint",!chosen?T("可多选，最多 20 张 JPG 或 PNG。","Select up to 20 JPG or PNG images."):
            count==1?T("已选 1 张。多选图片即可轮播。","1 image. Select more for a slideshow."):
            count+T(" 张图片"," images")+(o.CyclePhotos?"":T("，只显示第一张。",". Only the first will appear.")));
        Text("Files",o.Background==""?T("无图片","No image"):o.Slides.Split('|').Length+T(" 张图片"," images"));
    }
    partial void EditPin(bool remove){
        if(o.Overlay&&!remove)throw new Exception(T("请先选择独立桌面。","Select isolated desktop first."));
        if(remove && o.Pin=="")return;
        var panel=new StackPanel{Margin=new Thickness(22)};
        var dialog=new Window{Title="dontouchmypc · PIN",Owner=Window.GetWindow(Root),SizeToContent=SizeToContent.Height,Width=412,
            Background=Tone("Card"),Foreground=Tone("Ink"),FontFamily=(FontFamily)Root.Resources["BodyFont"],FontSize=14,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Content=panel};
        dialog.Resources.MergedDictionaries.Add(Root.Resources);
        panel.Children.Add(new TextBlock{Text=remove?T("关闭返回密码","Remove PIN"):T("设置返回密码","Set PIN"),
            FontSize=20,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,20)});
        Func<string,PasswordBox> add=label=>{
            panel.Children.Add(new TextBlock{Text=label});
            var p=new PasswordBox{MaxLength=12,Margin=new Thickness(0,6,0,14),Padding=new Thickness(10),Foreground=Tone("Ink"),
                Background=Tone("Control"),BorderBrush=Tone("Edge"),CaretBrush=Tone("Ink")};
            System.Windows.Automation.AutomationProperties.SetName(p,label);
            panel.Children.Add(p);return p;
        };
        var old=o.Pin==""?null:add(T("当前密码或 12 位恢复码","PIN or 12-digit recovery code"));
        var pin=remove?null:add(T("新密码（6–10 位数字）","New PIN (6–10 digits)"));
        var again=remove?null:add(T("再次输入","Repeat"));
        var confirm=Btn(T("确认","Confirm"),()=>{
            if(old!=null&&!PinGate.Unlock(old.Password,o))throw new Exception(T("验证失败","Incorrect PIN"));
            if(remove){o.Pin=o.Recovery="";}
            else{
                if(pin.Password!=again.Password)throw new Exception(T("输入不一致","PINs differ"));
                string hash=PinGate.Create(pin.Password);
                string code=PinGate.NewCode();
                string backup=PinGate.Create(code,true);
                if(MessageBox.Show(dialog,T("请将恢复码保存在电脑以外的位置，忘记密码时在返回界面输入。已经记下？","Store this recovery code off-device. Enter it instead of your PIN. Saved?")+"\n\n"+code,"dontouchmypc",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                o.Pin=hash;o.Recovery=backup;
            }
            dialog.DialogResult=true;Change();
            if(!remove)Text("Notice",T("请点两次「测试返回」，分别用返回密码和恢复码提前返回。","Run Test return twice, once with each code."));
        });
        confirm.BorderThickness=new Thickness(0);confirm.Background=Tone("Accent");confirm.Foreground=Tone("AccentInk");
        var cancel=new Button{Content=T("取消","Cancel"),IsCancel=true,Margin=new Thickness(0,4,0,3)};
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        actions.Children.Add(confirm);actions.Children.Add(cancel);panel.Children.Add(actions);
        dialog.ContentRendered+=delegate{(old??pin).Focus();};
        dialog.ShowDialog();
    }
}
}
