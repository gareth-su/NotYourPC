using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace dontouchmypc {
internal sealed partial class PanelView {
    readonly List<string> icons=new List<string>();
    readonly Dictionary<StackPanel,List<string>> words=new Dictionary<StackPanel,List<string>>();
    readonly Dictionary<StackPanel,TabControl> nested=new Dictionary<StackPanel,TabControl>();
    TabControl ChildrenOf(int index,int section){
        TabControl control;
        nested.TryGetValue(parts[index][section],out control);
        return control;
    }
    internal int Subsection {
        get{var child=ChildrenOf(Index,Section);return child==null?-1:child.SelectedIndex;}
    }
    internal int ViewCount(int index,int section){
        var child=ChildrenOf(index,section);return child==null?1:child.Items.Count;
    }
    void SubTab(TabControl control,string label,string icon,string keywords){
        page=new StackPanel();
        var tab=new TabItem{Header=label,Tag=Symbol(icon,17,8),Content=page};
        AutomationProperties.SetName(tab,label);
        control.Items.Add(tab);
        IndexLabel(keywords);
    }
    TextBox find;
    void IndexLabel(string label){
        if(!building || String.IsNullOrEmpty(label))return;
        List<string> terms;
        if(!words.TryGetValue(page,out terms))words[page]=terms=new List<string>();
        terms.Add(label);
    }
    void Page(string icon,string title,string hint=""){
        int index=parts.Count;
        labels.Add(title);hints.Add(hint);icons.Add(icon);
        page=new StackPanel();
        parts.Add(new List<StackPanel>{page});tabs.Add(new List<string>());
        var b=new Button{Style=Look("NavItem"),Content=title,Tag=Symbol(icon,19,12)};
        AutomationProperties.SetName(b,title);
        b.Click+=delegate{Show(index);};buttons.Add(b);C<StackPanel>("Nav").Children.Add(b);
    }
    void Tab(string title,string keywords=""){
        if(tabs.Last().Count>0){page=new StackPanel();parts.Last().Add(page);}
        tabs.Last().Add(title);IndexLabel(keywords);
    }
    void Select(Button b,bool active){
        bool header=buttons.Contains(b);
        b.Background=active?Tone(header?"Tint":"Ink"):Brushes.Transparent;
        b.Foreground=active || header?Tone("Ink"):Sub;
        b.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
        AutomationProperties.SetItemStatus(b,active?T("当前","Selected"):"");
    }
    void SetupNavigation(){
        find=C<TextBox>("Find");
        Text("FindHint",T("搜索设置","Search settings"));
        AutomationProperties.SetName(find,C<TextBlock>("FindHint").Text);
        AutomationProperties.SetAcceleratorKey(find,"Ctrl+K");
        C<ContentControl>("SearchGlyph").Content=Symbol("search",17,8,Sub);
        var clear=C<Button>("ClearSearch");
        clear.Content=Symbol("close",14);
        clear.ToolTip=T("清空搜索","Clear search");
        AutomationProperties.SetName(clear,clear.ToolTip.ToString());
        clear.Click+=delegate{find.Clear();find.Focus();};
        find.TextChanged+=delegate{Filter(find.Text.Trim());};
        find.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            var results=C<StackPanel>("Results");
            if(e.Key==Key.Escape){find.Clear();buttons[Index].Focus();e.Handled=true;}
            if(results.Children.Count>0 && results.Children[0] is Button){
                var first=(Button)results.Children[0];
                if(e.Key==Key.Enter){first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;}
                else if(e.Key==Key.Down){first.Focus();e.Handled=true;}
            }
        };
        C<StackPanel>("Results").PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Escape){find.Clear();find.Focus();e.Handled=true;}
        };
    }
    internal void FocusSearch(){find.Focus();find.SelectAll();}
    void Filter(string query){
        var hits=C<StackPanel>("Results");
        var empty=query.Length==0;
        hits.Children.Clear();
        hits.Visibility=empty?Visibility.Collapsed:Visibility.Visible;
        C<StackPanel>("Nav").Visibility=empty?Visibility.Visible:Visibility.Collapsed;
        C<TextBlock>("FindHint").Visibility=find.Text==""?Visibility.Visible:Visibility.Collapsed;
        C<TextBlock>("KeyHint").Visibility=find.Text==""?Visibility.Visible:Visibility.Collapsed;
        C<Button>("ClearSearch").Visibility=find.Text==""?Visibility.Collapsed:Visibility.Visible;
        C<ScrollViewer>("RailScroll").ScrollToTop();
        if(empty)return;
        // Only static labels and aliases are searchable. No notes, credentials or reports.
        var tokens=query.Split(new[]{' ','　'},StringSplitOptions.RemoveEmptyEntries);
        for(int i=0;i<parts.Count;i++)for(int j=0;j<parts[i].Count;j++){
            string tab=tabs[i].Count>0?tabs[i][j]:"";
            var children=ChildrenOf(i,j);
            if(children!=null){
                int before=hits.Children.Count;
                for(int k=0;k<children.Items.Count;k++){
                    var child=(TabItem)children.Items[k];
                    SearchHit(hits,tokens,i,j,k,child.Header.ToString(),(StackPanel)child.Content);
                }
                // Prefer specific matches. "Return" must not land on "Enter"
                // merely because the parent label contains both names.
                if(hits.Children.Count!=before)continue;
            }
            SearchHit(hits,tokens,i,j,-1,tab,parts[i][j]);
        }
        if(hits.Children.Count==0)hits.Children.Add(new TextBlock{Text=T("未找到相关设置","No settings found"),Foreground=Sub,Margin=new Thickness(12,10,8,0),TextWrapping=TextWrapping.Wrap});
    }
    void SearchHit(StackPanel hits,string[] tokens,int index,int section,int child,string title,StackPanel content){
        List<string> terms;
        string haystack=labels[index]+" "+title;
        if(words.TryGetValue(content,out terms))haystack+=" "+String.Join(" ",terms);
        if(!tokens.All(word=>haystack.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0))return;
        string parent=labels[index]+(child<0?"":" · "+tabs[index][section]);
        var pair=new StackPanel();
        pair.Children.Add(new TextBlock{Text=title==""?parent:title,TextWrapping=TextWrapping.Wrap});
        if(title!="")pair.Children.Add(new TextBlock{Text=parent,Foreground=Sub,FontSize=12,Margin=new Thickness(0,2,0,0),TextWrapping=TextWrapping.Wrap});
        var hit=new Button{Style=Look("NavItem"),Content=pair,Tag=Symbol(icons[index],17,10)};
        AutomationProperties.SetName(hit,(parent+" "+title).Trim());
        hit.Click+=delegate{Show(index,section,child);buttons[index].Focus();};
        // A full heading word outranks a partial alias (e.g. MIT vs. limit).
        if(tokens.Length==1 && (title.Equals(tokens[0],StringComparison.OrdinalIgnoreCase) ||
            title.StartsWith(tokens[0]+" ",StringComparison.OrdinalIgnoreCase)))hits.Children.Insert(0,hit);
        else hits.Children.Add(hit);
    }
    public void Show(int index,int section=0,int child=-1){
        if(find.Text.Length>0)find.Clear();
        var bar=C<StackPanel>("Tabs");
        if(bar.Children.Count==0 || Index!=index){
            bar.Children.Clear();
            for(int i=0;i<tabs[index].Count;i++){
                int n=i;
                var tab=new Button{Content=tabs[index][i],Style=Look("PageTab")};
                tab.Click+=delegate{Show(index,n);};
                bar.Children.Add(tab);
            }
            ((Grid)bar.Parent).Visibility=bar.Children.Count>0?Visibility.Visible:Visibility.Collapsed;
        }
        Index=index;Section=section;
        var children=ChildrenOf(index,section);
        if(children!=null && child>=0)children.SelectedIndex=child;
        ArrangeShell();
        if(index==2)PreviewScene();
        var stack=C<StackPanel>("Body");stack.Children.Clear();stack.Children.Add(parts[index][section]);
        Text("Title",labels[index]);Text("Subtitle",hints[index]);
        C<TextBlock>("Subtitle").Visibility=section==0 && hints[index]!=""?Visibility.Visible:Visibility.Collapsed;
        for(int i=0;i<buttons.Count;i++)Select(buttons[i],i==index);
        for(int i=0;i<bar.Children.Count;i++)Select((Button)bar.Children[i],i==section);
        C<ScrollViewer>("Scroll").ScrollToTop();
        UpdatePreview();
    }
}
}
