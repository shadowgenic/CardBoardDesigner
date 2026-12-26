#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MurderBoard;

// The recipe belongs to the authoring project. The game sees only the finished PNG.
sealed class CardDesign {
    public string title="",body="",image="",color="35518A";
    public int captionStyle;
    public static readonly string[] CaptionStyles={"【カード名】","「カード名」","『カード名』","〈カード名〉","［カード名］","カード名（記号なし）","カード名なし（本文のみ）"};
    public string Caption() {
        var name=LetterRun.Lines(title).Replace("\n","").Trim();
        var text=LetterRun.Lines(body).Trim();
        if(name=="" || captionStyle==6)return text;
        if(captionStyle>=0 && captionStyle<5)name=CaptionStyles[captionStyle].Replace("カード名",name);
        return text==""?name:name+"\n"+text;
    }
    public string MergeCaption(string current,string previous,bool force=false,bool renameOnly=false) {
        string next=Caption();
        if(force)return next;
        current=LetterRun.Lines(current??"");
        // Replace only an intact block at a line boundary. Keep all manually entered lines above it.
        if(!string.IsNullOrEmpty(previous)) {
            if(current==previous)return next;
            if(current.EndsWith("\n"+previous,StringComparison.Ordinal)) {
                string prefix=current.Substring(0,current.Length-previous.Length-1);
                return next==""?prefix:prefix+"\n"+next;
            }
        }
        if(renameOnly || next=="" || current==next || current.EndsWith("\n"+next,StringComparison.Ordinal))return current;
        if(string.IsNullOrWhiteSpace(current))return next;
        return current+(current.EndsWith("\n",StringComparison.Ordinal)?"":"\n")+next;
    }
    public LetterRun[] titleRuns=Array.Empty<LetterRun>(),bodyRuns=Array.Empty<LetterRun>();
    public int style,seed=137,brightness=35,symmetry,size,font,letter=23,top=23,bottom=13,margin=12;
    public int nativeWidth,nativeHeight;
    // Missing frame denotes a pre-customization recipe. Keep its original artwork.
    public int frame=8,motif,placement,pattern,heading,density=65,strength=28;
    // A missing layout identifies previously published blank faces with a seal.
    public int interior=-1,family,complexity=50;
    public int surface,shade=48;
    public int rimScale=100,titleX=50,titleY=50,bodyX=12,lineSpacing=148;
    public bool manualText,expandedPatterns;
    public ColorRamp ramp=new();
    public CardMotion motion=new();
    public MotifLayer stamp=new();
    public CardDesign Copy(){
        var copy=Json.Copy(this);
        copy.stamp.Art=stamp.Art;
        return copy;
    }
    public FreeLabel[] labels=Array.Empty<FreeLabel>();
    public bool symmetryChosen;
    public string accent="";
    public int titleSize;
    public string titleFont="",bodyFont="";
    public TextFinish titleFinish=new(),bodyFinish=new();
    public static readonly string[] Frames={"おまかせ","くっきり太枠","細い二重線","透かしレース","飾り窓","アールデコ","枠なし","細密な金細工","従来のデザイン","波打つ銀縁","花弁の緞帳","聖堂アーチ","水晶の切子","羽根の回廊","古書の箔押し","資料罫","危険帯","フィルム","航空便","切手目打ち","半券","レースの滴","つなぎ鎖","線路","竹垣","矢絣","目盛り","二重らせん","端子","列柱","菱の象嵌","扇の連なり","縄目","マイク","加速ライン","ハート","音量メーター","リボン","真珠"};
    public static readonly string[] Motifs={"おまかせ","花と蔓草","宝石と鎖","星と軌道","扇と幾何","インクと亀裂","テーマの紋章","なし","巻き葉の銀細工","百合の紋飾り","茨と薔薇","天使の羽根","雫の宝飾","三つ葉の結び","クリップ","指紋","錠前","封筒","帽子","スペード","桜","提灯","鳥居","学帽","心電図","フラスコ","羅針盤","列車","鍵","仮面","押し葉","チップ","マイク","コントローラー","リボン","ハートとローター","ハート","音符","ネコ","犬","肉球","牛","山","針葉樹","山荘","うさぎ","翼と光輪","教会","悪魔","燭台","サッカーボール","ラグビーボール","野球ボール","バスケットボール","観覧車","イコライザー"};
    public static readonly string[] Placements={"おまかせ","四隅に集中","上下に飾る","左右に飾る","縁を一周","散りばめる"};
    public static readonly string[] Patterns={"おまかせ","無地","小さなモチーフ","唐草ダマスク","青海波","星の砂","幾何タイル","彫刻の細線","砂金の粒","薔薇の壁紙","組み紐格子","月と星座","羽根の織物","水晶のモザイク","便箋","ドット","方眼","活字の列","擦り傷","二重菱","スート","麻の葉","タータン","木目","六芒星","蜂の巣","さざ波","七宝","山形","小枝","星図","回路","流れ星と音符","ゲームボタン","編み上げ","ハートとローター","五線譜","ダイヤの光","ネコ柄","骨","足跡","牧柵","稜線","針葉樹林","丸太","三日月","天使の翼","尖頭窓","業火","逆五芒星","ピッチ","赤黒の縦縞","縫い目","コート","フラッグ","イコライザー","雪山の稜線","森のシルエット","山荘の灯り","丘の牧場","音の波","スピードバー"};
    public static readonly string[] Surfaces={"標準","ベルベット","天窓の光","夕映え","羊皮紙","星雲","月明かり"};
    public static readonly string[] Headings={"おまかせ","細い飾り罫","リボンの帯","銘板","文字のみ","余白見出し"};
    public static readonly string[] Interiors={"なし","中央に配置","全体にランダム","中央＋ランダム","空欄時に紋章"};
    public static readonly string[] Families={"おまかせ","粒子系","枠系","紐系","花と葉","星と結晶","テーマの紋章","クリップ","指紋","錠前","封筒","帽子","スペード","桜","提灯","鳥居","学帽","心電図","フラスコ","羅針盤","列車","鍵","仮面","押し葉","チップ","マイク","コントローラー","リボン","ハートとローター","ハート","音符","ネコ","犬","肉球","牛","山","針葉樹","山荘","うさぎ","翼と光輪","教会","悪魔","燭台","サッカーボール","ラグビーボール","野球ボール","バスケットボール","観覧車","イコライザー"};
    public static string Accent(int style)=>style switch {
        2=>"59F7FF",5=>"FFF8F2",7=>"71FFBB",9=>"9FF9EE",10=>"D5B4CB",13 or 17=>"C9EBFF",3=>"F6AC6D",
        20=>"78BDFF",21=>"D83246",22=>"FF389B",>=DesignCollection.Start=>DesignCollection.Themes[style-DesignCollection.Start].accent,_=>"F7D58A"};
    public bool centered,plain,white;
    public const int OriginalSize=7;
    public static readonly (int w,int h)[] Sizes={(640,480),(480,640),(448,640),(640,640),(960,540),(1280,960),(960,1280),(0,0),(896,600)};
    public static readonly string[] Fonts={"Yu Mincho","Yu Gothic","BIZ UDPGothic","MS Gothic","UD Digi Kyokasho N-B","Meiryo","BIZ UDMincho","MS Mincho","Yu Gothic UI","Segoe UI","Georgia"};
    public static readonly string[] Styles=new[]{"カードゲーム","ファンタジー","SF","スチームパンク","和風","可愛い系","ロココ調","レトロゲーム・ピクセル","中華","海",
        "ゴシック","アールデコ","森と草花","星座・天体","探偵・ミステリー","ステンドグラス","古代エジプト","雪と氷","魔法陣","クラシック書籍",
        "Fluent（シンプル）","ホラー","ネオン"}.Concat(DesignCollection.Themes.Select(t=>t.name)).ToArray();
    public static readonly string[] Colors=new[]{"35518A","1D695D","16577B","704534","782747","ED90AA","996180","46369B","AC2C28","06658A",
        "44213F","214B50","466C3C","212864","604638","334B90","226F71","5285B7","592B91","783D34","3378D4","A0182C","03E7F5"}.Concat(DesignCollection.Themes.Select(t=>t.color)).ToArray();
    public static readonly int[] Light=new[]{32,33,18,32,85,92,88,20,46,35,16,19,85,15,81,28,40,90,18,91,98,7,4}.Concat(DesignCollection.Themes.Select(t=>t.light)).ToArray();
    public static readonly int[] Type=new[]{1,0,2,0,0,4,0,3,0,1,0,0,0,0,0,1,0,1,0,0,1,0,2}.Concat(DesignCollection.Themes.Select(t=>t.font)).ToArray();
    public static readonly int[] Samples=new[]{22435,21719,18937,24041,16860,22915,17220,22834,22410,20665,18564,16114,16044,20344,17172,19342,23826,21727,18594,23999,16712,17505,19278}.Concat(DesignCollection.Themes.Select((t,i)=>30001+193*i)).ToArray();
    public (int w,int h) Dimensions()=>size==OriginalSize?(nativeWidth,nativeHeight):Sizes[size];
    public void Rename(string name) {
        titleRuns=LetterRun.Rebase(title,name,titleRuns);
        title=name;
    }
    public CardDesign Reverse() {
        var d=Copy();
        d.title=d.body=d.image="";d.plain=false;
        d.titleRuns=d.bodyRuns=Array.Empty<LetterRun>();
        d.labels=Array.Empty<FreeLabel>();
        return d;
    }
}

