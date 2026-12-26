#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Collections.Generic.Dictionary<string,object>;
using Args=System.Collections.Generic.Dictionary<string,string>;

namespace MurderBoard;

sealed partial class Editor {
    Asset AssetFor(string key)=>project.Images.TryGetValue(key,out var item)?item:throw new ArgumentException("素材がありません　"+key);
    static Card CardFor(Board b,string key)=>b.cards.FirstOrDefault(c=>c.key==key)??throw new ArgumentException("カードがありません　"+key);
    static Piece PieceFor(Board b,int id)=>b.items.FirstOrDefault(p=>p.id==id)??throw new ArgumentException("配置がありません　#"+id);
    static void PatchArgs(Args target,D args) {
        foreach(var p in args) {
            if(p.Value is D sound) {
                var se=Json.Parse<Args>(target[p.Key]);
                PatchArgs(se,sound);
                target[p.Key]=Json.Write(se);
            } else target[p.Key]=p.Value is string s?s:Json.Write(p.Value);
        }
    }
    object Assets(D a) {
        string action=a.Need("action");
        if(action=="sequence_preview") {
            var piece=a.ContainsKey("id")?PieceFor(board,a.Int("id")):null;
            var frames=project.Frames(a.ContainsKey("key")?a.Need("key"):piece?.image??throw new ArgumentException("id か連番の先頭画像 key を指定してください。"));
            var seq=Mcp.Patch(piece?.sequence??new Sequence{maxFrames=frames.Count},a.Obj("sequence"));
            seq.Check(frames.Count);
            var waits=seq.Waits();
            int Wait(int i)=>Math.Max(1,i<waits.Length?waits[i]:seq.defaultWait);
            long cycle=Enumerable.Range(0,seq.maxFrames).Sum(i=>(long)Wait(i));
            long tick=a.Int("tick"),within=tick%cycle;
            bool ended=seq.loopCount>0 && tick/cycle>=seq.loopCount;
            int index=0;
            if(ended)index=seq.endDisplay switch {"first"=>0,"erase"=>-1,_=>seq.maxFrames-1};
            else while(within>=Wait(index))within-=Wait(index++);
            string key=index<0?null:frames[index];
            if(key!=null)replyImage=AssetFor(key).Bitmap();
            return new{key,index,ended,cycle,tick};
        }
        if(action=="preview") {
            var pic=AssetFor(a.Need("key"));replyImage=pic.Bitmap();
            return new{pic.Width,pic.Height};
        }
        IEnumerable<string> values=action switch {
            "folders"=>project.Images.Keys.SelectMany(k=>k.Select((c,i)=>(c,i)).Where(t=>t.c=='/').Select(t=>k.Substring(0,t.i))).Distinct(),
            "frames"=>project.Frames(a.Need("key")),"sounds"=>project.Sounds,
            "fonts"=>Fonts.SystemFontFamilies.Select(f=>f.Source).Distinct().OrderBy(s=>s),
            _=>project.Images.Keys
        };
        var filtered=values.Where(k=>k.IndexOf(a.Get("query"),StringComparison.OrdinalIgnoreCase)>=0).ToList();
        var page=filtered.Skip(a.Int("skip")).Take(a.Int("limit",100)).ToList();
        if(action=="images" || action=="frames")return new{total=filtered.Count,images=page.Select(key=>new{key,project.Images[key].Width,project.Images[key].Height})};
        return new{total=filtered.Count,values=page};
    }
    object Events(D a) {
        if(project.Standalone)throw new InvalidOperationException("イベント取込にはMZMurderのプロジェクトを開いてください。");
        if(a.Get("action")=="maps")return new{maps=Json.Read<MapInfo[]>(Path.Combine(project.Data,"MapInfos.json")).Where(m=>m!=null)};
        string map="Map"+a.Int("map").ToString("000");
        var entries=Json.Read<MapFile>(Path.Combine(project.Data,map+".json")).events.Where(e=>e!=null)
            .SelectMany(ev=>ev.pages.Select((p,i)=>new{ev.id,ev.name,page=i+1,p.list,count=p.list.Count(c=>c.code==231 || c.PlaysSequence())})).ToList();
        if(a.Get("action")=="pages")return new{pages=entries.Select(e=>new{e.id,e.name,e.page,e.count})};
        CheckSwitch(a);
        var selected=entries.FirstOrDefault(e=>e.id==a.Int("event") && e.page==a.Int("page"))??throw new ArgumentException("イベントとページを指定してください。");
        Reset(project.Import(selected.list),$"{map}_EV{selected.id}_P{selected.page}",null,true);
        return Summary();
    }
    object ViewTool(D a) {
        var op=a.Need("action");
        if(op=="help")return new{instructions=HelpText};
        if(op=="show"){Show();Activate();}
        if(op=="hide")Hide();
        if(board==null)return Summary();
        if(a.ContainsKey("showMurderSettings"))SetMurderSettings(a.On("showMurderSettings"));
        if(a.ContainsKey("pictureRangeExpanded"))pictureRange.IsExpanded=a.On("pictureRangeExpanded");
        if(a.ContainsKey("cardSettingsExpanded"))project.CardSettingsExpanded=a.On("cardSettingsExpanded");
        if(a.ContainsKey("captionExpanded"))project.CaptionExpanded=a.On("captionExpanded");
        if(a.ContainsKey("tab"))Tab((LibraryTab)Enum.Parse(typeof(LibraryTab),a.Get("tab"),true));
        if(a.ContainsKey("imageKind"))imageKind.SelectedIndex=Array.IndexOf(ImageKinds,a.Get("imageKind"));
        if(a.ContainsKey("folder")){
            if(folders.ImageCount!=project.Images.Count)folders.Populate(project);
            folders.SelectFolder(a.Get("folder"));
        }
        if(a.ContainsKey("search"))search.Text=a.Get("search");
        if(a.ContainsKey("step"))step.Text=a.Get("step");
        if(a.ContainsKey("grid"))lines.IsChecked=a.On("grid");
        if(a.ContainsKey("snap"))grid.IsChecked=a.On("snap");
        if(a.ContainsKey("front"))front.IsChecked=a.On("front");
        if(a.ContainsKey("zoom"))Zoom(a.Num("zoom"));
        Refresh();
        if(op=="preview") {
            double before=ratio;
            void Layout(double scale) {
                ratio=scale;stage.Width=board.width*ratio;stage.Height=board.height*ratio;
                Draw();stage.Measure(new Size(stage.Width,stage.Height));stage.Arrange(new Rect(0,0,stage.Width,stage.Height));
            }
            try {
                Layout(Math.Min(1,a.Num("maxPixels",1280)/Math.Max(board.width,board.height)));
                var bitmap=new RenderTargetBitmap((int)Math.Ceiling(stage.Width),(int)Math.Ceiling(stage.Height),96,96,PixelFormats.Pbgra32);
                bitmap.Render(stage);replyImage=bitmap;
            } finally {Layout(before);}
        }
        return Summary();
    }
    object PieceTool(D a) {
        string op=a.Need("action");
        var fields=a.Obj("fields");
        if(op=="background") {
            string key=fields.Need("image");AssetFor(key);SetBackground(key);
            return new{piece=selection.Single()};
        }
        var b=Json.Copy(board);
        Piece item;
        if(op=="add") {
            int id=a.ContainsKey("id")?a.Int("id"):b.AvailableIds(1)[0];
            if(!b.InRange(id))throw new ArgumentException("新規番号を範囲内にしてください。");
            item=new Piece{id=id,x=project.Width/2d,y=project.Height/2d};
            if(fields.ContainsKey("card")) {
                item.kind="card";item.scaleX=item.scaleY=CardFor(b,fields.Need("card")).scale;
            }
        } else {
            item=PieceFor(b,a.Int("id"));
            if(item.locked && !a.On("force") && !(fields.ContainsKey("locked") && !fields.On("locked")))
                throw new ArgumentException("固定中の配置です。解除または force=true を指定してください。");
            b.items.Remove(item);
            if(op=="delete"){Commit(b);return Summary();}
        }
        var patch=new D(fields);patch.Remove("args");
        if(a.On("clearSequence"))item.sequence=null;
        if(fields.Get("kind",item.kind)!=item.kind)item.args=null;
        item=Mcp.Patch(item,patch);
        if(a.ContainsKey("newId") && !b.InRange(a.Int("newId")))throw new ArgumentException("変更先の番号を範囲内にしてください。");
        item.id=a.Int("newId",item.id);
        if(a.On("snap")){item.x=Nearest(item.x,Step);item.y=Nearest(item.y,Step);}
        if(item.kind=="card"){CardFor(b,item.card);item.image=null;}
        else {AssetFor(item.image??"");item.card=null;}
        if(item.kind=="token" || item.kind=="floating") {
            item.SetKind(item.kind);
            foreach(var key in fields.Obj("args").Keys)
                if(!item.args.ContainsKey(key))throw new ArgumentException("この種類では使えない設定です　"+key);
            PatchArgs(item.args,fields.Obj("args"));
            if(item.kind=="token")AssetFor(item.args.TryGetValue("usedImage",out var used)?used:"");
        } else item.args=null;
        if(item.sequence!=null) {
            if(item.kind is "card" or "token")throw new ArgumentException("カード・トークンは連番にできません。");
            int n=project.Frames(item.image).Count;
            if(item.sequence.maxFrames==0)item.sequence.maxFrames=n;
            item.sequence.Check(n);
        }
        b.items.Add(item);Commit(b,item.id);return new{piece=item};
    }
    object Arrange(D a) {
        string op=a.Need("action");
        if(a.ContainsKey("ids")) {
            var group=a.List<int>("ids").Distinct().Select(i=>PieceFor(board,i)).ToList();
            selection.Clear();selection.AddRange(group);Refresh();
        }
        if(op=="select")return Summary();
        if(op=="paste") {
            if(copiedPieces==null)throw new ArgumentException("先に copy してください。");
            if(a.ContainsKey("x")!=a.ContainsKey("y"))throw new ArgumentException("x と y を一緒に指定してください。");
            Paste(a.ContainsKey("x")?new Point(a.Num("x"),a.Num("y")):null);
        } else {
            if(selection.Count==0)throw new ArgumentException("ids で配置を選択してください。");
            if((op=="duplicate" || op=="copy") && !copy.IsEnabled)throw new ArgumentException("背景は複製できません。");
            var first=selection[0];var rect=Bounds(first);
            switch(op) {
                case "copy":CopySelection();break;
                case "duplicate":Duplicate();break;
                case "remove":
                    if(!a.On("force") && selection.Any(p=>p.locked))throw new ArgumentException("固定中の配置を含みます。");
                    Change(()=>{board.items.RemoveAll(selection.Contains);selection.Clear();});break;
                case "align":
                    var edge=a.Need("edge");
                    AlignSelection(edge is "left" or "centerX" or "right",edge is "left" or "top"?0:edge is "right" or "bottom"?1:.5);
                    break;
                case "match":
                    bool both=!a.ContainsKey("width") && !a.ContainsKey("height");
                    MatchSize(both?rect.Width:a.ContainsKey("width")?a.Num("width"):null,both?rect.Height:a.ContainsKey("height")?a.Num("height"):null);
                    break;
                case "snap":SnapSelection();break;
                case "rows":ArrangeRows(a.Int("columns",selection.Count),a.Int("gap",Step));break;
                case "move":
                    double dx=a.Num("x",first.x+a.Num("dx"))-first.x,dy=a.Num("y",first.y+a.Num("dy"))-first.y;
                    if(a.On("snap",grid.IsChecked==true)){dx=Nearest(first.x+dx,Step)-first.x;dy=Nearest(first.y+dy,Step)-first.y;}
                    Change(()=>{foreach(var p in selection.Where(p=>!p.locked)){p.x+=dx;p.y+=dy;}});break;
                case "resize":
                    var handles=(a.Int("handleX"),a.Int("handleY"));
                    if(first.locked || handles==(0,0))throw new ArgumentException("固定を解除し、辺か角を指定してください。");
                    Change(()=>ResizePiece(first,Json.Copy(first),rect,handles,new Vector(a.Num("dx"),a.Num("dy")),a.On("snap",grid.IsChecked==true)?Step:0));break;
            }
        }
        return new{selected=selection.ToArray(),state=Summary()};
    }
    object Coordinates(D a) {
        double width=a.Num("width",board.width),height=a.Num("height",board.height);
        double offset=a.Get("origin")=="center"?.5:0;
        var rows=board.Layers().Select(p=>{
            var r=Bounds(p);var cx=r.Left+r.Width*.5;var cy=r.Top+r.Height*.5;
            bool corner=a.Get("anchor")=="leftTop";
            return new{p.id,p.kind,name=board.Name(p,front.IsChecked==true),p.scaleX,p.scaleY,left=r.Left,top=r.Top,cx,cy,
                x=((corner?r.Left:cx)/board.width-offset)*width,y=((corner?r.Top:cy)/board.height-offset)*height,
                width=r.Width*width/board.width,height=r.Height*height/board.height};
        }).ToArray();
        return new{width,height,rows};
    }
    object ExportTool(D a) {
        var format=a.Need("format");
        var scope=a.Get("scope");
        bool catalog=scope=="cards";
        if(a.ContainsKey("scope") && (format=="mzmurder" || a.ContainsKey("keys") || a.ContainsKey("objectIds")))
            throw new ArgumentException("scope は一括出力用です。mzmurder、keys、objectIds とは併用できません。");
        if(format=="folder") {
            var output=new List<string>();
            var index=BoardExport.Package(project,board,SetName,a.On("front",catalog||front.IsChecked==true),
                LocalFile(a.Need("path")),a.Get("imageFormat")=="webp",output,catalog);
            return new{path=index,files=output,count=output.Count};
        }
        if(format=="mzmurder") {
            if(a.ContainsKey("path"))throw new ArgumentException("出力先はプロジェクト内の data/CardPictures です。path を省き、必要に応じて name を指定してください。");
            var path=project.ExportGame(a.Get("name",SetName),board,a.On("overwrite"));
            return new{path,dirty=Dirty};
        }
        if(format=="html") {
            var path=OutputPath(a,".html");
            bool up=a.On("front",catalog||front.IsChecked==true),flip=a.On("flip");
            string content=catalog?BoardExport.Catalog(project,board,SetName,up,flip):BoardExport.Html(project,board,SetName,up,flip);
            File.WriteAllText(path,content,new UTF8Encoding(false));
            return new{path};
        }
        var folder=LocalFile(a.Need("path"));
        var list=scope=="board"?BoardExport.Cards(board,false).ToList():
            a.ContainsKey("keys")?a.List<string>("keys").Distinct().Select(k=>CardFor(board,k)).ToList():
            a.ContainsKey("objectIds")?new List<Card>():board.cards;
        var objects=scope=="board"?board.Layers().Where(p=>p.kind!="card").ToArray():
            a.List<int>("objectIds").Distinct().Select(i=>PieceFor(board,i)).ToArray();
        if(objects.Any(p=>p.kind=="card"))throw new ArgumentException("カードは keys で指定してください。");
        if(a.ContainsKey("scope")&&list.Count+objects.Length==0)throw new ArgumentException("出力対象がありません。");
        int side=a.Get("side") switch {"front"=>1,"back"=>2,_=>0};
        Directory.CreateDirectory(folder);
        var files=new List<string>();var details=new List<object>();
        foreach(var card in list)BoardExport.ExportCard(project,card,board.cards.IndexOf(card)+1,folder,side,format=="webp",files,details);
        foreach(var p in objects)BoardExport.ExportObject(project,board,p,folder,format=="webp",files,details);
        return new{count=files.Count,files,details};
    }
}
#endif
