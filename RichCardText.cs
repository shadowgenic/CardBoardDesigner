#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using static MurderBoard.UI;

namespace MurderBoard;

// Serialized offsets count text elements, not UTF-16 code units. WPF needs
// UTF-16 offsets only while constructing the editor document or drawing it.
sealed class LetterRun {
    public int start,length,size;
    public string color="";
    public static string Lines(string s)=>s.Replace("\r\n","\n").Replace('\r','\n');
    static int[] Index(string s)=>StringInfo.ParseCombiningCharacters(s).Concat(new[]{s.Length}).ToArray();
    public static LetterRun[] Resolve(string text,LetterRun[] runs) {
        if(runs==null || runs.Length==0)return Array.Empty<LetterRun>();
        var ix=Index(text);
        int end=0;
        var result=new List<LetterRun>();
        foreach(var r in runs.OrderBy(x=>x.start)) {
            if(r.start<end || r.length<1 || r.start>ix.Length-1-r.length || r.size!=0 && (r.size<6 || r.size>160) ||
                !string.IsNullOrEmpty(r.color) && (r.color.Length!=6 || !r.color.All(Uri.IsHexDigit)))
                throw new ArgumentException("文字の範囲・重複・色・サイズを確認してください。先頭は0、改行は1文字です。");
            end=r.start+r.length;
            result.Add(new LetterRun{start=ix[r.start],length=ix[end]-ix[r.start],size=r.size,color=r.color??""});
        }
        return result.ToArray();
    }
    public static LetterRun[] Pack(string text,List<(int size,string color)> styles) {
        var ix=Index(text);
        var runs=new List<LetterRun>();
        for(int i=0;i<ix.Length-1;) {
            var value=styles[ix[i]];
            int j=i+1;
            while(j<ix.Length-1 && styles[ix[j]]==value)j++;
            if(value.size!=0 || value.color!="")runs.Add(new LetterRun{start=i,length=j-i,size=value.size,color=value.color});
            i=j;
        }
        return runs.ToArray();
    }
    // Plain text replacements outside the rich editor preserve unchanged
    // prefix/suffix and inherit the first replaced character's formatting.
    public static LetterRun[] Rebase(string before,string after,LetterRun[] runs) {
        before=Lines(before);after=Lines(after);
        if(before==after || runs.Length==0)return runs;
        var styles=Enumerable.Repeat((0,""),before.Length).ToList();
        foreach(var r in Resolve(before,runs))
            for(int i=r.start;i<r.start+r.length;i++)styles[i]=(r.size,r.color);
        int p=0,s=0,n=Math.Min(before.Length,after.Length);
        while(p<n && before[p]==after[p])p++;
        while(s<n-p && before[before.Length-1-s]==after[after.Length-1-s])s++;
        var value=p+s<before.Length?styles[p]:p>0?styles[p-1]:(0,"");
        styles.RemoveRange(p,before.Length-p-s);
        styles.InsertRange(p,Enumerable.Repeat(value,after.Length-p-s));
        return Pack(after,styles);
    }
}

