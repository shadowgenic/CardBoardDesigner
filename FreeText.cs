#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static MurderBoard.UI;

namespace MurderBoard;

// Positions refer to the center of each text block in percent of the canvas.
// Type sizes use the same 480-unit short side as the standard card typography.
sealed class FreeLabel {
    public string text="",typeface="Yu Mincho";
    public double x=50,y=50;
    public int pointSize=32,align=1,angle,lineSpacing=135;
    public LetterRun[] runs=Array.Empty<LetterRun>();
    public TextFinish finish=new();
    public FreeLabel Duplicate() {
        var copy=Json.Copy(this);
        copy.x+=copy.x>90?-4:4;copy.y+=copy.y>85?-9:9;
        return copy;
    }
}

sealed partial class CardArt {
    public static DrawingGroup FreeTextDrawing(CardDesign d,FreeLabel item,double resolution) {
        var drawing=new DrawingGroup();
        var (width,height)=d.Dimensions();
        double unit=Math.Min(width,height)/480d;
        using(var dc=drawing.Open()) {
            var art=new CardArt(d,dc,width/unit,height/unit){pixelScale=resolution};
            art.DrawFreeText(item);
        }
        drawing.Freeze();
        return drawing;
    }
    void DrawFreeText(FreeLabel item) {
        var text=LetterRun.Lines(item.text);
        var runs=LetterRun.Resolve(text,item.runs);
        if(string.IsNullOrWhiteSpace(text))return;
        var fx=item.finish;
        var weight=fx.weight switch {1=>FontWeights.Light,3=>FontWeights.Bold,4=>FontWeights.Black,_=>FontWeights.Normal};
        var type=new Typeface(new FontFamily(string.IsNullOrWhiteSpace(item.typeface)?CardDesign.Fonts[d.font]:item.typeface),
            fx.italic?FontStyles.Italic:FontStyles.Normal,weight,FontStretches.Normal);
        var line=new FormattedText(text,CultureInfo.GetCultureInfo("ja-JP"),FlowDirection.LeftToRight,type,
            item.pointSize,ink,1){MaxTextWidth=w,Trimming=TextTrimming.None,
            TextAlignment=item.align switch {0=>TextAlignment.Left,2=>TextAlignment.Right,_=>TextAlignment.Center}};
        int largest=runs.Select(r=>r.size).DefaultIfEmpty().Max();
        line.LineHeight=Math.Max(item.pointSize,largest)*item.lineSpacing/100d;
        foreach(var r in runs)r.Apply(line,1,weight);
        if(line.Height>h+.1 || line.Width>w+.1)throw new ArgumentException("自由配置の文字が大きすぎます。改行やサイズを調整してください。");
        double start=item.align switch {0=>-line.Width/2,2=>line.Width/2-w,_=>-w/2};
        Turn(item.angle);
        DrawLetter(line,new Point(start,-line.Height/2),fx,ink,runs,weight);
        Pop();
    }
}

