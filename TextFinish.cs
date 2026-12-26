#if MURDER_BOARD
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using static MurderBoard.UI;

namespace MurderBoard;

sealed class ColorRamp {
    public static readonly string[] Basic={"標準","直線","放射状"};
    public static readonly string[] Background=Basic.Concat(new[]{"柔らかな周辺減光","上から差す光","夕映えの斜光","羊皮紙の焼け","星雲の斜光","月明かり"}).ToArray();
    public static ColorRamp Preset(int kind)=>new(){kind=kind,
        y=kind switch {3=>45,4=>19,8=>28,_=>50},angle=kind switch {5=>75,7=>32,_=>90}};
    public int kind,angle=90,x=50,y=50,reach=75;
    public GradientBrush Brush(double width,double height) {
        var c=new Point(x/100d,y/100d);
        double r=reach/100d;
        if(kind==2)return new RadialGradientBrush{Center=c,GradientOrigin=c,RadiusX=r,RadiusY=r};
        double a=angle*Math.PI/180;
        double dx=Math.Cos(a),dy=Math.Sin(a);
        double span=(Math.Abs(width*dx)+Math.Abs(height*dy))*r/1.5;
        var v=new Vector(dx*span/width,dy*span/height);
        return new LinearGradientBrush{StartPoint=c-v,EndPoint=c+v};
    }
}

sealed class RampBox {
    readonly ComboBox mode;
    readonly Slider angle=new(),x=new(),y=new(),reach=new();
    public readonly FrameworkElement View;
    public RampBox(Action update,Func<ComboBox,UIElement> backgroundField=null) {
        mode=Choices(backgroundField!=null?ColorRamp.Background:ColorRamp.Basic);
        DockPanel Bar(string label,Slider s,int min,int max) {
            var name=Text(label,12,Dim);name.Width=70;
            var n=Text("0",12,Accent,true);n.Width=26;
            s.Minimum=min;s.Maximum=max;s.TickFrequency=1;s.IsSnapToTickEnabled=true;
            s.VerticalAlignment=VerticalAlignment.Center;
            s.ValueChanged+=(_,__)=>{n.Text=s.Value.ToString("0");update();};
            return Docked(s,left:name,right:n);
        }
        var direction=Bar("角度 °",angle,0,360);
        var tools=Col(direction,Bar("中心 X %",x,0,100),Bar("中心 Y %",y,0,100),Bar("広がり %",reach,5,180));
        View=Col(backgroundField?.Invoke(mode)??Docked(mode,left:Text("グラデーション",12,Dim)),tools);
        void Toggle() {
            direction.Visibility=mode.SelectedIndex is 1 or 5 or 7?Visibility.Visible:Visibility.Collapsed;
            tools.Visibility=mode.SelectedIndex==0?Visibility.Collapsed:Visibility.Visible;
        }
        mode.SelectionChanged+=(_,__)=>{
            if(mode.SelectedIndex>=3)Load(ColorRamp.Preset(mode.SelectedIndex));
            Toggle();update();
        };Toggle();
    }
    public void Load(ColorRamp v) {
        mode.SelectedIndex=v.kind;angle.Value=v.angle;x.Value=v.x;y.Value=v.y;reach.Value=v.reach;
    }
    public ColorRamp Read()=>new(){kind=mode.SelectedIndex,angle=(int)angle.Value,x=(int)x.Value,y=(int)y.Value,reach=(int)reach.Value};
}

// Widths and offsets use the same 480-unit short side as the type sizes.
sealed class TextFinish {
    public ColorRamp ramp=new();
    public int fill,weight;
    public bool italic;
    public string color="FFFFFF",end="70CDFF",line="142032",outer="FFDA87",shadow="000000",halo="20EAFF";
    public double width,outerWidth;
    public int opacity,blur=4,x=2,y=3,glow,radius=9;
    public static readonly string[] Names={"標準に戻す","白抜き・くっきり","金箔・クラシック","氷銀・ファンタジー","ネオン・シアン","紅蓮・ホラー","ポップ・二重縁"};
    public static TextFinish Preset(int index)=>index switch {
        1=>new(){fill=1,width=1.5,opacity=64,x=1,y=2,blur=3},
        2=>new(){fill=3,color="FFF4B4",end="B76516",width=1.5,line="41200F",outerWidth=.75,outer="FFDE88",opacity=80,blur=5},
        3=>new(){fill=3,color="ECFFFF",end="5394CF",width=1.25,line="102B56",glow=84,halo="73DBFF",radius=10,opacity=68},
        4=>new(){fill=1,color="F1FFFF",line="08E6FF",width=1,outer="0069B8",outerWidth=.75,glow=100,halo="00E8FF",radius=12},
        5=>new(){fill=2,color="FFEBD2",end="F21335",line="26010D",width=1.25,shadow="90001D",opacity=98,x=-1,y=4,blur=1,glow=75,halo="ED0B35",radius=9},
        6=>new(){fill=2,weight=3,color="FFF18C",end="FF9474",width=1.75,line="75235F",outerWidth=1.5,outer="FFFFFF",shadow="882DA7",x=2,y=3,opacity=92,blur=0},
        _=>new()
    };
}

