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
    public static bool IsObject(Piece p)=>p.kind is ("picture" or "floating" or "token") && p.sequence==null && DesignStore.Generated(p.image);
    public static int ExportObject(Project project,Board board,Piece item,string folder,bool webp,List<string> written=null,List<object> details=null) {
        string stem=Path.Combine(folder,$"Object{item.id:000}{Label(board.Name(item))}");
        WriteImage(project,item.image,stem,webp,written,details);
        return 1;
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
    public static string Package(Project project,Board board,string name,bool front,string folder,bool webp,List<string> files) {
        board.Check(project,true);
        string directory=Path.Combine(folder,"images");
        Directory.CreateDirectory(directory);
        var faces=new Dictionary<string,(string front,string back)>();
        var pieces=new Dictionary<int,string>();
        string Link(int index)=>"images/"+Path.GetFileName(files[index]);
        for(int i=0;i<board.cards.Count;i++) {
            var card=board.cards[i];
            int start=files.Count;
            int count=ExportCard(project,card,i+1,directory,0,webp,files);
            faces[card.key]=(Link(start),Link(start+count-1));
        }
        foreach(var p in board.items.Where(p=>p.kind!="card")) {
            string prefix=p.kind switch {"background"=>"Background","token"=>"Token","floating"=>"Floating",_=>"Object"};
            string stem=Path.Combine(directory,$"{prefix}{p.id:000}{Label(board.Name(p))}");
            int start=files.Count;
            if(p.sequence!=null) {
                int i=0;
                foreach(var key in project.Frames(p.image).Take(p.sequence.maxFrames))
                    WriteImage(project,key,stem+$"_{++i:000}",webp,files,null);
            } else WriteImage(project,p.image,stem,webp,files,null);
            if(p.kind=="token" && p.args["usedImage"]!=p.image)
                WriteImage(project,p.args["usedImage"],stem+"_Used",webp,files,null);
            pieces[p.id]=Link(start);
        }
        string Source(Piece p,bool up)=>p.kind!="card"?pieces[p.id]:up?faces[p.card].front:faces[p.card].back;
        string content=Html(project,board,name,front,true,Source);
        string path=Path.Combine(folder,"index.html");
        for(int n=2;File.Exists(path);n++)path=Path.Combine(folder,$"index_{n}.html");
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
        using var writer=new StreamWriter(stream,new UTF8Encoding(false));
        writer.Write(content);
        return path;
    }
    public static Window Dialog(Window owner,Project project,Board board,string name,bool front) {
        var dialog=new Window{MinWidth=560,MinHeight=520};
        Setup(dialog,"エクスポート",660,800,owner);
        var format=Choices(new[]{"PNG / APNG","WebP / アニメーションWebP"});
        var sides=Choices(new[]{"表裏両方","表面だけ","裏面だけ"});
        var list=Col();
        var objects=board.items.Where(IsObject).ToArray();
        var checks=board.cards.Select((c,i)=>Check($"Card{i+1:000}　{c.name}",true))
            .Concat(objects.Select(p=>Check($"Object{p.id:000}　{board.Name(p)}",true))).ToArray();
        foreach(var check in checks)list.Children.Add(check);
        void Select(bool on){foreach(var c in checks)c.IsChecked=on;}
        var mode=Choices(new[]{"表示中の面だけ","両面を含める（反転ボタン付き）"});
        var status=Note("光の演出がある面は自動でアニメーションになります。同名画像には連番を付けます。");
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
        var settings=Docked(Scroll(list),Col(Text("盤面全体",17,Ink,true),
            project.Standalone?null:Docked(Note($"data/CardPictures/{name}.json"),right:game),
            Cells(2,format,package),
            Note("指定フォルダには配置確認用のHTMLと、未配置のカードを含む全画像を出力します。非公開面の共有にご注意ください。"),
            Docked(Text("画像を選んで書き出す",16,Ink,true),right:Row(Text("カードの面",12,Dim),sides)),
            Docked(Text($"カード {board.cards.Count}　オブジェクト {objects.Length}",13,Accent,true),right:Row(Btn("全選択",()=>Select(true)),Btn("全解除",()=>Select(false))))),
            Col(run,Note("アニメーションは1枚5 MB以内。必要に応じてコマ数と出力サイズを調整します。"),Text("盤面の配置資料　／　HTML",17,Ink,true),Docked(mode,right:html),
            Note("画像・カード名・座標を含む制作者向けの資料です。両面を含めると非公開面も閲覧できます。連番は先頭画像で表示します。")));
        dialog.Content=Frame(Docked(settings,bottom:Docked(status,right:close)),Paper,15);
        dialog.Closing+=(_,e)=>{if(busy){stop=true;e.Cancel=true;}};
        package.Click+=async (_,__)=>{
            try {
                string folder=Folder(dialog,"配置確認用のHTMLと画像の出力先を選択");
                if(folder==null)return;
                bool webp=format.SelectedIndex==1;
                settings.IsEnabled=close.IsEnabled=false;busy=true;
                status.Text="画像と配置資料を出力しています…";
                var files=new List<string>();
                string path=await System.Threading.Tasks.Task.Run(()=>Package(project,board,name,front,folder,webp,files));
                status.Text=$"画像 {files.Count} 枚と配置資料を出力しました　"+path;
            } catch(Exception ex){status.Text=ex.GetBaseException().Message;}
            finally{busy=false;settings.IsEnabled=close.IsEnabled=true;}
        };
        html.Click+=async (_,__)=>{
            try {
                var save=new Microsoft.Win32.SaveFileDialog{Filter="HTML|*.html",FileName=FileNames.Suggest(name,"Board"),DefaultExt=".html"};
                if(save.ShowDialog(dialog)!=true)return;
                bool flip=mode.SelectedIndex==1;
                settings.IsEnabled=false;busy=true;stop=false;close.Content="中止";
                status.Text="配置資料に画像を埋め込んでいます…";
                var content=await System.Threading.Tasks.Task.Run(()=>Html(project,board,name,front,flip));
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
                        total+=await System.Threading.Tasks.Task.Run(()=>index<board.cards.Count
                            ?ExportCard(project,board.cards[index],index+1,folder,side,useWebp)
                            :ExportObject(project,board,objects[index-board.cards.Count],folder,useWebp));
                    }
                }
                status.Text=(stop?"中止　":"完了　")+$"{total} 枚　"+folder;
            } catch(Exception ex){status.Text=$"{total} 枚出力後に停止　"+ex.GetBaseException().Message;}
            finally{busy=false;settings.IsEnabled=true;close.Content="閉じる";}
        };
        return dialog;
    }
    public static string Html(Project project,Board board,string name,bool front,bool flip,Func<Piece,bool,string> external=null) {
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
        var store=new DesignStore(project);
        var pictures=sources.OrderBy(e=>e.Value).Select(e=>external!=null?e.Key:"data:image/png;base64,"+
            Convert.ToBase64String(AnimatedCard.Encode(project.Images[e.Key].Original(),store.Face(e.Key),false).bytes)).ToArray();
        var data=new {name,board.width,board.height,front,layers,pictures};
        using var stream=typeof(BoardExport).Assembly.GetManifestResourceStream("BoardPreview.html");
        using var reader=new StreamReader(stream);
        string json=Json.Write(data).Replace("<","\\u003c").Replace(">","\\u003e").Replace("&","\\u0026");
        return reader.ReadToEnd().Replace("/*BOARD_DATA*/",json);
    }
}
#endif