sealed class DesignStore {
    readonly Project project;
    readonly string folder;
    const string Prefix="MurderCards/";
    public DesignStore(Project p) {
        project=p;folder=Path.Combine(p.AuthorFolder,"CardDesigns");
    }
    public static bool Generated(string key)=>key!=null && key.StartsWith(Prefix,StringComparison.Ordinal) &&
        Guid.TryParseExact(key.Substring(Prefix.Length),"N",out _);
    string Recipe(string key)=>Path.Combine(folder,"Faces",key.Substring(Prefix.Length)+".json");
    public CardDesign Face(string key) {
        if(!Generated(key))return null;
        if(project.Designs.TryGetValue(key,out var embedded))return Json.Copy(embedded);
        string path=project.AuthorFile(Path.Combine("CardDesigns","Faces",key.Substring(Prefix.Length)+".json"));
        if(!File.Exists(path))return null;
        var d=Json.Read<CardDesign>(path);
        if(d.interior<0)d.interior=!d.plain && string.IsNullOrWhiteSpace(d.title) && string.IsNullOrWhiteSpace(d.body)?4:0;
        return d;
    }
    string Presets=>Path.Combine(folder,"Templates");
    IEnumerable<string> PresetFolders=>new[]{Presets,Path.Combine(project.LegacyFolder,"CardDesigns","Templates")}.Where(Directory.Exists);
    // Keep the original flat directory readable. Non-ASCII labels are stored inside
    // the recipe so that copying a template never requires a separate name index.
    string Named=>Path.Combine(Presets,"Named");
    sealed class TemplateInfo { public string templateName=""; }
    IEnumerable<(string name,string path)> NamedTemplates() {
        foreach(var path in PresetFolders.Select(p=>Path.Combine(p,"Named")).Where(Directory.Exists)
            .SelectMany(p=>Directory.EnumerateFiles(p,"*.json"))) {
            string name;
            try {name=Json.Read<TemplateInfo>(path)?.templateName;}
            catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException) {
                // A damaged preset must not prevent opening the editor for other designs.
                continue;
            }
            if(!string.IsNullOrWhiteSpace(name))yield return (name,path);
        }
    }
    public string[] Names()=>PresetFolders.SelectMany(p=>Directory.EnumerateFiles(p,"*.json"))
        .Select(Path.GetFileNameWithoutExtension).Concat(NamedTemplates().Select(t=>t.name))
        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s=>s).ToArray();
    public string Template(string name) {
        if(string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || name.EndsWith("."))
            throw new ArgumentException("デザインの保存名を確認してください。");
        string legacy=project.AuthorFile(Path.Combine("CardDesigns","Templates",name+".json"));
        if(FileNames.Portable(name) || File.Exists(legacy))return legacy;
        foreach(var t in NamedTemplates())if(string.Equals(t.name,name,StringComparison.OrdinalIgnoreCase))return t.path;
        return Path.Combine(Named,"Design_"+Guid.NewGuid().ToString("N")+".json");
    }
    public void SaveTemplate(string path,string name,CardDesign design,BitmapSource image) {
        StoreImage(design,image);
        if(Path.GetFileName(Path.GetDirectoryName(path))!="Named"){Project.SaveJson(path,design);return;}
        var recipe=Json.Parse<Dictionary<string,object>>(Json.Write(design));
        recipe["templateName"]=name;
        Project.SaveJson(path,recipe);
    }
    public string ImageFile(string id) {
        if(!Guid.TryParseExact(id,"N",out _))throw new InvalidDataException("デザインの元画像を確認してください。");
        return project.AuthorFile(Path.Combine("CardDesigns","Images",id+".png"));
    }
    public static BitmapSource LoadImage(string path) {
        using var input=File.OpenRead(path);
        var frame=BitmapFrame.Create(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
        frame.Freeze();return frame;
    }
    public static void Export(string path,BitmapSource image) {
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using var buffer=new MemoryStream();
        encoder.Save(buffer);
        File.WriteAllBytes(path,buffer.ToArray());
    }
    public void ResolveStamp(CardDesign design) {
        var s=design.stamp;
        if(s.Art==null && !string.IsNullOrEmpty(s.asset))s.Art=LoadImage(ImageFile(s.asset));
    }
    public void StoreImage(CardDesign design,BitmapSource image) {
        var s=design.stamp;
        if(s.Art!=null && string.IsNullOrEmpty(s.asset)) {
            string file=Guid.NewGuid().ToString("N");
            Export(ImageFile(file),s.Art);
            s.asset=file;
        }
        if(image==null || !string.IsNullOrEmpty(design.image))return;
        string id=Guid.NewGuid().ToString("N");
        Export(ImageFile(id),image);
        design.image=id;
    }
    public string Publish(CardDesign design,BitmapSource image) {
        // A new revision leaves every duplicate, saved board and undo snapshot intact.
        ResolveStamp(design);
        var bitmap=CardArt.Render(design,image);
        StoreImage(design,image);
        string key=Prefix+Guid.NewGuid().ToString("N");
        string path=Path.Combine(project.AuthorFolder,key+".png");
        Project.SaveJson(Recipe(key),design);
        Export(path,bitmap);
        project.Images.Add(key,new Asset(path,1));
        return key;
    }
    public string NextCaption(Card card,bool front,CardDesign design,bool force,bool fromCaption) {
        var old=Face(front?card.args["frontImage"]:card.back);
        var field=front?"frontCaption":"backCaption";
        var current=card.args[field];
        return design.MergeCaption(current,old?.Caption()??(fromCaption?current:null),force);
    }
    public void ApplyFace(Card card,bool front,string key,CardDesign design,bool force=false,bool fromCaption=false,bool autoCaption=true) {
        if(autoCaption)card.args[front?"frontCaption":"backCaption"]=NextCaption(card,front,design,force,fromCaption);
        if(front)card.args["frontImage"]=key;
        else card.back=key;
    }
    public void RenameFace(Card card,bool front,string previous,string current,bool updateCaption=true) {
        string key=front?card.args["frontImage"]:card.back;
        if(!Generated(key) || string.IsNullOrWhiteSpace(previous) || previous==current || string.IsNullOrWhiteSpace(current))return;
        var d=Face(key);
        if(d==null || d.title!=previous)return;
        var before=d.Caption();
        d.Rename(current);
        string updated=Publish(d,string.IsNullOrEmpty(d.image)?null:LoadImage(ImageFile(d.image)));
        var field=front?"frontCaption":"backCaption";
        if(updateCaption)card.args[field]=d.MergeCaption(card.args[field],before,renameOnly:true);
        if(front)card.args["frontImage"]=updated;
        else card.back=updated;
    }
}

