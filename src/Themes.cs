using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Automation;
namespace dontouchmypc {
internal sealed partial class PanelView {
    // Keep 0–2 compatible with existing settings. Theme resources are per window.
    static readonly string[] themeKeys={"Paper","Sidebar","Card","Ink","Sub","Line","Control","Edge","Accent","AccentInk","Tint","Hover","Press","Track","Ready","Warn","Danger","Focus","Second","Tick","Index"};
    static readonly string[] palettes={
        null,null,
        "222222 191919 2C2C2C F4F4F3 B6B6B4 393938 2B2B2B 494947 F4F4F3 1D1D1D 333332 14D8D8D6 24ADADAB 646462 42BE98 FFBE83 FF9696 74B4EF FF884E 666664 D1D1CD",
        "EFF1F5 E6E9EF F9FAFC 4C4F69 5E627A D9DCE8 F9FAFC C5C8DA 7532CB FFFFFF E3DCF7 108839EF 208839EF 959AAF 27724A 8B4A09 AC203F 8839EF D04972 A5A8BB 606485",
        "FDF6E3 F4ECD5 FFFAF0 374942 546459 E6DFC8 FFFAF0 CCC7AE 48652E FFFFFF E5EACA 10546C2C 20546C2C 99A48C 317050 944706 A83224 487465 C1643A A9AC93 657258",
        "FFFFFF F0F4F9 FFFFFF 1F2328 546474 E1E7EE FFFFFF C7D1DE 0969DA FFFFFF E1EFFE 100969DA 200969DA 97A9BD 14734E 974C0A B82835 0969DA E35835 A1B3CC 486381",
        "1E1E2E 181825 262639 CDD6F4 A9B1D0 35364C 2B2C40 484B65 CBA6F7 1E1E2E 39324F 15CBA6F7 26CBA6F7 636685 A6E3A1 FAB387 F38BA8 B4BEFE F5A0BB 636687 B4BEFE",
        "2D353B 252D32 343F44 DBD4BA B4BCA8 424D50 374348 52615D A7C080 1E2921 404F42 16A7C080 26A7C080 687973 83C092 EDBF82 F5938E 83C092 E69875 70837A C7D1A8",
        "282A36 20222D 303340 F8F8F2 B9BCD2 414357 343746 53566E FF79C6 282A36 49384F 15FF79C6 25FF79C6 6B6E8A 50FA7B FFBD86 FF9393 BD93F9 FF79C6 757998 BD93F9"
    };
    readonly Color[][] shades=new Color[palettes.Length][];
    readonly SolidColorBrush[] sources=new SolidColorBrush[themeKeys.Length];
    void PrepareTheme(){
        shades[1]=Array.ConvertAll(themeKeys,key=>((SolidColorBrush)Tone(key)).Color);
        for(int i=2;i<palettes.Length;i++)shades[i]=Array.ConvertAll(palettes[i].Split(' '),hex=>(Color)ColorConverter.ConvertFromString("#"+hex));
        shades[0]=shades[SystemUsesDark?2:1];
        // WPF can freeze a resource brush as soon as a template uses it.
        // Bind each resource to a private color source for live draft changes.
        for(int i=0;i<themeKeys.Length;i++){
            sources[i]=new SolidColorBrush(shades[o.Theme][i]);
            var brush=new SolidColorBrush();
            System.Windows.Data.BindingOperations.SetBinding(brush,SolidColorBrush.ColorProperty,
                new System.Windows.Data.Binding("Color"){Source=sources[i]});
            Root.Resources[themeKeys[i]]=brush;
        }
    }
    void ThemePicker(){
        var names=new[]{T("跟随系统","System"),T("浅色","Light"),T("深色","Dark"),
            T("香芋","Lilac"),T("麦田","Wheat"),T("晴空","Sky"),T("暮紫","Dusk"),T("松林","Pine"),T("霓虹","Neon")};
        var grid=new UniformGrid{Columns=3,Margin=new Thickness(-5,0,-5,16)};
        Action repaint=()=>{
            for(int i=0;i<grid.Children.Count;i++){
                var button=(Button)grid.Children[i];
                bool selected=i==o.Theme;
                button.BorderBrush=Tone(selected?"Accent":"Edge");
                button.Background=Tone(selected?"Tint":"Card");
                button.BorderThickness=new Thickness(selected?2:1);
                fields["ThemeMark"+i].Visibility=selected?Visibility.Visible:Visibility.Hidden;
                AutomationProperties.SetItemStatus(button,selected?T("当前","Selected"):"");
            }
        };
        for(int i=0;i<names.Length;i++){
            int index=i;
            var stack=new StackPanel();
            var panel=new Grid{Height=48,Margin=new Thickness(0,0,0,8)};
            Func<int,Brush> color=k=>new SolidColorBrush(shades[index][k]);
            panel.Children.Add(new Border{Background=color(0),CornerRadius=new CornerRadius(6),BorderBrush=color(7),BorderThickness=new Thickness(1)});
            panel.Children.Add(new Border{Width=38,Background=index==0?B("#888888"):color(1),CornerRadius=new CornerRadius(5,0,0,5),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(1)});
            panel.Children.Add(new Border{Background=color(3),Height=5,Width=64,CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(51,0,0,12)});
            panel.Children.Add(new Border{Background=color(8),Height=5,Width=40,CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(51,12,0,0)});
            panel.Children.Add(new Border{Background=color(8),Width=19,Height=19,CornerRadius=new CornerRadius(10),HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,14,0)});
            stack.Children.Add(panel);
            var label=new DockPanel();
            var mark=Symbol("check",16,0,Tone("Accent"));
            fields["ThemeMark"+i]=mark;DockPanel.SetDock(mark,Dock.Right);label.Children.Add(mark);
            label.Children.Add(new TextBlock{Text=names[i],FontSize=13});
            stack.Children.Add(label);
            var item=new Button{Content=stack,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(12,10,12,9),Margin=new Thickness(5),Height=108};
            AutomationProperties.SetName(item,names[i]);
            item.Click+=delegate{
                if(o.Theme==index)return;
                for(int k=0;k<themeKeys.Length;k++)sources[k].Color=shades[index][k];
                o.Theme=index;repaint();Change();
            };
            fields["Theme"+i]=item;grid.Children.Add(item);IndexLabel(names[i]);
        }
        repaint();group.Children.Add(grid);
    }
}
}
