using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace NotYourPC {
internal sealed partial class PanelView {
    string SwitcherRisk {
        get{return T("按 Alt + Tab 可能看到窗口标题和缩略图。","Alt + Tab may reveal window titles and thumbnails.");}
    }
    static readonly string licenseText=ReadLicense();
    static string ReadLicense(){
        using(var input=typeof(PanelView).Assembly.GetManifestResourceStream("LICENSE"))
        using(var reader=new StreamReader(input))return reader.ReadToEnd();
    }
    void About(){
        var version=ReleaseInfo.Version;
        Tab(T("关于","About"),"关于 版本 版权 about version copyright NotYourPC "+version);
        var header=new DockPanel{Margin=new Thickness(0,26,0,4)};
        header.Children.Add(new Viewbox{Width=42,Height=42,Margin=new Thickness(0,0,16,0),
            Child=new ContentPresenter{ContentTemplate=(DataTemplate)Root.Resources["BrandMark"]}});
        var release=new TextBlock{Text=T("版本 ","Version ")+version,Foreground=Sub,FontSize=14,
            VerticalAlignment=VerticalAlignment.Center};
        fields["AboutVersion"]=release;
        DockPanel.SetDock(release,Dock.Right);header.Children.Add(release);
        var brand=new StackPanel();
        brand.Children.Add(new TextBlock{Text="NotYourPC",FontSize=23,FontWeight=FontWeights.SemiBold,
            FontFamily=(FontFamily)Root.Resources["DisplayFont"]});
        var copyright=licenseText.Split('\n').First(line=>line.StartsWith("Copyright ",StringComparison.Ordinal))
            .Trim().Replace("Copyright (c)","©");
        brand.Children.Add(new TextBlock{Text=copyright,Foreground=Sub,FontSize=13,Margin=new Thickness(0,2,0,0)});
        header.Children.Add(brand);
        page.Children.Add(header);

        var parent=page;
        var sections=new TabControl{Style=Look("SubTabs")};
        nested.Add(parent,sections);
        AutomationProperties.SetName(sections,T("关于","About"));
        parent.Children.Add(sections);
        SubTab(sections,T("隐私与安全","Privacy & security"),"shield",
            "隐私 安全 数据 记录 权限 遮挡 风险 Alt Tab privacy security data risks");
        Group(T("离席保护","Protection"));
        Help(T("只运行后台任务时，建议用独立桌面。处理敏感资料时，请锁定 Windows 并要求登录验证。",
            "Choose the isolated desktop for background jobs. For sensitive work, lock Windows and require sign-in."));
        Group(T("桌面遮罩","Desktop overlay"));
        var risk=new TextBlock{Text=SwitcherRisk+T("键盘仍能操作原窗口。开启鼠标穿透后，点击也会传给原窗口。",
            " Keystrokes still reach your apps. Clicks do too if you enable click-through.")};
        fields["AboutRisk"]=risk;Line(risk);
        Help(T("允许截图后，录屏和共享屏幕可能显示原桌面。离席前请停止录屏和共享。",
            "With capture allowed, recordings and screen shares may show your desktop. Stop both before leaving."));
        Group(T("本机数据","Local data"));
        Help(T("设置、图片路径和留言保存在本机。离席历史和诊断日志默认关闭。检查更新时会连接 GitHub。应用不上传这些数据，也不记录按键内容。",
            "Settings, image paths and notes stay local. History and logs default to off. Update checks contact GitHub. No settings uploads or keystroke logging."));
        Group(T("媒体控制","Media controls"));
        Help(T("应用根据前台窗口和声音强弱判断抖音是否在播放，不录音。用快捷键离席前，请把焦点移出输入框，以免暂停或续播时输入空格。",
            "Douyin detection checks the foreground window and audio levels without recording sound. Focus the video before using the overlay shortcut. Pause and resume can send Space to a text field."));

        SubTab(sections,T("MIT 许可证","MIT License"),"file","开源 许可 协议 授权 MIT license licence open source");
        var text=new TextBox{IsReadOnly=true,Text=licenseText,TextWrapping=TextWrapping.Wrap,
            Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(0,12,0,0),
            FontSize=13.5,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        TextBlock.SetLineHeight(text,18);
        AutomationProperties.SetName(text,T("MIT 许可证全文","Full MIT License"));
        fields["LicenseText"]=text;
        page.Children.Add(text);
        UpdatePage(sections);
        sections.SelectedIndex=0;
        page=parent;
    }
}
}
