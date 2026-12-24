using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace dontouchmypc {
internal sealed partial class PanelView {
    // All symbols share a 24-unit drawing area and inherit the control's foreground.
    static readonly Dictionary<string,string> strokes=new Dictionary<string,string>{
        {"home","M3 10 L12 2.8 21 10 V19 Q21 21 19 21 H15 V14 H9 V21 H5 Q3 21 3 19 Z"},
        {"shield","M12 2.4 Q16 5.4 20.5 5.5 V11 C20.5 16.2 17 19.6 12 21.8 C7 19.6 3.5 16.2 3.5 11 V5.5 Q8 5.4 12 2.4 Z M8.7 11.7 L11 14 15.7 9.4"},
        {"screen","M4 3.7 H20 Q22 3.7 22 5.7 V15 Q22 17 20 17 H4 Q2 17 2 15 V5.7 Q2 3.7 4 3.7 Z M12 17 V20.5 M8 20.5 H16"},
        {"power","M13.7 2 L4.2 13.4 H11.1 L10 22 19.9 10.1 H13 Z"},
        {"timer","M12 3 A9 9 0 1 1 11.99 3 M12 7.1 V12 L15.7 14.2"},
        {"report","M4 20 V4 M4 20 H21 M8.5 15.5 V11 M13.5 15.5 V6 M18.5 15.5 V9"},
        {"sliders","M3 7 H6 M12 7 H21 M3 17 H12 M18 17 H21 M9 4 A3 3 0 1 1 8.99 4 M15 14 A3 3 0 1 1 14.99 14"},
        {"pulse","M2 12 H6 L9.5 3 14.4 21 18 12 H22"},
        {"layers","M12 2.8 L22 8 12 13.2 2 8 Z M2 12.4 L12 17.6 22 12.4 M2 16.8 L12 22 22 16.8"},
        {"search","M10.6 3.2 A7.4 7.4 0 1 1 10.59 3.2 M16 16 L21 21"},
        {"key","M4 5 H20 Q22 5 22 7 V17 Q22 19 20 19 H4 Q2 19 2 17 V7 Q2 5 4 5 Z M6 9 h.2 M10 9 h.2 M14 9 h.2 M18 9 h.2 M6 12 h.2 M10 12 h.2 M14 12 h.2 M18 12 h.2 M8.4 15.3 H15.6"},
        {"lock","M6 10 H18 Q20 10 20 12 V19.5 Q20 21.5 18 21.5 H6 Q4 21.5 4 19.5 V12 Q4 10 6 10 Z M7.3 10 V7 A4.7 4.7 0 0 1 16.7 7 V10 M12 14.5 V17"},
        {"play","M6.2 4.4 Q6.2 2.8 7.7 3.6 L20 11.1 Q21.4 12 20 12.9 L7.7 20.4 Q6.2 21.2 6.2 19.6 Z"},
        {"next","M9 5.5 L15.5 12 9 18.5"},
        {"back","M20 12 H4 M11 5 L4 12 11 19"},
        {"close","M5 5 L19 19 M19 5 L5 19"},
        {"enter","M12 3 H18 Q20 3 20 5 V19 Q20 21 18 21 H12 M3 12 H15 M10 7 L15 12 10 17"},
        {"return","M12 3 H18 Q20 3 20 5 V19 Q20 21 18 21 H12 M3 12 H15 M8 7 L3 12 8 17"},
        {"plus","M5 12 H19 M12 5 V19"},
        {"minus","M4 12 H20"},
        {"check","M4.3 12.3 L9.4 17.4 20 6.8"},
        {"sun","M12 7.1 A4.9 4.9 0 1 1 11.99 7.1 M12 1 V3.4 M12 20.6 V23 M1 12 H3.4 M20.6 12 H23 M4.2 4.2 L5.9 5.9 M18.1 18.1 L19.8 19.8 M4.2 19.8 L5.9 18.1 M18.1 5.9 L19.8 4.2"},
        {"moon","M13.1 2.8 A9.3 9.3 0 1 0 21.2 14 A8.4 8.4 0 0 1 13.1 2.8 Z"},
        {"history","M3.3 11 A9 9 0 1 1 4 16 M3 5.8 V11 H8.2 M12 7 V12 L15 14"},
        {"overlay","M5 7 V5 Q5 3 7 3 H19 Q21 3 21 5 V15 Q21 17 19 17 H17 M5 8 H14 Q16 8 16 10 V19 Q16 21 14 21 H5 Q3 21 3 19 V10 Q3 8 5 8 Z"},
        {"file","M3 6 Q3 4 5 4 H9 L12 7 H19 Q21 7 21 9 V18 Q21 20 19 20 H5 Q3 20 3 18 Z"},
        {"upload","M3 15 V19 Q3 21 5 21 H19 Q21 21 21 19 V15 M12 3 V16 M6.5 8.5 L12 3 17.5 8.5"},
        {"download","M3 15 V19 Q3 21 5 21 H19 Q21 21 21 19 V15 M12 3 V16 M6.5 10.5 L12 16 17.5 10.5"},
        {"trash","M3 6 H21 M9 6 V3 H15 V6 M5.5 6 L6.4 20 Q6.5 21 8 21 H16 Q17.5 21 17.6 20 L18.5 6 M10 10 V17 M14 10 V17"}
    };
    static FrameworkElement Symbol(string name,double size=18,double gap=0,Brush ink=null){
        var stroke=new Path{Data=Geometry.Parse(strokes[name]),StrokeThickness=size<=16?1.95:1.75,
            StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        if(ink==null)stroke.SetBinding(Shape.StrokeProperty,new Binding{Path=new PropertyPath(TextElement.ForegroundProperty),RelativeSource=RelativeSource.Self});
        else stroke.Stroke=ink;
        var canvas=new Canvas{Width=24,Height=24};canvas.Children.Add(stroke);
        return new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(0,0,gap,0),IsHitTestVisible=false,UseLayoutRounding=false};
    }
    Style Look(string name){return (Style)Root.Resources[name];}
}
}
