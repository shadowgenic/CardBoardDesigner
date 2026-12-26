#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using static MurderBoard.UI;

namespace MurderBoard;

static class BoardExport {
    sealed class Owner : Forms.IWin32Window {
        public IntPtr Handle {get;}
        public Owner(Window w){Handle=new WindowInteropHelper(w).Handle;}
    }
    public static string Folder(Window owner,string label) {
        using var dialog=new Forms.FolderBrowserDialog{Description=label,ShowNewFolderButton=true};
        return dialog.ShowDialog(new Owner(owner))==Forms.DialogResult.OK?dialog.SelectedPath:null;
    }
    internal static byte[] Png(BitmapSource bitmap) {
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream=new MemoryStream();encoder.Save(stream);return stream.ToArray();
    }
    static string Label(string text) {
        var name=FileNames.Suggest(text,"");
        return name==""?"":"_"+name;
    }
    public static int ExportCard(Project project,Card card,int index,string folder,int sides,bool webp,List<string> written=null,List<object> details=null) {
        int count=0;
        for(int i=0;i<2;i++) {
            if(sides!=0 && sides!=i+1)continue;
            string key=i==0?card.args["frontImage"]:card.back;
            if(i==1 && string.IsNullOrEmpty(key))continue;
            string stem=Path.Combine(folder,$"Card{index:000}{Label(card.FaceName(i==0))}_"+(i==0?"Front":"Back"));
            WriteImage(project,key,stem,webp,written,details);
            count++;
        }
        return count;
    }
    public static IEnumerable<Card> Cards(Board board,bool all) {
        if(all)return board.cards;
        var used=new HashSet<string>(board.items.Where(p=>p.kind=="card").Select(p=>p.card));
        return board.cards.Where(c=>used.Contains(c.key));
    }
    public static string Prefix(Piece p)=>p.kind switch {"background"=>"Background","token"=>"Token","floating"=>"Floating",_=>"Object"};
    public static int ExportObject(Project project,Board board,Piece item,string folder,bool webp,List<string> written=null,List<object> details=null) {
        string stem=Path.Combine(folder,$"{Prefix(item)}{item.id:000}{Label(board.Name(item))}");
        int count=0;
        if(item.sequence!=null) {
            var frames=project.Frames(item.image);
            item.sequence.Check(frames.Count);
            foreach(var key in frames.Take(item.sequence.maxFrames))
                WriteImage(project,key,stem+$"_{++count:000}",webp,written,details);
        } else {
            WriteImage(project,item.image,stem,webp,written,details);
            count++;
        }
        if(item.kind=="token" && item.args["usedImage"]!=item.image){
            WriteImage(project,item.args["usedImage"],stem+"_Used",webp,written,details);
            count++;
        }
        return count;
    }
    static void WriteImage(Project project,string key,string stem,bool webp,List<string> written,List<object> details) {
        if(!project.Images.TryGetValue(key,out var image))throw new FileNotFoundException("画像がありません　"+key);
        string ext=webp?".webp":".png",path=stem+ext;
        for(int n=2;File.Exists(path);n++)path=stem+"_"+n+ext;
        var result=AnimatedCard.Encode(image.Original(),new DesignStore(project).Face(key),webp);
        var bytes=result.bytes;
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
        stream.Write(bytes,0,bytes.Length);written?.Add(path);
        details?.Add(new{path,result.width,result.height,result.frames,result.fps,bytes=bytes.Length});
    }
    public static string Package(Project project,Board board,string name,bool front,string folder,bool webp,List<string> files,bool catalog=false) {
        if(catalog){
            if(board.cards.Count==0)throw new InvalidOperationException("作成したカードがありません。");
        } else {
            if(board.items.Count==0)throw new InvalidOperationException("盤面に配置物がありません。");
            board.Check(project,true,placedOnly:true);
        }
        string directory=Path.Combine(folder,"images");
        Directory.CreateDirectory(directory);
        var faces=new Dictionary<string,(string front,string back)>();
        var pieces=new Dictionary<int,string>();
        string Link(int index)=>"images/"+Path.GetFileName(files[index]);
        foreach(var card in Cards(board,catalog)) {
            int start=files.Count;
            int count=ExportCard(project,card,board.cards.IndexOf(card)+1,directory,0,webp,files);
            faces[card.key]=(Link(start),Link(start+count-1));
        }
        if(!catalog)foreach(var p in board.items.Where(p=>p.kind!="card")) {
            int start=files.Count;
            ExportObject(project,board,p,directory,webp,files);
            pieces[p.id]=Link(start);
        }
        string Source(Piece p,bool up)=>p.kind!="card"?pieces[p.id]:up?faces[p.card].front:faces[p.card].back;
        string content=catalog?Catalog(project,board,name,front,true,(c,up)=>up?faces[c.key].front:faces[c.key].back)
            :Html(project,board,name,front,true,Source);
        string path=Path.Combine(folder,"index.html");
        for(int n=2;File.Exists(path);n++)path=Path.Combine(folder,$"index_{n}.html");
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
        using var writer=new StreamWriter(stream,new UTF8Encoding(false));
        writer.Write(content);
        return path;
    }
    public static Window Dialog(Window owner,Project project,Board board,string name,bool front) {
        var dialog=new Window{MinWidth=600,MinHeight=530};
        Setup(dialog,"エクスポート",710,800,owner);
        var scope=Choices(new[]{"盤面上の配置物","作成した全カード（未配置も含む）"},board.items.Count==0&&board.cards.Count>0?1:0);
        var format=Choices(new[]{"PNG / APNG","WebP / アニメーションWebP"});
        var sides=Choices(new[]{"表裏両方","表面だけ","裏面だけ"});
        var list=Col();
        var objects=board.Layers().Where(p=>p.kind!="card").ToArray();
        var placed=Cards(board,false).ToArray();
        Card[] cards=null;
        CheckBox[] checks=null;
        void Select(bool on){foreach(var c in checks)c.IsChecked=on;}
        var mode=Choices(new[]{"表示中の面だけ","両面を含める（反転ボタン付き）"});
        var status=Note("");
        bool busy=false,stop=false;
        var close=Btn("閉じる",()=>{if(busy)stop=true;else dialog.Close();});
        var run=Btn("画像を一括書き出し",()=>{},true);
        var html=Btn("HTMLを保存",()=>{});
        var package=Btn("指定フォルダへエクスポート",()=>{},true);
        var game=Btn("MZMurderへエクスポート",()=>{
            string path=project.GameFile(name);
            bool overwrite=File.Exists(path);
            if(overwrite && !Ask(path+"\nゲーム用の盤面を上書きしますか？"))return;
            project.ExportGame(name,board,overwrite);
            status.Text="ゲーム用の盤面を出力しました　"+path;
        },true);
        var summary=Note("");
        var caption=Text("",15,Ink,true);
        var settings=Docked(Scroll(list),Col(
            project.Standalone?null:Docked(Note($"data/CardPictures/{name}.json"),right:game),
            Cells(2,Field("一括出力の対象",scope),Field("画像形式",format)),
            summary,package,
            Docked(mode,left:caption,right:html),
            Note("フォルダ出力は表裏とHTMLを含みます。HTMLだけ保存する場合は含める面を選べます。"),
            Docked(Text("画像だけを選んで書き出す",16,Ink,true),right:Row(Text("カードの面",12,Dim),sides)),
            Docked(Note("下のチェックは画像だけの出力に適用します。"),right:Row(Btn("全選択",()=>Select(true)),Btn("全解除",()=>Select(false))))),
            Col(run,Note("アニメーションは1枚5 MB以内。非公開面を含むファイルの共有にご注意ください。")));
        void RefreshScope() {
            bool catalog=scope.SelectedIndex==1;
            cards=catalog?board.cards.ToArray():placed;
            mode.ItemsSource=catalog?new[]{"表面だけ","両面を含める（反転ボタン付き）","裏面だけ（裏なしは表面）"}
                :new[]{"表示中の面だけ","両面を含める（反転ボタン付き）"};
            mode.SelectedIndex=0;
            summary.Text=catalog?$"全 {cards.Length} 種をカード一覧順に出力します。背景やオブジェクトは含みません。"
                :$"配置 {board.items.Count} 件（カード {cards.Length} 種・その他 {objects.Length} 件）。未配置カードは含みません。";
            caption.Text=catalog?"カード見本一覧":"盤面の配置資料";
            list.Children.Clear();
            checks=cards.Select(c=>Check($"Card{board.cards.IndexOf(c)+1:000}　{c.name}",true))
                .Concat(objects.Where(p=>!catalog).Select(p=>Check($"{Prefix(p)}{p.id:000}　{p.Kind()}　{board.Name(p)}",true))).ToArray();
            foreach(var check in checks)list.Children.Add(check);
            sides.IsEnabled=cards.Length>0;
            package.IsEnabled=html.IsEnabled=run.IsEnabled=checks.Length>0;
            status.Text=checks.Length==0?(catalog?"作成したカードがありません。":"盤面に配置物がありません。"):"光の演出がある面は自動でアニメーションになります。同名画像には連番を付けます。";
        }
        scope.SelectionChanged+=(_,__)=>RefreshScope();
        RefreshScope();
        dialog.Content=Frame(Docked(settings,bottom:Docked(status,right:close)),Paper,15);
        dialog.Closing+=(_,e)=>{if(busy){stop=true;e.Cancel=true;}};
        package.Click+=async (_,__)=>{
            try {
                bool catalog=scope.SelectedIndex==1;
                string title=caption.Text;
                string folder=Folder(dialog,title+"と画像の出力先を選択");
                if(folder==null)return;
                bool webp=format.SelectedIndex==1;
                settings.IsEnabled=close.IsEnabled=false;busy=true;
                status.Text="画像と"+title+"を出力しています…";
                var files=new List<string>();
                string path=await System.Threading.Tasks.Task.Run(()=>Package(project,board,name,catalog||front,folder,webp,files,catalog));
                status.Text=$"画像 {files.Count} 枚と{title}を出力しました　"+path;
            } catch(Exception ex){status.Text=ex.GetBaseException().Message;}
            finally{busy=false;settings.IsEnabled=close.IsEnabled=true;}
        };
        html.Click+=async (_,__)=>{
            try {
                bool catalog=scope.SelectedIndex==1;
                var save=new Microsoft.Win32.SaveFileDialog{Filter="HTML|*.html",FileName=FileNames.Suggest(name,"Board")+(catalog?"_Cards":""),DefaultExt=".html"};
                if(save.ShowDialog(dialog)!=true)return;
                bool flip=mode.SelectedIndex==1;
                bool up=mode.SelectedIndex!=2;
                settings.IsEnabled=false;busy=true;stop=false;close.Content="中止";
                status.Text=caption.Text+"に画像を埋め込んでいます…";
                var content=await System.Threading.Tasks.Task.Run(()=>catalog?Catalog(project,board,name,up,flip):Html(project,board,name,front,flip));
                if(stop){status.Text="保存を中止しました。";return;}
                File.WriteAllText(save.FileName,content,new UTF8Encoding(false));
                status.Text="保存しました　"+save.FileName;
            } catch(Exception ex){status.Text=ex.GetBaseException().Message;}
            finally{busy=false;settings.IsEnabled=true;close.Content="閉じる";}
        };
        run.Click+=async (_,__)=>{
            int total=0;
            try {
                if(!checks.Any(c=>c.IsChecked==true)){status.Text="画像を選んでください。";return;}
                string folder=Folder(dialog,"画像の書き出し先を選択");
                if(folder==null)return;
                settings.IsEnabled=false;busy=true;stop=false;close.Content="中止";
                for(int i=0;i<checks.Length && !stop;i++)if(checks[i].IsChecked==true) {
                    status.Text=$"{i+1} / {checks.Length}　{checks[i].Content}";
                    await Dispatcher.Yield(DispatcherPriority.Background);
                    if(!stop) {
                        bool useWebp=format.SelectedIndex==1;
                        int index=i,side=sides.SelectedIndex;
                        total+=await System.Threading.Tasks.Task.Run(()=>index<cards.Length
                            ?ExportCard(project,cards[index],board.cards.IndexOf(cards[index])+1,folder,side,useWebp)
                            :ExportObject(project,board,objects[index-cards.Length],folder,useWebp));
                    }
                }
                status.Text=(stop?"中止　":"完了　")+$"{total} 枚　"+folder;
            } catch(Exception ex){status.Text=$"{total} 枚出力後に停止　"+ex.GetBaseException().Message;}
            finally{busy=false;settings.IsEnabled=true;close.Content="閉じる";}
        };
        return dialog;
    }
    public static string Catalog(Project project,Board board,string name,bool front,bool flip,Func<Card,bool,string> external=null) {
        if(board.cards.Count==0)throw new InvalidOperationException("作成したカードがありません。");
        var sources=new Dictionary<string,int>();
        object Face(Card card,bool up) {
            string key=up?card.args["frontImage"]:card.back;
            if(!project.Images.ContainsKey(key))throw new FileNotFoundException("画像がありません　"+key);
            string source=external?.Invoke(card,up)??key;
            if(!sources.TryGetValue(source,out int n))sources.Add(source,n=sources.Count);
            return new {src=n,name=card.FaceName(up)};
        }
        var cards=board.cards.Select((card,i)=>{
            bool hasBack=!string.IsNullOrEmpty(card.back);
            return new {number=i+1,front=front||flip||!hasBack?Face(card,true):null,
                back=hasBack&&(!front||flip)?Face(card,false):null};
        }).ToArray();
        var pictures=Sources(project,sources,external!=null);
        return Page("CardCatalog.html",new {name,front,cards,pictures});
    }
    public static string Html(Project project,Board board,string name,bool front,bool flip,Func<Piece,bool,string> external=null) {
        if(board.items.Count==0)throw new InvalidOperationException("盤面に配置物がありません。");
        var sources=new Dictionary<string,int>();
        object Face(Piece p,string key,bool up) {
            if(!project.Images.TryGetValue(key,out var asset))throw new FileNotFoundException("画像がありません　"+key);
            var source=external?.Invoke(p,up)??key;
            if(!sources.TryGetValue(source,out int n))sources.Add(source,n=sources.Count);
            return new {src=n,w=asset.Width*project.Unit*p.scaleX/100,h=asset.Height*project.Unit*p.scaleY/100};
        }
        var layers=board.Layers().Select(p=>{
            string key=board.Image(p,front),other=board.Image(p,!front);
            bool both=flip && (other!=key || board.Name(p,front)!=board.Name(p,!front));
            return new {p.id,p.x,p.y,p.origin,p.opacity,p.blendMode,p.scaleX,p.scaleY,
                name=board.Name(p,front),altName=both?board.Name(p,!front):null,kind=p.Kind(),face=Face(p,key,front),alt=both?Face(p,other,!front):null};
        }).ToArray();
        var pictures=Sources(project,sources,external!=null);
        return Page("BoardPreview.html",new {name,board.width,board.height,front,layers,pictures});
    }
    static string[] Sources(Project project,Dictionary<string,int> sources,bool external) {
        var store=new DesignStore(project);
        return sources.OrderBy(e=>e.Value).Select(e=>external?e.Key:"data:image/png;base64,"+
            Convert.ToBase64String(AnimatedCard.Encode(project.Images[e.Key].Original(),store.Face(e.Key),false).bytes)).ToArray();
    }
    static string Page(string resource,object data) {
        using var stream=typeof(BoardExport).Assembly.GetManifestResourceStream(resource);
        using var reader=new StreamReader(stream);
        string json=Json.Write(data).Replace("<","\\u003c").Replace(">","\\u003e").Replace("&","\\u0026");
        return reader.ReadToEnd().Replace("/*BOARD_DATA*/",json);
    }
}
#endif
