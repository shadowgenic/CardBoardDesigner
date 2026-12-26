#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Args=System.Collections.Generic.Dictionary<string,string>;
using static MurderBoard.UI;

namespace MurderBoard;

sealed class PictureFolders : TreeView {
    string prefix="";
    public int ImageCount {get;private set;}
    public Action Changed;
    public PictureFolders() {
        Margin=new Thickness(3);
        BorderBrush=Brushes.LightSteelBlue;
        Resources[SystemColors.InactiveSelectionHighlightBrushKey]=Tint;
        Resources[SystemColors.InactiveSelectionHighlightTextBrushKey]=Ink;
        SelectedItemChanged+=(_,e)=>{
            if(e.NewValue is not TreeViewItem node)return;
            prefix=(string)node.Tag;
            Changed?.Invoke();
        };
    }
    public string Selection=>prefix==null?".":prefix.TrimEnd('/');
    public void SelectFolder(string name) {
        string wanted=name=="."?null:name.Trim('/')==""?"":name.Trim('/')+"/";
        bool Visit(TreeViewItem node) {
            if((string)node.Tag==wanted) {
                node.IsSelected=true;prefix=wanted;
                return true;
            }
            if(node.Tag==null || wanted!=null && !wanted.StartsWith((string)node.Tag,StringComparison.Ordinal))return false;
            foreach(TreeViewItem child in node.Items)if(Visit(child)){node.IsExpanded=true;return true;}
            return false;
        }
        if(Items.Count==0 || !Visit((TreeViewItem)Items[0]))throw new ArgumentException("画像フォルダが見つかりません。");
    }
    public bool Includes(string key)=>prefix==null?!key.Contains("/"):key.StartsWith(prefix,StringComparison.Ordinal);
    public void Populate(Project project,string current=null) {
        ImageCount=project.Images.Count;
        Items.Clear();prefix="";
        var all=new TreeViewItem{Header="すべての画像",Tag="",IsExpanded=true};
        Items.Add(all);
        var folders=new Dictionary<string,TreeViewItem>{{"",all}};
        var root=new TreeViewItem{Header=project.Standalone?"制作フォルダ直下":"pictures 直下"};
        if(project.Images.Keys.Any(s=>!s.Contains("/")))all.Items.Add(root);
        foreach(var key in project.Images.Keys) {
            var parent=all;
            string path="";
            var parts=key.Split('/');
            for(int j=0;j<parts.Length-1;j++) {
                path+=parts[j]+"/";
                if(!folders.TryGetValue(path,out var child)) {
                    child=new TreeViewItem{Header=parts[j],Tag=path,ToolTip=path};
                    folders.Add(path,child);
                    parent.Items.Add(child);
                }
                parent=child;
            }
        }
        var selected=all;
        if(!string.IsNullOrEmpty(current) && project.Images.ContainsKey(current)) {
            string folder=current.Substring(0,current.LastIndexOf('/')+1);
            selected=folder==""?root:folders[folder];
            foreach(var pair in folders)
                if(folder.StartsWith(pair.Key,StringComparison.Ordinal))pair.Value.IsExpanded=true;
        }
        selected.IsSelected=true;
        selected.Loaded+=(_,__)=>selected.BringIntoView();
    }
}

static class Dialogs {
    public static string Pick(Window owner,Project project,string title,string current=null) {
        var w=new Window{MinWidth=620,MinHeight=420}; Setup(w,title,1030,690,owner);
        string chosen=null;
        var search=Box();
        var tree=new PictureFolders{Width=222};
        tree.Populate(project,current);
        var gallery=new WrapPanel();
        var scroll=Scroll(gallery);
        Button active=null;
        void Update() {
            gallery.Children.Clear();
            active=null;
            foreach(var key in project.Images.Keys.Where(n=>tree.Includes(n) && n.IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0)) {
                var b=Btn("",()=>{chosen=key;w.DialogResult=true;});
                b.ToolTip=key;
                if(key==current){active=b;b.Background=Tint;b.BorderBrush=Accent;}
                var t=Text(Path.GetFileName(key),12); t.Width=142;
                b.Content=Col(Preview(project,key,150,103),t);
                gallery.Children.Add(b);
            }
            if(gallery.Children.Count==0)gallery.Children.Add(Note("該当する画像がありません。"));
            scroll.ScrollToTop();
        }
        tree.Changed=Update;
        search.TextChanged+=(_,__)=>Update();
        Update();
        var cancel=Btn("閉じる",w.Close);cancel.IsCancel=true;
        w.Content=Frame(Docked(scroll,Docked(search,left:Text("画像を検索"),right:cancel),left:tree),Paper,12);
        w.Loaded+=(_,__)=>{search.Focus();active?.BringIntoView();};
        w.ShowDialog();
        return chosen;
    }

