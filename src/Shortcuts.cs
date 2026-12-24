using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace dontouchmypc {
internal sealed partial class PanelView {
    void ShortcutPages(){
        Tab(T("进入与返回","Entry & return"),"快捷键 同步 shortcuts sync");
        var parent=page;
        var sync=SyncSwitch("SyncKeys");
        var pages=new TabControl{Style=Look("SubTabs"),Tag=sync};
        fields["KeyTabs"]=pages;nested.Add(parent,pages);
        System.Windows.Automation.AutomationProperties.SetName(pages,tabs.Last().Last());
        parent.Children.Add(pages);

        SubTab(pages,T("进入","Enter"),"enter","进入保护 F10 Ctrl Shift 快捷键 组合键 热键 hotkey key entry");
        KeyEditor(false);
        SubTab(pages,T("返回","Return"),"return","返回桌面 退出保护 F10 Esc Ctrl Shift 快捷键 热键 组合键 设置密码 关闭密码 更改密码 验证 PIN 应急 恢复码 recovery password hotkey key exit");
        Group(T("返回密码（PIN）","Return PIN"));
        var set=Btn("",()=>EditPin(false),"lock");
        var remove=Btn(T("关闭密码","Remove PIN"),()=>EditPin(true));
        remove.Foreground=Tone("Danger");
        fields["SetPin"]=set;fields["RemovePin"]=remove;
        var actions=new StackPanel{Orientation=Orientation.Horizontal};
        actions.Children.Add(set);actions.Children.Add(remove);
        var row=new DockPanel();
        DockPanel.SetDock(actions,Dock.Right);row.Children.Add(actions);
        var status=new TextBlock{Foreground=Sub,TextWrapping=TextWrapping.Wrap,LineHeight=21,
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,16,0)};
        fields["PinStatus"]=status;row.Children.Add(status);group.Children.Add(row);
        KeyEditor(true);
        pages.SelectedIndex=0;
        page=parent;
    }
    CheckBox SyncSwitch(string id){
        var sync=new CheckBox{Content=T("进入和返回使用同一快捷键","Use the same shortcut to enter and return"),MinHeight=38,
            IsChecked=o.Linked,ToolTip=T("开启时采用返回快捷键。关闭后恢复原来的进入快捷键。",
                "Turn on to use the return shortcut for both. Turn off to restore your entry shortcut.")};
        sync.Click+=delegate{o.FollowReturn=sync.IsChecked==true;Change();};
        fields[id]=sync;
        return sync;
    }
    void KeyEditor(bool returning){
        Group("");
        var heading=new DockPanel{Margin=new Thickness(0,0,0,9)};
        var title=new TextBlock{FontSize=16,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
        var sample=new TextBlock{FontSize=13.5,FontWeight=FontWeights.SemiBold};
        fields[returning?"ReturnTitle":"EntryTitle"]=title;
        fields[returning?"ReturnSample":"EntrySample"]=sample;
        var cap=new Border{Child=sample,CornerRadius=new CornerRadius(6),BorderBrush=Tone("Edge"),BorderThickness=new Thickness(1,1,1,2),
            Padding=new Thickness(10,4,10,5),Background=Tone("Sidebar")};
        DockPanel.SetDock(cap,Dock.Right);heading.Children.Add(cap);heading.Children.Add(title);group.Children.Add(heading);
        // Both panels edit the return binding while linked. Keep the separate
        // entry binding intact so disabling sync restores it without a reset.
        string[] styles={T("双击","Double-tap"),T("长按 2 秒","Hold for 2 seconds"),T("Ctrl + Shift + 功能键","Ctrl + Shift + function key"),T("字母组合键","Letter combination")};
        string[] keys=Enumerable.Range(2,10).Select(x=>"F"+x).ToArray();
        string[] letters=Enumerable.Range(65,26).Select(x=>((char)x).ToString()).ToArray();
        Pick(returning?"Exit":"Enter",T("触发方式","Gesture"),styles,returning?o.ExitStyle:o.EnterStyle,
            i=>{if(returning || o.Linked)o.ExitStyle=i;else o.EnterStyle=i;},240);
        Pick(returning?"End":"Start",T("功能键","Function key"),keys,(returning?o.EndKey:o.EnterKey)-113,
            i=>{if(returning || o.Linked)o.EndKey=113+i;else o.EnterKey=113+i;},240);
        Pick(returning?"EndMods":"Mods",T("修饰键","Modifiers"),new[]{"Ctrl + Alt","Ctrl + Shift","Alt + Shift"},
            Array.IndexOf(Mods,returning?o.ReturnMods:o.Modifiers),i=>{if(returning || o.Linked)o.ReturnMods=Mods[i];else o.Modifiers=Mods[i];},240);
        Pick(returning?"EndLetter":"Key",T("字母","Letter"),letters,(returning?o.ReturnLetter:o.StartKey)-65,
            i=>{if(returning || o.Linked)o.ReturnLetter=65+i;else o.StartKey=65+i;},240);
        var hint=new TextBlock();Line(hint);fields[returning?"ReturnHint":"EntryHint"]=hint;
    }
    void UpdateKeys(){
        C<CheckBox>("SyncKeys").IsChecked=o.Linked;
        var keys=o.Copy();keys.English=english;
        foreach(bool back in new[]{false,true}){
            bool useReturn=back || o.Linked;
            int style=useReturn?o.ExitStyle:o.EnterStyle;
            Text(back?"ReturnTitle":"EntryTitle",o.Linked?T("共用快捷键","Shared shortcut"):
                back?T("返回快捷键","Return shortcut"):T("进入快捷键","Entry shortcut"));
            C<ComboBox>(back?"Exit":"Enter").SelectedIndex=style;
            C<ComboBox>(back?"End":"Start").SelectedIndex=(useReturn?o.EndKey:o.EnterKey)-113;
            C<ComboBox>(back?"EndMods":"Mods").SelectedIndex=Array.IndexOf(Mods,useReturn?o.ReturnMods:o.Modifiers);
            C<ComboBox>(back?"EndLetter":"Key").SelectedIndex=(useReturn?o.ReturnLetter:o.StartKey)-65;
            fields[back?"EndRow":"StartRow"].Visibility=style==3?Visibility.Collapsed:Visibility.Visible;
            fields[back?"EndModsRow":"ModsRow"].Visibility=fields[back?"EndLetterRow":"KeyRow"].Visibility=style==3?Visibility.Visible:Visibility.Collapsed;
            Text(back?"ReturnSample":"EntrySample",back?keys.Leave:keys.Entry);
            string tip=style==0?T("两次按键间隔不超过 0.6 秒。","Press twice within 0.6 seconds. "):"";
            if(back)tip+=o.Pin==""?T("也可以长按 Esc 5 秒返回。","You can also hold Esc for 5 seconds."):T("长按 Esc 5 秒返回仍需输入密码。","Holding Esc for 5 seconds also requires the PIN.");
            else if(style<2)tip+=T("当前应用也会收到按键。调试时可改用组合键。","The foreground app also receives the key. Use a combination while debugging.");
            Text(back?"ReturnHint":"EntryHint",tip);
        }
        Enabled("SetPin",!o.Overlay);
        C<Button>("SetPin").Content=o.Pin==""?T("设置密码","Set PIN"):T("更改密码","Change PIN");
        fields["RemovePin"].Visibility=o.Pin==""?Visibility.Collapsed:Visibility.Visible;
        Text("PinStatus",o.Overlay?T("仅独立桌面支持返回密码。","Switch to the isolated desktop to set a PIN."):
            o.Pin==""?T("设置后，返回桌面需要输入密码。","Optional. Require a numeric PIN to return from the isolated desktop."):
                       T("已设置。忘记密码时可输入 12 位恢复码。","PIN set. You can also enter the 12-digit recovery code."));
    }
}
}