sealed class FinishBox {
    sealed class Swatch {
        readonly TextBox code=Box();
        readonly Button chip;
        readonly string label;
        string last;
        public readonly DockPanel View;
        public Swatch(string name,Action changed) {
            label=name;
            var popup=new Popup{StaysOpen=false,Placement=PlacementMode.Bottom};
            chip=Btn("",()=>popup.IsOpen=true);
            chip.Width=36;chip.ToolTip="色見本から選ぶ";
            popup.PlacementTarget=chip;
            var colors=Cells(6);
            foreach(string hex in new[]{"FFFFFF","FFF7E3","D4D9E2","617083","172337","000000",
                "FFEDA3","F6C75B","AB5719","FE8550","DB1635","500C23",
                "FFD1E3","FF5096","E200FF","935AF8","42245B","24142C",
                "BCFAFF","15E6FF","488DFF","142B72","19B797","013D38"}) {
                var b=Btn("",()=>{code.Text=hex;popup.IsOpen=false;});
                b.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));
                b.MinHeight=0;b.Height=b.Width=28;b.Margin=new Thickness(2);b.ToolTip="#"+hex;
                colors.Children.Add(b);
            }
            popup.Child=Frame(colors,Slate,5);
            code.ToolTip="6桁のカラーコード（# も可）";
            code.TextChanged+=(_,__)=>{
                string value=HexCode();
                if(Valid(value)) {
                    last=value;
                    chip.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+value));
                }
                changed();
            };
            View=Docked(code,left:Row(Text(name,12,Ink,true),chip,Text("#",12,Dim)));
        }
        string HexCode()=>code.Text.Trim().TrimStart('#').ToUpperInvariant();
        static bool Valid(string s)=>s.Length==6 && s.All(Uri.IsHexDigit);
        public string Value {
            get {
                string value=HexCode();
                if(View.Visibility==Visibility.Collapsed)return last;
                if(!Valid(value))throw new ArgumentException(label+"は6桁のカラーコードで指定してください。");
                return value;
            }
            set=>code.Text=value;
        }
    }
    readonly ComboBox fill=Choices(new[]{"自動（テーマ色）","単色","グラデーション","金属の光沢"});
    readonly ComboBox weight=Choices(new[]{"標準の太さ","細字","レギュラー","太字","極太"});
    readonly CheckBox italic=Check("斜体");
    readonly Swatch color,end,line,outer,shadow,halo;
    readonly Slider width=new(),outerWidth=new(),opacity=new(),blur=new(),x=new(),y=new(),glow=new(),radius=new();
    readonly Action changed;
    readonly RampBox ramp;
    public readonly Expander View;
    public FinishBox Other;
    public FinishBox(bool heading,Action notify,Action compare) {
        changed=notify;
        ramp=new RampBox(notify);
        color=new("文字色",notify);end=new("下側の色",notify);line=new("縁の色",notify);
        outer=new("外縁の色",notify);shadow=new("影の色",notify);halo=new("光彩の色",notify);
        var presets=Choices(new[]{"装飾の見本を選択…"}.Concat(TextFinish.Names.Skip(1)));
        presets.SelectionChanged+=(_,__)=>{
            if(presets.SelectedIndex<1)return;
            Load(TextFinish.Preset(presets.SelectedIndex));
            presets.SelectedIndex=0;
        };
        fill.SelectionChanged+=(_,__)=>{ShowColors();changed();};
        weight.SelectionChanged+=(_,__)=>changed();
        italic.Click+=(_,__)=>changed();
        var copy=Btn(heading?"本文からコピー":"名前からコピー",()=>Load(Other.Read()));
        copy.FontSize=12;
        var reset=Btn("標準に戻す",()=>Load(new TextFinish()));
        reset.FontSize=12;
        var fields=Col(Docked(presets,right:compare==null?null:Btn("6案",compare)),Cells(2,copy,reset),Docked(weight,right:italic),
            Field("文字の塗り",fill),color.View,end.View,ramp.View,
            Text("縁取り",14,Accent,true),line.View,Bar("太さ",width,0,6,.25),
            outer.View,Bar("二重縁の太さ",outerWidth,0,6,.25),
            Text("ドロップシャドウ",14,Accent,true),shadow.View,Bar("濃さ ％",opacity,0,100),
            Bar("ぼかし",blur,0,24),Bar("左右のずれ",x,-16,16),Bar("上下のずれ",y,-16,16),
            Text("光彩",14,Accent,true),halo.View,Bar("強さ ％",glow,0,100),Bar("広がり",radius,1,30),
            Note("太さ・濃さ・強さを 0 にすると、その効果を外せます。"));
        View=new Expander{Header=Text((heading?"カード名":"本文")+"の装飾　縁取り・影・光彩",13,Accent,true),
            Content=Frame(fields,Brushes.White,4),Margin=new Thickness(2,3,2,5)};
        View.Expanded+=(_,__)=>{
            Other.View.IsExpanded=false;
            View.Dispatcher.BeginInvoke(new Action(()=>View.BringIntoView(new Rect(0,0,1,Math.Min(View.ActualHeight,560)))),
                System.Windows.Threading.DispatcherPriority.Loaded);
        };
    }
    DockPanel Bar(string name,Slider slider,int min,int max,double step=1) {
        slider.Minimum=min;slider.Maximum=max;slider.TickFrequency=step;
        slider.SmallChange=step;slider.LargeChange=step*4;slider.IsSnapToTickEnabled=true;
        slider.Margin=new Thickness(3,4,3,4);slider.VerticalAlignment=VerticalAlignment.Center;
        var label=Text(name,12,Dim);label.Width=76;
        var number=Text("0",12,Accent,true);number.Width=29;number.TextAlignment=TextAlignment.Right;
        slider.ValueChanged+=(_,__)=>{number.Text=slider.Value.ToString("0.##");changed();};
        return Docked(slider,left:label,right:number);
    }
    void ShowColors() {
        color.View.Visibility=fill.SelectedIndex>=1?Visibility.Visible:Visibility.Collapsed;
        ramp.View.Visibility=end.View.Visibility=fill.SelectedIndex>=2?Visibility.Visible:Visibility.Collapsed;
    }
    public void Load(TextFinish f) {
        f??=new TextFinish();
        fill.SelectedIndex=f.fill;ShowColors();
        ramp.Load(f.ramp);
        weight.SelectedIndex=f.weight;italic.IsChecked=f.italic;
        color.Value=f.color;end.Value=f.end;line.Value=f.line;outer.Value=f.outer;
        shadow.Value=f.shadow;halo.Value=f.halo;
        width.Value=f.width;outerWidth.Value=f.outerWidth;opacity.Value=f.opacity;
        blur.Value=f.blur;x.Value=f.x;y.Value=f.y;glow.Value=f.glow;radius.Value=f.radius;
        changed();
    }
    public TextFinish Read()=>new(){
        fill=fill.SelectedIndex,ramp=ramp.Read(),weight=weight.SelectedIndex,italic=italic.IsChecked==true,
        color=color.Value,end=end.Value,line=line.Value,outer=outer.Value,
        shadow=shadow.Value,halo=halo.Value,width=width.Value,outerWidth=outerWidth.Value,
        opacity=(int)opacity.Value,blur=(int)blur.Value,x=(int)x.Value,y=(int)y.Value,glow=(int)glow.Value,radius=(int)radius.Value
    };
}