    public static (Board value,string name) Import(Window owner,Project project) {
        var w=new Window{ResizeMode=ResizeMode.NoResize};Setup(w,"イベント取込",560,400,owner);
        var maps=new ComboBox{ItemsSource=Json.Read<MapInfo[]>(Path.Combine(project.Data,"MapInfos.json")).Where(m=>m!=null).ToList()};
        var pages=new ComboBox();
        var note=Note("ピクチャ、連番アニメ、カード、トークン、移動画像を取り込みます。連番の枚数は実際に続く画像までです。条件分岐は評価せず、同じ番号は最後の配置・移動先を使います。元のマップは変更しません。");
        (Board,string) result=default;
        var take=Btn("新規セットに取込",()=>{
            if(pages.SelectedItem is ComboBoxItem opt) {
                var (commands,name)=((Command[],string))opt.Tag;
                result=(project.Import(commands),name);
                w.DialogResult=true;
            }
        },true);
        maps.SelectionChanged+=(_,__)=>Guard(()=>{
            take.IsEnabled=false;pages.Items.Clear();
            if(maps.SelectedItem is not MapInfo map)return;
            string file=$"Map{map.id:000}";
            var data=Json.Read<MapFile>(Path.Combine(project.Data,file+".json"));
            foreach(var ev in data.events.Where(e=>e!=null)) {
                for(int n=0;n<ev.pages.Length;n++) {
                    var list=ev.pages[n].list;
                    var count=list.Count(c=>c.code==231 || c.PlaysSequence());
                    if(count==0) continue;
                    pages.Items.Add(new ComboBoxItem{Content=$"#{ev.id}　{ev.name}　P{n+1}　画像 {count} 件",Tag=(list,$"{file}_EV{ev.id}_P{n+1}")});
                }
            }
            take.IsEnabled=pages.Items.Count>0;
            if(!take.IsEnabled) pages.Items.Add("ピクチャの表示がありません");
            pages.SelectedIndex=0;
        });
        var cancel=Btn("キャンセル",w.Close);cancel.IsCancel=true;
        w.Content=Frame(Docked(Col(Field("マップ",maps),Field("イベントとページ",pages),note),
            Text("マップイベントの配置を取り込む",18,Ink,true),Row(cancel,take)),Paper,16);
        maps.SelectedIndex=0;
        w.ShowDialog();
        return result;
    }
}

