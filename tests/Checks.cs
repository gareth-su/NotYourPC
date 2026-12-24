using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Serialization;
using System.IO.MemoryMappedFiles;
using NotYourPC;
using D=System.Drawing;
class Checks {
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern uint GetDpiForSystem();
    static int n;
    static void Check(bool condition,string label){
        if(!condition)throw new Exception(label);
        Console.WriteLine("OK  "+label);n++;
    }
    [STAThread] public static int Main(string[] args){
        try{
            if(args.Length==3 && args[0]=="--verify-update"){
                UpdateOffer.Verify(File.ReadAllBytes(args[1]),ReleaseInfo.Version,UpdateKey.Modulus,"0.0.0").Check(File.ReadAllBytes(args[2]));
                Console.WriteLine("PASS signed update and binary "+ReleaseInfo.Version);return 0;
            }
            if(args.Length>0)return DesktopLab.Run(args);Run();return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
    static void Render(PanelView v,string name){
        var root=v.Root;root.Measure(new Size(PanelView.W,PanelView.H));root.Arrange(new Rect(0,0,PanelView.W,PanelView.H));root.UpdateLayout();
        var image=new RenderTargetBitmap(PanelView.W*3/2,PanelView.H*3/2,144,144,PixelFormats.Pbgra32);image.Render(root);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using(var stream=File.Create("bin/"+name+".png"))png.Save(stream);
    }
    static void CheckVisibleLabels(DependencyObject element){
        var item=element as FrameworkElement;
        if(item!=null && item.Visibility!=Visibility.Visible)return;
        var b=element as Button;
        if(b!=null && b.Content is string){
            string label=(string)b.Content;
            var text=new FormattedText(label,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                new Typeface(b.FontFamily,b.FontStyle,b.FontWeight,b.FontStretch),b.FontSize,Brushes.Black,1.0);
            var icon=b.Tag as FrameworkElement;
            double available=b.ActualWidth-b.Padding.Left-b.Padding.Right-(icon==null?0:icon.DesiredSize.Width);
            if(label.EndsWith("…") || label.EndsWith("...") || available+1<text.Width || b.ActualHeight+1<text.Height)
                throw new Exception("button text does not fit "+label+" has "+available+" x "+b.ActualHeight+" needs "+text.Width+" x "+text.Height);
        }
        var combo=element as ComboBox;
        if(combo!=null){
            foreach(var choice in combo.Items.OfType<string>()){
                var text=new FormattedText(choice,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                    new Typeface(combo.FontFamily,combo.FontStyle,combo.FontWeight,combo.FontStretch),combo.FontSize,Brushes.Black,1.0);
                if(combo.ActualWidth-42<text.Width)throw new Exception("combo choice may clip: "+choice+" width "+text.Width+" available "+(combo.ActualWidth-42));
            }
        }
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(element);i++)CheckVisibleLabels(VisualTreeHelper.GetChild(element,i));
    }
    internal static void Switch(PanelView p,string id,bool value){
        var field=p.C<CheckBox>(id);field.IsChecked=value;
        field.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    internal static void Click(PanelView p,string id){
        p.C<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void StyleControls(){
        foreach(int rgb in new[]{0,0x274b83})foreach(int rule in new[]{2,4}){
            var solid=new Options{Mode=1,SolidRgb=rgb,Note="AWAY",TextRgb=0xff0000,Bright=100};
            ScreenPlan.Set(solid,"primary",rule);
            using(var image=new D.Bitmap(480,300))using(var canvas=D.Graphics.FromImage(image)){
                canvas.Clear(D.Color.Black);
                Artwork.Paint(canvas,new D.Rectangle(0,0,480,300),solid,new Activity().Light(solid,0),DateTime.Now,0,null,rule);
                bool red=false;
                for(int x=0;x<480 && !red;x++)for(int y=0;y<300;y++){
                    var pixel=image.GetPixel(x,y);
                    if(pixel.R>120 && pixel.G<10 && pixel.B<10){red=true;break;}
                }
                Check(red,"explicit screen rule "+rule+" draws text over global solid "+rgb);
            }
        }
        Check(PanelView.Spectrum(0,1,1)==0xff0000 && PanelView.Spectrum(120,1,1)==0x00ff00 &&
            PanelView.Spectrum(240,1,1)==0x0000ff && PanelView.Spectrum(360,0,1)==0xffffff,"color wheel channels and wrap");
        var drift=new Options{Mode=2,TextRgb=0xff0000,Duration=false,DateStyle=2,Bright=100};
        Func<long,int> anchor=elapsed=>{
            using(var bmp=new D.Bitmap(480,300))using(var g=D.Graphics.FromImage(bmp)){
                g.Clear(D.Color.Black);
                Artwork.Paint(g,new D.Rectangle(0,0,480,300),drift,1,new DateTime(2026,12,23,12,15,0),elapsed,null);
                for(int x=0;x<480;x++)for(int y=0;y<300;y++){
                    var c=bmp.GetPixel(x,y);
                    if(c.R>210 && c.G<10 && c.B<10)return x;
                }
                return -1;
            }
        };
        int origin=anchor(0);
        Check(origin>=0 && anchor(59999)==origin && anchor(60000)==origin && anchor(3600000)==origin,"clock stays anchored");
        using(var ui=new PanelView(new Options{Mode=2,Palette=2},false)){
            Check(Artwork.LetterColor(ui.Read())==0xffd39d && ui.Read().SolidRgb==0,"legacy color and black remain defaults");
            ui.Show(1,1,0);
            Check(ui.C<StackPanel>("Typography").Visibility==Visibility.Visible && ui.C<DockPanel>("DelayRow").Visibility==Visibility.Collapsed,
                "clock opens type settings in place");
            Check(ui.C<Button>("PreviewShift")==null && ui.C<CheckBox>("Drift")==null,"no clock motion controls");
            var brightness=ui.C<Slider>("Bright");var size=ui.C<Slider>("Zoom");
            brightness.Value=73;size.Value=111;
            Check(ui.Read().Bright==73 && ui.Read().Zoom==111,"continuous slider values between old steps");
            Click(ui,"InkPicker");
            var hex=ui.C<TextBox>("Hex");
            hex.Text="#1857DF";
            Check(Artwork.LetterColor(ui.Read())==0x1857df && ui.Read().SolidRgb==0,"text color is independent");
            hex.Text="!oops";
            Check(Artwork.LetterColor(ui.Read())==0x1857df,"invalid hex retains last color");
            Click(ui,"ClosePalette");
            ui.C<ComboBox>("Mode").SelectedIndex=1;
            Check(ui.C<StackPanel>("ColorEditor").Visibility==Visibility.Visible && ui.C<StackPanel>("Typography").Visibility==Visibility.Collapsed
                && ui.C<CheckBox>("Symbol").Visibility==Visibility.Collapsed,"solid mode only shows fill controls");
            hex.Text="#276BA0";
            Click(ui,"Engine");
            var choice=ui.Read();
            Check(choice.SolidRgb==0x276ba0 && choice.TextRgb==0x1857df && choice.DisplayImage=="" && choice.Overlay,"solid color survives engine switch");
            using(var bitmap=new D.Bitmap(64,40))using(var g=D.Graphics.FromImage(bitmap)){
                Artwork.Paint(g,new D.Rectangle(0,0,64,40),choice,new Activity().Light(choice,50000),DateTime.Now,50000,null);
                Check(bitmap.GetPixel(0,0).ToArgb()==unchecked((int)0xff276ba0) && bitmap.GetPixel(63,39)==bitmap.GetPixel(0,0),"opaque fill without text or fading");
            }
            using(var ms=new MemoryStream()){
                new XmlSerializer(typeof(Options)).Serialize(ms,choice);ms.Position=0;
                var copy=Options.Decode(ms);
                Check(copy.TextRgb==choice.TextRgb && copy.SolidRgb==choice.SolidRgb && copy.Zoom==111 && copy.Bright==73,"new color and type settings roundtrip");
            }
            ui.C<ComboBox>("Mode").SelectedIndex=4;
            Check(ui.C<DockPanel>("ClockFontRow").Visibility==Visibility.Collapsed && ui.C<StackPanel>("Typography").Visibility==Visibility.Visible,"message only hides time choices");
            choice.SolidRgb=0x1000000;
            try{choice.Validate();throw new Exception("invalid solid color accepted");}catch(InvalidDataException){Check(true,"alpha rejected");}
        }
        foreach(int theme in new[]{1,2})foreach(bool english in new[]{false,true}){
            var prefix=(english?"en-":"")+(theme==1?"":"dark-");
            using(var ui=new PanelView(new Options{English=english,Theme=theme,Overlay=true},false)){
                Render(ui,prefix+"overlay");
                Check(ui.C<TextBlock>("ModeNote").Text.Contains("Computer Use") && !ui.Read().ClickThrough,"overlay explains setup before input access "+prefix);
                ui.Show(1,1,0);
                ui.C<ComboBox>("Mode").SelectedIndex=1;
                ui.C<TextBox>("Hex").Text="#354C78";
                Render(ui,prefix+"solid");CheckVisibleLabels(ui.Root);
                Check(ui.C<Border>("ColorArea").ActualWidth>350 && ui.C<Slider>("Hue").ActualWidth>350,"usable color field "+prefix);
                ui.C<ComboBox>("Mode").SelectedIndex=2;
                ui.C<Slider>("Bright").Value=91;ui.C<Slider>("Zoom").Value=117;
                Render(ui,prefix+"clock");CheckVisibleLabels(ui.Root);
                Click(ui,"InkPicker");ui.C<TextBox>("Hex").Text="#A1D4FF";
                Render(ui,prefix+"ink");CheckVisibleLabels(ui.Root);
            }
        }
    }
    static void PanelControls(){
        foreach(bool english in new[]{false,true}){
            using(var p=new PanelView(new Options{English=english,Theme=1,Note="never_list_this_note"},false)){
                Check(p.Root.FindName("Quick")==null && p.C<Button>("AiRoute")==null && p.C<Button>("SetupAI")==null,"no duplicate access shortcut "+english);
                var find=p.C<TextBox>("Find");
                var results=p.C<StackPanel>("Results");
                find.Text=english?"privacy":"隐私";
                ((Button)results.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(p.Index==6 && p.Section==3 && p.Subsection==0 && !p.Dirty &&
                    p.C<TextBlock>("AboutRisk").Text.Contains("Alt + Tab"),"search opens privacy with switcher warning "+english);
                var version=File.ReadAllText("VERSION").Trim();
                Check(p.C<TextBlock>("AboutVersion").Text.EndsWith(version),"About shows full release version "+english);
                find.Text="MIT";
                ((Button)results.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var terms=p.C<TextBox>("LicenseText");
                Check(p.Index==6 && p.Section==3 && p.Subsection==1 && terms.IsReadOnly &&
                    terms.Text.Replace("\r","")==File.ReadAllText("LICENSE").Replace("\r","") && !p.Dirty,"embedded MIT terms match LICENSE "+english);
                find.Text=english?"check for updates":"检查更新";
                ((Button)results.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(p.Index==6 && p.Section==3 && p.Subsection==2 && !p.Dirty && !p.Read().AutoUpdate,"find updates without opt-in "+english);
                p.RenderUpdates(UpdateStep.Ready,null,100,true);
                Switch(p,"AutoUpdate",true);
                Check(!p.C<Button>("UpdateInstall").IsEnabled && p.Dirty && p.Read().AutoUpdate,"pending settings prevent restart "+english);
                Switch(p,"AutoUpdate",false);
                Check(p.C<Button>("UpdateInstall").IsEnabled && !p.Dirty,"unchanged settings restore update controls "+english);
                find.Text="never_list_this_note";
                Check(results.Children.Count==1 && results.Children[0] is TextBlock && !p.Dirty,"search omits personal settings "+english);
                find.Text="F10";
                Check(results.Children.Count==2 && results.Children[0] is Button && !p.Dirty,"find shortcut by F10 "+english);
                ((Button)results.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(p.Index==1 && p.Section==2 && p.Subsection==0 && find.Text=="" && !p.Dirty,"search opens section without changing settings "+english);
                find.Text="PIN";
                ((Button)results.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(p.Index==1 && p.Section==2 && p.Subsection==1 && !p.Dirty,"search finds PIN "+english);
                foreach(var request in new[]{english?"Return":"返回",english?"Enter":"进入",english?"Entry & return":"进入与返回"}){
                    find.Text=request;
                    var hit=results.Children.OfType<Button>().First();
                    hit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(p.Index==1 && p.Section==2 && p.Subsection==(request==(english?"Return":"返回")?1:0) && !p.Dirty,
                        "search targets the matching nested view "+request);
                }
                p.Show(6,2);
                for(int i=3;i<=8;i++){
                    Click(p,"Theme"+i);p.Read().Validate();
                    Render(p,(english?"en-":"")+"theme"+i);CheckVisibleLabels(p.Root);
                    Check(p.Dirty && p.Read().Theme==i && p.C<ScrollViewer>("Scroll").ScrollableHeight==0,"appearance fits "+i+" "+english);
                }
                Click(p,"Theme1");
                Check(!p.Dirty && ((SolidColorBrush)p.Tone("Paper")).Color==Colors.White,"reverting theme restores original");
                p.C<Button>("Theme2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(p.Dirty && p.Read().Theme==2 && p.Read().Note=="never_list_this_note","theme selection only edits draft "+english);
                p.Show(1);
                p.C<Button>("Engine").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(p.Read().Overlay && !p.Read().ClickThrough && !p.Read().Capture && p.C<CheckBox>("Capture").IsEnabled,"overlay choice leaves both access settings off "+english);
                p.Show(0);p.UpdateClock(new DateTime(2026,12,22,23,59,59));
                var hand=(RotateTransform)p.C<Grid>("Dial").Children[0].RenderTransform;
                bool late=p.C<TextBlock>("Time").Text=="23:59" && hand.Angle==354;
                p.UpdateClock(new DateTime(2026,12,23,0,0,0));
                Check(late && p.C<TextBlock>("Time").Text=="00:00" && hand.Angle==0,"clock crosses midnight "+english);
                p.Text("Notice",String.Concat(Enumerable.Repeat("Very long warning. ",80)));
                p.Root.Measure(new Size(PanelView.W,PanelView.H));p.Root.Arrange(new Rect(0,0,PanelView.W,PanelView.H));p.Root.UpdateLayout();
                var notice=p.C<TextBlock>("Notice");
                Check(notice.TextTrimming==TextTrimming.None && notice.ActualHeight>100 && ((ScrollViewer)notice.Parent).ScrollableHeight>0,"wrapped notice scrolls instead of clipping "+english);
            }
        }
    }
    static void PanelJourneys(){
        StyleControls();
        PanelControls();
        foreach(bool english in new[]{false,true}){
            using(var idle=new PanelView(new Options{English=english},false)){
                Check(idle.Root.FindName("Gesture")==null && idle.C<TextBlock>("State").Visibility==Visibility.Collapsed &&
                    idle.C<TextBlock>("Notice").Text=="" && idle.C<TextBlock>("ModeNote").Visibility==Visibility.Collapsed &&
                    idle.C<Button>("KeyRoute").ToolTip.ToString().Contains("F10") && idle.C<Button>("Hide").ToolTip!=null,
                    "idle home keeps instructions contextual "+english);
                idle.Show(1,2);
                var tabs=idle.C<StackPanel>("Tabs");
                var inner=idle.C<TabControl>("KeyTabs");
                Check(tabs.Children.Count==3 && idle.SectionCount(1)==3 &&
                    ((Button)tabs.Children[2]).Content.ToString()==(english?"Entry & return":"进入与返回") &&
                    inner.Items.Count==2 && ((TabItem)inner.Items[0]).Header.ToString()==(english?"Enter":"进入") &&
                    ((TabItem)inner.Items[1]).Header.ToString()==(english?"Return":"返回"),"nested shortcut hierarchy "+english);
                Check(idle.C<CheckBox>("SyncKeys").IsChecked==true && idle.Subsection==0 &&
                    idle.C<TextBlock>("EntrySample").Text==idle.Read().Entry,"synchronized by default "+english);
                inner.SelectedIndex=1;
                var exit=idle.C<ComboBox>("Exit");
                Check(idle.Section==2 && idle.Subsection==1 && exit.Items.Count==4 && !idle.Dirty,"return editor includes four gestures "+english);
                exit.SelectedIndex=2;
                idle.C<ComboBox>("End").SelectedIndex=3;
                Check(idle.Read().Leave=="Ctrl + Shift + F5" && idle.Read().Entry==idle.Read().Leave &&
                    idle.C<TextBlock>("ReturnSample").Text==idle.Read().Leave && !idle.Read().PollEntry,"sync follows function chord "+english);
                exit.SelectedIndex=1;
                Check(idle.Read().EntryKind==1 && idle.Read().PollEntry && idle.Read().Leave==idle.Read().Entry,"sync follows hold "+english);
                exit.SelectedIndex=3;idle.C<ComboBox>("EndMods").SelectedIndex=2;idle.C<ComboBox>("EndLetter").SelectedIndex=21;
                Check(idle.Read().Entry=="Alt + Shift + V" && idle.Read().SameChord(idle.Read()),"sync follows custom letter chord "+english);
                idle.Root.Measure(new Size(PanelView.W,PanelView.H));idle.Root.Arrange(new Rect(0,0,PanelView.W,PanelView.H));idle.Root.UpdateLayout();
                CheckVisibleLabels(idle.Root);
                inner.SelectedIndex=0;
                Check(idle.C<ComboBox>("Enter").SelectedIndex==3 && idle.C<ComboBox>("Key").SelectedIndex==21 &&
                    idle.C<ComboBox>("Mods").SelectedIndex==2,"shared controls reflect return edits "+english);
                idle.C<ComboBox>("Key").SelectedIndex=24;
                Check(idle.Subsection==0 && idle.Read().Leave=="Alt + Shift + Y" && idle.Read().Entry==idle.Read().Leave &&
                    idle.C<ComboBox>("EndLetter").SelectedIndex==24,"edit shared shortcut directly from entry "+english);
                idle.C<ComboBox>("Key").SelectedIndex=21;
                inner.SelectedIndex=1;
                Switch(idle,"SyncKeys",false);inner.SelectedIndex=0;
                idle.C<ComboBox>("Enter").SelectedIndex=1;idle.C<ComboBox>("Start").SelectedIndex=6;
                Check(idle.C<CheckBox>("SyncKeys").IsChecked==false && idle.Read().EntryKind==1 && idle.Read().EntryKey==119 &&
                    idle.Read().Leave=="Alt + Shift + V","independent entry hold and return combination "+english);
                Switch(idle,"SyncKeys",true);
                Check(idle.Read().Entry=="Alt + Shift + V" && idle.C<CheckBox>("HomeSync").IsChecked==true,"return wins on sync "+english);
                Switch(idle,"SyncKeys",false);
                Check(idle.Read().EntryKind==1 && idle.Read().EntryKey==119,"restores independent entry "+english);
            }
        }
        using(var home=new PanelView(new Options{English=true,Theme=1},false)){
            Render(home,"home-clean");
            home.Feedback("Saved");home.ExpireFeedback(DateTime.UtcNow.AddSeconds(4));
            Check(home.C<TextBlock>("Notice").Text=="","success message expires");
            home.Feedback("Saved");home.Text("Notice","Warning");home.ExpireFeedback(DateTime.UtcNow.AddSeconds(4));
            Check(home.C<TextBlock>("Notice").Text=="Warning","fresh warning survives old feedback timeout");
            Check(home.C<Button>("Save").Visibility==Visibility.Collapsed && home.C<Button>("Go").Parent==home.C<StackPanel>("HeroActions") &&
                home.C<TextBlock>("Time").Text.Contains(":") && home.C<Button>("Hide").IsEnabled,"clock and live commands share the home screen");
            Check(!home.Dirty && home.C<Button>("Go").Content.ToString()=="Protect now" &&
                home.C<StackPanel>("DraftBar").Visibility==Visibility.Collapsed,"clean dashboard actions");
            Check(home.C<Button>("HomeSlot4")==null && home.C<Button>("EditCover").Visibility==Visibility.Visible,
                "overview links directly to appearance with no slot tiles");
            Switch(home,"HomeSync",false);Click(home,"EntryRoute");
            Check(home.Section==2 && home.Subsection==0 && home.C<CheckBox>("SyncKeys").IsChecked==false,"overview edits shortcut sync directly");
            home.Show(0);Click(home,"KeyRoute");
            Check(home.Section==2 && home.Subsection==1 && home.Index==1,"overview return link reaches password and gestures");
            home.Show(0);
            home.Show(2);Click(home,"Slot4");
            Check(home.SceneIndex==4 && home.C<TextBox>("SceneName").Text=="" &&
                home.C<Button>("SceneLoad").Visibility==Visibility.Collapsed,"empty position opens editor without a template");
            Check(home.Index==2 && home.Section==0 && home.Dirty && !home.Read().Capture,"browsing empty slots preserves pending edits");
            home.Show(0);
            Click(home,"HomeOverlay");home.C<ComboBox>("HomeMode").SelectedIndex=2;
            home.C<ComboBox>("HomeIdle").SelectedIndex=2;
            Switch(home,"HomeAwake",false);Switch(home,"HomeAuto",true);
            Check(home.Index==0 && home.Dirty && home.Read().Overlay && home.Read().Mode==2 && home.Read().Idle==3 &&
                !home.Read().Awake && home.Startup && !home.Read().Capture && !home.Read().ClickThrough,"edit protection, display, idle, sleep, startup in place");
            Check(home.C<ComboBox>("Mode").SelectedIndex==2 && home.C<ComboBox>("Idle").SelectedIndex==2 &&
                home.C<CheckBox>("Auto").IsChecked==true && home.C<CheckBox>("Awake").IsChecked==false,"overview edits reach settings");
            home.Show(3);Switch(home,"Awake",true);
            home.Show(4);home.C<ComboBox>("Idle").SelectedIndex=1;
            home.Show(4,1);Switch(home,"Auto",false);home.Show(1,1);home.C<ComboBox>("Mode").SelectedIndex=1;
            home.Show(0);
            Check(home.C<ComboBox>("HomeMode").SelectedIndex==1 && home.C<ComboBox>("HomeIdle").SelectedIndex==1 &&
                home.C<CheckBox>("HomeAuto").IsChecked==false && home.C<CheckBox>("HomeAwake").IsChecked==true,"settings edits reach overview");
            home.Show(4);
            var clock=home.C<CheckBox>("Schedule");
            Check(home.C<DockPanel>("HourRow").Visibility==Visibility.Collapsed,"scheduled time hidden while off");
            clock.IsChecked=true;clock.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(home.Read().Schedule==12*60 && home.C<DockPanel>("HourRow").Visibility==Visibility.Visible &&
                home.C<DockPanel>("MinuteRow").Visibility==Visibility.Visible,"scheduled time appears on enable");
            home.C<ComboBox>("Minute").SelectedIndex=47;
            home.Show(0);
            Check(home.Read().Schedule==767 && home.Dirty && home.C<StackPanel>("DraftBar").Visibility==Visibility.Visible &&
                home.C<Button>("Go").Content.ToString()=="Save & protect","draft actions survive navigation");
            Check(home.C<Button>("Save").Visibility==Visibility.Visible && home.C<Button>("Revert").IsEnabled,"unsaved home offers save and discard");
        }
        foreach(bool english in new[]{false,true})foreach(int theme in new[]{1,2}){
            using(var v=new PanelView(new Options{Theme=theme,English=english,Schedule=840,FollowReturn=false},false)){
                v.Dirty=true;
                int count=0;
                for(int i=0;i<7;i++)for(int j=0;j<v.SectionCount(i);j++)for(int k=0;k<v.ViewCount(i,j);k++){
                    v.Show(i,j,k);count++;
                    var root=v.Root;
                    root.Measure(new Size(PanelView.W,PanelView.H));root.Arrange(new Rect(0,0,PanelView.W,PanelView.H));root.UpdateLayout();
                    CheckVisibleLabels(root);
                    var body=v.C<StackPanel>("Body");var scroll=v.C<ScrollViewer>("Scroll");
                    if(body.Children.Count!=1 || body.ActualHeight<40 || scroll.ViewportWidth<body.Width-1 ||
                        (i==0 && v.C<Button>("Go").ActualHeight<40) || v.C<Button>("Save").ActualWidth<30 || v.C<StackPanel>("Tabs").DesiredSize.Width>body.Width)
                        throw new Exception("unreachable panel "+i+"/"+j+" size "+body.ActualHeight+" viewport "+scroll.ViewportWidth);
                }
                Check(count==21,"21 views, button and dropdown widths with unsaved header, language "+(english?"EN":"ZH")+" theme "+theme);
            }
        }
        using(var ai=new PanelView(new Options{Overlay=true,ClickThrough=true,Capture=true,Mode=1,Theme=2},false)){
            Check(ai.C<TextBlock>("ModeNote").Text.Contains("会允许") && ai.C<TextBlock>("ModeNote").Text.Contains("本机键鼠") && ai.C<TextBlock>("ModeNote").Text.Contains("共享"),"AI overview warns about input and sharing");
            Check(ai.C<TextBlock>("ModeNote").Text.Contains("Alt + Tab"),"switcher risk on overview");
            ai.Show(1);Render(ai,"ai-options");
            Check(ai.C<TextBlock>("SwitcherWarning").Text.Contains("Alt + Tab") && ai.C<TextBlock>("SwitcherWarning").ActualHeight>0,"switcher risk next to overlay options");
            ai.Show(0);Render(ai,"dark-ai-overview");
        }
        using(var custom=new PanelView(new Options{English=true,Theme=1,Overlay=true,ClickThrough=true,Opacity=65,
            Capture=true,Twelve=true,FollowReturn=false,ExitStyle=2,AcOnly=true,KeepMinutes=1440},false)){
            custom.Dirty=true;custom.Show(0);Render(custom,"long-home");
            Check(custom.C<TextBlock>("ModeNote").ActualHeight>0 &&
                custom.C<Button>("KeyRoute").ToolTip.ToString().Contains(custom.Read().Entry) && custom.C<StackPanel>("HeroActions").ActualWidth<600,"long English home and custom keys fit");
            custom.Show(1);Render(custom,"long-protection");
        }
    }
    static void OverlayImages(){
        string path=Path.GetFullPath("bin/photo-"+Guid.NewGuid()+".png");
        string settings=path+".xml";
        try{
            DesktopLab.SampleImage(path);
            var source=new Options{Mode=1,Overlay=true,Capture=true,ClickThrough=true,Theme=1,
                Rules="retain:5",MonitorSeconds=120,Slides=path+"|"+path,Background=path,Ambient=true};
            using(var p=new PanelView(source,false)){
                p.ApplyOverlayImage(null);
                Check(!p.Dirty && p.C<ComboBox>("HomeMode").Items.Count==5 && !p.Read().PictureCover,"cancel photo leaves original cover intact");
                p.C<ComboBox>("HomeMode").SelectedIndex=3;
                Check(p.Index==1 && p.Section==1 && p.Subsection==0 && p.C<StackPanel>("PhotoControls").Visibility==Visibility.Visible && !p.C<CheckBox>("CyclePhotos").IsEnabled,"choose photo inline");
                bool missing=false;
                try{p.Read().Validate();}catch(InvalidDataException){missing=true;}
                Check(missing,"cannot save empty photo");
                p.ApplyOverlayImage(path);
                var photo=p.Read();
                Check(photo.PictureCover && photo.DisplayStyle==3 && p.C<ComboBox>("HomeMode").SelectedIndex==3 &&
                    p.C<ComboBox>("Mode").SelectedIndex==3 && p.C<Image>("HomePicture").Source!=null &&
                    photo.Mode==1 && photo.Overlay && photo.Capture && photo.ClickThrough && photo.Opacity==100 &&
                    photo.Rules==source.Rules && photo.MonitorSeconds==120 && photo.Slides==source.Slides,"photo changes only the overlay artwork");
                Check(new Activity().Light(photo,999999)==1 && Preferences.NeedsConfirmation(photo,source),"image mode remains visible and requires local confirmation");
                photo.Save(settings);
                var saved=Options.Load(settings);
                Check(saved.PictureCover && saved.OverlayImage==path && saved.Capture && saved.ClickThrough,"overlay image roundtrip");
                var isolatedPhoto=saved.Copy();isolatedPhoto.Overlay=isolatedPhoto.Capture=isolatedPhoto.ClickThrough=false;
                isolatedPhoto.Save(settings);
                Check(Options.Load(settings).PictureCover,"new isolated photo selection survives restart");
                var legacy=File.ReadAllText(settings).Replace("<SharedCover>true</SharedCover>","");
                File.WriteAllText(settings,legacy);
                var migrated=Options.Load(settings);
                Check(migrated.DisplayStyle==1 && !migrated.UseOverlayImage && migrated.OverlayImage==path,"legacy isolated photo remains dormant");
                File.WriteAllText(settings,legacy.Replace("<Overlay>false</Overlay>","<Overlay>true</Overlay>"));
                Check(Options.Load(settings).PictureCover,"legacy overlay image remains active");
                var safe=Preferences.PublicCopy(saved);
                Check(safe.OverlayImage=="" && !safe.UseOverlayImage && safe.Background=="" && safe.Slides=="" && !safe.Capture && !safe.ClickThrough,
                    "public export strips overlay and shared pictures");
                try{p.ApplyOverlayImage(path+".missing.png");throw new Exception("missing image accepted");}
                catch(FileNotFoundException){Check(p.Read().OverlayImage==path,"invalid replacement keeps prior selection");}
                using(var pic=ScreenPlan.Frame(photo,1))
                using(var frame=new D.Bitmap(320,160))
                using(var g=D.Graphics.FromImage(frame)){
                    Action paint=()=>{g.Clear(D.Color.Magenta);Artwork.Paint(g,new D.Rectangle(0,0,320,160),photo,1,DateTime.Now,0,pic);};
                    paint();
                    Check(frame.GetPixel(10,80).ToArgb()==D.Color.Black.ToArgb() && frame.GetPixel(290,80).G>140,
                        "transparent PNG uses opaque black base");
                    photo.FitOverlayImage=true;paint();
                    Check(frame.GetPixel(290,80).ToArgb()==D.Color.Black.ToArgb() && frame.GetPixel(210,80).G>140,"fit leaves opaque bars");
                    photo.OverlayClock=true;paint();
                    Check(frame.GetPixel(210,80).G<140,"clock dims the image");
                    g.Clear(D.Color.Magenta);Artwork.Paint(g,new D.Rectangle(0,0,320,160),photo,1,DateTime.Now,0,null);
                    Check(frame.GetPixel(180,80).ToArgb()==D.Color.Black.ToArgb(),"missing image suppresses ambient gradient and clock");
                }
                p.Show(1,1,0);Switch(p,"PhotoClock",true);p.C<ComboBox>("FitImage").SelectedIndex=1;
                Check(p.Read().FitOverlayImage && p.Read().OverlayClock,"fit and clock control binding");
                Render(p,"overlay-image-options");CheckVisibleLabels(p.Root);
                p.Show(0);Render(p,"overlay-image-home");CheckVisibleLabels(p.Root);
                Check(p.C<ScrollViewer>("Scroll").ScrollableHeight==0,"image actions and both hotkeys fit on overview");
                p.Show(0);p.C<ComboBox>("HomeMode").SelectedIndex=1;
                Check(!p.Read().PictureCover && p.Read().OverlayImage==path && ScreenPlan.Frame(p.Read(),0)==null &&
                    new Activity().Light(p.Read(),0)==0 && p.Read().Capture && p.Read().ClickThrough,"explicit black bypasses image without losing access flags");
                p.C<ComboBox>("HomeMode").SelectedIndex=3;
                Click(p,"HomeIsolate");
                Check(p.Read().PictureCover && p.Read().DisplayStyle==3 && p.C<ComboBox>("HomeMode").Items.Count==5 &&
                    !p.Read().Capture && !p.Read().ClickThrough,"isolated desktop preserves photo without granting access");
                Click(p,"HomeOverlay");
                Check(p.Read().PictureCover && !p.Read().Capture && !p.Read().ClickThrough,"restore image without restoring AI access");
                p.Show(1);Switch(p,"Capture",true);Switch(p,"Click",true);var reset=p.Read();
                Check(reset.PictureCover && reset.DisplayStyle==3 && reset.OverlayImage==path && reset.Capture && reset.ClickThrough,
                    "independent overlay switches preserve selected photo");
                string second=path+"-two.png";
                try{
                    using(var b=new D.Bitmap(20,20)){using(var g=D.Graphics.FromImage(b))g.Clear(D.Color.Red);b.Save(second,D.Imaging.ImageFormat.Png);}
                    p.Show(1,1,0);p.ApplyPhotos(new[]{path,second});
                    Check(p.C<CheckBox>("CyclePhotos").IsEnabled && !p.Read().PhotoCycle && p.Read().FrameAt(60000)==0,"slideshow opt-in");
                    Switch(p,"CyclePhotos",true);p.C<ComboBox>("PhotoSeconds").SelectedIndex=0;
                    var album=p.Read();album.Validate();
                    var invalid=album.Copy();invalid.PhotoSlides=@"\\example\remote.png";
                    bool rejected=false;try{invalid.Validate();}catch(InvalidDataException){rejected=true;}
                    Check(rejected,"additional images must be local");
                    invalid.PhotoSlides=String.Join("|",Enumerable.Repeat(second,20));
                    rejected=false;try{invalid.Validate();}catch(InvalidDataException){rejected=true;}
                    Check(rejected,"at most twenty pictures");
                    var old=File.ReadAllText(settings).Replace("</Options>","<Drift>true</Drift></Options>");
                    using(var oldStream=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(old))){
                        var prior=Options.Decode(oldStream);
                        Check(!prior.PhotoCycle && prior.PhotoSeconds==30,"retired shift field and previous single image settings accepted");
                    }
                    Check(album.PhotoCycle && album.FrameAt(4999)==0 && album.FrameAt(5000)==1 && album.FrameAt(10000)==2,"photo interval");
                    using(var b=ScreenPlan.Frame(album,1))using(var c=ScreenPlan.Frame(album,2))
                        Check(b.GetPixel(0,0).R==255 && b.Width==20 && c.Width!=20,"second image and wrap");
                    var cleaned=Preferences.PublicCopy(album);
                    Check(!cleaned.CyclePhotos && cleaned.PhotoSlides=="" && cleaned.OverlayImage=="" && Preferences.NeedsConfirmation(album,cleaned),"no private album in export");
                    var still=album.Copy();still.CyclePhotos=false;
                    Check(Preferences.NeedsConfirmation(album,still),"external cycle change requires confirmation");
                    album.Theme=8;album.Save(second+".xml");
                    var restored=Options.Load(second+".xml");
                    Check(restored.Theme==8 && restored.PhotoCycle && restored.PhotoSlides==second && restored.PhotoSeconds==5,"album round-trip");
                    Switch(p,"PhotoClock",false);
                    Render(p,"photo");CheckVisibleLabels(p.Root);
                    using(var dark=new PanelView(new Options{Theme=2},false)){
                        dark.Show(1,1,0);dark.ApplyPhotos(new[]{path,second});Switch(dark,"CyclePhotos",true);
                        Render(dark,"dark-photo");CheckVisibleLabels(dark.Root);
                    }
                    Switch(p,"CyclePhotos",false);
                    Check(!p.Read().PhotoCycle && p.Read().PhotoSlides==second,"stopping preserves selection");
                }finally{File.Delete(second);File.Delete(second+".xml");}
                Click(p,"OverlayClear");
                Check(!p.Read().UseOverlayImage && p.Read().OverlayImage=="" && p.Read().Slides==source.Slides,"clear only the overlay image");
            }
            File.Delete(path);
            using(var p=new PanelView(Options.Load(settings),false)){
                Check(p.C<TextBlock>("ModeNote").Text.Contains("黑色") && p.C<Image>("HomePicture").Source!=null,
                    "missing file warning and black preview");
            }
        }finally{File.Delete(path);File.Delete(settings);}
    }
    static void Additional(){
        OverlayImages();
        using(var ui=new PanelView(new Options{Mode=2,Note="away",Theme=1},false)){
            ui.Show(1);
            ui.C<ComboBox>("MethodMode").SelectedIndex=0;
            Check(ui.Read().Mode==0 && ui.C<ComboBox>("HomeMode").SelectedIndex==0,"shared method panel edits overview style");
            ui.C<ComboBox>("MethodMode").SelectedIndex=2;
            ui.Show(0);
            Click(ui,"EditCover");
            Check(ui.Index==1 && ui.Section==1 && ui.Subsection==0 && ui.ViewCount(1,1)==3,"shared visual editor route");
            var save=ui.C<Button>("Save");var owner=save.Parent;
            ui.C<ComboBox>("Mode").SelectedIndex=1;
            ui.Show(6,2);
            Check(save.Parent==owner && save.Visibility==Visibility.Visible,"single stable save button across pages");
            ui.C<ComboBox>("Mode").SelectedIndex=2;
            Check(!ui.Dirty && save.Visibility==Visibility.Collapsed,"return to original selection clears pending state");
            ui.Show(1,1,0);
            ui.C<ComboBox>("ClockFont").SelectedIndex=2;
            foreach(int style in new[]{0,1,2,4}){
                ui.C<ComboBox>("Mode").SelectedIndex=style;
                Click(ui,"Engine");
                var choice=ui.Read();
                Check(choice.Overlay && choice.DisplayStyle==style && choice.Note=="away" && choice.ClockFont==2,"shared style "+style);
                Click(ui,"Isolate");
                Check(!ui.Read().Overlay && ui.Read().DisplayStyle==style,"isolation preserves style "+style);
            }
            Check(new Activity().Light(ui.Read(),100000)==1 && ui.Read().DisplayImage=="","message remains visible without a clock or image");
        }
        PanelJourneys();
        using(var map=MemoryMappedFile.CreateNew(null,Wire.Size))
        using(var wire=map.CreateViewAccessor()){
            foreach(int statusCode in new[]{-4,-3,0,1}){
                wire.Write(Wire.Ready,0);
                string failure="";
                try{Session.WaitForCover(new Options{English=true},wire,()=>{wire.Write(Wire.Ready,statusCode);return false;});}
                catch(Exception ex){failure=ex.Message;}
                Check(failure.Contains(statusCode==-4?"capture exclusion":statusCode==-3?"opacity":"Cannot prepare cover"),"final status after child exit "+statusCode);
            }
            wire.Write(Wire.Ready,0);
            int polls=0;
            Session.WaitForCover(new Options(),wire,()=>{polls++;wire.Write(Wire.Ready,1);return true;});
            Check(polls==1,"running child signals ready");
        }
        var original=new Options{Rules="A:5|B:2",Mode=2,Opacity=65,MonitorSeconds=30,Idle=4,EndKey=119,
            Awake=false,History=true,AcOnly=true,Note="keep",English=true};
        using(var p=new PanelView(original,true)){
            p.Show(1);
            Check(!p.Dirty && p.C<Border>("OverlaySettings").Visibility==Visibility.Collapsed,"hide both switches on isolated desktop");
            Click(p,"Engine");
            Check(!p.Read().Capture && !p.Read().ClickThrough && p.C<Border>("OverlaySettings").Visibility==Visibility.Visible,"both switches initially off");
            Switch(p,"Capture",true);
            Check(p.Read().Capture && !p.Read().ClickThrough && p.C<TextBlock>("CaptureWarning").Visibility==Visibility.Visible,"capture alone shows sharing warning");
            Switch(p,"Click",true);Switch(p,"Capture",false);
            Check(!p.Read().Capture && p.Read().ClickThrough && p.C<TextBlock>("CaptureWarning").Visibility==Visibility.Collapsed,"click-through alone does not enable capture");
            Switch(p,"Capture",true);
            var draft=p.Read();
            Check(draft.Overlay && draft.Capture && draft.ClickThrough && draft.Mode==2 && draft.Opacity==65,"both switches on preserve opacity");
            Check(draft.Rules==original.Rules && draft.MonitorSeconds==30 && ScreenPlan.Get(draft,"A")==5,"switches preserve display exemptions and screen-off timer");
            Check(draft.Idle==4 && draft.EndKey==119 && !draft.Awake && draft.History && draft.AcOnly && draft.Note=="keep" &&
                p.Startup && !original.Overlay && !original.Capture && !original.ClickThrough,"only draft access changes");
            Check(Preferences.NeedsConfirmation(draft,original) && !Preferences.PublicCopy(draft).ClickThrough &&
                !Preferences.PublicCopy(draft).Capture,"AI access cannot leak into public export");
            using(var ai=new PanelView(draft,true)){
                ai.C<Button>("Isolate").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var isolated=ai.Read();
                Check(isolated!=null && !isolated.Overlay && !isolated.Capture && !isolated.ClickThrough && isolated.EndKey==119,
                    "explicit return to isolated desktop disables both access options");
            }
        }
        using(var p=new PanelView(new Options{Pin=PinGate.Create("841739"),Recovery=PinGate.Create(PinGate.NewCode(),true)},false)){
            p.Show(1);Click(p,"Engine");
            Check(!p.C<Button>("HomeOverlay").IsEnabled && !p.C<Button>("Engine").IsEnabled && !p.Read().Overlay &&
                !p.C<CheckBox>("Capture").IsEnabled && !p.C<CheckBox>("Click").IsEnabled,"PIN prevents overlay access");
        }
        Check(!PanelView.SystemDark(()=>null)&&!PanelView.SystemDark(()=>"0")&&PanelView.SystemDark(()=>0)&&!PanelView.SystemDark(()=>1),"theme fallback for missing and malformed values");
        Check(!PanelView.SystemDark(()=>{throw new UnauthorizedAccessException();}),"theme fallback for denied access");
        Check(SessionState.Sample(false,false,true,false,false)==SessionEnd.CoverExited,"cover exit is abnormal");
        Check(SessionState.Sample(false,false,false,true,false)==SessionEnd.HeartbeatLost,"heartbeat loss is abnormal");
        Check(SessionState.Sample(false,false,false,false,true)==SessionEnd.UnexpectedDesktop,"unexpected return is abnormal");
        Check(SessionState.Sample(false,true,true,false,false)==SessionEnd.CoverExited,"trial expiry cannot hide cover failure");
        Check(SessionState.Sample(false,true,false,false,false)==SessionEnd.TrialExpired,"trial timeout stays available");
        Check(SessionState.Sample(true,false,false,false,false)==SessionEnd.Returned,"requested exit stays normal");
        Check(SessionState.Sample(false,false,false,false,false)==SessionEnd.Running,"healthy session stays active");
        foreach(var e in new[]{SessionEnd.CoverExited,SessionEnd.HeartbeatLost,SessionEnd.UnexpectedDesktop}){
            var fault=e;string message=SessionState.FinalReason(ref fault,new Options{English=true},false,true);
            Check(fault==e && message.Contains("interrupted") && message.Contains("Delayed return"),"preserve delayed fault "+e);
        }
        var hold=new HoldGesture();
        Check(!hold.Sample(0,true,2000)&&!hold.Sample(3100,true,2000),"held entry cannot trigger hold return");
        hold.Sample(3200,false,2000);
        Check(!hold.Sample(3500,true,2000)&&!hold.Sample(5499,true,2000)&&hold.Sample(5500,true,2000)&&!hold.Sample(5600,true,2000),"hold return fires once at 2 seconds");
        var auto=new Automation();
        var daily=new Options{Schedule=60};
        var day=new DateTime(2026,1,1,1,0,0);
        Check(auto.Due(daily,day,10,2),"schedule due");
        auto.Warn(10);
        Check(!auto.Due(daily,day,10009,11000)&&auto.Due(daily,day,10010,11000),"countdown 10 seconds");
        auto.Restart();
        Check(!auto.Due(daily,day,12000,10)&&auto.Due(daily,day.AddDays(1),12001,3),"one schedule per day");
        auto.Warn(12001);
        Check(!auto.Due(daily,day.AddDays(1),14001,0)&&!auto.Pending,"scheduled cancellation");
        var idleGate=new Automation();var idle=new Options{Idle=3};
        Check(!idleGate.Due(idle,day,179999,500000)&&idleGate.Due(idle,day,180000,500000),"idle threshold");
        idleGate.Warn(180000);
        Check(!idleGate.Due(idle,day,189999,50)&&!idleGate.Pending,"input cancels idle warning");
        using(var lease=new PowerLease(flags=>0)){
            lease.Transition(true);Check(lease.Failed && !lease.Active,"power denial cannot end cover");
        }
        int calls=0;
        Check(!Native.ReturnToDefault("guard",()=>"Winlogon",()=>{calls++;return true;},()=>{})&&calls==0,"no secure desktop switch");
        Check(!Native.ReturnToDefault("guard",()=>"guard",()=>{calls++;return false;},()=>{})&&calls==15,"bounded restore");
        Check(!Native.ReturnToDefault("guard",()=>"guard",()=>true,()=>{}),"return must observe default desktop");
        using(var live=System.Diagnostics.Process.GetCurrentProcess())
            Check(!Session.Exited(live),"no false exit for a live process with power disabled");
        var watch=new VolumeEvents();
        var msg=System.Runtime.InteropServices.Marshal.AllocHGlobal(20);
        try{
            System.Runtime.InteropServices.Marshal.WriteInt32(msg,16,1);watch.OnNotify(msg);
            Check(!watch.Released,"mute notification retains ownership");
            System.Runtime.InteropServices.Marshal.WriteInt32(msg,16,0);watch.OnNotify(msg);
            System.Runtime.InteropServices.Marshal.WriteInt32(msg,16,1);watch.OnNotify(msg);
            Check(watch.Released,"user mute change revokes restoration permanently");
        }finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(msg);}
        string active="Winlogon";int attempts=0;
        Func<bool> restore=()=>{attempts++;if(attempts==2)active="Default";return true;};
        Check(!RecoveryPending.Attempt("guard",()=>active,restore)&&attempts==0,"late recovery leaves lock screen alone");
        active="guard";
        Check(!RecoveryPending.Attempt("guard",()=>active,restore)&&RecoveryPending.Attempt("guard",()=>active,restore)&&attempts==2,"host retries independently after cover failure");
        Directory.CreateDirectory(Records.Dir);
        var historyPath=Path.Combine(Records.Dir,"history.txt");
        string oldRow=DateTime.Now.AddDays(-5).Ticks+"\t12000\tdGVzdA==";
        File.WriteAllText(historyPath,oldRow);
        History.Read(new Options{Retention=1,History=true});
        Check(File.ReadAllText(historyPath)==oldRow,"preview cannot delete reports");
        History.Prune(new Options{Retention=1,History=true});
        Check(File.ReadAllText(historyPath)=="","committed retention prunes reports");
        File.WriteAllText(historyPath,oldRow);
        History.Prune(new Options{Retention=1,History=false});
        Check(File.ReadAllText(historyPath)=="" && Tray.CleanupDue(day,day.AddDays(1))&&!Tray.CleanupDue(day,day.AddMinutes(1)),"midnight retention independent of recording");
        var prior=new SessionTime(DateTime.Today.AddMinutes(-1),120000);
        var policy=new Options{History=true,Retention=2};
        History.Save(policy,"delayed fault",prior);
        long todayMs;
        var savedRows=History.Filter(File.ReadAllLines(historyPath),DateTime.Now,2,out todayMs);
        Check(todayMs==0 && savedRows.Length==1 && savedRows[0].StartsWith(prior.Ended.Ticks+"\t120000\t"),"delayed fault attributed to actual end date");
        Check(prior.Range(prior.Ended.AddMinutes(-2))=="23:57:00 → 23:59:00","report time frozen before cleanup");
        policy.Retention=1;
        History.Save(policy,"expired fault",prior);
        Check(File.ReadAllText(historyPath)=="","do not reinsert expired delayed fault");
        var later=DateTime.Now.AddMinutes(20);
        string afterRollback=later.Ticks+"\t12000\tdGVzdA==";
        File.WriteAllLines(historyPath,new[]{oldRow,afterRollback});
        History.Prune(policy);
        Check(File.ReadAllLines(historyPath).SequenceEqual(new[]{afterRollback}),"clock rollback cannot delete in-policy history during cleanup");
        History.Save(policy,"current session",new SessionTime(DateTime.Now,5000));
        Check(File.ReadAllLines(historyPath)[0]==afterRollback,"clock rollback preserves rows during save");
        var dst=new DateTime(2026,10,25,2,45,0);
        string[] repeated={dst.Ticks+"\t12000\tdGVzdA=="};
        Check(History.Filter(repeated,dst.AddMinutes(-20),1,out todayMs).Length==1 && todayMs==0,"rollback defers future total");
        Check(History.Filter(repeated,dst,1,out todayMs).Length==1 && todayMs==12000,"clock catches up without loss");
        Check(History.Filter(repeated,dst.AddDays(1),1,out todayMs).Length==0,"rollback records still expire");
        File.Delete(historyPath);
        var now=new DateTime(2026,1,15,0,1,0);long today;
        string[] rows={now.AddDays(-7).Ticks+"\t100\ta",now.AddDays(-6).Ticks+"\t100\ta",now.Ticks+"\t120000\ta"};
        var keep=History.Filter(rows,now,7,out today);
        Check(keep.Length==2&&today==60000,"prune expired sessions; clamp midnight");
        int index,pid;
        Check(Remote.Parse(new[]{"--protect","--pid","42","--preset","ai"},out index,out pid)&&index==4&&pid==42,"parse preset + PID");
        Check(!Remote.Parse(new[]{"--unlock"},out index,out pid)&&!Remote.Parse(new[]{"--protect","--pid","-1"},out index,out pid),"reject unsupported requests");
        using(var channel=new Remote()){
            bool start=false;
            var task=System.Threading.Tasks.Task.Run(()=>Remote.Send(new[]{"--protect","--preset","render","--pid","42"}));
            var limit=System.Diagnostics.Stopwatch.StartNew();
            while(!task.IsCompleted&&limit.ElapsedMilliseconds<5000){channel.Serve(false,(i,p)=>start=i==2&&p==42);System.Threading.Thread.Sleep(20);}
            Check(task.IsCompleted&&task.Result==0&&start,"local request roundtrip");
        }
        for(int i=0;i<Scenes.Count;i++){
            try{Scenes.With(i,new Options());throw new Exception("empty slot loaded");}
            catch(InvalidOperationException){Check(!Scenes.Exists(i),"no fallback template "+i);}
        }
        Check(Remote.Parse(new[]{"--protect","--preset","6"},out index,out pid) && index==5 &&
            !Remote.Parse(new[]{"--protect","--preset","0"},out index,out pid) &&
            !Remote.Parse(new[]{"--protect","--preset","7"},out index,out pid),"numeric slot bounds");
        string preset=Path.Combine(Records.Dir,"preset-display.xml");
        try{
            var empty=new Options{Overlay=true};
            foreach(var screen in System.Windows.Forms.Screen.AllScreens)ScreenPlan.Set(empty,ScreenPlan.Identity(screen),5);
            try{Scenes.Save(5,empty,"test");throw new Exception("invisible preset saved");}
            catch(InvalidOperationException){Check(!File.Exists(preset),"reject empty overlay preset before saving");}
            try{Preferences.Store(empty);throw new Exception("invisible settings saved");}
            catch(InvalidOperationException){Check(!File.Exists(Options.FileName),"reject empty overlay before saving settings");}
            var personal=new Options{Overlay=true,Mode=2};
            Preferences.StorePair(personal,preset);
            Check(Scenes.With(5,new Options()).Mode==2 && Scenes.Stored(5,personal).PresetName=="","previous unnamed user slot preserved");
            Scenes.Save(5,personal,"Local");
            Check(Scenes.With(5,new Options()).Overlay,"stored preset is confirmed");
            personal.Capture=true;personal.Save(preset);
            try{Scenes.With(5,new Options());throw new Exception("unconfirmed capture");}
            catch(InvalidDataException){Check(true,"preset rejects external visibility edits");}
        }finally{File.Delete(preset);File.Delete(preset+".good");}
        string code=PinGate.NewCode();
        var o=new Options{Pin=PinGate.Create("678123"),Recovery=PinGate.Create(code,true)};
        Check(PinGate.Unlock("678123",o)&&!PinGate.Unlock("000000",o)&&PinGate.Unlock(code,o),"PIN and recovery");
        o.Note="private_note";o.Capture=true;
        var safe=Preferences.PublicCopy(o);
        Check(safe.Pin==""&&safe.Recovery==""&&safe.Note==""&&!safe.Capture&&safe.Rules=="","export excludes private information");
        Check(Preferences.Sanitized(o).StartsWith("NotYourPC "+File.ReadAllText("VERSION").Trim()+"\n"),"diagnostics include full release version");
        Check(!Preferences.Sanitized(o).Contains("private_note") && !Preferences.Sanitized(o).Contains(o.Pin),"diagnostic allow list");
        Preferences.Store(o);
        try{
            var next=o.Copy();next.Schedule=200;next.Mute=true;
            foreach(string locked in new[]{Preferences.Previous,Options.FileName}){
                using(var block=new FileStream(locked,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    try{Preferences.Store(next);throw new Exception("write to locked settings succeeded");}
                    catch(IOException){}
                }
                Check(Preferences.DefaultOrLegacy().Schedule==o.Schedule&&!Options.Load(Preferences.Previous).Mute,
                    locked==Options.FileName?"rollback confirmed copy on main file failure":"failed backup does not publish changes");
            }
            var edited=o.Copy();edited.Capture=false;edited.Save(Options.FileName);
            try{Preferences.DefaultOrLegacy();throw new Exception("sensitive changes accepted");}
            catch(InvalidDataException){Check(true,"startup rejects unconfirmed visibility edits");}
            edited=o.Copy();edited.Zoom=90;edited.Save(Options.FileName);
            Check(Preferences.DefaultOrLegacy().Zoom==90,"startup accepts ordinary appearance changes");
            File.WriteAllText(Options.FileName,"<invalid/>");
            try{Options.Load(Options.FileName);throw new Exception("invalid XML accepted");}catch(InvalidOperationException){Check(Options.Load(Preferences.Previous).Pin==o.Pin,"backup remains valid");}
            Preferences.Store(o);
            var copy=Preferences.Import(Options.FileName,new Options());
            Check(copy.Pin==""&&copy.Note=="","import isolation");
        }finally{File.Delete(Options.FileName);File.Delete(Preferences.Previous);}
        ScreenPlan.Set(o,"A",1);ScreenPlan.Set(o,"B",3);ScreenPlan.Set(o,"A",4);
        Check(ScreenPlan.Get(o,"A")==4&&ScreenPlan.Get(o,"B")==3&&ScreenPlan.Get(o,"C")==0,"independent screen rules");
        using(var p=new PanelView(new Options{English=true,Theme=1},false)){
            var originalRow=p.C<ComboBox>("Screen1");
            originalRow.SelectedIndex=1;
            p.RefreshScreens(true);
            Check(p.Dirty&&p.C<ComboBox>("Screen1")!=originalRow&&p.C<ComboBox>("Screen1").SelectedIndex==1,"rebuild screen layout without discarding draft");
            p.C<ComboBox>("Screen1").SelectedIndex=0;
            p.Show(2);Click(p,"Slot3");
            try{
                p.C<TextBox>("SceneName").Text="Private & local";Click(p,"SceneSave");
                var src=new Options{FollowReturn=true,EnterStyle=1,ExitStyle=3,ReturnMods=6,ReturnLetter=77,EndKey=120,Idle=5};
                var restored=Scenes.With(3,src);
                Check(restored.Entry=="Ctrl + Shift + M" && restored.Leave==src.Leave && restored.Idle==5 && restored.PresetName=="",
                    "preset never replaces global entry, return or automation");
                p.C<ComboBox>("Mode").SelectedIndex=2;
                p.C<TextBox>("SceneName").Text="My test";Click(p,"SceneRename");
                Check(Scenes.Stored(3,src).PresetName=="My test" && Scenes.With(3,src).Mode!=2,"rename without replacing settings");
                using(var rebuilt=new PanelView(restored,false,"",p.SceneIndex)){
                    rebuilt.Show(2);
                    Check(rebuilt.SceneIndex==3 && rebuilt.C<TextBox>("SceneName").Text=="My test","custom name and position survive reload");
                }
                Options loaded=null;p.Replace=value=>loaded=value;Click(p,"SceneLoad");
                Check(loaded!=null && loaded.Mode!=2,"stored slot loads into draft");
            }finally{Scenes.Clear(3);}
            Check(!Scenes.Exists(3) && !File.Exists(Path.Combine(Records.Dir,"preset-music.xml.good")),"clear removes both copies");
            p.Show(4);Render(p,"schedule");
            Check(p.C<Button>("Go").Content.ToString()=="Save & protect","English UI");
        }
        using(var p=new PanelView(new Options{Overlay=true,ClickThrough=true,Capture=true,Mode=1,Theme=1},false))Render(p,"ai-overview");
        CheckPlaybackPolicy();
        Check(DouyinLease.Eligible(true,true,true,true),"Douyin active audible player");
        Check(!DouyinLease.Eligible(false,true,true,true) && !DouyinLease.Eligible(true,false,true,true),"Douyin invalid or inactive player");
        Check(!DouyinLease.Eligible(true,true,true,false) && !DouyinLease.Eligible(true,true,false,true),"Douyin silent or unstable output");
        Check(Media.Converter(Media.Manager.GetMethod("RequestAsync").ReturnType)!=null,"media interface resolution (no playback)");
    }
    static void CheckPlaybackPolicy(){
        bool audible=true;
        int calls=0;
        Func<bool> probe=()=>{calls++;return audible;};
        Check(Automation.SkipPlayback(true,()=>false,probe),"skip before warning for audible foreground Douyin");
        audible=false;
        Check(!Automation.SkipPlayback(true,()=>false,probe),"quiet allows warning");
        audible=true;
        Check(Automation.SkipPlayback(true,()=>false,probe) && calls==3,"playback started during countdown cancels entry");
        Check(!Automation.SkipPlayback(false,()=>true,probe) && calls==3,"skip disabled does not probe");
        Check(Automation.SkipPlayback(true,()=>true,probe) && calls==3,"system playback takes priority");
        var opt=new Options{Overlay=true,PauseMedia=true};
        Check(DouyinLease.AllowShortcut(opt,true,false) && !DouyinLease.AllowShortcut(opt,false,false)
            && !DouyinLease.AllowShortcut(opt,true,true),"Douyin keys only on manual shortcut outside preview");
        opt.Overlay=false;
        Check(!DouyinLease.AllowShortcut(opt,true,false),"no Douyin keys for isolated desktop");
        opt.Overlay=true;opt.PauseMedia=false;
        Check(!DouyinLease.AllowShortcut(opt,true,false),"no Douyin keys without pause option");
        var p=new PauseObservation();
        p.Sample(true,false);p.Sample(true,false);
        Check(!p.Confirmed,"short pause cannot claim resume");
        p.Sample(true,false);
        Check(p.Confirmed && !p.Released,"stable quiet pause candidate");
        p.Sample(true,true);p.Sample(true,false);
        Check(p.Released,"manual playback cancels resume");
        p=new PauseObservation();
        p.Sample(false,false);p.Sample(true,false);
        Check(p.Released && !p.Confirmed,"lost focus cancels resume even when focus returns");
        p=new PauseObservation();
        for(int i=0;i<5;i++)p.Sample(true,true);
        Check(p.Released && !p.Confirmed,"unresponsive player cannot claim resume");
    }
    static void Run(){
        UpdateChecks.Run(Check);
        var sessionName=Wire.NewSessionName();
        Check(sessionName.StartsWith("NotYourPC_") && Wire.ValidSessionName(sessionName),"renamed session accepted");
        Check(!Wire.ValidSessionName(sessionName+"0") && !Wire.ValidSessionName("NotYourPC_"+new string('x',32)) &&
            !Wire.ValidSessionName("dontouchmypc_"+Guid.NewGuid().ToString("N")),"session format validation");
        string profile=Path.GetFullPath("bin/profile-"+Guid.NewGuid().ToString("N"));
        var first=Path.Combine(profile,"NotYourPC","options.xml");
        Check(Options.ProfilePath(profile)==first,"fresh profile uses new name");
        Directory.CreateDirectory(Path.Combine(profile,"dontouchmypc"));
        Check(Options.ProfilePath(profile)==Path.Combine(profile,"dontouchmypc","options.xml"),"existing profile stays in place");
        Directory.CreateDirectory(Path.Combine(profile,"NotYourPC"));
        Check(Options.ProfilePath(profile)==first,"existing current profile wins");
        const string previousRun="\"C:\\Apps\\dontouchmypc.exe\" --tray";
        Check(StartupSetting.EntryName(null,null)=="NotYourPC" &&
            StartupSetting.EntryName(null,"unrelated")=="NotYourPC" &&
            StartupSetting.EntryName("current",previousRun)=="NotYourPC","new startup entry and existing priority");
        Check(StartupSetting.EntryName(null,previousRun)=="dontouchmypc" &&
            StartupSetting.EntryName(null,"\"C:\\Apps\\NotYourPC.exe\" --tray")=="dontouchmypc","startup reuses recognized legacy slot");
        try{
            Console.WriteLine("System DPI "+GetDpiForSystem()+" monitors "+System.Windows.Forms.Screen.AllScreens.Length+
                " power "+System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus);
        }catch(EntryPointNotFoundException){Console.WriteLine("System DPI unavailable");}
        var o=new Options();
        Check(o.Leave=="双击 F10" && o.Entry=="双击 F10","default keys");
        var gesture=new EntryGesture();
        Check(!gesture.Sample(0,true,false) && !gesture.Sample(12,false,false),"ignore held key at startup");
        Check(!gesture.Sample(50,true,false) && !gesture.Sample(100,true,false) && !gesture.Sample(180,true,false),"hold cannot enter");
        Check(!gesture.Sample(200,false,false) && gesture.Sample(650,true,false),"release then press enters at 600 ms");
        gesture.Reset();
        Check(!gesture.Sample(655,true,false) && !gesture.Sample(680,false,false) && !gesture.Sample(700,true,false),"no immediate reentry on return");
        Check(!gesture.Sample(740,false,false) && !gesture.Sample(800,true,true) && !gesture.Sample(850,false,false) && !gesture.Sample(900,true,false),"modified function key cancels pair");
        Check(!gesture.Sample(950,false,false) && !gesture.Sample(1501,true,false),"slow pair stays on desktop");
        Check(!gesture.Sample(1520,false,false) && gesture.Sample(1570,true,false),"next pair recovers");
        gesture.Reset();
        Check(!gesture.Hold(0,true,false) && !gesture.Hold(3000,true,false) && !gesture.Hold(3100,false,false) &&
            !gesture.Hold(3200,true,false) && !gesture.Hold(5199,true,false) && gesture.Hold(5200,true,false) && !gesture.Hold(7300,true,false),
            "entry hold waits for release then fires once at 2000 ms");
        gesture.Reset();gesture.Hold(1,false,false);gesture.Hold(50,true,false);
        Check(!gesture.Hold(100,true,true) && !gesture.Hold(2400,true,false),"modifier cancels entry hold until release");
        var t=new DoubleTap();
        Check(!t.Press(1),"single press");
        Check(!t.Press(602),"601ms does not unlock");
        Check(t.Press(1202),"600ms inclusive");
        Check(!t.Press(1250) && t.Press(1390),"reset and normal double tap");
        Check(!t.Press(uint.MaxValue-70) && t.Press(100),"uptime wrap");
        var report=new ActivityReport();var now=DateTime.Now;
        report.Add(5000,now);
        Check(!report.Commit(5999) && report.Count==0,"exclude recent input");
        Check(report.Commit(6000) && report.Count==1,"commit past activity");
        report.Add(12000,now.AddSeconds(7));
        report.Add(12400,now.AddSeconds(7.4));
        Check(!report.Commit(12405) && report.Count==1 && report.LastTicks==now.Ticks,"return pair excluded");
        report.DiscardFrom(12000);
        var holding=new HoldGesture();holding.Sample(13000,false,2000);
        holding.Sample(14000,true,2000);report.Add(14000,now.AddSeconds(9));
        report.Add(15000,now.AddSeconds(10));
        Check(!report.Commit(15999,holding.Since)&&report.Count==1,"hold samples wait until gesture resolved");
        if(holding.Sample(16000,true,2000))report.DiscardFrom(holding.Since);
        holding.Sample(16100,false,2000);
        Check(!report.Commit(18000,holding.Since)&&report.Count==1&&report.LastTicks==now.Ticks,"successful long return excluded including repeats");
        holding.Sample(19000,true,2000);report.Add(19000,now.AddSeconds(14));
        holding.Sample(20250,false,2000);
        Check(report.Commit(20250,holding.Since)&&report.Count==2&&report.LastTicks==now.AddSeconds(14).Ticks,"early release retains ordinary input");
        var only=new ActivityReport();only.Add(5000,now);
        only.Commit(6400,5000);only.DiscardFrom(5000);
        Check(!only.Commit(8000)&&only.Count==0&&only.LastTicks==0,"long exit alone leaves report empty");
        Check(System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.Startup))==104 && System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.PI))==24,"Win64 process structures");
        foreach(var method in typeof(Native).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)){
            if((method.Attributes & System.Reflection.MethodAttributes.PinvokeImpl)!=0)
                System.Runtime.InteropServices.Marshal.Prelink(method);
        }
        Check(true,"native API bindings resolved without calling them");
        using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(Path.GetFullPath("bin/NotYourPC.exe")))Check(icon!=null,"executable icon");
        var a=new Activity();
        Check(a.Light(o,10000)==1 && a.Light(o,10325)==.5 && a.Light(o,10650)==0,"fade curve");
        a.Seen(12000,now,true);a.Seen(13000,now,true);
        Check(a.Episodes==1 && a.Light(o,13100)==1,"wake and activity grouping");
        a.Seen(18000,now,true);a.Seen(24500,now,false);
        Check(a.Episodes==2,"idle threshold and disabled recording");
        Check(Activity.Length(90061000)=="25:01:01","multi-day duration");
        string p=Path.GetFullPath("bin/test-"+Guid.NewGuid()+".xml");
        try{
            File.WriteAllText(p,"<Options><StartKey>76</StartKey><Modifiers>3</Modifiers><EndKey>121</EndKey></Options>");
            var migrated=Options.Load(p);
            Check(migrated.Linked && migrated.Entry=="双击 F10","v0.1 default migration");
            File.WriteAllText(p,"<Options><FollowReturn>false</FollowReturn></Options>");
            Check(Options.Load(p).Entry=="Ctrl + Alt + L","explicit old shortcut selectable");
            Check(!new Options{StartKey=75}.Linked,"legacy custom shortcut kept");
            File.WriteAllText(p,"<Options><FollowReturn>true</FollowReturn><EndKey>118</EndKey><ExitStyle>1</ExitStyle></Options>");
            var old=Options.Load(p);
            Check(!old.Linked && old.Entry=="双击 F7" && old.Leave=="长按 F7 2 秒","old hold return retains double entry");
            old.FollowReturn=true;old.ExitStyle=3;old.ReturnLetter=75;old.ReturnMods=5;old.Save(p);
            var linked=Options.Load(p);
            Check(linked.Entry=="Alt + Shift + K" && linked.SameChord(linked),"linked letter combination saved");
            linked.FollowReturn=false;linked.EndKey=120;linked.Save(p);
            Check(Options.Load(p).Entry=="双击 F7" && Options.Load(p).Leave=="Alt + Shift + K","independent shortcuts saved");
            o.Save(p);o.Mode=1;o.EndKey=116;o.Save(p);
            var saved=Options.Load(p);
            Check(saved.Leave=="双击 F5" && saved.Mode==1,"atomic replace and reload");
            saved.EndKey=1;
            try{saved.Validate();throw new Exception("validation failed");}catch(InvalidDataException){Check(true,"invalid key rejected");}
        }finally{if(File.Exists(p))File.Delete(p);}
        using(var map=MemoryMappedFile.CreateNew("NotYourPC_Test_"+Guid.NewGuid().ToString("N"),512))
        using(var m=map.CreateViewAccessor()){
            m.Write(76,true);m.Write(77,false);m.Write(78,true);m.Write(79,true);
            Check(m.ReadBoolean(76)&&!m.ReadBoolean(77)&&m.ReadBoolean(78)&&m.ReadBoolean(79),"shared flags");
        }
        new Application();
        for(int i=0;i<3;i++){
            o=new Options{Mode=i,Symbol=i==2};
            var v=new PanelView(o,false);
            Check(v.Read().Mode==i && v.Read().EndKey==121 && !v.Startup,"panel defaults "+i);
            Check(v.C<ComboBox>("Delay").IsEnabled==(i==0) && v.C<CheckBox>("Symbol").IsEnabled==(i!=1),"display controls "+i);
            var root=v.Root;
            root.Measure(new Size(PanelView.W,PanelView.H));root.Arrange(new Rect(0,0,PanelView.W,PanelView.H));root.UpdateLayout();
            var image=new RenderTargetBitmap(PanelView.W,PanelView.H,96,96,PixelFormats.Pbgra32);
            image.Render(root);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
            using(var stream=File.Create("bin/panel"+i+".png"))png.Save(stream);
            Check(v.C<Button>("Go").ActualWidth>50 && root.DesiredSize.Width<=PanelView.W,"layout "+i);
            using(var bmp=new D.Bitmap(960,540))
            using(var g=D.Graphics.FromImage(bmp)){
                g.Clear(D.Color.Black);Artwork.Paint(g,new D.Rectangle(0,0,960,540),o,a.Light(o,0),now,0,null);
                int lit=0;
                for(int x=0;x<960;x++)for(int y=0;y<540;y++)if(bmp.GetPixel(x,y).R>0)lit++;
                Check(i==1?lit==0:lit>800,"screen pixels "+i);
                bmp.Save("bin/cover"+i+".png",D.Imaging.ImageFormat.Png);
            }
        }
        var custom=new PanelView(new Options(),false);
        custom.C<ComboBox>("End").SelectedIndex=3;
        Check(custom.Read().Entry=="双击 F5" && ((FrameworkElement)custom.C<ComboBox>("Key").Parent).Visibility==Visibility.Collapsed,"entry follows return function key");
        Switch(custom,"SyncKeys",false);
        custom.C<ComboBox>("Enter").SelectedIndex=3;
        custom.C<ComboBox>("Key").SelectedIndex=2;
        custom.C<ComboBox>("Mods").SelectedIndex=1;
        Check(custom.Read().Leave=="双击 F5" && custom.Read().Entry=="Ctrl + Shift + C","custom keys");

        var ac=new Native.Battery{line=1,level=5};var dc=new Native.Battery{line=0,level=55};
        o=new Options{KeepMinutes=20,BatteryMinutes=5};
        Check(PowerLease.Want(o,1199999,ac) && !PowerLease.Want(o,1200000,ac),"AC expiration boundary");
        Check(PowerLease.Want(o,299999,dc) && !PowerLease.Want(o,300000,dc),"battery expiration boundary");
        dc.level=15;Check(!PowerLease.Want(o,100,dc),"low charge releases");
        dc.level=95;o.AcOnly=true;Check(!PowerLease.Want(o,0,dc),"AC only");
        gesture.Reset();
        gesture.Sample(0,false,false);gesture.Sample(10,true,false);gesture.Sample(490,true,false);gesture.Sample(500,false,false);
        Check(!gesture.Sample(530,true,false),"long press cancels sequence");
        using(var m=MemoryMappedFile.CreateNew(null,Wire.Size))
        using(var data=m.CreateViewAccessor()){
            o.Note="返回 · Test";Wire.Send(data,o,true);
            var other=Wire.Receive(data);Check(data.ReadBoolean(Wire.Trial)&&other.Note==o.Note&&other.AcOnly,"parent-child payload");
        }
        foreach(int theme in new[]{1,2}){
            string prefix=theme==1?"":"dark-";
            using(var v=new PanelView(new Options{Theme=theme},false)){
                for(int i=0;i<7;i++){
                    v.Show(i);Render(v,prefix+"page"+i);
                    int imageId=0;
                    for(int j=1;j<v.SectionCount(i);j++)for(int k=0;k<v.ViewCount(i,j);k++){
                        v.Show(i,j,k);Render(v,prefix+"section"+i+"-"+(++imageId));
                    }
                }
                v.Show(1,1,0);v.C<TextBox>("Find").Text="屏幕";Render(v,prefix+"find");
            }
            using(var englishView=new PanelView(new Options{Theme=theme,English=true},false)){
                Render(englishView,prefix+"english");
                englishView.Show(3);Render(englishView,prefix+"english-power");
                englishView.Show(1,2,0);Render(englishView,prefix+"english-entry");
                englishView.Show(6,3,0);Render(englishView,prefix+"english-about");
            }
        }
        Additional();
        Console.WriteLine(n+" passed");
    }
}