sealed partial class CardArt {
    double pixelScale;
    void DrawLetter(FormattedText label,Point origin,TextFinish fx,Brush automatic,LetterRun[] runs,FontWeight weight) {
        void ColorsForRuns() {
            foreach(var r in runs)if(!string.IsNullOrEmpty(r.color))label.SetForegroundBrush(Solid(Hex(r.color)),r.start,r.length);
        }
        // Many families map Bold and Black to the same face. Keep the surrounding heading unchanged.
        void Emphasize(Brush brush,Geometry outline=null) {
            if(weight<FontWeights.Bold)return;
            foreach(var r in runs) {
                if(!r.bold)continue;
                var clip=label.BuildHighlightGeometry(origin,r.start,r.length);
                if(clip==null || clip.IsEmpty())continue;
                outline??=label.BuildGeometry(origin);
                var color=string.IsNullOrEmpty(r.color)?brush:Solid(Hex(r.color));
                g.PushClip(clip);
                g.DrawGeometry(null,Stroke(color,Math.Max(.6,label.LineHeight*.03)),outline);
                g.Pop();
            }
        }
        if(fx==null || fx.fill==0 && fx.width==0 && fx.outerWidth==0 && fx.opacity==0 && fx.glow==0) {
            ColorsForRuns();
            g.DrawText(label,origin);
            Emphasize(automatic);
            return;
        }
        var shape=label.BuildGeometry(origin);
        if(shape.Bounds.IsEmpty)return;
        Brush fill=automatic;
        if(fx.fill==1)fill=Solid(Hex(fx.color));
        if(fx.fill>=2) {
            var a=Hex(fx.color);var b=Hex(fx.end);
            // Repeat the highlight for each line, even on multi-line body text.
            GradientBrush ramp=fx.ramp.kind>0?fx.ramp.Brush(Math.Max(1,shape.Bounds.Width),Math.Max(1,shape.Bounds.Height)):new LinearGradientBrush {
                MappingMode=BrushMappingMode.Absolute,SpreadMethod=GradientSpreadMethod.Repeat,
                StartPoint=origin,EndPoint=new Point(origin.X,origin.Y+label.LineHeight)
            };
            var stops=ramp.GradientStops;
            stops.Add(new GradientStop(a,.1));
            if(fx.fill==3) {
                stops.Add(new GradientStop(Mix(a,Colors.White,.9),.35));
                stops.Add(new GradientStop(a,.46));
                stops.Add(new GradientStop(b,.5));
                stops.Add(new GradientStop(Mix(a,Colors.White,.45),.76));
            }
            stops.Add(new GradientStop(b,.91));
            fill=ramp;
        }
        double border=fx.width+fx.outerWidth;
        if(fx.opacity>0)SoftInk(shape,border,fx.shadow,fx.opacity,fx.blur,fx.x,fx.y);
        if(fx.glow>0)SoftInk(shape,border+fx.radius*.14,fx.halo,fx.glow,fx.radius,0,0);
        // Paint from the outside in. The final fill covers the inward half of
        // each stroke so fine kanji retain the original width of their strokes.
        if(fx.outerWidth>0)g.DrawGeometry(null,Stroke(Solid(Hex(fx.outer)),border*2),shape);
        if(fx.width>0)g.DrawGeometry(null,Stroke(Solid(Hex(fx.line)),fx.width*2),shape);
        if(!runs.Any(r=>!string.IsNullOrEmpty(r.color)))g.DrawGeometry(fill,null,shape);
        else {
            // Keep a single gradient across the text even when WPF divides it into glyph runs.
            if(fill is GradientBrush grad && grad.MappingMode==BrushMappingMode.RelativeToBoundingBox) {
                var b=shape.Bounds;
                grad.MappingMode=BrushMappingMode.Absolute;
                grad.Transform=new MatrixTransform(b.Width,0,0,b.Height,b.X,b.Y);
            }
            label.SetForegroundBrush(fill);
            ColorsForRuns();
            g.DrawText(label,origin);
        }
        Emphasize(fill,shape);
    }
    void SoftInk(Geometry shape,double width,string color,int opacity,int blur,int x,int y) {
        var paint=Solid(Hex(color));
        var pen=width>0?Stroke(paint,width*2):null;
        if(blur==0) {
            g.PushOpacity(opacity/100d);Move(x,y);
            g.DrawGeometry(paint,pen,shape);Pop(2);return;
        }
        // Rasterize only the padded text region. The crisp fill and outlines
        // remain vector drawings at the output resolution.
        Rect bounds=shape.Bounds;
        bounds.Inflate(width+blur+2,width+blur+2);
        double scale=Math.Min(pixelScale,4096/Math.Max(bounds.Width,bounds.Height));
        int cols=(int)Math.Ceiling(bounds.Width*scale),rows=(int)Math.Ceiling(bounds.Height*scale);
        var layer=new DrawingVisual {Effect=new BlurEffect{Radius=blur*scale,KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Quality}};
        using(var dc=layer.RenderOpen()) {
            dc.PushTransform(new ScaleTransform(scale,scale));
            dc.PushTransform(new TranslateTransform(-bounds.Left,-bounds.Top));
            dc.DrawGeometry(paint,pen,shape);
            dc.Pop();dc.Pop();
        }
        var root=new ContainerVisual();
        root.Children.Add(layer);
        var bitmap=new RenderTargetBitmap(cols,rows,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);
        g.PushOpacity(opacity/100d);
        g.DrawImage(bitmap,new Rect(bounds.Left+x,bounds.Top+y,cols/scale,rows/scale));
        Pop();
    }
}
#endif