sealed class SequenceDialog:Window {
    readonly Project project;
    readonly TextBox wait,custom,loops,frames;
    readonly ComboBox end;
    readonly TextBlock detected=Text("",13,Accent,true),position=Text("",12,Dim);
    readonly Image preview=new(){Stretch=Stretch.Uniform,Margin=new Thickness(10)};
    readonly DispatcherTimer timer=new();
    List<string> files;
    Sequence playing;
    int index,completed;
    int[] waits;
    public string FileName {get;private set;}
    public Sequence Result {get;private set;}
    public SequenceDialog(Window owner,Project project,Piece p) {
        this.project=project;
        Setup(this,"連番アニメ　｜　SequenceController",728,508,owner);
        MinWidth=620;MinHeight=420;
        var settings=p.sequence??new Sequence();
        wait=Box(settings.defaultWait);custom=Box(settings.customWaits);
        loops=Box(settings.loopCount);frames=Box();
        end=Choices(new[]{"最後の画像を残す","最初の画像に戻す","消去"},Array.IndexOf(Sequence.EndModes,settings.endDisplay));
        Button file=null;
        file=Btn("",()=>{
            Stop();
            var name=Dialogs.Pick(this,project,"連番の先頭画像を選択",FileName);
            if(name!=null && name!=FileName)Choose(name,0);
        });
        void Choose(string name,int limit) {
            FileName=name;file.Content=Text(name,13);file.ToolTip=name;
            files=project.Frames(name);
            detected.Text=files.Count==0?"ファイル名の末尾に数字が必要です":$"先頭から {files.Count} 枚を検出";
            frames.Text=(limit>0?limit:files.Count).ToString();
            Stop();
        }
        Choose(p.image,settings.maxFrames);
        var form=Col(Text("先頭画像を選択",13,Dim),file,detected,
            Cells(2,Field("再生枚数",frames),Field("基本ウェイト（フレーム）",wait)),
            Field("個別ウェイト（任意）",custom),Note("例　3,2,2,4　未指定のコマは基本ウェイト"),
            Cells(2,Field("ループ回数（0で無限）",loops),Field("終了後の表示",end)));
        if(!project.SequenceInstalled)form.Children.Add(Note("ゲームで再生するには同梱の CardPicture.js と SequenceController.js を導入し、有効にしてください。"));
        var clear=Btn("連番を解除",()=>{FileName=p.image;Result=null;DialogResult=true;});
        clear.IsEnabled=p.sequence!=null;
        var cancel=Btn("キャンセル",Close);cancel.IsCancel=true;
        var apply=Btn("適用",()=>{Result=Read();DialogResult=true;},true);
        var player=Docked(Frame(preview,Slate),bottom:Docked(position,right:Row(Btn("▶ 再生",Play),Btn("停止",Stop))));
        player.Width=268;player.Margin=new Thickness(4,6,14,10);
        Content=Frame(Docked(Scroll(form),Text("連番アニメ　#"+p.id,18,Ink,true),
            Docked(clear,right:Row(cancel,apply)),left:player),Paper,14);
        clear.HorizontalAlignment=HorizontalAlignment.Left;
        timer.Tick+=(_,__)=>{timer.Stop();Guard(Advance);};
        Closed+=(_,__)=>timer.Stop();
    }
    Sequence Read() {
        var s=new Sequence{maxFrames=(int)Number(frames,1,int.MaxValue),defaultWait=(int)Number(wait,1,int.MaxValue),
            customWaits=custom.Text.Trim(),loopCount=(int)Number(loops,0,int.MaxValue),
            endDisplay=end.SelectedIndex<0?"last":Sequence.EndModes[end.SelectedIndex]};
        s.Check(files.Count);
        return s;
    }
    void Stop() {
        timer.Stop();
        preview.Source=project.Images.TryGetValue(FileName,out var a)?a.Bitmap(true):null;
        position.Text="先頭画像";
    }
    void Play() {
        Stop();
        playing=Read();waits=playing.Waits();
        index=completed=0;
        ShowFrame();
    }
    void ShowFrame() {
        preview.Source=project.Images[files[index]].Bitmap(true);
        position.Text=$"{index+1} / {playing.maxFrames} 枚";
        int ticks=index<waits.Length?waits[index]:playing.defaultWait;
        timer.Interval=TimeSpan.FromMilliseconds(Math.Min(int.MaxValue,Math.Max(1,ticks)*1000d/60));
        timer.Start();
    }
    void Advance() {
        if(++index==playing.maxFrames) {
            index=0;
            if(playing.loopCount>0 && ++completed>=playing.loopCount) {
                if(playing.endDisplay=="first")Stop();
                if(playing.endDisplay=="erase")preview.Source=null;
                position.Text="再生終了";
                return;
            }
        }
        ShowFrame();
    }
}

