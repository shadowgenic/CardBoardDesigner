#if MURDER_BOARD
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using static MurderBoard.UI;

namespace MurderBoard;

sealed class CardFontBox:ComboBox {
    static readonly string[] Common={"游明朝","游ゴシック","BIZ UDPゴシック","ＭＳ ゴシック","UD デジタル 教科書体","メイリオ","BIZ UD明朝","ＭＳ 明朝","Yu Gothic UI","Segoe UI","Georgia"};
    static readonly XmlLanguage Japanese=XmlLanguage.GetLanguage("ja-JP");
    internal static readonly FontFamily[] Installed=Fonts.SystemFontFamilies.ToArray();
    internal static string Display(FontFamily f)=>f.FamilyNames.TryGetValue(Japanese,out string jp)?jp:f.Source;
    internal static FontFamily Find(string name)=>string.IsNullOrWhiteSpace(name)?null:
        Installed.FirstOrDefault(f=>string.Equals(f.Source,name,StringComparison.OrdinalIgnoreCase))??
        Installed.FirstOrDefault(f=>f.FamilyNames.Values.Contains(name,StringComparer.OrdinalIgnoreCase));
    public enum FieldKind { Title,Body,Free }
    sealed class History {
        public string[] last=new string[3],recent=Array.Empty<string>();
        public string latest="";
    }
    static readonly string HistoryPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CardBoardDesigner","fonts.json");
    static readonly History history=LoadHistory();
    static History LoadHistory() {
        try {
            if(File.Exists(HistoryPath)) {
                var data=Json.Read<History>(HistoryPath);
                if(data?.last?.Length==3 && data.recent!=null)return data;
            }
        } catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) {}
        return new History();
    }
    internal static FontFamily Previous(FieldKind kind)=>Find(history.last[(int)kind])??Find(history.latest);
    internal static FontFamily[] Recent()=>history.recent.Select(Find).Where(f=>f!=null && !CardDesign.Fonts.Contains(f.Source)).Distinct().Take(5).ToArray();
    internal static string[] Standard()=>CardDesign.Fonts.Where(n=>Find(n)!=null).ToArray();
    public static string Initial(FieldKind kind,string fallback=null)=>(Previous(kind)??Find(fallback)??
        CardDesign.Fonts.Select(Find).FirstOrDefault(f=>f!=null)??Installed.First()).Source;
    readonly FieldKind kind;
    void Remember()=>SelectFont(kind,Family,true);
    internal static bool SelectFont(FieldKind kind,string family,bool persist) {
        if(Find(family)==null)throw new ArgumentException("未インストールのフォントです。");
        history.latest=history.last[(int)kind]=family;
        if(!CardDesign.Fonts.Contains(family,StringComparer.OrdinalIgnoreCase))
            history.recent=new[]{family}.Concat(history.recent).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToArray();
        if(!persist)return false;
        try {Project.SaveJson(HistoryPath,history);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException) {return false;}
        return true;
    }
    public string Family {get;private set;}
    bool updating;
    public CardFontBox(FieldKind kind) {
        this.kind=kind;
        SetResourceReference(StyleProperty,typeof(ComboBox));
        MaxDropDownHeight=430;
        SetFamily(Initial(kind));
        DropDownOpened+=(_,__)=>{if(shownRecent!=history.recent)SetFamily(Family);};
        SelectionChanged+=(_,__)=>{
            if(updating || SelectedIndex<0)return;
            if(SelectedIndex==Items.Count-1) {
                SetFamily(Family);
                Dispatcher.BeginInvoke(new Action(()=>Guard(Browse)));
            } else if(SelectedItem is ComboBoxItem item && item.Tag is string name) {
                Family=name;
                Remember();
            }
        };
    }
    string[] shownRecent;
    public void UseThemeFont(string name) {
        if(Previous(kind)==null)SetFamily(Initial(kind,name));
    }
    public void SetFamily(string value) {
        updating=true;
        Family=value;
        var current=Find(value);
        int index=-1;
        void Add(FontFamily f,string label) {
            if(f==null)return;
            if(f==current)index=Items.Count;
            Items.Add(new ComboBoxItem{Content=label,Tag=f.Source,ToolTip=label});
        }
        try {
            Items.Clear();
            shownRecent=history.recent;
            var recent=Recent();
            if(recent.Length>0) {
                Items.Add(new ComboBoxItem{Content="最近使ったフォント",IsEnabled=false,FontSize=12});
                foreach(var f in recent)Add(f,Display(f));
                Items.Add(new Separator());
            }
            for(int i=0;i<Common.Length;i++)Add(Find(CardDesign.Fonts[i]),Common[i]);
            if(index<0 && current!=null)Add(current,Display(current));
            if(index<0) {
                index=Items.Count;
                Items.Add(new ComboBoxItem{Content="未インストール　"+value,ToolTip=value+"（未インストール）",IsEnabled=false});
            }
            Items.Add("その他のフォント…");
            SelectedIndex=index;
        } finally {updating=false;}
    }
    void Browse() {
        var dialog=new Window{MinWidth=480,MinHeight=390};
        Setup(dialog,"その他のフォント",645,578,Window.GetWindow(this));
        var families=Installed.Select(f=>new {Name=Display(f),Family=f}).OrderBy(f=>f.Name).ToList();
        var search=Box();
        var list=new ListBox{DisplayMemberPath="Name",Margin=new Thickness(4)};
        var sample=Box("夜明けの手紙　あいうえお　ABC 123");
        sample.FontSize=23;sample.Height=70;
        var cancel=Btn("キャンセル",dialog.Close);cancel.IsCancel=true;
        var accept=Btn("このフォントを使う",()=>{
            if(list.SelectedItem==null)return;
            SetFamily(families.First(f=>f==list.SelectedItem).Family.Source);
            Remember();
            dialog.DialogResult=true;
        },true);
        accept.IsDefault=true;
        list.SelectionChanged+=(_,__)=>{
            accept.IsEnabled=list.SelectedItem!=null;
            if(list.SelectedItem!=null)sample.FontFamily=families.First(f=>f==list.SelectedItem).Family;
        };
        search.TextChanged+=(_,__)=>{
            list.ItemsSource=families.Where(f=>(f.Name+" "+f.Family.Source).IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0);
            if(list.Items.Count>0)list.SelectedIndex=0;
        };
        list.ItemsSource=families;
        list.SelectedItem=families.FirstOrDefault(f=>f.Family.Source==Family)??families.First();
        dialog.Content=Frame(Docked(list,Field("フォント名を検索",search),
            Col(Field("文字見本（入力可）",sample),Docked(new Grid(),right:Row(cancel,accept)))),Paper,12);
        dialog.Loaded+=(_,__)=>{search.Focus();list.ScrollIntoView(list.SelectedItem);};
        dialog.ShowDialog();
    }
}