sealed class RichCardText : RichTextBox {
    public static readonly string[] Palette={"FFFFFF","161B25","DE233C","FF7951","FFD043","9AE268","00AC7D","28DCED","3086FF","AD75FF","FF66B0","99613D"};
    // Non-integral default and translucent automatic ink distinguish inherited
    // formatting from an explicit choice of the same visible size or color.
    const double AutoSize=15.25;
    readonly ComboBox sizes=Choices(new[]{"標準","8","10","12","14","16","18","20","23","26","28","32","36","40","48","56","64","72","80","96","120","160"});
    readonly Button color;
    bool syncing;
    public readonly FrameworkElement Toolbar;
    static SolidColorBrush InkFor(string hex)=>new((Color)ColorConverter.ConvertFromString("#"+hex));
    static string Hex(object v)=>v is SolidColorBrush b && b.Color.A==255?b.Color.ToString().Substring(3):"";
    static int Units(double size)=>size==AutoSize?0:(int)Math.Round((size-7)*3);
    static double EditorSize(int units)=>7+units/3d;
    public RichCardText(bool title) {
        AcceptsReturn=true;IsInactiveSelectionHighlightEnabled=true;
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        Margin=new Thickness(3);Padding=new Thickness(6,4,6,4);
        BorderBrush=InkFor("B9C9D7");Background=Brushes.White;
        Foreground=new SolidColorBrush(Color.FromArgb(254,32,49,69));FontSize=AutoSize;
        MinHeight=40;MaxHeight=title?106:178;
        if(!title)Height=147;
        var p=new Style(typeof(Paragraph));
        p.Setters.Add(new Setter(Block.MarginProperty,new Thickness(0)));
        Resources.Add(typeof(Paragraph),p);
        DataObject.AddPastingHandler(this,(_,e)=>{
            if(e.DataObject.GetDataPresent(DataFormats.UnicodeText))e.FormatToApply=DataFormats.UnicodeText;
            else e.CancelCommand();
        });
        AllowDrop=false;
        void Set(DependencyProperty property,object value) {
            Focus();
            Selection.ApplyPropertyValue(property,value);
            Sync();
        }
        void Pick() {
            using var dialog=new System.Windows.Forms.ColorDialog{FullOpen=true,AnyColor=true};
            var hex=Hex(Selection.GetPropertyValue(TextElement.ForegroundProperty));
            if(hex!="")dialog.Color=System.Drawing.ColorTranslator.FromHtml("#"+hex);
            if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK)
                Set(TextElement.ForegroundProperty,InkFor(dialog.Color.ToArgb().ToString("X8").Substring(2)));
        }
        color=Btn("その他の色",Pick);
        color.ToolTip="カラーパレットから選択";
        var clear=Btn("解除",()=>{Focus();Selection.ClearAllProperties();Sync();});
        clear.ToolTip="選択した文字を基本の色とサイズに戻す";
        sizes.IsEditable=true;sizes.IsTextSearchEnabled=false;sizes.Width=68;
        sizes.ToolTip="選択した文字のサイズ（6～160）。数字を入力して Enter でも指定できます。";
        void SetSize(string s) {
            if(s=="標準")Set(TextElement.FontSizeProperty,AutoSize);
            else if(int.TryParse(s,out int n) && n>=6 && n<=160)Set(TextElement.FontSizeProperty,EditorSize(n));
            else throw new ArgumentException("サイズは6～160で入力してください。");
        }
        sizes.DropDownClosed+=(_,__)=>{if(!syncing && sizes.SelectedItem is string s)Guard(()=>SetSize(s));};
        sizes.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter && !sizes.IsDropDownOpen){e.Handled=true;Guard(()=>SetSize(sizes.Text));}};
        var colors=Cells(Palette.Length);
        foreach(string hex in Palette) {
            var b=Btn("",()=>Set(TextElement.ForegroundProperty,InkFor(hex)));
            b.Background=InkFor(hex);b.ToolTip="#"+hex;b.MinHeight=0;b.Height=20;b.Padding=new Thickness();b.Margin=new Thickness(1);
            colors.Children.Add(b);
        }
        var dark=Btn("◐",()=>{
            bool dim=Background==Brushes.White;
            Background=dim?Slate:Brushes.White;
            Document.Foreground=Foreground=dim?new SolidColorBrush(Color.FromArgb(254,240,245,252)):
                new SolidColorBrush(Color.FromArgb(254,32,49,69));
        });
        dark.ToolTip="入力欄の背景だけを切り替える（白文字の確認用）";
        foreach(var b in new[]{color,clear,dark}){b.FontSize=12;b.Padding=new Thickness(5,2,5,2);b.Margin=new Thickness(2);}
        Toolbar=Col(Docked(color,left:sizes,right:Row(clear,dark)),colors);
        SelectionChanged+=(_,__)=>Sync();
    }
    void Sync() {
        if(syncing || color==null)return;
        syncing=true;
        try {
            var s=Selection.GetPropertyValue(TextElement.FontSizeProperty);
            sizes.Text=s is double n?Units(n)==0?"標準":Units(n).ToString():"";
            string hex=Hex(Selection.GetPropertyValue(TextElement.ForegroundProperty));
            color.BorderBrush=hex==""?Brushes.LightGray:InkFor(hex);
            color.BorderThickness=new Thickness(1,1,1,4);
            color.ToolTip=hex==""?"カラーパレットから選択":"#"+hex+"　カラーパレットから選択";
        } finally {syncing=false;}
    }
    public void LoadText(string text,LetterRun[] runs) {
        text=LetterRun.Lines(text);
        var para=new Paragraph{Margin=new Thickness(0)};
        void Append(string s,LetterRun style) {
            var rows=s.Split('\n');
            for(int i=0;i<rows.Length;i++) {
                if(i>0)para.Inlines.Add(new LineBreak());
                if(rows[i]=="")continue;
                var run=new Run(rows[i]);
                if(style!=null && style.size>0)run.FontSize=EditorSize(style.size);
                if(!string.IsNullOrEmpty(style?.color))run.Foreground=InkFor(style.color);
                para.Inlines.Add(run);
            }
        }
        int pos=0;
        foreach(var r in LetterRun.Resolve(text,runs)) {
            Append(text.Substring(pos,r.start-pos),null);
            Append(text.Substring(r.start,r.length),r);
            pos=r.start+r.length;
        }
        Append(text.Substring(pos),null);
        Document=new FlowDocument(para){PagePadding=new Thickness(0),FontSize=AutoSize,Foreground=Foreground};
        Sync();
    }
    public void ReadText(out string text,out LetterRun[] runs) {
        var s=new StringBuilder();
        var values=new List<(int,string)>();
        const LogicalDirection dir=LogicalDirection.Forward;
        for(var p=Document.ContentStart;p!=null;p=p.GetNextContextPosition(dir)) {
            var context=p.GetPointerContext(dir);
            if(context==TextPointerContext.Text) {
                string part=LetterRun.Lines(p.GetTextInRun(dir));
                s.Append(part);
                var element=(TextElement)p.Parent;
                var style=(Units(element.FontSize),Hex(element.Foreground));
                values.AddRange(Enumerable.Repeat(style,part.Length));
            } else if(context==TextPointerContext.ElementStart && p.GetAdjacentElement(dir) is LineBreak ||
                      context==TextPointerContext.ElementEnd && p.Parent is Paragraph) {
                s.Append('\n');values.Add((0,""));
            }
        }
        if(s.Length>0 && s[s.Length-1]=='\n'){s.Length--;values.RemoveAt(values.Count-1);}
        text=s.ToString();runs=LetterRun.Pack(text,values);
    }
}
#endif