sealed class CardDialog : Window {
    readonly Project project;
    readonly Card card;
    readonly bool template;
    readonly Button front, back;
    readonly TextBlock warning=Text("",12,Accent);
    readonly TextBox name,scale,backName;
    readonly Dictionary<string,TextBox> captions=new();
    readonly CheckBox separate;
    string printedFront,printedBack;
    string BackName=>separate.IsChecked==true?backName.Text.Trim():"";
    readonly List<Action> apply=new();
    public Card Result;
    public bool Delete;
    public CardDialog(Window owner,Project project,Card original,int uses)
        :this(owner,project,original,uses,false,null) {}
    public CardDialog(Window owner,Project project,Card original,int uses,bool template,Card seed) {
        this.project=project;this.template=template;
        card=original!=null?Json.Copy(original):seed?.Independent("")??new Card();
        string title=template?(original==null?"テンプレートを作る":"テンプレートを編集"):
            seed!=null?"テンプレートからカードを作る　｜　"+seed.name:original==null?"カードを作る":"カードを編集";
        Setup(this,title,890,790,owner);
        MinWidth=740;MinHeight=520;
        name=Box(card.name);scale=Box(card.scale);
        printedFront=original?.name??seed?.name??"";
        printedBack=original?.FaceName(false)??seed?.FaceName(false)??"";
        backName=Box(card.backName);
        separate=Check("表裏でカード名を分ける",!string.IsNullOrWhiteSpace(card.backName));
        var backField=Field("裏面のカード名",backName);
        backField.Visibility=separate.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
        separate.Checked+=(_,__)=>{
            backField.Visibility=Visibility.Visible;
            if(string.IsNullOrWhiteSpace(backName.Text))backName.Text=new DesignStore(project).Face(card.back)?.title??"";
            if(string.IsNullOrWhiteSpace(backName.Text))backName.Text=name.Text;
            backName.Focus();backName.SelectAll();
        };
        separate.Unchecked+=(_,__)=>backField.Visibility=Visibility.Collapsed;
        front=Btn("",()=>PickFace(true));back=Btn("",()=>PickFace(false));
        var swap=Btn("表裏を入れ替える",()=>{
            (card.back,card.args["frontImage"])=(card.args["frontImage"],card.back);
            if(project.MurderSettings)
                (captions["frontCaption"].Text,captions["backCaption"].Text)=(captions["backCaption"].Text,captions["frontCaption"].Text);
            (printedFront,printedBack)=(printedBack,printedFront);
            if(separate.IsChecked==true && !template)(name.Text,backName.Text)=(backName.Text,name.Text);
            Faces();
        });
        Faces();
        var side=Col(Text("表面",14,Ink,true),front,Btn("表面の文字・デザインを作成／編集",()=>Design(true),true),
            swap,Text(project.Standalone?"裏面（任意）":"裏面（初期表示）",14,Ink,true),back,Btn("裏面の文字・デザインを作成／編集",()=>Design(false)),warning);
        if(template) {
            Fill(side,Cells(2,Btn("表面を解除",()=>{card.args["frontImage"]="";Faces();}),
                Btn("裏面を解除",()=>{card.back="";Faces();})));
        } else side.Children.Add(Btn("テンプレートとして保存",SaveTemplate));
        side.Width=250;
        var fields=Col(Cells(2,Field(template?"テンプレート名":"カード名（表面・共通）",name),Field("新規配置の倍率（%）",scale)),
            separate,backField);
        if(project.MurderSettings)fields.Children.Add(MurderSection("カード設定",Col(
            Input("frontCaption","表面のキャプション",3),Input("backCaption","裏面のキャプション",2),
            Cells(2,Select("initialVisibility","初期表示",new[]{"visible","hidden"},new[]{"表示","非表示"}),
                Select("removePermission","ゲーム中の削除",new[]{"none","front","back","both"},new[]{"削除不可","表向きの時","裏向きの時","常に可"})),
            Cells(2,Flag("positionFixed","座標を固定"),Flag("rotationLocked","回転不可"),
                Flag("flipLocked","裏返し不可"),Flag("prohibitPublicView","全体公開禁止")),
            Flag("transparentPixelsNoHit","透明部分を当たり判定から除外"),
            Cells(3,Numeric("operableCharacterId","操作PC（0＝全員）"),Numeric("fontSize","文字サイズ",1),Numeric("maxLineChars","1行の文字数",1)),
            Text("スイッチと特殊操作",15,Accent,true),Input("specialActionText","特殊な操作名"),
            Cells(2,Numeric("privateViewSwitch","自分だけ見る SW"),Numeric("publicViewSwitch","全体公開 SW"),
                Numeric("frontViewSwitch","表面を見た SW"),Numeric("specialActionSwitch","特殊操作 SW"),
                Numeric("specialActionVariable","特殊操作のPC番号 変数")),
            Text("効果音",15,Accent,true),Sound("seToFront","表にする SE"),Sound("seToBack","裏にする SE")),
            project.CardSettingsExpanded,on=>project.CardSettingsExpanded=on));
        if(project.Standalone) {
            fields.Children.Add(Note("表面だけでも登録できます。画像をクリックして選ぶか、左のデザインボタンから書式を編集します。"));
            if(!template)fields.Children.Add(Btn("裏面を解除",()=>{card.back="";Faces();}));
        }
        var cancel=Btn("キャンセル",Close);cancel.IsCancel=true;
        var remove=Btn(template?"テンプレートを削除":"一覧から削除",()=>{
            if(!Ask(template?"このテンプレートを削除しますか？ 作成済みのカードは残ります。":"このカードを一覧から削除しますか？"))return;
            if(template)project.UpdateTemplate(original,null);
            Delete=true;DialogResult=true;
        });
        remove.IsEnabled=uses==0;
        if(uses>0)remove.ToolTip="盤面から外すと削除できます";
        var top=Docked(Text(template?"画像は未指定でも保存できます。このプロジェクトの全盤面で使えます。":
            uses==0?"登録したカードは一覧から盤面へドラッグできます。":$"このカードの配置 {uses} 枚に変更を反映します。",14,Accent,true),
            right:original!=null?remove:null);
        var actions=Row(cancel,original==null || template?null:Btn("別カードとして追加",()=>Accept(true,original)),
            Btn(template?"テンプレートを保存":original==null?"一覧に追加":"変更を反映",()=>Accept(false,original),true));
        actions.HorizontalAlignment=HorizontalAlignment.Right;
        Content=Frame(Docked(Docked(Scroll(fields),left:Scroll(side)),top,actions),Paper,14);
    }
    void Design(bool isFront) {
        var dlg=new DesignDialog(this,project,isFront,isFront?card.args["frontImage"]:card.back,
            isFront?(template?"":name.Text):BackName,isFront && !project.Standalone && string.IsNullOrEmpty(card.back)){BackName=BackName};
        if(dlg.ShowDialog()!=true)return;
        ApplyDesign(isFront,dlg);
    }
    void ApplyDesign(bool isFront,DesignDialog dlg) {
        foreach(var c in captions)card.args[c.Key]=LetterRun.Lines(c.Value.Text);
        dlg.ApplyTo(card);
        foreach(var c in captions)if(LetterRun.Lines(c.Value.Text)!=card.args[c.Key])c.Value.Text=card.args[c.Key];
        if(isFront) {
            printedFront=dlg.CardName;
            if(!template && (dlg.NameEdited || string.IsNullOrWhiteSpace(name.Text)))name.Text=dlg.CardName;
            if(dlg.BackKey!=null)printedBack=BackName==""?dlg.CardName:BackName;
        } else {
            printedBack=separate.IsChecked==true?dlg.CardName:name.Text;
            if(separate.IsChecked==true && dlg.NameEdited)backName.Text=dlg.CardName;
        }
        Faces();
    }
    void PickFace(bool isFront) {
        var key=Dialogs.Pick(this,project,isFront?"表面の画像":"裏面の画像",isFront?card.args["frontImage"]:card.back);
        if(key==null)return;
        if(isFront) {
            card.args["frontImage"]=key;
            string basename=key;
            if(key.EndsWith("-f",StringComparison.OrdinalIgnoreCase)) {
                basename=key.Substring(0,key.Length-2);
                if(card.back=="" && project.Images.ContainsKey(basename+"-r"))card.back=basename+"-r";
            }
            if(!template && string.IsNullOrWhiteSpace(name.Text))name.Text=Path.GetFileName(basename);
        } else card.back=key;
        Faces();
    }
    void Faces() {
        void Set(Button b,string key) {
            var t=Text(key,12);t.Width=194;
            b.Content=Col(Preview(project,key,210,147),t);
            b.ToolTip=key;
        }
        Set(front,card.args["frontImage"]);Set(back,card.back);
        warning.Text=project.Images.TryGetValue(card.back,out var a) && project.Images.TryGetValue(card.args["frontImage"],out var b)
            && (a.Width!=b.Width || a.Height!=b.Height) ? "表裏の画像サイズが異なります。" : "";
    }
    UIElement Input(string key,string label,int lines=1) {
        var b=Box(card.args[key]);
        if(key is "frontCaption" or "backCaption")captions[key]=b;
        if(lines>1) {
            b.AcceptsReturn=true;b.TextWrapping=TextWrapping.Wrap;
            b.Height=lines*23+12;b.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            b.VerticalContentAlignment=VerticalAlignment.Top;
        }
        apply.Add(()=>card.args[key]=b.Text.Replace("\r\n","\n"));
        return Field(label,b);
    }
    UIElement Numeric(string key,string label,int min=0) {
        var b=Box(card.args[key]);apply.Add(()=>card.args[key]=Number(b,min,99999).ToString());
        return Field(label,b);
    }
    UIElement Select(string key,string label,string[] values,string[] labels) {
        var b=Choices(labels,Math.Max(0,Array.IndexOf(values,card.args[key])));
        apply.Add(()=>card.args[key]=values[b.SelectedIndex]);return Field(label,b);
    }
    UIElement Flag(string key,string label) {
        var b=Check(label,card.args[key]=="true");
        apply.Add(()=>card.args[key]=b.IsChecked==true?"true":"false");return b;
    }
    UIElement Sound(string key,string label) {
        var se=Json.Parse<Args>(Card.DefaultSE);
        foreach(var item in Json.Parse<Args>(card.args[key]))se[item.Key]=item.Value;
        var sounds=Choices(project.Sounds);
        sounds.IsEditable=true;sounds.Text=se["name"];
        var vol=Box(se["volume"]);var pitch=Box(se["pitch"]);var pan=Box(se["pan"]);
        apply.Add(()=>{
            if(!project.Standalone && !project.Sounds.Contains(sounds.Text))throw new ArgumentException("SEが見つかりません　"+sounds.Text);
            se["name"]=sounds.Text;se["volume"]=Number(vol,0,100).ToString();
            se["pitch"]=Number(pitch,50,150).ToString();se["pan"]=Number(pan,-100,100).ToString();
            card.args[key]=Json.Write(se);
        });
        return Col(Field(label,sounds),Cells(3,Field("音量",vol),Field("ピッチ",pitch),Field("左右の定位",pan)));
    }
    void ReadFields() {
        card.name=name.Text.Trim();
        card.backName=BackName;
        if(separate.IsChecked==true && card.backName.Length==0)throw new ArgumentException("裏面のカード名を入力してください。");
        card.scale=Number(scale,0.0001,10000,false);
        foreach(var save in apply)save();
    }
    void SaveTemplate() {
        ReadFields();
        var dialog=new Window{ResizeMode=ResizeMode.NoResize};
        Setup(dialog,"テンプレートとして保存",480,245,this);
        var title=Box(card.name);
        var cancel=Btn("キャンセル",dialog.Close);cancel.IsCancel=true;
        var save=Btn("保存",()=>{
            string value=title.Text.Trim();
            if(value.Length==0)throw new ArgumentException("テンプレート名を入力してください。");
            project.UpdateTemplate(null,card.Independent(value));
            dialog.DialogResult=true;
        },true);
        save.IsDefault=true;
        dialog.Content=Frame(Col(Field("テンプレート名",title),
            Note("現在の表裏画像、キャプション、倍率、操作条件、効果音を保存します。カード自体は変更しません。"),Row(cancel,save)),Paper,12);
        dialog.Loaded+=(_,__)=>{title.Focus();title.SelectAll();};
        if(dialog.ShowDialog()==true)warning.Text="テンプレートを保存しました。";
    }
    void Accept(bool copy,Card original) {
        ReadFields();
        if(template) {
            if(card.name.Length==0)throw new ArgumentException("テンプレート名を入力してください。");
            project.UpdateTemplate(original,card);
        } else if(card.name.Length==0 || (!project.Standalone || card.back!="") && !project.Images.ContainsKey(card.back) || !project.Images.ContainsKey(card.args["frontImage"]))
            throw new ArgumentException(project.Standalone?"カード名と表面を指定し、裏面の画像を確認してください。":"カード名・表面・裏面を指定してください。");
        // Keep deliberately blank backs and unrelated printed titles intact.
        if(!template) {
            var store=new DesignStore(project);
            store.RenameFace(card,true,printedFront,card.name,project.MurderSettings);
            store.RenameFace(card,false,printedBack,card.FaceName(false),project.MurderSettings);
        }
        if(copy) {
            card.key=Guid.NewGuid().ToString("N");
            if(card.name==original.name) card.name+="（複製）";
        }
        Result=card;DialogResult=true;
    }
}
#endif
