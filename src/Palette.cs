using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace dontouchmypc {
internal sealed partial class PanelView {
    // RGB persists across runs. Preserve hue locally when passing through gray or black.
    internal static int Spectrum(double hue,double saturation,double value){
        double h=(hue%360)/60,c=value*saturation,x=c*(1-Math.Abs(h%2-1)),m=value-c;
        double r=h<1 || h>=5?c:h<2 || h>=4?x:0;
        double g=h<1?x:h<3?c:h<4?x:0;
        double b=h<2?0:h<3?x:h<5?c:x;
        return ((int)Math.Round(255*(r+m))<<16) | ((int)Math.Round(255*(g+m))<<8) | (int)Math.Round(255*(b+m));
    }
    static Color RgbColor(int rgb){return Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);}
    static Brush RgbBrush(int rgb){return new SolidColorBrush(RgbColor(rgb));}
    bool editingTextColor,paintingPicker;
    int lastColor=-1;
    double hue=212,saturation,value;
    readonly Border colorChip=new Border{Width=19,Height=19,CornerRadius=new CornerRadius(6),BorderThickness=new Thickness(1)};
    readonly Border colorArea=new Border{CornerRadius=new CornerRadius(9),Height=146,Cursor=Cursors.Cross,Focusable=true};
    readonly Border marker=new Border{Width=16,Height=16,BorderBrush=Brushes.White,BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(8),IsHitTestVisible=false,
        Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=3,ShadowDepth=0,Opacity=.8}};
    readonly TextBox hex=new TextBox{Width=104,MaxLength=7,Padding=new Thickness(7,0,7,0),Height=34,VerticalContentAlignment=VerticalAlignment.Center};
    readonly TextBlock colorLabel=new TextBlock{VerticalAlignment=VerticalAlignment.Center};
    bool Solid {get{return o.DisplayStyle==1;}}
    int CurrentRgb {get{return Solid?o.SolidRgb:Artwork.LetterColor(o);}}
    void SetRgb(int rgb){
        if(CurrentRgb==rgb)return;
        if(Solid)o.SolidRgb=rgb;
        else o.TextRgb=rgb==Artwork.LegacyColor(o)?-1:rgb;
        Change();
    }
    void MoveMarker(){
        Canvas.SetLeft(marker,Math.Round(saturation*colorArea.ActualWidth)-8);
        Canvas.SetTop(marker,Math.Round((1-value)*colorArea.ActualHeight)-8);
        AutomationProperties.SetItemStatus(colorArea,"#"+CurrentRgb.ToString("X6"));
    }
    void FromSpectrum(){
        if(paintingPicker)return;
        colorArea.Background=RgbBrush(Spectrum(hue,1,1));
        lastColor=Spectrum(hue,saturation,value);
        SetRgb(lastColor);
        MoveMarker();
    }
    void UpdatePicker(){
        int rgb=CurrentRgb;
        string name="#"+rgb.ToString("X6");
        if(lastColor!=rgb){
            var c=System.Drawing.Color.FromArgb(rgb);
            double max=Math.Max(c.R,Math.Max(c.G,c.B)),min=Math.Min(c.R,Math.Min(c.G,c.B));
            if(max>min)hue=c.GetHue();
            saturation=max==0?0:1-min/max;value=max/255;
            colorArea.Background=RgbBrush(Spectrum(hue,1,1));
            lastColor=rgb;MoveMarker();
        }
        paintingPicker=true;
        try{
            colorChip.Background=RgbBrush(rgb);
            colorLabel.Text=name;
            if(!hex.IsKeyboardFocusWithin){hex.Text=name;hex.Foreground=Tone("Ink");}
            C<Slider>("Hue").Value=hue;
            AutomationProperties.SetName(C<Button>("InkPicker"),T("文字颜色 ","Text color ")+name);
        }finally{paintingPicker=false;}
    }
    void SamplePad(Point point){
        if(colorArea.ActualWidth<1 || colorArea.ActualHeight<1)return;
        saturation=Math.Max(0,Math.Min(1,point.X/colorArea.ActualWidth));
        value=Math.Max(0,Math.Min(1,1-point.Y/colorArea.ActualHeight));
        FromSpectrum();
    }
    void BuildPalette(){
        var box=new StackPanel{Margin=new Thickness(0,5,0,0)};
        fields["ColorEditor"]=box;group.Children.Add(box);
        var surface=new Grid();
        var white=new LinearGradientBrush(Colors.White,Color.FromArgb(0,255,255,255),0);
        var black=new LinearGradientBrush(Color.FromArgb(0,0,0,0),Colors.Black,90);
        surface.Children.Add(new Border{Background=white,CornerRadius=colorArea.CornerRadius});
        surface.Children.Add(new Border{Background=black,CornerRadius=colorArea.CornerRadius});
        var cursor=new Canvas();cursor.Children.Add(marker);surface.Children.Add(cursor);
        colorArea.Child=surface;
        colorArea.SizeChanged+=delegate{MoveMarker();};
        colorArea.ToolTip=T("左右调整饱和度，上下调整明度。","Move horizontally for saturation and vertically for value.");
        colorArea.MouseLeftButtonDown+=(sender,args)=>{
            colorArea.Focus();colorArea.CaptureMouse();SamplePad(args.GetPosition(colorArea));args.Handled=true;
        };
        colorArea.MouseMove+=(sender,args)=>{
            if(colorArea.IsMouseCaptured && args.LeftButton==MouseButtonState.Pressed)SamplePad(args.GetPosition(colorArea));
        };
        colorArea.MouseLeftButtonUp+=delegate{colorArea.ReleaseMouseCapture();};
        colorArea.KeyDown+=(sender,args)=>{
            int dx=args.Key==Key.Left?-1:args.Key==Key.Right?1:0;
            int dy=args.Key==Key.Down?-1:args.Key==Key.Up?1:0;
            if(dx==0 && dy==0)return;
            saturation=Math.Max(0,Math.Min(1,saturation+dx*.01));
            value=Math.Max(0,Math.Min(1,value+dy*.01));
            FromSpectrum();args.Handled=true;
        };
        AutomationProperties.SetName(colorArea,T("饱和度与明度，使用方向键调整","Saturation and value. Use arrow keys."));
        box.Children.Add(colorArea);fields["ColorArea"]=colorArea;
        var spectrum=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
        for(int i=0;i<=6;i++)spectrum.GradientStops.Add(new GradientStop(RgbColor(Spectrum(i*60,1,1)),i/6.0));
        var rail=new Grid{Margin=new Thickness(0,9,0,6)};
        rail.Children.Add(new Border{Height=11,CornerRadius=new CornerRadius(6),Background=spectrum,Margin=new Thickness(8,0,8,0)});
        var hueBar=new Slider{Minimum=0,Maximum=360,Style=Look("ScaleSlider"),Background=Brushes.Transparent,Foreground=Brushes.Transparent};
        hueBar.ValueChanged+=delegate{if(!paintingPicker){hue=hueBar.Value;FromSpectrum();}};
        AutomationProperties.SetName(hueBar,T("色相","Hue"));
        rail.Children.Add(hueBar);fields["Hue"]=hueBar;box.Children.Add(rail);
        var tools=new DockPanel();
        DockPanel.SetDock(hex,Dock.Right);
        hex.ToolTip=T("输入六位十六进制颜色，例如 #31435A","Enter a six-digit hex color, e.g. #31435A");
        AutomationProperties.SetName(hex,T("十六进制颜色","Hex color"));
        hex.TextChanged+=delegate{
            if(paintingPicker)return;
            int rgb=0;
            string digits=hex.Text.StartsWith("#")?hex.Text.Substring(1):hex.Text;
            bool valid=digits.Length==6 && int.TryParse(digits,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out rgb);
            hex.Foreground=Tone(valid?"Ink":"Danger");
            if(valid)SetRgb(rgb);
        };
        hex.GotKeyboardFocus+=delegate{hex.SelectAll();};
        hex.LostKeyboardFocus+=delegate{hex.Text="#"+CurrentRgb.ToString("X6");hex.BorderBrush=Tone("Edge");};
        hex.KeyDown+=(sender,args)=>{if(args.Key==Key.Enter){colorArea.Focus();args.Handled=true;}};
        fields["Hex"]=hex;tools.Children.Add(hex);
        var swatches=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(int swatch in new[]{0,0x202733,0x384C67,0x96CABA,0xB5E5FF,0xB6AAF1,0xFFD39D,0xF4A39B,0xFFFFFF}){
            var b=Btn(null,()=>SetRgb(swatch));
            b.Width=28;b.Height=b.MinHeight=28;b.Padding=new Thickness(0);b.Margin=new Thickness(0,0,5,0);
            b.Background=RgbBrush(swatch);b.BorderBrush=Tone("Edge");
            b.ToolTip="#"+swatch.ToString("X6");AutomationProperties.SetName(b,(string)b.ToolTip);
            swatches.Children.Add(b);
        }
        tools.Children.Add(swatches);box.Children.Add(tools);
    }
}
}