sealed class FreeTextPanel {
    sealed class InkLayer : FrameworkElement {
        public DrawingGroup drawing;
        protected override void OnRender(DrawingContext dc){if(drawing!=null)dc.DrawDrawing(drawing);}
    }
    readonly Canvas canvas=new(){ClipToBounds=true,Background=Brushes.Transparent,Focusable=true};
    readonly Image baseImage;
    readonly List<FreeLabel> labels=new();
    readonly List<InkLayer> layers=new();
    readonly Border outline=new(){BorderBrush=Mint,BorderThickness=new Thickness(1.3),
        Background=Brushes.Transparent,IsHitTestVisible=false,CornerRadius=new CornerRadius(2)};
    readonly ComboBox list=new(){MaxDropDownHeight=250};
    readonly RichCardText editor=new(false){Height=95};
    readonly CardFontBox font=new(CardFontBox.FieldKind.Free);
    readonly ComboBox align=Choices(new[]{"左揃え","中央揃え","右揃え"},1);
    readonly Slider size=new(),angle=new(),spacing=new();
    readonly TextBox x=Box(),y=Box();
    readonly FinishBox finish;
    readonly StackPanel controls;
    readonly TextBlock error=Note("");
    readonly Button remove,copy;
    readonly Expander section;
    public readonly FrameworkElement View,Preview;
    readonly bool objectMode;
    CardDesign design;
    bool syncing;
    int current=-1;
    Point start,center;
    public FreeTextPanel(Image image,FinishBox title,bool forObject) {
        objectMode=forObject;
        baseImage=image;baseImage.Margin=new Thickness(0);baseImage.Stretch=Stretch.Fill;
        canvas.Children.Add(image);
        Preview=new Viewbox{Child=canvas,Stretch=Stretch.Uniform,Margin=new Thickness(23)};
        finish=new FinishBox(false,Update,null){Other=title};
        finish.View.Header=Text("文字の装飾　縁取り・影・光彩",13,Accent,true);
        DockPanel Bar(string label,Slider s,int min,int max) {
            var n=Text("",12,Accent,true);n.Width=32;
            var caption=Text(label,12,Dim);caption.Width=58;
            s.Minimum=min;s.Maximum=max;s.TickFrequency=1;s.IsSnapToTickEnabled=true;
            s.VerticalAlignment=VerticalAlignment.Center;
            s.ValueChanged+=(_,__)=>{n.Text=s.Value.ToString("0");Update();};
            return Docked(s,left:caption,right:n);
        }
        copy=Btn("複製",()=>Add(0,0,true));remove=Btn("削除",Delete);
        var add=Btn("＋ 文字を追加",()=>{
            double py=50;
            for(int i=0;i<9 && labels.Any(l=>Math.Abs(l.x-50)<10 && Math.Abs(l.y-py)<9);i++)py=py>=90?10:py+10;
            Add(50,py,false);
        },true);
        foreach(var b in new[]{add,copy,remove})b.Padding=new Thickness(6,4,6,4);
        error.Foreground=Brushes.Firebrick;error.Visibility=Visibility.Collapsed;
        controls=Col(editor.Toolbar,editor,Field("書体",font),Bar("サイズ",size,6,160),
            Cells(2,Field("中心 X %",x),Field("中心 Y %",y)),align,Bar("角度 °",angle,-180,180),Bar("行高 %",spacing,95,210),finish.View);
        var panel=Col(Note("画像をダブルクリックして文字を追加。文字をドラッグして移動、矢印キーで微調整できます。"),
            Docked(add,right:Row(copy,remove)),list,error,controls);
        section=new Expander{Header=Text("文字を自由に配置",14,Accent,true),Content=panel,IsExpanded=objectMode};
        View=section;
        list.SelectionChanged+=(_,__)=>{
            if(syncing || list.SelectedIndex<0 || current==list.SelectedIndex)return;
            Guard(()=>Select(list.SelectedIndex));
        };
        editor.TextChanged+=(_,__)=>Update();font.SelectionChanged+=(_,__)=>Update();align.SelectionChanged+=(_,__)=>Update();
        foreach(var field in new[]{x,y}) {
            field.LostKeyboardFocus+=(_,__)=>{if(!syncing && current>=0)Guard(CommitPosition);};
            field.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Guard(CommitPosition);}};
        }
        canvas.MouseLeftButtonDown+=(_,e)=>Guard(()=>{
            var point=e.GetPosition(canvas);
            int index=Hit(point);
            if(index<0) {
                if(e.ClickCount==2)Add(point.X*100/canvas.Width,point.Y*100/canvas.Height,false);
                else outline.Visibility=Visibility.Collapsed;
                return;
            }
            Select(index);section.IsExpanded=true;
            if(e.ClickCount==2){editor.Focus();editor.SelectAll();return;}
            canvas.Focus();canvas.CaptureMouse();
            start=point;center=new Point(labels[index].x,labels[index].y);
        });
        canvas.MouseMove+=(_,e)=>{
            var point=e.GetPosition(canvas);
            if(!canvas.IsMouseCaptured){canvas.Cursor=Hit(point)>=0?Cursors.SizeAll:Cursors.IBeam;return;}
            if(e.LeftButton!=MouseButtonState.Pressed){canvas.ReleaseMouseCapture();return;}
            SetPosition(center.X+100*(point.X-start.X)/canvas.Width,center.Y+100*(point.Y-start.Y)/canvas.Height);
        };
        canvas.MouseLeftButtonUp+=(_,__)=>canvas.ReleaseMouseCapture();
        canvas.KeyDown+=(_,e)=>{
            if(current<0)return;
            int dx=e.Key==Key.Left?-1:e.Key==Key.Right?1:0,dy=e.Key==Key.Up?-1:e.Key==Key.Down?1:0;
            if(dx==0 && dy==0)return;
            e.Handled=true;
            var (w,h)=design.Dimensions();
            double step=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?10:1;
            var label=labels[current];
            SetPosition(label.x+step*dx*100/w,label.y+step*dy*100/h);
        };
        section.Collapsed+=(_,e)=>{if(e.OriginalSource==section)outline.Visibility=Visibility.Collapsed;};
        section.Expanded+=(_,e)=>{if(e.OriginalSource==section)Highlight();};
    }
    static string Caption(int i,FreeLabel l) {
        string text=l.text.Replace('\n',' ').Trim();
        return (i+1)+"　"+(text==""?"（空欄）":text.Substring(0,Math.Min(text.Length,32)));
    }
    int Hit(Point point) {
        for(int i=layers.Count-1;i>=0;i--)if(Bounds(i).Contains(point))return i;
        return -1;
    }
    Rect Bounds(int i) {
        var bounds=layers[i].drawing?.Bounds??Rect.Empty;
        if(bounds.IsEmpty)bounds=new Rect(-18,-10,36,20);
        bounds.Inflate(5,4);
        bounds.Offset(Canvas.GetLeft(layers[i]),Canvas.GetTop(layers[i]));
        return bounds;
    }
    void Highlight() {
        if(current<0 || current>=layers.Count || !section.IsExpanded){outline.Visibility=Visibility.Collapsed;return;}
        var bounds=Bounds(current);
        Canvas.SetLeft(outline,bounds.Left);Canvas.SetTop(outline,bounds.Top);
        outline.Width=bounds.Width;outline.Height=bounds.Height;outline.Visibility=Visibility.Visible;
    }
    void SetPosition(double px,double py) {
        if(current<0 || current>=layers.Count)return;
        var t=labels[current];
        t.x=Math.Round(Math.Max(0,Math.Min(100,px)),4);t.y=Math.Round(Math.Max(0,Math.Min(100,py)),4);
        SetFields(t);
        Locate(current);
        Highlight();
    }
    void CommitPosition() {
        if(current>=0)SetPosition(Number(x,0,100,false),Number(y,0,100,false));
    }
    void SetFields(FreeLabel label) {
        x.Text=label.x.ToString("0.####",CultureInfo.InvariantCulture);
        y.Text=label.y.ToString("0.####",CultureInfo.InvariantCulture);
    }
    void Locate(int i) {
        Canvas.SetLeft(layers[i],canvas.Width*labels[i].x/100);
        Canvas.SetTop(layers[i],canvas.Height*labels[i].y/100);
    }
    void Save() {
        if(current<0)return;
        var l=labels[current];
        editor.ReadText(out l.text,out l.runs);
        l.typeface=font.Family;l.pointSize=(int)size.Value;l.angle=(int)angle.Value;l.align=align.SelectedIndex;
        l.lineSpacing=(int)spacing.Value;l.finish=finish.Read();
        ((ComboBoxItem)list.Items[current]).Content=Caption(current,l);
    }
    void Update() {
        if(syncing || current<0 || design==null)return;
        try {
            Save();
            Draw(current);Highlight();
            error.Visibility=Visibility.Collapsed;
        } catch(Exception e){error.Text=e.Message;error.Visibility=Visibility.Visible;}
    }
    void Draw(int index) {
        var drawing=CardArt.FreeTextDrawing(design,labels[index],Math.Min(design.Dimensions().w,design.Dimensions().h)/480d);
        var layer=layers[index];
        layer.drawing=drawing;layer.InvalidateVisual();
        Locate(index);
    }
    public void Refresh(CardDesign d) {
        design=d;
        var (width,height)=d.Dimensions();
        double unit=Math.Min(width,height)/480d;
        baseImage.Width=canvas.Width=width/unit;baseImage.Height=canvas.Height=height/unit;
        layers.Clear();canvas.Children.Clear();canvas.Children.Add(baseImage);
        for(int i=0;i<labels.Count;i++) {
            var view=new InkLayer{Width=1,Height=1};
            layers.Add(view);canvas.Children.Add(view);
            Locate(i);
        }
        canvas.Children.Add(outline);
        for(int i=0;i<labels.Count;i++) {
            try {Draw(i);}
            catch(ArgumentException ex){error.Text=Caption(i,labels[i])+"　"+ex.Message;error.Visibility=Visibility.Visible;}
        }
        Highlight();
    }
    void Select(int index,bool save=true) {
        if(save && current==index){Highlight();return;}
        if(save)Save();
        syncing=true;
        try {
            current=index;list.SelectedIndex=index;
            copy.IsEnabled=remove.IsEnabled=index>=0;
            list.Visibility=controls.Visibility=index<0?Visibility.Collapsed:Visibility.Visible;
            error.Visibility=Visibility.Collapsed;
            if(index>=0) {
                var l=labels[index];
                editor.LoadText(l.text,l.runs);font.SetFamily(l.typeface);align.SelectedIndex=l.align;
                size.Value=l.pointSize;angle.Value=l.angle;spacing.Value=l.lineSpacing;
                SetFields(l);finish.Load(l.finish);
            }
        } finally {syncing=false;}
        Highlight();
    }
    public void Load(FreeLabel[] values) {
        syncing=true;list.Items.Clear();labels.Clear();labels.AddRange(Json.Copy(values));
        for(int i=0;i<labels.Count;i++)list.Items.Add(new ComboBoxItem{Content=Caption(i,labels[i])});
        section.IsExpanded=objectMode || labels.Count>0;
        Select(labels.Count-1,false);
    }
    public FreeLabel[] Read() {
        Save();CommitPosition();
        return labels.ToArray();
    }
    void Add(double px,double py,bool duplicate) {
        if(design==null)return;
        Save();
        var label=duplicate?labels[current].Duplicate():new FreeLabel{text="テキスト",x=px,y=py,
            typeface=CardFontBox.Initial(CardFontBox.FieldKind.Free,design.titleFont)};
        labels.Add(label);
        list.Items.Add(new ComboBoxItem{Content=Caption(labels.Count-1,label)});
        section.IsExpanded=true;Select(labels.Count-1,false);Refresh(design);
        editor.Focus();editor.SelectAll();
    }
    void Delete() {
        if(current<0)return;
        int i=current;
        syncing=true;labels.RemoveAt(i);list.Items.RemoveAt(i);
        Select(Math.Min(i,labels.Count-1),false);Refresh(design);
    }
}
#endif
