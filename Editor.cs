#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using static MurderBoard.UI;
using Path=System.IO.Path;

namespace MurderBoard;

static class Program {
    [STAThread]
    public static void Main(string[] args) {
        var app=new Application();
        using var theme=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xml");
        app.Resources=(ResourceDictionary)XamlReader.Load(theme);
        var editor=new Editor();
        var path=args.FirstOrDefault()??Path.Combine(Path.GetDirectoryName(Environment.ProcessPath),"game.rmmzproject");
        if(File.Exists(path)||Directory.Exists(path)) editor.Loaded+=(_,__)=>Guard(()=>editor.Open(path));
        app.Run(editor);
    }
}

sealed partial class Editor:Window {
    Project project;
    Board board;
    readonly List<Piece> selection=new();
    List<Piece> copiedPieces;
    List<Card> copiedCards;
    int pasteCount;
    readonly List<string> undo=new(),redo=new();
    readonly TextBox file=Box("board01",129), search=Box(), step=Box(16,53);
    readonly Button importEvent;
    readonly CheckBox showMurder;
    readonly Expander pictureRange;
    readonly TextBox idStart=Box(1,55),idEnd=Box(null,55);
    readonly TextBlock freeCount=Text("",12,Accent,true),idLimit=Text("",12,Dim);
    readonly TextBlock state=Text("",12,Brushes.White), info=Text("",12,Mint), coords=Text("",12,Brushes.White),
        size=Text("",12,Brushes.White), count=Text("",12,Dim);
    readonly WrapPanel gallery=new();
    readonly StackPanel inspector=new(), layers=new();
    readonly Canvas stage=new(){Background=Slate,ClipToBounds=true,AllowDrop=true,Focusable=true};
    readonly ScrollViewer space,library,properties,layerList;
    readonly Button cards,images,templates,create,back,next,copy,remove,fit,snapSelected,renumber,batchDesign;
    readonly PictureFolders folders=new(){Height=156};
    static readonly string[] ImageKinds={"picture","floating","token"};
    static readonly string[] ImageLabels={"オブジェクト","フローティング","トークン"};
    readonly ComboBox imageKind=Choices(ImageLabels);
    readonly StackPanel placementType;
    readonly TextBlock libraryHint=Note("");
    List<Card> presets=new();
    readonly CheckBox front,grid,lines;
    readonly FrameworkElement home,workspace,tools;
    string saved,savedName,diskText;
    enum LibraryTab { Cards, Images, Templates }
    LibraryTab tab;
    double zoom=1,ratio=1;
    string SetName {
        get {
            string s=file.Text.Trim();
            if(s.EndsWith(Project.Extension,StringComparison.OrdinalIgnoreCase))return s.Substring(0,s.Length-Project.Extension.Length);
            return s.EndsWith(".json",StringComparison.OrdinalIgnoreCase)?s.Substring(0,s.Length-5):s;
        }
    }
    bool Dirty=>board!=null && (savedName!=SetName || saved!=Json.Write(board));
    bool Discard()=>!Dirty || Ask("未保存の変更を破棄しますか？");
    int interval=16;
    int Step=>interval;
    static double Nearest(double v,int step)=>Math.Floor(v/step+.5)*step;
    double Snap(double v)=>grid.IsChecked==true?Nearest(v,Step):Math.Round(v);
    static double Round(double n)=>Math.Max(.0001,Math.Round(n,4));
    public Editor() {
        Setup(this,AppTitle,1460,900);
        MinWidth=1060;MinHeight=650;
        var brand=Row(Btn("MZMurderのプロジェクトを開く",ChooseProject),Btn("制作フォルダを開く",ChooseFolder));
        importEvent=Btn("イベント取込",TakeEvent);
        tools=Row(Btn("新規",()=>{if(Discard())Reset(project.Empty(),project.Standalone?"cards01":"board01");}),Btn("開く",ChooseBoard),
            importEvent,Text("セット名",13,Brushes.White),file,Btn("保存",Save,true),
            Btn("エクスポート",()=>BoardExport.Dialog(this,project,board,SetName,front.IsChecked==true).ShowDialog()));
        var header=Frame(Docked(new Grid(),left:brand,right:Row(tools,Btn("使い方",Help))),Navy,9);
        var open=Btn("MZMurderのプロジェクトを開く",ChooseProject,true);
        var welcome=Col(Text("♧   ♢   ♤",49,Gold),Text(AppTitle,28,Brushes.White,true),open,
            Btn("制作フォルダを開く",ChooseFolder),
            Text("フォルダ・.cardwork・game.rmmzproject・盤面JSONをドロップできます。",13,Brushes.LightSteelBlue));
        foreach(FrameworkElement e in welcome.Children) e.HorizontalAlignment=HorizontalAlignment.Center;
        open.Margin=new Thickness(0,24,0,12);open.Padding=new Thickness(26,11,26,11);
        welcome.HorizontalAlignment=HorizontalAlignment.Center;welcome.VerticalAlignment=VerticalAlignment.Center;
        home=Frame(welcome,Slate);

        cards=Btn("カード",()=>Tab(LibraryTab.Cards));images=Btn("画像",()=>Tab(LibraryTab.Images));
        templates=Btn("テンプレート",()=>Tab(LibraryTab.Templates));
        foreach(var b in new[]{cards,images,templates})b.Padding=new Thickness(8,5,8,5);
        create=Btn("＋　カードを作る",()=>{
            if(tab==LibraryTab.Templates)EditTemplate(null);
            else if(tab==LibraryTab.Images)DesignObject(null);
            else EditCard(null);
        },true);
        batchDesign=Btn("デザインを一括変更",EditDesigns);
        search.TextChanged+=(_,__)=>Library();
        library=Scroll(gallery);
        folders.Changed=()=>{if(tab==LibraryTab.Images){Library();library.ScrollToTop();}};
        placementType=Field("画像の配置方法",imageKind);
        imageKind.SelectionChanged+=(_,__)=>Library();
        var left=Frame(Docked(library,Col(Row(cards,images,templates),create,batchDesign,placementType,Field("素材を検索",search),folders),
            libraryHint),Paper);
        left.Width=253;
        copy=Btn("複製",Duplicate);remove=Btn("外す",Remove);
        copy.ToolTip="配置を複製（Ctrl+D）します。設定も別々にするには Ctrl+C → Ctrl+V を使います。";
        properties=Scroll(inspector);layerList=Scroll(layers);
        renumber=Btn("振り直す",Renumber);
        renumber.Padding=new Thickness(7,3,7,3);
        renumber.ToolTip="全配置の番号を背景から順に、指定範囲の先頭から詰め直します。";
        foreach(var box in new[]{idStart,idEnd}) {
            box.TextChanged+=(_,__)=>UpdateRange();
            box.LostKeyboardFocus+=(_,e)=>{
                if(e.NewFocus!=idStart && e.NewFocus!=idEnd)ApplyRange();
            };
            box.KeyDown+=(_,e)=>{
                if(e.Key==Key.Escape)ShowRange();
                else if(e.Key!=Key.Enter)return;
                e.Handled=true;stage.Focus();
            };
        }
        var range=Col(Docked(freeCount,right:renumber),
            Row(Text("開始",12,Dim),idStart,Text("終了",12,Dim),idEnd,idLimit));
        pictureRange=MurderSection("ピクチャ番号の範囲",range);
        showMurder=Check("MZMurder用の設定を表示",false,on=>{SetMurderSettings(on);Refresh();});
        var right=Frame(Docked(properties,Col(showMurder,pictureRange,Row(Text("配置一覧",15,Ink,true),count,copy,remove),layerList)),Paper);
        right.Width=282;
        right.SizeChanged+=(_,__)=>layerList.Height=Math.Max(90,right.ActualHeight*.32-36);
        back=Btn("↶",()=>Travel(undo,redo));next=Btn("↷",()=>Travel(redo,undo));
        back.ToolTip="元に戻す  Ctrl+Z";next.ToolTip="やり直す  Ctrl+Y";
        front=Check("表面確認",false,_=>Refresh());
        grid=Check("吸着",true);lines=Check("グリッド表示",true,_=>Draw());
        grid.ToolTip="配置・移動は原点、拡大縮小はドラッグ中の辺をグリッドに合わせます。";
        step.ToolTip="グリッド間隔（盤面上の 1 ～ 9999 px）";
        step.MaxLength=4;
        step.TextChanged+=(_,__)=>{
            if(int.TryParse(step.Text,out var value) && value>=1 && value<=9999) {
                interval=value;Draw();
            }
        };
        step.LostKeyboardFocus+=(_,__)=>step.Text=Step.ToString();
        step.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;stage.Focus();}};
        snapSelected=Btn("グリッドに揃える",SnapSelection);
        snapSelected.ToolTip="選択した配置の原点をそれぞれ最寄りの格子点に移動します。固定中の配置は動かしません。";
        fit=Btn("全体",()=>Zoom(1));
        var bar=Fill(new WrapPanel(),Btn("背景を指定",()=>SetBackground(Dialogs.Pick(this,project,"背景の画像",
                board.items.FirstOrDefault(p=>p.kind=="background")?.image))),
            back,next,front,Row(lines,step,Text("px",12,Dim),grid),snapSelected,
            Row(Btn("−",()=>Zoom(zoom/1.25)),fit,Btn("＋",()=>Zoom(zoom*1.25))));
        stage.Margin=new Thickness(16);
        stage.HorizontalAlignment=HorizontalAlignment.Center;stage.VerticalAlignment=VerticalAlignment.Center;
        space=new ScrollViewer{Content=stage,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Navy};
        space.SizeChanged+=(_,__)=>Resize();
        workspace=Docked(Docked(space,Frame(bar,Brushes.White,5),Frame(Docked(coords,left:size),Slate,4)),
            bottom:Frame(Docked(state,right:info),Navy,4),left:left,right:right);
        tools.Visibility=workspace.Visibility=Visibility.Collapsed;
        Content=Docked(Fill(new Grid(),home,workspace),header);
        AllowDrop=true;
        Drop+=(_,e)=>Guard(()=>{
            if(e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length==1)Open(files[0]);
        });
        stage.DragOver+=(_,e)=>{
            if(e.Data.GetDataPresent(DragKey)) { e.Effects=DragDropEffects.Copy;e.Handled=true; }
        };
        stage.Drop+=(_,e)=>{
            if(!e.Data.GetDataPresent(DragKey))return;
            e.Handled=true;
            var pt=e.GetPosition(stage);
            Guard(()=>Place((string)e.Data.GetData(DragKey),pt.X/ratio,pt.Y/ratio));
        };
        stage.MouseLeftButtonDown+=StartMove;
        stage.ContextMenu=new ContextMenu();
        stage.ContextMenuOpening+=OpenEditMenu;
        stage.MouseMove+=Move;
        stage.MouseLeftButtonUp+=(_,__)=>stage.ReleaseMouseCapture();
        stage.LostMouseCapture+=(_,__)=>{if(moving!=null){var before=moving;moving=null;Record(before);}};
        file.ToolTip="ファイル名に使います。半角英数字・_・- を推奨します。";
        file.TextChanged+=(_,__)=>Status();
        PreviewKeyDown+=Keys;
        Closing+=(_,e)=>e.Cancel=!Discard();
    }
    void Help()=>MessageBox.Show(this,HelpText,AppTitle+"の使い方");
    const string HelpText=
        "① 「MZMurderのプロジェクトを開く」で game.rmmzproject を選択します。\n"+
        "「制作フォルダを開く」では任意のフォルダ直下に .cardwork を保存できます。素材と Designer を含めフォルダごと保管してください。「エクスポート」からPNG・WebP・HTMLを出力できます。\n"+
        "② 通常の制作フォルダでは右上の「MZMurder用の設定を表示」でゲーム用の項目を切り替えられます。\n"+
        "「MZMurder用　ピクチャ番号の範囲」で開始・終了を指定します。既存の番号は「振り直す」を押すまで変わりません。\n"+
        "「背景を指定」で先に背景を選び、「カードを作る」で表面・裏面と各種設定を登録します。\n"+
        "カード一覧の「複製」で独立したカードを追加できます。「テンプレートとして保存」で現在の設定を登録し、「テンプレート」タブの「使う」から新しいカードを作れます。\n"+
        "③ カードや画像をドラッグして配置します。四隅で縦横比を保って拡大縮小、左右の辺で幅、上下の辺で高さを変更できます。Shift＋クリックで複数選択、矢印で微調整できます。\n"+
        "「画像」タブでオブジェクト・フローティング・トークンを選択します。配置後は右側で画像の種類や使用後の画像を設定できます。\n"+
        "Ctrl+C → Ctrl+V で別番号のカードとしてコピーできます。右クリックで指定位置に貼り付けられます。設定を共有する配置の複製は Ctrl+D です。\n"+
        "連番は画像または背景を選び、右の「連番アニメを設定」で再生を確認して適用します。ゲームでは SequenceController.js も有効にします。\n"+
        "グリッドの表示と吸着は個別に切り替えられます。「グリッドに揃える」で選択中の配置をまとめて吸着できます。複数選択すると、最初の1点にサイズや位置を揃えられます。\n"+
        "④ セット名（半角英数字・_・- 推奨）を入力し Ctrl+S で保存します。名前を変えると別ファイルになります。\n\n"+
        "MZMurderでは Designer/セット名.cardwork に保存します。「エクスポート」→「MZMurderへエクスポート」で data/CardPictures/セット名.json と配置画像を出力します。\n"+
        "同梱の CardPicture.js をプロジェクトの js/plugins に導入して有効にし、プロジェクトを開き直してください。\n"+
        "プラグインコマンド「盤面セットの読込」にセット名を指定します。同番号の上書きは初期値 ON です。\n"+
        "オンラインではルーム接続後に全員が背景・画像・連番・フローティングを読み込み、GM だけがカード・トークンを読み込みます。";
    void ChooseFolder() {
        var folder=BoardExport.Folder(this,"制作フォルダを選択");
        if(folder!=null)OpenPath(folder,true);
    }
    void ChooseProject() {
        var dlg=new OpenFileDialog{Title="MZMurderのプロジェクトまたは作業ファイルを選択",Filter="プロジェクト・作業ファイル|*.rmmzproject;*.cardwork|盤面を取り込む|*.json"};
        if(dlg.ShowDialog(this)==true)Open(dlg.FileName);
    }
    void ChooseBoard() {
        var dlg=new OpenFileDialog{Title="作業ファイルを開く",Filter="作業ファイル|*.cardwork|盤面を取り込む|*.json",
            InitialDirectory=Directory.Exists(project.Folder)?project.Folder:project.Root};
        if(dlg.ShowDialog(this)==true)Open(dlg.FileName);
    }
    public void Open(string path)=>OpenPath(path,false);
    void OpenPath(string path,bool standalone) {
        path=Path.GetFullPath(path);
        if(Directory.Exists(path) && (standalone || !File.Exists(Path.Combine(path,"data","System.json")))) {
            standalone=true;
            var works=Directory.GetFiles(path,"*"+Project.Extension);
            if(works.Length==1)path=works[0];
            if(works.Length>1) {
                var choose=new OpenFileDialog{Title="再開するカード制作ファイルを選択",Filter="カード制作|*.cardwork",InitialDirectory=path};
                if(choose.ShowDialog(this)!=true)return;
                path=choose.FileName;
            }
        }
        bool work=File.Exists(path) && path.EndsWith(Project.Extension,StringComparison.OrdinalIgnoreCase);
        bool json=File.Exists(path) && path.EndsWith(".json",StringComparison.OrdinalIgnoreCase);
        string root=Directory.Exists(path)?path:Path.GetDirectoryName(path);
        if(work || json) {
            var gameRoot=Project.GameRootForFile(path);
            standalone=work && gameRoot==null;
            if(gameRoot!=null)root=gameRoot;
            else if(work)root=Path.GetDirectoryName(path);
            else if(project!=null && !project.Standalone) root=project.Root;
            else throw new InvalidDataException("先に game.rmmzproject を開いてください。");
        }
        var nextProject=json && project?.Root==root && !project.Standalone?project:new Project(root,standalone);
        string raw=json || work?File.ReadAllText(path):null;
        var value=work?nextProject.ReadWork(raw):json?Board.Decode(raw,nextProject):nextProject.Empty();
        if(!Discard())return;
        if((value.width!=nextProject.Width || value.height!=nextProject.Height) &&
            !Ask("画面サイズが異なります。座標を維持して開きますか？"))return;
        if(project?.Standalone!=standalone || !string.Equals(project?.Root,nextProject.Root,StringComparison.OrdinalIgnoreCase)) {
            copiedPieces=null;copiedCards=null;
        }
        SetProject(nextProject);
        Title=AppTitle+"　｜　"+project.Root;
        home.Visibility=Visibility.Collapsed;
        workspace.Visibility=tools.Visibility=Visibility.Visible;
        Reset(value,json || work?Path.GetFileNameWithoutExtension(path):standalone?"cards01":"board01",work?raw:null,json);
        folders.Populate(project);
    }
    void SetMurderSettings(bool on) {
        if(!project.Standalone) {
            if(!on)throw new InvalidOperationException("MZプロジェクトではMZMurder用の設定は常に有効です。");
            return;
        }
        if(!on && !ApplyRange())ShowRange();
        project.ShowMurderSettings=on;
        showMurder.IsChecked=on;
        pictureRange.Visibility=on?Visibility.Visible:Visibility.Collapsed;
        if(on)pictureRange.IsExpanded=true;
        else imageKind.SelectedIndex=0;
    }
    void SetProject(Project nextProject) {
        if(project?.Standalone==true && nextProject.Standalone && string.Equals(project.Root,nextProject.Root,StringComparison.OrdinalIgnoreCase))
            nextProject.ShowMurderSettings=project.ShowMurderSettings;
        project=nextProject;
        importEvent.Visibility=project.Standalone?Visibility.Collapsed:Visibility.Visible;
        showMurder.Visibility=project.Standalone?Visibility.Visible:Visibility.Collapsed;
        showMurder.IsChecked=project.ShowMurderSettings;
        pictureRange.Visibility=project.MurderSettings?Visibility.Visible:Visibility.Collapsed;
        pictureRange.IsExpanded=true;
    }
    void TakeEvent() {
        if(!Discard())return;
        var (value,name)=Dialogs.Import(this,project);
        if(value!=null) Reset(value,name,null,true);
    }
    void Reset(Board value,string name,string source=null,bool imported=false) {
        foreach(var a in project.Images.Values)a.Release();
        board=value;diskText=source;selection.Clear();undo.Clear();redo.Clear();pasteCount=0;
        ShowRange();
        saved=imported?null:Json.Write(board);savedName=name;file.Text=name;
        board.width=project.Width;board.height=project.Height;
        zoom=1;front.IsChecked=project.Standalone;tab=LibraryTab.Cards;search.Text="";imageKind.SelectedIndex=0;
        Resize();Refresh();
    }
    void Save() {
        RequireRange();
        string name=SetName,target=project.FileName(name);
        if(File.Exists(target) && (savedName!=name || diskText!=File.ReadAllText(target)) &&
           !Ask(target+"\n既に存在するか、外部で変更されています。上書きしますか？"))return;
        project.Save(name,board);
        diskText=File.ReadAllText(target);saved=Json.Write(board);file.Text=savedName=name;
        Status();
    }
    void Status() {
        if(board==null)return;
        bool sequence=board.items.Any(p=>p.sequence!=null);
        bool ready=sequence?project.SequenceInstalled:project.Installed;
        info.Text=sequence?(ready?"CardPicture ＋ SequenceController 対応済み":"CardPicture・SequenceController の更新・有効化が必要"):
            (ready?"CardPicture 対応済み":"CardPicture の更新・有効化が必要");
        if(project.Standalone)info.Text="カード制作　／　フォルダ直下に保存";
        info.Foreground=ready || project.Standalone?Mint:Gold;
        state.Text=(Dirty?"● 未保存　":diskText==null?"保存先　":"保存済み　")+
            (project.Standalone?"":"Designer/")+SetName+Project.Extension;
        if(copiedPieces!=null)state.Text+=$"　　{copiedPieces.Count} 件コピー済み　Ctrl+V または右クリックで貼り付け";
        state.Foreground=Dirty?Gold:Brushes.White;
    }
    void Change(Action action) {
        var old=Json.Write(board);
        action();Record(old);
    }
    void Record(string old,bool updateFields=true) {
        if(old!=Json.Write(board)) {
            undo.Add(old);redo.Clear();
            if(undo.Count>100)undo.RemoveAt(0);
        }
        if(updateFields) Refresh();
        else {
            // Preserve the focus and tab order while entering consecutive numeric fields.
            Status();Draw();UpdateLayers();
            back.IsEnabled=undo.Count>0;next.IsEnabled=redo.Count>0;
        }
    }
    void Travel(List<string> from,List<string> to) {
        if(from.Count==0)return;
        to.Add(Json.Write(board));
        board=Json.Parse<Board>(from.Last());from.RemoveAt(from.Count-1);
        ShowRange();
        var ids=selection.Select(i=>i.id).ToList();
        // Keep the first selected piece as the alignment reference after undo/redo.
        selection.Clear();
        foreach(var id in ids) {
            var item=board.items.FirstOrDefault(p=>p.id==id);
            if(item!=null)selection.Add(item);
        }
        Refresh();
    }
    void Refresh() {
        Status();Library();Draw();Inspector();
        back.IsEnabled=undo.Count>0;next.IsEnabled=redo.Count>0;
    }
    void Tab(LibraryTab value) {
        if(value==LibraryTab.Templates)presets=project.ReadTemplates();
        if(value==LibraryTab.Images && folders.ImageCount!=project.Images.Count)folders.Populate(project);
        tab=value;search.Clear();Library();library.ScrollToTop();
    }
    const string DragKey="MZMurderBoard.Asset";
    void Library() {
        if(board==null)return;
        gallery.Children.Clear();
        bool showCards=tab==LibraryTab.Cards,showImages=tab==LibraryTab.Images;
        cards.Background=showCards?Tint:Brushes.White;
        images.Background=showImages?Tint:Brushes.White;
        templates.Background=tab==LibraryTab.Templates?Tint:Brushes.White;
        batchDesign.Visibility=showCards && board.cards.Count>0?Visibility.Visible:Visibility.Collapsed;
        create.Content=showImages?"＋　オブジェクトを作る":showCards?"＋　カードを作る":"＋　テンプレートを作る";
        folders.Visibility=showImages?Visibility.Visible:Visibility.Collapsed;
        placementType.Visibility=showImages && project.MurderSettings?Visibility.Visible:Visibility.Collapsed;
        libraryHint.Text=tab==LibraryTab.Templates?"「使う」で設定を引き継いだ新しいカードを作成します。":"盤面へドラッグ ／ ＋で中央に配置";
        if(project.MurderSettings && showImages && imageKind.SelectedIndex>0)libraryHint.Text=imageKind.SelectedIndex==2?
            "使用前の画像をドラッグし、右の「トークンの設定」で使用後の画像や所有PCを選べます。":
            "ドラッグして配置すると、ゲーム中に動かせます。右側でキャプションを設定できます。";
        bool Match(string s)=>s.IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0;
        void Tile(string title,string image,Card card) {
            var key=card==null?"i"+image:"c"+card.key;
            var chip=Frame(Col(Preview(project,image,90,72),Text(title,12)),Brushes.White,0);
            chip.ToolTip=card==null?image:title;chip.Cursor=Cursors.Hand;
            Point? start=null;
            chip.MouseLeftButtonDown+=(_,e)=>{
                if(e.ClickCount==2) { if(card!=null)Guard(()=>EditCard(card));else Guard(()=>Center(key));return; }
                start=e.GetPosition(chip);chip.CaptureMouse();
            };
            chip.MouseLeftButtonUp+=(_,__)=>chip.ReleaseMouseCapture();
            chip.LostMouseCapture+=(_,__)=>start=null;
            chip.MouseMove+=(_,e)=>{
                if(start==null || e.LeftButton!=MouseButtonState.Pressed || (e.GetPosition(chip)-start.Value).Length<5)return;
                chip.ReleaseMouseCapture();
                DragDrop.DoDragDrop(chip,new DataObject(DragKey,key),DragDropEffects.Copy);
            };
            var add=Btn("＋",()=>Center(key)); add.ToolTip="中央に配置";
            var edit=card==null?Btn("背景",()=>SetBackground(image)):Btn("編集",()=>EditCard(card));
            var clone=Btn("複製",()=>CloneCard(card));
            clone.ToolTip="設定を個別に編集できるカードを一覧に追加します";
            foreach(var b in new[]{add,edit,clone}){
                b.FontSize=12;b.Padding=new Thickness(0);b.Margin=new Thickness(1,3,1,0);b.MinHeight=24;
            }
            var actions=card==null?Cells(2,add,edit):Cells(3,add,edit,clone);
            var tile=Frame(Col(chip,actions),Brushes.White,3);
            tile.Width=101;tile.Margin=new Thickness(3);
            gallery.Children.Add(tile);
        }
        if(showCards) {
            foreach(var c in board.cards.Where(c=>Match(c.name)||Match(c.backName??"")||Match(c.back)||Match(c.args["frontImage"])))
                Tile(c.FaceName(front.IsChecked==true),front.IsChecked==true || string.IsNullOrEmpty(c.back)?c.args["frontImage"]:c.back,c);
        } else if(showImages) {
            foreach(var name in project.Images.Keys.Where(n=>folders.Includes(n)&&Match(n)))
                Tile(Path.GetFileName(name),name,null);
        } else {
            foreach(var c in presets.Where(c=>Match(c.name)||Match(c.back)||Match(c.args["frontImage"]))) {
                var label=Text(c.name,14,Ink,true);label.ToolTip=c.name;
                var image=front.IsChecked==true?c.args["frontImage"]:c.back;
                if(string.IsNullOrEmpty(image))image=front.IsChecked==true?c.back:c.args["frontImage"];
                var tile=Frame(Col(label,Docked(Col(Btn("使う",()=>EditCard(null,c),true),
                    Btn("編集",()=>EditTemplate(c))),left:string.IsNullOrEmpty(image)?Frame(Text("画像なし",12,Dim),Paper):
                    Preview(project,image,98,72))),Brushes.White,6);
                tile.Width=208;tile.Margin=new Thickness(3);
                gallery.Children.Add(tile);
            }
        }
        if(gallery.Children.Count==0)gallery.Children.Add(Note(showCards && board.cards.Count==0?
            "「カードを作る」で表面と裏面を登録します。未配置のカードも保存されます。":
            tab==LibraryTab.Templates && presets.Count==0?"ここで新規作成するか、カードの編集画面で「テンプレートとして保存」を選択します。":"該当する素材がありません。"));
    }
    void DesignObject(Piece item) {
        if(item==null)RequireRange();
        var id=item?.id??board.AvailableIds(1)[0];
        string label=item?.objectName;
        if(string.IsNullOrWhiteSpace(label))label=item==null || DesignStore.Generated(item.image)?"オブジェクト "+id:Path.GetFileName(item.image);
        var dialog=new DesignDialog(this,project,item?.image,label);
        if(dialog.ShowDialog()!=true)return;
        Change(()=>{
            if(item==null) {
                item=new Piece{id=id,x=Snap(project.Width*.5),y=Snap(project.Height*.5),image=dialog.Key};
                item.SetKind(project.MurderSettings?ImageKinds[imageKind.SelectedIndex]:"picture");
                board.items.Add(item);
            } else {
                if(item.kind=="token" && item.args["usedImage"]==item.image)item.args["usedImage"]=dialog.Key;
                item.image=dialog.Key;
            }
            item.objectName=dialog.ObjectName==""?label:dialog.ObjectName;
            Only(item);
        });
        folders.Populate(project);
        stage.Focus();
    }
    void EditDesigns() {
        var selected=selection.Where(p=>p.kind=="card").Select(board.Definition).Distinct().ToList();
        var dialog=new BatchDesignDialog(this,project,board,selected);
        if(dialog.ShowDialog()==true)Change(dialog.Commit);
    }
    void CloneCard(Card card) {
        Change(()=>{board.DuplicateCard(card);search.Clear();});
        library.ScrollToBottom();
    }
    void EditTemplate(Card original) {
        var dlg=new CardDialog(this,project,original,0,true,null);
        if(dlg.ShowDialog()!=true)return;
        Tab(LibraryTab.Templates);
        if(original==null)library.ScrollToBottom();
    }
    void EditCard(Card card,Card seed=null) {
        var dlg=new CardDialog(this,project,card,card==null?0:board.items.Count(i=>i.card==card.key),false,seed);
        if(dlg.ShowDialog()!=true) {
            if(tab==LibraryTab.Templates){presets=project.ReadTemplates();Library();}
            return;
        }
        bool add=!dlg.Delete && dlg.Result.key!=card?.key;
        Change(()=>{
            if(dlg.Delete)board.cards.Remove(card);
            else if(add)board.cards.Add(dlg.Result);
            else board.cards[board.cards.IndexOf(card)]=dlg.Result;
            tab=LibraryTab.Cards;search.Clear();
        });
        if(add)library.ScrollToBottom();
    }
    void ShowRange() {
        idStart.Text=board.pictureIdStart.ToString();
        idEnd.Text=board.pictureIdEnd.ToString();
        idLimit.Text=$"上限 {project.Max}";
        UpdateRange();
    }
    bool ReadRange(out int first,out int last) {
        int.TryParse(idStart.Text,out first);
        int.TryParse(idEnd.Text,out last);
        return first>=1 && first<=last && last<=project.Max;
    }
    void UpdateRange() {
        bool valid=ReadRange(out var first,out var last);
        int outside=board.items.Count(p=>p.id<first || p.id>last);
        int free=valid?last-first+1-board.items.Count+outside:0;
        freeCount.Text=valid?$"空き {free}":"範囲エラー";
        freeCount.Foreground=valid && free>0?Accent:Brushes.Firebrick;
        freeCount.ToolTip=valid?$"範囲外の配置は {outside} 件です。既存の番号は保持されます。":$"1 ～ {project.Max} の範囲で開始 ≦ 終了にしてください。";
        renumber.IsEnabled=valid && board.items.Count>0;
    }
    bool ApplyRange() {
        if(!ReadRange(out var first,out var last))return false;
        if(first!=board.pictureIdStart || last!=board.pictureIdEnd) {
            var before=Json.Write(board);
            board.pictureIdStart=first;board.pictureIdEnd=last;
            Record(before,false);
        }
        return true;
    }
    void RequireRange() {
        if(!ApplyRange())throw new ArgumentException($"ピクチャ番号の開始・終了を 1 ～ {project.Max} の間で、開始 ≦ 終了になるように指定してください。");
    }
    void Renumber() {
        RequireRange();
        if(board.items.Count>board.Capacity())throw new InvalidOperationException($"全配置を振り直すには {board.items.Count} 件分の番号が必要です。");
        if(!Ask($"固定中の配置も含めて全 {board.items.Count} 件を #{board.pictureIdStart} から連番にしますか？\n背景を先頭にし、残りは現在の番号順に並べます。\nイベントなどから参照している番号は自動で変更されません。"))return;
        Change(()=>{board.Renumber();selection.Clear();});
    }
    void Only(Piece p) {selection.Clear();if(p!=null)selection.Add(p);}
    void Center(string key)=>Place(key,project.Width/2d,project.Height/2d);
    void Place(string key,double x,double y) {
        RequireRange();
        var p=new Piece{id=board.AvailableIds(1)[0],x=Snap(x),y=Snap(y)};
        string name=key.Substring(1);
        if(key[0]=='c') {
            var card=board.cards.First(c=>c.key==name);
            p.kind="card";p.card=name;p.scaleX=p.scaleY=card.scale;
        } else {if(!project.Images.ContainsKey(name))return;p.image=name;p.SetKind(project.MurderSettings?ImageKinds[imageKind.SelectedIndex]:"picture");}
        Change(()=>{board.items.Add(p);Only(p);});
        stage.Focus();
    }
    void SetBackground(string name) {
        if(name==null)return;
        var old=board.items.FirstOrDefault(i=>i.kind=="background");
        RequireRange();
        if(old==null && board.items.Any(i=>i.id<=board.pictureIdStart))
            throw new ArgumentException($"背景を背面に置くには、開始番号を他の配置より小さい空き番号にするか、#{board.pictureIdStart} 以下の配置を移してください。");
        var a=project.Images[name];
        var p=new Piece{id=old?.id??board.pictureIdStart,image=name,origin=0,kind="background",locked=true,
            scaleX=Round(100*project.Width/(a.Width*project.Unit)),scaleY=Round(100*project.Height/(a.Height*project.Unit))};
        Change(()=>{board.items.Remove(old);board.items.Add(p);Only(p);});
    }

    void Zoom(double n) {zoom=Math.Min(8,Math.Max(.25,n));Resize();}
    void Resize() {
        if(board==null)return;
        ratio=zoom*Math.Max(.01,Math.Min((space.ActualWidth-40)/project.Width,(space.ActualHeight-40)/project.Height));
        stage.Width=project.Width*ratio;stage.Height=project.Height*ratio;
        fit.Content=zoom==1?"全体":$"{zoom*100:0}%";
        Draw();
    }
    Rect Bounds(Piece p) {
        project.Images.TryGetValue(board.Image(p,front.IsChecked==true),out var a);
        double w=(a?.Width??180)*project.Unit*p.scaleX/100,h=(a?.Height??140)*project.Unit*p.scaleY/100;
        return new Rect(p.x-w*p.origin/2,p.y-h*p.origin/2,w,h);
    }
    Rect Screen(Piece p) {
        var rect=Bounds(p);
        rect.Scale(ratio,ratio);return rect;
    }
    void Put(FrameworkElement node,Rect r) {
        node.Width=r.Width;node.Height=r.Height;
        Canvas.SetLeft(node,r.Left);Canvas.SetTop(node,r.Top);
        stage.Children.Add(node);
    }
    // Flatten only the affected region. WPF Image otherwise uses normal blending.
    BitmapSource Blend(BitmapSource image,Rect rect,double opacity,int mode,out Rect region) {
        region=Rect.Intersect(rect,new Rect(0,0,stage.Width,stage.Height));
        if(region.IsEmpty || region.Width<=0 || region.Height<=0)return null;
        double factor=Math.Min(1,1536/Math.Max(region.Width,region.Height));
        int w=(int)Math.Ceiling(region.Width*factor),h=(int)Math.Ceiling(region.Height*factor);
        var output=new Rect(0,0,w,h);
        byte[] Raster(Action<DrawingContext> draw) {
            var visual=new DrawingVisual();
            using(var context=visual.RenderOpen())draw(context);
            var pixels=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            pixels.Render(visual);
            var bytes=new byte[w*h*4];
            pixels.CopyPixels(bytes,w*4,0);
            return bytes;
        }
        var clip=region;
        Rect Relative(Rect r)=>new((r.X-clip.X)*w/clip.Width,(r.Y-clip.Y)*h/clip.Height,
            r.Width*w/clip.Width,r.Height*h/clip.Height);
        var background=Raster(dc=>{
            dc.DrawRectangle(stage.Background,null,output);
            foreach(var layer in stage.Children.OfType<Image>()) {
                var r=new Rect(Canvas.GetLeft(layer),Canvas.GetTop(layer),layer.Width,layer.Height);
                if(!r.IntersectsWith(clip))continue;
                dc.PushOpacity(layer.Opacity);
                dc.DrawImage(layer.Source,Relative(r));dc.Pop();
            }
        });
        var foreground=Raster(dc=>{
            dc.PushOpacity(opacity);dc.DrawImage(image,Relative(rect));dc.Pop();
        });
        for(int i=0;i<background.Length;i+=4) {
            int alpha=foreground[i+3];
            if(alpha==0)continue;
            for(int j=i;j<i+3;j++) {
                int src=foreground[j],dst=background[j];
                background[j]=(byte)(mode switch {
                    1=>Math.Min(255,src+dst),
                    2=>(dst*(255-alpha+src)+127)/255,
                    _=>255-((255-src)*(255-dst)+127)/255
                });
            }
        }
        return BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,background,w*4);
    }
    void DrawGrid() {
        size.Text=$"{project.Width} × {project.Height} px　／　{ratio*100:0}%";
        if(lines.IsChecked!=true)return;
        // Thin out dense lines at low zoom, but never change the snapping interval.
        int spacing=Step;
        while(spacing*ratio<3)spacing*=2;
        if(spacing!=Step)size.Text+=$"　表示間隔 {spacing} px";
        double delta=spacing*ratio;
        var minor=new StreamGeometry();
        var major=new StreamGeometry();
        using(var thin=minor.Open())
        using(var thick=major.Open()) {
            void Segment(int index,Point a,Point b) {
                var ctx=index%4==0?thick:thin;
                ctx.BeginFigure(a,false,false);ctx.LineTo(b,true,false);
            }
            for(int i=1;i*delta<stage.Width;i++)
                Segment(i,new Point(i*delta,0),new Point(i*delta,stage.Height));
            for(int i=1;i*delta<stage.Height;i++)
                Segment(i,new Point(0,i*delta),new Point(stage.Width,i*delta));
        }
        void Overlay(Geometry geometry,byte alpha) {
            geometry.Freeze();
            var path=new System.Windows.Shapes.Path{Data=geometry,IsHitTestVisible=false,
                Stroke=new SolidColorBrush(Color.FromArgb(alpha,176,223,245)),StrokeThickness=1};
            RenderOptions.SetEdgeMode(path,EdgeMode.Aliased);
            stage.Children.Add(path);
        }
        Overlay(minor,delta<6?(byte)16:(byte)40);
        Overlay(major,delta<6?(byte)58:(byte)85);
    }
    void Draw() {
        if(board==null)return;
        stage.Children.Clear();
        if(board.items.Count==0) {
            var tip=Text("カードや画像をここにドロップ",16,Brushes.LightSteelBlue);
            tip.TextAlignment=TextAlignment.Center;
            Put(tip,new Rect(0,Math.Max(0,stage.Height/2-15),stage.Width,30));
        }
        foreach(var p in board.Layers()) {
            var rect=Screen(p);
            bool hidden=board.Definition(p)?.args["initialVisibility"]=="hidden";
            if(project.Images.TryGetValue(board.Image(p,front.IsChecked==true),out var asset)) {
                try {
                    double opacity=p.opacity/255d*(hidden ? .36 : 1);
                    var source=asset.Bitmap();
                    if(p.blendMode!=0) {
                        source=Blend(source,rect,opacity,p.blendMode,out var region);
                        if(source==null)continue;
                        rect=region;opacity=1;
                    }
                    var view=new Image{Source=source,Stretch=Stretch.Fill,Opacity=opacity};
                    RenderOptions.SetBitmapScalingMode(view,BitmapScalingMode.HighQuality);
                    Put(view,rect);
                } catch(Exception) {Put(Frame(Text("画像エラー",11,Brushes.White),Brushes.DarkRed,0),rect);}
            } else Put(Frame(Text("画像なし",11,Brushes.White),Brushes.DarkRed,0),rect);
            if(hidden)Put(new Rectangle{Stroke=Gold,StrokeDashArray=new DoubleCollection{3,3}},rect);
        }
        DrawGrid();
        foreach(var p in selection) {
            var r=Screen(p);
            Put(new Rectangle{Stroke=Mint,StrokeThickness=2},r);
            if(project.MurderSettings && r.Width>32 && r.Height>24) Put(Frame(Text("#"+p.id,11,Navy,true),Mint,0),new Rect(r.Left,r.Top,Math.Min(43,r.Width),21));
            if(!p.locked && selection.Count==1) {
                double d=GripSize(r);
                for(int x=-1;x<=1;x++) for(int y=-1;y<=1;y++) {
                    if(x==0 && y==0)continue;
                    var grip=new Rect(r.Left+(x+1)*r.Width/2-d/2,r.Top+(y+1)*r.Height/2-d/2,d,d);
                    Put(new Rectangle{Fill=Brushes.White,Stroke=Accent},grip);
                }
            }
        }
    }
    static double GripSize(Rect r)=>Math.Max(3,Math.Min(9,Math.Min(r.Width,r.Height)/3));
    string moving;
    Point start;
    (int X,int Y) handle;
    Piece anchor,initial;
    Rect initialBounds;
    readonly Dictionary<Piece,Point> origins=new();
    Piece Hit(Point pt)=>board.Layers().LastOrDefault(p=>!p.locked && Screen(p).Contains(pt));
    // -1 = left/top, +1 = right/bottom. Keep the interior available for moving small objects.
    (int X,int Y) Handle(Point pt) {
        if(selection.Count!=1 || selection[0].locked)return default;
        var r=Screen(selection[0]);
        double reach=GripSize(r)/2+1;
        if(pt.X<r.Left-reach || pt.X>r.Right+reach || pt.Y<r.Top-reach || pt.Y>r.Bottom+reach)return default;
        int Side(double pos,double low,double high) {
            double inset=Math.Min(reach,(high-low)/4);
            return pos<=low+inset?-1:pos>=high-inset?1:0;
        }
        return (Side(pt.X,r.Left,r.Right),Side(pt.Y,r.Top,r.Bottom));
    }
    Cursor Pointer(Point pt) => Handle(pt) switch {
        (0,0)=>Hit(pt)!=null?Cursors.SizeAll:Cursors.Arrow,
        (0,_)=>Cursors.SizeNS,
        (_,0)=>Cursors.SizeWE,
        (-1,-1) or (1,1)=>Cursors.SizeNWSE,
        _=>Cursors.SizeNESW
    };
    void Select(Piece p,bool extend) {
        if(!extend || p==null)Only(p);
        else if(!selection.Remove(p))selection.Add(p);
        Draw();Inspector();properties.ScrollToTop();
    }
    void StartMove(object sender,MouseButtonEventArgs e) {
        stage.Focus();
        start=e.GetPosition(stage);handle=Handle(start);
        anchor=handle!=default?selection[0]:Hit(start);
        if(anchor==null){Select(null,false);return;}
        if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)){Select(anchor,true);return;}
        if(!selection.Contains(anchor))Select(anchor,false);
        if(handle==default && e.ClickCount==2 && anchor.kind=="card"){
            Guard(()=>EditCard(board.Definition(anchor)));return;
        }
        initial=Json.Copy(anchor);initialBounds=Bounds(anchor);
        origins.Clear();foreach(var p in selection.Where(p=>!p.locked))origins[p]=new Point(p.x,p.y);
        moving=Json.Write(board);
        stage.CaptureMouse();
    }
    void Move(object sender,MouseEventArgs e) {
        var pt=e.GetPosition(stage);
        coords.Text=$"X {pt.X/ratio:0}　Y {pt.Y/ratio:0}";
        if(moving==null) {
            stage.Cursor=Pointer(pt);
            return;
        }
        var diff=(pt-start)/ratio;
        if(handle!=default) {
            ResizePiece(anchor,initial,initialBounds,handle,diff,grid.IsChecked==true?Step:0);
            var b=Bounds(anchor);
            coords.Text=$"{b.Width:0.##} × {b.Height:0.##} px　／　{anchor.scaleX:0.####}% × {anchor.scaleY:0.####}%";
        } else {
            double dx=Snap(initial.x+diff.X)-initial.x,dy=Snap(initial.y+diff.Y)-initial.y;
            foreach(var pair in origins) {pair.Key.x=pair.Value.X+dx;pair.Key.y=pair.Value.Y+dy;}
        }
        Draw();
    }

    static void ResizePiece(Piece target,Piece original,Rect bounds,(int X,int Y) side,Vector delta,int snap) {
        // Project onto the original diagonal for corners, or onto a single axis for edges.
        var axis=new Vector(side.X*bounds.Width,side.Y*bounds.Height);
        if(axis.LengthSquared==0)return;
        double factor=1+Vector.Multiply(delta,axis)/axis.LengthSquared;
        if(snap>0) {
            // Snap the longer dimension of a corner drag and keep the same factor on both axes.
            bool horizontal=Math.Abs(axis.X)>=Math.Abs(axis.Y);
            double length=horizontal?axis.X:axis.Y;
            double pivot=horizontal ? (side.X<0?bounds.Right:bounds.Left) : (side.Y<0?bounds.Bottom:bounds.Top);
            double edge=Nearest(pivot+length*factor,snap);
            if((edge-pivot)*Math.Sign(length)<1) {
                edge=length>0?Math.Ceiling((pivot+1)/snap)*snap:Math.Floor((pivot-1)/snap)*snap;
            }
            factor=(edge-pivot)/length;
        }
        double maxScale=Math.Max(side.X!=0?original.scaleX:0,side.Y!=0?original.scaleY:0);
        double minScale=side.X!=0 && side.Y!=0?Math.Min(original.scaleX,original.scaleY):maxScale;
        factor=Math.Min(10000/maxScale,Math.Max(.0001/minScale,factor));
        if(side.X!=0) {
            target.scaleX=Round(original.scaleX*factor);
            double width=bounds.Width*target.scaleX/original.scaleX;
            target.x=Math.Round(bounds.Left+(side.X<0?bounds.Width-width:0)+original.origin*width/2);
        }
        if(side.Y!=0) {
            target.scaleY=Round(original.scaleY*factor);
            double height=bounds.Height*target.scaleY/original.scaleY;
            target.y=Math.Round(bounds.Top+(side.Y<0?bounds.Height-height:0)+original.origin*height/2);
        }
    }

    void SnapSelection() {
        Change(()=>{
            foreach(var p in selection.Where(p=>!p.locked)) {
                p.x=Nearest(p.x,Step);
                p.y=Nearest(p.y,Step);
            }
        });
    }

    void MatchSize(double? width,double? height) {
        // Convert from visible board pixels separately for each source image.
        // Validate all results before applying one undoable change.
        var changes=new List<(Piece item,double sx,double sy)>();
        foreach(var p in selection.Where(p=>!p.locked)) {
            if(!project.Images.TryGetValue(board.Image(p,front.IsChecked==true),out var asset))
                throw new InvalidOperationException($"#{p.id} の画像が見つかりません。");
            var sx=width.HasValue?100*width.Value/(asset.Width*project.Unit):p.scaleX;
            var sy=height.HasValue?100*height.Value/(asset.Height*project.Unit):p.scaleY;
            if(sx<.0001 || sy<.0001 || sx>10000 || sy>10000)
                throw new ArgumentException($"#{p.id} の倍率が範囲外です。サイズを調整してください。");
            changes.Add((p,width.HasValue?Round(sx):sx,height.HasValue?Round(sy):sy));
        }
        Change(()=>{
            foreach(var (item,sx,sy) in changes) {item.scaleX=sx;item.scaleY=sy;}
        });
    }

    void AlignSelection(bool horizontal,double edge) {
        var first=Bounds(selection[0]);
        Change(()=>{
            foreach(var p in selection.Skip(1).Where(p=>!p.locked)) {
                var b=Bounds(p);
                if(horizontal)p.x=Math.Round(first.Left+first.Width*edge+b.Width*(p.origin*.5-edge));
                else p.y=Math.Round(first.Top+first.Height*edge+b.Height*(p.origin*.5-edge));
            }
        });
    }

    void ArrangeRows(int columns,double gap) {
        if(columns<1 || columns>selection.Count || selection.Any(p=>p.locked))
            throw new ArgumentException("固定を解除し、選択数以下の列数を指定してください。");
        var start=Bounds(selection[0]);
        var w=selection.Max(p=>Bounds(p).Width)+gap;
        var h=selection.Max(p=>Bounds(p).Height)+gap;
        Change(()=>{
            int index=0;
            foreach(var p in selection) {
                var b=Bounds(p);
                p.x=Math.Round(start.X+index%columns*w+p.origin*b.Width/2);
                p.y=Math.Round(start.Y+index/columns*h+p.origin*b.Height/2);
                index++;
            }
        });
    }
    void MultiSelectionTools() {
        var basis=selection[0];
        var first=Bounds(basis);
        var width=Box(Math.Round(first.Width,4));
        var height=Box(Math.Round(first.Height,4));
        double W()=>Number(width,.0001,9999999,false);
        double H()=>Number(height,.0001,9999999,false);
        var reference=Text((project.MurderSettings?$"基準  #{basis.id}　":"基準　")+board.Name(basis,front.IsChecked==true),13,Accent,true);
        reference.ToolTip=board.Name(basis,front.IsChecked==true);
        var sizing=Col(Cells(2,Field("幅（px）",width),Field("高さ（px）",height)),
            Btn("サイズを揃える",()=>MatchSize(W(),H()),true),
            Cells(2,Btn("幅だけ揃える",()=>MatchSize(W(),null)),Btn("高さだけ揃える",()=>MatchSize(null,H()))));
        sizing.IsEnabled=selection.Any(p=>!p.locked);
        var align=Cells(3,Btn("左揃え",()=>AlignSelection(true,0)),Btn("左右中央",()=>AlignSelection(true,.5)),
            Btn("右揃え",()=>AlignSelection(true,1)),Btn("上揃え",()=>AlignSelection(false,0)),
            Btn("上下中央",()=>AlignSelection(false,.5)),Btn("下揃え",()=>AlignSelection(false,1)));
        foreach(Button button in align.Children) {button.Padding=new Thickness(2);button.FontSize=13;}
        align.IsEnabled=selection.Skip(1).Any(p=>!p.locked);
        Fill(inspector,reference,sizing,Text("位置を揃える",13,Ink,true),align,Text("行と列に並べる",13,Ink,true));
    }

    void UpdateLayers() {
        UpdateRange();
        count.Text=project.MurderSettings?$"{board.items.Count}/{project.Max}":$"{board.items.Count} 件";
        snapSelected.IsEnabled=selection.Any(p=>!p.locked);
        copy.IsEnabled=selection.Count>0 && selection.All(p=>p.kind!="background");
        remove.IsEnabled=selection.Count>0;
        layers.Children.Clear();
        foreach(var p in board.Layers().AsEnumerable().Reverse()) {
            var row=Btn("",()=>{Select(p,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));stage.Focus();});
            row.Padding=new Thickness(0);row.Margin=new Thickness(1);row.HorizontalContentAlignment=HorizontalAlignment.Left;
            string label=board.Name(p,front.IsChecked==true);
            var title=Text(label,13); title.Width=p.kind=="floating"?66:102;
            var id=Text("#"+p.id,12,board.InRange(p.id)?Accent:Brushes.DarkOrange,true);id.Width=33;
            var kind=Text((p.sequence!=null?(p.locked?"連番固定":"連番"):p.locked?"固定":board.Definition(p)?.args["initialVisibility"]=="hidden"?"非表示":p.Kind()),12,Dim);
            kind.Width=p.kind=="floating"?85:49;
            if(!project.MurderSettings) {
                title.Width=146;kind.Width=49;
                kind.Text=p.locked?"固定":p.kind=="card"?"カード":p.kind=="background"?"背景":"画像";
            }
            row.Content=Row(project.MurderSettings?id:null,Preview(project,board.Image(p,front.IsChecked==true),26,23),title,kind);
            row.ToolTip=!project.MurderSettings || board.InRange(p.id)?label:label+"（指定した番号の範囲外）";
            if(selection.Contains(p))row.Background=Tint;
            layers.Children.Add(row);
            if(p==selection.LastOrDefault())row.Loaded+=(_,__)=>row.BringIntoView();
        }
    }
    void Inspector() {
        UpdateLayers();
        inspector.Children.Clear();
        if(selection.Count==0) {
            inspector.Children.Add(Note((project.MurderSettings?"背景は先に指定すると開始番号に配置されます。オレンジの番号は範囲外です。":"")+"Shift＋クリックで複数選択できます。"));
            return;
        }
        if(selection.Count>1) {
            var cols=Box(selection.Count);var gap=Box(Step);
            var arrange=Btn("選択順に整列",()=>{
                int n=(int)Number(cols,1,selection.Count);
                double space=Number(gap,0,99999);
                ArrangeRows(n,space);
            },true);
            arrange.IsEnabled=selection.All(p=>!p.locked);
            inspector.Children.Add(Text(selection.Count+" 件を選択中",15,Ink,true));
            if(selection.Any(p=>p.kind=="card"))inspector.Children.Add(Btn("デザインを一括変更",EditDesigns,true));
            MultiSelectionTools();
            Fill(inspector,Cells(2,Field("列数",cols),Field("間隔（px）",gap)),arrange);
            if(!arrange.IsEnabled)inspector.Children.Add(Note("固定中の配置は変更されません。行と列に並べるには固定を解除してください。"));
            return;
        }
        var item=selection[0];
        var labelText=Text(board.Name(item,front.IsChecked==true),15,Ink,true);
        labelText.ToolTip=labelText.Text;
        void EditSequence() {
            var dlg=new SequenceDialog(this,project,item);
            if(dlg.ShowDialog()==true)Change(()=>{item.image=dlg.FileName;item.sequence=dlg.Result;});
        }
        var edit=Btn(item.kind=="card"?"表裏・カード設定を編集":"画像を差し替え",()=>{
            if(item.kind=="card")EditCard(board.Definition(item));
            else {
                var path=Dialogs.Pick(this,project,"画像を差し替え",item.image);
                if(path!=null)Change(()=>item.image=path);
            }
        });
        UIElement Numeric(string title,double value,double min,double max,Action<double> assign,bool whole=true) {
            var b=Box(value);
            void Commit() {
                if(!inspector.IsAncestorOf(b))return;
                try {
                    var n=Number(b,min,max,whole);
                    if(n==value)return;
                    if(title=="ピクチャ番号") {
                        RequireRange();
                        if(!board.InRange((int)n))throw new ArgumentException($"#{board.pictureIdStart} ～ #{board.pictureIdEnd} の番号を指定してください。");
                        if(board.items.Any(p=>p!=item && p.id==n))throw new ArgumentException("その番号は既に使われています。");
                    }
                    var before=Json.Write(board);
                    assign(n);value=n;
                    Record(before,false);
                } catch(Exception ex) { b.Text=value.ToString(CultureInfo.InvariantCulture);MessageBox.Show(this,ex.Message,"配置"); }
            }
            b.LostKeyboardFocus+=(_,__)=>Commit();
            b.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;stage.Focus();}};
            return Field(title,b);
        }
        var origin=Choices(new[]{"左上","中心"},item.origin);
        origin.SelectionChanged+=(_,__)=>Change(()=>{
            var b=Bounds(item);item.origin=origin.SelectedIndex;
            item.x=Math.Round(b.Left+item.origin*b.Width/2);item.y=Math.Round(b.Top+item.origin*b.Height/2);
        });
        var blend=Choices(new[]{"通常","加算","乗算","スクリーン"},item.blendMode);
        blend.SelectionChanged+=(_,__)=>Change(()=>item.blendMode=blend.SelectedIndex);
        UIElement imageOptions=edit;
        if(item.kind=="card" && DesignStore.Generated(board.Definition(item).args["frontImage"])) {
            imageOptions=Col(Btn("表面の文字・デザインを編集",()=>{
                var card=board.Definition(item);
                var dlg=new DesignDialog(this,project,true,card.args["frontImage"],card.name,false){BackName=card.backName};
                if(dlg.ShowDialog()!=true)return;
                Change(()=>{
                    if(dlg.BackKey==null && dlg.NameEdited && string.IsNullOrEmpty(card.backName))
                        new DesignStore(project).RenameFace(card,false,card.name,dlg.CardName,project.MurderSettings);
                    dlg.ApplyTo(card);
                    if(dlg.NameEdited)card.name=dlg.CardName;
                });
            },true),edit);
        }
        if(item.sequence!=null)imageOptions=project.MurderSettings?Btn($"連番アニメを編集　{item.sequence.maxFrames} 枚",EditSequence,true):null;
        else if(project.MurderSettings && item.kind is "picture" or "background" or "floating") {
            var animate=Btn("連番アニメを設定",EditSequence);
            edit.FontSize=animate.FontSize=13;
            edit.Padding=animate.Padding=new Thickness(2,5,2,5);
            imageOptions=Cells(2,edit,animate);
        }
        if(item.kind is "picture" or "floating" or "token" && item.sequence==null)
            imageOptions=Col(Btn("文字・デザインを編集",()=>DesignObject(item),true),imageOptions);
        var pivot=Field("原点",origin);
        Fill(inspector,labelText,imageOptions,project.MurderSettings?
            Cells(2,Numeric("ピクチャ番号",item.id,1,project.Max,n=>item.id=(int)n),pivot):pivot,Cells(2,
            Numeric("X",item.x,-99999,99999,n=>item.x=n),Numeric("Y",item.y,-99999,99999,n=>item.y=n),
            Numeric("幅（%）",item.scaleX,.0001,10000,n=>item.scaleX=n,false),
            Numeric("高さ（%）",item.scaleY,.0001,10000,n=>item.scaleY=n,false),
            Numeric("不透明度",item.opacity,0,255,n=>item.opacity=(int)n),Field("合成",blend)),
            Check("編集時に位置を固定",item.locked,v=>Change(()=>item.locked=v)));
        if(project.MurderSettings && Array.IndexOf(ImageKinds,item.kind)>=0) {
            var kind=Choices(item.sequence==null?ImageLabels:ImageLabels.Take(2),Array.IndexOf(ImageKinds,item.kind));
            kind.SelectionChanged+=(_,__)=>{
                if(kind.SelectedIndex>=0 && inspector.IsAncestorOf(kind))Change(()=>item.SetKind(ImageKinds[kind.SelectedIndex]));
            };
            inspector.Children.Add(Field("画像の種類",kind));
            if(item.kind!="picture")inspector.Children.Add(Btn(item.Kind()+"の設定",()=>{
                var dialog=new PieceSettings(this,project,item);
                if(dialog.ShowDialog()==true)Change(()=>{item.image=dialog.Result.image;item.args=dialog.Result.args;});
            },true));
        }
    }
    void OpenEditMenu(object sender,ContextMenuEventArgs e) {
        if(board==null || moving!=null){e.Handled=true;return;}
        stage.Focus();
        Point? target=null;
        if(e.CursorLeft>=0) {
            var pt=Mouse.GetPosition(stage);
            var hit=Hit(pt);
            if(!selection.Contains(hit))Select(hit,false);
            target=new Point(Snap(pt.X/ratio),Snap(pt.Y/ratio));
        }
        var menu=stage.ContextMenu;
        menu.Items.Clear();
        void ActionItem(string title,string shortcut,bool enabled,Action action) {
            var item=new MenuItem{Header=title,InputGestureText=shortcut,IsEnabled=enabled};
            item.Click+=(_,__)=>Guard(action);
            menu.Items.Add(item);
        }
        ActionItem("コピー","Ctrl+C",copy.IsEnabled,CopySelection);
        ActionItem(target.HasValue?"ここに貼り付け":"貼り付け","Ctrl+V",copiedPieces!=null,()=>Paste(target));
        ActionItem("配置を複製","Ctrl+D",copy.IsEnabled,Duplicate);
        menu.Items.Add(new Separator());
        ActionItem("盤面から外す","Delete",remove.IsEnabled,Remove);
    }
    void CopySelection() {
        if(!copy.IsEnabled)return;
        copiedPieces=Json.Copy(selection);
        copiedCards=Json.Copy(selection.Where(p=>p.kind=="card").Select(board.Definition).Distinct().ToList());
        pasteCount=0;
        Status();
    }
    void Paste(Point? target) {
        if(copiedPieces==null)return;
        var first=copiedPieces[0];
        double offset=(pasteCount+1d)*Step;
        double dx=target?.X-first.x??offset,dy=target?.Y-first.y??offset;
        if(target==null) {
            // Move the whole group together when a repeated paste reaches an edge.
            double Shift(double start,double end,double limit) {
                if(end+offset<limit)return offset;
                if(start>=offset)return -offset;
                return 0;
            }
            dx=Shift(copiedPieces.Min(p=>p.x),copiedPieces.Max(p=>p.x),board.width);
            dy=Shift(copiedPieces.Min(p=>p.y),copiedPieces.Max(p=>p.y),board.height);
        }
        InsertCopies(copiedPieces,copiedCards,dx,dy);
        if(target==null)pasteCount++;
    }
    void Duplicate() {
        if(copy.IsEnabled)InsertCopies(selection,null,Step,Step);
    }
    void InsertCopies(List<Piece> source,List<Card> definitions,double dx,double dy) {
        RequireRange();
        var copies=Json.Copy(source);
        board.AssignCopyIds(copies);
        Change(()=>{
            if(definitions!=null) {
                var keys=definitions.ToDictionary(card=>card.key,card=>board.DuplicateCard(card).key);
                foreach(var p in copies.Where(p=>p.kind=="card"))p.card=keys[p.card];
            }
            foreach(var p in copies){p.x+=dx;p.y+=dy;}
            board.items.AddRange(copies);
            selection.Clear();selection.AddRange(copies);
        });
        stage.Focus();
    }
    void Remove() {
        if(selection.Count==0 || selection.Any(p=>p.locked)&&!Ask("固定した配置も盤面から外しますか？"))return;
        Change(()=>{board.items.RemoveAll(selection.Contains);selection.Clear();});
    }
    void Keys(object sender,KeyEventArgs e) {
        if(board==null || moving!=null)return;
        bool ctrl=Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        bool shift=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if(ctrl && e.Key==Key.S){e.Handled=true;stage.Focus();Guard(Save);return;}
        if(Keyboard.FocusedElement is TextBox or ComboBox || folders.IsKeyboardFocusWithin)return;
        switch(e.Key) {
            case Key.Z when ctrl && !shift:Travel(undo,redo);break;
            case Key.Z when ctrl && shift:case Key.Y when ctrl:Travel(redo,undo);break;
            case Key.C when ctrl:Guard(CopySelection);break;
            case Key.V when ctrl:Guard(()=>Paste(null));break;
            case Key.D when ctrl:Guard(Duplicate);break;
            case Key.Delete:Remove();break;
            case Key.Escape:Select(null,false);break;
            case Key.Left:case Key.Right:case Key.Up:case Key.Down:
                int distance=shift?Step:1;
                Change(()=>{
                    foreach(var p in selection.Where(i=>!i.locked)) {
                        p.x+=e.Key==Key.Left?-distance:e.Key==Key.Right?distance:0;
                        p.y+=e.Key==Key.Up?-distance:e.Key==Key.Down?distance:0;
                    }
                });break;
            default:return;
        }
        e.Handled=true;
    }
}
#endif
