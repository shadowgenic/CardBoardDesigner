#if MURDER_BOARD
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Collections.Generic.Dictionary<string,object>;
using Kind=MurderBoard.CardFontBox.FieldKind;

namespace MurderBoard;

sealed partial class Editor {
    object FontTool(D a) {
        string op=a.Need("action");
        object Describe(FontFamily f)=>new{family=f.Source,name=CardFontBox.Display(f)};
        if(op=="list") {
            string query=a.Get("query");
            var matches=CardFontBox.Installed.Where(f=>f.FamilyNames.Values.Concat(new[]{f.Source})
                .Any(n=>n.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)).OrderBy(CardFontBox.Display).ToArray();
            return new{total=matches.Length,fonts=matches.Skip(a.Int("skip")).Take(a.Int("limit",100)).Select(Describe)};
        }
        bool persisted=false;
        if(op=="select" || op=="preview") {
            var family=CardFontBox.Find(a.Need("family"))??throw new ArgumentException("未インストールのフォントです。");
            if(op=="preview") {
                var sample=new FormattedText(a.Get("sample","夜明けの手紙　あいうえお　ABC 123"),
                    CultureInfo.GetCultureInfo("ja-JP"),FlowDirection.LeftToRight,
                    new Typeface(family,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),
                    a.Int("size",32),UI.Ink,1){MaxTextWidth=960,MaxTextHeight=480};
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen()) {
                    dc.DrawRectangle(Brushes.White,null,new Rect(0,0,992,512));
                    dc.DrawText(sample,new Point(16,16));
                }
                var bitmap=new RenderTargetBitmap(992,(int)Math.Ceiling(sample.Height)+32,96,96,PixelFormats.Pbgra32);
                bitmap.Render(visual);replyImage=bitmap;
                return Describe(family);
            }
            var kind=(Kind)Enum.Parse(typeof(Kind),a.Need("target"),true);
            persisted=CardFontBox.SelectFont(kind,family.Source,a.On("persist"));
        }
        return new{title=CardFontBox.Initial(Kind.Title),body=CardFontBox.Initial(Kind.Body),free=CardFontBox.Initial(Kind.Free),
            recent=CardFontBox.Recent().Select(Describe),standard=CardFontBox.Standard(),persisted};
    }

    object TextPreview(CardDesign d,D a) {
        string target=a.Get("textTarget","body");
        var label=target=="label"?d.labels[LabelIndex(a,d.labels.Length)]:null;
        string text=label?.text??(target=="title"?d.title:d.body);
        var runs=label?.runs??(target=="title"?d.titleRuns:d.bodyRuns);
        var box=new RichCardText(target=="title"){Height=double.NaN,MaxHeight=2048,Margin=new Thickness()};
        box.LoadText(text,runs);box.SetDark(a.On("dark"));
        box.Measure(new Size(544,2048));
        int height=(int)Math.Ceiling(box.DesiredSize.Height);
        box.Arrange(new Rect(0,0,544,height));box.UpdateLayout();
        var bitmap=new RenderTargetBitmap(544,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(box);replyImage=bitmap;
        return new{target,text,runs,dark=a.On("dark")};
    }
    static int LabelIndex(D edit,int count) {
        int index=edit.Int("index",-1);
        if(index<0 || index>=count)throw new ArgumentException("自由配置の文字の index は0始まりで指定してください。");
        return index;
    }
    static void EditLabels(CardDesign d,D[] edits) {
        if(edits.Length==0)return;
        var labels=d.labels.ToList();
        foreach(var edit in edits) {
            string op=edit.Need("action");
            int i=op=="add"?labels.Count:LabelIndex(edit,labels.Count);
            if(op=="delete"){labels.RemoveAt(i);continue;}
            var label=op switch {
                "add"=>new FreeLabel{text="テキスト",typeface=CardFontBox.Initial(Kind.Free,d.titleFont)},
                "duplicate"=>labels[i].Duplicate(),_=>labels[i]
            };
            if(edit.ContainsKey("preset"))label.finish=TextFinish.Preset(edit.Int("preset"));
            if(edit.ContainsKey("copyFinish"))label.finish=Json.Copy(edit.Get("copyFinish")=="title"?d.titleFinish:d.bodyFinish);
            var fields=edit.Obj("fields");
            if(fields.ContainsKey("text") && !fields.ContainsKey("runs"))
                label.runs=LetterRun.Rebase(label.text,fields.Get("text"),label.runs);
            label=Mcp.Patch(label,fields);
            label.x+=edit.Num("dx");label.y+=edit.Num("dy");
            if(label.x<0 || label.x>100 || label.y<0 || label.y>100)
                throw new ArgumentException("自由配置の中心は0～100%の範囲です。");
            if(op is "add" or "duplicate")labels.Add(label);
            else labels[i]=label;
        }
        d.labels=labels.ToArray();
    }
    static void EditText(CardDesign d,D[] edits) {
        foreach(var edit in edits) {
            switch(edit.Need("target")) {
                case "title":EditRange(ref d.title,ref d.titleRuns,edit);break;
                case "body":EditRange(ref d.body,ref d.bodyRuns,edit);break;
                case "label":
                    var l=d.labels[LabelIndex(edit,d.labels.Length)];
                    EditRange(ref l.text,ref l.runs,edit);break;
            }
        }
    }
    // Offsets seen by MCP count text elements, including a single element for a newline.
    static void EditRange(ref string text,ref LetterRun[] runs,D edit) {
        text=LetterRun.Lines(text);
        var ix=LetterRun.Index(text);
        int start=edit.Int("start"),length=edit.Int("length",ix.Length-1-start);
        if(start>=ix.Length || length<0 || length>ix.Length-1-start)
            throw new ArgumentException("文字の範囲が文面を超えています。");
        int begin=ix[start],end=ix[start+length];
        var styles=LetterRun.Expand(text,runs);
        if(edit.ContainsKey("text")) {
            string insert=LetterRun.Lines(edit.Get("text"));
            var inherited=length>0?styles[begin]:begin>0?styles[begin-1]:(0,"",false,false,false);
            styles.RemoveRange(begin,end-begin);
            styles.InsertRange(begin,Enumerable.Repeat(inherited,insert.Length));
            text=text.Remove(begin,end-begin).Insert(begin,insert);
            end=begin+insert.Length;
        }
        if(edit.Int("size") is >0 and <6)throw new ArgumentException("文字サイズは0（標準）または6～160です。");
        string toggle=edit.Get("toggle");
        bool on=false;
        if(toggle!="") {
            if(edit.ContainsKey(toggle))throw new ArgumentException("同じ書式に toggle と値を同時に指定できません。");
            for(int i=begin;i<end;i++) {
                var s=styles[i];
                if(text[i]!='\n' && !(toggle=="bold"?s.bold:toggle=="underline"?s.underline:s.strike)){on=true;break;}
            }
        }
        for(int i=begin;i<end;i++) {
            if(text[i]=='\n' || edit.On("clear"))styles[i]=(0,"",false,false,false);
            if(text[i]=='\n')continue;
            var s=styles[i];
            styles[i]=(edit.Int("size",s.size),edit.Get("color",s.color),
                toggle=="bold"?on:edit.On("bold",s.bold),toggle=="underline"?on:edit.On("underline",s.underline),
                toggle=="strikethrough"?on:edit.On("strikethrough",s.strike));
        }
        runs=LetterRun.Pack(text,styles);
    }
}
#endif