sealed partial class DesignDialog:Window {
    readonly FreeTextPanel freeText;
    readonly bool objectMode;
    readonly TextBox objectName=Box();
    public string ObjectName=>objectName.Text.Trim();
    readonly DesignStore store;
    readonly Project project;
    readonly bool front;
    readonly string initialTitle;
    readonly CardDesign d;
    readonly ComboBox styles=Choices(StyleOrder.Select(id=>CardDesign.Styles[id])),symmetry=Choices(new[]{"上下左右対称","点対称","線対称（左右）","線対称（上下）","非対称"}),
        frame=Choices(CardDesign.Frames),motif=Choices(CardDesign.Motifs),placement=Choices(CardDesign.Placements),
        pattern=Choices(CardDesign.Patterns),heading=Choices(CardDesign.Headings),
        interior=Choices(CardDesign.Interiors),family=Choices(CardDesign.Families),
        surface=Choices(CardDesign.Surfaces),pairMode=Choices(new[]{"文字なし","名前入り表紙"}),
        sizes=Choices(CardDesign.Sizes.Select((s,i)=>i==CardDesign.OriginalSize?"元画像のサイズ":$"{s.w} × {s.h} px")),
        templates=new(){IsEditable=true,Width=205};
    readonly CardFontBox titleFont=new(CardFontBox.FieldKind.Title),bodyFont=new(CardFontBox.FieldKind.Body);
    readonly FinishBox titleFinish,bodyFinish;
    readonly RampBox ramp;
    readonly FrameworkElement rimWidth;
    readonly CheckBox manual=Check("文字の位置を個別に指定");
    readonly Slider titleX=Range(0,100),titleY=Range(0,100),bodyX=Range(0,85),spacing=Range(95,210),
        shade=Range(0,100),rimScale=Range(45,145);
    readonly RichCardText title=new(true),body=new(false);
    readonly ComboBox captionStyle=Choices(CardDesign.CaptionStyles);
    readonly CheckBox forceCaption=Check("キャプションを強制上書き");
    readonly TextBox color=Box(),accent=Box(),seed=Box();
    readonly Slider density=Range(0,100),strength=Range(0,100),complexity=Range(0,100),titleSize=Range(9,80);
    static Slider Range(double min,double max)=>new(){Minimum=min,Maximum=max,TickFrequency=1,IsSnapToTickEnabled=true,
        Margin=new Thickness(6,4,7,4),VerticalAlignment=VerticalAlignment.Center};
    readonly Slider light=Range(0,100),letter=Range(12,45),top=Range(0,95),bottom=Range(0,35),margin=Range(0,35);
    readonly CheckBox centered=Check("本文を中央揃え"),plain=Check("持ち込み画像に文字だけ載せる"),
        pair=Check("裏面も作る");
    readonly TextBlock message=Note(""),source=Text("",12,Dim),pixels=Text("",12,Mint);
    readonly Image preview=new(){Stretch=Stretch.Uniform,Margin=new Thickness(23)};
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(110)};
    readonly ComboBox effect=Choices(CardMotion.Effects),route=Choices(CardMotion.Routes),tone=Choices(CardMotion.Tones);
    readonly Slider intensity=Range(1,100),seconds=Range(4,12);
    readonly Button playback,export;
    readonly DispatcherTimer pulse=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
    readonly System.Diagnostics.Stopwatch clock=new();
    CardLight lightLayer;
    WriteableBitmap buffer;
    Int32Rect previous;
    bool paused,encoding;
    readonly Border swatch=new(){Width=30,Height=27,CornerRadius=new CornerRadius(5),Margin=new Thickness(4)};
    readonly Border subSwatch=new(){Width=30,Height=27,CornerRadius=new CornerRadius(5),Margin=new Thickness(4)};
    BitmapSource image;
    bool loading,symmetryChosen,settingTheme;
    public string Key,BackKey;
    public string CardName=>d.title.Replace("\r","").Replace("\n","").Trim();
    public bool NameEdited=>CardName.Length>0 && initialTitle!=CardName;
    public string BackName="";
    readonly bool batch;
    public CardDesign Draft=>d;
    CardDesign backDraft;
    public void ApplyTo(Card card) {
        store.ApplyFace(card,front,Key,d,forceCaption.IsChecked==true,autoCaption:project.MurderSettings);
        if(BackKey!=null)store.ApplyFace(card,false,BackKey,backDraft,autoCaption:project.MurderSettings);
    }
    public BitmapSource DraftImage=>image;
    public DesignDialog(Window owner,Project project,bool front,string current,string name,bool makeBack)
        :this(owner,project,front,current,name,makeBack,null,null) {}
    public DesignDialog(Window owner,Project project,CardDesign draft,BitmapSource bitmap)
        :this(owner,project,true,null,"",false,draft,bitmap) {}
    public DesignDialog(Window owner,Project project,string current,string objectName)
        :this(owner,project,false,current,"",false,null,null,objectName??"") {}
    DesignDialog(Window owner,Project project,bool front,string current,string name,bool makeBack,CardDesign draft,BitmapSource bitmap,string pieceName=null) {
        this.project=project;this.front=front;
        objectMode=pieceName!=null;
        objectName.Text=pieceName??"";
        store=new DesignStore(project);
        batch=draft!=null;
        var existing=batch?draft.Copy():store.Face(current);
        initialTitle=existing?.title.Replace("\r","").Replace("\n","").Trim();
        d=existing??new CardDesign{title=name,seed=CardDesign.Samples[0],frame=0,expandedPatterns=true,
            titleFont=titleFont.Family,bodyFont=bodyFont.Family};
        if(objectMode && existing==null && !string.IsNullOrEmpty(current)) {
            bitmap=project.Images[current].Original();
            d.size=CardDesign.OriginalSize;d.nativeWidth=bitmap.PixelWidth;d.nativeHeight=bitmap.PixelHeight;d.plain=true;
        }
        var windowTitle=objectMode?"オブジェクトの文字とデザイン":batch?"一括変更する書式を編集":(front?"表面":"裏面")+"の文字とデザイン";
        Setup(this,windowTitle+(project.MurderSettings?"　｜　MZMurder":""),1250,820,owner);
        MinWidth=980;MinHeight=610;
        templates.ItemsSource=store.Names();
        pair.IsChecked=makeBack;
        pair.Visibility=pairMode.Visibility=front && !batch?Visibility.Visible:Visibility.Collapsed;
        pairMode.IsEnabled=makeBack;
        pair.Click+=(_,__)=>pairMode.IsEnabled=pair.IsChecked==true;
        title.IsReadOnly=body.IsReadOnly=batch;
        pair.ToolTip="文字なしの同じデザイン、またはカード名を載せた暗い幻想表紙を作成します。";
        var cancel=Btn("キャンセル",Close);cancel.IsCancel=true;
        var apply=Btn(objectMode?(string.IsNullOrEmpty(current)?"盤面に配置":"変更を反映"):batch?"一括変更のプレビューへ":front?"表面に反映":"裏面に反映",Apply,true);
        var header=Docked(Text(objectMode?"オブジェクトをデザイン":batch?"書式を編集":front?"表面をデザイン":"裏面をデザイン",18,Ink,true),
            right:Row(Text("保存名",12,Dim),templates,batch?null:Btn("読込",()=>LoadTemplate(false)),Btn("書式だけ読込",()=>LoadTemplate(true)),Btn("デザインを保存",SaveTemplate)));
        UIElement Palette(TextBox field,Border chip,string name) {
            var colors=new WrapPanel();
            foreach(string hex in new[]{"A12639","DD6652","C68128","F7D58A","4A8455","097D79","168CC6","254499","58279A","D45195","624237","283145","FFF7E4","A6DFE8"}) {
                var b=Btn("",()=>field.Text=hex);
                b.Background=Paint(hex);b.Width=17;b.MinHeight=0;b.Height=19;b.Padding=new Thickness(0);b.Margin=new Thickness(1.5);
                b.ToolTip="#"+hex;colors.Children.Add(b);
            }
            return Col(Docked(field,left:Row(Text(name,13,Ink,true),chip,Text("#",13,Dim))),colors);
        }
        interior.ToolTip="枠や地模様とは別に配置します。文字がある面では透かしになります。\n「空欄時に紋章」はカード名（見出し）と本文が両方とも空のときだけ、中央にテーマの紋章を描きます。";
        family.ToolTip="配置が「なし」のときに系統を選ぶと、全体にランダムに配置します。";
        complexity.ToolTip="線の重なりや、ひとつの飾りの細工を調整します。";
        ramp=new RampBox(Customize,c=>Part("グラデーション",c,12));
        rimWidth=SliderLabel("装飾の幅 %",rimScale);
        UIElement Part(string name,ComboBox choice,int section) {
            var compare=Btn("比較",()=>ComparePart(section));
            compare.FontSize=11;compare.Padding=new Thickness(4,0,4,0);compare.MinHeight=0;
            compare.ToolTip=name+"だけを比較";
            return Col(Docked(Text(name,12,Dim),right:compare),choice);
        }
        var motionSettings=Col(Cells(2,Field("光を当てる辺",route),Field("光の色",tone)),
            SliderLabel("光の強さ",intensity),SliderLabel("周期（秒）",seconds),
            Note("動きのある面はAPNG・アニメーションWebPで出力します。5 MBに収まるようコマ数と出力サイズを自動調整します。"));
        motionSettings.Visibility=Visibility.Collapsed;
        effect.SelectionChanged+=(_,__)=>{
            motionSettings.Visibility=effect.SelectedIndex>0?Visibility.Visible:Visibility.Collapsed;
            Queue();
        };
        route.SelectionChanged+=(_,__)=>Queue();tone.SelectionChanged+=(_,__)=>Queue();
        playback=Btn("一時停止",()=>{
            paused=!paused;
            if(paused){clock.Stop();pulse.Stop();}else{clock.Start();pulse.Start();}
            playback.Content=paused?"再生":"一時停止";
        });
        playback.Visibility=Visibility.Collapsed;
        pulse.Tick+=(_,__)=>Advance();
        export=Btn("画像書き出し",Export);
        var art=Col(Text("テーマと装飾",16,Ink,true),Docked(styles,right:Btn("見本一覧",ShowStyles)),
            Btn("画像から提案",ReferenceFile),
            Docked(effect,left:Text("光の演出",13,Accent,true)),motionSettings,
            Cells(2,Part("枠の仕立て",frame,3),Field("対称性",symmetry),Part("飾りの種類",motif,4),Field("飾りの位置",placement),
                Field("内側の模様",interior),Field("模様の系統",family),
                Part("地模様",pattern,5),Field("見出し",heading)),
            ParticleControls(),
            Docked(complexity,left:Text("シンプル",12,Dim),right:Text("細かめ",12,Dim)),
            SliderLabel("飾りの密度",density),SliderLabel("地模様の濃さ",strength),
            Docked(seed,left:Text("模様番号",12,Dim),right:Btn("再生成",NextPattern,true)),
            rimWidth,Part("背景の質感",surface,11),ramp.View,SliderLabel("周辺の陰影",shade),
            Docked(Text("配色",14,Ink,true),right:Row(Btn("配色比較",()=>ComparePart(13)),Btn("標準色",SetPalette))),
            Palette(color,swatch,"メインカラー"),Palette(accent,subSwatch,"サブカラー"),
            SliderLabel("明るさ",light),Field("画像サイズ",sizes),
            Text("持ち込み画像",15,Ink,true),
            Cells(2,Btn(project.Standalone?"制作フォルダ":"プロジェクト",PickProject),Btn("画像ファイル",PickImage)),
            Docked(source,right:Btn("解除",()=>ImageBase(null,""))),plain,
            Note("「元画像のサイズ」で枠の縦横比を保てます。「文字だけ」では元画像を全面に使います。"));
        titleFinish=new(true,Queue,()=>ComparePart(6));bodyFinish=new(false,Queue,()=>ComparePart(7));
        titleFinish.Other=bodyFinish;bodyFinish.Other=titleFinish;
        if(!batch)freeText=new FreeTextPanel(preview,titleFinish,objectMode);
        var positions=Col(SliderLabel("名前中心 X %",titleX),SliderLabel("名前中心 Y %",titleY),SliderLabel("本文左端 %",bodyX),
            Note("個別指定中は、左右余白を本文の右余白として使います。"));
        void TogglePosition() {positions.Visibility=manual.IsChecked==true?Visibility.Visible:Visibility.Collapsed;Queue();}
        manual.Checked+=(_,__)=>TogglePosition();manual.Unchecked+=(_,__)=>TogglePosition();TogglePosition();
        forceCaption.ToolTip="今回だけ、この面の手入力分も含めて置き換えます。生成する内容が空ならキャプションも空になります。";
        var edit=Col(objectMode?null:Text(batch?"見本の文面（変更されません）":"印刷する内容",16,Ink,true),
            batch?null:Note("文字を選択して書式を変更できます。選択なしで次の入力に適用します。"),
            Text(objectMode?"見出し":"カード名（改行可）",12,Dim),batch?null:title.Toolbar,title,Field(objectMode?"見出しの書体":"カード名の書体",titleFont),
            SliderLabel("名前サイズ",titleSize),titleFinish.View,Text("本文",12,Dim),batch?null:body.Toolbar,body,Field("本文の書体",bodyFont),
            SliderLabel("本文サイズ",letter),bodyFinish.View,centered,
            objectMode || batch || !project.MurderSettings?null:MurderSection("キャプション",Col(Field("カード名の表示",captionStyle),forceCaption,
                Note("反映時にカード名と本文を追記します。編集前の文と一致する末尾は更新します。")),
                project.CaptionExpanded,on=>project.CaptionExpanded=on),
            Text("文字の位置",15,Ink,true),manual,positions,SliderLabel("本文の上端 ％",top),SliderLabel("本文行高 %",spacing),
            SliderLabel("下余白 ％",bottom),SliderLabel("左右余白 ％",margin),
            Note("長い文章は枠内に合わせて縮小します。"));
        var left=Scroll(art);left.Width=307;
        if(objectMode) {
            titleFinish.View.Header=Text("見出しの装飾　縁取り・影・光彩",13,Accent,true);
            edit=Col(Field("オブジェクト名（配置一覧用）",objectName),freeText.View,
                new Expander{Header=Text("見出し・本文を使う",14,Accent,true),Content=edit});
        } else if(!batch)edit.Children.Insert(1,freeText.View);
        var right=Scroll(edit);right.Width=286;
        var view=Frame(Docked(freeText?.Preview??preview,Docked(pixels,left:Text("プレビュー",13,Brushes.White,true),right:playback),
            Docked(Text("指定した項目を保って生成",12,Brushes.White),right:Btn("6案を比較",Compare,true))),Slate,10);
        view.Margin=new Thickness(12,6,12,6);
        var footer=Docked(message,right:Row(pair,pairMode,export,cancel,apply));
        footer.MinHeight=49;
        Content=Frame(Docked(view,header,footer,left,right),Paper,13);
        timer.Tick+=(_,__)=>{timer.Stop();TryPreview();};
        Closing+=(_,e)=>{if(encoding)e.Cancel=true;};
        Closed+=(_,__)=>{timer.Stop();pulse.Stop();clock.Stop();};
        foreach(var b in new System.Windows.Controls.Primitives.TextBoxBase[]{title,body,seed,color})b.TextChanged+=(_,__)=>Queue();
        body.TextChanged+=(_,__)=>{
            if(!loading && manual.IsChecked==true && string.IsNullOrWhiteSpace(d.body) &&
               !string.IsNullOrWhiteSpace(new System.Windows.Documents.TextRange(body.Document.ContentStart,body.Document.ContentEnd).Text) && heading.SelectedIndex==5 && titleY.Value==50 && top.Value<=34) {
                titleY.Value=23;titleSize.Value=Math.Min(titleSize.Value,36);
            }
        };
        foreach(var c in new ComboBox[]{titleFont,bodyFont,sizes,frame})c.SelectionChanged+=(_,__)=>Queue();
        foreach(var c in new[]{motif,placement,pattern,heading,symmetry,surface})c.SelectionChanged+=(_,__)=>{
            if(c==symmetry && !loading && !settingTheme)symmetryChosen=true;
            Customize();
        };
        density.ValueChanged+=(_,__)=>Customize();strength.ValueChanged+=(_,__)=>Customize();
        interior.SelectionChanged+=(_,__)=>Queue();
        family.SelectionChanged+=(_,__)=>{
            if(!loading && interior.SelectedIndex is 0 or 4)interior.SelectedIndex=2;
            Queue();
        };
        complexity.ValueChanged+=(_,__)=>Customize();
        accent.TextChanged+=(_,__)=>Customize();
        styles.SelectionChanged+=(_,__)=>{
            if(loading)return;
            settingTheme=true;
            d.expandedPatterns=true;
            SetPalette();
            seed.Text=CardDesign.Samples[ThemeId].ToString();
            if(!symmetryChosen)symmetry.SelectedIndex=ThemeId==21?4:0;
            settingTheme=false;
            string font=CardDesign.Fonts[CardDesign.Type[ThemeId]];
            titleFont.UseThemeFont(font);bodyFont.UseThemeFont(font);
            plain.IsChecked=false;
            Queue();
        };
        foreach(var b in new[]{centered,plain})b.Click+=(_,__)=>Queue();
        LoadFields(d,bitmap);
        Loaded+=(_,__)=>{if(objectMode)objectName.Focus();else if(batch)styles.Focus();else if(existing!=null){body.Focus();body.CaretPosition=body.Document.ContentEnd;}else title.Focus();};
    }
    static int NewSeed()=>Guid.NewGuid().GetHashCode()&0x7fffffff;
    void Customize() {
        if(loading)return;
        if(frame.SelectedIndex==8)frame.SelectedIndex=0;
        Queue();
    }
    void NextPattern() {
        int.TryParse(seed.Text,out int before);
        int n;
        do n=NewSeed();while(n%7==before%7 || n/7%5==before/7%5 || n/350%6==before/350%6);
        seed.Text=n.ToString();
        d.expandedPatterns=true;
        plain.IsChecked=false;Customize();
    }
    void Compare()=>ComparePart(0);
    void ReferenceFile() {
        var picker=new OpenFileDialog{Title="お手本にするカードを選択",Filter="カード画像|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff"};
        if(picker.ShowDialog(this)==true)Suggest(DesignStore.LoadImage(picker.FileName));
    }
    void Suggest(BitmapSource reference) {
        Read();
        var guide=new CardReference(reference);
        var dialog=new Window{MinWidth=790,MinHeight=530};
        Setup(dialog,"画像からデザインを提案",1230,810,this);
        var gallery=Cells(3);
        CheckBox palette=Check("配色"),layout=Check("文字位置・サイズ"),font=Check("文字装飾"),border=Check("枠と飾り");
        var size=Check("画像サイズ");
        int offset=0;
        void Generate() {
            gallery.Children.Clear();
            for(int i=0;i<6;i++) {
                var v=DesignOptions.Suggest(d,guide,i,offset,palette.IsChecked==true,border.IsChecked==true,
                    font.IsChecked==true,layout.IsChecked==true,size.IsChecked==true);
                var button=Btn("",()=>{LoadFields(v);dialog.DialogResult=true;});
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.VerticalContentAlignment=VerticalAlignment.Stretch;
                try {
                    var sample=v.Copy();
                    if(!objectMode && sample.labels.Length==0 && string.IsNullOrWhiteSpace(sample.title) && string.IsNullOrWhiteSpace(sample.body))sample.title="月影の鍵";
                    var pic=new Image{Source=CardArt.Thumbnail(sample,null),Stretch=Stretch.Uniform};
                    var label=(i==0?"推定した書式":"アレンジ "+i)+"　／　"+CardDesign.Frames[v.frame];
                    button.Content=Docked(pic,bottom:Text(label,12,Ink,true));
                } catch(ArgumentException e){button.Content=Note(e.Message);button.IsEnabled=false;}
                gallery.Children.Add(button);
            }
        }
        foreach(var check in new[]{palette,layout,font,border,size})check.Click+=(_,__)=>Generate();
        var close=Btn("キャンセル",dialog.Close);close.IsCancel=true;
        var head=Docked(Col(Text("お手本　"+guide.Summary,15,Ink,true),
            Row(Text("現在の設定を維持",12,Accent,true),palette,border,font,layout,size)),
            left:new Image{Source=reference,Width=118,Height=82,Margin=new Thickness(5)},
            right:Row(Btn("別の6案",()=>{offset=NewSeed();Generate();},true),close));
        dialog.Content=Frame(Docked(gallery,head,Note("選んだ案は各項目を編集できます。お手本の画像や文面は取り込みません。空欄時の仮タイトルは保存されません。")),Paper,10);
        Generate();dialog.ShowDialog();
    }
    void ComparePart(int initial) {
        Read();
        var dialog=new Window{MinWidth=740,MinHeight=470};
        Setup(dialog,"6案を比較",1176,748,this);
        var gallery=Cells(3);
        var sections=DesignOptions.Sections;
        var part=Choices(sections.Select(s=>DesignOptions.Parts[s]),Array.IndexOf(sections,initial));
        int page=0;
        Button refresh=null;
        refresh=Btn("別の6案",()=>{page=(page+1)%DesignOptions.Pages(DesignOptions.Sections[part.SelectedIndex]);Generate();},true);
        void Generate() {
            gallery.Children.Clear();
            int section=sections[part.SelectedIndex];
            bool paged=DesignOptions.Pages(section)>1;
            int start=section==0?NewSeed()%160000:page;
            refresh.Visibility=paged || section==0?Visibility.Visible:Visibility.Collapsed;
            refresh.Content=paged?$"次の6案　{page+1} / {DesignOptions.Pages(section)}":"別の6案";
            for(int i=0;i<6;i++) {
                var option=DesignOptions.Compare(d,section,i,start,out string label);
                var button=Btn("",()=>{
                    LoadFields(option,image);
                    dialog.DialogResult=true;
                });
                var sample=option.Copy();
                if(section==6 && string.IsNullOrWhiteSpace(sample.title))sample.title="カード名の見本";
                if(section==7 && string.IsNullOrWhiteSpace(sample.body))sample.body="本文の見本です。";
                var picture=new Image{Source=CardArt.Thumbnail(sample,image),Stretch=Stretch.Uniform};
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.VerticalContentAlignment=VerticalAlignment.Stretch;
                var caption=Text($"案 {i+1}　　{label}",12,Ink,true);
                button.Content=Docked(picture,bottom:caption);
                gallery.Children.Add(button);
            }
        }
        part.SelectionChanged+=(_,__)=>{page=0;Generate();};
        var cancel=Btn("キャンセル",dialog.Close);cancel.IsCancel=true;
        dialog.Content=Frame(Docked(gallery,Docked(Row(Text("比較する部分",14,Ink,true),part),
            right:Row(refresh,cancel))),Paper,10);
        Generate();
        dialog.ShowDialog();
    }
    static readonly int[] StyleOrder=DesignCollection.Groups.SelectMany(group=>group.ids).ToArray();
    int ThemeId=>StyleOrder[styles.SelectedIndex];
    void ShowStyles() {
        var dialog=new Window{MinWidth=530,MinHeight=440};
        Setup(dialog,"デザイン見本",1080,745,this);
        var gallery=new StackPanel();
        var cancel=Btn("閉じる",dialog.Close);cancel.IsCancel=true;
        dialog.Content=Frame(Docked(Scroll(gallery),Docked(Text("デザインを選択　／　入力中の文面は維持されます",15,Ink,true),right:cancel)),Paper,10);
        foreach(var group in DesignCollection.Groups) {
            gallery.Children.Add(Text(group.name,15,Accent,true));
            var row=new WrapPanel();
            gallery.Children.Add(row);
            foreach(int style in group.ids) {
            var picture=new Image{Width=182,Height=136.5};
            var choose=Btn("",()=>{
                styles.SelectedIndex=Array.IndexOf(StyleOrder,style);
                seed.Text=CardDesign.Samples[style].ToString();
                if(frame.SelectedIndex==8)frame.SelectedIndex=0;
                plain.IsChecked=false;
                Queue();
                dialog.DialogResult=true;
            });
            choose.Content=Col(picture,Text(CardDesign.Styles[style],13,Ink,true));
            choose.Padding=new Thickness(5);
            if(style==ThemeId)choose.Background=Tint;
            row.Children.Add(choose);
            dialog.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
                if(dialog.IsVisible)picture.Source=CardArt.Sample(style);
            }));
            }
        }
        dialog.ShowDialog();
    }
    static SolidColorBrush Paint(string hex)=>new((Color)ColorConverter.ConvertFromString("#"+hex));
    DockPanel SliderLabel(string name,Slider slider) {
        var number=Text("",12,Accent,true);number.Width=25;
        number.Text=slider.Value.ToString("0");
        slider.ValueChanged+=(_,__)=>{number.Text=slider.Value.ToString("0");Queue();};
        var label=Text(name,12,Dim);label.Width=83;
        return Docked(slider,left:label,right:number);
    }
    void SetPalette() {
        color.Text=CardDesign.Colors[ThemeId];
        accent.Text=CardDesign.Accent(ThemeId);
        light.Value=CardDesign.Light[ThemeId];
    }
    void PickProject() {
        string key=Dialogs.Pick(this,project,"デザインに使う画像");
        if(key!=null)ImageBase(project.Images[key].Original(),key);
    }
    void PickImage() {
        var dlg=new OpenFileDialog{Filter="画像|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff"};
        if(dlg.ShowDialog(this)==true)ImageBase(DesignStore.LoadImage(dlg.FileName),Path.GetFileName(dlg.FileName));
    }
    void ImageBase(BitmapSource bitmap,string label) {
        image=bitmap;d.image="";
        plain.IsChecked=bitmap!=null;
        if(bitmap!=null) {
            d.nativeWidth=bitmap.PixelWidth;d.nativeHeight=bitmap.PixelHeight;
            sizes.SelectedIndex=CardDesign.OriginalSize;
        } else if(sizes.SelectedIndex==CardDesign.OriginalSize)sizes.SelectedIndex=0;
        source.Text=bitmap==null?"未指定":label;
        source.ToolTip=label;Queue();
    }
    void LoadFields(CardDesign value,BitmapSource sourceImage=null) {
        var bitmap=sourceImage??(string.IsNullOrEmpty(value.image)?null:DesignStore.LoadImage(store.ImageFile(value.image)));
        loading=true;
        try {
            d.image=value.image;image=bitmap;
            store.ResolveStamp(value);LoadParticles(value.stamp);
            d.expandedPatterns=value.expandedPatterns;
            freeText?.Load(value.labels);
            effect.SelectedIndex=value.motion.effect;route.SelectedIndex=value.motion.route;tone.SelectedIndex=value.motion.tone;
            intensity.Value=value.motion.intensity;seconds.Value=value.motion.seconds;
            d.nativeWidth=value.nativeWidth;d.nativeHeight=value.nativeHeight;
            source.Text=image==null?"未指定":"保存した画像";
            source.ToolTip=null;
            title.LoadText(value.title,value.titleRuns);body.LoadText(value.body,value.bodyRuns);seed.Text=value.seed.ToString();
            styles.SelectedIndex=Array.IndexOf(StyleOrder,value.style);symmetry.SelectedIndex=value.symmetry;symmetryChosen=value.symmetryChosen;
            frame.SelectedIndex=value.frame;motif.SelectedIndex=value.motif;placement.SelectedIndex=value.placement;
            pattern.SelectedIndex=value.pattern;heading.SelectedIndex=value.heading;
            surface.SelectedIndex=value.surface;shade.Value=value.shade;rimScale.Value=value.rimScale;ramp.Load(value.ramp);
            manual.IsChecked=value.manualText;titleX.Value=value.titleX;titleY.Value=value.titleY;bodyX.Value=value.bodyX;spacing.Value=value.lineSpacing;
            interior.SelectedIndex=Math.Max(0,value.interior);family.SelectedIndex=value.family;
            complexity.Value=value.complexity;
            density.Value=value.density;strength.Value=value.strength;
            accent.Text=string.IsNullOrEmpty(value.accent)?CardDesign.Accent(value.style):value.accent;
            color.Text=value.color;light.Value=value.brightness;sizes.SelectedIndex=value.size;
            titleFont.SetFamily(string.IsNullOrEmpty(value.titleFont)?CardDesign.Fonts[value.font]:value.titleFont);
            bodyFont.SetFamily(string.IsNullOrEmpty(value.bodyFont)?CardDesign.Fonts[value.font]:value.bodyFont);
            titleFinish.Load(value.titleFinish);bodyFinish.Load(value.bodyFinish);
            titleSize.Value=value.titleSize>0?value.titleSize:string.IsNullOrWhiteSpace(value.body) && value.frame==8?
                Math.Min(58,value.letter+17):Math.Min(41,value.letter+12);
            letter.Value=value.letter;
            top.Value=value.top;bottom.Value=value.bottom;margin.Value=value.margin;
            centered.IsChecked=value.centered;d.white=value.white;
            captionStyle.SelectedIndex=value.captionStyle;
            plain.IsChecked=value.plain && bitmap!=null;
        } finally {loading=false;}
        TryPreview();
    }
    void Queue() {
        if(loading)return;
        timer.Stop();timer.Start();
    }
    BitmapSource Read()=>ReadCore(false);
    BitmapSource ReadCore(bool previewOnly) {
        timer.Stop();
        ReadParticles();
        title.ReadText(out d.title,out d.titleRuns);body.ReadText(out d.body,out d.bodyRuns);d.style=ThemeId;
        d.captionStyle=captionStyle.SelectedIndex;
        if(!int.TryParse(seed.Text,out d.seed) || d.seed<0)throw new ArgumentException("模様番号は0～2147483647で指定してください。");
        d.color=color.Text.Trim().TrimStart('#').ToUpperInvariant();
        if(d.color.Length!=6 || !d.color.All(Uri.IsHexDigit))throw new ArgumentException("色は6桁のカラーコードで指定してください。");
        swatch.Background=Paint(d.color);
        d.accent=accent.Text.Trim().TrimStart('#').ToUpperInvariant();
        if(d.accent.Length!=6 || !d.accent.All(Uri.IsHexDigit))throw new ArgumentException("サブカラーは6桁のカラーコードで指定してください。");
        subSwatch.Background=Paint(d.accent);
        d.frame=frame.SelectedIndex;d.motif=motif.SelectedIndex;d.placement=placement.SelectedIndex;
        d.pattern=pattern.SelectedIndex;d.heading=heading.SelectedIndex;d.symmetryChosen=symmetryChosen;
        rimWidth.Visibility=CardArt.UsesRimScale(d)?Visibility.Visible:Visibility.Collapsed;
        d.surface=surface.SelectedIndex;d.shade=(int)shade.Value;d.rimScale=(int)rimScale.Value;d.ramp=ramp.Read();
        d.manualText=manual.IsChecked==true;d.titleX=(int)titleX.Value;d.titleY=(int)titleY.Value;d.bodyX=(int)bodyX.Value;d.lineSpacing=(int)spacing.Value;
        d.interior=interior.SelectedIndex;d.family=family.SelectedIndex;d.complexity=(int)complexity.Value;
        d.density=(int)density.Value;d.strength=(int)strength.Value;
        d.brightness=(int)light.Value;d.symmetry=symmetry.SelectedIndex;d.size=sizes.SelectedIndex;
        d.titleFont=titleFont.Family;d.bodyFont=bodyFont.Family;d.titleSize=(int)titleSize.Value;d.letter=(int)letter.Value;
        d.titleFinish=titleFinish.Read();d.bodyFinish=bodyFinish.Read();
        d.motion=new CardMotion{effect=effect.SelectedIndex,route=route.SelectedIndex,tone=tone.SelectedIndex,
            intensity=(int)intensity.Value,seconds=(int)seconds.Value};
        d.margin=(int)margin.Value;d.top=(int)top.Value;d.bottom=(int)bottom.Value;
        d.centered=centered.IsChecked==true;d.plain=plain.IsChecked==true && image!=null;
        plain.IsEnabled=image!=null;
        interior.IsEnabled=family.IsEnabled=complexity.IsEnabled=!d.plain;
        if(freeText!=null) {
            d.labels=freeText.Read();
            if(previewOnly)return CardArt.BaseLayer(d,image);
        }
        return CardArt.Render(d,image);
    }
    void Advance() {
        if(lightLayer==null || !IsVisible)return;
        lightLayer.Preview(buffer,ref previous,clock.Elapsed.TotalSeconds/d.motion.seconds);
    }
    void TryPreview() {
        pulse.Stop();clock.Reset();lightLayer=null;buffer=null;
        playback.Visibility=Visibility.Collapsed;
        try {
            var still=ReadCore(true);
            freeText?.Refresh(d);
            bool active=d.motion.effect!=0;
            if(active) {
                lightLayer=new CardLight(still,d);
                buffer=new WriteableBitmap(lightLayer.Base());
                previous=Int32Rect.Empty;
                preview.Source=buffer;
                playback.Visibility=Visibility.Visible;
                if(!paused){clock.Start();pulse.Start();}
                else lightLayer.Preview(buffer,ref previous,d.motion.route is 2 or 3?.095:d.motion.route>=4?.38:.19);
            } else preview.Source=still;
            var (w,h)=d.Dimensions();
            pixels.Text=CardDesign.Styles[d.style]+$"　／　{w} × {h} px"+(active?$"　／　{d.motion.seconds}秒ループ":"");
            message.Foreground=Dim;message.Text=batch?"各カードの名前と本文はそのまま残ります。":"文章を変更するとプレビューも更新されます。";
        } catch(Exception ex) {message.Text=ex.Message;message.Foreground=Brushes.Firebrick;}
    }
    void SaveTemplate() {
        Read();
        string name=templates.Text.Trim(),path=store.Template(name);
        if(File.Exists(path) && !Ask("同名のデザインを更新しますか？　作成済みのカードは変更されません。"))return;
        store.SaveTemplate(path,name,d,image);
        templates.ItemsSource=store.Names();templates.Text=name;
        message.Foreground=Accent;message.Text="デザインと文面を保存しました。";
    }
    void LoadTemplate(bool layoutOnly) {
        string file=store.Template(templates.Text.Trim());
        if(!File.Exists(file))throw new ArgumentException("保存済みのデザインを選んでください。");
        var value=Json.Read<CardDesign>(file);
        if(layoutOnly){
            title.ReadText(out value.title,out value.titleRuns);body.ReadText(out value.body,out value.bodyRuns);
            value.labels=freeText?.Read()??d.labels;
        }
        LoadFields(value);
    }
    async void Export() {
        if(encoding)return;
        try {
        var bitmap=Read();
        bool active=d.motion.effect!=0;
        var file=new SaveFileDialog{Filter=active?"アニメーションPNG（APNG）|*.png|アニメーションWebP|*.webp":"PNG画像|*.png|WebP画像|*.webp",
            AddExtension=true,FileName=objectMode?FileNames.Suggest(ObjectName,"Object"):
                FileNames.Suggest(d.title,"Card")+(front?"_Front":"_Back")};
        if(file.ShowDialog(this)!=true)return;
        string path=file.FileName;
        bool webp=path.EndsWith(".webp",StringComparison.OrdinalIgnoreCase);
        if(!webp && !path.EndsWith(".png",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("拡張子は .png または .webp です。");
        encoding=true;IsEnabled=false;
        message.Foreground=Dim;message.Text="画像を書き出しています…";
        var design=Json.Copy(d);
        var result=await System.Threading.Tasks.Task.Run(()=>AnimatedCard.Encode(bitmap,design,webp));
        File.WriteAllBytes(path,result.bytes);
        message.Foreground=Accent;
        message.Text=(webp?"WebP":active?"APNG":"PNG")+" を保存　"+result.Description;
        } catch(Exception e){message.Foreground=Brushes.Firebrick;message.Text=e.GetBaseException().Message;}
        finally {encoding=false;IsEnabled=true;}
    }
    void Apply() {
        Read();
        if(batch){DialogResult=true;return;}
        Key=store.Publish(d,image);
        if(front && pair.IsChecked==true) {
            backDraft=pairMode.SelectedIndex==1?CardReference.Cover(d,BackName):d.Reverse();
            BackKey=store.Publish(backDraft,null);
        }
        DialogResult=true;
    }
}
#endif
