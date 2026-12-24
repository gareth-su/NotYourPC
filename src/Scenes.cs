using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
namespace NotYourPC {
internal static class Scenes {
    // These identifiers are storage keys for existing files, never templates.
    static readonly string[] ids={"break","dorm","render","music","ai","display"};
    public static int Count {get{return ids.Length;}}
    public static int ParseSlot(string name){
        if(name.Length==1 && name[0]>='1' && name[0]<'1'+Count)return name[0]-'1';
        return Array.IndexOf(ids,name);
    }
    static string FileName(int i){return Path.Combine(Records.Dir,"preset-"+ids[i]+".xml");}
    public static bool Exists(int i){return File.Exists(FileName(i));}
    public static void Save(int i,Options o,string name){
        var clean=o.Copy();clean.Pin=clean.Recovery="";clean.AutoUpdate=clean.PreviewUpdates=false;
        clean.PresetName=name.Trim();
        if(clean.PresetName=="")throw new InvalidDataException(o.T("请填写预设名称。","Enter a preset name."));
        Preferences.StorePair(clean,FileName(i));
    }
    public static void Clear(int i){
        string file=FileName(i);
        File.Delete(file);
        File.Delete(file+".good");
    }
    public static Options Stored(int i,Options source){
        string file=FileName(i);
        if(!Exists(i))throw new InvalidOperationException(source.T("这个位置尚未存入预设。","This slot is empty."));
        Options x,prior;
        using(var stream=File.OpenRead(file))x=Options.Decode(stream);
        if(!File.Exists(file+".good"))throw new InvalidDataException(source.T("缺少预设确认记录，请重新存入。","Preset not confirmed. Save it again."));
        using(var stream=File.OpenRead(file+".good"))prior=Options.Decode(stream);
        if(x.PresetName!=prior.PresetName || Preferences.NeedsConfirmation(x,prior))
            throw new InvalidDataException(source.T("预设已被外部修改，请检查后重新存入。","Preset changed outside the app. Review and save it again."));
        return x;
    }
    public static Options With(int i,Options source){
        if(i==-1)return source.Copy();
        var x=Stored(i,source);
        x.PresetName="";
        x.AutoUpdate=source.AutoUpdate;x.PreviewUpdates=source.PreviewUpdates;
        x.Pin=source.Pin;x.Recovery=source.Recovery;
        x.Theme=source.Theme;x.English=source.English;x.History=source.History;x.Diagnostics=source.Diagnostics;
        x.Count=source.Count;x.Retention=source.Retention;
        x.Idle=source.Idle;x.Schedule=source.Schedule;x.SkipFull=source.SkipFull;x.SkipMedia=source.SkipMedia;
        x.StartKey=source.StartKey;x.Modifiers=source.Modifiers;x.FollowReturn=source.FollowReturn;
        x.EnterStyle=source.EnterStyle;x.EnterKey=source.EnterKey;
        x.EndKey=source.EndKey;x.ExitStyle=source.ExitStyle;
        x.ReturnLetter=source.ReturnLetter;x.ReturnMods=source.ReturnMods;
        x.Validate();return x;
    }
}
internal sealed partial class PanelView {
    public int SceneIndex {get;private set;}
    readonly TextBlock sceneSummary=new TextBlock(),sceneAccess=new TextBlock();
    readonly TextBox sceneName=new TextBox{MaxLength=24,Width=330,Padding=new Thickness(12,8,12,8)};
    string SlotNumber(int index){return T("位置 ","Slot ")+(index+1);}
    Grid SceneGrid(){
        var grid=new Grid{Margin=new Thickness(-5,0,-5,0)};
        for(int n=0;n<3;n++)grid.ColumnDefinitions.Add(new ColumnDefinition());
        for(int n=0;n<2;n++)grid.RowDefinitions.Add(new RowDefinition());
        for(int n=0;n<Scenes.Count;n++){
            int index=n;
            var slot=Btn("",()=>{
                if(SceneIndex!=index){SceneIndex=index;PreviewScene();}
                if(!Scenes.Exists(index))sceneName.Focus();
            });
            slot.MinHeight=56;slot.Margin=new Thickness(5);
            slot.Padding=new Thickness(14,9,14,9);
            fields["Slot"+n]=slot;
            Grid.SetRow(slot,n/3);Grid.SetColumn(slot,n%3);grid.Children.Add(slot);
        }
        return grid;
    }
    void RefreshSlots(){
        for(int i=0;i<Scenes.Count;i++){
            bool filled=Scenes.Exists(i);
            string name="";
            if(filled){
                try{name=Scenes.Stored(i,o).PresetName;}
                catch(Exception){name=T("需要检查","Needs review");}
            }
            string label=filled?(name==""?SlotNumber(i):name):T("空位 ","Empty slot ")+(i+1);
            var slot=C<Button>("Slot"+i);
            bool selected=SceneIndex==i;
            slot.Tag=Symbol(filled?"layers":"plus",17,9);
            slot.BorderBrush=Tone(selected?"Ink":filled?"Edge":"Line");
            slot.Background=Tone(selected?"Tint":filled?"Control":"Sidebar");
            slot.Foreground=filled || selected?Tone("Ink"):Sub;
            slot.Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,MaxWidth=176,TextAlignment=TextAlignment.Center,
                FontWeight=filled?FontWeights.SemiBold:FontWeights.Normal};
            slot.ToolTip=SlotNumber(i);
            System.Windows.Automation.AutomationProperties.SetName(slot,filled?SlotNumber(i)+" "+label:label);
            System.Windows.Automation.AutomationProperties.SetItemStatus(slot,selected?T("已选","Selected"):"");
        }
    }
    void PreviewScene(){
        RefreshSlots();
        bool exists=Scenes.Exists(SceneIndex);
        bool canLoad=false;
        string name="";
        sceneSummary.Text=sceneAccess.Text="";
        sceneSummary.Visibility=sceneAccess.Visibility=exists?Visibility.Visible:Visibility.Collapsed;
        if(exists){
            try{name=Scenes.Stored(SceneIndex,o).PresetName;}catch(Exception){}
            canLoad=DescribeScene();
        }
        sceneName.Text=name;
        C<Button>("SceneSave").Content=exists?T("覆盖预设","Replace preset"):T("存为预设","Save preset");
        fields["SceneLoad"].IsEnabled=canLoad;
        foreach(string id in new[]{"SceneLoad","SceneRemove","SceneRename"})
            fields[id].Visibility=exists?Visibility.Visible:Visibility.Collapsed;
        fields["SceneRename"].IsEnabled=canLoad;
        Text("SlotLabel",SlotNumber(SceneIndex));
    }
    bool DescribeScene(){
        try{
            var x=Scenes.With(SceneIndex,o);
            string style=x.PictureCover?T("自定义图片","Custom image"):x.MessageOnly?T("仅留言","Message only"):x.Mode==1?T("纯色","Solid color")+" #"+x.SolidRgb.ToString("X6"):x.Mode==0?T("智能渐隐","Fade"):T("时钟","Clock");
            sceneSummary.Text=(x.Overlay?T("桌面遮罩","Overlay"):T("独立桌面","Isolated desktop"))+"   ·   "+style+
                (x.Awake?(x.AcOnly?T("   ·   插电时防止睡眠","   ·   Keep awake on AC"):T("   ·   防止睡眠","   ·   Keep awake")):T("   ·   遵循系统电源计划","   ·   System power plan"))+
                (x.Mute?T("   ·   静音","   ·   Mute"):"")+(x.PauseMedia?T("   ·   暂停媒体","   ·   Pause media"):"");
            sceneAccess.Foreground=x.Overlay?Tone("Warn"):Sub;
            sceneAccess.Text=x.Overlay?
                T("不透明度 ","Opacity ")+x.Opacity+"%   ·   "+
                (x.Capture?T("录屏和共享可能显示原桌面","Captures may reveal the desktop"):T("未允许截图查看原桌面","Capture through overlay off"))+
                (x.ClickThrough?T("   ·   键鼠可操作原窗口","   ·   Local input stays active"):T("   ·   键盘可操作原窗口","   ·   Keyboard input stays active"))+
                (x.Rules!=""?T("。请检查分屏规则。"," Check display rules."):""):
                T("独立桌面隔离本机键鼠。","Input stays on the isolated desktop.");
            return true;
        }catch(Exception ex){
            sceneSummary.Text=T("无法载入这个预设","Cannot load this preset");
            sceneAccess.Foreground=Tone("Warn");sceneAccess.Text=ex.Message;
            return false;
        }
    }
    bool ConfirmScene(string prompt){
        return MessageBox.Show(Window.GetWindow(Root),prompt+"\n"+SlotNumber(SceneIndex),"NotYourPC",
            MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    }
    void StoreScene(bool rename){
        if(String.IsNullOrWhiteSpace(sceneName.Text)){
            Feedback(T("请填写预设名称。","Enter a preset name."));sceneName.Focus();return;
        }
        if(!rename && Scenes.Exists(SceneIndex) && !ConfirmScene(T("用当前设置覆盖这个预设？","Replace this preset with the current settings?")))return;
        Scenes.Save(SceneIndex,rename?Scenes.Stored(SceneIndex,o):o,sceneName.Text);
        PreviewScene();
    }
    void ScenePicker(){
        Group("");
        group.Children.Add(SceneGrid());
        var title=new TextBlock{FontWeight=FontWeights.SemiBold,FontSize=16,Margin=new Thickness(0,2,0,6)};
        fields["SlotLabel"]=title;
        Group("");group.Children.Add(title);
        Row(T("预设名称","Preset name"),sceneName);fields["SceneName"]=sceneName;
        Line(sceneSummary);Line(sceneAccess);
        fields["SceneAccess"]=sceneAccess;
        sceneSummary.Foreground=Tone("Ink");sceneSummary.FontWeight=FontWeights.SemiBold;
        var load=Btn(T("载入预设","Load preset"),()=>Replace(Scenes.With(SceneIndex,o)));
        var save=Btn("",()=>StoreScene(false));
        var rename=Btn(T("仅更名","Rename only"),()=>StoreScene(true));
        var remove=Btn(T("清空位置","Clear slot"),()=>{
            if(!ConfirmScene(T("删除这个预设？当前设置不会改变。","Delete this preset? Current settings stay unchanged.")))return;
            Scenes.Clear(SceneIndex);PreviewScene();Feedback(T("预设已删除","Preset deleted"));
        });
        remove.Foreground=Tone("Danger");
        fields["SceneSave"]=save;fields["SceneLoad"]=load;fields["SceneRename"]=rename;fields["SceneRemove"]=remove;
        Buttons(load,save,rename,remove);
        Help(T("预设包含保护方式、画面、电源和声音。载入后需保存才生效，快捷键、密码和启动设置保持不变。",
            "Store the current protection, display, power and audio settings. Loading changes the draft only. Your shortcuts, PIN and sign-in settings stay the same."));
    }
}
internal sealed partial class Tray {
    readonly Remote channel=new Remote();
    void ServeCommand(){
        channel.Serve(busy,(index,pid)=>{
            if(editing || cooldown.ElapsedMilliseconds<550 || !win.IsEnabled || Native.Front!="Default")throw new InvalidOperationException();
            Options o=Scenes.With(index,current);
            Process task=null;
            if(pid!=0){
                task=Process.GetProcessById(pid);
                try{
                    if(task.SessionId!=Process.GetCurrentProcess().SessionId || task.HasExited)throw new InvalidOperationException();
                    var handle=task.Handle;
                }catch{task.Dispose();throw;}
            }
            Begin(o,false,task,true);
        });
    }
    partial void ExtraMenu(){
        System.Windows.Forms.ToolStripMenuItem parent=null;
        for(int i=0;i<Scenes.Count;i++){
            int n=i;
            if(!Scenes.Exists(n))continue;
            string name;
            try{name=Scenes.Stored(n,current).PresetName;Scenes.With(n,current);}
            catch(Exception){continue;}
            if(parent==null){
                parent=Item(T("按场景保护","Protect with preset"),delegate{});
                parent.Enabled=!busy;
            }
            parent.DropDownItems.Add((n+1)+"   "+(name==""?T("位置 ","Slot ")+(n+1):name.Replace("&","&&")),null,delegate{
                try{var x=Scenes.With(n,current);Post(()=>Begin(x,false));}
                catch(Exception ex){MessageBox.Show(ex.Message,"NotYourPC");}
            });
        }
    }
}
}