sealed partial class CardArt {
    readonly CardDesign d;
    readonly double w,h;
    readonly DrawingContext g;
    readonly Random rng;
    readonly Color main,deep,paper,gold,shine;
    readonly Brush ink,edge,metal,dark,glow;
    int Style=>d.style;
    bool Tech=>Style is 2 or 7 or 11 or 15 or 16;
    static Color Hex(string value)=>(Color)ColorConverter.ConvertFromString("#"+value);
    static Color Mix(Color a,Color b,double t)=>Color.FromRgb((byte)(a.R+(b.R-a.R)*t),(byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t));
    static Brush Solid(Color c)=>new SolidColorBrush(c);
    static Pen Stroke(Brush b,double t)=>b==null?null:new Pen(b,t){LineJoin=PenLineJoin.Round};
    void Line(Brush b,double t,double x,double y,double x2,double y2)=>g.DrawLine(Stroke(b,t),new Point(x,y),new Point(x2,y2));
    void Dot(double x,double y,double r,Brush fill,Brush outline=null,double t=1)=>g.DrawEllipse(fill,Stroke(outline,t),new Point(x,y),r,r);
    // Only fixed vector motifs pass through here. Reuse their geometry when tiling.
    static readonly Dictionary<string,Geometry> shapes=new();
    void PathShape(string path,Brush fill,Brush outline=null,double t=1) {
        if(!shapes.TryGetValue(path,out var shape)) {
            shape=Geometry.Parse(path);shape.Freeze();shapes.Add(path,shape);
        }
        g.DrawGeometry(fill,Stroke(outline,t),shape);
    }
    void Turn(double degrees,double x=0,double y=0)=>g.PushTransform(new RotateTransform(degrees,x,y));
    void Move(double x,double y)=>g.PushTransform(new TranslateTransform(x,y));
    void Scale(double x,double y)=>g.PushTransform(new ScaleTransform(x,y));
    void Pop(int n=1){while(n-->0)g.Pop();}
    void Ring(int n,double x,double y,Action<int> draw) {
        Move(x,y);
        for(int i=0;i<n;i++){Turn(i*360d/n);draw(i);Pop();}
        Pop();
    }
    void Gem(double x,double y,double r,Brush fill) {
        Move(x,y);Scale(r,r);PathShape("M0,-1 L.68,0 0,1 -.68,0 Z",fill);Pop(2);
    }
    Geometry Border(double inset) {
        double x=inset,y=inset,r=w-x,b=h-y;
        double radius=Style switch {5=>38,6 or 12 or 9=>25,7=>0,19=>4,_=>12};
        if(!Tech && Style!=0 && Style!=10)return new RectangleGeometry(new Rect(x,y,r-x,b-y),radius,radius);
        double c=Style==7?8:Style==2?27:16;
        return Geometry.Parse(FormattableString.Invariant($"M{x+c},{y} H{r-c} L{r},{y+c} V{b-c} L{r-c},{b} H{x+c} L{x},{b-c} V{y+c} Z"));
    }
    CardArt(CardDesign design,DrawingContext dc,double width,double height) {
        d=design;g=dc;w=width;h=height;rng=new Random(d.seed);
        main=Hex(d.color);deep=Mix(main,Hex("050917"),.75);
        var accent=Style switch {2=>"59F7FF",5=>"FFF8F2",7=>"71FFBB",9=>"9FF9EE",10=>"D5B4CB",13 or 17=>"C9EBFF",3=>"F6AC6D",21=>"EA7983",22=>d.color,_=>"F7D58A"};
        if(d.frame!=8)accent=string.IsNullOrEmpty(d.accent)?CardDesign.Accent(Style):d.accent;
        gold=Hex(accent);shine=Mix(gold,Colors.White,.67);
        paper=d.brightness<55?Mix(deep,main,d.brightness/75d):Mix(main,Hex("FFFCF2"),.48+(d.brightness-55)/95d);
        if(d.frame!=8 && Style==22)paper=Mix(paper,Hex("060519"),.66);
        if(d.frame!=8 && d.surface!=0)paper=Mix(main,d.brightness<50?Colors.Black:Colors.White,Math.Abs(d.brightness-50)/50d);
        dark=Solid(deep);glow=Solid(shine);metal=Solid(gold);
        bool light=(Style!=22 || d.surface!=0) && paper.R*.299+paper.G*.587+paper.B*.114>147;
        ink=d.plain?(d.white?Brushes.White:Solid(Hex("171920"))):light?dark:Solid(Hex("FFFCF3"));
        edge=light?Solid(Mix(main,deep,.32)):metal;
    }
    public static BitmapSource Render(CardDesign design,BitmapSource image=null)=>Draw(design,image,1);
    public static BitmapSource Thumbnail(CardDesign design,BitmapSource image) {
        var (width,height)=design.Dimensions();
        return Draw(design,image,Math.Min(1,450d/Math.Max(width,height)));
    }
    public static BitmapSource Sample(int style) {
        var design=new CardDesign{style=style,expandedPatterns=true,seed=CardDesign.Samples[style],frame=0,symmetry=style==21?4:0,titleSize=35,title="夜明けの手紙",body="引き出しの奥に、封の切られた手紙がある。\n\n「時計が六時を告げる前に、北の塔へ。」",
            font=CardDesign.Type[style],brightness=CardDesign.Light[style],color=CardDesign.Colors[style]};
        return Draw(design,null,.5);
    }
    public static BitmapSource BaseLayer(CardDesign design,BitmapSource image)=>Draw(design,image,1,false);
    static BitmapSource Draw(CardDesign design,BitmapSource image,double factor,bool includeLabels=true) {
        var (width,height)=design.Dimensions();
        if(width<1 || height<1 || width>4096 || height>4096 || Math.Max(width,height)>Math.Min(width,height)*6)
            throw new ArgumentException("カードの画像サイズを選んでください。元画像のまま使えるのは一辺4096px、縦横比6倍までです。");
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()) {
            double unit=Math.Min(width,height)/480d;
            dc.PushTransform(new ScaleTransform(unit*factor,unit*factor));
            new CardArt(design,dc,width/unit,height/unit){pixelScale=unit*factor}.Paint(image);
            if(includeLabels)foreach(var label in design.labels) {
                dc.PushTransform(new TranslateTransform(width/unit*label.x/100,height/unit*label.y/100));
                dc.DrawDrawing(FreeTextDrawing(design,label,unit*factor));
                dc.Pop();
            }
            dc.Pop();
        }
        var result=new RenderTargetBitmap((int)(width*factor),(int)(height*factor),96,96,PixelFormats.Pbgra32);
        result.Render(visual);result.Freeze();return result;
    }
    void Paint(BitmapSource image) {
        if(d.frame!=8 && !d.plain) {Decorate(image);return;}
        if(d.plain && image!=null) {
            g.DrawImage(image,new Rect(0,0,w,h));
        } else if(Style>=20) {
            Modern(image);
        } else {
            g.PushClip(Border(0));
            var gradient=new RadialGradientBrush(Mix(main,Colors.White,.16),deep);
            gradient.RadiusX=.68;gradient.RadiusY=.72;
            g.DrawRectangle(gradient,null,new Rect(0,0,w,h));
            g.DrawGeometry(null,Stroke(metal,2),Border(5));
            g.DrawGeometry(null,Stroke(Solid(main),9),Border(15));
            g.DrawGeometry(null,Stroke(glow,1),Border(21));
            g.DrawGeometry(Solid(paper),Stroke(metal,2),Border(30));
            g.PushClip(Border(32));
            if(image!=null) {
                g.DrawImage(image,new Rect(0,0,w,h));
                g.DrawRectangle(Solid(Color.FromArgb(147,paper.R,paper.G,paper.B)),null,new Rect(0,0,w,h));
            }
            g.PushOpacity(.052);
            Texture();Pop();
            if(!string.IsNullOrWhiteSpace(d.body) && Style is 0 or 2 or 3 or 8 or 9 or 13 or 14 or 16 or 18) {
                g.PushOpacity(.052);
                Emblem(w/2,h*.56,111,edge);
                if(Style is 13 or 18) {
                    Dot(w/2,h*.56,128,null,edge,2);
                    Ring(48,w/2,h*.56,i=>Line(edge,2,0,120,0,i%4==0?138:129));
                }
                Pop();
            }
            Pop();
            // Four corner placements with mirrored or paired rotations. A point
            // reflection uses the opposite corner's motif without mirroring it.
            int variant=rng.Next(3);
            for(int i=0;i<4;i++) {
                bool right=i%2==1, lower=i>=2;
                Move(right?w:0,lower?h:0);Scale(right?-1:1,lower?-1:1);
                bool second=d.symmetry==1?right!=lower:d.symmetry==2 && lower;
                int v=second?(variant+1)%3:variant;
                if(Style!=7) {
                    var cut=new Random(unchecked(d.seed*123+v*73));
                    double reach=cut.Next(47,96);
                    var shape=new StreamGeometry();
                    using(var c=shape.Open()){
                        c.BeginFigure(new Point(8,reach),true,true);
                        c.LineTo(new Point(8,18),true,false);c.LineTo(new Point(18,8),true,false);
                        c.LineTo(new Point(reach,8),true,false);
                        var k=cut.Next(19,48);
                        if(Tech)c.LineTo(new Point(k,k),true,false);
                        else c.QuadraticBezierTo(new Point(k/2,k/2),new Point(8,reach),true,true);
                    }
                    g.DrawGeometry(Solid(Mix(deep,main,.34)),Stroke(metal,1.25),shape);
                }
                Corner(v);
                Pop(2);
            }
            var spacing=Style==7?16:rng.Next(18,32);
            for(int i=0;i<4;i++) {
                double length=i%2==0?w:h;
                Move(w/2,h/2);Turn(i*90);Move(0,-(i%2==0?h:w)/2);
                for(int j=1;j*spacing<length/2-82;j++)foreach(int side in new[]{-1,1}) {
                    double x=side*j*spacing;
                    if(Style==7)g.DrawRectangle(metal,null,new Rect(x-3,12,6,6));
                    else if(Tech)Line(metal,2,x-5,18,x+1,12);
                    else if(Style is 3 or 5 or 6)Dot(x,15,3,glow,metal);
                    else Gem(x,15,j%3==0?5:3,metal);
                }
                Tracery(length,i);
                if(i%2==0) {
                    Dot(0,26,21,dark,metal,2);Dot(0,26,17,null,glow,.85);
                    Emblem(0,26,13,metal);
                } else Gem(0,15,8,glow);
                Pop(3);
            }
            Pop();
        }
        bool title=!string.IsNullOrWhiteSpace(d.title),body=!string.IsNullOrWhiteSpace(d.body);
        if(!d.plain && d.interior is >=1 and <=3) {
            SetupDecoration();
            Interior(title || body);
        }
        if(d.stamp.source>0){SetupDecoration();DrawParticles();}
        if(!body && !title) {
            if(d.plain || d.interior!=4)return;
            if(Style<20)Seal();
            else {
                Move(w/2,h/2);
                if(Style==20) {
                    Turn(-20);g.DrawRoundedRectangle(Solid(main),null,new Rect(-75,-62,110,138),21,21);
                    Turn(35);g.DrawRoundedRectangle(Solid(Mix(main,Colors.White,.52)),Stroke(glow,2),new Rect(-34,-71,110,138),21,21);
                } else if(Style==21) {
                    PathShape("M-107,0 Q0,-93 107,0 Q0,93 -107,0 Z",null,Solid(main),3);
                    Dot(0,0,43,Solid(main));Dot(0,0,24,dark);Dot(-9,-12,6,glow);
                } else Ring(3,0,0,_=>PathShape("M-79,-53 H79 L0,83 Z",null,Solid(main),3));
                Pop(Style==20?3:1);
            }
            return;
        }
        double margin=w*d.margin/100;
        double top=h*d.top/100,bottom=h*(1-d.bottom/100d);
        if(!d.plain) {
            margin=Math.Max(56,margin);top=Math.Max(58,top);bottom=Math.Min(h-55,bottom);
        }
        if(title && body) {
            double a=d.plain?Math.Max(4,top*.16):52;
            Letter(d.title,a,top-13,margin,Math.Min(41,d.letter+12),true);
            if(!d.plain) {
                Line(edge,1,margin,top-7,w/2-12,top-7);Line(edge,1,w/2+12,top-7,w-margin,top-7);
                if(Style==20)Dot(w/2,top-7,3,Solid(main));
                else if(Style==22)Line(Solid(Hex("FF389B")),3,w/2-8,top-7,w/2+8,top-7);
                else if(Style==3)Gear(w/2,top-7,9,edge);
                else if(Style==7)g.DrawRectangle(edge,null,new Rect(w/2-4,top-11,8,8));
                else if(Style==5)Emblem(w/2,top-7,10,edge);
                else Gem(w/2,top-7,7,edge);
            }
        }
        if(body)Letter(d.body,top+4,bottom,margin,d.letter,false);
        else Letter(d.title,d.plain?top:54,bottom,margin,Math.Min(58,d.letter+17),true);
    }
    void Modern(BitmapSource image) {
        g.PushClip(new RectangleGeometry(new Rect(0,0,w,h),Style==21?0:24,Style==21?0:24));
        var back=Style==22?Mix(paper,Hex("060519"),.66):paper;
        g.DrawRectangle(Solid(back),null,new Rect(0,0,w,h));
        if(image!=null){g.PushOpacity(.34);g.DrawImage(image,new Rect(0,0,w,h));Pop();}
        if(Style==20) {
            g.DrawRoundedRectangle(null,Stroke(Solid(Mix(main,paper,.5)),2),new Rect(1,1,w-2,h-2),23,23);
            g.DrawRoundedRectangle(null,Stroke(Solid(Mix(paper,Colors.White,.5)),1),new Rect(11,11,w-22,h-22),18,18);
        } else if(Style==22) {
            var rim=new Rect(18,18,w-36,h-36);
            foreach(int width in new[]{34,23,13,7,3}) {
                g.PushOpacity(width==3?1:1.6/width);
                g.DrawRoundedRectangle(null,Stroke(Solid(main),width),rim,18,18);Pop();
            }
            g.DrawRoundedRectangle(null,Stroke(Brushes.White,1),rim,18,18);
        }
        for(int i=0;i<4;i++) {
            bool right=i%2==1,lower=i>=2;
            Move(right?w:0,lower?h:0);Scale(right?-1:1,lower?-1:1);
            var noise=new Random(unchecked(d.seed*71+(d.symmetry==1 && right!=lower || d.symmetry==2 && lower?187:0)));
            if(Style==20) {
                double length=noise.Next(28,99);
                g.DrawRoundedRectangle(Solid(main),null,new Rect(28,25,length,5),2.5,2.5);
                Dot(37+length,27.5,2.5,Solid(Mix(main,paper,.6)));
            } else if(Style==21) {
                var red=Solid(main);
                for(int j=0;j<95;j++) {
                    double x=noise.NextDouble()*w/2, y=noise.NextDouble()*h/2;
                    g.PushOpacity(.16+noise.NextDouble()*.76);
                    Dot(x,noise.NextDouble()*26,noise.NextDouble()*4,red);
                    Dot(noise.NextDouble()*30,y,noise.NextDouble()*3,red);Pop();
                }
                for(int j=0;j<7;j++){
                    double x=noise.Next(10,(int)(w/2)),y=0;
                    for(int k=0;k<7;k++){
                        double nx=x+noise.Next(-12,12),ny=y+noise.Next(2,13);
                        Line(red,3.6-k*.55,x,y,nx,ny);
                        if(noise.Next(3)==0)Line(red,.65,nx,ny,nx+noise.Next(-24,24),ny+6);
                        x=nx;y=ny;
                    }
                }
            } else {
                var second=Solid(Hex("FF389B"));
                int length=noise.Next(52,134);
                foreach(int size in new[]{18,9,4,1}){
                    g.PushOpacity(size>4?.12:1);
                    var b=size==1?Brushes.White:second;
                    Line(b,size,36,70,36,51);Line(b,size,36,51,51,36);Line(b,size,51,36,length,36);Pop();
                }
            }
            Pop(2);
        }
        Pop();
    }
    void Letter(string text,double top,double bottom,double margin,double max,bool heading,Brush brush=null) {
        double space=w-margin*2;
        bool manual=d.manualText;
        if(manual) {
            if(heading) {
                top=0;bottom=h;space=w*(1-d.margin/50d);
                margin=w*d.titleX/100d-space/2;
            } else {
                top=h*d.top/100d;bottom=h*(1-d.bottom/100d);
                margin=w*d.bodyX/100d;space=w*(1-d.margin/100d)-margin;
            }
        }
        if(space<10 || bottom<=top)throw new ArgumentException("文字の余白を小さくしてください。");
        if(heading && d.titleSize>0)max=d.titleSize;
        var family=heading?d.titleFont:d.bodyFont;
        var fx=heading?d.titleFinish:d.bodyFinish;
        var weight=fx.weight switch {1=>FontWeights.Light,2=>FontWeights.Normal,3=>FontWeights.Bold,4=>FontWeights.Black,
            _=>heading?FontWeights.Bold:FontWeights.Normal};
        var type=new Typeface(new FontFamily(string.IsNullOrEmpty(family)?CardDesign.Fonts[d.font]:family),
            fx.italic?FontStyles.Italic:FontStyles.Normal,weight,FontStretches.Normal);
        text=LetterRun.Lines(text);
        var runs=LetterRun.Resolve(text,heading?d.titleRuns:d.bodyRuns);
        // A large word in one paragraph must not enlarge every other line.
        // Preserve the original single layout for uniform sizes and gradients.
        var blocks=new List<(string text,LetterRun[] runs,double height)>();
        int offset=0;
        foreach(string part in runs.Any(r=>r.size>0)?text.Split('\n'):new[]{text}) {
            int end=offset+part.Length;
            var local=runs.Where(r=>r.start<end && r.start+r.length>offset && part.Length!=0)
                .Select(r=>r.Slice(Math.Max(offset,r.start)-offset,Math.Min(r.start+r.length,end)-Math.Max(offset,r.start))).ToArray();
            var sized=local.Where(r=>r.size>0).ToArray();
            double height=sized.Select(r=>r.size).DefaultIfEmpty().Max();
            if(height==0 || sized.Sum(r=>r.length)<part.Length)height=Math.Max(max,height);
            blocks.Add((part,local,height));
            offset=end+1;
        }
        for(double size=max;size>=9;size--) {
            double total=0;
            var labels=new List<FormattedText>();
            foreach(var block in blocks) {
                var label=new FormattedText(block.text==""?" ":block.text,CultureInfo.GetCultureInfo("ja-JP"),
                    FlowDirection.LeftToRight,type,size,brush??ink,1.0){MaxTextWidth=space,TextAlignment=heading || d.centered?TextAlignment.Center:TextAlignment.Left,
                    LineHeight=block.height*size/max*(heading?1.27:d.lineSpacing/100d),Trimming=TextTrimming.None};
                foreach(var r in block.runs)r.Apply(label,size/max,weight);
                total+=label.Height;
                if(total>bottom-top || label.Width>space+.1)break;
                labels.Add(label);
            }
            if(labels.Count!=blocks.Count)continue;
            double y=manual?(heading?h*d.titleY/100d-total/2:top):heading||d.centered?(bottom+top-total)/2:top;
            for(int i=0;i<labels.Count;i++) {
                DrawLetter(labels[i],new Point(margin,y),fx,brush??ink,blocks[i].runs,weight);
                y+=labels[i].Height;
            }
            return;
        }
        throw new ArgumentException("文字が収まりません。文章を短くするか、余白を調整してください。");
    }
    void Texture() {
        double step=Style==7?16:32;
        for(double y=h/2%step;y<h;y+=step)for(double x=w/2%step;x<w;x+=step) {
            Move(x,y);
            switch(Style) {
                case 4:case 9:
                    for(int i=4;i<=16;i+=4)g.DrawEllipse(null,Stroke(edge,1.3),new Point(),i,i);
                    break;
                case 12: case 5: case 6:case 1:
                    Ring(4,0,0,_=>g.DrawEllipse(edge,null,new Point(0,6),2,4));break;
                case 2:case 15:case 17:
                    PathShape("M-12,-8 L0,-15 12,-8 12,8 0,15 -12,8 Z",null,edge);break;
                case 7:g.DrawRectangle(edge,null,new Rect(-2,-2,4,4));break;
                case 11:case 8:case 16:case 19:
                    PathShape("M0,-16 L16,0 0,16 -16,0 Z",null,edge);Gem(0,0,3,edge);break;
                default:Gem(0,0,4,edge);Dot(16,16,1.4,edge);break;
            }
            Pop();
        }
    }
    void Seal() {
        double x=w/2,y=h/2;
        int n=rng.Next(6,11)*2;
        Dot(x,y,144,null,edge,1);
        Ring(n,x,y,i=>{
            PathShape("M-11,-126 Q0,-174 11,-126 L0,-98 Z",null,edge,1.3);
            Gem(0,-137,6,edge);
        });
        Dot(x,y,114,dark,metal,3);Dot(x,y,101,null,glow);
        Ring(n*2,x,y,i=>Dot(0,107,i%2==0?2.2:1,metal));
        Dot(x,y,87,Solid(Mix(main,deep,.44)),metal,2);
        Emblem(x,y,62,metal);
    }
    void Tracery(double length,int side) {
        // Opposite borders share the same random stream. Only rotational pairs
        // keep independent left and right halves of the same border.
        for(int half=-1;half<=1;half+=2) {
            int key=d.symmetry switch {1=>half,2=>side==2?2:0,_=>0};
            var pattern=new Random(unchecked(d.seed*157 + side%2*197 + key*59));
            Scale(half,1);
            double from=31,span=length/2-from-65;
            int count=pattern.Next(3,7);
            for(int j=0;j<count;j++) {
                double x=from+j*span/count,dx=span/count,high=pattern.Next(4,14);
                if(Tech || Style==8) {
                    var a=x+dx*.2;var b=x+dx*.8;
                    Line(metal,1,x,25,a,25+high);Line(metal,1,a,25+high,b,25+high);Line(metal,1,b,25+high,x+dx,25);
                    if(pattern.Next(2)==0)Line(glow,2,a,26,b,26);
                } else {
                    var curve=new StreamGeometry();
                    using(var c=curve.Open()){
                        c.BeginFigure(new Point(x,26),false,false);
                        c.QuadraticBezierTo(new Point(x+dx/2,26+2*high),new Point(x+dx,26),true,true);
                    }
                    g.DrawGeometry(null,Stroke(metal,1.1),curve);
                    if(pattern.Next(2)==1)Dot(x+dx/2,26+high,2.6,metal,dark,.8);
                }
            }
            Pop();
        }
    }
    void Emblem(double x,double y,double size,Brush b) {
        if(Style>=DesignCollection.Start){Mark(DesignCollection.Themes[Style-DesignCollection.Start].motif-14,x,y,size,b);return;}
        Move(x,y);Scale(size/20,size/20);
        switch(Style) {
            case 0:PathShape("M0,-19 L17,-11 14,7 0,20 -14,7 -17,-11 Z M0,-12 L-8,0 0,12 8,0 Z",b);break;
            case 1:PathShape("M0,20 C-3,4 -22,8 -18,-6 Q-5,-5 -3,4 L-7,-8 0,-20 7,-8 3,4 Q5,-5 18,-6 C22,8 3,4 0,20",b);break;
            case 2:Ring(3,0,0,_=>PathShape("M-14,-11 L0,-20 14,-11 9,-8 0,-13 -9,-8Z",b));Dot(0,0,6,b);break;
            case 3:Gear(0,0,17,b);break;
            case 4:case 12:Ring(5,0,0,_=>PathShape("M0,-2 C-4,-4 -10,-11 -3,-18 L0,-15 3,-18 C10,-11 4,-4 0,-2",b));break;
            case 5:PathShape("M0,17 C-7,11 -21,3 -18,-8 Q-13,-22 0,-10 Q13,-22 18,-8 C21,3 7,11 0,17",b);break;
            case 6:PathShape("M-18,-11 L-10,-4 0,-18 10,-4 18,-11 12,10 -12,10Z M-12,13H12V16H-12Z",b);break;
            case 7:PathShape("M-18,-12 H-14 V-16 H-4 V-12 H4 V-16 H14 V-12 H18 V2 H12 V8 H6 V14 H2 V18 H-2 V14 H-6 V8 H-12 V2 H-18 Z",b);break;
            case 8:PathShape("M0,-19 L19,0 0,19 -19,0 Z M0,-11 L-11,0 0,11 11,0Z M0,-6 L6,0 0,6 -6,0Z",b);break;
            case 9:PathShape("M-12,-5 H12 M0,-9 V17 M-17,1 Q0,31 17,1 M-17,8 V1 H-10 M17,8 V1 H10",null,b,3);Dot(0,-13,4,null,b,3);break;
            case 10:PathShape("M-4,-18 H4 V-9 H13 V-2 H4 V12 L0,20 -4,12 V-2 H-13 V-9 H-4 Z",b);break;
            case 11:case 15:Ring(8,0,0,_=>PathShape("M0,-20 L4,-10 0,-3 -4,-10 Z",b));break;
            case 13:PathShape("M7,-18 C-8,-13 -8,11 14,12 C-5,30 -31,-9 7,-18",b);Gem(9,-5,8,b);break;
            case 14:Dot(-4,-5,11,null,b,4);Line(b,5,4,3,16,16);break;
            case 16:PathShape("M-20,0 Q0,-18 20,0 Q0,18 -20,0 M-13,0 Q0,11 13,0 Q0,-11 -13,0",b);Dot(0,0,5,b);break;
            case 17:Ring(6,0,0,_=>PathShape("M0,0 V-20 M-5,-14 L0,-9 5,-14",null,b,2));break;
            case 18:Dot(0,0,18,null,b,1.5);PathShape("M0,-18 L10,15 -17,-5 17,-5 -10,15 Z",null,b,2);break;
            case 20:g.DrawRoundedRectangle(null,Stroke(b,2.6),new Rect(-14,-14,28,28),7,7);Dot(0,0,5,b);break;
            case 21:PathShape("M-20,0 Q0,-20 20,0 Q0,20 -20,0",null,b,2);Dot(0,0,6,b);break;
            case 22:PathShape("M1,-19 L-13,3 H-2 L-5,19 14,-4 H3 L8,-19Z",b);break;
            default:PathShape("M0,15 Q-7,9 -18,11 V-13 Q-7,-15 0,-10 Q7,-15 18,-13 V11 Q7,9 0,15 M0,-10 V15",null,b,2.5);break;
        }
        Pop(2);
    }
    void Gear(double x,double y,double r,Brush b) {
        Ring(12,x,y,_=>g.DrawRectangle(b,null,new Rect(-r*.13,r*.65,r*.26,r*.42)));
        Dot(x,y,r*.62,null,b,r*.28);Dot(x,y,r*.19,b);
        Ring(6,x,y,_=>Line(b,r*.1,0,0,0,r*.6));
    }
    void Corner(int variant) {
        double len=75+variant*12;
        switch(Style) {
            case 0:case 10:case 15:
                PathShape("M8,82 V24 L24,8 H82 L54,19 46,36 36,46 19,54 Z",dark,metal,2);
                if(Style==10)PathShape("M12,112 L28,57 56,28 112,12 M36,74 Q36,36 74,36",null,metal,2);
                if(Style==15)PathShape("M10,77 L28,32 78,10 32,28 Z",Solid(main),glow,1);
                Emblem(27,27,15+variant,metal);break;
            case 2:case 11:case 16:
                for(int i=0;i<3+variant;i++) {
                    int t=9+5*i;
                    Line(metal,2,t,len,t,51-t/2);Line(metal,2,t,51-t/2,51-t/2,t);Line(metal,2,51-t/2,t,len,t);
                }
                if(Style==2){Dot(33,33,6,dark,glow,2);Dot(33,33,3,metal);}
                else if(Style==11)Ring(7,33,33,_=>Gem(0,12,6,metal));
                else Emblem(33,33,18,metal);
                break;
            case 3:
                Gear(31,31,23,metal);Gear(65,20,11+variant,glow);Gear(20,65,11+variant,glow);
                Dot(31,31,8,dark,glow,2);Line(glow,1,28,28,34,34);break;
            case 4:case 5:case 12:
                for(int i=0;i<2;i++) {
                    if(i>0)g.PushTransform(new MatrixTransform(0,1,1,0,0,0));
                    PathShape("M17,24 Q41,12 63,24 Q78,33 93,23",null,metal,2);
                    for(int j=0;j<variant+2;j++) {
                        Move(47+12*j,19+2*j);Turn(j%2==0?28:-25);
                        PathShape("M0,0 Q7,-14 16,-6 Q11,0 0,0",glow);Pop(2);
                    }
                    if(i>0)Pop();
                }
                Dot(28,28,20,dark,metal,1.3);Emblem(28,28,18,Style==4?glow:metal);
                if(Style==5) {Dot(51,34,7,glow);Dot(34,51,7,glow);}
                break;
            case 7:
                g.DrawRectangle(dark,Stroke(metal,4),new Rect(10,10,40,40));
                Emblem(30,30,15,Solid(Hex("FF6785")));
                for(int i=0;i<3+variant;i++)g.DrawRectangle(glow,null,new Rect(56+i*8,23,5,7));
                break;
            case 8:
                PathShape("M12,68 V12 H68 M20,70 V20 H70 M28,75 V28 H75 M36,52 H52 V36 H43 V44",null,metal,3);
                Gem(17,17,7+variant,glow);break;
            case 9:
                for(int j=0;j<=variant+2;j++) {
                    Dot(15+j*12,21,11,null,glow,1.6);Dot(21,15+j*12,11,null,glow,1.6);
                }
                PathShape("M5,70 Q55,74 44,40 Q38,26 24,38 Q38,37 32,49 Q24,58 5,50",Solid(main),metal,2);
                Dot(49,27,4,glow);Dot(56,38,3,glow);break;
            case 13:case 17:case 18:
                Dot(31,31,23,dark,metal,1.3);Emblem(31,31,18,glow);
                for(int i=0;i<3+variant;i++) {
                    Gem(62+i*11,26-i*2,6-i,glow);Gem(26-i*2,62+i*11,6-i,glow);
                }
                break;
            case 14:case 19:
                g.DrawRoundedRectangle(dark,Stroke(metal,1.7),new Rect(8,8,42,42),6,6);
                Emblem(29,29,16,metal);
                for(int i=0;i<variant+2;i++){Dot(61+i*8,23,2,glow);Dot(23,61+i*8,2,glow);}
                break;
            default:
                for(int i=0;i<2;i++) {
                    if(i>0)g.PushTransform(new MatrixTransform(0,1,1,0,0,0));
                    PathShape("M12,64 C9,34 37,10 60,16 C83,21 64,51 49,34 C41,23 61,20 59,30 M62,16 Q77,29 108,14 Q85,36 66,32",null,metal,2);
                    if(Style==6)PathShape("M23,74 Q37,45 63,44 Q39,39 23,74",glow,metal);
                    if(i>0)Pop();
                }
                Dot(26,26,15,dark,metal,1.5);Emblem(26,26,11+variant,glow);break;
        }
    }
}
#endif
