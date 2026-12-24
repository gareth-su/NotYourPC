using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace dontouchmypc {
internal static class Artwork {
    public static bool Selected(string list,string name,bool primary){
        return list=="all" || (list=="primary" && primary) || list.Contains("|"+name+"|");
    }
    public static Bitmap Load(string path){
        if(!Options.LocalImage(path) || new FileInfo(path).Length>25000000)throw new InvalidDataException("Local image ≤ 25 MB");
        using(var img=Image.FromFile(path)){
            if((long)img.Width*img.Height>40000000)throw new InvalidDataException("Image ≤ 40 MP");
            double scale=Math.Min(1,3840d/Math.Max(img.Width,img.Height));
            return new Bitmap(img,Math.Max(1,(int)(img.Width*scale)),Math.Max(1,(int)(img.Height*scale)));
        }
    }
    static Color[] shades={Color.White,Color.FromArgb(181,229,255),Color.FromArgb(255,211,157),Color.FromArgb(154,238,210)};
    internal static int LetterColor(Options o){
        return o.TextRgb<0?LegacyColor(o):o.TextRgb;
    }
    internal static int LegacyColor(Options o){return shades[o.Palette].ToArgb()&0xffffff;}
    public static void Paint(Graphics g,Rectangle r,Options o,double amount,DateTime now,long ms,Bitmap picture,int style=0){
        if(amount<=0 || r.Width<=0 || r.Height<=0 || style==1 || style==5)return;
        // Explicit screen rules take precedence. A text-only override uses
        // black underneath, independent of the default fill or dormant photos.
        if(o.DisplayStyle==1 && style==0){
            using(var fill=new SolidBrush(Color.FromArgb(unchecked((int)0xff000000)|o.SolidRgb)))g.FillRectangle(fill,r);
            return;
        }
        if(o.DisplayStyle==4 && style==0)style=4;
        var state=g.Save();
        g.SetClip(r,CombineMode.Intersect);
        // Compose against the cover itself. PNG alpha and letterboxing never
        // create transparent window pixels or change the window's input flags.
        if(o.PictureCover){
            g.FillRectangle(Brushes.Black,r);
            if(picture==null){g.Restore(state);return;}
            if(style!=4){
                bool clock=style==2 || (style==0 && o.OverlayClock);
                PaintOverlayImage(g,r,picture,o.FitOverlayImage);
                if(!clock){g.Restore(state);return;}
                using(var shade=new SolidBrush(Color.FromArgb(130,0,0,0)))g.FillRectangle(shade,r);
            }
        }
        if(o.DisplayStyle!=1 && o.Ambient && picture==null && style!=3 && style!=4){
            using(var brush=new LinearGradientBrush(r,Color.FromArgb((int)(amount*255),8,18,35),Color.FromArgb((int)(amount*255),17,65,61),(float)(ms/1000.0%360)))g.FillRectangle(brush,r);
        }
        if(!o.PictureCover && picture!=null && style!=4){
            float scale=Math.Max((float)r.Width/picture.Width,(float)r.Height/picture.Height);
            float w=picture.Width*scale,h=picture.Height*scale;
            g.DrawImage(picture,r.Left+(r.Width-w)/2,r.Top+(r.Height-h)/2,w,h);
            using(var shade=new SolidBrush(Color.FromArgb(255-(int)(amount*125),0,0,0)))g.FillRectangle(shade,r);
        }
        if(style==3){g.Restore(state);return;}
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        float s=Math.Min(r.Width/1360f,r.Height/860f)*o.Zoom/100f,x=r.Left+r.Width/2f,y=r.Top+r.Height*(o.Position==1?.30f:o.Position==2?.58f:.455f);
        s=Math.Min(s,(r.Bottom-y-r.Height*.06f)/276f);
        var color=Color.FromArgb(LetterColor(o));double level=amount*o.Bright/100;
        var locale=CultureInfo.GetCultureInfo(o.English?"en-US":"zh-CN");
        using(var big=new Font(o.ClockFont==1?"Segoe UI":o.ClockFont==2?"Consolas":"Segoe UI Light",Math.Max(1,134*s),FontStyle.Regular,GraphicsUnit.Pixel))
        using(var body=new Font("Microsoft YaHei UI",Math.Max(1,24*s),FontStyle.Regular,GraphicsUnit.Pixel))
        using(var small=new Font("Microsoft YaHei UI",Math.Max(1,19*s),FontStyle.Regular,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter})
        using(var white=new SolidBrush(Color.FromArgb((int)(255*level),color)))
        using(var dim=new SolidBrush(Color.FromArgb((int)(192*level),color)))
        using(var pen=new Pen(dim,Math.Max(1,2.6f*s))){
            if(style==4){
                g.DrawString(o.Note,body,white,new RectangleF(x-r.Width*.4f,y-35*s,r.Width*.8f,110*s),fmt);
                g.Restore(state);return;
            }
            if(o.Symbol){
                g.DrawArc(pen,x-9*s,y-131*s,18*s,21*s,180,180);g.DrawRectangle(pen,x-14*s,y-120*s,28*s,21*s);
            }
            g.DrawString(now.ToString(o.Twelve?"h:mm tt":"HH:mm",CultureInfo.InvariantCulture),big,white,x,y,fmt);
            float row=y+106*s;
            if(o.DateStyle!=2){
                g.DrawString(now.ToString(o.DateStyle==1?"yyyy-MM-dd":o.T("M月d日    dddd","dddd, MMMM d"),locale),body,white,x,row,fmt);row+=52*s;
            }
            if(o.Duration){g.DrawString(o.T("已离开   ","Away   ")+Activity.Length(ms),small,dim,x,row,fmt);row+=48*s;}
            if(!String.IsNullOrWhiteSpace(o.Note))g.DrawString(o.Note,body,white,new RectangleF(x-r.Width*.40f,row-12*s,r.Width*.8f,70*s),fmt);
        }
        g.Restore(state);
    }
    static void PaintOverlayImage(Graphics g,Rectangle area,Bitmap picture,bool fit){
        float sx=(float)area.Width/picture.Width,sy=(float)area.Height/picture.Height;
        float scale=fit?Math.Min(sx,sy):Math.Max(sx,sy);
        float w=fit?picture.Width*scale:area.Width,h=fit?picture.Height*scale:area.Height;
        float srcW=fit?picture.Width:w/scale,srcH=fit?picture.Height:h/scale;
        w=Math.Max(1,w);h=Math.Max(1,h);
        var target=new RectangleF(area.Left+(area.Width-w)/2,area.Top+(area.Height-h)/2,w,h);
        var source=new RectangleF((picture.Width-srcW)/2,(picture.Height-srcH)/2,srcW,srcH);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        using(var edges=new System.Drawing.Imaging.ImageAttributes()){
            edges.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(picture,Rectangle.Round(target),source.X,source.Y,source.Width,source.Height,GraphicsUnit.Pixel,edges);
        }
    }
}
}
