#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MurderBoard;

static class UI {
    public const string AppTitle="カード・盤面デザイナー";
    public static readonly Brush Navy=Paint("#172635"), Slate=Paint("#283B50"), Ink=Paint("#203145"),
        Paper=Paint("#F3F6F9"), Dim=Paint("#5D7186"), Accent=Paint("#087970"), Mint=Paint("#70E5C6"),
        Gold=Paint("#FFCC83"), Tint=Paint("#D4F5ED");
    static Brush Paint(string s) {
        var brush=(Brush)new BrushConverter().ConvertFromString(s);
        brush.Freeze();
        return brush;
    }
    public static void Setup(Window w,string name,int width,int height,Window owner=null) {
        w.Title=name;
        w.WindowStartupLocation=owner==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner;
        if(owner!=null) w.Owner=owner;
        w.Width=Math.Min(width,SystemParameters.WorkArea.Width);
        w.Height=Math.Min(height,SystemParameters.WorkArea.Height);
        w.Background=Paper;w.Foreground=Ink;w.FontFamily=new FontFamily("Yu Gothic UI");
        w.FontSize=14;
        w.UseLayoutRounding=true;
    }
    public static void Guard(Action action) {
        try { action(); }
        catch(Exception ex) { MessageBox.Show(ex.GetBaseException().Message,AppTitle,MessageBoxButton.OK,MessageBoxImage.Warning); }
    }
    public static bool Ask(string s) => MessageBox.Show(s,AppTitle,MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
    public static TextBlock Text(string s,double size=14,Brush color=null,bool bold=false) => new() {
        Text=s,Foreground=color??Ink,FontSize=size,Margin=new Thickness(5,4,5,3),
        VerticalAlignment=VerticalAlignment.Center,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        TextTrimming=TextTrimming.CharacterEllipsis
    };
    public static TextBlock Note(string s) {
        var t=Text(s,13,Dim);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=22;return t;
    }
    public static Button Btn(string text, Action click,bool primary=false) {
        var b=new Button { Content=text };
        if(primary) {b.Foreground=Brushes.White;b.Background=b.BorderBrush=Accent;}
        b.Click+=(_,__)=>Guard(click);
        return b;
    }
    public static TextBox Box(object value=null,double width=double.NaN) => new() {
        Text=Convert.ToString(value,CultureInfo.InvariantCulture), Width=width
    };
    public static double Number(TextBox b,double min,double max,bool whole=true) {
        if(!double.TryParse(b.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var n) ||
            !(n>=min && n<=max) || (whole && Math.Floor(n)!=n)){
            b.Focus(); b.SelectAll();
            throw new ArgumentException($"{min} ～ {max} の{(whole?"整数":"数値")}を入力してください。");
        }
        return n;
    }
    public static ComboBox Choices(IEnumerable<string> values,int selected=0) => new() { ItemsSource=values,SelectedIndex=selected };
    public static CheckBox Check(string label,bool on=false,Action<bool> changed=null) {
        var c=new CheckBox{Content=label,IsChecked=on};
        c.Click+=(_,__)=>Guard(()=>changed?.Invoke(c.IsChecked==true));return c;
    }
    public static T Fill<T>(T panel,params UIElement[] children) where T:Panel {
        foreach(var c in children) if(c!=null) panel.Children.Add(c);
        return panel;
    }
    public static StackPanel Row(params UIElement[] children)=>Fill(new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center},children);
    public static StackPanel Col(params UIElement[] children)=>Fill(new StackPanel(),children);
    public static UniformGrid Cells(int count,params UIElement[] children)=>Fill(new UniformGrid{Columns=count},children);
    public static StackPanel Field(string title,Control control)=>Col(Text(title,12,Dim),control);
    public static Expander MurderSection(string title,UIElement content,bool expanded=true,Action<bool> changed=null) {
        var section=new Expander{Header=Text("MZMurder用　"+title,13,Accent,true),Content=content,IsExpanded=expanded};
        void Update(object sender,RoutedEventArgs e){if(e.OriginalSource==section)changed?.Invoke(section.IsExpanded);}
        section.Expanded+=Update;section.Collapsed+=Update;
        return section;
    }
    public static Border Frame(UIElement child,Brush color,double pad=8)=>new(){Child=child,Background=color,Padding=new Thickness(pad)};
    public static ScrollViewer Scroll(UIElement child)=>new(){Content=child,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    public static DockPanel Docked(UIElement body,UIElement top=null,UIElement bottom=null,UIElement left=null,UIElement right=null) {
        var p=new DockPanel();
        void Add(UIElement e,Dock d) {if(e!=null){DockPanel.SetDock(e,d);p.Children.Add(e);}}
        Add(top,Dock.Top);Add(bottom,Dock.Bottom);Add(left,Dock.Left);Add(right,Dock.Right);
        p.Children.Add(body);
        return p;
    }
    public static FrameworkElement Preview(Project project,string name,double width,double height) {
        var view=new Border{Width=width,Height=height,Background=Navy,CornerRadius=new CornerRadius(3)};
        if(!string.IsNullOrEmpty(name) && project.Images.TryGetValue(name,out var asset)) {
            var image=new Image{Stretch=Stretch.Uniform};
            view.Child=image;
            image.Loaded+=(_,__)=>{
                if(image.Source!=null)return;
                try {image.Source=asset.Bitmap(width<=210);}
                catch(Exception e){view.ToolTip=e.Message;}
            };
        } else view.Child=Text(string.IsNullOrEmpty(name)?"＋ 画像を選択":"画像なし",13,Brushes.White);
        return view;
    }
}
#endif
